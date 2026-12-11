using System.Text.Json;
using System.Buffers.Binary;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Guest;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Assets;

/// <summary>How the game stores one of its graphics.</summary>
public enum AssetStorage
{
    /// <summary>Compressed with a header the game's <c>DecompressDataWithHeader*</c> reads (LZ77 or smol).</summary>
    Compressed,

    /// <summary>Stored as it is used: palettes, footprints, uncompressed sprite frames.</summary>
    Raw,

    /// <summary>Stored in the game's rlfast icon format, which a build with <c>RlFastUncomp</c> reads.</summary>
    RlFast,
}

/// <summary>
/// One of the game's graphics, named as a resource: its key, where the build keeps it and the row member that points
/// at it. Replacements of the key are served through that member (<see cref="AssetReplacement"/>).
/// </summary>
/// <param name="Key">Its key, such as <c>game:pokemon/eevee/front</c>.</param>
/// <param name="Format">The format its decoded bytes are in: <c>gba-4bpp</c>, <c>gba-palette</c> or <c>gba-1bpp</c>.</param>
/// <param name="Storage">How the build stores it.</param>
/// <param name="Address">Where the build keeps it (the compressed stream for a compressed one).</param>
/// <param name="Size">Its decoded size in bytes: from the compression header, or the fixed size of a raw or rlfast
/// asset.</param>
/// <param name="Site">The table row member that points at it.</param>
public sealed record GameAsset(ModKey Key, string Format, AssetStorage Storage, uint Address, int Size, AssetSite Site);

/// <summary>
/// The member that points at an asset: <c>Table[Row].Field</c>, or, through a record the row points at,
/// <c>Table[Row].Field-&gt;Inner</c> (a trainer picture's <c>TrainerFrontPicInfo.imageData</c>).
/// </summary>
/// <param name="Table">The table symbol.</param>
/// <param name="RowStruct">The table's row struct.</param>
/// <param name="Row">The row.</param>
/// <param name="Field">The row member.</param>
/// <param name="Inner">The member of the record <see cref="Field"/> points at, or null.</param>
/// <param name="InnerStruct">That record's struct, or null.</param>
public sealed record AssetSite(string Table, string RowStruct, uint Row, string Field, string? Inner = null, string? InnerStruct = null)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Table}[{Row}].{Field}" + (Inner is null ? "" : "->" + Inner);
}

/// <summary>
/// The game's own graphics as resources. <see cref="Install"/> names every species, item and trainer picture of a
/// registry-capable build by what it is and registers it with <see cref="IResourceStore.AddGame"/>, so a mod can require it
/// (<c>resource/game:pokemon/eevee/front</c>), read it and replace it. The host installs it before any mod manifest is
/// checked.
/// <list type="bullet">
/// <item>Species (<c>gSpeciesInfo</c>): <c>game:pokemon/&lt;name&gt;/</c> <c>front</c>, <c>back</c>, <c>front-female</c>,
/// <c>back-female</c>, <c>palette</c>, <c>shiny-palette</c>, <c>palette-female</c>, <c>shiny-palette-female</c>,
/// <c>icon</c>, <c>icon-female</c>, <c>footprint</c>.</item>
/// <item>Items (<c>gItemsInfo</c>): <c>game:item/&lt;name&gt;/</c> <c>icon</c>, <c>icon-palette</c>.</item>
/// <item>Trainer pictures (<c>gTrainerPicInfo</c>): <c>game:trainer/&lt;name&gt;/</c> <c>front</c>, <c>palette</c>,
/// <c>back</c>, <c>back-palette</c>.</item>
/// </list>
/// Names come from the build's name tables: <c>SPECIES_MR_MIME</c> is <c>mr-mime</c>. Members that are null are skipped, and
/// a row that shares a picture with another (a form drawn like its base) gets its own key for it all the same.
/// Decoded bytes of raw and LZ77 assets, and of rlfast icons, can be read at any time. Smol-compressed pictures
/// (Expansion's tANS format) are decoded only by the game itself, so reading one says so; they can still be required and
/// replaced.
/// </summary>
public sealed class GameAssets
{
    private const uint RomBase = GameImage.CartridgeStart;
    private readonly Dictionary<ModKey, GameAsset> _assets = [];

