using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using ADMG101.ModApi.Servers;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.Sdk.Battles;

/// <summary>
/// Battle records for a game server: one record per battle it asked for, with both parties at the start, every turn's
/// choices and states, and the outcome. Getting it checks what it needs; <see cref="Request"/> and the server's own
/// service decide what is recorded. A single-player host never attaches the service, so nothing is recorded there.
/// </summary>
public sealed class GameBattleRecords
{
    private static readonly Lock Sync = new();
    // A game server runs every player's game in one process, each on its own thread: the record being captured belongs to
    // the machine its battle runs on, while the requests and the install are process-wide
    private static readonly PerMachine<BattleRecordMachineState> s_machines = new();
    private static readonly List<BattleRecordRequest> s_requests = [];
    private static GameBattleRecords? s_recorder;

    private readonly ExpansionGame _game;
    // Build 46's map puts gChosenMoveByBattler at 0x02001168 and the next symbol at 0x02001178: 16 bytes for
    // MAX_BATTLERS_COUNT, so each enum Move entry is 4 bytes. The layout gives no element size for a symbol.
    private const int ChosenMoveSize = 4;

    private readonly uint _turnCounter, _weather, _chosenAction, _chosenMove, _turnOrder, _battleStruct, _battleMons, _battlersCount, _battlerPartyIndexes, _battleOutcome;
    private readonly uint _trainerParameters, _partnerTrainerId, _battleTypeFlags;
    private readonly FieldAccess _opponentA, _opponentB;
    private readonly byte _useMove;
    private readonly uint _ingamePartner;
    private readonly IReadOnlyList<BattleRecordTrainerParty> _trainerParties;
    private List<(uint Bit, string Name)>? _weatherBits;
    private FrozenDictionary<int, string>? _sectionNames;
    private FrozenDictionary<int, string>? _partnerNames;

    internal GameBattleRecords(ExpansionGame game)
    {
        _game = game;
        game.RequireCapability(Capabilities.BattleRecords);
        _turnCounter = game.Symbols.Address("gBattleTurnCounter");
        _weather = game.Symbols.Address("gBattleWeather");
        _chosenAction = game.Symbols.Address("gChosenActionByBattler");
        _chosenMove = game.Symbols.Address("gChosenMoveByBattler");
        _turnOrder = game.Symbols.Address("gBattlerByTurnOrder");
        _battleStruct = game.Symbols.Address("gBattleStruct");
        _battleMons = game.Symbols.Address("gBattleMons");
        _battlersCount = game.Symbols.Address("gBattlersCount");
        _battlerPartyIndexes = game.Symbols.Address("gBattlerPartyIndexes");
        _battleOutcome = game.Symbols.Address("gBattleOutcome");
        _battleTypeFlags = game.Symbols.Address("gBattleTypeFlags");
        _trainerParameters = game.Symbols.Address("gTrainerBattleParameter");
        _partnerTrainerId = game.Symbols.Address("gPartnerTrainerId");
        _opponentA = game.Layout.Access("_TrainerBattleParameter", "opponentA");
        _opponentB = game.Layout.Access("_TrainerBattleParameter", "opponentB");
        _useMove = checked((byte)game.Layout.Constant("B_ACTION_USE_MOVE"));
        _ingamePartner = checked((uint)game.Layout.Constant("BATTLE_TYPE_INGAME_PARTNER"));
        _trainerParties = TrainerParties(game);

        bool recorder;
        lock (Sync)
        {
            recorder = s_recorder is null;
            s_recorder ??= this;
        }

        if (recorder)
        {
            Install();
        }
    }

    // Every party a battler can come from, in the game's own enum BattleTrainer order for the sides: the player's and their
    // partner's on p1, the two opponents' on p2. GetBattlerTrainer says which one a battler's Pokémon came from.
    private static IReadOnlyList<BattleRecordTrainerParty> TrainerParties(ExpansionGame game)
    {
        int partner = checked((int)game.Layout.Constant("B_TRAINER_PARTNER"));
        int opponentB = checked((int)game.Layout.Constant("B_TRAINER_OPPONENT_B"));
        return
        [
            new("player", game.Party),
            new("partner", new Party(game, partner, "gParties[B_TRAINER_PARTNER]")),
            new("opponentA", game.EnemyParty),
            new("opponentB", new Party(game, opponentB, "gParties[B_TRAINER_OPPONENT_B]")),
        ];
    }

    private static BattleRecordMachineState Machine => s_machines.Current;

