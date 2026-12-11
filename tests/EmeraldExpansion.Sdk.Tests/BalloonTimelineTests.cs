using System.Buffers.Binary;
using System.IO.Compression;
using ADMG101.ModApi;
using ADMG101.ModApi.Presentation;
using ADMG101.ModApi.Resources;
using EmeraldExpansion.Sdk.Travel;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Pure unit tests for <see cref="BalloonTimeline"/>, <see cref="CloudEdgeArt"/>, <see cref="BalloonJourney"/> PNG
/// validation/splitting, and <see cref="TravelServiceHub"/> safety without a running game.
/// </summary>
public sealed class BalloonTimelineTests
{
    [Fact]
    public void TakeOffReachesFullZoomCoverAndWhiteFadeInOrder()
    {
        var start = BalloonTimeline.SampleTakeOff(0);
        Assert.Equal(0f, start.Altitude);
        Assert.Equal(0f, start.ZoomOut);
        Assert.Equal(0f, start.CoverIn);
        Assert.Equal((byte)0, start.FadeAlpha);
        Assert.False(start.PlayerInside);

        // During hop, player moves behind basket front after t > 0.6 (mockup frame 36 -> game frame 108)
        Assert.False(BalloonTimeline.SampleTakeOff(105).PlayerInside);
        Assert.True(BalloonTimeline.SampleTakeOff(111).PlayerInside);

        // Seated bounce at mockup frames 40..42 (game frames 120..128)
        var land = BalloonTimeline.SampleTakeOff(120);
        Assert.True(land.IsSeated);
        Assert.Equal(1, land.BasketDip);
        Assert.Equal(2, land.PlayerBounce);

        // Clouds start sliding in at mockup frame 46 (game frame 138) and are fully in by zoom start (mockup frame 70 / game frame 210)
        Assert.Equal(0f, BalloonTimeline.SampleTakeOff(138).CoverIn);
        Assert.Equal(1f, BalloonTimeline.SampleTakeOff(210).CoverIn);
        Assert.Equal(0f, BalloonTimeline.SampleTakeOff(210).ZoomOut);

        // Mid-flight: ascending, zooming out, clouds in, not fading yet
        var mid = BalloonTimeline.SampleTakeOff(360); // mockup frame 120
        Assert.True(mid.Altitude > 50f);
        Assert.True(mid.ZoomOut is > 0.05f and < BalloonTimeline.MaxZoomOut);
        Assert.Equal(1f, mid.CoverIn);
        Assert.Equal((byte)0, mid.FadeAlpha);

        // Zoom reaches 0.25 at mockup frame 165 (game frame 495); fade reaches 255 at mockup frame 170 (game frame 510)
        Assert.Equal(BalloonTimeline.MaxZoomOut, BalloonTimeline.SampleTakeOff(495).ZoomOut);
        Assert.Equal((byte)255, BalloonTimeline.SampleTakeOff(510).FadeAlpha);

        // Final frame holds full white, full zoom, full cover
        var end = BalloonTimeline.SampleTakeOff(BalloonTimeline.TakeOffTotalFrames - 1);
        Assert.Equal(BalloonTimeline.MaxZoomOut, end.ZoomOut);
        Assert.Equal(1f, end.CoverIn);
        Assert.Equal((byte)255, end.FadeAlpha);
    }

