using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Maps;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// Fast-travel Captains and ticket items for your mod (<see cref="ExpansionGame.FastTravel"/>). Call
/// <see cref="AddTicket"/> and <see cref="AddCaptain"/> while your mod loads; each Captain is placed on their map with a
/// script that checks their destinations' gates, sells the ticket when priced, opens the destination menu and warps the
/// player to the chosen <see cref="TravelDestination.LandsAt"/> spot.
/// </summary>
public sealed partial class FastTravel
{
    private const int DefaultLocalIdStart = 220;
    private const int MaxLocalId = 239;
    private const int CameraLocalId = 127; // LOCALID_CAMERA (include/constants/event_objects.h:502)
    private const int MaxMenuNameLength = 16;
    private const int MinDestinations = 1;
    private const int MaxDestinations = 8;
    private const int MaxEncodedLineBytes = 900; // leaves room for placeholder expansion into gStringVar4 (1000 bytes)

    // Field message box: sStandardTextBox_WindowTemplates[0].width = 27 tiles (216 px), printer.x = 0 (src/menu.c:87, 179),
    // 2 visible lines, FONT_NORMAL = 1 (include/text.h:23), SHOW_SCROLL_PROMPT = 0 (include/line_break.h:26).
    private const uint FieldMessageMaxWidth = 216;
    private const uint FieldMessageScreenLines = 2;
    private const uint FontNormal = 1;
    private const uint ShowScrollPrompt = 0;

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private readonly Dictionary<ContentKey, string> _ticketDisplayNames = [];
    private readonly HashSet<string> _captainNames = new(StringComparer.Ordinal);
    private readonly HashSet<TravelSpot> _usedSpots = [];
    private readonly Dictionary<ContentRef, HashSet<int>> _localIdsByMap = [];
    private readonly List<TravelCaptain> _captains = [];
    private ScriptNative? _wrapText;
    private bool _journeyHooksInstalled;
    private readonly Dictionary<string, string> _unavailableScripts = new(StringComparer.Ordinal);

    // Every mod's FastTravel that has a Captain, so the one that drives journeys on a game instance finds them all
    private static readonly List<FastTravel> JourneyTravels = [];
    private static readonly Lock JourneyTravelsSync = new();

    internal FastTravel(ExpansionGame game)
    {
        _game = game;
    }

    /// <summary>
    /// Adds a key-item ticket copied from <c>ITEM_SS_TICKET</c> (its bag pocket, icon and no field use) with your own
    /// display name and description. Call while your mod loads.
    /// </summary>
    /// <param name="name">The item's content name (<c>your-mod-id:name</c>).</param>
    /// <param name="displayName">The name shown in the bag and in <c>{TICKET}</c> dialogue; case is kept as given.</param>
    /// <param name="description">The bag description text.</param>
    /// <returns>A reference to the added ticket item, for <see cref="TravelCaptain.Ticket"/>.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">An argument is empty or white space.</exception>
    public ContentRef AddTicket(string name, string displayName, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        var key = _game.Content.Add(ExpansionContent.Items, name, row => row
            .CopyFrom("ITEM_SS_TICKET")
            .SetText("name", displayName)
            .SetText("description", description));
        lock (_sync) _ticketDisplayNames[key] = displayName;
        return ContentRef.Added(key);
    }

