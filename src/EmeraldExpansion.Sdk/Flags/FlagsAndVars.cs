using System.Collections.Frozen;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>What the game does with a flag or var id.</summary>
public enum FlagVarKind
{
    /// <summary>The game refuses the id: its accessor records a state rejection. Never pass one.</summary>
    Invalid,

    /// <summary>Flag 0. The game accepts it and stores nothing: it always reads false, and setting it does nothing.</summary>
    None,

    /// <summary>
    /// In <c>SaveBlock1</c> and kept in the GBA save. The game clears these only for a new game, with a few exceptions it clears
    /// itself through <c>FlagClear</c> or <c>VarSet</c> (<c>FLAG_SYS_USE_STRENGTH</c> on every map load, the mystery gift vars).
    /// </summary>
    Saved,

    /// <summary>In <c>SaveBlock1</c>, but cleared on every map load (<c>ClearTempFieldEventData</c>).</summary>
    Temp,

    /// <summary>In <c>SaveBlock1</c>, kept in the save, and cleared when the day changes (<c>ClearDailyFlags</c>).</summary>
    Daily,

    /// <summary>Scratch the game never saves: special flags, special vars (pointers to RAM), and ADMG's native and text-colour scratch.</summary>
    Special,

    /// <summary>
    /// ADMG's extended banks the save does not keep (Kanto flags or vars on a build without their regional save section;
    /// feature bindings on a build whose feature-state contract doesn't list their bank): in RAM only, cleared for a new game.
    /// </summary>
    UnsavedExtended,

    /// <summary>
    /// ADMG's banks outside <c>SaveBlock1</c> that the save keeps in a section of their own: the Kanto flags and vars
    /// (regional sections; cleared for a new game, the Kanto daily flags with the daily flags too), the feature bindings
    /// (the platform's <c>platform/feature-state</c> section, each slot by its binding's name; cleared for a new game), and
    /// the added trainers' defeat flags from <c>0x10000</c> (<c>ADMG_SAVE_SECTION_EXTENDED_TRAINER_DEFEATS</c>; one per trainer
    /// mods added, zeroed when the game boots).
    /// </summary>
    SavedExtended,
}

/// <summary>
/// What the game's flags and its vars have in common: which ids it accepts, how it keeps them, and reservations of the saved
/// ids no game code uses. <see cref="ExpansionFlags"/> and <see cref="ExpansionVars"/> add the reads and writes.
/// </summary>
public abstract class FlagVarStore
{
    // The save section that keeps an extended bank, when the build lists it as durable (include/admg_native_save.h)
    private const string ExtendedTrainerDefeatsSection = "ADMG_SAVE_SECTION_EXTENDED_TRAINER_DEFEATS";

    private readonly FrozenSet<uint> _free;
    private readonly uint _saveBlock1Pointer;
    private readonly FrozenSet<string> _durableSections;
    private readonly string _regionalSection;
    private readonly bool _bindingsSaved;
    private readonly Dictionary<FlagVarRegion, (uint Address, FieldAccess Field)> _counts = [];

    private protected FlagVarStore(ExpansionGame game, FlagVarRules rules, IdTable names, string noun, string regionalSection, string rulesSection)
    {
        Game = game;
        Rules = rules;
        Names = names;
        Noun = noun;
        _free = rules.Free.ToFrozenSet();
        _saveBlock1Pointer = game.Symbols.Address("gSaveBlock1Ptr");
        _durableSections = game.HasDescriptor ? game.Layout.Descriptor.Durable.Select(region => region.Section).ToFrozenSet() : FrozenSet<string>.Empty;
        _regionalSection = regionalSection;
        _bindingsSaved = game.HasDescriptor && BindingsSaved(game.Layout.Descriptor, rulesSection);
        foreach (var region in rules.Regions)
        {
            if (region.Count is not { } count)
            {
                continue;
            }

            _counts[region] = (game.Symbols.Address(count.Symbol), game.Layout.Access(count.Struct, count.Field));
        }
    }

