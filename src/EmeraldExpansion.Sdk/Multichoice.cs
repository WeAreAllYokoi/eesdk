using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// One choice of a dynamic multichoice: its label and the ID the menu returns for it. The label is C# text or a string already in
/// the game (an item or species name); either way the native push copies it into a buffer the menu owns, as <c>dynmultipush</c> does.
/// </summary>
public sealed record MultichoiceOption
{
    /// <summary>An option labelled with C# text.</summary>
    /// <param name="label">The text shown, in the script text syntax (<see cref="ScriptEncoding.EncodeText"/>) without placeholders or line controls.</param>
    /// <param name="id">The result ID, 0 to <see cref="int.MaxValue"/> (the native <c>ListMenuItem.id</c> is an <c>s32</c>; its negative values are list input codes).</param>
    public MultichoiceOption(string label, int id)
    {
        ArgumentNullException.ThrowIfNull(label);
        (Label, Id) = (label, id);
    }

    private MultichoiceOption(uint gameText, int id) => (GameText, Id) = (gameText, id);

    /// <summary>An option labelled with a string the game has, at <paramref name="text"/> (<c>GetItemName</c>, <c>GetSpeciesName</c>...), checked when the menu opens.</summary>
    public static MultichoiceOption FromGameText(uint text, int id) => new(text, id);

    /// <summary>The C# label, or null for a game string.</summary>
    public string? Label { get; }

    /// <summary>The game string's address, or 0 for a C# label.</summary>
    public uint GameText { get; }

    /// <summary>The ID the menu reports as its result when this option is picked.</summary>
    public int Id { get; }
}

/// <summary>The native callback set a menu runs (<c>DYN_MULTICHOICE_CB_</c>): the previews of the highlighted option.</summary>
public enum MultichoicePreview
{
    /// <summary><c>DYN_MULTICHOICE_CB_NONE</c>: no callbacks.</summary>
    None,

    /// <summary><c>DYN_MULTICHOICE_CB_SHOW_ITEM</c>: an item icon beside the menu; each option's ID is the item it shows.</summary>
    Item,

    /// <summary><c>DYN_MULTICHOICE_CB_SHOW_PKMN</c>: a Pokémon icon beside the menu; each option's ID is the species it shows.</summary>
    Pokemon,
}

/// <summary>What a lifecycle event saw: the option highlighted at that moment and the menu's window.</summary>
/// <param name="HighlightedId">The highlighted option's ID (at <see cref="MultichoiceMenu.Closed"/>, the one the cursor was on when it closed).</param>
/// <param name="WindowId">The native window of the menu.</param>
public sealed record MultichoiceEvent(int HighlightedId, int WindowId);

/// <summary>
/// A dynamic multichoice: the native <c>dynmultipush</c>/<c>dynmultistack</c> menu (<c>ScriptMenu_MultichoiceDynamic</c>), with its
/// options built at run time. The defaults are the script macro's.
/// </summary>
/// <param name="Options">1 to 255 options (the native menu counts them in a <c>u8</c>), each with its own ID.</param>
// aislop-ignore-next-line complexity/function-too-long -- a record with a primary constructor; aislop measures its whole body as one function
public sealed record MultichoiceMenu(IReadOnlyList<MultichoiceOption> Options)
{
    /// <summary>Most options: <c>ScriptMenu_MultichoiceDynamic</c>'s <c>argc</c> is a <c>u8</c>.</summary>
    public const int MaxOptions = 255;

    /// <summary>Longest label in bytes with its terminator: the native label buffer is <c>Alloc(100)</c>.</summary>
    public const int MaxLabelBytes = 100;

    /// <summary>Highest preview ID: the callbacks receive it in <c>DynamicListMenuEventArgs.selectedItem</c>, a <c>u16</c>.</summary>
    public const int MaxPreviewId = 0xFFFF;

    /// <summary>The window's left tile column, 0-26 (the native menu moves it left so it fits).</summary>
    public int Left { get; init; }

    /// <summary>The window's top tile row, 0-19.</summary>
    public int Top { get; init; }

