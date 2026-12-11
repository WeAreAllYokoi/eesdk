using ADMG101.GameState;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// A form-change trigger (<c>enum FormChanges</c>), named as in the source without its <c>FORM_CHANGE_</c> prefix
/// (<c>ITEM_HOLD</c>, <c>BATTLE_WEATHER</c>...). Its number comes from the build's descriptor.
/// </summary>
// aislop-ignore-next-line complexity/function-too-long -- a record struct with a primary constructor; aislop measures its whole body as one function
public readonly record struct FormChangeMethod(string Name)
{
    /// <summary>
    /// Giving the Pokémon a held item, or taking one away. The row names the item in <c>param1</c>, where none means any
    /// item, and can require an ability in <c>param2</c>.
    /// </summary>
    public static FormChangeMethod ItemHold => new("ITEM_HOLD");
    /// <summary>
    /// Using an item on the Pokémon. <c>param1</c> is the item; <c>param2</c> can limit the change to <c>DAY</c> or
    /// <c>NIGHT</c>, and <c>param3</c> lists status conditions that stop it.
    /// </summary>
    public static FormChangeMethod ItemUse => new("ITEM_USE");
    /// <summary>
    /// Using an item and then picking from a list, as the Rotom Catalog does. <c>param1</c> is the item and
    /// <c>param2</c> the list entry, counting from 0.
    /// </summary>
    public static FormChangeMethod ItemUseMultichoice => new("ITEM_USE_MULTICHOICE");
    /// <summary>
    /// Whether the Pokémon knows a move; this is how Keldeo's form follows Secret Sword. <c>param1</c> is the move. When
    /// <c>param2</c> is <c>WHEN_LEARNED</c> the row applies while the move is known, and when it's <c>WHEN_FORGOTTEN</c>,
    /// while it isn't.
    /// </summary>
    public static FormChangeMethod Move => new("MOVE");
    /// <summary>Being taken out of the PC or the daycare. There are no parameters.</summary>
    public static FormChangeMethod Withdraw => new("WITHDRAW");
    /// <summary>Being put into the PC or the daycare. There are no parameters.</summary>
    public static FormChangeMethod Deposit => new("DEPOSIT");
    /// <summary>Fainting, in battle or from poison in the overworld. There are no parameters.</summary>
    public static FormChangeMethod Faint => new("FAINT");
    /// <summary>
    /// The start of a battle. It applies to every party member on both sides, whether or not they're ever sent out.
    /// <c>param1</c> is an item the Pokémon must hold (none means any), and <c>param2</c> and <c>param3</c> can name a
    /// move to swap out and the move that replaces it.
    /// </summary>
    public static FormChangeMethod BeginBattle => new("BEGIN_BATTLE");
    /// <summary>Being met in the wild, as Minior is. There are no parameters.</summary>
    public static FormChangeMethod BeginWildEncounter => new("BEGIN_WILD_ENCOUNTER");
    /// <summary>
    /// The end of a battle. <c>param1</c> is an item the Pokémon must hold (none means any), and <c>param2</c> and
    /// <c>param3</c> can name a move to swap out and the move that replaces it.
    /// </summary>
    public static FormChangeMethod EndBattle => new("END_BATTLE");
    /// <summary>
    /// The end of a battle, by where it was fought, for a Pokémon that took part and didn't faint. <c>param1</c> is the
    /// battle environment. These rows are tried before <see cref="EndBattle"/>.
    /// </summary>
    public static FormChangeMethod EndBattleEnvironment => new("END_BATTLE_ENVIRONMENT");
    /// <summary>
    /// HP compared with a percentage at the end of a turn. <c>param2</c> picks the comparison: above the percentage
    /// (<c>HP_HIGHER_THAN</c>) or at or below it (<c>HP_LOWER_EQ_THAN</c>). <c>param1</c> is the ability, <c>param3</c>
    /// the percentage, and <c>param4</c> an optional minimum level.
    /// </summary>
    public static FormChangeMethod BattleHpPercentTurnEnd => new("BATTLE_HP_PERCENT_TURN_END");
    /// <summary>
    /// The same HP comparison as <see cref="BattleHpPercentTurnEnd"/>, made when the Pokémon is sent out. The parameters
    /// are the same.
    /// </summary>
    public static FormChangeMethod BattleHpPercentSendOut => new("BATTLE_HP_PERCENT_SEND_OUT");
    /// <summary>
    /// The same HP comparison as <see cref="BattleHpPercentTurnEnd"/>, made while the Pokémon uses a move. <c>param1</c>
    /// to <c>param3</c> work the same way, and <c>param4</c> is the move.
    /// </summary>
    public static FormChangeMethod BattleHpPercentDuringMove => new("BATTLE_HP_PERCENT_DURING_MOVE");
    /// <summary>
    /// The weather in battle. <c>param1</c> is the weather. <c>param2</c> can name an ability; if the Pokémon loses it,
    /// it goes back to its no-weather form.
    /// </summary>
    public static FormChangeMethod BattleWeather => new("BATTLE_WEATHER");
    /// <summary>The end of a turn, checked automatically. <c>param1</c> is the ability to check.</summary>
    public static FormChangeMethod BattleTurnEnd => new("BATTLE_TURN_END");
    /// <summary>
    /// The time of day in the overworld. <c>param1</c> is <c>DAY</c>, which covers every time except night, or
    /// <c>NIGHT</c>.
    /// </summary>
    public static FormChangeMethod TimeOfDay => new("TIME_OF_DAY");
    /// <summary>
    /// A number of days passing. The change comes with the game's daily update, which runs once the day count has moved
    /// on. <c>param1</c> is the number of days, and the countdown starts once the Pokémon changes into a form other than
    /// this row's target.
    /// </summary>
    public static FormChangeMethod DaysPassed => new("DAYS_PASSED");
    /// <summary>Having a status condition. <c>param1</c> is the status bits to match.</summary>
    public static FormChangeMethod Status => new("STATUS");
    /// <summary>
    /// The weather in the overworld. <c>param1</c> is the weather, and a row with <c>WEATHER_NONE</c> gives the default
    /// form. Each time the field weather is set, the game switches every matching Pokémon in the party to the row's
    /// species and recalculates its stats (<c>UpdateWeatherForms</c>). The same rows also choose overworld Pokémon
    /// sprites (<c>GetOverworldWeatherSpecies</c>).
    /// </summary>
    public static FormChangeMethod OverworldWeather => new("OVERWORLD_WEATHER");

    /// <summary>The source name (<c>FORM_CHANGE_ITEM_HOLD</c>).</summary>
    public string SourceName => "FORM_CHANGE_" + Name;
    /// <summary>Returns <see cref="SourceName"/>, the full constant name such as <c>FORM_CHANGE_ITEM_HOLD</c>.</summary>
    public override string ToString() => SourceName;
}