    /// <summary>The build's rules for these ids: its ranges, the ids it refuses inside them, and the free saved ids.</summary>
    public FlagVarRules Rules { get; }

    /// <summary>The build's names for these ids (<c>FLAG_</c> or <c>VAR_</c> macros).</summary>
    public IdTable Names { get; }

    internal ExpansionGame Game { get; }

    // "flag" or "var", for messages and reservations
    internal string Noun { get; }

    /// <summary><c>gSaveBlock1Ptr</c>: 0 until the game sets up its save blocks.</summary>
    internal uint SaveBlock1 => Guest.Memory.Peek<uint>(_saveBlock1Pointer);

    /// <summary>
    /// What the game does with <paramref name="id"/>. <see cref="FlagVarRules.RegionOf"/> has the details of its range. Ids are
    /// 32 bits: on build 41 the added trainers' defeat flags start at <c>0x10000</c>, and an id there is valid only while a
    /// trainer that many places past the first added one exists (the game's count, read when you ask).
    /// </summary>
    public FlagVarKind Kind(uint id) => RegionAccepting(id) is { } region ? KindOf(region) : FlagVarKind.Invalid;

    /// <summary>Whether the game accepts <paramref name="id"/> now, so its accessors record no state rejection for it.</summary>
    public bool IsValid(uint id) => RegionAccepting(id) is not null;

    /// <summary>
    /// Whether <paramref name="id"/> lives in <c>SaveBlock1</c> and so goes into the GBA save. Temp ids do too, although every map
    /// load clears them. The banks the save keeps in sections of their own are <see cref="FlagVarKind.SavedExtended"/>, not this.
    /// </summary>
    public bool IsSaved(uint id) => Rules.RegionOf(id) is { IsSaved: true };

    /// <summary>The id of a <c>FLAG_</c> or <c>VAR_</c> name of this build, checked to be one the game accepts.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The name's value is an id the game refuses.</exception>
    public uint IdOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int value = Names[name];
        if (value < 0 || !IsValid((uint)value))
        {
            throw new ArgumentOutOfRangeException(nameof(name), name, $"{name} is {Noun} 0x{value:X4}, {Refusal((uint)value)}.");
        }