    /// <summary>Whether B closes the menu as a cancellation (<c>ignoreBPress</c> FALSE). True by default, as in the macro's examples.</summary>
    public bool AllowCancel { get; init; } = true;

    /// <summary>Rows shown before the menu scrolls, 1-254; the native default is 6 (<c>DYN_MULTICHOICE_DEFAULT_MAX_BEFORE_SCROLL</c>).</summary>
    public int MaxVisible { get; init; } = 6;

    /// <summary>Whether the menu orders the options by ID, ascending (<c>shouldSort</c>); otherwise they keep this order.</summary>
    public bool SortById { get; init; }

    /// <summary>The ID of the option the cursor starts on, or null for the first row shown.</summary>
    public int? InitialId { get; init; }

    /// <summary>The native preview callbacks the menu runs.</summary>
    public MultichoicePreview Preview { get; init; }

    /// <summary>The native menu has been set up: its window, list task, scroll arrows and the preview's setup and first draw.</summary>
    public Action<MultichoiceEvent>? Opened { get; init; }

    /// <summary>The player moved the cursor and the native menu has handled it, including the preview's selection change.</summary>
    public Action<MultichoiceEvent>? SelectionChanged { get; init; }

    /// <summary>The native menu has torn down (preview, labels, list, window) and resumed the script that opened it.</summary>
    public Action<MultichoiceEvent>? Closed { get; init; }

    /// <summary>Checks what can be checked without the game: counts, IDs, labels and positions.</summary>
    /// <exception cref="ArgumentException">The menu breaks a native limit; the message names it.</exception>
    public void Validate(ScriptEncoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (Options is null || Options.Count is 0 or > MaxOptions)
            throw new ArgumentException($"A dynamic multichoice has 1 to {MaxOptions} options.", nameof(Options));
        var ids = new HashSet<int>();
        foreach (var option in Options)
        {
            ArgumentNullException.ThrowIfNull(option);
            if (option.Id < 0) throw new ArgumentException($"Option ID {option.Id} is negative; the native list uses negative values for its input codes.", nameof(Options));
            if (!ids.Add(option.Id)) throw new ArgumentException($"Option ID {option.Id} appears twice; each option needs its own result ID.", nameof(Options));
            if (Preview != MultichoicePreview.None && option.Id > MaxPreviewId)
                throw new ArgumentException($"Option ID {option.Id} cannot be previewed: the native preview callbacks receive the ID as a u16.", nameof(Options));
            if (option.Label is { } label) Label(encoding, label);
            else if (option.GameText == 0) throw new ArgumentException($"Option ID {option.Id} has no label.", nameof(Options));
        }

        if (Left is < 0 or > 26) throw new ArgumentOutOfRangeException(nameof(Left), Left, "The left column is 0-26.");
        if (Top is < 0 or > 19) throw new ArgumentOutOfRangeException(nameof(Top), Top, "The top row is 0-19.");
        if (MaxVisible is < 1 or > 254) throw new ArgumentOutOfRangeException(nameof(MaxVisible), MaxVisible, "Between 1 and 254 rows are shown (0xFF means the native default).");
        if (InitialId is { } initial && !ids.Contains(initial)) throw new ArgumentException($"The initial ID {initial} is not one of the options.", nameof(InitialId));
    }

    /// <summary>The ID the native menu is asked to start on: the given one, or the first row's after any sorting.</summary>
    internal int StartId => InitialId ?? (SortById ? Options.Min(o => o.Id) : Options[0].Id);

    /// <summary>A label as the native label buffer takes it.</summary>
    internal static byte[] Label(ScriptEncoding encoding, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        return Checked(encoding.EncodeText(label), $"\"{label}\"");
    }

    /// <summary>A game string as the native label buffer takes it, read from guest memory.</summary>
    internal static byte[] GameLabel(uint text)
    {
        var bytes = new List<byte>(MaxLabelBytes);
        for (uint i = 0; i < MaxLabelBytes; i++)
        {
            byte value = Guest.Memory.Read8(text + i);
            bytes.Add(value);
            if (value == 0xFF) return Checked([.. bytes], $"The game string at 0x{text:X8}");
        }

        throw new ArgumentException($"The game string at 0x{text:X8} has no terminator in {MaxLabelBytes} bytes; a menu label holds at most {MaxLabelBytes - 1}.");
    }

