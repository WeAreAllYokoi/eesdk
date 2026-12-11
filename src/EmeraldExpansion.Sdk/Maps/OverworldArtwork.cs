using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Maps;

/// <summary>
/// A species' map sprite: the overworld graphics followers and visible wild encounters show for it
/// (<c>SpeciesInfo.overworldData</c> and its palettes), set on a species row a mod adds or replaces.
/// </summary>
public static class OverworldArtwork
{
    /// <summary>
    /// Sets the species' overworld graphics: <paramref name="frames"/> (a <c>gba-4bpp</c> resource or PNG of frames stacked top to
    /// bottom) shown with the size, sprite shape, animations and shadow of <paramref name="likeSpecies"/>'s overworld graphics, so the
    /// sheet has as many frames as that species' animations show, in its order; <paramref name="palette"/> and
    /// <paramref name="shinyPalette"/> (16 colours each; the shiny one defaults to the normal one) are loaded as the game loads a
    /// follower's own palette. The frames are uncompressed, whatever the base species' are.
    /// </summary>
    public static IRowWriter SetOverworldArtwork(this IRowWriter row, ContentRef likeSpecies, ModKey frames, ModKey palette, ModKey? shinyPalette = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        string member = $"{row.Struct}.overworldData";
        byte[] sheet = Resolve(frames, GbaFormats.Tiles4bpp, member);
        byte[] normal = Resolve(palette, GbaFormats.Palette, $"{row.Struct}.overworldPalette");
        byte[] shiny = shinyPalette is { } s ? Resolve(s, GbaFormats.Palette, $"{row.Struct}.overworldShinyPalette") : normal;
        foreach (var (colours, what) in new[] { (normal, "palette"), (shiny, "shiny palette") })
            if (colours.Length != 32) throw new InvalidOperationException($"{member}: the {what} has {colours.Length / 2} colours; a map sprite's palette has 16.");

        var descriptor = row.Descriptor;
        var species = descriptor.Struct("SpeciesInfo");
        var info = descriptor.Struct("ObjectEventGraphicsInfo");
        byte[] like = row.ReadRowOf(ExpansionContent.Species, likeSpecies).AsSpan(species["overworldData"].Offset, info.Size).ToArray();
        int width = BitConverter.ToInt16(like, info["width"].Offset), height = BitConverter.ToInt16(like, info["height"].Offset);
        int frameBytes = width * height / 2;
        if (frameBytes <= 0) throw new InvalidOperationException($"{member}: {likeSpecies} has no overworld graphics to be like.");
        if (sheet.Length == 0 || sheet.Length % frameBytes != 0)
            throw new InvalidOperationException($"{member}: {frames} is {sheet.Length} bytes; {likeSpecies}'s frames are {width} x {height} ({frameBytes} bytes each), so the sheet must be whole frames.");

        uint data = row.Place(sheet);
        var image = descriptor.Struct("SpriteFrameImage");
        int count = sheet.Length / frameBytes;
        var images = new byte[image.Size * count];
        for (int f = 0; f < count; f++)
        {
            BitConverter.TryWriteBytes(images.AsSpan(f * image.Size + image["data"].Offset), data + (uint)(f * frameBytes));
            BitConverter.TryWriteBytes(images.AsSpan(f * image.Size + image["size"].Offset), (ushort)frameBytes);
        }

        uint imagesAddress = row.Place(images);
        long tagNone = descriptor.Constant("TAG_NONE"), dynamicTag = descriptor.Constant("OBJ_EVENT_PAL_TAG_DYNAMIC");
        row.Member("overworldData", o => o.Load(like).Set("tileTag", tagNone).Set("paletteTag", dynamicTag).Set("size", frameBytes).Set("compressionMode", 0)
            .SetPointer("images", imagesAddress));
        return row.SetData("overworldPalette", normal).SetData("overworldShinyPalette", shiny);
    }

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
