using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Maps;

/// <summary>
/// A tileset a mod adds, drawn by the game's own map renderer: 4bpp tiles, up to 16 colours per palette, metatiles of eight tile
/// entries each (four on the bottom layer, four on the top) and each metatile's attributes (behaviour and layer type). A primary
/// tileset fills the first part of BG VRAM and palettes, a secondary one the rest; the platform checks each against the build's split
/// (<c>NUM_TILES_IN_PRIMARY</c>, <c>NUM_METATILES_IN_PRIMARY</c>, <c>NUM_PALS_IN_PRIMARY</c>) when the game starts.
/// </summary>
public sealed class TilesetBuilder
{
    internal TilesetBuilder(ContentKey key, bool secondary)
    {
        Key = key;
        IsSecondary = secondary;
    }

    /// <summary>The tileset's key, <c>mod-id:name</c>; maps name it in <see cref="MapBuilder.Tilesets"/>.</summary>
    public ContentKey Key { get; }

    /// <summary>Whether it is a secondary tileset.</summary>
    public bool IsSecondary { get; }

    internal ModKey? TilesResource { get; private set; }
    internal byte[]? TileBytes { get; private set; }
    internal Dictionary<int, ModKey> PaletteResources { get; } = [];
    internal Dictionary<int, ushort[]> PaletteColours { get; } = [];
    internal List<(ushort[] Tiles, ushort Attributes)> Metatiles { get; } = [];

    /// <summary>The tiles: a resource (<c>gba-4bpp</c>, or a PNG the platform converts) of 8x8 tiles in order.</summary>
    public TilesetBuilder Tiles(ModKey resource) { TilesResource = resource; TileBytes = null; return this; }

    /// <summary>The tiles as 4bpp bytes, 32 per tile.</summary>
    public TilesetBuilder Tiles(byte[] tiles4bpp)
    {
        ArgumentNullException.ThrowIfNull(tiles4bpp);
        if (tiles4bpp.Length == 0 || tiles4bpp.Length % 32 != 0) throw new ArgumentException($"{Key}: 4bpp tiles are 32 bytes each; {tiles4bpp.Length} bytes is not whole tiles.", nameof(tiles4bpp));
        (TileBytes, TilesResource) = (tiles4bpp, null);
        return this;
    }

    /// <summary>
    /// One palette (a <c>gba-palette</c> resource of 16 colours, or a PNG's palette). <paramref name="slot"/> is the BG palette it is
    /// loaded into: 0 to <c>NUM_PALS_IN_PRIMARY</c> - 1 for a primary tileset, from <c>NUM_PALS_IN_PRIMARY</c> for a secondary one.
    /// </summary>
    public TilesetBuilder Palette(int slot, ModKey resource) { PaletteResources[slot] = resource; PaletteColours.Remove(slot); return this; }

    /// <summary>One palette as 16 15-bit BGR colours.</summary>
    public TilesetBuilder Palette(int slot, ushort[] colours)
    {
        ArgumentNullException.ThrowIfNull(colours);
        if (colours.Length != 16) throw new ArgumentException($"{Key}: a palette has 16 colours, not {colours.Length}.", nameof(colours));
        PaletteColours[slot] = colours;
        PaletteResources.Remove(slot);
        return this;
    }

    /// <summary>
    /// The next metatile: eight tile entries (tile number in bits 0-9 counted across BG VRAM, so a secondary tileset's first tile is
    /// <c>NUM_TILES_IN_PRIMARY</c>; horizontal flip bit 10, vertical flip bit 11, palette in bits 12-15), bottom layer first, and its
    /// behaviour (<c>MB_</c>) and layer type (0 normal, 1 covered, 2 split). Returns this tileset; the metatile's ID is its index here,
    /// plus <c>NUM_METATILES_IN_PRIMARY</c> for a secondary tileset.
    /// </summary>
    public TilesetBuilder Metatile(ushort[] tiles, int behavior = 0, int layerType = 0)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (tiles.Length != 8) throw new ArgumentException($"{Key}: a metatile has 8 tile entries, not {tiles.Length}.", nameof(tiles));
        if (behavior is < 0 or > 0xFF) throw new ArgumentOutOfRangeException(nameof(behavior), behavior, "A Hoenn metatile behaviour is 0 to 255.");
        if (layerType is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(layerType), layerType, "A layer type is 0 to 15.");
        Metatiles.Add(((ushort[])tiles.Clone(), (ushort)(behavior | layerType << 12)));
        return this;
    }

    /// <summary>A tile entry for <see cref="Metatile"/>.</summary>
    public static ushort Entry(int tile, int palette, bool hflip = false, bool vflip = false)
    {
        if (tile is < 0 or > 0x3FF) throw new ArgumentOutOfRangeException(nameof(tile), tile, "A tile number is 0 to 1023.");
        if (palette is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(palette), palette, "A palette is 0 to 15.");
        return (ushort)(tile | (hflip ? 1 << 10 : 0) | (vflip ? 1 << 11 : 0) | palette << 12);
    }
}

/// <summary>
/// Object-event graphics a mod adds: a sheet of frames shown with the animations, sprite shape and shadow of a base graphics
/// of the same size, and a palette (a base tag or one a mod adds). An object event shows them by the graphics' ID
/// (<c>FIRST_ADDED_OBJ_EVENT_GFX</c> and up), which <see cref="MapObject.Graphics"/> and scripts name by key.
/// </summary>
public sealed class ObjectGraphicsBuilder
{
    internal ObjectGraphicsBuilder(ContentKey key) => Key = key;

    /// <summary>The graphics' key, <c>mod-id:name</c>.</summary>
    public ContentKey Key { get; }

    internal string? LikeName { get; private set; }
    internal ModKey? SheetResource { get; private set; }
    internal byte[]? SheetBytes { get; private set; }
    internal ContentRef? PaletteRef { get; private set; }
    internal bool? Inanimate { get; private set; }

    /// <summary>
    /// The base graphics (<c>OBJ_EVENT_GFX_</c>) whose size, sprite shape, animations, shadow and tracks these use. Its frames are the
    /// ones the animations show, so the sheet has as many frames, in the same order (nine for a walking person: facing down, up and
    /// left, then two walking frames each).
    /// </summary>
    public ObjectGraphicsBuilder Like(string baseGraphics) { LikeName = baseGraphics; return this; }

    /// <summary>The frames: a resource (<c>gba-4bpp</c>, or a PNG) of frames stacked top to bottom, each the base graphics' width and height.</summary>
    public ObjectGraphicsBuilder Frames(ModKey sheet) { SheetResource = sheet; SheetBytes = null; return this; }

    /// <summary>The frames as 4bpp bytes, one frame after another (each frame's 8x8 tiles row by row).</summary>
    public ObjectGraphicsBuilder Frames(byte[] tiles4bpp)
    {
        ArgumentNullException.ThrowIfNull(tiles4bpp);
        (SheetBytes, SheetResource) = (tiles4bpp, null);
        return this;
    }

    /// <summary>The palette: a base palette tag (<c>OBJ_EVENT_PAL_TAG_</c>) or <c>mod-id:name</c> of a palette a mod adds (<see cref="GameMaps.AddObjectPalette(string, ModKey)"/> or <see cref="GameMaps.AddObjectPalette(string, ushort[])"/>).</summary>
    public ObjectGraphicsBuilder Palette(ContentRef palette) { PaletteRef = palette; return this; }

    /// <summary>Whether the object never animates (a sign or a rock), if not as the base graphics.</summary>
    public ObjectGraphicsBuilder Still(bool inanimate = true) { Inanimate = inanimate; return this; }
}