/// <summary>
/// One row of a species' form-change table (<c>struct FormChange</c>): the trigger, the species it changes into and the
/// trigger's parameters, as in <c>src/data/pokemon/form_change_tables.h</c>. <paramref name="Item"/>, when given, is
/// <c>param1</c> as an item reference (an added item resolves when content composes). For BEGIN_BATTLE and END_BATTLE rows,
/// <c>param2</c> and <c>param3</c> are the move replaced and the move that replaces it (Zacian's Behemoth Blade).
/// </summary>
public sealed record FormChangeRule(FormChangeMethod Method, ContentRef Target, ContentRef? Item = null,
    long Param1 = 0, long Param2 = 0, long Param3 = 0, long Param4 = 0);

/// <summary>A form change applied to a stored or party Pokémon.</summary>
public enum FormChangeResult
{
    /// <summary>The Pokémon changed into the rule's target (stats recalculated for a party Pokémon).</summary>
    Changed,
    /// <summary>No rule of that trigger applies now.</summary>
    NoChange,
    /// <summary>Not applied: no Pokémon there, an egg, or the field is not idle.</summary>
    Refused,
}

/// <summary>
/// Two Pokémon that fuse with an item (<c>struct Fusion</c>, DNA Splicers' Kyurem and Reshiram): <paramref name="First"/>
/// chosen first, <paramref name="Second"/> second, into <paramref name="Fused"/>, which separates with the same item. The
/// second Pokémon waits in a partner slot of the PC storage (<c>gPokemonStoragePtr->fusions</c>) while fused.
/// <paramref name="FusionMove"/> is taught on fusing and forgotten on separating; moves the separated forms cannot use are
/// forgotten (<c>FORGET_EXTRA_MOVES</c>). <paramref name="PartnerSlot"/> picks a slot from
/// <c>ADMG_FIRST_MOD_FUSION_STORAGE</c>; without it the next one no mod uses yet is taken, in definition order.
/// </summary>
public sealed record FusionDefinition(ContentRef Item, ContentRef First, ContentRef Second, ContentRef Fused,
    ContentRef? FusionMove = null, int? PartnerSlot = null);