    // Where the catalog reads the game's data: the validated file before the game starts (Image), then the game's own ROM
    // for the cartridge and its memory for an extended ROM's data (Rom, Memory). Behind one reference, so UseGameRom swaps
    // it atomically while the game thread may be reading assets.
    private sealed record DataSource(GameImage? Image, ReadOnlyMemory<byte> Rom, IGuestMemory? Memory);
    private volatile DataSource _source;

    private GameAssets(GameApiDescriptor descriptor, GameImage image, uint? iconPalettes)
    {
        Descriptor = descriptor;
        _source = new(image, default, null);
        IconPalettes = iconPalettes;
    }

    /// <summary>The catalog the host installed, or null before that (or for a build without registries).</summary>
    public static GameAssets? Current { get; private set; }

    /// <summary>The build's descriptor.</summary>
    public GameApiDescriptor Descriptor { get; }

    /// <summary>Where <c>gMonIconPalettes</c> is (the shared icon palettes an icon's <c>iconPalIndex</c> picks), if the build has it.</summary>
    public uint? IconPalettes { get; }

    /// <summary>Every named asset.</summary>
    public IReadOnlyCollection<GameAsset> All => _assets.Values;

    /// <summary>The asset named <paramref name="key"/>, if the game has one.</summary>
    public bool TryGet(ModKey key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GameAsset? asset) => _assets.TryGetValue(key, out asset);

    /// <summary>
    /// Names the graphics of a registry-capable build and registers them as game resources. Call it once, before mod
    /// manifests are checked; installing again replaces <see cref="Current"/> without registering a key twice.
    /// </summary>
    /// <param name="descriptor">The build's descriptor.</param>
    /// <param name="address">The address of a data symbol, or null when the build has none by that name.</param>
    /// <param name="rom">
    /// The validated ROM by the game's addresses (<c>IPluginContext.StoredGame</c>): everything is read from it, in the
    /// cartridge or an extended ROM's data, so this works before the game starts.
    /// </param>
    /// <param name="log">Where skipped members are reported.</param>
    /// <exception cref="NotSupportedException">The build has no content registries.</exception>
    public static GameAssets Install(GameApiDescriptor descriptor, Func<string, uint?> address, GameImage rom, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(rom);
        if (!Content.ExpansionContent.IsRegistryCapable(descriptor))
        {
            throw new NotSupportedException($"{descriptor.Identity.GameId} has no content registries; its graphics are not named as resources.");
        }

        var catalog = new GameAssets(descriptor, rom, address("gMonIconPalettes"));
        AssetStorage icons = CompressesIcons(descriptor) ? AssetStorage.RlFast : AssetStorage.Raw;
        catalog.AddRows("gSpeciesInfo", "SpeciesInfo", "species", "SPECIES_", "FIRST_ADDED_SPECIES", "pokemon", address, log,
        [
            ("frontPic", "front", AssetStorage.Compressed, 0),
            ("backPic", "back", AssetStorage.Compressed, 0),
            ("frontPicFemale", "front-female", AssetStorage.Compressed, 0),
            ("backPicFemale", "back-female", AssetStorage.Compressed, 0),
            ("palette", "palette", AssetStorage.Raw, PaletteBytes),
            ("shinyPalette", "shiny-palette", AssetStorage.Raw, PaletteBytes),
            ("paletteFemale", "palette-female", AssetStorage.Raw, PaletteBytes),
            ("shinyPaletteFemale", "shiny-palette-female", AssetStorage.Raw, PaletteBytes),
            ("iconSprite", "icon", icons, IconBytes),
            ("iconSpriteFemale", "icon-female", icons, IconBytes),
            ("footprint", "footprint", AssetStorage.Raw, FootprintBytes),
        ]);
        catalog.AddRows("gItemsInfo", "ItemInfo", "items", "ITEM_", "FIRST_ADDED_ITEM", "item", address, log,
        [
            ("iconPic", "icon", AssetStorage.Compressed, 0),
            ("iconPalette", "icon-palette", AssetStorage.Raw, PaletteBytes),
        ]);
        catalog.AddTrainerPictures(address, log);

        int registered = 0;
        foreach (var asset in catalog._assets.Values)
        {
            if (!SdkHost.Mod.Resources.Claims(asset.Key).Any(claim => claim.Owner is null))
            {
                var captured = asset;
                SdkHost.Mod.Resources.AddGame(asset.Key, asset.Format, () => catalog.Read(captured));
                registered++;
            }
        }

        log($"Game assets: {catalog._assets.Count} graphics named ({registered} registered now).");
        Current = catalog;
        return catalog;
    }

