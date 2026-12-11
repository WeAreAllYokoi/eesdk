using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Assets;

/// <summary>
/// Graphics for content rows: each helper resolves a resource to the format its member needs, checks it fits
/// what the game does with it, and places it. A picture the game decompresses is placed LZ77-compressed; a palette or
/// footprint as it is; an icon as it is, or rlfast-compressed where the build reads that format. Nothing is cut down
/// or padded silently: a resource that does not fit is refused with the reason.
/// <list type="bullet">
/// <item>A picture must decode to the size the game decompresses into for that member: the size of the picture the row
/// holds now (after <see cref="IRowWriter.CopyFrom"/>), or, for a species row with none, <c>MON_PIC_SIZE</c> per frame
/// (<c>MAX_MON_PIC_FRAMES</c> frames in front, one behind). A one-frame front picture is used for both frames.</item>
/// <item>A palette has 16 colours. A truecolour shiny PNG gets its palette from the matching front picture
/// (<see cref="ShinyPalette(IRowWriter, ModKey, ModKey)"/>), so its colours land on the same indices.</item>
/// <item>An icon picks one of the game's shared icon palettes; a PNG icon's colours must be that palette's colours.</item>
/// </list>
/// </summary>
public static class GraphicsRows
{
    /// <summary>A species' front picture (<c>frontPic</c>).</summary>
    public static IRowWriter FrontPic(this IRowWriter row, ModKey key) => row.Picture("frontPic", key, front: true);

    /// <summary>A species' female front picture (<c>frontPicFemale</c>).</summary>
    public static IRowWriter FrontPicFemale(this IRowWriter row, ModKey key) => row.Picture("frontPicFemale", key, front: true);

    /// <summary>A species' back picture (<c>backPic</c>).</summary>
    public static IRowWriter BackPic(this IRowWriter row, ModKey key) => row.Picture("backPic", key, front: false);

    /// <summary>A species' female back picture (<c>backPicFemale</c>).</summary>
    public static IRowWriter BackPicFemale(this IRowWriter row, ModKey key) => row.Picture("backPicFemale", key, front: false);

    /// <summary>A species' palette (<c>palette</c>).</summary>
    public static IRowWriter Palette(this IRowWriter row, ModKey key) => row.SetData("palette", Palette16(key, $"{row.Struct}.palette"));

    /// <summary>A species' shiny palette (<c>shinyPalette</c>) from an indexed PNG or a preconverted palette.</summary>
    public static IRowWriter ShinyPalette(this IRowWriter row, ModKey key) => row.SetData("shinyPalette", Palette16(key, $"{row.Struct}.shinyPalette"));

    /// <summary>
    /// A species' shiny palette from a shiny picture drawn like <paramref name="matchingFront"/>: each palette index of the
    /// front picture takes the colour the shiny picture has at the same pixels. Both must be PNGs of the same size, and every
    /// index must map to one colour.
    /// </summary>
    public static IRowWriter ShinyPalette(this IRowWriter row, ModKey shiny, ModKey matchingFront) =>
        row.SetData("shinyPalette", PairedPalette(matchingFront, shiny, $"{row.Struct}.shinyPalette"));

    /// <summary>A species' icon (<c>iconSprite</c>) and which shared icon palette it uses (<c>iconPalIndex</c>).</summary>
    public static IRowWriter Icon(this IRowWriter row, ModKey key, int iconPalette) => row.IconMember("iconSprite", "iconPalIndex", key, iconPalette);

    /// <summary>A species' female icon (<c>iconSpriteFemale</c>, <c>iconPalIndexFemale</c>).</summary>
    public static IRowWriter IconFemale(this IRowWriter row, ModKey key, int iconPalette) => row.IconMember("iconSpriteFemale", "iconPalIndexFemale", key, iconPalette);