    [Fact]
    public void ArrivalReversesTakeOffFromWhiteZoomedOutToGround()
    {
        var start = BalloonTimeline.SampleArrival(0);
        Assert.Equal(180f, start.Altitude, precision: 2);
        Assert.Equal(BalloonTimeline.MaxZoomOut, start.ZoomOut);
        Assert.Equal(1f, start.CoverIn);
        Assert.Equal((byte)255, start.FadeAlpha);
        Assert.True(start.PlayerInside);

        // Fade finishes by mockup frame 18 (game frame 54) while still zoomed out
        var afterFade = BalloonTimeline.SampleArrival(54);
        Assert.Equal((byte)0, afterFade.FadeAlpha);
        Assert.Equal(BalloonTimeline.MaxZoomOut, afterFade.ZoomOut);
        Assert.Equal(1f, afterFade.CoverIn);

        // Touchdown at mockup frame 110 (game frame 330): altitude 0, basket dip 1
        var touchdown = BalloonTimeline.SampleArrival(330);
        Assert.Equal(0f, touchdown.Altitude);
        Assert.Equal(1, touchdown.BasketDip);

        // Zoom finishes at mockup frame 112 (game frame 336), then clouds slide out over 24 mockup frames (72 game frames)
        Assert.Equal(0f, BalloonTimeline.SampleArrival(336).ZoomOut);
        Assert.Equal(1f, BalloonTimeline.SampleArrival(336).CoverIn);
        Assert.True(BalloonTimeline.SampleArrival(372).CoverIn is > 0f and < 1f);
        Assert.Equal(0f, BalloonTimeline.SampleArrival(408).CoverIn);

        // Hop out: player leaves basket interior at t >= 0.4 (mockup frame 126 -> game frame 378)
        Assert.True(BalloonTimeline.SampleArrival(375).PlayerInside);
        Assert.False(BalloonTimeline.SampleArrival(378).PlayerInside);

        // Final frame: on ground, no zoom, no cover, no fade
        var end = BalloonTimeline.SampleArrival(BalloonTimeline.ArrivalTotalFrames - 1);
        Assert.Equal(0f, end.Altitude);
        Assert.Equal(0f, end.ZoomOut);
        Assert.Equal(0f, end.CoverIn);
        Assert.Equal((byte)0, end.FadeAlpha);
        Assert.True(end.HasLanded);
        Assert.False(end.PlayerInside);
    }

    [Fact]
    public void BuiltInCloudEdgePngDecodesTo64x24()
    {
        var image = Png.Decode(CloudEdgeArt.PngBytes);
        Assert.Equal(64, image.Width);
        Assert.Equal(24, image.Height);
        Assert.True(image.Palette.Length >= 4);

        // Row 0 lies on the cover side, so it is opaque; the bottom row has gaps between the hanging puffs
        Assert.All(Enumerable.Range(0, 64), x => Assert.NotEqual(0, image.Indices[x]));
        Assert.Contains(Enumerable.Range(0, 64), x => image.Indices[23 * 64 + x] == 0);
    }

    [Fact]
    public void DecodePngValidatesDimensionsAndSplitsByFrontMask()
    {
        var key = ModKey.Of("balloon-mod", "strip");
        var frontKey = ModKey.Of("balloon-mod", "front");
        byte[] mask = MakePng(64, 96, (x, y) => y >= 83);

        // Wrong dimensions rejected
        byte[] wrongSize = MakeSolidPng(64, 64, 255, 0, 0, 255);
        Assert.Throws<InvalidDataException>(() => BalloonJourney.DecodePng(wrongSize, mask, new BalloonArt(key, frontKey, FrameCount: 1)));

        // Valid 2-frame horizontal strip (128x96) decodes and splits into 64x64 top + 64x32 mid-back + 64x32 basket-front
        byte[] validStrip = MakeSolidPng(128, 96, 240, 80, 60, 255);
        var decoded = BalloonJourney.DecodePng(validStrip, mask, new BalloonArt(key, frontKey, FrameCount: 2));
        Assert.Equal(2048, decoded.TopFrame.Length);
        Assert.Equal(1024, decoded.MidBackFrame.Length);
        Assert.Equal(1024, decoded.BasketFrontFrame.Length);
        Assert.Equal(32, decoded.Palette32.Length);

        // Unmarked lower pixel (0, 64) -> tile (0, 0) pixel (0, 0) -> byte 0, low nibble
        Assert.NotEqual(0, decoded.MidBackFrame[0] & 0x0F);
        Assert.Equal(0, decoded.BasketFrontFrame[0] & 0x0F);

        // Marked lower pixel (0, 88) -> tile (0, 3) pixel (0, 0) -> byte 24 * 32 = 768, low nibble
        Assert.NotEqual(0, decoded.BasketFrontFrame[768] & 0x0F);
        Assert.Equal(0, decoded.MidBackFrame[768] & 0x0F);
    }

