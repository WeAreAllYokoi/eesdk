using System.Buffers.Binary;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Assets;

/// <summary>
/// Tier-1 replacement of the game's graphics, at GBA resolution. A mod replaces an asset by registering a resource
/// under its key (<c>SdkHost.Mod.Resources.Replace(mod, game:pokemon/eevee/front, ...)</c>); the winning claim, the mod highest in the player's list, and then
/// load order with ties reported, is what the game draws.
/// <list type="bullet">
/// <item><b>Named assets</b> (<see cref="GameAssets"/>) are served through the table row that points at them: as the game
/// starts (<see cref="IRelocations.Freezing"/>, after the content registry composed every mod's rows, before any game code
/// runs) the row's member is pointed at a copy of the replacement in native memory, in the form the game reads: LZ77
/// tiles for a picture it decompresses, a palette or icon as it is (an icon rlfast-compressed where the build reads
/// that format), and for a trainer picture a copy of its record with the image or palette swapped. Each row of a
/// picture several species share is replaced on its own.</item>
/// <item><b>Unnamed assets</b> are replaced by content key (<see cref="IResourceStore.ContentKey"/>, <c>game:content/...</c>) at
/// the game's decompression routines (<c>DecompressDataWithHeaderWram</c>/<c>Vram</c>): after the game decompresses, the
/// decoded bytes are hashed, and when a mod claims that key its tiles are written over them. Hashing happens only while
/// some mod claims a content key.</item>
/// </list>
/// A replacement is used only when it decodes to exactly the size of the asset it replaces, so it always fits the buffer,
/// VRAM area or record the game prepared for the original; anything else is refused with the reason and the original is
/// kept. Nothing is cut down or written past the original's size. The hook never calls game code, so it is safe to run inside
/// the game's own call. A mod taken away while the game runs stops its content-key replacements at once; rows it replaced keep
/// their copy (game state may refer to it) until the next start, when they are composed again without it.
/// </summary>
public static class AssetReplacement
{
    private static readonly Dictionary<ModKey, (ResourceSource Source, byte[] Tiles)> Served = [];
    private static readonly HashSet<ModKey> Reported = [];
    private static GameAssets? _assets;
    private static IGameSurface? _surface;
    private static Action<string> _info = _ => { };
    private static Action<string> _warn = _ => { };
    private static bool _contentClaims;

    /// <summary>What the last start applied: each replaced asset and the mod whose resource won, for diagnostics.</summary>
    public static IReadOnlyList<(ModKey Key, string Owner)> Applied { get; private set; } = [];