    // EOS-terminated, at most MaxLabelBytes, and plain: StringExpandPlaceholders copies it into the native Alloc(100) buffer
    private static byte[] Checked(byte[] bytes, string what)
    {
        if (bytes.Length > MaxLabelBytes)
            throw new ArgumentException($"{what} is {bytes.Length - 1} bytes; a menu label holds at most {MaxLabelBytes - 1}.");
        if (bytes.AsSpan(0, bytes.Length - 1).IndexOfAny([(byte)0xFD, (byte)0xFA, (byte)0xFB, (byte)0xFE]) >= 0)
            throw new ArgumentException($"{what} has a placeholder or a line control; a menu label is one line of plain text.");
        return bytes;
    }
}

/// <summary>Where a menu request is.</summary>
public enum MultichoiceState
{
    /// <summary>Waiting for an idle field and for no other menu to be open.</summary>
    Queued,

    /// <summary>Its runner script has started and is creating the native menu.</summary>
    Opening,

    /// <summary>The native menu is open and owns input.</summary>
    Open,

    /// <summary>The player chose an option; <see cref="MultichoiceRequest.SelectedId"/> has its ID.</summary>
    Selected,

    /// <summary>The player closed the menu with B.</summary>
    Cancelled,

    /// <summary>Withdrawn while queued; no script ran.</summary>
    Withdrawn,

    /// <summary>The game refused to create the menu; <see cref="MultichoiceRequest.Rejection"/> says why.</summary>
    Rejected,

    /// <summary>A native step failed or broke its contract; <see cref="MultichoiceRequest.Failure"/> has it.</summary>
    Faulted,
}

/// <summary>Why the game refused to create a menu.</summary>
public enum MultichoiceRejection
{
    /// <summary>Not rejected.</summary>
    None,

    /// <summary>A scrolling multichoice is already open.</summary>
    MenuBusy,

    /// <summary>A script has pushed <c>dynmultipush</c> options it has not shown yet.</summary>
    StackBusy,

    /// <summary>An option's ID is not one the preview can draw (<c>ADMG_DynamicMultichoice_CanPreview</c>).</summary>
    UnsupportedPreviewId,

    /// <summary><c>ScriptMenu_MultichoiceDynamic</c> refused (another multichoice's input task is running).</summary>
    NativeRefused,
}

/// <summary>A request to show a menu, from <see cref="GameMultichoice.Open"/>. Its result is set only after the native menu has closed.</summary>
public sealed class MultichoiceRequest
{
    private readonly Lock _sync = new();
    private MultichoiceState _state = MultichoiceState.Queued;
    private int? _selectedId;
    private MultichoiceRejection _rejection;
    private Exception? _failure;

    internal MultichoiceRequest(MultichoiceMenu menu) => Menu = menu;

    /// <summary>The menu the request asks the game to show.</summary>
    public MultichoiceMenu Menu { get; }

    /// <summary>Where it is.</summary>
    public MultichoiceState State { get { lock (_sync) return _state; } }

    /// <summary>For <see cref="MultichoiceState.Selected"/>, the chosen option's ID.</summary>
    public int? SelectedId { get { lock (_sync) return _selectedId; } }

    /// <summary>For <see cref="MultichoiceState.Rejected"/>, why.</summary>
    public MultichoiceRejection Rejection { get { lock (_sync) return _rejection; } }

    /// <summary>For <see cref="MultichoiceState.Faulted"/>, what failed.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }

    /// <summary>Whether it has finished.</summary>
    public bool IsDone => State is not (MultichoiceState.Queued or MultichoiceState.Opening or MultichoiceState.Open);

