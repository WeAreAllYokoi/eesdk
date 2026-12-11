namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Pure state-machine, spec-validation, and 4bpp pixel-doubling tests for <see cref="GameOverScreen"/>.</summary>
public sealed class GameOverTests
{
    private static readonly byte[] Page0 = [0x01, 0xFF];
    private static readonly byte[] Page1 = [0x02, 0xFF];

    [Fact]
    public void GameOverSpecValidatesArgumentsAndCopiesPages()
    {
        Action<ADMG101.ModApi.Guest.GuestContext> closed = _ => { };

        Assert.Throws<ArgumentNullException>(() => new GameOverSpec(null!, "GAME OVER", closed));
        Assert.Throws<ArgumentNullException>(() => new GameOverSpec(["a"], null!, closed));
        Assert.Throws<ArgumentException>(() => new GameOverSpec(["a"], "", closed));
        Assert.Throws<ArgumentNullException>(() => new GameOverSpec(["a"], "GAME OVER", null!));
        Assert.Throws<ArgumentNullException>(() => new GameOverSpec([null!], "GAME OVER", closed));
        Assert.Throws<ArgumentException>(() => new GameOverSpec([""], "GAME OVER", closed));

        // Empty pages list is valid (goes straight to the title)
        var emptyPages = new GameOverSpec([], "GAME OVER", closed);
        Assert.Empty(emptyPages.Pages);

        // Defensive copy: mutating caller list does not affect the spec
        var source = new List<string> { "Page 1" };
        var spec = new GameOverSpec(source, "GAME OVER", closed);
        source.Add("Page 2");
        Assert.Single(spec.Pages);
        Assert.Equal("Page 1", spec.Pages[0]);
    }

    [Fact]
    public void FlowPrintsPagesUntilPrinterFinishesThenShowsTitleUntilAOrStart()
    {
        byte[][] pages = [Page0, Page1];
        var flow = new GameOverFlow();
        Assert.False(flow.IsShowing);
        Assert.Equal(GameOverStep.Idle, flow.Step);

        // Frame 0: init screen, open message box, start page 0 (keys ignored on frame 0)
        var f0 = flow.Advance(pages, printerActive: false, newKeys: GameOverScreen.KeyA | GameOverScreen.KeyStart);
        Assert.True(flow.IsShowing);
        Assert.True(f0.InitScreen);
        Assert.True(f0.ShowMessageBox);
        Assert.Equal(Page0, f0.PageToPrint);
        Assert.False(f0.ClearMessageBox);
        Assert.False(f0.ShowTitle);
        Assert.False(f0.InvokeClosed);
        Assert.Equal(GameOverStep.PrintingPage, flow.Step);
        Assert.True(flow.NeedsPrinterCheck);
        Assert.False(flow.NeedsKeyCheck);

        // Still printing (or waiting on \p arrow) for page 0 -> wait
        var printing = flow.Advance(pages, printerActive: true, newKeys: GameOverScreen.KeyA);
        Assert.Equal(default, printing);
        Assert.Equal(GameOverStep.PrintingPage, flow.Step);

        // Printer finishes page 0 -> immediately start page 1
        var toPage1 = flow.Advance(pages, printerActive: false, newKeys: 0);
        Assert.False(toPage1.InitScreen);
        Assert.Equal(Page1, toPage1.PageToPrint);
        Assert.False(toPage1.ClearMessageBox);
        Assert.False(toPage1.ShowTitle);
        Assert.Equal(GameOverStep.PrintingPage, flow.Step);
        Assert.True(flow.NeedsPrinterCheck);
        Assert.False(flow.NeedsKeyCheck);

        // Still printing page 1 -> wait
        Assert.Equal(default, flow.Advance(pages, printerActive: true, newKeys: 0));
        Assert.Equal(GameOverStep.PrintingPage, flow.Step);

        // Printer finishes last page -> clear box, show title
        var toTitle = flow.Advance(pages, printerActive: false, newKeys: 0);
        Assert.True(toTitle.ClearMessageBox);
        Assert.True(toTitle.ShowTitle);
        Assert.False(toTitle.InvokeClosed);
        Assert.Equal(GameOverStep.ShowingTitle, flow.Step);
        Assert.False(flow.NeedsPrinterCheck);
        Assert.True(flow.NeedsKeyCheck);

        // B does not close the title screen
        Assert.Equal(default, flow.Advance(pages, printerActive: false, newKeys: GameOverScreen.KeyB));
        Assert.Equal(GameOverStep.ShowingTitle, flow.Step);

        // Never times out even after thousands of frames
        for (int i = 0; i < 10_000; i++)
        {
            Assert.Equal(default, flow.Advance(pages, printerActive: false, newKeys: 0));
        }

        Assert.Equal(GameOverStep.ShowingTitle, flow.Step);

        // START closes the title screen and fires callback once
        var closed = flow.Advance(pages, printerActive: false, newKeys: GameOverScreen.KeyStart);
        Assert.True(closed.InvokeClosed);
        Assert.False(closed.ShowTitle);
        Assert.Equal(GameOverStep.Closed, flow.Step);
        Assert.True(flow.IsShowing);

        // Subsequent presses never fire callback again
        Assert.Equal(default, flow.Advance(pages, printerActive: false, newKeys: GameOverScreen.KeyA));
        Assert.Equal(default, flow.Advance(pages, printerActive: false, newKeys: GameOverScreen.KeyStart));
        Assert.Equal(GameOverStep.Closed, flow.Step);
    }