    [Fact]
    public void DecodePngShowsOnlyTheFirstFrame()
    {
        var key = ModKey.Of("balloon-mod", "first-frame");
        var frontKey = ModKey.Of("balloon-mod", "first-frame-mask");

        // Frame 0 is opaque only in rows 20..95; frame 1 is opaque only in rows 0..50
        byte[] strip = MakePng(128, 96, (x, y) => !(x == 0 && y == 0) && (x < 64 ? y >= 20 : y <= 50));
        byte[] mask = MakePng(64, 96, (x, y) => y >= 83);
        var decoded = BalloonJourney.DecodePng(strip, mask, new BalloonArt(key, frontKey, FrameCount: 2));

        // Basket front (rows 83..95 of frame 0) has non-zero tile data; frame 0's top tile row (rows 0..7: 8 tiles) is empty
        Assert.Contains(decoded.BasketFrontFrame, b => b != 0);
        Assert.All(decoded.TopFrame.AsSpan(0, 8 * 32).ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void DecodePngRejectsWrongSizeFrontMask()
    {
        var key = ModKey.Of("balloon-mod", "strip");
        var frontKey = ModKey.Of("balloon-mod", "front");
        byte[] strip = MakeSolidPng(64, 96, 240, 80, 60, 255);
        byte[] wrongMask = MakeSolidPng(64, 64, 255, 255, 255, 255);
        Assert.Throws<InvalidDataException>(() => BalloonJourney.DecodePng(strip, wrongMask, new BalloonArt(key, frontKey)));
    }

    [Fact]
    public void DecodePngRejectsFrontMaskMarkingUpperRows()
    {
        var key = ModKey.Of("balloon-mod", "strip");
        var frontKey = ModKey.Of("balloon-mod", "front");
        byte[] strip = MakeSolidPng(64, 96, 240, 80, 60, 255);
        byte[] badMask = MakePng(64, 96, (x, y) => y == 63);
        Assert.Throws<InvalidDataException>(() => BalloonJourney.DecodePng(strip, badMask, new BalloonArt(key, frontKey)));
    }

    [Fact]
    public void TravelServiceHubReturnsNoneSafelyWithoutBoundMachine()
    {
        TravelServiceHub.ResetForTests();
        var effect = TravelServiceHub.Instance.Current();
        Assert.Equal(PictureEffect.None, effect);
        Assert.True(effect.IsNone);
    }

    private static byte[] MakeSolidPng(int width, int height, byte r, byte g, byte b, byte a) =>
        MakePng(width, height, (x, y) => !(x == 0 && y == 0), r, g, b, a);

    // Pixel (0,0) is left transparent by every caller so Png.Decode assigns index 0 to transparent
    private static byte[] MakePng(int width, int height, Func<int, int, bool> opaque, byte r = 240, byte g = 80, byte b = 60, byte a = 255)
    {
        byte[] raw = new byte[height * (1 + width * 4)];
        for (int y = 0; y < height; y++)
        {
            int row = y * (1 + width * 4);
            raw[row] = 0;
            for (int x = 0; x < width; x++)
            {
                int p = row + 1 + x * 4;
                bool transparent = !opaque(x, y);
                raw[p] = transparent ? (byte)0 : r;
                raw[p + 1] = transparent ? (byte)0 : g;
                raw[p + 2] = transparent ? (byte)0 : b;
                raw[p + 3] = transparent ? (byte)0 : a;
            }
        }

        using var ms = new MemoryStream();
        ms.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8;
        ihdr[9] = 6;
        WriteChunk(ms, "IHDR"u8, ihdr);

        byte[] compressed;
        using (var idat = new MemoryStream())
        {
            using (var zlib = new ZLibStream(idat, CompressionLevel.Fastest, leaveOpen: true))
                zlib.Write(raw);
            compressed = idat.ToArray();
        }

        WriteChunk(ms, "IDAT"u8, compressed);
        WriteChunk(ms, "IEND"u8, []);
        return ms.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> body)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(buf, body.Length);
        output.Write(buf);
        output.Write(type);
        output.Write(body);

        uint crc = 0xFFFFFFFFu;
        foreach (byte b in type) crc = StepCrc(crc, b);
        foreach (byte b in body) crc = StepCrc(crc, b);
        BinaryPrimitives.WriteUInt32BigEndian(buf, crc ^ 0xFFFFFFFFu);
        output.Write(buf);
    }

    private static uint StepCrc(uint crc, byte b)
    {
        crc ^= b;
        for (int i = 0; i < 8; i++)
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        return crc;
    }
}
