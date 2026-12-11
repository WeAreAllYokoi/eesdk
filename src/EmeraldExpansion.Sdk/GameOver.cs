using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// What a mod wants shown on a game over screen (<see cref="GameOverScreen"/>): optional field message pages shown one at a
/// time on a black screen, followed by a centred double-size title that waits until the player presses A or START.
/// </summary>
public sealed record GameOverSpec
{
    /// <summary>Creates a game over screen specification.</summary>
    /// <param name="pages">
    /// Message pages shown in order before the title, in the standard field message box on a black screen. Each page is one or
    /// two lines in script text syntax (<see cref="ScriptEncoding.EncodeText"/>), including control codes such as
    /// <c>{PLAYER}</c>; each page ends with <c>\p</c> (appended if omitted) so it shows the down arrow and waits for A or B
    /// like any field message. May be empty to go straight to the title.
    /// </param>
    /// <param name="title">
    /// The title drawn centred on black in the game's normal font at twice its size (for example, <c>"GAME OVER"</c>), in
    /// script text syntax (<see cref="ScriptEncoding.EncodeText"/>). Must be one line, at most 120 pixels wide in the normal
    /// font before doubling (wider text is clipped and line breaks are not supported).
    /// </param>
    /// <param name="closed">
    /// Callback invoked once on the game thread when the player presses A or START on the title screen. The screen stays as it
    /// is afterwards; the mod decides what happens next.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="pages"/>, <paramref name="title"/> or <paramref name="closed"/> is null, or <paramref name="pages"/> contains a null element.</exception>
    /// <exception cref="ArgumentException"><paramref name="title"/> or any element of <paramref name="pages"/> is empty.</exception>
    public GameOverSpec(IReadOnlyList<string> pages, string title, Action<GuestContext> closed)
    {
        ArgumentNullException.ThrowIfNull(pages);
        for (int i = 0; i < pages.Count; i++)
        {
            ArgumentException.ThrowIfNullOrEmpty(pages[i], nameof(pages));
        }

        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentNullException.ThrowIfNull(closed);

        Pages = [.. pages];
        Title = title;
        Closed = closed;
    }

    /// <summary>Message pages shown in order before <see cref="Title"/>.</summary>
    public IReadOnlyList<string> Pages { get; }

    /// <summary>Title drawn centred on black at twice the normal font's size (one line, at most 120 pixels wide in the normal font before doubling).</summary>
    public string Title { get; }

    /// <summary>Callback invoked once on the game thread when the player presses A or START on the title screen.</summary>
    public Action<GuestContext> Closed { get; }
}

/// <summary>
/// A full-screen game over sequence replacing the game's whiteout (<c>CB2_WhiteOut</c>).
/// <para>
/// When a request is pending, the next whiteout never calls <c>DoWhiteOut</c> (no healing, no money lost, no warp to a
/// Pokémon Center). Instead, the screen is cleared to black, the standard field message box prints the spec's pages one at a
/// time (each advanced with A or B), the box clears, and the spec's title appears centred in white with a dark shadow in
/// Emerald's normal font at twice its size. The title screen never times out; when the player presses A or START,
/// <see cref="GameOverSpec.Closed"/> runs once on the game thread and the screen stays as it is.
/// </para>
/// <para>
/// State is shared per running game instance across mods: if several mods call <see cref="Request"/> on the same game instance,
/// the first request wins. A pending request (and any active screen state) is cleared on <see cref="GameEvents.SaveLoaded"/>,
/// <see cref="GameEvents.ContinueGame"/> and game reset, so a reloaded game is not over.
/// </para>
/// </summary>
public sealed class GameOverScreen
{
    private const string AnchorFunction = "CB2_WhiteOut";

    // GBA hardware key bitmasks (include/gba/io_reg.h)
    internal const ushort KeyA = 0x0001;
    internal const ushort KeyB = 0x0002;
    internal const ushort KeyStart = 0x0008;