    /// <summary>
    /// Serves replacements of <paramref name="assets"/> when the game starts. The SDK's plugin calls it once, right after
    /// <see cref="GameAssets.Install"/> and after the content registry is installed, so the registry composes first.
    /// </summary>
    public static void Install(GameAssets assets, IGameSurface surface, Action<string> info, Action<string> warn)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(surface);
        _assets = assets;
        _surface = surface;
        _info = info ?? (_ => { });
        _warn = warn ?? (_ => { });
        Guest.Machine.Relocations.Freezing += OnFreezing;
    }

    private static void OnFreezing()
    {
        if (_assets is null)
        {
            return;
        }

        Applied = ApplyRows(_assets);
        foreach (var conflict in SdkHost.Mod.Resources.Conflicts().Where(c => c.Key.IsGame))
        {
            _warn($"Asset replacement: {string.Join(" and ", conflict.Others.Prepend(conflict.Winner))} all replace {conflict.Key}. {conflict.Winner} wins because it is higher in the load order.");
        }

        _contentClaims = SdkHost.Mod.Resources.Keys().Any(IsClaimedContentKey);
        if (_contentClaims)
        {
            InstallHook(_assets);
        }
    }

    /// <summary>Points every replaced named asset's row member at its replacement. Returns what was applied.</summary>
    internal static IReadOnlyList<(ModKey Key, string Owner)> ApplyRows(GameAssets assets)
    {
        var applied = new List<(ModKey, string)>();
        var records = new Dictionary<(string Table, uint Row, string Field), (AssetSite Site, byte[] Bytes, string Owner)>();
        foreach (var asset in assets.All.OrderBy(a => a.Key.ToString(), StringComparer.Ordinal))
        {
            if (!SdkHost.Mod.Resources.TryGetSource(asset.Key, out var source) || source.Owner is null)
            {
                continue;
            }

            byte[] bytes;
            try
            {
                bytes = Replacement(asset, source);
            }
            catch (Exception e)
            {
                _warn($"Asset replacement: {source.Owner}'s {asset.Key} is not used, the game's own is: {e.Message}");
                continue;
            }

            var site = asset.Site;
            if (site.Inner is not { } inner)
            {
                WriteRowPointer(assets, site, Place(bytes, source.Owner));
            }
            else
            {
                string innerStruct = site.InnerStruct
                    ?? throw new InvalidOperationException($"The asset site {site} names an inner member but not the struct that holds it.");
                var id = (site.Table, site.Row, site.Field);
                if (!records.TryGetValue(id, out var record))
                {
                    record = (site, CopyRecord(assets, site, innerStruct), source.Owner);
                }

                BinaryPrimitives.WriteUInt32LittleEndian(record.Bytes.AsSpan(InnerOffset(assets, inner, innerStruct)), Place(bytes, source.Owner));
                records[id] = record;
            }

            applied.Add((asset.Key, source.Owner));
            _info($"Asset replacement: {asset.Key} from {source.Owner} ({site}).");
        }

        foreach (var record in records.Values)
        {
            WriteRowPointer(assets, record.Site, Place(record.Bytes, record.Owner));
        }

        return applied;
    }

    /// <summary>The replacement's bytes in the form the game reads at the asset's site, checked against the original's size.</summary>
    internal static byte[] Replacement(GameAsset asset, ResourceSource source)
    {
        string format = asset.Storage == AssetStorage.Compressed ? GbaFormats.Tiles4bpp : asset.Format;
        byte[] bytes = SdkHost.Mod.Resources.Resolve(asset.Key, format).Bytes;
        if (bytes.Length != asset.Size)
        {
            string unit = asset.Format == GbaFormats.Palette ? $"{bytes.Length / 2} colours; the game's has {asset.Size / 2}"
                : $"{bytes.Length} bytes of {format}; the game's is {asset.Size} bytes ({asset.Size / 32} tiles)";
            throw new InvalidDataException($"it is {unit}. A replacement must be exactly the size of what it replaces.");
        }

        return asset.Storage switch
        {
            AssetStorage.Compressed => GbaGraphics.CompressLz77(bytes),
            AssetStorage.RlFast => RlFast.Compress(bytes, GameAssets.IconBytes / 2),
            _ => bytes,
        };
    }

    private static uint Place(byte[] bytes, string owner)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(Math.Max(1, bytes.Length), $"mod:{owner}", 4);
        Guest.Machine.NativeMemory.TryGetSpan(address, bytes.Length, out var span);
        bytes.CopyTo(span);
        return address;
    }

    private static Span<byte> Row(GameAssets assets, AssetSite site)
    {
        var layout = assets.Descriptor.Struct(site.RowStruct);
        uint address = Guest.Machine.Relocations.AddressOf(site.Table) + site.Row * (uint)layout.Size;
        if (Guest.Machine.NativeMemory.InRange(address) && Guest.Machine.NativeMemory.TryGetSpan(address, layout.Size, out var native))
        {
            return native;
        }

        // The base table is the game's data: in the cartridge, or in an extended ROM's data past it
        return Guest.Memory.TryGetGameData(address, layout.Size, out var data)
            ? data
            : throw new InvalidOperationException($"{site.Table}[{site.Row}] is at 0x{address:X8}, which is neither native memory nor the game's data.");
    }

    private static void WriteRowPointer(GameAssets assets, AssetSite site, uint pointer) =>
        BinaryPrimitives.WriteUInt32LittleEndian(Row(assets, site)[assets.Descriptor.Struct(site.RowStruct)[site.Field].Offset..], pointer);

    private static byte[] CopyRecord(GameAssets assets, AssetSite site, string innerStruct)
    {
        uint current = BinaryPrimitives.ReadUInt32LittleEndian(Row(assets, site)[assets.Descriptor.Struct(site.RowStruct)[site.Field].Offset..]);
        int size = assets.Descriptor.Struct(innerStruct).Size;
        return Guest.Memory.TryGetSpan(current, size, out var record) ? record.ToArray()
            : throw new InvalidOperationException($"{site.Table}[{site.Row}].{site.Field} points at 0x{current:X8}, where no {innerStruct} can be read.");
    }

    private static int InnerOffset(GameAssets assets, string inner, string innerStruct)
    {
        // "image.data": a member of a struct the record holds by value
        var layout = assets.Descriptor.Struct(innerStruct);
        int offset = 0;
        string[] path = inner.Split('.');
        for (int i = 0; i < path.Length; i++)
        {
            var member = layout[path[i]];
            offset += member.Offset;
            if (i + 1 < path.Length)
            {
                layout = assets.Descriptor.Struct(member.CType.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1]);
            }
        }

        return offset;
    }

    private static bool IsClaimedContentKey(ModKey key) =>
        key.IsGame && key.Name.StartsWith("content/", StringComparison.Ordinal) && SdkHost.Mod.Resources.Claims(key).Any(claim => claim.Owner is not null);

    private static void InstallHook(GameAssets assets)
    {
        var sdk = SdkHost.Mod.LoadedMods.FirstOrDefault(mod => mod.Manifest.Id == ExpansionSdk.ModId);
        if (sdk is null || _surface is not { } surface)
        {
            _warn("Asset replacement: content-key replacements are registered, but the SDK's built-in mod is not loaded, so they are not served.");
            return;
        }

        var functions = SdkHost.Context.CreateFunctions(sdk, assets.Descriptor);
        foreach (string name in new[] { "DecompressDataWithHeaderWram", "DecompressDataWithHeaderVram" })
        {
            functions.Wrap(name, (context, next) => OnDecompress(context.Argument(0), context.Argument(1), next, assets));
        }

        _info("Asset replacement: content-key replacements are served at DecompressDataWithHeaderWram/Vram.");
    }

    internal static void OnDecompress(uint source, uint destination, Action next, GameAssets assets)
    {
        next();
        if (!_contentClaims || !Guest.Memory.TryGetSpan(source, 4, out var header))
        {
            return;
        }

        int size = GameAssets.DecodedSize(BinaryPrimitives.ReadUInt32LittleEndian(header), assets.Descriptor.Constant("SMOL_IMAGE_SIZE_MULTIPLIER"));
        if (size <= 0 || (destination & 1) != 0 || !TryReadDestination(destination, size, out var decoded))
        {
            return;
        }

        var key = SdkHost.Mod.Resources.ContentKey(decoded);
        if (!SdkHost.Mod.Resources.TryGetSource(key, out var winner) || winner.Owner is null)
        {
            return;
        }

        byte[] tiles;
        if (Served.TryGetValue(key, out var served) && ReferenceEquals(served.Source, winner))
        {
            tiles = served.Tiles;
        }
        else
        {
            try
            {
                tiles = SdkHost.Mod.Resources.Resolve(key, GbaFormats.Tiles4bpp).Bytes;
            }
            catch (Exception e)
            {
                ReportOnce(key, $"Asset replacement: {winner.Owner}'s {key} is not used, the game's own is: {e.Message}");
                return;
            }

            if (tiles.Length != size)
            {
                ReportOnce(key, $"Asset replacement: {winner.Owner}'s {key} is {tiles.Length} bytes; the game decompresses {size} there, so its own is used.");
                return;
            }

            Served[key] = (winner, tiles);
        }

        // Written the way the destination takes it: words where aligned, halfwords otherwise (VRAM takes no single bytes)
        for (int i = 0; i < size;)
        {
            uint address = destination + (uint)i;
            if ((address & 3) == 0 && size - i >= 4)
            {
                Guest.Memory.Write32(address, BinaryPrimitives.ReadUInt32LittleEndian(tiles.AsSpan(i)));
                i += 4;
            }
            else
            {
                Guest.Memory.Write16(address, BinaryPrimitives.ReadUInt16LittleEndian(tiles.AsSpan(i)));
                i += 2;
            }
        }
    }

    /// <summary>The decompressed bytes where the game put them: work RAM, native memory or VRAM (with its mirror).</summary>
    private static bool TryReadDestination(uint address, int size, out ReadOnlySpan<byte> bytes)
    {
        if (address >> 24 == 0x6)
        {
            int offset = (int)(address & 0x1FFFF);
            offset = offset >= 0x18000 ? offset - 0x8000 : offset;
            bool fits = offset + size <= Guest.Memory.Vram.Length;
            bytes = fits ? Guest.Memory.Vram.Slice(offset, size) : default;
            return fits;
        }

        return Guest.Memory.TryGetSpan(address, size, out bytes);
    }

    private static void ReportOnce(ModKey key, string message)
    {
        if (Reported.Add(key))
        {
            _warn(message);
        }
    }

    /// <summary>For tests: serve content-key replacements without installing the hook.</summary>
    internal static void ServeContentKeys(Action<string> warn)
    {
        _warn = warn;
        _contentClaims = true;
    }

    /// <summary>Forgets what was installed (tests).</summary>
    internal static void Reset()
    {
        Guest.Machine.Relocations.Freezing -= OnFreezing;
        _assets = null;
        _surface = null;
        _contentClaims = false;
        Served.Clear();
        Reported.Clear();
        Applied = [];
    }
}
