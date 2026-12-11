using System.Buffers.Binary;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Assets;
using LibRecomp;
using LibRecomp.Mods;
using LibRecomp.Resources;
using ADMG101.ModApi.Content;
using ModKey = ADMG101.ModApi.ModKey;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The game's graphics as resources and their replacement, over build 46's descriptor and a synthetic ROM:
/// Bulbasaur has an LZ77 front picture and a palette, Ivysaur shares Bulbasaur's front picture, Venusaur's is smol, and
/// Charmander has its own picture and palette. Game resources and claims live for the whole test run (the store has no
/// reset), so each test replaces keys no other test claims and checks only those.
/// </summary>
public sealed class AssetTests : IDisposable
{
    private const string GameId = Target.GameId;
    private const uint Table = 0x08010000, Front = 0x08180000, Palette = 0x08181000, Smol = 0x08182000, Front4 = 0x08183000, Palette4 = 0x08184000;
    private readonly GameApiDescriptor _descriptor = ApiDescriptors.Load(GameId);
    private readonly string _folder = Directory.CreateTempSubdirectory("assets").FullName;
    private readonly List<string> _log = [];
    private readonly byte[] _rom = new byte[0x200000];
    private readonly byte[] _tiles = [.. Enumerable.Range(0, 4096).Select(i => (byte)(i / 32))];
    private readonly int _stride;
    private readonly uint _rows;

    public AssetTests()
    {
        Relocations.Reset();
        NativeMemory.Reset();
        AssetReplacement.Reset();
        Recomp.RegisterConfigPath(_folder);
        _stride = _descriptor.Struct("SpeciesInfo").Size;
        _rows = (uint)_descriptor.Constant("FIRST_ADDED_SPECIES");
        SetPointer(1, "frontPic", Front);
        SetPointer(1, "palette", Palette);
        SetPointer(2, "frontPic", Front);
        SetPointer(3, "frontPic", Smol);
        SetPointer(4, "frontPic", Front4);
        SetPointer(4, "palette", Palette4);
        GbaGraphics.CompressLz77(_tiles).CopyTo(_rom, (int)(Front - 0x08000000));
        GbaGraphics.CompressLz77(_tiles).CopyTo(_rom, (int)(Front4 - 0x08000000));
        Enumerable.Range(0, 32).Select(i => (byte)(0x80 + i)).ToArray().CopyTo(_rom, (int)(Palette - 0x08000000));
        BinaryPrimitives.WriteUInt32LittleEndian(_rom.AsSpan((int)(Smol - 0x08000000)), 1 | 1024u << 4); // smol BASE_ONLY, 1024 * 4 bytes
        Memory.ROM.AsSpan().Clear();
        _rom.CopyTo(Memory.ROM.AsSpan(0));
    }

    public void Dispose()
    {
        AssetReplacement.Reset();
        Relocations.Reset();
        NativeMemory.Reset();
        Memory.ROM.AsSpan(0, _rom.Length).Clear();
        Directory.Delete(_folder, recursive: true);
    }

    private void SetPointer(uint row, string field, uint pointer) =>
        BinaryPrimitives.WriteUInt32LittleEndian(_rom.AsSpan((int)(Table - 0x08000000 + row * _stride + _descriptor.Struct("SpeciesInfo")[field].Offset)), pointer);

    private GameAssets Install() =>
        GameAssets.Install(_descriptor, name => name == "gSpeciesInfo" ? Table : null, _rom, _log.Add);

    private static ModKey Key(string text) => ModKey.Parse(text);

    [Fact]
    public void SpeciesGraphicsAreNamedAndRegisteredBeforeTheGameStarts()
    {
        var assets = Install();

        Assert.True(assets.TryGet(Key("game:pokemon/bulbasaur/front"), out var front));
        Assert.Equal((AssetStorage.Compressed, 4096, GbaFormats.Tiles4bpp), (front.Storage, front.Size, front.Format));
        Assert.True(assets.TryGet(Key("game:pokemon/ivysaur/front"), out var shared));
        Assert.Equal(front.Address, shared.Address);
        Assert.NotEqual(front.Site, shared.Site);
        Assert.True(assets.TryGet(Key("game:pokemon/bulbasaur/palette"), out var palette));
        Assert.Equal((GbaFormats.Palette, 32), (palette.Format, palette.Size));
        Assert.False(assets.TryGet(Key("game:pokemon/bulbasaur/front-female"), out _));
        Assert.Contains(_log, line => line.Contains("no gItemsInfo"));

        Assert.Contains(ResourceStore.Claims(front.Key), claim => claim.Owner is null);
        Assert.Equal(_tiles, ResourceStore.Resolve(front.Key, GbaFormats.Tiles4bpp).Bytes);
        Assert.Equal(_rom.AsSpan((int)(Palette - 0x08000000), 32).ToArray(), assets.Read(palette));
        var smol = Assert.Throws<NotSupportedException>(() => ResourceStore.Resolve(Key("game:pokemon/venusaur/front"), GbaFormats.Tiles4bpp));
        Assert.Contains("smol", smol.Message);
    }