    // GBA GPU register offsets (include/gba/io_reg.h)
    private const uint RegOffsetDispCnt = 0x00;
    private const uint RegOffsetBg0Cnt = 0x08;
    private const uint RegOffsetBg1Cnt = 0x0A;
    private const uint RegOffsetBg2Cnt = 0x0C;
    private const uint RegOffsetBg3Cnt = 0x0E;
    private const uint RegOffsetBg0HOfs = 0x10;
    private const uint RegOffsetBg0VOfs = 0x12;
    private const uint RegOffsetWin0H = 0x40;
    private const uint RegOffsetWin1H = 0x42;
    private const uint RegOffsetWin0V = 0x44;
    private const uint RegOffsetWin1V = 0x46;
    private const uint RegOffsetWinIn = 0x48;
    private const uint RegOffsetWinOut = 0x4A;
    private const uint RegOffsetMosaic = 0x4C;
    private const uint RegOffsetBldCnt = 0x50;
    private const uint RegOffsetBldAlpha = 0x52;
    private const uint RegOffsetBldY = 0x54;

    // Interrupt and BG/window/text constants (include/gba/io_reg.h, include/bg.h, include/window.h, include/text.h, include/palette.h)
    private const uint IntrFlagVBlank = 1;
    private const uint BgAttrCharBaseIndex = 1;
    private const uint BgAttrMapBaseIndex = 2;
    private const uint OverworldBg0CharBase = 2;
    private const uint OverworldBg0MapBase = 31;
    private const uint PlttSizeBytes = 0x400;
    private const uint BgPlttId15 = 15 * 16;
    private const uint CopyWinFull = 3;
    private const uint WindowNone = 0xFF;
    private const uint FontNormal = 1;
    private const uint TextSkipDraw = 0xFF;
    private const byte TextColorTransparent = 0;
    private const byte TextColorWhite = 1;
    private const byte TextColorDarkGray = 2;

    // 1x scratch window (15x2 tiles = 120x16 px) doubled into 2x visible window (30x4 tiles = 240x32 px) centred vertically at tile row 8 (y = 64..95)
    private const byte Title1xTilesWide = 15;
    private const byte Title1xTilesHigh = 2;
    private const byte Title2xTilesWide = 30;
    private const byte Title2xTilesHigh = 4;
    private const byte Title2xTilemapTop = 8;
    private const byte TitlePaletteNum = 15;
    private const ushort TitleVisibleBaseBlock = 1;
    private const ushort TitleScratchBaseBlock = 128;

    // Shared per running game instance across mods so the first Request wins
    private static readonly PerMachine<MachineState> States = new();

    private readonly ExpansionGame _game;
    private readonly uint _cb2WhiteOut;
    private readonly uint _main;
    private readonly FieldAccess _newKeys;
    private readonly uint _stringVar4;
    private readonly uint _windows;
    private readonly uint _windowSize;
    private readonly FieldAccess _windowTileData;
    private readonly int _windowTemplateSize;
    private readonly uint _wtBg;
    private readonly uint _wtLeft;
    private readonly uint _wtTop;
    private readonly uint _wtWidth;
    private readonly uint _wtHeight;
    private readonly uint _wtPaletteNum;
    private readonly uint _wtBaseBlock;
    private readonly ScriptEncoding _encoding;

    internal sealed record EncodedGameOverSpec(
        IReadOnlyList<byte[]> Pages,
        byte[] Title,
        Action<GuestContext> Closed);

    private sealed class MachineState
    {
        public GameOverScreen? Owner;
        public EncodedGameOverSpec? Spec;
        public readonly GameOverFlow Flow = new();

        public void Clear()
        {
            Owner = null;
            Spec = null;
            Flow.Reset();
        }
    }

    internal GameOverScreen(ExpansionGame game)
    {
        _game = game;
        _cb2WhiteOut = game.Symbols.Address(AnchorFunction) | 1u;
        _main = game.Symbols.Address("gMain");
        _newKeys = game.Layout.Access("Main", "newKeys");
        _stringVar4 = game.Symbols.Address("gStringVar4");
        _windows = game.Symbols.Address("gWindows");

        var windowStruct = game.Layout.Struct("Window");
        _windowSize = (uint)windowStruct.Size;
        _windowTileData = game.Layout.Access("Window", "tileData");

        var wt = game.Layout.Struct("WindowTemplate");
        _windowTemplateSize = wt.Size;
        _wtBg = (uint)wt["bg"].Offset;
        _wtLeft = (uint)wt["tilemapLeft"].Offset;
        _wtTop = (uint)wt["tilemapTop"].Offset;
        _wtWidth = (uint)wt["width"].Offset;
        _wtHeight = (uint)wt["height"].Offset;
        _wtPaletteNum = (uint)wt["paletteNum"].Offset;
        _wtBaseBlock = (uint)wt["baseBlock"].Offset;

        _encoding = ScriptEncoding.For(game.Layout);

        game.Events.SaveLoaded += _ => States.Current.Clear();
        game.Events.ContinueGame += _ => States.Current.Clear();
        game.Mod.Resetting += () =>
        {
            var state = States.Current;
            if (ReferenceEquals(state.Owner, this))
            {
                state.Clear();
            }
        };

        game.Functions.Wrap(AnchorFunction, OnWhiteOut);
    }