    /// <summary>
    /// Adds a fast-travel Captain NPC while your mod loads: defines their script and patches them onto
    /// <see cref="TravelCaptain.Spot"/>'s map at once.
    /// </summary>
    /// <param name="captain">The Captain to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="captain"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <see cref="TravelCaptain.Name"/> or a destination's <see cref="TravelDestination.Name"/> is invalid or duplicated;
    /// <see cref="TravelDestination.MenuName"/> is empty or longer than 16 characters; <see cref="TravelCaptain.Price"/> is
    /// above 0 without a <see cref="TravelCaptain.Ticket"/>; a map, graphics or ticket reference is empty;
    /// <see cref="TravelCaptain.Lines"/> or <see cref="TravelCaptain.Destinations"/> is null; a formatted line in
    /// <see cref="TravelCaptain.Lines"/> encodes to more than 900 bytes (leaving room for placeholder expansion into
    /// <c>gStringVar4</c>); or another Captain in this mod already stands on <see cref="TravelCaptain.Spot"/> or uses
    /// <see cref="TravelCaptain.LocalId"/> on that map.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="TravelCaptain.Destinations"/> does not have 1 to 8 entries, <see cref="TravelCaptain.LocalId"/> is outside
    /// 0 to 239 or is 127 (<c>LOCALID_CAMERA</c>), a coordinate is negative, <see cref="TravelCaptain.Facing"/> is not a
    /// valid value, or a destination's <see cref="TravelGate.Flag"/> resolves to a flag ID the game refuses.
    /// </exception>
    /// <exception cref="KeyNotFoundException">A destination's <see cref="TravelGate.Flag"/> names a flag this build does not have.</exception>
    /// <exception cref="InvalidOperationException">Mods have finished loading and scripts or maps are already composed.</exception>
    public void AddCaptain(TravelCaptain captain)
    {
        ArgumentNullException.ThrowIfNull(captain);
        var destinations = ValidateCaptain(captain);

        string? ticketName;
        lock (_sync)
            ticketName = ResolveTicketDisplayName(captain.Ticket);

        ValidateLines(captain, ticketName);

        int localId;
        lock (_sync)
        {
            if (!_captainNames.Add(captain.Name))
                throw new ArgumentException($"Captain Name \"{captain.Name}\" is already defined in {_game.Mod.Manifest.Id}.", nameof(captain));
            if (!_usedSpots.Add(captain.Spot))
            {
                _captainNames.Remove(captain.Name);
                throw new ArgumentException($"Captain \"{captain.Name}\": Spot {captain.Spot} already has a fast-travel Captain in {_game.Mod.Manifest.Id}.", nameof(captain));
            }

            if (!_localIdsByMap.TryGetValue(captain.Spot.Map, out var usedOnMap))
                _localIdsByMap[captain.Spot.Map] = usedOnMap = [];

            if (captain.LocalId != 0)
            {
                if (!usedOnMap.Add(captain.LocalId))
                {
                    _usedSpots.Remove(captain.Spot);
                    _captainNames.Remove(captain.Name);
                    throw new ArgumentException($"Captain \"{captain.Name}\": LocalId {captain.LocalId} is already used by another Captain on {captain.Spot.Map}.", nameof(captain));
                }

                localId = captain.LocalId;
            }
            else
            {
                try
                {
                    localId = PickLocalId(usedOnMap, captain.Spot.Map);
                    usedOnMap.Add(localId);
                }
                catch
                {
                    _usedSpots.Remove(captain.Spot);
                    _captainNames.Remove(captain.Name);
                    throw;
                }
            }
        }

        try
        {
            ScriptNative wrapText;
            lock (_sync)
                wrapText = _wrapText ??= _game.Scripts.Native("fast-travel-wrap", WrapLoadedText);

            int cancelId = _game.Layout.Descriptor.TryGetNamedValue("MULTI_B_PRESSED", out long b) ? checked((int)b) : 127;
            string scriptName = $"fast-travel-{captain.Name}";
            var openDestinations = new PerMachine<List<(int Index, TravelDestination Destination)>>();

            var checkOpen = _game.Scripts.Native($"{scriptName}-open", call =>
            {
                var open = openDestinations.Current;
                open.Clear();
                for (int i = 0; i < destinations.Length; i++)
                {
                    if (destinations[i].Opens.Evaluate(_game, call))
                        open.Add((i, destinations[i]));
                }

                call.Result = (uint)open.Count;
            });

            var showMenu = _game.Scripts.Native($"{scriptName}-menu", call =>
            {
                var open = openDestinations.Current;
                var options = new List<(string Label, uint Id)>(open.Count + 1);
                foreach (var (index, destination) in open)
                    options.Add((destination.MenuName, (uint)index));
                options.Add(("CANCEL", (uint)cancelId));
                DynamicMenu.Show(_game, call, options, (uint)cancelId);
            });

            bool hasJourney = captain.Journey is not null || destinations.Any(d => d.Journey is not null);
            ScriptNative? startJourney = null;
            ScriptNative? stepJourney = null;
            if (hasJourney)
            {
                startJourney = _game.Scripts.Native($"{scriptName}-journey-start", call =>
                    StartJourney(captain, destinations, call));
                stepJourney = _game.Scripts.Native($"{scriptName}-journey-step", StepJourney);
            }

            bool hasServer = destinations.Any(d => d.Server is not null);
            ScriptNative? depart = null;
            if (hasServer)
            {
                depart = _game.Scripts.Native($"{scriptName}-depart", call => Depart(captain, destinations, call));
                var unavailable = _game.Scripts.Define($"{scriptName}-unavailable", s =>
                    BuildUnavailableScript(s, captain.Lines, captain.Price, captain.Ticket, ticketName, wrapText));
                lock (_sync)
                    _unavailableScripts[captain.Name] = unavailable.ToString();
            }

            var scriptKey = _game.Scripts.Define(scriptName, s =>
                BuildCaptainScript(s, destinations, captain.Lines, captain.Price, captain.Ticket, ticketName, checkOpen, showMenu, wrapText, cancelId, startJourney, stepJourney, depart));

            _game.Maps.Patch(captain.Spot.Map, patch => patch.AddObject(new MapObject
            {
                LocalId = localId,
                Graphics = captain.Graphics,
                X = captain.Spot.X,
                Y = captain.Spot.Y,
                MovementType = MovementType(captain.Facing),
                Script = scriptKey.ToString(),
            }));

            lock (_sync)
            {
                // The first mod's hooks to run on a game instance drive all of its journeys and trips (DrivesJourneys),
                // so every mod that installs any of them installs all of them
                if ((hasJourney || hasServer) && !_journeyHooksInstalled)
                {
                    InstallJourneyHooks();
                    InstallServerHooks();
                    _journeyHooksInstalled = true;
                }

                if (_captains.Count == 0)
                {
                    lock (JourneyTravelsSync)
                        JourneyTravels.Add(this);
                    _game.Mod.Quitting += LeaveJourneyTravels;
                }

                _captains.Add(captain);
            }
        }
        catch
        {
            lock (_sync)
            {
                _captainNames.Remove(captain.Name);
                _usedSpots.Remove(captain.Spot);
                if (_localIdsByMap.TryGetValue(captain.Spot.Map, out var usedOnMap))
                    usedOnMap.Remove(localId);
            }

            throw;
        }
    }