    /// <summary>
    /// Asks for every battle <paramref name="wanted"/> accepts to be recorded for the game server, whatever kinds the
    /// server records itself. The record says why it was kept: <c>mod:&lt;your mod id&gt;</c>. Nothing is recorded
    /// without a server's battle-records service, so this does nothing in single player.
    /// </summary>
    /// <param name="wanted">Run on the game thread at the start of a battle with where and what kind it is.</param>
    /// <exception cref="ArgumentNullException"><paramref name="wanted"/> is null.</exception>
    public void Request(Func<BattleInfo, bool> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        lock (Sync)
        {
            s_requests.Add(new BattleRecordRequest(_game.Mod.Manifest.Id, wanted));
        }
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            s_machines.Clear();
            s_requests.Clear();
            s_recorder = null;
        }
    }

    private void Install()
    {
        // The turn boundary: once the game has ordered the turn, before any move of it runs
        _game.Functions.Wrap("SetActionsAndBattlersTurnOrder", (context, next) =>
        {
            next();
            OnTurnSet(context);
        });
        // The battle's finish: the state the last turn left, before the game recalculates the parties' stats there
        _game.Functions.Wrap("HandleEndTurn_FinishBattle", (context, next) =>
        {
            CaptureFinalState(context);
            next();
        });
        _game.Events.BattleStarted += OnBattleStarted;
        _game.Events.BattleEnded += OnBattleEnded;
        _game.Link.BattleEnded += OnLinkBattleEnded;
        _game.Link.LinkError += OnLinkError;
        _game.Mod.Resetting += OnResetting;
    }

    private void OnResetting()
    {
        var state = Machine;
        lock (state.Gate)
        {
            state.Active = null;
        }
    }

    private void OnBattleStarted(GameEventContext context)
    {
        try
        {
            Begin(context.Guest);
        }
        catch (Exception error)
        {
            _game.Mod.Log.Warn($"Battle records: this battle is not being recorded: {error.Message}");
        }
    }

    private void Begin(GuestContext guest)
    {
        // A machine runs one battle at a time, recorded or not. A BattleStarted while one is still being captured means the
        // earlier battle ended without its record (a reset or an error the SDK saw no end for): the new battle replaces it,
        // so a later end cannot save the earlier battle with this one's outcome.
        var state = Machine;
        BattleRecordCapture? replaced;
        lock (state.Gate)
        {
            replaced = state.Active;
            state.Active = null;
        }

        if (replaced is not null)
        {
            _game.Mod.Log.Warn("Battle records: a battle started before the previous one ended; the earlier battle's record was dropped.");
        }

        if (BattleRecordsHub.Server is not { } server)
        {
            return;
        }

        if (_game.Events.CurrentBattle(guest) is not { } info)
        {
            return;
        }

        string kind = KindOf(info.Kind);
        // A link battle runs on both games; only the parent keeps the match's record. Which game that is is decided at the
        // first turn boundary by IsLinkMaster, whose link state already exists then, or, where the layout has
        // BATTLE_TYPE_IS_MASTER, by that flag, which battle init sets after BattleStarted.

        string? reason = ReasonFor(server, kind, info);
        if (reason is null)
        {
            return;
        }

        // The parties, abilities, trainers and singles/doubles are taken at the first turn boundary: BattleStarted is raised
        // before the battlers are on the field and gBattleStruct is filled
        var capture = new BattleRecordCapture(kind, reason, SectionName(info.RegionMapSectionId))
        {
            ParentPending = kind == "link",
        };
        lock (state.Gate)
        {
            state.Active = capture;
        }
    }

    private bool IsParent(GuestContext guest)
    {
        // The first boundary decides: IsLinkMaster reads link state that already exists before the battle starts, and a
        // layout with BATTLE_TYPE_IS_MASTER is read from the live flags, which build 46 sets during the link handshake in
        // battle init, after BattleStarted. IsLinkMaster is required so a build cannot silently drop every link battle.
        if (_game.Layout.Constants.TryGetValue("BATTLE_TYPE_IS_MASTER", out long bit))
        {
            return (Guest.Memory.Peek<uint>(_battleTypeFlags) & unchecked((uint)bit)) != 0;
        }

        return (_game.Functions.Call(guest, "IsLinkMaster").Value & 0xFF) != 0;
    }

    private string? ReasonFor(IServerBattleRecords server, string kind, BattleInfo info)
    {
        if (server.RecordedKinds.Contains(kind))
        {
            return "setting";
        }

        BattleRecordRequest[] requests;
        lock (Sync)
        {
            requests = [.. s_requests];
        }
        foreach (var request in requests)
        {
            bool wanted;
            try
            {
                wanted = request.Wanted(info);
            }
            catch (Exception error)
            {
                _game.Mod.Log.Warn($"Battle records: a request from {request.ModId} failed: {error.Message}");
                continue;
            }

            if (wanted)
            {
                return string.IsNullOrEmpty(request.ModId) ? "mod" : $"mod:{request.ModId}";
            }
        }

        return null;
    }

    private static string KindOf(BattleKind kind) => kind switch
    {
        BattleKind.Link => "link",
        BattleKind.Trainer => "trainer",
        _ => "wild",
    };

    private List<string> TrainersOf(string kind, string type)
    {
        var trainers = new List<string>();
        if (kind != "trainer")
        {
            return trainers;
        }

        // The partner trainer is named first, as it fights on the player's side; gPartnerTrainerId is only meaningful
        // while the in-game-partner flag is set. Build 46's second-opponent field says 0xFFFF when a double battle has one
        // opponent, which is no trainer, as is 0.
        if ((Guest.Memory.Peek<uint>(_battleTypeFlags) & _ingamePartner) != 0)
        {
            Add(Guest.Memory.Peek<uint>(_partnerTrainerId));
        }

        Add(_opponentA.ReadUInt(_trainerParameters));
        if (type == "doubles")
        {
            Add(_opponentB.ReadUInt(_trainerParameters));
        }

        return trainers;

        void Add(uint id)
        {
            if (id != 0 && id != 0xFFFF)
            {
                trainers.Add(TrainerName(id));
            }
        }
    }

    // A base trainer keeps its TRAINER_ name. A partner trainer is stored as MAX_TRAINERS_COUNT + partner, an id past the
    // base trainers' range, so the trainer table has no entry for it and the layout's TRAINER_PARTNER_ constant names it.
    // An added trainer has no TRAINER_ name, so it is written by the content key that got its id; an id no added key has
    // stays a number.
    private string TrainerName(uint id)
    {
        if (id <= int.MaxValue && PartnerNames().TryGetValue((int)id, out string? partnerName))
        {
            return partnerName;
        }

        if (_game.Ids.Trainers.NameOf(checked((int)id)) is { } name)
        {
            return name;
        }

        if (_game.ContentReport is { } report && report.Added.TryGetValue(ExpansionContent.Trainers, out var added))
        {
            foreach (var (key, value) in added)
            {
                if (value == id)
                {
                    return key.ToString();
                }
            }
        }

        return id.ToString(CultureInfo.InvariantCulture);
    }

    // The layout's TRAINER_PARTNER_* constants by id, built once. The running layout has no trainer-table entry for a
    // partner, only the constant that named it.
    private FrozenDictionary<int, string> PartnerNames() => _partnerNames ??= BuildPartnerNames(_game.Layout);

    private static FrozenDictionary<int, string> BuildPartnerNames(SdkLayout layout)
    {
        var names = new Dictionary<int, string>();
        foreach (var (key, value) in layout.Constants)
        {
            if (key.StartsWith("TRAINER_PARTNER_", StringComparison.Ordinal)
                && value >= int.MinValue && value <= int.MaxValue)
            {
                names.TryAdd((int)value, key);
            }
        }

        return names.ToFrozenDictionary();
    }

    private string TypeOfBattlers() => Math.Clamp((int)Guest.Memory.Peek<byte>(_battlersCount), 0, 4) > 2 ? "doubles" : "singles";

    private void OnTurnSet(GuestContext guest)
    {
        var state = Machine;
        BattleRecordCapture? capture;
        lock (state.Gate)
        {
            capture = state.Active;
        }

        if (capture is null)
        {
            return;
        }

        try
        {
            // The first boundary is the first point the link parent can be told: IsLinkMaster already has the link state,
            // and a layout with BATTLE_TYPE_IS_MASTER has it after battle init, which runs after BattleStarted. The child
            // drops its capture for this machine so it never saves; a link battle that ends before this boundary has not
            // decided, so neither game records it
            if (capture.ParentPending)
            {
                if (!IsParent(guest))
                {
                    Drop(capture);
                    return;
                }

                capture.ParentPending = false;
            }

            EnsureSnapshot(capture, guest);
            capture.Turns.Add(SnapshotTurn(capture));
        }
        catch (Exception error)
        {
            _game.Mod.Log.Warn($"Battle records: a turn of this battle was not recorded: {error.Message}");
        }
    }

    // Taken once, at the first turn boundary when every battler is on the field; a battle that ends before one is
    // snapshotted at its end instead (not a link battle, whose capture is dropped first when no boundary decided it).
    // A game function is only called with the running callback's context: a GuestContext is valid only during the callback
    // that received it, so the capture cannot keep the one BattleStarted gave it.
    private void EnsureSnapshot(BattleRecordCapture capture, GuestContext? guest)
    {
        if (capture.Sides is not null || capture.ParentPending)
        {
            return;
        }

        string type = TypeOfBattlers();
        capture.Type = type;
        capture.Trainers = TrainersOf(capture.Kind, type);
        var trainers = TrainersOfBattlers(capture, guest);
        capture.BattlerTrainers = trainers;
        capture.Parties = [.. _trainerParties.Where(party => trainers.Values.Contains(party.Name))];
        capture.Sides = SnapshotSides(capture);
    }

    // GetBattlerTrainer says which of the four parties a battler's Pokémon came from (src/battle_controllers.c): the player's,
    // their partner's, or one of the two opponents'. A link multi battle puts each player's and each opponent's team in its own.
    // Without a live context the game cannot be asked, so the battler's side's first party is recorded instead.
    private Dictionary<int, string> TrainersOfBattlers(BattleRecordCapture capture, GuestContext? guest)
    {
        int count = BattlerCount();
        var trainers = new Dictionary<int, string>(count);
        for (int i = 0; i < count; i++)
        {
            uint party = guest is null ? uint.MaxValue : _game.Functions.Call(guest, "GetBattlerTrainer", (uint)i).Value;
            var trainer = _trainerParties.FirstOrDefault(entry => (uint)entry.Party.Trainer == (party & 0xFF));
            if (trainer is null)
            {
                if (guest is not null && !capture.WarnedTrainer)
                {
                    capture.WarnedTrainer = true;
                    _game.Mod.Log.Warn(
                        $"Battle records: GetBattlerTrainer said battler {i} came from party {party}, which is not one of the four; its side's first party is recorded.");
                }

                trainer = _trainerParties[(i & 1) == 0 ? 0 : 2];
            }

            trainers[i] = trainer.Name;
        }

        return trainers;
    }

    private BattleRecordTurn SnapshotTurn(BattleRecordCapture capture)
    {
        // The game's counter is a u16 (build 46's map gives gBattleTurnCounter two bytes); it is 0 or 1 at the first boundary
        // on different builds, and the record's own count never lags
        int turn = Math.Max((int)Guest.Memory.Peek<ushort>(_turnCounter), capture.Turns.Count + 1);
        int count = BattlerCount();
        uint structAddress = Guest.Memory.Peek<uint>(_battleStruct);
        BattleStructView? structure = structAddress != 0 ? new BattleStructView(structAddress) : null;
        var battlers = SnapshotBattlers(count);
        var choices = new List<BattleRecordChoice>(count);
        var order = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            byte action = Guest.Memory.Peek<byte>(_chosenAction + (uint)i);
            // The game fills this for every battler, the AI's included, before it orders the turn: each entry is the enum Move
            // it chose. Build 46's map puts the array at 0x02001168 and the next symbol at 0x02001178, 16 bytes for four
            // battlers, so an entry is four bytes.
            int move = checked((int)Guest.Memory.Peek<uint>(_chosenMove + (uint)(i * ChosenMoveSize)));
            int moveSlot = action == _useMove && structure.HasValue ? structure.Value.ChosenMovePositions(i) : -1;

            choices.Add(new BattleRecordChoice(
                i,
                action,
                move,
                MoveName(move),
                moveSlot,
                structure?.MoveTarget(i) ?? 0,
                structure?.MonToSwitchIntoId(i) ?? 0xFF,
                action == _useMove));

            byte ordered = Guest.Memory.Peek<byte>(_turnOrder + (uint)i);
            if (ordered < count)
            {
                order.Add(ordered);
            }
        }

        return new BattleRecordTurn(
            turn,
            WeatherName(Guest.Memory.Peek<ushort>(_weather)),
            battlers,
            choices,
            order,
            SnapshotPartyHp(capture),
            SnapshotActive(capture, count));
    }

    private int BattlerCount() => Math.Clamp((int)Guest.Memory.Peek<byte>(_battlersCount), 0, 4);

    private List<BattleRecordBattler> SnapshotBattlers(int count)
    {
        var battlers = new List<BattleRecordBattler>(count);
        for (int i = 0; i < count; i++)
        {
            var mon = BattlePokemonView.ElementAt(_battleMons, i);
            int species = checked((int)mon.Species);
            int ability = checked((int)mon.Ability);
            var stages = new int[8];
            for (int stat = 0; stat < stages.Length; stat++)
            {
                stages[stat] = mon.StatStages(stat);
            }

            battlers.Add(new BattleRecordBattler(
                i, i & 1, species, SpeciesName(species), mon.Level, mon.Hp, mon.MaxHP, mon.Status1,
                ability, AbilityName(ability), stages));
        }

        return battlers;
    }

    // The game keeps each party Pokémon's HP up to date during the battle, so the parties at a boundary are what the turn's
    // moves left behind, including a Pokémon that has fainted and been replaced in its battler slot. Each trainer's party is
    // read on its own, so a link multi battle's four teams do not borrow each other's HP.
    private IReadOnlyDictionary<string, IReadOnlyList<int>> SnapshotPartyHp(BattleRecordCapture capture) =>
        capture.Parties.ToDictionary(party => party.Name, party => PartyHp(party.Party, capture));

    // A link battle never works out the opponent's party count (gPartiesCount[B_TRAINER_OPPONENT_A] stays 0), so the count is
    // not what the parties have: the game keeps them packed from slot 0, so the slots hold them and the first without a species
    // ends the party. A slot that cannot be decoded also ends it: the slots before keep their data, and the warning says where
    private IReadOnlyList<int> PartyHp(Party party, BattleRecordCapture capture)
    {
        var hp = new List<int>(party.Capacity);
        for (int slot = 0; slot < party.Capacity; slot++)
        {
            PartyMon mon;
            try
            {
                mon = party.Read(slot);
            }
            catch (Exception error) when (IsUnreadable(error))
            {
                StopAtUnreadableSlot(capture, party, slot, hp.Count, error);
                break;
            }

            if (!mon.HasSpecies)
            {
                break;
            }

            hp.Add(mon.Hp);
        }

        return hp;
    }

    // One unreadable slot stops its party's scan rather than losing the turn or the whole record with it
    private void StopAtUnreadableSlot(BattleRecordCapture capture, Party party, int slot, int recorded, Exception error)
    {
        if (capture.WarnedPartySlot)
        {
            return;
        }

        capture.WarnedPartySlot = true;
        _game.Mod.Log.Warn(
            $"Battle records: {party.Name}[{slot}] could not be read ({error.Message}); the party is recorded up to its {recorded} slot(s) before it.");
    }

    // A read the build cannot serve (its views are not bound, an entry is outside RAM) leaves the value its caller falls
    // back to, so one unreadable field does not lose the party or the turn it belongs to
    private static bool IsUnreadable(Exception error) =>
        error is NotSupportedException or InvalidOperationException or ArgumentOutOfRangeException or InvalidDataException or KeyNotFoundException;

    // A battler's party slot comes from gBattlerPartyIndexes, the live array GetBattlerMon reads (src/battle_main.c);
    // gBattleStruct's copy is not updated when a switch-in brings in another party Pokémon. Build 46's map gives the
    // array 4 bytes for 4 battlers, so each entry is one byte.
    private int PartySlot(int battler) => Guest.Memory.Peek<byte>(_battlerPartyIndexes + (uint)battler);

    // Which party slot, of which trainer's party, each battler has active, so a party Pokémon whose HP changed can be placed
    // on the field and a switch can be told from the party slot rather than the species name
    private List<BattleRecordActive> SnapshotActive(BattleRecordCapture capture, int count)
    {
        var active = new List<BattleRecordActive>(count);
        for (int i = 0; i < count; i++)
        {
            string trainer = capture.BattlerTrainers?.GetValueOrDefault(i) ?? ((i & 1) == 0 ? "player" : "opponentA");
            active.Add(new BattleRecordActive(i, trainer, PartySlot(i)));
        }

        return active;
    }

    // The game finishes a battle through HandleEndTurn_FinishBattle: there it recalculates every party Pokémon's stats with
    // CalculateMonStats (so the EVs the battle just earned raise a Pokémon's max HP), and by the time the overworld returns
    // the enemy party may be gone. The function runs on several frames, so the first one takes what the last turn left.
    private void CaptureFinalState(GuestContext guest)
    {
        var state = Machine;
        BattleRecordCapture? capture;
        lock (state.Gate)
        {
            capture = state.Active;
            if (capture is null || capture.FinalState is not null)
            {
                return;
            }
        }

        try
        {
            // A battle that ends before its first turn boundary has no parties yet: take them here, with the same trainers
            EnsureSnapshot(capture, guest);
            int count = BattlerCount();
            IReadOnlyList<BattleRecordActive> active = SnapshotActive(capture, count);
            var finalState = new BattleRecordFinalState(SnapshotBattlers(count), SnapshotPartyHp(capture), active);
            int outcome = Guest.Memory.Peek<byte>(_battleOutcome);
            lock (state.Gate)
            {
                // The first frame whose read succeeds keeps it; one whose read threw tries again on the next frame
                if (capture.FinalState is null)
                {
                    capture.RawOutcome = outcome;
                    capture.FinalState = finalState;
                }
            }
        }
        catch (Exception error)
        {
            _game.Mod.Log.Warn($"Battle records: this battle's final state was not recorded: {error.Message}");
        }
    }

    private void OnBattleEnded(GameEventContext context)
    {
        BattleRecordCapture? capture = Active();
        // A link battle ends through CB2_ReturnFromCableClubBattle, not the overworld return
        if (capture is null || capture.Kind == "link")
        {
            return;
        }

        Finish(capture, Guest.Memory.Peek<byte>(_battleOutcome), context.Guest);
    }

    private void OnLinkBattleEnded(LinkBattleEndedContext context)
    {
        BattleRecordCapture? capture = Active();
        if (capture is null || capture.Kind != "link")
        {
            return;
        }

        Finish(capture, Guest.Memory.Peek<byte>(_battleOutcome), context.Guest);
    }

    // CB2_LinkError ends a link battle instead of raising Link.BattleEnded. The match has no result to record, and the game
    // shows its error screen next, so this machine drops the capture rather than save half a battle.
    private void OnLinkError(GameEventContext context)
    {
        BattleRecordCapture? capture = Active();
        if (capture is null || capture.Kind != "link")
        {
            return;
        }

        Drop(capture);
    }

    private BattleRecordCapture? Active()
    {
        var state = Machine;
        lock (state.Gate)
        {
            return state.Active;
        }
    }

    // The child game of a link battle keeps no record: dropping the capture leaves every later callback with nothing to do
    private void Drop(BattleRecordCapture capture)
    {
        var state = Machine;
        lock (state.Gate)
        {
            if (ReferenceEquals(state.Active, capture))
            {
                state.Active = null;
            }
        }
    }

    private void Finish(BattleRecordCapture capture, int rawOutcome, GuestContext? guest)
    {
        var state = Machine;
        // A link battle that ended before its first turn boundary never decided which game is the parent; recording it on
        // both would save the match twice, so neither game records it
        if (capture.ParentPending)
        {
            Drop(capture);
            return;
        }

        // A battle that ended before the first turn boundary still gets its parties, taken here
        try
        {
            EnsureSnapshot(capture, guest);
        }
        catch (Exception error)
        {
            _game.Mod.Log.Warn($"Battle records: this battle's parties were not recorded: {error.Message}");
        }

        // The finish took the state the last turn left and the outcome with it; a battle whose finish did not run, or whose
        // read failed, is read here instead
        BattleRecordFinalState finalState = capture.FinalState ?? ReadFinalState(capture);
        int outcome = capture.RawOutcome ?? rawOutcome;

        try
        {
            var document = new BattleRecordDocument(
                1,
                BuildSha1(),
                DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                capture.Kind,
                capture.Reason,
                capture.Trainers ?? [],
                capture.MapSection,
                capture.Type ?? "singles",
                capture.Sides ?? new BattleRecordSides(new BattleRecordSide([]), new BattleRecordSide([])),
                capture.Turns.ToArray(),
                OutcomeName(outcome),
                finalState);
            byte[] json = BattleRecordsJson.Serialize(document);
            string showdown = ShowdownLog.Build(document);
            BattleRecordsHub.Server?.Save(capture.Kind, json, showdown);
        }
        catch (Exception error)
        {
            _game.Mod.Log.Warn($"Battle records: this {capture.Kind} battle's record was not saved: {error.Message}");
        }
        finally
        {
            lock (state.Gate)
            {
                if (ReferenceEquals(state.Active, capture))
                {
                    state.Active = null;
                }
            }
        }
    }

    // The fallback when the battle's finish did not take a final state: a read at the end, which may see stats the finish
    // recalculated and an enemy party that is already gone. Each read falls back to the last turn's own.
    private BattleRecordFinalState ReadFinalState(BattleRecordCapture capture)
    {
        IReadOnlyList<BattleRecordBattler> finalBattlers;
        try
        {
            finalBattlers = SnapshotBattlers(BattlerCount());
        }
        catch (Exception)
        {
            finalBattlers = capture.Turns.Count > 0 ? capture.Turns[^1].Battlers : [];
        }

        // The last turn's moves only show here: the parties' HP and the battlers' party slots as the battle left them
        IReadOnlyDictionary<string, IReadOnlyList<int>> finalPartyHp;
        try
        {
            finalPartyHp = SnapshotPartyHp(capture);
        }
        catch (Exception)
        {
            finalPartyHp = capture.Turns.Count > 0
                ? capture.Turns[^1].PartyHp
                : new Dictionary<string, IReadOnlyList<int>>();
        }

        IReadOnlyList<BattleRecordActive> lastActive = capture.Turns.Count > 0 ? capture.Turns[^1].Active : [];
        IReadOnlyList<BattleRecordActive> finalActive;
        try
        {
            finalActive = SnapshotActive(capture, BattlerCount());
        }
        catch (Exception)
        {
            finalActive = lastActive;
        }

        return new BattleRecordFinalState(finalBattlers, finalPartyHp, finalActive);
    }

    // include/constants/battle.h: B_OUTCOME_WON 1 to B_OUTCOME_MON_TELEPORTED 10; running from a link battle adds
    // B_OUTCOME_LINK_BATTLE_RAN 0x80 to the outcome. Only a draw is a tie; a value this SDK does not know is unknown.
    private static string OutcomeName(int rawOutcome) => (rawOutcome & 0x7F) switch
    {
        1 => "p1",
        2 => "p2",
        3 => "tie",
        4 => "ran",
        5 => "ran",     // B_OUTCOME_PLAYER_TELEPORTED
        6 => "ran",     // B_OUTCOME_MON_FLED
        7 => "caught",
        8 => "ran",     // B_OUTCOME_NO_SAFARI_BALLS
        9 => "forfeited",
        10 => "ran",    // B_OUTCOME_MON_TELEPORTED
        _ => "unknown",
    };

    private BattleRecordSides SnapshotSides(BattleRecordCapture capture)
    {
        var p1 = new List<BattleRecordMon>();
        var p2 = new List<BattleRecordMon>();
        foreach (var trainer in capture.Parties)
        {
            var mons = SnapshotParty(trainer.Party, trainer.Name, capture);
            (trainer.Name is "player" or "partner" ? p1 : p2).AddRange(mons);
        }

        return new BattleRecordSides(new BattleRecordSide(p1), new BattleRecordSide(p2));
    }

    private List<BattleRecordMon> SnapshotParty(Party party, string trainer, BattleRecordCapture capture)
    {
        var mons = new List<BattleRecordMon>(party.Capacity);
        // As in PartyHp: the count is not what a link battle's opponent has, so the packed slots decide
        for (int slot = 0; slot < party.Capacity; slot++)
        {
            PartyMon mon;
            try
            {
                mon = party.Read(slot);
            }
            catch (Exception error) when (IsUnreadable(error))
            {
                StopAtUnreadableSlot(capture, party, slot, mons.Count, error);
                break;
            }

            if (!mon.HasSpecies)
            {
                break;
            }

            int species = mon.Species;
            // An egg is part of the party's slots but has no moves, stats or names to record; the Showdown team leaves it out
            if (mon.IsEgg)
            {
                mons.Add(new BattleRecordMon(
                    trainer, mon.Slot, species, "", true, 0, [], [], 0, "", 0, "", 0, "", 0, 0, [], [], []));
                continue;
            }

            var moves = mon.Moves;
            var moveNames = new string[moves.Count];
            for (int i = 0; i < moves.Count; i++)
            {
                moveNames[i] = MoveName(moves[i]);
            }

            int ability = AbilityOf(mon, species);
            var ivs = new int[6];
            var evs = new int[6];
            var stats = new int[6];
            for (int stat = 0; stat < 6; stat++)
            {
                ivs[stat] = mon.Record.Iv(stat);
                evs[stat] = mon.Record.Ev(stat);
                stats[stat] = mon.Stat(stat);
            }

            mons.Add(new BattleRecordMon(
                trainer,
                mon.Slot,
                species,
                SpeciesName(species),
                false,
                mon.Level,
                [.. moves],
                moveNames,
                mon.HeldItem,
                ItemName(mon.HeldItem),
                ability,
                AbilityName(ability),
                mon.Nature,
                NatureName(mon.Nature),
                mon.Hp,
                mon.MaxHp,
                ivs,
                evs,
                stats));
        }

        return mons;
    }

    // A Benched Pokémon's ability is its own, not the ability of whatever a battler of its side has on the field: the stored
    // record says which of its species' ability slots it has (the substruct's abilityNum).
    private int AbilityOf(PartyMon mon, int species)
    {
        try
        {
            int slot = mon.Record.AbilityNum;
            if (species > 0 && species < _game.Species.Count)
            {
                var abilities = _game.Species[species].Abilities;
                if (slot >= 0 && slot < abilities.Count)
                {
                    return abilities[slot];
                }
            }
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            // The species' ability list cannot be read, so the first is used below
        }

        return DefaultAbility(species);
    }

    private int DefaultAbility(int species)
    {
        try
        {
            if (species <= 0 || species >= _game.Species.Count)
            {
                return 0;
            }

            foreach (int ability in _game.Species[species].Abilities)
            {
                if (ability != 0)
                {
                    return ability;
                }
            }
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            // The species' abilities cannot be read, so the ability stays unknown rather than losing the Pokémon
            return 0;
        }

        return 0;
    }

    private string SpeciesName(int species)
    {
        try
        {
            return species > 0 && species < _game.Species.Count
                ? _game.Species[species].Name
                : species.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            return species.ToString(CultureInfo.InvariantCulture);
        }
    }

    private string MoveName(int move)
    {
        try
        {
            return move > 0 && move < _game.Moves.Count ? _game.Moves[move].Name ?? "" : "";
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            return "";
        }
    }

    private string ItemName(int item)
    {
        try
        {
            return item > 0 && item < _game.Items.Count ? _game.Items[item].Name ?? "" : "";
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            return "";
        }
    }

    private string AbilityName(int ability)
    {
        try
        {
            return ability > 0 && ability < _game.Abilities.Count ? _game.Abilities[ability].Name : "";
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            return "";
        }
    }

    private string NatureName(int nature)
    {
        try
        {
            return nature >= 0 && nature < _game.Natures.Count ? _game.Natures[nature].Name ?? "" : "";
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            return "";
        }
    }

    private string WeatherName(ushort weather)
    {
        if (weather == 0)
        {
            return "none";
        }

        _weatherBits ??=
        [
            .. _game.Layout.Constants
                .Where(c => c.Key.StartsWith("B_WEATHER_", StringComparison.Ordinal) && c.Value > 0 && (c.Value & (c.Value - 1)) == 0)
                .Select(c => (Bit: unchecked((uint)c.Value), Name: c.Key))
                .OrderBy(c => c.Bit),
        ];
        var names = _weatherBits.Where(c => (weather & c.Bit) != 0).Select(c => c.Name).ToList();
        return names.Count == 0 ? $"0x{weather:X4}" : string.Join(",", names);
    }

    private string SectionName(int section) => MapSectionNames.Name(_game.Layout, section, ref _sectionNames);

    private static string BuildSha1() => SdkHost.Context.RomSha1;
}