    /// <summary>
    /// Arms the game over screen so the next whiteout on this game instance shows <paramref name="spec"/> instead of running
    /// <c>DoWhiteOut</c>.
    /// <para>
    /// If several mods call this on the same game instance before a whiteout, the first request wins and later calls are
    /// ignored. A pending request is cleared by <see cref="GameEvents.SaveLoaded"/> and <see cref="GameEvents.ContinueGame"/>.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="spec"/> is null.</exception>
    /// <exception cref="ArgumentException">Any page or the title contains characters or control codes the game cannot encode.</exception>
    /// <exception cref="InvalidOperationException">Not on the game thread or <paramref name="context"/> is not current.</exception>
    public void Request(GuestContext context, GameOverSpec spec)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spec);
        RequireCurrentOnGameThread(context, nameof(Request));

        EncodedGameOverSpec encoded = EncodeSpec(spec);
        var state = States.Current;
        if (state.Owner is not null)
        {
            return;
        }

        state.Owner = this;
        state.Spec = encoded;
        state.Flow.Reset();
    }

    /// <summary>
    /// Requests <paramref name="spec"/> (first request on this game instance wins) and immediately enters the game over screen
    /// by clearing callback 1 (<c>SetMainCallback1(0)</c>) and setting callback 2 to <c>CB2_WhiteOut</c> (resetting
    /// <c>gMain.state</c> via <c>SetMainCallback2</c>).
    /// <para>
    /// Valid only at an idle field boundary (see <see cref="ExpansionGame.RunAtFieldBoundary"/> and
    /// <see cref="ExpansionGame.IsFieldIdle"/>); throws otherwise without arming a pending request.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="spec"/> is null.</exception>
    /// <exception cref="ArgumentException">Any page or the title contains characters or control codes the game cannot encode.</exception>
    /// <exception cref="InvalidOperationException">Not on the game thread, <paramref name="context"/> is not current, or the field is not idle.</exception>
    public void ShowNow(GuestContext context, GameOverSpec spec)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spec);
        RequireCurrentOnGameThread(context, nameof(ShowNow));

        if (!_game.IsFieldIdle(context))
        {
            throw new InvalidOperationException("ShowNow can only be called at an idle field boundary (ExpansionGame.RunAtFieldBoundary).");
        }

        Request(context, spec);

        if (!States.Current.Flow.IsShowing)
        {
            _game.Functions.Call(context, "SetMainCallback1", 0u);
            _game.Functions.Call(context, "SetMainCallback2", _cb2WhiteOut);
        }
    }

    /// <summary>Whether the game over screen is currently showing on this game instance.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="context"/> is not current.</exception>
    public bool IsShowing(GuestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.ThrowIfNotCurrent();
        return States.Current.Flow.IsShowing;
    }

    private static void RequireCurrentOnGameThread(GuestContext context, string methodName)
    {
        if (!Guest.Machine.IsGameThread)
        {
            throw new InvalidOperationException($"{methodName} can only be called on the game thread.");
        }

        context.ThrowIfNotCurrent();
    }

    private EncodedGameOverSpec EncodeSpec(GameOverSpec spec)
    {
        var pages = new List<byte[]>(spec.Pages.Count);
        foreach (string page in spec.Pages)
        {
            pages.Add(_encoding.EncodeText(YesNoPrompt.EnsureParagraphEnd(page)));
        }

        byte[] title = _encoding.EncodeText(spec.Title);
        return new EncodedGameOverSpec(pages, title, spec.Closed);
    }

    private void OnWhiteOut(GuestContext context, Action next)
    {
        var state = States.Current;
        if (!ReferenceEquals(state.Owner, this) || state.Spec is not { } spec)
        {
            next();
            return;
        }

        bool started = state.Flow.IsShowing;
        if (started)
        {
            RunFrameStep(context);
        }

        bool printerActive = state.Flow.NeedsPrinterCheck && YesNoPrompt.IsMessageActive(_game, context);
        ushort newKeys = state.Flow.NeedsKeyCheck ? (ushort)_newKeys.ReadUInt(_main) : (ushort)0;

        var step = state.Flow.Advance(spec.Pages, printerActive, newKeys);

        if (step.InitScreen)
        {
            InitializeScreen(context, showMessageBox: step.ShowMessageBox);
        }

        if (step.PageToPrint is { } page)
        {
            YesNoPrompt.ShowMessage(_game, context, _stringVar4, page);
        }

        if (step.ClearMessageBox)
        {
            _game.Functions.Call(context, "ClearDialogWindowAndFrameToTransparent", 0u, 1u);
            _game.Functions.Call(context, "RemoveWindow", 0u);
        }

        if (step.ShowTitle)
        {
            RenderDoubledTitle(context, spec.Title);
        }

        if (step.InvokeClosed)
        {
            context.RunNested(spec.Closed);
        }
    }

    private void RunFrameStep(GuestContext context)
    {
        _game.Functions.Call(context, "RunTasks");
        _game.Functions.Call(context, "AnimateSprites");
        _game.Functions.Call(context, "BuildOamBuffer");
        _game.Functions.Call(context, "UpdatePaletteFade");
        _game.Functions.Call(context, "DoScheduledBgTilemapCopiesToVram");
    }

    private void InitializeScreen(GuestContext context, bool showMessageBox)
    {
        // Clear callbacks, stop map music, blank display and zero GPU regs
        _game.Functions.Call(context, "SetVBlankCallback", 0u);
        _game.Functions.Call(context, "SetHBlankCallback", 0u);
        _game.Functions.Call(context, "SetMainCallback1", 0u);
        _game.Functions.Call(context, "StopMapMusic");

        _game.Functions.Call(context, "SetGpuReg", RegOffsetDispCnt, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBg3Cnt, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBg2Cnt, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBg1Cnt, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBg0Cnt, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBg0HOfs, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBg0VOfs, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetWin0H, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetWin1H, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetWin0V, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetWin1V, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetWinIn, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetWinOut, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetMosaic, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBldCnt, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBldAlpha, 0u);
        _game.Functions.Call(context, "SetGpuReg", RegOffsetBldY, 0u);

        // Reset scanline effects, tasks, sprites, OAM, palettes, BGs and windows
        _game.Functions.Call(context, "ScanlineEffect_Stop");
        _game.Functions.Call(context, "ResetTasks");
        _game.Functions.Call(context, "ResetSpriteData");
        _game.Functions.Call(context, "FreeAllSpritePalettes");
        _game.Functions.Call(context, "ResetOamRange", 0u, 128u);
        _game.Functions.Call(context, "LoadOam");

        _game.Functions.Call(context, "ResetPaletteFade");
        _game.Functions.Call(context, "FillPalette", 0u, 0u, PlttSizeBytes);

        _game.Functions.Call(context, "FreeAllWindowBuffers");
        _game.Functions.Call(context, "ResetBgsAndClearDma3BusyFlags", 0u);
        _game.Functions.Call(context, "ClearScheduledBgCopiesToVram");
        _game.Functions.Call(context, "DeactivateAllTextPrinters");

        // Configure BG0 via an all-zero BgTemplate (resets baseTile/tilemap/scroll without assuming bitfield offsets)
        // followed by SetBgAttribute to match the overworld text layer (charBaseIndex = 2, mapBaseIndex = 31)
        uint zeroBgTemplate = context.Reserve(8);
        _game.Functions.Call(context, "InitBgsFromTemplates", 0u, zeroBgTemplate, 1u);
        _game.Functions.Call(context, "SetBgAttribute", 0u, BgAttrCharBaseIndex, OverworldBg0CharBase);
        _game.Functions.Call(context, "SetBgAttribute", 0u, BgAttrMapBaseIndex, OverworldBg0MapBase);

        // Allocate BG0's zeroed tilemap buffer and standard field message window 0
        _game.Functions.Call(context, "InitStandardTextBoxWindows");

        // Zero tile 0 in BG0 charblock 2 (transparent backdrop) and push the zeroed tilemap to VRAM
        uint zeroTile = context.Reserve(TilePixelDoubler.BytesPerTile);
        _game.Functions.Call(context, "LoadBgTiles", 0u, zeroTile, (uint)TilePixelDoubler.BytesPerTile, 0u);
        _game.Functions.Call(context, "CopyBgTilemapBufferToVram", 0u);

        if (showMessageBox)
        {
            _game.Functions.Call(context, "LoadMessageBoxAndFrameGfx", 0u, 1u);
        }
        else
        {
            _game.Functions.Call(context, "RemoveWindow", 0u);
        }

        _game.Functions.Call(context, "TransferPlttBuffer");
        _game.Functions.Call(context, "EnableInterrupts", IntrFlagVBlank);
        _game.Functions.Call(context, "ShowBg", 0u);
        _game.Functions.Call(context, "HideBg", 1u);
        _game.Functions.Call(context, "HideBg", 2u);
        _game.Functions.Call(context, "HideBg", 3u);
    }

    private void RenderDoubledTitle(GuestContext context, byte[] encodedTitle)
    {
        uint titleBuf = context.Reserve(encodedTitle.Length);
        context.WriteBytes(titleBuf, encodedTitle);
        _game.Functions.Call(context, "StringExpandPlaceholders", _stringVar4, titleBuf);

        // 1x scratch window: never put on the tilemap or copied to VRAM
        uint scratchTemplate = WriteWindowTemplate(
            context,
            bg: 0,
            left: 0,
            top: 0,
            width: Title1xTilesWide,
            height: Title1xTilesHigh,
            paletteNum: TitlePaletteNum,
            baseBlock: TitleScratchBaseBlock);
        uint scratchWinId = _game.Functions.Call(context, "AddWindow", scratchTemplate).Value;
        if (scratchWinId == WindowNone)
        {
            return;
        }

        _game.Functions.Call(context, "FillWindowPixelBuffer", scratchWinId, 0u);

        uint colorBuf = context.Reserve(4);
        context.WriteBytes(colorBuf, [TextColorTransparent, TextColorWhite, TextColorDarkGray]);
        _game.Functions.Call(
            context,
            "AddTextPrinterParameterized3",
            scratchWinId,
            FontNormal,
            0u,
            0u,
            colorBuf,
            TextSkipDraw,
            _stringVar4);

        uint scratchTileData = ReadWindowTileDataAddress(scratchWinId);
        byte[] srcPixels = new byte[Title1xTilesWide * Title1xTilesHigh * TilePixelDoubler.BytesPerTile];
        context.ReadBytes(scratchTileData, srcPixels);
        _game.Functions.Call(context, "RemoveWindow", scratchWinId);

        byte[] dstPixels = TilePixelDoubler.DoubleAndCenter4bpp(
            srcPixels,
            Title1xTilesWide,
            Title1xTilesHigh,
            Title2xTilesWide,
            Title2xTilesHigh);

        // Visible 2x title window: full screen width, 4 tiles tall centred vertically
        uint visibleTemplate = WriteWindowTemplate(
            context,
            bg: 0,
            left: 0,
            top: Title2xTilemapTop,
            width: Title2xTilesWide,
            height: Title2xTilesHigh,
            paletteNum: TitlePaletteNum,
            baseBlock: TitleVisibleBaseBlock);
        uint visibleWinId = _game.Functions.Call(context, "AddWindow", visibleTemplate).Value;
        if (visibleWinId == WindowNone)
        {
            return;
        }

        uint visibleTileData = ReadWindowTileDataAddress(visibleWinId);
        context.WriteBytes(visibleTileData, dstPixels);

        _game.Functions.Call(context, "Menu_LoadStdPalAt", BgPlttId15);
        _game.Functions.Call(context, "TransferPlttBuffer");
        _game.Functions.Call(context, "PutWindowTilemap", visibleWinId);
        _game.Functions.Call(context, "CopyWindowToVram", visibleWinId, CopyWinFull);
    }

    private uint WriteWindowTemplate(
        GuestContext context,
        byte bg,
        byte left,
        byte top,
        byte width,
        byte height,
        byte paletteNum,
        ushort baseBlock)
    {
        uint address = context.Reserve(_windowTemplateSize);
        context.Write8(address + _wtBg, bg);
        context.Write8(address + _wtLeft, left);
        context.Write8(address + _wtTop, top);
        context.Write8(address + _wtWidth, width);
        context.Write8(address + _wtHeight, height);
        context.Write8(address + _wtPaletteNum, paletteNum);
        context.Write16(address + _wtBaseBlock, baseBlock);
        return address;
    }

    private uint ReadWindowTileDataAddress(uint windowId) =>
        _windowTileData.ReadUInt(_windows + (windowId * _windowSize));
}