    /// <summary>Names the graphics from a plain ROM's bytes, all of them cartridge (<see cref="Install(GameApiDescriptor, Func{string, uint?}, GameImage, Action{string})"/>).</summary>
    public static GameAssets Install(GameApiDescriptor descriptor, Func<string, uint?> address, ReadOnlyMemory<byte> rom, Action<string> log) =>
        Install(descriptor, address, new GameImage(rom, []), log);

    /// <summary>A 16-colour palette's size.</summary>
    public const int PaletteBytes = 32;

    /// <summary>A Pokémon icon's size: two 32x32 4bpp frames.</summary>
    public const int IconBytes = 1024;

    /// <summary>A footprint's size: 16x16 at 1bpp.</summary>
    public const int FootprintBytes = 32;

    /// <summary>The resource format of a footprint (1 bit per pixel tiles); only preconverted footprints are accepted.</summary>
    public const string Footprint1bpp = "gba-1bpp";

    /// <summary>
    /// Whether the build stores Pokémon icons in the rlfast format, which its <c>RlFastUncomp</c> decodes, not raw.
    /// </summary>
    internal static bool CompressesIcons(GameApiDescriptor descriptor) =>
        descriptor.Functions.ContainsKey("RlFastUncomp");

    /// <summary>
    /// The decoded size a compression header gives, as the game's <c>GetDecompressedDataSize</c> computes it: LZ77's size
    /// field; a smol tilemap's size; a smol image's size times <c>SMOL_IMAGE_SIZE_MULTIPLIER</c>.
    /// </summary>
    public static int DecodedSize(uint headerWord, long smolMultiplier)
    {
        uint mode = headerWord & 0xF;
        return mode switch
        {
            0 => (int)(headerWord >> 8),
            8 => (int)((headerWord >> 4) & 0x3FFF),
            _ => checked((int)(((headerWord >> 4) & 0x3FFF) * smolMultiplier)),
        };
    }

    /// <summary>
    /// Once the game has started, reads from the game's own ROM (<see cref="IGuestMemory.RomImage"/>) instead of the validated copy
    /// the catalog was installed with, so the process keeps one copy of the ROM, not two; an extended ROM's data is then read
    /// through <paramref name="memory"/> (<see cref="IGuestMemory.TryGetGameData"/>). Switches only when <paramref name="rom"/>
    /// holds exactly the same bytes as the copy's cartridge part; otherwise keeps the copy and returns false.
    /// </summary>
    internal bool UseGameRom(ReadOnlyMemory<byte> rom, IGuestMemory? memory = null)
    {
        var image = _source.Image;
        if (image is null)
        {
            return true;
        }

        // The ROM image is 32 MiB, filled past the end of a smaller ROM; only the ROM's own bytes are used
        var cartridge = image.File[..Math.Min(image.File.Length, GameImage.CartridgeSize)];
        if (rom.Length < cartridge.Length || !rom.Span[..cartridge.Length].SequenceEqual(cartridge.Span))
        {
            return false;
        }

        _source = new(null, rom[..cartridge.Length], memory);
        return true;
    }