/// <summary>The game server's battle-records service, if one attached it, and every mod's requests and active record.</summary>
internal sealed class BattleRecordsHub : IServerBattleRecordsUser
{
    private BattleRecordsHub()
    {
    }

    public static BattleRecordsHub Instance { get; } = new();

    public static IServerBattleRecords? Server { get; private set; }

    public void Attach(IServerBattleRecords records)
    {
        ArgumentNullException.ThrowIfNull(records);
        Server = records;
    }

    internal static void ResetForTests()
    {
        Server = null;
        GameBattleRecords.ResetForTests();
    }
}

internal sealed class BattleRecordMachineState
{
    public Lock Gate { get; } = new();

    public BattleRecordCapture? Active { get; set; }
}

internal sealed record BattleRecordRequest(string ModId, Func<BattleInfo, bool> Wanted);

internal sealed class BattleRecordCapture(string kind, string reason, string mapSection)
{
    public string Kind { get; } = kind;

    public string Reason { get; } = reason;

    public string MapSection { get; } = mapSection;

    // A link battle's parent is decided at the first turn boundary by IsLinkMaster, whose link state is already known then,
    // or by the layout's BATTLE_TYPE_IS_MASTER flag, which battle init sets after BattleStarted; until then the capture
    // waits to learn whether this machine keeps it
    public bool ParentPending { get; set; }