internal enum GameOverStep
{
    Idle,
    PrintingPage,
    ShowingTitle,
    Closed,
}

internal readonly record struct GameOverStepResult(
    bool InitScreen,
    bool ShowMessageBox,
    byte[]? PageToPrint,
    bool ClearMessageBox,
    bool ShowTitle,
    bool InvokeClosed);

/// <summary>Pure state machine driving <see cref="GameOverScreen"/>, factored for unit testing.</summary>
internal sealed class GameOverFlow
{
    public GameOverStep Step { get; private set; } = GameOverStep.Idle;
    public int PageIndex { get; private set; }

    public bool IsShowing => Step != GameOverStep.Idle;
    public bool NeedsPrinterCheck => Step == GameOverStep.PrintingPage;
    public bool NeedsKeyCheck => Step == GameOverStep.ShowingTitle;

    public void Reset()
    {
        Step = GameOverStep.Idle;
        PageIndex = 0;
    }

    public GameOverStepResult Advance(IReadOnlyList<byte[]> pages, bool printerActive, ushort newKeys)
    {
        switch (Step)
        {
            case GameOverStep.Idle:
                PageIndex = 0;
                if (pages.Count > 0)
                {
                    Step = GameOverStep.PrintingPage;
                    return new GameOverStepResult(
                        InitScreen: true,
                        ShowMessageBox: true,
                        PageToPrint: pages[0],
                        ClearMessageBox: false,
                        ShowTitle: false,
                        InvokeClosed: false);
                }

                Step = GameOverStep.ShowingTitle;
                return new GameOverStepResult(
                    InitScreen: true,
                    ShowMessageBox: false,
                    PageToPrint: null,
                    ClearMessageBox: false,
                    ShowTitle: true,
                    InvokeClosed: false);

            case GameOverStep.PrintingPage:
                if (printerActive)
                {
                    return default;
                }

                PageIndex++;
                if (PageIndex < pages.Count)
                {
                    Step = GameOverStep.PrintingPage;
                    return new GameOverStepResult(
                        InitScreen: false,
                        ShowMessageBox: false,
                        PageToPrint: pages[PageIndex],
                        ClearMessageBox: false,
                        ShowTitle: false,
                        InvokeClosed: false);
                }

                Step = GameOverStep.ShowingTitle;
                return new GameOverStepResult(
                    InitScreen: false,
                    ShowMessageBox: false,
                    PageToPrint: null,
                    ClearMessageBox: true,
                    ShowTitle: true,
                    InvokeClosed: false);

            case GameOverStep.ShowingTitle:
                if ((newKeys & (GameOverScreen.KeyA | GameOverScreen.KeyStart)) == 0)
                {
                    return default;
                }

                Step = GameOverStep.Closed;
                return new GameOverStepResult(
                    InitScreen: false,
                    ShowMessageBox: false,
                    PageToPrint: null,
                    ClearMessageBox: false,
                    ShowTitle: false,
                    InvokeClosed: true);

            case GameOverStep.Closed:
            default:
                return default;
        }
    }
}