    /// <summary>The decoded bytes of an asset, in <see cref="GameAsset.Format"/>.</summary>
    /// <exception cref="NotSupportedException">It is smol-compressed, which only the game decodes.</exception>
    /// <exception cref="InvalidDataException">It is rlfast-compressed and its stream is malformed.</exception>
    public byte[] Read(GameAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (asset.Storage == AssetStorage.Raw)
        {
            return ReadBytes(asset.Address, asset.Size);
        }

        if (asset.Storage == AssetStorage.RlFast)
        {
            int frameSize = IconBytes / 2;
            return RlFast.Decompress(ReadBytes(asset.Address, RlFast.MaxCompressedSize(asset.Size, frameSize)));
        }

        if (Read8(asset.Address) != 0x10)
        {
            throw new NotSupportedException($"{asset.Key} is smol-compressed in this build; only the game decodes smol, so its tiles cannot be read here. It can still be required and replaced.");
        }

        // An LZ77 stream is never longer than its output plus one flag byte per 8 bytes, plus the header
        int bound = 4 + asset.Size + (asset.Size + 7) / 8 + 4;
        return GbaGraphics.DecompressLz77(ReadBytes(asset.Address, bound));
    }

    // The bytes from address; past the end of the game's data the rest reads as zeros, since an LZ77 read's upper bound
    // may run past the end of the stream's own bytes
    private byte[] ReadBytes(uint address, int length)
    {
        var source = _source;
        byte[] bytes = new byte[length];
        int available = Available(source, address, length);
        if (available > 0 && TryGet(source, address, available, out var span))
        {
            span.CopyTo(bytes);
        }

        return bytes;
    }

    // How many of the length bytes from address are the game's data, as one run in the cartridge or one extended segment
    private static int Available(DataSource source, uint address, int length)
    {
        if (TryGet(source, address, length, out _))
        {
            return length;
        }

        int low = 0, high = length;
        while (low < high)
        {
            int mid = low + (high - low + 1) / 2;
            if (TryGet(source, address, mid, out _))
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low;
    }

    private static bool TryGet(DataSource source, uint address, int length, out ReadOnlySpan<byte> span)
    {
        if (source.Image is { } image)
        {
            return image.TryGetGameData(address, length, out span);
        }

        if (address >= RomBase && (ulong)address - RomBase + (ulong)length <= (ulong)source.Rom.Length)
        {
            span = source.Rom.Span.Slice((int)(address - RomBase), length);
            return true;
        }

        // Memory only for an extended ROM's data: the cartridge stays bounded by the verified file, so a read past a plain
        // ROM's end reads zeros, not the open-bus fill the cartridge region holds there
        if (address >= RomBase + GameImage.CartridgeSize && source.Memory is { } memory && memory.TryGetGameData(address, length, out var data))
        {
            span = data;
            return true;
        }

        span = default;
        return false;
    }

    private byte Read8(uint address) => ReadBytes(address, 1)[0];

    private ushort Read16(uint address) => BinaryPrimitives.ReadUInt16LittleEndian(ReadBytes(address, 2));

    private uint Read32(uint address) => BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(address, 4));

    private bool IsGameData(uint pointer) => TryGet(_source, pointer, 1, out _);

    private void AddRows(string table, string rowStruct, string ids, string prefix, string firstAdded, string category, Func<string, uint?> address, Action<string> log,
        (string Field, string Suffix, AssetStorage Storage, int Size)[] members)
    {
        if (address(table) is not { } tableAddress)
        {
            log($"Game assets: the build has no {table}; its graphics are not named.");
            return;
        }

        var layout = Descriptor.Struct(rowStruct);
        uint rows = BaseRows(table, firstAdded);
        foreach (var (name, row) in Names(ids, prefix, rows))
        {
            uint rowAddress = tableAddress + row * (uint)layout.Size;
            foreach (var (field, suffix, storage, size) in members)
            {
                if (!layout.TryGetField(field, out var member))
                {
                    continue;
                }

                uint pointer = Read32(rowAddress + (uint)member.Offset);
                Add(ModKey.Of(ModKey.Game, $"{category}/{name}/{suffix}"), storage, pointer, size, new AssetSite(table, rowStruct, row, field), log, suffix == "footprint");
            }
        }
    }