/// <summary>
/// Forms for mods: the game's own form-change decision and its appliers at a safe boundary, typed form-change tables for
/// content rows, moves that come with an item-use form, and fusions of a mod's species. Applying a form never runs inside a
/// battle: a battle's own triggers stay with the game.
/// </summary>
public sealed class GameForms
{
    // Every loaded mod's fusions in one list: partner slots are shared by all mods, and a species' table holds every mod's rows
    private static readonly Lock s_sync = new();
    private static readonly List<(Mod Mod, GameForms Owner, FusionDefinition Definition, int Slot)> s_fusions = [];
    private static Dictionary<uint, uint> s_fusionTables => s_placed.Current.FusionTables;
    private static ref bool s_fusionsBuilt => ref s_placed.Current.FusionsBuilt;

    // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
    private static readonly PerMachine<Placed> s_placed = new();

    private sealed class Placed
    {
        internal readonly Dictionary<uint, uint> FusionTables = [];
        internal bool FusionsBuilt;
    }

    private readonly ExpansionGame _game;
    private readonly List<(ContentRef Item, ContentRef Target, ContentRef? Learn, ContentRef[] Forget)> _itemMoves = [];
    private bool _itemMovesHooked, _fusionHooked;

    /// <summary>Native entries and measured names the service uses.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["GetFormChangeTargetSpecies", "GetFormChangeTargetSpeciesBoxMon", "TryFormChange", "TryBoxMonFormChange", "GetBoxedMonPtr",
            "GetBattleFormChangeTargetSpecies", "FormChangeTimeUpdate", "UpdateDaysPassedSinceFormChange", "UpdateFollowingPokemon",
            "ADMG_ItemFormChangeMoves", "ADMG_GetFusionTable", "DeleteMove"],
        symbols: ["gPokemonStoragePtr"],
        constants: ["B_TRAINER_PLAYER", "FUSION_TERMINATOR", "MAX_FUSION_STORAGE", "ADMG_FIRST_MOD_FUSION_STORAGE"]);

    internal GameForms(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "forms");
    }

    /// <summary>The trigger's number in this build.</summary>
    public uint Value(FormChangeMethod method) => Named(method.SourceName);

    /// <summary>The species a party Pokémon would change into by <paramref name="method"/> now (its own species when none applies).</summary>
    public uint Target(GuestContext context, int slot, FormChangeMethod method) =>
        Call(context, "GetFormChangeTargetSpecies", _game.Party.AddressOf(slot), Value(method));

    /// <summary>The species a battler would change into by <paramref name="method"/>, from the battle's live state (weather, the move in use).</summary>
    public uint BattleTarget(GuestContext context, int battler, FormChangeMethod method, uint ability) =>
        Call(context, "GetBattleFormChangeTargetSpecies", (uint)battler, Value(method), ability);

    /// <summary>
    /// Applies <paramref name="method"/> to a party Pokémon as the game's <c>TryFormChange</c> does (moves of BEGIN/END_BATTLE
    /// rows, the day limit, stats). From an idle field only; the follower shows a new lead form.
    /// </summary>
    public FormChangeResult TryChangeParty(GuestContext context, int slot, FormChangeMethod method)
    {
        if (!_game.IsFieldIdle(context) || (uint)slot >= (uint)_game.Party.Count) return FormChangeResult.Refused;
        uint mon = _game.Party.AddressOf(slot);
        if (_game.Party.Read(slot).Record is { IsEgg: true }) return FormChangeResult.Refused;
        bool changed = Call(context, "TryFormChange", mon, Value(method), Named("B_TRAINER_PLAYER")) != 0;
        if (changed && slot == 0) Call(context, "UpdateFollowingPokemon");
        return changed ? FormChangeResult.Changed : FormChangeResult.NoChange;
    }

    /// <summary>Applies <paramref name="method"/> to a stored Pokémon (<c>TryBoxMonFormChange</c>: the species only). From an idle field only.</summary>
    public FormChangeResult TryChangeBoxed(GuestContext context, int box, int position, FormChangeMethod method)
    {
        if (!_game.IsFieldIdle(context)) return FormChangeResult.Refused;
        uint boxMon = Call(context, "GetBoxedMonPtr", (uint)box, (uint)position);
        if (boxMon == 0) return FormChangeResult.Refused;
        return Call(context, "TryBoxMonFormChange", boxMon, Value(method)) != 0 ? FormChangeResult.Changed : FormChangeResult.NoChange;
    }

    /// <summary>The time-of-day forms of the party (<c>FormChangeTimeUpdate</c>), for a mod that moved the clock. From an idle field only.</summary>
    public void ApplyTimeForms(GuestContext context)
    {
        RequireIdle(context);
        Call(context, "FormChangeTimeUpdate");
    }

    /// <summary>Days passed for forms with a day limit (<c>UpdateDaysPassedSinceFormChange</c>: Hoopa Unbound, Furfrou). From an idle field only.</summary>
    public void ApplyDaysPassed(GuestContext context, int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        RequireIdle(context);
        Call(context, "UpdateDaysPassedSinceFormChange", (uint)days);
    }

    /// <summary>
    /// Writes a species row's form-change table (<c>SpeciesInfo.formChangeTable</c>) from typed rules, with its terminator.
    /// Use it in the row's <c>Add</c> or <c>Patch</c> while mods load.
    /// </summary>
    public IRowWriter WriteFormChanges(IRowWriter species, IEnumerable<FormChangeRule> rules)
    {
        ArgumentNullException.ThrowIfNull(species);
        ArgumentNullException.ThrowIfNull(rules);
        var rows = rules.ToArray();
        return species.SetList("formChangeTable", rows.Select(rule => (Action<IRowWriter>)(row =>
        {
            row.Set("method", Value(rule.Method)).Set("targetSpecies", rule.Target, kind: "species");
            if (rule.Item is { } item) row.Set("param1", item, kind: "items");
            else row.Set("param1", rule.Param1);
            row.Set("param2", rule.Param2).Set("param3", rule.Param3).Set("param4", rule.Param4);
        })));
    }

    /// <summary>
    /// The moves that come with an item-use form (<c>ADMG_ItemFormChangeMoves</c>, which upstream wrote for the Rotom
    /// Catalog only): when <paramref name="item"/> has changed a Pokémon into <paramref name="target"/>, it forgets
    /// <paramref name="forget"/> and learns <paramref name="learn"/>, through the party menu's own move teaching.
    /// </summary>
    public void ItemFormMoves(ContentRef item, ContentRef target, ContentRef? learn, params ContentRef[] forget)
    {
        ArgumentNullException.ThrowIfNull(forget);
        _itemMoves.Add((item, target, learn, forget));
        if (_itemMovesHooked) return;
        _itemMovesHooked = true;
        _game.Functions.Wrap("ADMG_ItemFormChangeMoves", (c, next) =>
        {
            uint mon = c.Argument(0), used = c.Argument(1), species = c.Argument(2);
            foreach (var rule in _itemMoves)
            {
                if (Resolve(rule.Item, "items") != used || Resolve(rule.Target, "species") != species) continue;
                foreach (var move in rule.Forget) Call(c, "DeleteMove", mon, Resolve(move, "moves"));
                c.Result = rule.Learn is { } taught ? Resolve(taught, "moves") : Named("MOVE_NONE");
                return;
            }
            next();
        });
    }

    /// <summary>
    /// Defines a fusion of mods' (or base) species. The game's fusion item use (<c>ItemUseCB_Fusion</c>) then fuses and
    /// separates them, keeping the partner in its slot of the PC storage, which the save keeps. Partner slots are shared by
    /// every mod: a slot another mod's fusion uses is refused, and without <see cref="FusionDefinition.PartnerSlot"/> the
    /// next slot free across all mods is taken. A species in several mods' fusions gets every mod's rows in its table.
    /// </summary>
    /// <returns>The partner slot (<c>gPokemonStoragePtr->fusions[slot]</c>).</returns>
    /// <exception cref="InvalidOperationException">The slot is in use by a fusion of this mod or another, naming it.</exception>
    public int DefineFusion(FusionDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Define fusions while mods load, before content freezes.");
        int first = (int)Named("ADMG_FIRST_MOD_FUSION_STORAGE"), max = (int)Named("MAX_FUSION_STORAGE");
        int slot;
        lock (s_sync)
        {
            var used = Loaded().ToList();
            slot = definition.PartnerSlot ?? Enumerable.Range(first, max - first).FirstOrDefault(s => used.All(f => f.Slot != s), -1);
            if (slot < first || slot >= max)
                throw new ArgumentOutOfRangeException(nameof(definition), $"Fusion partner slots for mods are {first}-{max - 1}; none is free or {slot} is outside them.");
            if (used.FirstOrDefault(f => f.Slot == slot) is { Mod: { } owner })
                throw new InvalidOperationException($"Fusion partner slot {slot} is already used by {(owner == _game.Mod ? "this mod" : owner.Manifest.Id)}.");
            s_fusions.Add((_game.Mod, this, definition, slot));
        }
        if (!_fusionHooked)
        {
            _fusionHooked = true;
            _game.Functions.Wrap("ADMG_GetFusionTable", (c, next) =>
            {
                uint species = c.Argument(0);
                next();
                // Every mod's wrapper answers with the same table, built once from every mod's fusions
                BuildFusionTables();
                lock (s_sync) if (s_fusionTables.TryGetValue(species, out uint table)) c.Result = table;
            });
        }
        return slot;
    }

    // The fusions of mods still loaded (a mod that failed to load was rolled back)
    private static IEnumerable<(Mod Mod, GameForms Owner, FusionDefinition Definition, int Slot)> Loaded() =>
        s_fusions.Where(f => SdkHost.Mod.LoadedMods.Contains(f.Mod));

    /// <summary>Test seam: the fusions of a finished process.</summary>
    internal static void ResetFusions() { lock (s_sync) { s_fusions.Clear(); s_placed.Clear(); } }

    /// <summary>The Pokémon waiting in a fusion partner slot, or null when the slot is empty.</summary>
    public PokemonRecord? FusionPartner(int slot)
    {
        if ((uint)slot >= Named("MAX_FUSION_STORAGE")) throw new ArgumentOutOfRangeException(nameof(slot));
        var layout = _game.Layout.StateLayout ?? throw new NotSupportedException("The SDK carries no Pokémon codec for this build.");
        uint storage = _game.SaveBlocks.PokemonStorage;
        int size = _game.Layout.Struct("Pokemon").Size;
        uint address = storage + (uint)_game.Layout.Struct("PokemonStorage")["fusions"].Offset + (uint)(slot * size);
        if (!Guest.Memory.TryGetSpan(address, size, out var bytes)) return null;
        var record = PokemonRecord.Decode(layout, bytes, Content.ExpansionContent.AddedIds());
        return record.HasSpecies ? record : null;
    }

    // Each species in a definition gets a table: the base table's rows (if any) and then every mod's rows in load order, with
    // the terminator. Built once, at the first lookup after content composed (added species have their ids then).
    private void BuildFusionTables()
    {
        lock (s_sync)
        {
            if (s_fusionsBuilt) return;
            s_fusionsBuilt = true;
        }
        var fusion = _game.Layout.Struct("Fusion");
        var bySpecies = new Dictionary<uint, List<byte[]>>();
        byte[] Row(int slot, FusionDefinition d, GameForms owner)
        {
            var row = new byte[fusion.Size];
            void Put(string field, uint value)
            {
                var member = fusion[field];
                for (int i = 0; i < member.Size; i++) row[member.Offset + i] = (byte)(value >> (8 * i));
            }
            Put("fusionStorageIndex", (uint)slot);
            Put("itemId", owner.Resolve(d.Item, "items"));
            Put("targetSpecies1", owner.Resolve(d.First, "species"));
            Put("targetSpecies2", owner.Resolve(d.Second, "species"));
            Put("fusingIntoMon", owner.Resolve(d.Fused, "species"));
            Put("fusionMove", d.FusionMove is { } move ? owner.Resolve(move, "moves") : Named("MOVE_NONE"));
            Put("extraMoveHandling", Named("FORGET_EXTRA_MOVES"));
            return row;
        }
        (Mod Mod, GameForms Owner, FusionDefinition Definition, int Slot)[] fusions;
        // The player's order: the mod highest in the list puts its rows first, so it wins where two mods' rows match
        lock (s_sync) fusions = [.. Loaded().OrderBy(f => SdkHost.Mod.RankOf(f.Mod))];
        foreach (var (_, owner, definition, slot) in fusions)
        {
            var row = Row(slot, definition, owner);
            foreach (var species in new[] { definition.First, definition.Second, definition.Fused }.Select(s => Resolve(s, "species")).Distinct())
            {
                if (!bySpecies.TryGetValue(species, out var rows)) bySpecies[species] = rows = [];
                rows.Add(row);
            }
        }
        uint terminator = Named("FUSION_TERMINATOR");
        foreach (var (species, rows) in bySpecies)
        {
            var bytes = new List<byte>();
            // The species' own base rows first (gFusionTablePointers), as the game reads them
            if (species < (uint)_game.Layout.Constant("NUM_SPECIES"))
            {
                uint baseTable = Guest.Memory.Read32(_game.Symbols.Address("gFusionTablePointers") + species * 4);
                for (uint at = baseTable; at != 0 && Guest.Memory.Read16(at) != terminator; at += (uint)fusion.Size)
                    for (int i = 0; i < fusion.Size; i++) bytes.Add(Guest.Memory.Read8(at + (uint)i));
            }
            foreach (var row in rows) bytes.AddRange(row);
            var end = new byte[fusion.Size];
            end[fusion["fusionStorageIndex"].Offset] = (byte)terminator;
            bytes.AddRange(end);
            uint address = Guest.Machine.NativeMemory.Allocate(bytes.Count, "sdk-fusion-table-" + species);
            for (int i = 0; i < bytes.Count; i++) Guest.Memory.Write8(address + (uint)i, bytes[i]);
            lock (s_sync) s_fusionTables[species] = address;
        }
    }

    private void RequireIdle(GuestContext context)
    {
        if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("Forms change at an idle field boundary (ExpansionGame.RunAtFieldBoundary).");
    }

    private uint Call(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value) : throw new InvalidDataException($"The descriptor measures no {name}.");

    internal uint Resolve(ContentRef reference, string kind)
    {
        if (reference.Id is { } id) return id;
        if (reference.BaseName is { } name) return Named(name);
        if (reference.Key is { } key && SdkHost.Registry?.Report?.Added.TryGetValue(kind, out var entries) == true && entries.TryGetValue(key, out uint added)) return added;
        throw new InvalidOperationException($"The {kind} reference {reference} has not been composed by the content registry.");
    }
}

public sealed partial class ExpansionGame
{
    private GameForms? _forms;
    /// <summary>Forms and fusions: form-change checks and appliers, typed form tables, item-form moves and fusions for mods.</summary>
    public GameForms Forms => CreateOnce(ref _forms, () => new GameForms(this));
}