/// <summary>
/// Pure 4bpp GBA tiled pixel doubler used by <see cref="GameOverScreen"/> to render a centred 2x title from a 1x window buffer.
/// </summary>
internal static class TilePixelDoubler
{
    internal const int TileSize = 8;
    internal const int BytesPerTile = 32;

    public static byte[] DoubleAndCenter4bpp(
        ReadOnlySpan<byte> src,
        int srcTilesWide,
        int srcTilesHigh,
        int dstTilesWide,
        int dstTilesHigh)
    {
        if (srcTilesWide <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(srcTilesWide), srcTilesWide, "Tile width must be positive.");
        }

        if (srcTilesHigh <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(srcTilesHigh), srcTilesHigh, "Tile height must be positive.");
        }

        if (dstTilesWide <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dstTilesWide), dstTilesWide, "Tile width must be positive.");
        }

        if (dstTilesHigh <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dstTilesHigh), dstTilesHigh, "Tile height must be positive.");
        }

        int expectedSrcBytes = srcTilesWide * srcTilesHigh * BytesPerTile;
        if (src.Length < expectedSrcBytes)
        {
            throw new ArgumentException($"Source buffer must be at least {expectedSrcBytes} bytes.", nameof(src));
        }

        byte[] dst = new byte[dstTilesWide * dstTilesHigh * BytesPerTile];
        int srcWidthPx = srcTilesWide * TileSize;
        int srcHeightPx = srcTilesHigh * TileSize;

        int minX = srcWidthPx;
        int minY = srcHeightPx;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < srcHeightPx; y++)
        {
            for (int x = 0; x < srcWidthPx; x++)
            {
                if (GetPixel4bpp(src, srcTilesWide, x, y) != 0)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX)
        {
            return dst;
        }

        int scaledWidth = (maxX - minX + 1) * 2;
        int scaledHeight = (maxY - minY + 1) * 2;
        int dstWidthPx = dstTilesWide * TileSize;
        int dstHeightPx = dstTilesHigh * TileSize;
        int offsetX = (dstWidthPx - scaledWidth) / 2;
        int offsetY = (dstHeightPx - scaledHeight) / 2;

        for (int sy = minY; sy <= maxY; sy++)
        {
            int dyBase = offsetY + ((sy - minY) * 2);
            for (int sx = minX; sx <= maxX; sx++)
            {
                byte pixel = GetPixel4bpp(src, srcTilesWide, sx, sy);
                if (pixel == 0)
                {
                    continue;
                }

                int dxBase = offsetX + ((sx - minX) * 2);
                SetPixel4bppIfInBounds(dst, dstTilesWide, dstWidthPx, dstHeightPx, dxBase, dyBase, pixel);
                SetPixel4bppIfInBounds(dst, dstTilesWide, dstWidthPx, dstHeightPx, dxBase + 1, dyBase, pixel);
                SetPixel4bppIfInBounds(dst, dstTilesWide, dstWidthPx, dstHeightPx, dxBase, dyBase + 1, pixel);
                SetPixel4bppIfInBounds(dst, dstTilesWide, dstWidthPx, dstHeightPx, dxBase + 1, dyBase + 1, pixel);
            }
        }

        return dst;
    }

    internal static byte GetPixel4bpp(ReadOnlySpan<byte> buffer, int tilesWide, int x, int y)
    {
        int tileIndex = ((y >> 3) * tilesWide) + (x >> 3);
        int byteOffset = (tileIndex * BytesPerTile) + ((y & 7) * 4) + ((x & 7) >> 1);
        byte value = buffer[byteOffset];
        return (byte)((x & 1) == 0 ? value & 0x0F : (value >> 4) & 0x0F);
    }

    internal static void SetPixel4bpp(Span<byte> buffer, int tilesWide, int x, int y, byte pixel)
    {
        int tileIndex = ((y >> 3) * tilesWide) + (x >> 3);
        int byteOffset = (tileIndex * BytesPerTile) + ((y & 7) * 4) + ((x & 7) >> 1);
        byte masked = (byte)(pixel & 0x0F);
        if ((x & 1) == 0)
        {
            buffer[byteOffset] = (byte)((buffer[byteOffset] & 0xF0) | masked);
        }
        else
        {
            buffer[byteOffset] = (byte)((buffer[byteOffset] & 0x0F) | (masked << 4));
        }
    }

    private static void SetPixel4bppIfInBounds(Span<byte> buffer, int tilesWide, int widthPx, int heightPx, int x, int y, byte pixel)
    {
        if ((uint)x < (uint)widthPx && (uint)y < (uint)heightPx)
        {
            SetPixel4bpp(buffer, tilesWide, x, y, pixel);
        }
    }
}

public sealed partial class ExpansionGame
{
    private GameOverScreen? _gameOver;

    /// <summary>
    /// Full-screen game over sequence replacing the game's whiteout (<see cref="GameOverScreen"/>).
    /// </summary>
    public GameOverScreen GameOver => CreateOnce(ref _gameOver, () =>
    {
        RequireCapability(Capabilities.GameOver);
        return new GameOverScreen(this);
    });
}