        return (uint)value;
    }

    /// <summary>
    /// Claims a saved id no code, script or data of the build uses (<see cref="FlagVarRules.Free"/>) for your mod, so no other
    /// mod that reserves ids claims it too. The reservation lasts while your mod is loaded; if your mod fails to load, it goes
    /// with it. Reserving an id you already reserved does nothing. Reserve in <see cref="IMod.Load"/>, so a
    /// conflict fails your load and names the other mod.
    /// <para>
    /// Only mods that reserve take part: game code, and mods that write the id without reserving it, know nothing of it. ADMG
    /// sets aside no GBA save space for mods (<see cref="FlagVarRules.FreeCaution"/>), so what you keep in a free id is in the
    /// player's save at your own risk.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is not one of the free saved ids.</exception>
    /// <exception cref="InvalidOperationException">Another loaded mod reserved it, or your mod is not loaded.</exception>
    public void Reserve(uint id)
    {
        if (!_free.Contains(id))
        {
            throw new ArgumentOutOfRangeException(nameof(id), id,
                $"{Noun} {Describe(id)} is not one of the {Rules.Free.Count} saved {Noun}s no game code uses (Rules.Free), so it cannot be reserved.");
        }

        Reservations.Reserve(Game.Mod, Noun, id, Describe(id));
    }

    /// <summary>Reserves the free saved id with this name (<c>FLAG_UNUSED_0x020</c>) and returns it. See <see cref="Reserve(uint)"/>.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The name's id is not one of the free saved ids.</exception>
    /// <exception cref="InvalidOperationException">Another loaded mod reserved it, or your mod is not loaded.</exception>
    public uint Reserve(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int value = Names[name];
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(name), name, $"{name} is {Noun} {value}, which is not an id.");
        }

        Reserve((uint)value);
        return (uint)value;
    }

    /// <summary>The id of the loaded mod that reserved <paramref name="id"/>, or null when none did.</summary>
    public string? ReservedBy(uint id) => Reservations.OwnerOf(Noun, id)?.Manifest.Id;

    /// <summary>
    /// Refuses, before any game code runs, a call the game would answer with a state rejection or that cannot be made from here:
    /// an id it refuses, a saved id while <c>gSaveBlock1Ptr</c> is NULL, the wrong thread or a context that is not current.
    /// </summary>
    internal void CheckCall(GuestContext context, uint id, string function)
    {
        ArgumentNullException.ThrowIfNull(context);
        var region = RegionAccepting(id)
            ?? throw new ArgumentOutOfRangeException(nameof(id), id, $"{function}({Describe(id)}) was not called: {Noun} 0x{id:X4} is {Refusal(id)}.");

        if (!Guest.Machine.IsGameThread)
        {
            throw new InvalidOperationException($"{function} can only be called on the game thread.");
        }

        context.ThrowIfNotCurrent();
        if (region.IsSaved && SaveBlock1 == 0)
        {
            throw new InvalidOperationException(
                $"{function}({Describe(id)}) was not called: the game has not set up its save blocks yet (gSaveBlock1Ptr is NULL), so it would refuse a saved {Noun} as a state rejection.");
        }
    }

    internal void CheckSavedRead(uint id)
    {
        if (!IsSaved(id))
        {
            throw new ArgumentOutOfRangeException(nameof(id), id,
                $"{Noun} {Describe(id)} is not in SaveBlock1 ({Kind(id)}); read it with Get, which asks the game, from a callback.");
        }
    }

    internal string Describe(uint id) => id <= int.MaxValue && Names.NameOf((int)id) is { } name ? $"{name} (0x{id:X4})" : $"0x{id:X4}";

    /// <summary>
    /// The region of an id the game accepts now: <see cref="FlagVarRules.RegionOf"/>, and for a counted region (the added
    /// trainers' defeat flags) only the ids below the running game's count.
    /// </summary>
    internal FlagVarRegion? RegionAccepting(uint id) =>
        Rules.RegionOf(id) is { } region && (region.Count is null || id - region.First < CountOf(region)) ? region : null;

    // How many ids of a counted region the game holds now
    private uint CountOf(FlagVarRegion region)
    {
        var (address, field) = _counts[region];
        return field.ReadUInt(address);
    }

    // Why the game refuses an id, as the end of a sentence
    internal string Refusal(uint id) => Rules.Rejected.Contains(id)
        ? "one the game refuses although it is inside a range it accepts (an ADMG reserved mirror id); its accessors would record a state rejection, which can abandon a battle start"
        : Rules.RegionOf(id) is { Count: { } count } region
            ? $"past the {CountOf(region)} ids of {region.Kind} from 0x{region.First:X4} the game holds now ({count.Symbol}.{count.Field}); its accessors would record a state rejection, which can abandon a battle start"
            : $"outside every range the game accepts ({string.Join(", ", Rules.Regions.Select(Describe))}); its accessors would record a state rejection, which can abandon a battle start";

    private static string Describe(FlagVarRegion r) =>
        r.Count is not null ? $"0x{r.First:X4} up to {r.Count.Symbol}.{r.Count.Field} ids" : r.First == r.Last ? $"0x{r.First:X4}" : $"0x{r.First:X4}-0x{r.Last:X4}";

    // Whether the build's save keeps a bank outside SaveBlock1 in a section of its own
    private FlagVarKind ExtendedKind(string section) => _durableSections.Contains(section) ? FlagVarKind.SavedExtended : FlagVarKind.UnsavedExtended;

    // Whether the build's feature-state contract lists this store's feature-binding bank. The platform then writes every
    // binding slot of the bank, by binding name, into its feature-state save section, and puts it back when the game loads.
    private static bool BindingsSaved(GameApiDescriptor descriptor, string rulesSection) =>
        descriptor.TryGetSection("featureState", out var state) && state.TryGetProperty("bindingBanks", out var banks)
        && banks.EnumerateArray().Any(bank => bank.TryGetProperty("regionSection", out var section) && section.GetString() == rulesSection
            && bank.TryGetProperty("regionKind", out var kind) && kind.GetString() == "featureBinding");

    private FlagVarKind KindOf(FlagVarRegion region) => region.Kind switch
    {
        "zero" => FlagVarKind.None,
        "temp" => FlagVarKind.Temp,
        "persistent" => FlagVarKind.Saved,
        "daily" => FlagVarKind.Daily,
        "kantoNative" => ExtendedKind(_regionalSection),
        "addedTrainerDefeats" => ExtendedKind(ExtendedTrainerDefeatsSection),
        "featureBinding" => _bindingsSaved ? FlagVarKind.SavedExtended : FlagVarKind.UnsavedExtended,
        "special" or "nativeScratch" or "textColorScratch" => FlagVarKind.Special,

        // A range a later layout adds: what it does decides
        _ => (region.IsSaved, region.Cleared) switch
        {
            (_, ClearedWhen.Always) => FlagVarKind.None,
            (true, ClearedWhen.MapLoad) => FlagVarKind.Temp,
            (true, ClearedWhen.Daily) => FlagVarKind.Daily,
            (true, _) => FlagVarKind.Saved,
            (false, ClearedWhen.NewGame) => FlagVarKind.UnsavedExtended,
            (false, _) => FlagVarKind.Special,
        },
    };
}

