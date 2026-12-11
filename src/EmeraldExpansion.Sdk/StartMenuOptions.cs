namespace EmeraldExpansion.Sdk;

/// <summary>
/// Puts every mod's Start menu options in the game's menu (src/start_menu.c). The game keeps the menu as a list of up to nine
/// action numbers, indexes into a table in the ROM. An added option takes the number of the DEBUG action, which the menu doesn't
/// list, and the row the cursor is on tells which option it is. The game draws the rows first; they are drawn again here, with the added labels, before
/// the menu is shown.
/// </summary>
internal sealed class StartMenuOptions
{
    // The window is 7 tiles wide, from tile 22, and 8 rows of 16 pixels with 9 pixels of padding above fill the screen. A ninth
    // row takes the padding's place.
    private const int PaddedRows = 8, MaxRows = 9, RowHeight = 16;
    private const uint NoWindow = 0xFF, Padding = 9, TextLeft = 8, FontNormal = 1, SkipDraw = 0xFF, White = 0x11;
    private const uint ArrowUp = 2, ArrowX = 204, TopArrowY = 5, BottomArrowY = 154, ArrowTiles = 2000;

    // BLEND_IMMUNE_FLAG (include/palette.h): the time of day doesn't tint this palette
    private const uint ArrowPalette = 100 | 1 << 15;

    private static readonly Lock s_sync = new();
    private static readonly List<StartMenuOption> s_options = [];
    private static StartMenuOptions? s_installed;

    private readonly IGameFunctions _functions;
    private readonly uint _actions, _count, _cursor, _items, _menuCallback, _handleInput, _text, _saveText, _debugCallback;
    private readonly PerMachine<OpenMenu> _menus = new();

    private readonly record struct Row(byte Action, StartMenuOption? Option);

    private sealed class OpenMenu
    {
        internal List<Row> Rows = [];
        internal int Scroll;
        internal uint Window;
        internal bool Opening;
        internal uint? Arrows;
        internal uint ScrollAddress;

        internal int Visible => Math.Min(Rows.Count, MaxRows);
    }

    // The hooks belong to the SDK's own mod, so a mod that fails to load doesn't take the others' options with it
    private StartMenuOptions(ExpansionGame game)
    {
        var sdk = SdkHost.Mod.LoadedMods.First(mod => mod.Manifest.Id == ExpansionSdk.ModId);
        _functions = SdkHost.Context.CreateFunctions(sdk, game.Layout.Descriptor);
        _actions = game.Symbols.Address("sCurrentStartMenuActions");
        _count = game.Symbols.Address("sNumStartMenuActions");
        _cursor = game.Symbols.Address("sStartMenuCursorPos");
        _items = game.Symbols.Address("sStartMenuItems");
        _menuCallback = game.Symbols.Address("gMenuCallback");
        _handleInput = game.Symbols.Address("HandleStartMenuInput") & ~1u;
        _text = game.Symbols.Address("gStringVar4");
        _saveText = game.Symbols.Address("gText_MenuSave");
        _debugCallback = game.Symbols.Address("StartMenuDebugCallback") & ~1u;

        _functions.Wrap("AddStartMenuWindow", OnOpening);
        _functions.Wrap("InitMenuNormal", OnOpened);
        _functions.Wrap("Menu_MoveCursor", OnMoveCursor);
        _functions.Wrap("StartMenuDebugCallback", OnChosen);
        _functions.Wrap("RemoveStartMenuWindow", OnClosing);
        sdk.Resetting += () =>
        {
            var menu = _menus.Current;
            (menu.Scroll, menu.Arrows, menu.Rows) = (0, null, []);
        };
    }

    /// <summary>Adds an option. The first one of any mod installs the hooks.</summary>
    internal static void Add(StartMenuOption option)
    {
        lock (s_sync)
        {
            s_installed ??= new StartMenuOptions(option.Game);
            s_options.Add(option);
        }
    }

    // The game has listed its actions and makes the window for them
    private void OnOpening(GuestContext context, Action next)
    {
        var menu = _menus.Current;
        // Arrows of an earlier menu went with the field's sprites, if a screen such as the bag's replaced them
        menu.Arrows = null;
        menu.Rows = ReadRows(context);
        menu.Opening = menu.Rows.Count > 0;
        if (menu.Opening)
        {
            menu.Scroll = Math.Clamp(menu.Scroll, 0, menu.Rows.Count - menu.Visible);
            WriteActions(context, menu);
            context.Registers.R0 = (uint)Math.Min(menu.Rows.Count, PaddedRows);
        }

        next();
        menu.Window = context.Result;
    }

    // The menu's rows with the mods' options above SAVE, or none when there is nothing to add
    private List<Row> ReadRows(GuestContext context)
    {
        var loaded = SdkHost.Mod.LoadedMods;
        StartMenuOption[] options;
        lock (s_sync)
        {
            options = [.. s_options.Where(option => option.IsVisible && loaded.Contains(option.Game.Mod))];
        }

        var rows = new List<Row>();
        for (uint i = 0; i < context.Read8(_count); i++)
        {
            rows.Add(new Row(context.Read8(_actions + i), null));
        }

        int save = rows.FindIndex(row => context.Read32(Item(row.Action)) == _saveText);
        if (options.Length == 0 || save < 0)
        {
            return [];
        }

        byte debug = (byte)Enumerable.Range(0, 32).First(i => (context.Read32(Item((byte)i) + 4) & ~1u) == _debugCallback);
        rows.InsertRange(save, options.Select(option => new Row(debug, option)));
        return rows;
    }