    /// <summary>
    /// Replaces a species' art as a set, for a mod that ships the other art style (<c>P_GBA_STYLE_SPECIES_GFX</c> is compiled in,
    /// so the ROM has one style): for each of the species' named assets (<c>front</c>, <c>back</c>, <c>palette</c>,
    /// <c>shiny-palette</c>, the female ones, <c>icon</c>...), <paramref name="file"/> gets the part's name and returns the bytes'
    /// source in that asset's format (4bpp tiles, a palette), or null to keep the game's. Each replacement must decode to the
    /// original's size, as any replacement must (<see cref="AssetReplacement"/>). Returns the keys replaced.
    /// </summary>
    /// <param name="mod">The mod that owns the replacements.</param>
    /// <param name="species">The species as its asset name (<c>mr-mime</c>) or its constant (<c>SPECIES_MR_MIME</c>).</param>
    /// <param name="file">The source of each part, by part name.</param>
    /// <exception cref="KeyNotFoundException">The game names no art for the species.</exception>
    public IReadOnlyList<ModKey> ReplaceSpeciesArt(Mod mod, string species, Func<string, Func<byte[]>?> file)
    {
        ArgumentNullException.ThrowIfNull(mod);
        ArgumentNullException.ThrowIfNull(species);
        ArgumentNullException.ThrowIfNull(file);
        string name = species.StartsWith("SPECIES_", StringComparison.Ordinal) ? species["SPECIES_".Length..].ToLowerInvariant().Replace('_', '-') : species;
        string prefix = $"pokemon/{name}/";
        var parts = _assets.Values.Where(a => a.Key.Namespace == ModKey.Game && a.Key.Name.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(a => a.Key.Name, StringComparer.Ordinal).ToList();
        if (parts.Count == 0)
        {
            throw new KeyNotFoundException($"The game names no art for {species} (game:{prefix}...).");
        }

        var replaced = new List<ModKey>();
        foreach (var asset in parts)
        {
            if (file(asset.Key.Name[prefix.Length..]) is { } read)
            {
                SdkHost.Mod.Resources.Replace(mod, asset.Key, asset.Format, read);
                replaced.Add(asset.Key);
            }
        }

        return replaced;
    }

    private void AddTrainerPictures(Func<string, uint?> address, Action<string> log)
    {
        if (address("gTrainerPicInfo") is not { } table || !Descriptor.Structs.ContainsKey("TrainerFrontPicInfo") || !Descriptor.Structs.ContainsKey("TrainerBackPicInfo"))
        {
            log("Game assets: the build describes no trainer picture records; trainer pictures are not named.");
            return;
        }

        var row = Descriptor.Struct("TrainerPicInfo");
        var front = Descriptor.Struct("TrainerFrontPicInfo");
        var back = Descriptor.Struct("TrainerBackPicInfo");
        var frame = Descriptor.Struct("SpriteFrameImage");
        uint rows = BaseRows("gTrainerPicInfo", "FIRST_ADDED_TRAINER_PIC");
        foreach (var (name, id) in Names("trainerPics", "TRAINER_PIC_", rows))
        {
            uint rowAddress = table + id * (uint)row.Size;
            uint frontInfo = Read32(rowAddress + (uint)row["frontPic"].Offset);
            if (IsGameData(frontInfo))
            {
                Add(ModKey.Of(ModKey.Game, $"trainer/{name}/front"), AssetStorage.Compressed, Read32(frontInfo + (uint)front["imageData"].Offset), 0,
                    new AssetSite("gTrainerPicInfo", "TrainerPicInfo", id, "frontPic", "imageData", "TrainerFrontPicInfo"), log, false);
                Add(ModKey.Of(ModKey.Game, $"trainer/{name}/palette"), AssetStorage.Raw, Read32(frontInfo + (uint)front["paletteData"].Offset), PaletteBytes,
                    new AssetSite("gTrainerPicInfo", "TrainerPicInfo", id, "frontPic", "paletteData", "TrainerFrontPicInfo"), log, false);
            }

            uint backInfo = Read32(rowAddress + (uint)row["backPic"].Offset);
            if (IsGameData(backInfo))
            {
                uint image = backInfo + (uint)back["image"].Offset;
                int size = Read16(image + (uint)frame["size"].Offset);
                Add(ModKey.Of(ModKey.Game, $"trainer/{name}/back"), AssetStorage.Raw, Read32(image + (uint)frame["data"].Offset), size,
                    new AssetSite("gTrainerPicInfo", "TrainerPicInfo", id, "backPic", "image.data", "TrainerBackPicInfo"), log, false);
                Add(ModKey.Of(ModKey.Game, $"trainer/{name}/back-palette"), AssetStorage.Raw, Read32(backInfo + (uint)back["paletteData"].Offset), PaletteBytes,
                    new AssetSite("gTrainerPicInfo", "TrainerPicInfo", id, "backPic", "paletteData", "TrainerBackPicInfo"), log, false);
            }
        }
    }

    private void Add(ModKey key, AssetStorage storage, uint pointer, int size, AssetSite site, Action<string> log, bool footprint)
    {
        if (pointer == 0)
        {
            return;
        }

        if (!IsGameData(pointer))
        {
            log($"Game assets: {site} points outside the ROM (0x{pointer:X8}); {key} is not named.");
            return;
        }

        if (storage == AssetStorage.Compressed)
        {
            size = DecodedSize(Read32(pointer), Descriptor.Constant("SMOL_IMAGE_SIZE_MULTIPLIER"));
            if (size <= 0 || size % 32 != 0)
            {
                log($"Game assets: {site} has no picture header the game reads (decoded size {size}); {key} is not named.");
                return;
            }
        }

        bool palette = (site.Inner ?? site.Field).Contains("alette", StringComparison.Ordinal);
        string format = footprint ? Footprint1bpp : palette ? GbaFormats.Palette : GbaFormats.Tiles4bpp;
        _assets[key] = new GameAsset(key, format, storage, pointer, size, site);
    }

    /// <summary>
    /// The base rows of a table: its declared length when the descriptor measured it, otherwise the rows before the reserved
    /// sentinel row that precedes the first added ID (whose bytes are a placeholder, not an asset).
    /// </summary>
    private uint BaseRows(string table, string firstAdded) =>
        Descriptor.Tables.TryGetValue(table, out var layout) && layout.Dimensions.Count == 1 ? (uint)layout.Dimensions[0]
            : checked((uint)Descriptor.Constant(firstAdded) - 1);

    private IEnumerable<(string Name, uint Id)> Names(string table, string prefix, uint below)
    {
        if (!Descriptor.TryGetSection("ids", out var ids) || !ids.TryGetProperty(table, out var entry) || !entry.TryGetProperty("names", out var names))
        {
            yield break;
        }

        var seen = new HashSet<uint>();
        foreach (var property in names.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Number || !property.Name.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            long value = property.Value.GetInt64();
            if (value < 0 || value >= below || !seen.Add((uint)value))
            {
                continue;
            }

            yield return (Slug(property.Name[prefix.Length..]), (uint)value);
        }
    }

    /// <summary><c>MR_MIME</c> as <c>mr-mime</c>.</summary>
    public static string Slug(string name) => name.ToLowerInvariant().Replace('_', '-');
}