/// <summary>
/// The game's flags. <see cref="Get"/>, <see cref="Set"/> and <see cref="Clear"/> call the game's own <c>FlagGet</c>,
/// <c>FlagSet</c> and <c>FlagClear</c> from your callback, so other mods' hooks on them (and <see cref="GameEvents.FlagChanged"/>)
/// see your change. Every id is checked against the build's rules first, and one the game would refuse never reaches it: the
/// game counts each refused id as a state rejection, and a rejection while a battle starts abandons the battle.
/// </summary>
/// <example>
/// <code>
/// uint badge = game.Flags.IdOf("FLAG_BADGE01_GET");
/// game.RunAtFieldBoundary(ctx =>
/// {
///     if (!game.Flags.Get(ctx, badge))
///     {
///         game.Flags.Set(ctx, badge);
///     }
/// });
/// bool fromSave = game.Flags.ReadSaved(badge);   // any thread, no game code
/// </code>
/// </example>
public sealed class ExpansionFlags : FlagVarStore
{
    private readonly FieldAccess _flags;

    internal ExpansionFlags(ExpansionGame game)
        : base(game, game.Layout.Flags, game.Ids.Flags, "flag", "ADMG_SAVE_SECTION_REGIONAL_FLAGS", "flags")
    {
        _flags = game.Layout.Access("SaveBlock1", "flags");
    }

    /// <summary>Whether the flag is set, as the game's <c>FlagGet</c> says.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The game refuses <paramref name="id"/>; nothing was called.</exception>
    /// <exception cref="InvalidOperationException">
    /// Not on the game thread, <paramref name="context"/> is not current, or <paramref name="id"/> is saved and the game has no save
    /// blocks yet; nothing was called.
    /// </exception>
    public bool Get(GuestContext context, uint id)
    {
        CheckCall(context, id, "FlagGet");
        return (Game.Functions.Call(context, "FlagGet", id) & 0xFF) != 0;
    }

    /// <summary>Sets the flag with the game's <c>FlagSet</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The game refuses <paramref name="id"/>; nothing was called.</exception>
    /// <exception cref="InvalidOperationException">
    /// Not on the game thread, <paramref name="context"/> is not current, or <paramref name="id"/> is saved and the game has no save
    /// blocks yet; nothing was called.
    /// </exception>
    public void Set(GuestContext context, uint id)
    {
        CheckCall(context, id, "FlagSet");
        Game.Functions.Call(context, "FlagSet", id);
    }