    private void WrapLoadedText(ScriptCall call)
    {
        uint source = call.Data(0);
        if (source == 0) return;
        uint buffer = _game.Symbols.Address("gStringVar4");
        _game.Functions.Call(call.Context, "StringExpandPlaceholders", buffer, source);
        _game.Functions.Call(call.Context, "BreakStringAutomatic", buffer, FieldMessageMaxWidth, FieldMessageScreenLines, FontNormal, ShowScrollPrompt);
        call.SetData(0, buffer);
    }

    // Said after a refused trip to another server: the Captain explains and gives the ticket back
    internal static void BuildUnavailableScript(ScriptBuilder s, TravelLines lines, uint price, ContentRef? ticket, string? ticketName, ScriptNative wrapText)
    {
        // It starts from code after a warp, with no object selected, so it freezes everyone rather than locking one
        // object
        s.LockAll()
            .LoadText(0, TravelLines.Format(lines.Unavailable, ticketName, price))
            .CallNative(wrapText)
            .CallStd((byte)MessageBox.Default);
        if (price > 0 && ticket is { } ticketRef)
            s.AddItem(ticketRef);
        s.ReleaseAll().End();
    }

    internal static void BuildCaptainScript(
        ScriptBuilder s,
        IReadOnlyList<TravelDestination> destinations,
        TravelLines lines,
        uint price,
        ContentRef? ticket,
        string? ticketName,
        ScriptNative checkOpen,
        ScriptNative showMenu,
        ScriptNative wrapText,
        int cancelId = 127,
        ScriptNative? startJourney = null,
        ScriptNative? stepJourney = null,
        ScriptNative? depart = null)
    {
        string Format(string text) => TravelLines.Format(text, ticketName, price);
        void WrappedMsgBox(string text, MessageBox type) => s.LoadText(0, Format(text)).CallNative(wrapText).CallStd((byte)type);
        void WrappedMessage(string text) => s.LoadText(0, Format(text)).CallNative(wrapText).MessageFromData();

        var locked = s.DefineLabel("locked");
        var cancel = s.DefineLabel("cancel");

        s.Lock()
            .FacePlayer()
            .CallNative(checkOpen)
            .GotoIf("VAR_RESULT", Comparison.Equal, 0, locked);

        ScriptLabel? declined = null, noMoney = null, bagFull = null;
        if (price > 0)
        {
            var ticketRef = ticket ?? throw new ArgumentException("A Captain with a Price above 0 requires a Ticket.", nameof(ticket));
            var board = s.DefineLabel("board");
            declined = s.DefineLabel("declined");
            noMoney = s.DefineLabel("no-money");
            bagFull = s.DefineLabel("bag-full");

            s.CheckItem(ticketRef)
                .GotoIf("VAR_RESULT", Comparison.NotEqual, 0, board)
                .ShowMoneyBox(0, 0);
            WrappedMsgBox(lines.Sell, MessageBox.YesNo);
            s.GotoIf("VAR_RESULT", Comparison.Equal, 0, declined.Value)
                .CheckMoney(price)
                .GotoIf("VAR_RESULT", Comparison.Equal, 0, noMoney.Value)
                .CheckItemSpace(ticketRef)
                .GotoIf("VAR_RESULT", Comparison.Equal, 0, bagFull.Value)
                .RemoveMoney(price)
                .UpdateMoneyBox();
            WrappedMsgBox(lines.Bought, MessageBox.Default);
            s.HideMoneyBox()
                .GiveItem(ticketRef);
            WrappedMsgBox(lines.Remind, MessageBox.Default);
            s.Release()
                .End()
                .Mark(board);
        }

        WrappedMessage(lines.Board);
        s.WaitMessage()
            .CallNative(showMenu)
            .GotoIf("VAR_RESULT", Comparison.Equal, cancelId, cancel)
            .WaitState()
            .GotoIf("VAR_RESULT", Comparison.Equal, cancelId, cancel)
            .CopyVar("VAR_0x8004", "VAR_RESULT");
        WrappedMsgBox(lines.Go, MessageBox.Default);
        s.CloseMessage();

        if (price > 0)
            s.RemoveItem(ticket!.Value);

        if (startJourney is not null && stepJourney is not null)
        {
            var journeyTick = s.DefineLabel("journey-tick");
            var journeyDone = s.DefineLabel("journey-done");
            s.CallNative(startJourney)
                .GotoIf("VAR_RESULT", Comparison.Equal, 0, journeyDone)
                .Mark(journeyTick)
                .CallNative(stepJourney)
                .GotoIf("VAR_RESULT", Comparison.NotEqual, 0, journeyTick)
                .Mark(journeyDone);
        }

        if (depart is not null)
        {
            // A trip to another server: the script ends so the trip can save, and the SDK holds the picture white
            var warpHere = s.DefineLabel("warp-here");
            s.CallNative(depart)
                .GotoIf("VAR_RESULT", Comparison.Equal, 0, warpHere)
                .Release()
                .End()
                .Mark(warpHere);
        }

        if (destinations.Count == 1)
        {
            var land = destinations[0].LandsAt;
            s.Warp(land.Map, x: land.X, y: land.Y).End();
        }
        else
        {
            var warpLabels = new ScriptLabel[destinations.Count - 1];
            for (int i = 0; i < warpLabels.Length; i++)
            {
                warpLabels[i] = s.DefineLabel($"warp-{i}");
                s.GotoIf("VAR_0x8004", Comparison.Equal, i, warpLabels[i]);
            }

            var last = destinations[^1].LandsAt;
            s.Warp(last.Map, x: last.X, y: last.Y).End();

            for (int i = 0; i < warpLabels.Length; i++)
            {
                var land = destinations[i].LandsAt;
                s.Mark(warpLabels[i]).Warp(land.Map, x: land.X, y: land.Y).End();
            }
        }

        if (declined is not null)
        {
            s.Mark(declined.Value).HideMoneyBox();
            WrappedMsgBox(lines.Declined, MessageBox.Default);
            s.Release().End();
        }

        if (noMoney is not null)
        {
            s.Mark(noMoney.Value).HideMoneyBox();
            WrappedMsgBox(lines.NoMoney, MessageBox.Default);
            s.Release().End();
        }

        if (bagFull is not null)
        {
            s.Mark(bagFull.Value)
                .HideMoneyBox()
                .CallGameScript("Common_EventScript_BagIsFull")
                .Release()
                .End();
        }

        s.Mark(cancel).CloseMessage().Release().End()
            .Mark(locked);
        WrappedMsgBox(lines.Locked, MessageBox.Default);
        s.Release().End();
    }