    /// <summary>A species' footprint (<c>footprint</c>): a preconverted 16x16 1bpp footprint (<see cref="GameAssets.Footprint1bpp"/>).</summary>
    public static IRowWriter Footprint(this IRowWriter row, ModKey key)
    {
        byte[] bytes = Resolve(key, GameAssets.Footprint1bpp, $"{row.Struct}.footprint");
        return bytes.Length == GameAssets.FootprintBytes
            ? row.SetData("footprint", bytes)
            : throw new InvalidOperationException($"{row.Struct}.footprint: {key} is {bytes.Length} bytes; a footprint is {GameAssets.FootprintBytes} (16x16 at 1bpp).");
    }

    /// <summary>An item's icon (<c>iconPic</c>): the same size as the icon the row holds now.</summary>
    public static IRowWriter ItemIcon(this IRowWriter row, ModKey key) => row.Picture("iconPic", key, front: false);

    /// <summary>An item's icon palette (<c>iconPalette</c>).</summary>
    public static IRowWriter ItemIconPalette(this IRowWriter row, ModKey key) => row.SetData("iconPalette", Palette16(key, $"{row.Struct}.iconPalette"));

    /// <summary>
    /// A trainer picture's front picture and palette (<c>TrainerPicInfo.frontPic</c>): the row's front record, copied with
    /// its image and palette replaced, so the animation and mugshot placement of the picture it was copied from are kept.
    /// The image must be the size of the copied one.
    /// </summary>
    public static IRowWriter TrainerFront(this IRowWriter row, ModKey image, ModKey palette)
    {
        var record = row.Descriptor.Struct("TrainerFrontPicInfo");
        uint current = row.GetPointer("frontPic");
        if (current == 0)
        {
            throw new InvalidOperationException($"{row.Struct}.frontPic: copy the row from a trainer picture first; its record gives the animation and the picture size.");
        }

        byte[] bytes = new byte[record.Size];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Guest.Memory.Read8(current + (uint)i);
        }