    /// <summary>Clears the flag with the game's <c>FlagClear</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The game refuses <paramref name="id"/>; nothing was called.</exception>
    /// <exception cref="InvalidOperationException">
    /// Not on the game thread, <paramref name="context"/> is not current, or <paramref name="id"/> is saved and the game has no save
    /// blocks yet; nothing was called.
    /// </exception>
    public void Clear(GuestContext context, uint id)
    {
        CheckCall(context, id, "FlagClear");
        Game.Functions.Call(context, "FlagClear", id);
    }

    /// <summary>
    /// Reads a saved flag (temp, persistent or daily) straight from <c>SaveBlock1</c>, without calling the game, so it works on any
    /// thread and outside a callback. Off the game thread it is a snapshot that may be a frame old.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is not a saved flag; use <see cref="Get"/>.</exception>
    /// <exception cref="InvalidOperationException">The game has not set up its save blocks yet.</exception>
    public bool ReadSaved(uint id)
    {
        return TryReadSaved(id, out bool value)
            ? value
            : throw new InvalidOperationException($"Flag {Describe(id)} cannot be read: the game has not set up its save blocks yet (gSaveBlock1Ptr is NULL).");
    }

    /// <summary>
    /// Reads a saved flag like <see cref="ReadSaved"/>, or returns false while the game has no save blocks yet (before it boots,
    /// or between a reset and the copyright screen).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is not a saved flag; use <see cref="Get"/>.</exception>
    public bool TryReadSaved(uint id, out bool value)
    {
        CheckSavedRead(id);
        return TryReadSavedUnchecked(id, out value);
    }

    /// <summary>
    /// What a valid flag holds, for code already inside a game function: saved flags straight from <c>SaveBlock1</c>, the rest
    /// through <c>FlagGet</c>. False when it cannot be read without the game refusing it: an invalid id, flag 0, or a saved one
    /// while the save blocks are not set up.
    /// </summary>
    internal bool TryRead(GuestContext context, uint id, out bool value)
    {
        value = false;
        if (RegionAccepting(id) is not { } region || region.Cleared == ClearedWhen.Always)
        {
            return false;
        }

        if (region.IsSaved)
        {
            return TryReadSavedUnchecked(id, out value);
        }

        value = (Game.Functions.Call(context, "FlagGet", id) & 0xFF) != 0;
        return true;
    }

    // The id must be a saved flag
    private bool TryReadSavedUnchecked(uint id, out bool value)
    {
        uint saveBlock1 = SaveBlock1;
        value = saveBlock1 != 0 && ((_flags.ReadElement(saveBlock1, (int)(id >> 3)) >> (int)(id & 7)) & 1) != 0;
        return saveBlock1 != 0;
    }
}

/// <summary>
/// The game's vars. <see cref="Get"/> and <see cref="Set"/> call the game's own <c>VarGet</c> and <c>VarSet</c> from your callback,
/// so other mods' hooks on them (and <see cref="GameEvents.VarChanged"/>) see your change. Every id is checked against the build's
/// rules first, and one the game would refuse never reaches it.
/// </summary>
/// <example>
/// <code>
/// uint steps = game.Vars.Reserve("VAR_UNUSED_0x40F7");
/// game.RunAtFieldBoundary(ctx => game.Vars.Set(ctx, steps, game.Vars.Get(ctx, steps) + 1));
/// </code>
/// </example>
public sealed class ExpansionVars : FlagVarStore
{
    private readonly FieldAccess _vars;
    private readonly uint _first;
    private readonly uint _readMask, _writeMax;