    // struct MenuAction: the text, then the callback
    private uint Item(byte action) => _items + (action * 8u);

    // The rows on the screen, as the game's own list
    private void WriteActions(GuestContext context, OpenMenu menu)
    {
        for (int i = 0; i < menu.Visible; i++)
        {
            context.Write8(_actions + (uint)i, menu.Rows[menu.Scroll + i].Action);
        }

        context.Write8(_count, (byte)menu.Visible);
    }

    // The game has drawn its rows and puts the cursor on one, which also shows the menu
    private void OnOpened(GuestContext context, Action next)
    {
        var menu = _menus.Current;
        var registers = context.Registers;
        if (menu.Opening && registers.R0 == menu.Window)
        {
            menu.Opening = false;
            (uint window, uint font, uint left) = (registers.R0, registers.R1, registers.R2);
            Draw(context, menu);
            if (menu.Rows.Count > MaxRows)
            {
                AddArrows(context, menu);
            }

            (registers.R0, registers.R1, registers.R2, registers.R3) = (window, font, left, Top(menu));
        }

        next();
    }

    private static uint Top(OpenMenu menu) => menu.Rows.Count > PaddedRows ? 0 : Padding;

    private void Draw(GuestContext context, OpenMenu menu)
    {
        _functions.Call(context, "FillWindowPixelBuffer", menu.Window, White);
        for (int i = 0; i < menu.Visible; i++)
        {
            var (action, option) = menu.Rows[menu.Scroll + i];
            if (option is null)
            {
                _functions.Call(context, "StringExpandPlaceholders", _text, context.Read32(Item(action)));
            }
            else
            {
                context.WriteBytes(_text, option.Text);
            }

            _functions.Call(context, "AddTextPrinterParameterized", menu.Window, FontNormal, _text, TextLeft,
                Top(menu) + (uint)(i * RowHeight), SkipDraw, 0);
        }
    }

    // The game's own arrows, which follow the scroll position in its memory
    private void AddArrows(GuestContext context, OpenMenu menu)
    {
        if (menu.ScrollAddress == 0)
        {
            menu.ScrollAddress = Guest.Machine.NativeMemory.Allocate(sizeof(ushort), "start-menu-scroll");
        }

        context.Write16(menu.ScrollAddress, (ushort)menu.Scroll);
        menu.Arrows = _functions.Call(context, "AddScrollIndicatorArrowPairParameterized", ArrowUp, ArrowX, TopArrowY, BottomArrowY,
            (uint)(menu.Rows.Count - MaxRows), ArrowTiles, ArrowPalette, menu.ScrollAddress).Value;
    }

    // Past the first or last row on the screen, the rows move under the cursor. Past the menu's own ends, the game takes the
    // cursor to the other end, and the rows follow.
    private void OnMoveCursor(GuestContext context, Action next)
    {
        var menu = _menus.Current;
        int step = (sbyte)context.Argument(0);
        bool scrolls = menu.Rows.Count > MaxRows && step != 0 && (context.Read32(_menuCallback) & ~1u) == _handleInput;
        if (scrolls && context.Read8(_cursor) == (step > 0 ? MaxRows - 1 : 0))
        {
            int end = menu.Rows.Count - MaxRows;
            bool wraps = menu.Scroll == (step > 0 ? end : 0);
            menu.Scroll = wraps ? end - menu.Scroll : menu.Scroll + step;
            WriteActions(context, menu);
            Draw(context, menu);
            context.Write16(menu.ScrollAddress, (ushort)menu.Scroll);
            context.Registers.R0 = wraps ? (uint)step : 0;
        }

        next();
    }

    // The player chose the DEBUG action, or an option that stands in its place
    private void OnChosen(GuestContext context, Action next)
    {
        var menu = _menus.Current;
        int row = menu.Scroll + context.Read8(_cursor);
        if (row >= menu.Rows.Count || menu.Rows[row].Option is not { } option)
        {
            next();
            return;
        }

        _functions.Call(context, "HideStartMenu");
        option.Game.RunAtFieldBoundary(option.Chosen);
        context.Result = 1;
    }

    // The game also calls this with no menu open, when a script saves. The arrows of a menu left for a full screen, such as the
    // bag's, went with the field's sprites, and their task's number may be another's by then.
    private void OnClosing(GuestContext context, Action next)
    {
        var menu = _menus.Current;
        if (menu.Arrows is { } arrows && _functions.Call(context, "GetStartMenuWindowId") != NoWindow)
        {
            _functions.Call(context, "RemoveScrollIndicatorArrowPair", arrows);
        }

        (menu.Arrows, menu.Rows) = (null, []);
        next();
    }
}