        uint copiedImage = BitConverter.ToUInt32(bytes, record["imageData"].Offset);
        int expected = DecodedSizeAt(row, copiedImage);
        byte[] tiles = Tiles(image, expected, 0, $"{row.Struct}.frontPic->imageData");
        BitConverter.GetBytes(row.Place(GbaGraphics.CompressLz77(tiles))).CopyTo(bytes, record["imageData"].Offset);
        BitConverter.GetBytes(row.Place(Palette16(palette, $"{row.Struct}.frontPic->paletteData"))).CopyTo(bytes, record["paletteData"].Offset);
        return row.SetPointer("frontPic", row.Place(bytes));
    }

    /// <summary>
    /// A trainer picture's back sprite and palette (<c>TrainerPicInfo.backPic</c>): the row's back record, copied with its frame
    /// image (<c>image.data</c>, raw 4bpp tiles the game does not decompress) and palette replaced, so the coordinates, frame size and
    /// animation of the picture it was copied from are kept. The image must be the copied frame image's size (<c>image.size</c>).
    /// </summary>
    public static IRowWriter TrainerBack(this IRowWriter row, ModKey image, ModKey palette)
    {
        var record = row.Descriptor.Struct("TrainerBackPicInfo");
        var frame = row.Descriptor.Struct("SpriteFrameImage");
        uint current = row.GetPointer("backPic");
        if (current == 0)
        {
            throw new InvalidOperationException($"{row.Struct}.backPic: copy the row from a trainer picture first; its record gives the coordinates, animation and frame size.");
        }

        byte[] bytes = new byte[record.Size];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Guest.Memory.Read8(current + (uint)i);
        }

        int frameAt = record["image"].Offset;
        int expected = BitConverter.ToUInt16(bytes, frameAt + frame["size"].Offset);
        byte[] tiles = Resolve(image, GbaFormats.Tiles4bpp, $"{row.Struct}.backPic->image.data");
        if (tiles.Length != expected)
        {
            throw new InvalidOperationException($"{row.Struct}.backPic->image.data: {image} is {tiles.Length} bytes of 4bpp tiles; the copied back sprite's frames are {expected} bytes. Draw it at that size.");
        }

        BitConverter.GetBytes(row.Place(tiles)).CopyTo(bytes, frameAt + frame["data"].Offset);
        BitConverter.GetBytes(row.Place(Palette16(palette, $"{row.Struct}.backPic->paletteData"))).CopyTo(bytes, record["paletteData"].Offset);
        return row.SetPointer("backPic", row.Place(bytes));
    }

    /// <summary>
    /// A species' map palettes (<c>overworldPalette</c>, <c>overworldShinyPalette</c>, <c>overworldPaletteFemale</c>,
    /// <c>overworldShinyPaletteFemale</c>), 16 colours each, used by followers and overworld Pokémon. A palette left null keeps
    /// what the row has.
    /// </summary>
    public static IRowWriter OverworldPalettes(this IRowWriter row, ModKey normal, ModKey? shiny = null, ModKey? female = null, ModKey? shinyFemale = null)
    {
        row.SetData("overworldPalette", Palette16(normal, $"{row.Struct}.overworldPalette"));
        foreach (var (field, key) in (ReadOnlySpan<(string, ModKey?)>)[("overworldShinyPalette", shiny), ("overworldPaletteFemale", female), ("overworldShinyPaletteFemale", shinyFemale)])
        {
            if (key is { } palette)
            {
                row.SetData(field, Palette16(palette, $"{row.Struct}.{field}"));
            }
        }

        return row;
    }

    private static IRowWriter Picture(this IRowWriter row, string field, ModKey key, bool front)
    {
        uint current = row.GetPointer(field);
        long frameSize = row.Descriptor.Constant("MON_PIC_SIZE");
        int expected = current != 0 ? DecodedSizeAt(row, current)
            : row.Struct == "SpeciesInfo" ? checked((int)(frameSize * (front ? row.Descriptor.Constant("MAX_MON_PIC_FRAMES") : 1)))
            : throw new InvalidOperationException($"{row.Struct}.{field}: copy the row first; the picture it holds gives the size the game decompresses.");
        byte[] tiles = Tiles(key, expected, front && row.Struct == "SpeciesInfo" ? (int)frameSize : 0, $"{row.Struct}.{field}");
        return row.SetData(field, GbaGraphics.CompressLz77(tiles));
    }

    private static IRowWriter IconMember(this IRowWriter row, string field, string paletteField, ModKey key, int iconPalette)
    {
        string member = $"{row.Struct}.{field}";
        if (iconPalette is < 0 or > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(iconPalette), $"{member}: icon palette {iconPalette} is not an index.");
        }

        if (SdkHost.Mod.Resources.TryGetSource(key, out var source) && source.Format == GbaFormats.Png && GameAssets.Current?.IconPalettes is { } palettes)
        {
            CheckIconColours(key, source.Read(), palettes + (uint)(iconPalette * GameAssets.PaletteBytes), member, iconPalette);
        }

        byte[] tiles = Resolve(key, GbaFormats.Tiles4bpp, member);
        if (tiles.Length == GameAssets.IconBytes / 2)
        {
            tiles = [.. tiles, .. tiles];
        }

        if (tiles.Length != GameAssets.IconBytes)
        {
            throw new InvalidOperationException($"{member}: {key} is {tiles.Length} bytes of tiles; an icon is two 32x32 frames ({GameAssets.IconBytes} bytes) or one (32x32, used for both).");
        }

        byte[] data = GameAssets.CompressesIcons(row.Descriptor)
            ? RlFast.Compress(tiles, GameAssets.IconBytes / 2)
            : tiles;
        return row.SetData(field, data).Set(paletteField, iconPalette);
    }

    private static byte[] Tiles(ModKey key, int expected, int frameSize, string member)
    {
        byte[] tiles = Resolve(key, GbaFormats.Tiles4bpp, member);
        if (frameSize > 0 && tiles.Length == frameSize && expected == 2 * frameSize)
        {
            tiles = [.. tiles, .. tiles];
        }

        return tiles.Length == expected ? tiles
            : throw new InvalidOperationException($"{member}: {key} is {tiles.Length} bytes of 4bpp tiles; the game decompresses {expected} bytes into its buffer for this picture ({expected / 32} tiles). Draw it at that size.");
    }

    private static byte[] Palette16(ModKey key, string member)
    {
        byte[] palette = Resolve(key, GbaFormats.Palette, member);
        return palette.Length == GameAssets.PaletteBytes ? palette
            : throw new InvalidOperationException($"{member}: {key} has {palette.Length / 2} colours; this palette has 16. Use at most 16 colours (index 0 is transparent).");
    }

    private static byte[] PairedPalette(ModKey front, ModKey shiny, string member)
    {
        var normal = DecodePng(front, member);
        var other = DecodePng(shiny, member);
        if (normal.Width != other.Width || normal.Height != other.Height)
        {
            throw new InvalidOperationException($"{member}: {shiny} is {other.Width}x{other.Height} and {front} is {normal.Width}x{normal.Height}; a shiny picture is drawn over the same pixels.");
        }

        if (normal.MaxIndexUsed >= 16)
        {
            throw new InvalidOperationException($"{member}: {front} uses more than 16 colours.");
        }

        var colours = new uint?[16];
        for (int i = 0; i < normal.Indices.Length; i++)
        {
            int index = normal.Indices[i];
            uint colour = other.Palette[other.Indices[i]];
            if (colours[index] is { } seen && seen != colour)
            {
                throw new InvalidOperationException($"{member}: palette index {index} of {front} is two colours in {shiny} (pixel {i % normal.Width}, {i / normal.Width}); every colour of the front picture must change to one colour.");
            }

            colours[index] = colour;
        }

        uint[] palette = [.. Enumerable.Range(0, 16).Select(i => colours[i] ?? (i < normal.Palette.Length ? normal.Palette[i] : 0xFF000000u))];
        return GbaGraphics.EncodePalette(new IndexedImage(1, 1, [15], palette));
    }

    private static void CheckIconColours(ModKey key, byte[] png, uint paletteAddress, string member, int iconPalette)
    {
        IndexedImage image;
        try
        {
            image = Png.Decode(png);
        }
        catch (InvalidDataException e)
        {
            throw new InvalidOperationException($"{member}: {key}: {e.Message}", e);
        }

        foreach (int index in image.Indices.Distinct().Where(i => i != 0).Order())
        {
            ushort game = Guest.Memory.Read16(paletteAddress + (uint)(index * 2));
            uint colour = index < image.Palette.Length ? image.Palette[index] : 0;
            int bgr = (int)((colour >> 19) & 0x1F) | (int)((colour >> 11) & 0x1F) << 5 | (int)((colour >> 3) & 0x1F) << 10;
            if ((game & 0x7FFF) != bgr)
            {
                throw new InvalidOperationException($"{member}: {key} uses colour #{colour & 0xFFFFFF:X6} at index {index}, but icon palette {iconPalette} has BGR 0x{game & 0x7FFF:X4} there. Icons share the game's icon palettes: draw the icon with icon palette {iconPalette}'s colours, in its order.");
            }
        }
    }

    private static IndexedImage DecodePng(ModKey key, string member)
    {
        if (!SdkHost.Mod.Resources.TryGetSource(key, out var source))
        {
            throw new InvalidOperationException($"{member}: no resource is registered as {key}.");
        }

        if (source.Format != GbaFormats.Png)
        {
            throw new InvalidOperationException($"{member}: {key} is {source.Format}; matching a shiny picture to its front picture needs both as PNG.");
        }

        try
        {
            return Png.Decode(source.Read());
        }
        catch (InvalidDataException e)
        {
            throw new InvalidOperationException($"{member}: {key}: {e.Message}", e);
        }
    }

    private static int DecodedSizeAt(IRowWriter row, uint pointer) => GameAssets.DecodedSize(Guest.Memory.Read32(pointer), row.Descriptor.Constant("SMOL_IMAGE_SIZE_MULTIPLIER"));

    private static byte[] Resolve(ModKey key, string format, string member)
    {
        try
        {
            return SdkHost.Mod.Resources.Resolve(key, format).Bytes;
        }
        catch (Exception e) when (e is KeyNotFoundException or NotSupportedException or InvalidDataException)
        {
            throw new InvalidOperationException($"{member}: {e.Message}", e);
        }
    }
}