    [Fact]
    public void FlowWithNoPagesGoesStraightToTitleAndClosesOnA()
    {
        var flow = new GameOverFlow();

        var f0 = flow.Advance([], printerActive: false, newKeys: GameOverScreen.KeyA);
        Assert.True(f0.InitScreen);
        Assert.False(f0.ShowMessageBox);
        Assert.Null(f0.PageToPrint);
        Assert.False(f0.ClearMessageBox);
        Assert.True(f0.ShowTitle);
        Assert.False(f0.InvokeClosed);
        Assert.Equal(GameOverStep.ShowingTitle, flow.Step);

        var closed = flow.Advance([], printerActive: false, newKeys: GameOverScreen.KeyA);
        Assert.True(closed.InvokeClosed);
        Assert.Equal(GameOverStep.Closed, flow.Step);

        flow.Reset();
        Assert.False(flow.IsShowing);
        Assert.Equal(GameOverStep.Idle, flow.Step);
        Assert.Equal(0, flow.PageIndex);
    }

    [Fact]
    public void PixelDoublerReturnsAllZeroForBlankSource()
    {
        byte[] src = new byte[15 * 2 * TilePixelDoubler.BytesPerTile];
        byte[] dst = TilePixelDoubler.DoubleAndCenter4bpp(src, 15, 2, 30, 4);

        Assert.Equal(30 * 4 * TilePixelDoubler.BytesPerTile, dst.Length);
        Assert.All(dst, b => Assert.Equal(0, b));
    }

    [Fact]
    public void PixelDoublerDoublesAndCentersSinglePixelAcrossTileBoundary()
    {
        // 1x1 tile source (8x8 px) -> 2x2 tile destination (16x16 px)
        // Single pixel at (1, 1) -> scaled 2x2 centered in 16x16 at (7..8, 7..8), which straddles all 4 destination tiles!
        byte[] src = new byte[1 * 1 * TilePixelDoubler.BytesPerTile];
        TilePixelDoubler.SetPixel4bpp(src, tilesWide: 1, x: 1, y: 1, pixel: 1);

        byte[] dst = TilePixelDoubler.DoubleAndCenter4bpp(src, 1, 1, 2, 2);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                byte expected = (x is 7 or 8 && y is 7 or 8) ? (byte)1 : (byte)0;
                Assert.Equal(expected, TilePixelDoubler.GetPixel4bpp(dst, tilesWide: 2, x, y));
            }
        }
    }

    [Fact]
    public void PixelDoublerPreservesWhiteAndShadowColorsAcrossTiles()
    {
        // 15x2 tile source (120x16 px) -> 30x4 tile destination (240x32 px)
        // Put a 3x2 pattern spanning the tile boundary at x = 7, 8, 9 and y = 7, 8:
        //   (7,7)=1 (white), (8,7)=2 (shadow), (9,7)=0
        //   (7,8)=2 (shadow), (8,8)=1 (white), (9,8)=2 (shadow)
        // BBox is width=3, height=2 -> scaled 6x4 -> offsetX = (240-6)/2 = 117, offsetY = (32-4)/2 = 14
        byte[] src = new byte[15 * 2 * TilePixelDoubler.BytesPerTile];
        TilePixelDoubler.SetPixel4bpp(src, 15, 7, 7, 1);
        TilePixelDoubler.SetPixel4bpp(src, 15, 8, 7, 2);
        TilePixelDoubler.SetPixel4bpp(src, 15, 7, 8, 2);
        TilePixelDoubler.SetPixel4bpp(src, 15, 8, 8, 1);
        TilePixelDoubler.SetPixel4bpp(src, 15, 9, 8, 2);

        byte[] dst = TilePixelDoubler.DoubleAndCenter4bpp(src, 15, 2, 30, 4);

        byte[,] expectedBlock =
        {
            { 1, 2, 0 },
            { 2, 1, 2 },
        };

        for (int row = 0; row < 2; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                byte expected = expectedBlock[row, col];
                int dx = 117 + (col * 2);
                int dy = 14 + (row * 2);
                Assert.Equal(expected, TilePixelDoubler.GetPixel4bpp(dst, 30, dx, dy));
                Assert.Equal(expected, TilePixelDoubler.GetPixel4bpp(dst, 30, dx + 1, dy));
                Assert.Equal(expected, TilePixelDoubler.GetPixel4bpp(dst, 30, dx, dy + 1));
                Assert.Equal(expected, TilePixelDoubler.GetPixel4bpp(dst, 30, dx + 1, dy + 1));
            }
        }

        // Pixels outside the centred 6x4 block are transparent (0)
        Assert.Equal(0, TilePixelDoubler.GetPixel4bpp(dst, 30, 116, 14));
        Assert.Equal(0, TilePixelDoubler.GetPixel4bpp(dst, 30, 123, 14));
        Assert.Equal(0, TilePixelDoubler.GetPixel4bpp(dst, 30, 117, 13));
        Assert.Equal(0, TilePixelDoubler.GetPixel4bpp(dst, 30, 117, 18));
    }

    [Fact]
    public void PixelDoublerValidatesArguments()
    {
        byte[] valid = new byte[32];
        Assert.Throws<ArgumentOutOfRangeException>(() => TilePixelDoubler.DoubleAndCenter4bpp(valid, 0, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TilePixelDoubler.DoubleAndCenter4bpp(valid, 1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TilePixelDoubler.DoubleAndCenter4bpp(valid, 1, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TilePixelDoubler.DoubleAndCenter4bpp(valid, 1, 1, 1, 0));
        Assert.Throws<ArgumentException>(() => TilePixelDoubler.DoubleAndCenter4bpp(new byte[31], 1, 1, 2, 2));
    }
}