    internal ExpansionVars(ExpansionGame game)
        : base(game, game.Layout.Vars, game.Ids.Vars, "var", "ADMG_SAVE_SECTION_REGIONAL_VARS", "vars")
    {
        _vars = game.Layout.Access("SaveBlock1", "vars");
        _first = (uint)game.Layout.Constant("VARS_START");
        // Vars are 16 bits in the packed builds and 32 in a registry-capable one: the build's VarGet and VarSet say which
        var descriptor = game.Layout.Descriptor;
        _readMask = descriptor.TryGetPrototype("VarGet", out var get) && get.Return.Code == "u32" ? uint.MaxValue : ushort.MaxValue;
        _writeMax = descriptor.TryGetPrototype("VarSet", out var set) && set.Parameters.Count == 2 && set.Parameters[1].Code == "u32" ? uint.MaxValue : ushort.MaxValue;
    }

    /// <summary>The largest value a var of this build holds: 65535, or 4294967295 in a registry-capable build.</summary>
    public uint MaxValue => _writeMax;

    /// <summary>The var's value, as the game's <c>VarGet</c> says.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The game refuses <paramref name="id"/>; nothing was called.</exception>
    /// <exception cref="InvalidOperationException">
    /// Not on the game thread, <paramref name="context"/> is not current, or <paramref name="id"/> is saved and the game has no save
    /// blocks yet; nothing was called.
    /// </exception>
    public uint Get(GuestContext context, uint id)
    {
        CheckCall(context, id, "VarGet");
        return (uint)Game.Functions.Call(context, "VarGet", id) & _readMask;
    }

    /// <summary>Sets the var with the game's <c>VarSet</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The game refuses <paramref name="id"/>; nothing was called.</exception>
    /// <exception cref="InvalidOperationException">
    /// Not on the game thread, <paramref name="context"/> is not current, or <paramref name="id"/> is saved and the game has no save
    /// blocks yet; nothing was called.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The build's vars cannot hold <paramref name="value"/> (<see cref="MaxValue"/>).</exception>
    public void Set(GuestContext context, uint id, uint value)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _writeMax);
        CheckCall(context, id, "VarSet");
        if ((Game.Functions.Call(context, "VarSet", id, value) & 0xFF) == 0)
        {
            throw new InvalidOperationException($"VarSet({Describe(id)}) found no storage for a var the layout of {Game.Identity.GameId} says it accepts; the layout does not match the running game.");
        }
    }

    /// <summary>
    /// Reads a saved var (temp or persistent) straight from <c>SaveBlock1</c>, without calling the game, so it works on any thread
    /// and outside a callback. Off the game thread it is a snapshot that may be a frame old.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is not a saved var; use <see cref="Get"/>.</exception>
    /// <exception cref="InvalidOperationException">The game has not set up its save blocks yet.</exception>
    public uint ReadSaved(uint id)
    {
        return TryReadSaved(id, out uint value)
            ? value
            : throw new InvalidOperationException($"Var {Describe(id)} cannot be read: the game has not set up its save blocks yet (gSaveBlock1Ptr is NULL).");
    }

    /// <summary>Reads a saved var like <see cref="ReadSaved"/>, or returns false while the game has no save blocks yet.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is not a saved var; use <see cref="Get"/>.</exception>
    public bool TryReadSaved(uint id, out uint value)
    {
        CheckSavedRead(id);
        return TryReadSavedUnchecked(id, out value);
    }

    /// <summary>
    /// What a valid var holds, for code already inside a game function: saved vars straight from <c>SaveBlock1</c>, the rest
    /// through <c>VarGet</c>. False when it cannot be read without the game refusing it.
    /// </summary>
    internal bool TryRead(GuestContext context, uint id, out uint value)
    {
        value = 0;
        if (RegionAccepting(id) is not { } region)
        {
            return false;
        }

        if (region.IsSaved)
        {
            return TryReadSavedUnchecked(id, out value);
        }

        value = (uint)Game.Functions.Call(context, "VarGet", id) & _readMask;
        return true;
    }

    // The id must be a saved var
    private bool TryReadSavedUnchecked(uint id, out uint value)
    {
        uint saveBlock1 = SaveBlock1;
        value = saveBlock1 != 0 ? _vars.ReadElement(saveBlock1, (int)(id - _first)) : 0;
        return saveBlock1 != 0;
    }
}