    /// <summary>Withdraws a queued request; an opening or open menu closes through its own input.</summary>
    /// <returns>True when it was queued and no script will run for it.</returns>
    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state != MultichoiceState.Queued) return false;
            _state = MultichoiceState.Withdrawn;
            return true;
        }
    }

    internal bool Begin()
    {
        lock (_sync)
        {
            if (_state != MultichoiceState.Queued) return false;
            _state = MultichoiceState.Opening;
            return true;
        }
    }

    internal void Set(MultichoiceState state, int? selectedId = null, MultichoiceRejection rejection = MultichoiceRejection.None, Exception? failure = null)
    {
        lock (_sync) (_state, _selectedId, _rejection, _failure) = (state, selectedId, rejection, failure);
    }
}

/// <summary>
/// Dynamic multichoice menus through the native menu. Call <see cref="Prepare"/> while your mod loads: it
/// defines the runner script (<c>lockall</c>, <c>callnative</c> open, <c>waitstate</c> while the menu is open, <c>releaseall</c>).
/// <see cref="Open"/> queues a request for an idle field; the runner pushes the options with <c>ADMG_DynamicMultichoice_Push</c> and
/// shows them with <c>ADMG_DynamicMultichoice_ShowStack</c>, the code <c>dynmultipush</c> and <c>dynmultistack</c> run. The native
/// menu copies the labels, handles input, draws the preview and frees everything when it closes; it then re-enables the runner,
/// which releases the field and completes the request. One menu is open at a time, across all mods.
/// </summary>
public sealed class GameMultichoice
{
    private const string RunnerName = "admg-dynamic-multichoice";
    private static readonly Lock s_sync = new();
    // Whose request owns the native menu now: each game has its own menu
    private static ref GameMultichoice? s_owner => ref s_menu.Current.Owner;
    private static readonly PerMachine<NativeMenu> s_menu = new();

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private HashSet<MultichoiceRequest> _queued => _inFlight.Current.Queued;
    private string? _runner;
    private ref MultichoiceRequest? _current => ref _inFlight.Current.Current;
    private ref bool _opening => ref _inFlight.Current.Opening;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly HashSet<MultichoiceRequest> Queued = [];
        internal MultichoiceRequest? Current;
        internal bool Opening;
        internal int ListTask = -1, WindowId = -1, Highlighted, LastInput;
    }

    private ref int _listTask => ref _inFlight.Current.ListTask;
    private ref int _windowId => ref _inFlight.Current.WindowId;
    private ref int _highlighted => ref _inFlight.Current.Highlighted;
    private ref int _lastInput => ref _inFlight.Current.LastInput;

    private sealed class NativeMenu
    {
        internal GameMultichoice? Owner;
    }

    internal GameMultichoice(ExpansionGame game) => _game = game;

    /// <summary>The native adapters, menu functions and constants the menus use.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_DynamicMultichoice_Push(ptr,u32)->void", "ADMG_DynamicMultichoice_ShowStack(u32,u32,u32,u32,u32,u32,u32)->u32",
            "ADMG_DynamicMultichoice_PendingCount()->u32", "ADMG_DynamicMultichoice_Discard()->void", "ADMG_DynamicMultichoice_CanPreview(u32,u32)->u32",
            "ListMenuInit", "ListMenu_ProcessInput", "ListMenuGetScrollAndRow", "FuncIsActiveTask", "Task_HandleScrollingMultichoiceInput"],
        symbols: ["gTasks"],
        constants: ["DYN_MULTICHOICE_CB_SHOW_ITEM", "DYN_MULTICHOICE_CB_SHOW_PKMN", "DYN_MULTICHOICE_CB_NONE", "MULTI_B_PRESSED",
            "LIST_NOTHING_CHOSEN", "LIST_CANCEL", "LIST_HEADER"]);

    /// <summary>
    /// Defines this mod's runner script and installs the menu's native boundaries. Call it while your mod loads: scripts are
    /// placed when the game starts and cannot be added afterwards.
    /// </summary>
    /// <exception cref="InvalidOperationException">The game has already started.</exception>
    public void Prepare()
    {
        lock (_sync)
        {
            if (_runner is not null) return;
            _game.Validator.Require(Requirements, "dynamic multichoice menus");
            _game.RequireCapability(Capabilities.FieldBoundary);
            var open = _game.Scripts.Native("dynamic-multichoice-open", OnOpen);
            var finish = _game.Scripts.Native("dynamic-multichoice-finish", OnFinish);
            try
            {
                _game.Scripts.Define(RunnerName, script => BuildRunner(script, open, finish));
            }
            catch (InvalidOperationException e)
            {
                throw new InvalidOperationException("Dynamic multichoice menus need their runner script, which is defined while the mod loads: call game.Multichoice.Prepare() from your mod's load, not after the game starts.", e);
            }

            _game.Functions.Wrap("ListMenuInit", OnListMenuInit);
            _game.Functions.Wrap("ListMenu_ProcessInput", OnProcessInput);
            _game.Mod.Resetting += Reset;
            _runner = RunnerName;
        }
    }

    /// <summary>
    /// Queues a menu for the next idle field. The request is <see cref="MultichoiceState.Selected"/> or
    /// <see cref="MultichoiceState.Cancelled"/> only once the native menu has closed and its runner has released the field.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="Prepare"/> was not called while the mod loaded.</exception>
    /// <exception cref="ArgumentException">The menu breaks a native limit.</exception>
    public MultichoiceRequest Open(MultichoiceMenu menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        lock (_sync)
        {
            if (_runner is null)
                throw new InvalidOperationException("This mod has no dynamic multichoice runner: call game.Multichoice.Prepare() while the mod loads, then Open menus once the game runs.");
        }

        menu.Validate(_game.Scripts.Encoding);
        var request = new MultichoiceRequest(menu);
        lock (_sync) _queued.Add(request);
        Queue(request);
        return request;
    }

    // lockall; callnative open; goto_if_ne refused; waitstate; releaseall; callnative finish; end;
    // refused: releaseall; callnative finish; end. Only a menu the game opened is waited for.
    internal static void BuildRunner(ScriptBuilder script, ScriptNative open, ScriptNative finish)
    {
        var refused = script.DefineLabel("refused");
        script.LockAll().CallNative(open).GotoIf(Comparison.NotEqual, refused)
            .WaitState().ReleaseAll().CallNative(finish).End()
            .Mark(refused).ReleaseAll().CallNative(finish).End();
    }

    private void Queue(MultichoiceRequest request) => _game.RunAtFieldBoundary(context => Start(context, request));

    // At an idle field: start the runner unless the request was withdrawn; wait while another mod's menu is open.
    private void Start(GuestContext context, MultichoiceRequest request)
    {
        lock (s_sync)
        {
            if (request.State != MultichoiceState.Queued) { Forget(request); return; }
            if (s_owner is not null) { Queue(request); return; }
            if (!request.Begin()) { Forget(request); return; }
            s_owner = this;
        }

        lock (_sync) _current = request;
        try
        {
            // Open checked the runner, which is never unset
            _game.Scripts.Run(context, _runner ?? throw new InvalidOperationException("This mod has no dynamic multichoice runner."));
        }
        catch (Exception e)
        {
            Release();
            request.Set(MultichoiceState.Faulted, failure: e);
            Forget(request);
            throw;
        }
    }

    // callnative open: push the options and show them; the script's condition says whether the native menu opened.
    private void OnOpen(ScriptCall call)
    {
        var context = call.Context;
        var request = Current();
        uint Call(string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
        bool pushed = false;
        try
        {
            var menu = request.Menu;
            uint callbacks = (uint)_game.Layout.Constant(menu.Preview switch
            {
                MultichoicePreview.Item => "DYN_MULTICHOICE_CB_SHOW_ITEM",
                MultichoicePreview.Pokemon => "DYN_MULTICHOICE_CB_SHOW_PKMN",
                _ => "DYN_MULTICHOICE_CB_NONE",
            });
            MultichoiceRejection rejection = MultichoiceRejection.None;
            if (Call("FuncIsActiveTask", _game.Symbols.Address("Task_HandleScrollingMultichoiceInput") | 1u) != 0) rejection = MultichoiceRejection.MenuBusy;
            else if (Call("ADMG_DynamicMultichoice_PendingCount") != 0) rejection = MultichoiceRejection.StackBusy;
            else if (menu.Options.Any(o => Call("ADMG_DynamicMultichoice_CanPreview", callbacks, (uint)o.Id) == 0)) rejection = MultichoiceRejection.UnsupportedPreviewId;
            if (rejection != MultichoiceRejection.None)
            {
                request.Set(MultichoiceState.Opening, rejection: rejection);
                call.SetCondition(false);
                return;
            }

            // The native push copies and expands each label into a buffer the menu owns: a game string from where it is, a C# label
            // through one stack buffer reused for each.
            foreach (var option in menu.Options.Where(o => o.Label is null)) MultichoiceMenu.GameLabel(option.GameText);
            uint buffer = menu.Options.Any(o => o.Label is not null) ? context.Reserve(MultichoiceMenu.MaxLabelBytes) : 0;
            foreach (var option in menu.Options)
            {
                uint text = option.GameText;
                if (option.Label is { } label)
                {
                    byte[] bytes = MultichoiceMenu.Label(_game.Scripts.Encoding, label);
                    for (int i = 0; i < bytes.Length; i++) Guest.Memory.Write8(buffer + (uint)i, bytes[i]);
                    text = buffer;
                }

                Call("ADMG_DynamicMultichoice_Push", text, (uint)option.Id);
                pushed = true;
            }

            (_listTask, _windowId, _lastInput) = (-1, -1, ListNothingChosen);
            _opening = true;
            uint shown;
            try
            {
                shown = Call("ADMG_DynamicMultichoice_ShowStack", (uint)menu.Left, (uint)menu.Top, menu.AllowCancel ? 0u : 1u, (uint)menu.MaxVisible,
                    menu.SortById ? 1u : 0u, (uint)menu.StartId, callbacks);
            }
            finally
            {
                _opening = false;
            }

            pushed = false; // ShowStack consumed the stack whether or not the menu opened
            if (shown == 0)
            {
                request.Set(MultichoiceState.Opening, rejection: MultichoiceRejection.NativeRefused);
                call.SetCondition(false);
                return;
            }

            // The native menu is open and will re-enable this script when it closes, so the runner waits whatever happens next.
            call.SetCondition(true);
            request.Set(MultichoiceState.Open);
            try
            {
                if (_listTask < 0) throw new InvalidDataException("The native menu opened without the list task this API reads.");
                _highlighted = Highlighted(context);
                menu.Opened?.Invoke(new MultichoiceEvent(_highlighted, _windowId));
            }
            catch (Exception e)
            {
                request.Set(MultichoiceState.Open, failure: e); // reported as Faulted once the menu has torn down
            }
        }
        catch (Exception e)
        {
            if (pushed) Call("ADMG_DynamicMultichoice_Discard");
            request.Set(MultichoiceState.Opening, failure: e);
            call.SetCondition(false);
        }
    }

    // callnative finish: the runner resumed and released the field; publish what the native menu returned.
    private void OnFinish(ScriptCall call)
    {
        var request = Current();
        try
        {
            if (request.Failure is { } failure) { request.Set(MultichoiceState.Faulted, failure: failure); return; }
            if (request.Rejection != MultichoiceRejection.None) { request.Set(MultichoiceState.Rejected, rejection: request.Rejection); return; }
            var context = call.Context;
            if (_game.Functions.Call(context, "FuncIsActiveTask", _game.Symbols.Address("Task_HandleScrollingMultichoiceInput") | 1u).Value != 0 || TaskActive(_listTask))
                throw new InvalidDataException("The runner resumed while the native menu's tasks still run.");
            uint result = call.GetVar("VAR_RESULT");
            request.Menu.Closed?.Invoke(new MultichoiceEvent(_highlighted, _windowId));
            if (_lastInput == ListCancel)
            {
                if (result != (uint)_game.Layout.Constant("MULTI_B_PRESSED")) throw new InvalidDataException($"B closed the menu but VAR_RESULT is {result}.");
                request.Set(MultichoiceState.Cancelled);
            }
            else if (_lastInput >= 0 && request.Menu.Options.Any(o => o.Id == _lastInput))
            {
                if (result != (uint)_lastInput) throw new InvalidDataException($"The menu chose ID {_lastInput} but VAR_RESULT is {result}.");
                request.Set(MultichoiceState.Selected, selectedId: _lastInput);
            }
            else
            {
                throw new InvalidDataException($"The native menu closed on input {_lastInput}, which is no option of this menu.");
            }
        }
        catch (Exception e)
        {
            request.Set(MultichoiceState.Faulted, failure: e);
        }
        finally
        {
            Release();
            Forget(request);
        }
    }

    // ScriptMenu_MultichoiceDynamic's ListMenuInit(&gMultiuseListMenuTemplate, 0, 0): the list task of the menu being opened.
    private void OnListMenuInit(GuestContext context, Action next)
    {
        bool ours = _opening;
        uint template = context.Argument(0);
        next();
        if (!ours) return;
        _listTask = (int)(context.Result & 0xFF);
        _windowId = (int)_game.Layout.Access("ListMenuTemplate", "windowId").ReadUInt(template);
    }

    // The menu's input task reads its list through ListMenu_ProcessInput(listTaskId); only this menu's list counts.
    private void OnProcessInput(GuestContext context, Action next)
    {
        bool ours = s_owner == this && _listTask >= 0 && !_opening && context.Argument(0) == (uint)_listTask && Current().State == MultichoiceState.Open;
        next();
        if (!ours) return;
        int input = (int)context.Result;
        if (input != ListNothingChosen && input != ListHeader) _lastInput = input;
        int highlighted = Highlighted(context);
        if (highlighted == _highlighted) return;
        _highlighted = highlighted;
        Current().Menu.SelectionChanged?.Invoke(new MultichoiceEvent(highlighted, _windowId));
    }

    // The option under the cursor, read from the list task's own template (a struct ListMenu starts with it).
    private int Highlighted(GuestContext context)
    {
        uint rows = context.Reserve(4);
        _game.Functions.Call(context, "ListMenuGetScrollAndRow", (uint)_listTask, rows, rows + 2);
        int index = Guest.Memory.Read16(rows) + Guest.Memory.Read16(rows + 2);
        uint items = _game.Layout.Access("ListMenuTemplate", "items").ReadUInt(TaskData(_listTask));
        return _game.Layout.Access("ListMenuItem", "id").ReadInt(items + (uint)(index * _game.Layout.Struct("ListMenuItem").Size));
    }

    private uint TaskAddress(int task) => _game.Symbols.Address("gTasks") + (uint)(task * _game.Layout.Struct("Task").Size);

    private uint TaskData(int task) => TaskAddress(task) + (uint)_game.Layout.Struct("Task")["data"].Offset;

    private bool TaskActive(int task) => task >= 0 && _game.Layout.Access("Task", "isActive").ReadUInt(TaskAddress(task)) != 0;

    private int ListNothingChosen => (int)_game.Layout.Constant("LIST_NOTHING_CHOSEN");

    private int ListCancel => (int)_game.Layout.Constant("LIST_CANCEL");

    private int ListHeader => (int)_game.Layout.Constant("LIST_HEADER");

    private MultichoiceRequest Current()
    {
        lock (_sync) return _current ?? throw new InvalidOperationException("The dynamic multichoice runner ran without a request; only GameMultichoice.Open starts it.");
    }

    private void Release()
    {
        lock (_sync) { _current = null; _listTask = -1; }
        lock (s_sync) if (s_owner == this) s_owner = null;
    }

    private void Forget(MultichoiceRequest request)
    {
        lock (_sync) _queued.Remove(request);
    }

    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _queued) if (!request.IsDone) request.Set(MultichoiceState.Withdrawn);
            _queued.Clear();
        }

        Release();
    }
}

public sealed partial class ExpansionGame
{
    private GameMultichoice? _multichoice;

    /// <summary>Dynamic multichoice menus built at run time, shown by the native menu.</summary>
    public GameMultichoice Multichoice => CreateOnce(ref _multichoice, () => new GameMultichoice(this));
}