    [Fact]
    public void OnceTheGameRunsTheCatalogReadsTheGamesOwnRomInsteadOfItsCopy()
    {
        var assets = Install();
        Assert.True(assets.TryGet(Key("game:pokemon/bulbasaur/palette"), out var palette));

        Assert.True(assets.UseGameRom(Memory.ROM));
        Memory.ROM[(int)(Palette - 0x08000000)] = 0x11;   // the catalog now reads Memory.ROM, not its validated copy
        Assert.Equal(0x11, assets.Read(palette)[0]);
    }

    [Fact]
    public void ARomThatDiffersFromTheValidatedCopyIsRefusedAndTheCopyKept()
    {
        var assets = Install();
        Assert.True(assets.TryGet(Key("game:pokemon/bulbasaur/palette"), out var palette));
        Memory.ROM[(int)(Palette - 0x08000000)] ^= 0xFF;

        Assert.False(assets.UseGameRom(Memory.ROM));
        Assert.Equal(_rom.AsSpan((int)(Palette - 0x08000000), 32).ToArray(), assets.Read(palette));
    }

    [Fact]
    public void AReplacementOfOneSpeciesLeavesASpeciesThatSharesThePictureAlone()
    {
        var assets = Install();
        var mod = TestMods.A;
        byte[] newTiles = [.. Enumerable.Range(0, 4096).Select(i => (byte)(255 - i / 16))];
        ResourceStore.Replace(ModApiMod.RuntimeOf(mod), Key("game:pokemon/ivysaur/front"), GbaFormats.Tiles4bpp, () => newTiles);
        ResourceStore.Replace(ModApiMod.RuntimeOf(mod), Key("game:pokemon/bulbasaur/palette"), GbaFormats.Palette, () => new byte[32]);
        Relocations.Register([("gSpeciesInfo", Table, _rows * (uint)_stride)], [], (_, _) => { });

        var applied = AssetReplacement.ApplyRows(assets);

        Assert.Contains(applied, a => a.Key.ToString() == "game:pokemon/ivysaur/front" && a.Owner == "sdk-test-a");
        Assert.Contains(applied, a => a.Key.ToString() == "game:pokemon/bulbasaur/palette");
        uint ivysaur = Pointer(2, "frontPic");
        Assert.True(NativeMemory.InRange(ivysaur));
        Assert.True(Memory.TryGetSpan(ivysaur, 4, out var header));
        int size = GbaGraphics.Lz77Size(header)!.Value;
        Assert.True(Memory.TryGetSpan(ivysaur, size + size / 8 + 8, out var stream));
        Assert.Equal(newTiles, GbaGraphics.DecompressLz77(stream));
        Assert.Equal(Front, Pointer(1, "frontPic"));
        Assert.True(Memory.TryGetSpan(Pointer(1, "palette"), 32, out var palette));
        Assert.Equal(new byte[32], palette.ToArray());
        Assert.Equal("mod:sdk-test-a", NativeMemory.OwnerOf(ivysaur));
    }

    [Fact]
    public void ASpeciesArtSetIsReplacedPartByPartAndPartsTheModLeavesKeepTheGamesArt()
    {
        // Charmeleon (row 5), named only in this test: the other art style's front picture and palette
        SetPointer(5, "frontPic", Front4);
        SetPointer(5, "palette", Palette4);
        SetPointer(5, "shinyPalette", Palette);
        _rom.CopyTo(Memory.ROM.AsSpan(0));
        var assets = Install();
        var mod = TestMods.B;
        byte[] otherStyle = [.. Enumerable.Range(0, 4096).Select(i => (byte)(i % 7))];
        byte[] otherPalette = [.. Enumerable.Range(0, 32).Select(i => (byte)(0x40 + i))];
        var asked = new List<string>();

        var replaced = assets.ReplaceSpeciesArt(mod, "SPECIES_CHARMELEON", part =>
        {
            asked.Add(part);
            return part switch { "front" => () => otherStyle, "palette" => () => otherPalette, _ => null };
        });
        Relocations.Register([("gSpeciesInfo", Table, _rows * (uint)_stride)], [], (_, _) => { });
        var applied = AssetReplacement.ApplyRows(assets);

        Assert.Equal(["front", "palette", "shiny-palette"], asked);
        Assert.Equal([Key("game:pokemon/charmeleon/front"), Key("game:pokemon/charmeleon/palette")], replaced);
        Assert.Contains(applied, a => a.Key == Key("game:pokemon/charmeleon/front") && a.Owner == "sdk-test-b");
        Assert.True(Memory.TryGetSpan(Pointer(5, "frontPic"), 4, out var header));
        Assert.True(Memory.TryGetSpan(Pointer(5, "frontPic"), GbaGraphics.Lz77Size(header)!.Value + 1024, out var stream));
        Assert.Equal(otherStyle, GbaGraphics.DecompressLz77(stream));
        Assert.True(Memory.TryGetSpan(Pointer(5, "palette"), 32, out var palette));
        Assert.Equal(otherPalette, palette.ToArray());
        Assert.Equal(Palette, Pointer(5, "shinyPalette")); // the part the mod left keeps the game's
        Assert.Throws<KeyNotFoundException>(() => assets.ReplaceSpeciesArt(mod, "SPECIES_NOT_A_SPECIES", _ => null));
    }