    internal static string MovementType(TravelFacing facing) => facing switch
    {
        TravelFacing.Down => "MOVEMENT_TYPE_FACE_DOWN",
        TravelFacing.Up => "MOVEMENT_TYPE_FACE_UP",
        TravelFacing.Left => "MOVEMENT_TYPE_FACE_LEFT",
        TravelFacing.Right => "MOVEMENT_TYPE_FACE_RIGHT",
        _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "Not a TravelFacing value."),
    };

    private static bool IsValidName(string? name) =>
        !string.IsNullOrEmpty(name) && name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    private TravelDestination[] ValidateCaptain(TravelCaptain captain)
    {
        if (!IsValidName(captain.Name))
            throw new ArgumentException($"Captain Name \"{captain.Name}\" must use only lowercase ASCII letters, digits and hyphens ([a-z0-9-]).", nameof(captain));
        if (captain.Spot.Map == default)
            throw new ArgumentException($"Captain \"{captain.Name}\": Spot.Map is empty.", nameof(captain));
        if (captain.Spot.X < 0 || captain.Spot.Y < 0)
            throw new ArgumentOutOfRangeException(nameof(captain), $"Captain \"{captain.Name}\": Spot coordinates ({captain.Spot.X}, {captain.Spot.Y}) must be non-negative.");
        if (captain.Graphics == default)
            throw new ArgumentException($"Captain \"{captain.Name}\": Graphics is empty.", nameof(captain));
        if (!Enum.IsDefined(captain.Facing))
            throw new ArgumentOutOfRangeException(nameof(captain), captain.Facing, $"Captain \"{captain.Name}\": Facing is not a valid TravelFacing.");
        if (captain.LocalId is < 0 or > MaxLocalId or CameraLocalId)
            throw new ArgumentOutOfRangeException(nameof(captain), captain.LocalId, $"Captain \"{captain.Name}\": LocalId must be 0 (auto) or 1 to {MaxLocalId}, excluding {CameraLocalId} (LOCALID_CAMERA).");
        if (captain.Price > 0 && captain.Ticket is null)
            throw new ArgumentException($"Captain \"{captain.Name}\": Price is {captain.Price}, so Ticket is required.", nameof(captain));
        if (captain.Ticket is { } ticket && ticket == default)
            throw new ArgumentException($"Captain \"{captain.Name}\": Ticket is empty.", nameof(captain));
        if (captain.Lines is null)
            throw new ArgumentException($"Captain \"{captain.Name}\": Lines cannot be null.", nameof(captain));
        captain.Lines.Validate();
        if (captain.Destinations is null)
            throw new ArgumentException($"Captain \"{captain.Name}\": Destinations cannot be null.", nameof(captain));

        TravelDestination[] destinations = [.. captain.Destinations];
        if (destinations.Length is < MinDestinations or > MaxDestinations)
            throw new ArgumentOutOfRangeException(nameof(captain), destinations.Length, $"Captain \"{captain.Name}\": Destinations must have {MinDestinations} to {MaxDestinations} entries.");

        var destNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dest in destinations)
        {
            if (dest is null)
                throw new ArgumentException($"Captain \"{captain.Name}\": Destinations cannot contain a null entry.", nameof(captain));
            if (!IsValidName(dest.Name))
                throw new ArgumentException($"Captain \"{captain.Name}\": Destination Name \"{dest.Name}\" must use only lowercase ASCII letters, digits and hyphens ([a-z0-9-]).", nameof(captain));
            if (!destNames.Add(dest.Name))
                throw new ArgumentException($"Captain \"{captain.Name}\": Duplicate destination Name \"{dest.Name}\".", nameof(captain));
            if (string.IsNullOrWhiteSpace(dest.MenuName))
                throw new ArgumentException($"Captain \"{captain.Name}\", destination \"{dest.Name}\": MenuName cannot be empty.", nameof(captain));
            if (dest.Server is { } server && string.IsNullOrWhiteSpace(server))
                throw new ArgumentException($"Captain \"{captain.Name}\", destination \"{dest.Name}\": Server is blank; leave it null to stay on this server.", nameof(captain));
            if (dest.MenuName.Length > MaxMenuNameLength)
                throw new ArgumentException($"Captain \"{captain.Name}\", destination \"{dest.Name}\": MenuName \"{dest.MenuName}\" is {dest.MenuName.Length} characters; at most {MaxMenuNameLength} are allowed.", nameof(captain));
            if (dest.LandsAt.Map == default)
                throw new ArgumentException($"Captain \"{captain.Name}\", destination \"{dest.Name}\": LandsAt.Map is empty.", nameof(captain));
            if (dest.LandsAt.X < 0 || dest.LandsAt.Y < 0)
                throw new ArgumentOutOfRangeException(nameof(captain), $"Captain \"{captain.Name}\", destination \"{dest.Name}\": LandsAt coordinates ({dest.LandsAt.X}, {dest.LandsAt.Y}) must be non-negative.");
            if (dest.Opens is null)
                throw new ArgumentException($"Captain \"{captain.Name}\", destination \"{dest.Name}\": Opens cannot be null.", nameof(captain));
            if (dest.Opens is TravelGate.FlagGate flagGate && _game.HasDescriptor)
                TravelGate.ResolveFlagId(_game, flagGate.FlagName);
        }

        return destinations;
    }

    private void ValidateLines(TravelCaptain captain, string? ticketName)
    {
        var encoding = _game.Scripts.Encoding;
        foreach (var (lineName, template) in captain.Lines.AllLines())
        {
            string formatted = TravelLines.Format(template, ticketName, captain.Price);
            int byteLength = encoding.EncodeText(formatted).Length;
            if (byteLength > MaxEncodedLineBytes)
            {
                throw new ArgumentException(
                    $"Captain \"{captain.Name}\": Lines.{lineName} encodes to {byteLength} bytes; at most {MaxEncodedLineBytes} bytes are allowed (leaving room for placeholder expansion in gStringVar4).",
                    nameof(captain));
            }
        }
    }

    private static int PickLocalId(HashSet<int> usedOnMap, ContentRef map)
    {
        for (int id = DefaultLocalIdStart; id >= 1; id--)
        {
            if (id != CameraLocalId && !usedOnMap.Contains(id))
                return id;
        }

        throw new InvalidOperationException($"No automatic LocalId from {DefaultLocalIdStart} down to 1 is free on {map}.");
    }

    private void StartJourney(TravelCaptain captain, TravelDestination[] destinations, ScriptCall call)
    {
        int index = (int)call.GetVar("VAR_0x8004");
        if ((uint)index >= (uint)destinations.Length)
        {
            call.Result = 0;
            return;
        }

        var destination = destinations[index];
        var journey = destination.Journey ?? captain.Journey;
        if (journey is null)
        {
            call.Result = 0;
            return;
        }

        var state = TravelServiceHub.CurrentState;
        if (state.ParkedJourney is { } parked && !ReferenceEquals(parked, journey))
        {
            // Another journey is taking off from this map: the parked one's props go first
            parked.Cleanup(new TravelJourneyContext(state.ParkedGame ?? _game, call.Context, parked, state.ParkedCaptain!, null, state));
            state.ParkedCaptain = null;
            state.ParkedGame = null;
            state.ParkedJourney = null;
            state.ParkedMap = default;
        }

        state.ActiveTakeOffCaptain = captain;
        state.ActiveTakeOffDestination = destination;
        state.ActiveTakeOffJourney = journey;
        state.TakeOffFrame = 0;
        call.Result = 1;
    }

    private void StepJourney(ScriptCall call)
    {
        var state = TravelServiceHub.CurrentState;
        if (state.ActiveTakeOffJourney is not { } journey
            || state.ActiveTakeOffCaptain is not { } captain
            || state.ActiveTakeOffDestination is not { } destination)
        {
            call.Result = 0;
            return;
        }

        var context = new TravelJourneyContext(_game, call.Context, journey, captain, destination, state);
        bool keepGoing = journey.StepTakeOff(context, state.TakeOffFrame++);
        if (keepGoing)
        {
            call.Result = 1;
            call.WaitForNextFrame();
            return;
        }

        state.ActiveTakeOffCaptain = null;
        state.ActiveTakeOffDestination = null;
        state.ActiveTakeOffJourney = null;
        state.TakeOffFrame = 0;
        state.PendingArrival = new PendingArrival(_game, captain, destination, journey);
        call.Result = 0;
    }

    private void InstallJourneyHooks()
    {
        _game.Events.MapEntered += OnMapEntered;
        _game.Functions.HookReturn("CB2_Overworld", OnOverworldFrame);
        _game.Mod.Resetting += OnResetOrQuit;
        _game.Mod.Quitting += OnResetOrQuit;
    }

    private void LeaveJourneyTravels()
    {
        lock (JourneyTravelsSync)
            JourneyTravels.Remove(this);
    }

    internal static void ResetJourneyTravelsForTests()
    {
        lock (JourneyTravelsSync)
            JourneyTravels.Clear();
    }

    // The first mod's hook to run on a game instance drives its journeys; the others' hooks return
    private bool DrivesJourneys(JourneyMachineState state)
    {
        state.HookOwner ??= this;
        return ReferenceEquals(state.HookOwner, this);
    }

    private void OnMapEntered(MapEnteredContext e)
    {
        var state = TravelServiceHub.CurrentState;
        if (!DrivesJourneys(state))
            return;

        // A refused trip to another server warped the player back onto their own tile; the fade in starts now
        if (state.ReturnFrame == -2)
            state.ReturnFrame = 0;

        if (state.PendingArrival is { } pending && MatchesMap(pending.Destination.LandsAt.Map, e.Map))
        {
            state.PendingArrival = null;
            state.ActiveArrival = new ActiveArrival(pending.Game, pending.DepartureCaptain, pending.Destination, pending.Journey);
            state.ParkedCaptain = null;
            state.ParkedGame = null;
            state.ParkedJourney = null;
            state.ParkedMap = default;
            return;
        }

        if (state.ParkedJourney is { } parked && state.ParkedMap != e.Map)
        {
            var cleanupCtx = new TravelJourneyContext(state.ParkedGame ?? _game, e.Guest, parked, state.ParkedCaptain!, null, state);
            parked.Cleanup(cleanupCtx);
            state.ParkedCaptain = null;
            state.ParkedGame = null;
            state.ParkedJourney = null;
            state.ParkedMap = default;
        }
    }

    private void OnOverworldFrame(GuestContext guest)
    {
        if (Guest.Machine.IsUnwinding)
            return;

        var state = TravelServiceHub.CurrentState;
        if (!DrivesJourneys(state) || state.ActiveTakeOffJourney is not null)
            return;

        if (StepServerTrip(state, guest))
            return;

        if (state.ActiveArrival is { } arrival)
        {
            var adjacentCaptain = FindAdjacentCaptainSpot(arrival.Destination.LandsAt);
            var ctx = new TravelJourneyContext(arrival.Game, guest, arrival.Journey, arrival.Captain, arrival.Destination, state, adjacentCaptain);
            if (!arrival.Journey.StepArrival(ctx, arrival.Frame++))
                state.ActiveArrival = null;
            return;
        }

        var currentMap = _game.Location.Map;
        if (state.ParkedJourney is { } existing && state.ParkedMap != currentMap)
        {
            var cleanupCtx = new TravelJourneyContext(state.ParkedGame ?? _game, guest, existing, state.ParkedCaptain!, null, state);
            existing.Cleanup(cleanupCtx);
            state.ParkedCaptain = null;
            state.ParkedGame = null;
            state.ParkedJourney = null;
            state.ParkedMap = default;
        }

        if (FindJourneyCaptainOnMap(currentMap) is ({ } travel, { Journey: { } journey } captain))
        {
            state.ParkedCaptain = captain;
            state.ParkedGame = travel._game;
            state.ParkedJourney = journey;
            state.ParkedMap = currentMap;
            journey.OnMapReady(new TravelJourneyContext(travel._game, guest, journey, captain, null, state));
        }
    }

    private static void OnResetOrQuit()
    {
        try
        {
            TravelServiceHub.CurrentState.ClearAll();
        }
        catch
        {
            // No machine bound on this thread
        }
    }

    // Every mod's Captains, with the FastTravel that registered them (for its map lookups)
    private static List<(FastTravel Travel, TravelCaptain Captain)> AllCaptains()
    {
        FastTravel[] travels;
        lock (JourneyTravelsSync)
            travels = [.. JourneyTravels];

        var all = new List<(FastTravel, TravelCaptain)>();
        foreach (var travel in travels)
        {
            lock (travel._sync)
            {
                foreach (var captain in travel._captains)
                    all.Add((travel, captain));
            }
        }

        return all;
    }

    private static (FastTravel Travel, TravelCaptain Captain)? FindJourneyCaptainOnMap(MapId map)
    {
        foreach (var (travel, captain) in AllCaptains())
        {
            if (captain.Journey is not null && travel.MatchesMap(captain.Spot.Map, map))
                return (travel, captain);
        }

        return null;
    }

    private static TravelSpot? FindAdjacentCaptainSpot(TravelSpot landSpot)
    {
        foreach (var (_, captain) in AllCaptains())
        {
            if (captain.Spot.Map == landSpot.Map
                && Math.Abs(captain.Spot.X - landSpot.X) + Math.Abs(captain.Spot.Y - landSpot.Y) == 1)
            {
                return captain.Spot;
            }
        }

        return null;
    }

    private bool MatchesMap(ContentRef mapRef, MapId liveMap)
    {
        if (mapRef.BaseName is { } baseName)
            return _game.Ids.Maps.TryGetValue(baseName, out var id) && id == liveMap;
        if (mapRef.Key is { } key)
            return MapComposer.Current?.Result?.Maps.TryGetValue(key, out var added) == true && added == liveMap;
        return false;
    }

    private string? ResolveTicketDisplayName(ContentRef? ticket)
    {
        if (ticket is not { } value) return null;
        if (value.Key is { } key)
            return _ticketDisplayNames.TryGetValue(key, out string? name) ? name : key.Name;
        if (value.BaseName is { } baseName)
            return baseName.StartsWith("ITEM_", StringComparison.Ordinal) ? baseName[5..].Replace('_', ' ') : baseName;
        return null;
    }
}