    // Taken at the first turn boundary, or at the battle's end if it never reached one
    public string? Type { get; set; }

    public IReadOnlyList<string>? Trainers { get; set; }

    // Which trainer (of the four parties) each battler's Pokémon belongs to, taken with the parties
    public IReadOnlyDictionary<int, string>? BattlerTrainers { get; set; }

    // The parties of the trainers in use, in side order: the player's and their partner's, then the two opponents'
    public IReadOnlyList<BattleRecordTrainerParty> Parties { get; set; } = [];

    public BattleRecordSides? Sides { get; set; }

    // Taken once as the battle finishes, before the game recalculates the parties' stats and drops the enemy party
    public BattleRecordFinalState? FinalState { get; set; }

    // Set once a party slot cannot be decoded, so the warning is not repeated at every later boundary
    public bool WarnedPartySlot { get; set; }

    // Set once GetBattlerTrainer names no party, so its warning is not repeated at every boundary
    public bool WarnedTrainer { get; set; }

    public int? RawOutcome { get; set; }

    public List<BattleRecordTurn> Turns { get; } = [];
}

internal sealed record BattleRecordTrainerParty(string Name, Party Party);

internal static class BattleRecordsJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static byte[] Serialize(BattleRecordDocument document) => JsonSerializer.SerializeToUtf8Bytes(document, Options);
}