    [Fact]
    public void AReplacementOfTheWrongSizeIsRefusedWithTheReasonAndTheOriginalKept()
    {
        var assets = Install();
        var mod = TestMods.A;
        ResourceStore.Replace(ModApiMod.RuntimeOf(mod), Key("game:pokemon/charmander/front"), GbaFormats.Tiles4bpp, () => new byte[2048]);
        ResourceStore.Replace(ModApiMod.RuntimeOf(mod), Key("game:pokemon/charmander/palette"), GbaFormats.Palette, () => new byte[512]);
        Relocations.Register([("gSpeciesInfo", Table, _rows * (uint)_stride)], [], (_, _) => { });
        var warnings = new List<string>();
        AssetReplacement.Install(assets, SdkTestHost.View(new ExampleModTests.EverythingSurface()), _ => { }, warnings.Add);

        Assert.DoesNotContain(AssetReplacement.ApplyRows(assets), a => a.Key.Name.StartsWith("pokemon/charmander/", StringComparison.Ordinal));
        Assert.Equal(Front4, Pointer(4, "frontPic"));
        Assert.Equal(Palette4, Pointer(4, "palette"));
        Assert.Contains(warnings, w => w.Contains("game:pokemon/charmander/front") && w.Contains("2048 bytes") && w.Contains("4096 bytes"));
        Assert.Contains(warnings, w => w.Contains("256 colours") && w.Contains("has 16"));
    }

    [Fact]
    public void AContentKeyedReplacementIsWrittenOverWhatTheGameDecompressedOnlyWhenItFits()
    {
        var assets = Install();
        var mod = TestMods.A;
        const uint destination = 0x02010000;
        byte[] decoded = [.. Enumerable.Range(0, 64).Select(i => (byte)(i * 7))];
        byte[] replacement = [.. Enumerable.Range(0, 64).Select(i => (byte)(i + 1))];
        uint source = 0x08190000;
        GbaGraphics.CompressLz77(decoded).CopyTo(Memory.ROM.AsSpan((int)(source - 0x08000000)));
        ResourceStore.Replace(ModApiMod.RuntimeOf(mod), ResourceStore.ContentKey(decoded), GbaFormats.Tiles4bpp, () => replacement);
        var warnings = new List<string>();
        AssetReplacement.ServeContentKeys(warnings.Add);

        void Game() => decoded.CopyTo(Memory.EWRAM, (int)(destination & 0x3FFFF));
        AssetReplacement.OnDecompress(source, destination, Game, assets);
        Assert.Equal(replacement, Memory.EWRAM.AsSpan((int)(destination & 0x3FFFF), 64).ToArray());

        // A claim of the wrong size: the game's own bytes stay, and it is reported once
        byte[] other = [.. Enumerable.Range(0, 64).Select(i => (byte)(i * 3))];
        GbaGraphics.CompressLz77(other).CopyTo(Memory.ROM.AsSpan((int)(source - 0x08000000)));
        ResourceStore.Replace(ModApiMod.RuntimeOf(mod), ResourceStore.ContentKey(other), GbaFormats.Tiles4bpp, () => new byte[32]);
        void Other() => other.CopyTo(Memory.EWRAM, (int)(destination & 0x3FFFF));
        AssetReplacement.OnDecompress(source, destination, Other, assets);
        AssetReplacement.OnDecompress(source, destination, Other, assets);
        Assert.Equal(other, Memory.EWRAM.AsSpan((int)(destination & 0x3FFFF), 64).ToArray());
        Assert.Single(warnings);
    }