internal sealed record BattleRecordDocument(
    int Version,
    string Build,
    string Time,
    string Kind,
    string Reason,
    IReadOnlyList<string> Trainers,
    string MapSection,
    string Type,
    BattleRecordSides Sides,
    IReadOnlyList<BattleRecordTurn> Turns,
    string Outcome,
    BattleRecordFinalState FinalState);

internal sealed record BattleRecordSides(BattleRecordSide P1, BattleRecordSide P2);

internal sealed record BattleRecordSide(IReadOnlyList<BattleRecordMon> Party);

internal sealed record BattleRecordMon(
    string Trainer,
    int Slot,
    int Species,
    string SpeciesName,
    bool Egg,
    int Level,
    IReadOnlyList<int> Moves,
    IReadOnlyList<string> MoveNames,
    int Item,
    string ItemName,
    int Ability,
    string AbilityName,
    int Nature,
    string NatureName,
    int Hp,
    int MaxHp,
    IReadOnlyList<int> Ivs,
    IReadOnlyList<int> Evs,
    IReadOnlyList<int> Stats);

internal sealed record BattleRecordTurn(
    int Turn,
    string Weather,
    IReadOnlyList<BattleRecordBattler> Battlers,
    IReadOnlyList<BattleRecordChoice> Choices,
    IReadOnlyList<int> Order,
    IReadOnlyDictionary<string, IReadOnlyList<int>> PartyHp,
    IReadOnlyList<BattleRecordActive> Active);

/// <summary>Which trainer's party slot a battler had active (gBattlerPartyIndexes, with GetBattlerTrainer's party).</summary>
internal sealed record BattleRecordActive(int Battler, string Trainer, int Slot);

internal sealed record BattleRecordBattler(
    int Battler,
    int Side,
    int Species,
    string SpeciesName,
    int Level,
    int Hp,
    int MaxHp,
    uint Status,
    int Ability,
    string AbilityName,
    IReadOnlyList<int> StatStages);

internal sealed record BattleRecordChoice(
    int Battler,
    int Action,
    int Move,
    string MoveName,
    int MoveSlot,
    int Target,
    int SwitchTo,
    bool UsedMove);

internal sealed record BattleRecordFinalState(
    IReadOnlyList<BattleRecordBattler> Battlers,
    IReadOnlyDictionary<string, IReadOnlyList<int>> PartyHp,
    IReadOnlyList<BattleRecordActive> Active);