    [Fact]
    public void RowHelpersPlacePicturesAtTheSizeTheGameDecompressesAndRefuseOthers()
    {
        Install();
        var mod = TestMods.A;
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:one-frame"), GbaFormats.Tiles4bpp, () => _tiles[..2048]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:wrong"), GbaFormats.Tiles4bpp, () => new byte[1000 * 32]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:palette"), GbaFormats.Palette, () => new byte[32]);
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:wide-palette"), GbaFormats.Palette, () => new byte[512]);
        var row = NewSpeciesRow();

        row.FrontPic(Key("sdk-test-a:one-frame")).BackPic(Key("sdk-test-a:one-frame")).Palette(Key("sdk-test-a:palette"));

        Assert.True(Memory.TryGetSpan(row.GetPointer("frontPic"), 4, out var header));
        Assert.Equal(4096, GbaGraphics.Lz77Size(header));
        Assert.True(Memory.TryGetSpan(row.GetPointer("backPic"), 4, out var back));
        Assert.Equal(2048, GbaGraphics.Lz77Size(back));
        Assert.Contains("decompresses 4096 bytes", Assert.Throws<InvalidOperationException>(() => NewSpeciesRow().FrontPic(Key("sdk-test-a:wrong"))).Message);
        Assert.Contains("has 16", Assert.Throws<InvalidOperationException>(() => NewSpeciesRow().Palette(Key("sdk-test-a:wide-palette"))).Message);
        Assert.Contains("SpeciesInfo.frontPic", Assert.Throws<InvalidOperationException>(() => NewSpeciesRow().FrontPic(Key("sdk-test-a:missing"))).Message);
    }

    [Fact]
    public void AShinyPaletteFromATruecolourPictureFollowsTheFrontPicturesIndices()
    {
        Install();
        var mod = TestMods.A;
        uint red = 0xFFF80000, green = 0xFF00F800, blue = 0xFF0000F8, gold = 0xFFF8F800;
        uint[] normal = [.. Enumerable.Range(0, 64).Select(i => i < 8 ? 0u : i % 2 == 0 ? red : green)];
        uint[] shiny = [.. normal.Select(c => c == red ? blue : c == green ? gold : c)];
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:front"), GbaFormats.Png, () => PngWriter.Rgba(8, 8, normal));
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:shiny"), GbaFormats.Png, () => PngWriter.Rgba(8, 8, shiny));
        uint[] clash = [.. shiny];
        clash[10] = red;
        ResourceStore.Add(ModApiMod.RuntimeOf(mod), Key("sdk-test-a:clash"), GbaFormats.Png, () => PngWriter.Rgba(8, 8, clash));

        var row = NewSpeciesRow().ShinyPalette(Key("sdk-test-a:shiny"), Key("sdk-test-a:front"));

        Assert.True(Memory.TryGetSpan(row.GetPointer("shinyPalette"), 32, out var palette));
        // index 1 is red in front (first after transparent), index 2 green: blue and gold in the shiny palette
        Assert.Equal((ushort)(31 << 10), BinaryPrimitives.ReadUInt16LittleEndian(palette[2..]));
        Assert.Equal((ushort)(31 | 31 << 5), BinaryPrimitives.ReadUInt16LittleEndian(palette[4..]));
        Assert.Contains("two colours", Assert.Throws<InvalidOperationException>(() => NewSpeciesRow().ShinyPalette(Key("sdk-test-a:clash"), Key("sdk-test-a:front"))).Message);
    }

    private RowWriter NewSpeciesRow() => new(_descriptor.Struct("SpeciesInfo"), new byte[_stride], new NativeContext(_descriptor), "species");

    private uint Pointer(uint row, string field) =>
        BinaryPrimitives.ReadUInt32LittleEndian(Memory.ROM.AsSpan((int)(Table - 0x08000000 + row * _stride + _descriptor.Struct("SpeciesInfo")[field].Offset)));

    /// <summary>A row context that places data in native memory, for the row helpers outside a registry.</summary>
    private sealed class NativeContext(GameApiDescriptor descriptor) : IRowContext
    {
        public GameApiDescriptor Descriptor => descriptor;

        public string ModId => "sdk-test-a";

        public uint Resolve(string kind, ContentRef reference) => throw new NotSupportedException();

        public byte[] ReadRow(string kind, ContentRef row) => throw new NotSupportedException();

        public uint Place(ReadOnlySpan<byte> data, int alignment)
        {
            uint address = NativeMemory.Allocate(Math.Max(1, data.Length), "mod:sdk-test-a", alignment);
            NativeMemory.TryGetSpan(address, data.Length, out var span);
            data.CopyTo(span);
            return address;
        }

        public byte[] EncodeText(string text) => throw new NotSupportedException();
    }
}
