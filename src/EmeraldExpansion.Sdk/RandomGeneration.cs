using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>Why a generation returned what it did.</summary>
public enum RandomGenerationStatus
{
    /// <summary>The game chose a candidate.</summary>
    Generated,

    /// <summary>The ruleset allows no candidate at all.</summary>
    NoEligibleCandidate,

    /// <summary>Candidates exist, but the game's sampled search of a large pool gave up (it draws as many times as the pool is
    /// large; the game reports it as an error); calling again may succeed. The SDK never retries by itself.</summary>
    SearchExhausted,
}

/// <summary>A generated species or item: the status, the ID (0 unless generated) and how many candidates the ruleset allows.</summary>
public sealed record RandomResult(RandomGenerationStatus Status, uint Id, uint EligibleCount);

/// <summary>A pool entry; a weight of n repeats it n times, as the game's own pools weight entries.</summary>
public readonly record struct WeightedId(uint Id, int Weight = 1);

/// <summary>A filter the game calls for each candidate: true keeps it.</summary>
public abstract record RandomFilter
{
    private RandomFilter() { }

    /// <summary>Species whose base stat total is within <paramref name="leniency"/> of <paramref name="centre"/> (the game's own
    /// <c>IsInBstRangeFilterFunc</c>). Species rulesets only.</summary>
    public static RandomFilter BaseStatTotal(ushort centre, ushort leniency) => new BaseStat(centre, leniency);

    /// <summary>Items with a hold effect (the game's own <c>IsHeldItemFilterFunc</c>). Item rulesets only.</summary>
    public static RandomFilter HeldItemsOnly { get; } = new HeldItems();

    /// <summary>The mod's own test of a candidate ID. It runs on the game thread inside the game's search, possibly once per pool
    /// entry per draw: it must not change game state or use the game's random numbers.</summary>
    public static RandomFilter Custom(Func<uint, bool> keep) => new CustomFilter(keep ?? throw new ArgumentNullException(nameof(keep)));

    internal sealed record BaseStat(ushort Centre, ushort Leniency) : RandomFilter;
    internal sealed record HeldItems : RandomFilter;
    internal sealed record CustomFilter(Func<uint, bool> Keep) : RandomFilter;
}

/// <summary>Which species a ruleset draws from and which it refuses, as the game's <c>RandomSpeciesGeneratorOptions</c>.</summary>
public sealed record SpeciesRuleset
{
    /// <summary>The species to draw from, or null for a Pokédex (<see cref="HoennDex"/>). At most 2047 entries after weighting.</summary>
    public IReadOnlyList<WeightedId>? Pool { get; init; }

    /// <summary>Draw from the Hoenn Pokédex instead of the national one (without a <see cref="Pool"/>).</summary>
    public bool HoennDex { get; init; }

    /// <summary>Refused species, compared by base species as the game does. At most 2047.</summary>
    public IReadOnlyList<uint> BannedSpecies { get; init; } = [];

    /// <summary>Refuses species the game marks as restricted legendaries (<c>isRestrictedLegendary</c>).</summary>
    public bool BanRestrictedLegendary { get; init; }
    /// <summary>Refuses species the game marks as mythical (<c>isMythical</c>).</summary>
    public bool BanMythical { get; init; }
    /// <summary>Refuses species the game marks as sub-legendaries (<c>isSubLegendary</c>).</summary>
    public bool BanSubLegendary { get; init; }
    /// <summary>Refuses species the game marks as Ultra Beasts (<c>isUltraBeast</c>).</summary>
    public bool BanUltraBeast { get; init; }
    /// <summary>Refuses species the game marks as Paradox Pokémon (<c>isParadox</c>).</summary>
    public bool BanParadox { get; init; }

    /// <summary>Pick one of the species' allowed forms at random.</summary>
    public bool RandomizeForms { get; init; }

    /// <summary>
    /// A filter every candidate must pass, or null for none. <see cref="RandomFilter.BaseStatTotal"/> or
    /// <see cref="RandomFilter.Custom"/>; <see cref="RandomFilter.HeldItemsOnly"/> is refused for species.
    /// </summary>
    public RandomFilter? Filter { get; init; }
}

/// <summary>Which items a ruleset draws from, as the game's <c>RandomItemGeneratorOptions</c>.</summary>
public sealed record ItemRuleset
{
    /// <summary>The items to draw from (<c>ITEM_NONE</c> entries weight "no item"), or null for every item. At most 65535 after weighting.</summary>
    public IReadOnlyList<WeightedId>? Pool { get; init; }

    /// <summary>Hold effects the drawn item must not have.</summary>
    public IReadOnlyList<uint> BannedHoldEffects { get; init; } = [];

    /// <summary>
    /// A filter every candidate must pass, or null for none. <see cref="RandomFilter.HeldItemsOnly"/> or
    /// <see cref="RandomFilter.Custom"/>; <see cref="RandomFilter.BaseStatTotal"/> is refused for items.
    /// </summary>
    public RandomFilter? Filter { get; init; }
}

/// <summary>A species or item ruleset: a mod's own (keyed <c>mod-id:name</c>) or one of the game's built-in option IDs.</summary>
public sealed class RandomRuleset
{
    private readonly Func<uint> _optionId;

    internal RandomRuleset(string key, bool species, Func<uint> optionId, (uint, uint)? defaultArgs = null)
    {
        Key = key;
        IsSpecies = species;
        _optionId = optionId;
        DefaultArgs = defaultArgs;
    }

    // The filter arguments a generation passes when its caller gives none: a BaseStatTotal filter's centre and leniency (the
    // game's filter reads them from the call, as getrandomspecies passes them from a script)
    internal (uint Arg1, uint Arg2)? DefaultArgs { get; }

    /// <summary>
    /// The ruleset's name: <c>mod-id:name</c> for a mod's own, or the game's source name (such as
    /// <c>SPECIES_GENERATOR_NO_SUPERMONS</c>) for a built-in one.
    /// </summary>
    public string Key { get; }

    /// <summary>True for a species ruleset, false for an item ruleset.</summary>
    public bool IsSpecies { get; }

    /// <summary>The option ID the game takes (the <c>getrandomspecies</c>/<c>getrandomitem</c> option): the same for the same mod
    /// set in every session. Known once mods have loaded.</summary>
    /// <exception cref="InvalidOperationException">Mods are still loading.</exception>
    public uint OptionId => _optionId();
}

/// <summary>
/// Emerald Expansion's random species and item generation (<c>GetRandomSpecies</c>, <c>GetRandomItem</c>, <c>GetRandomBall</c>) with
/// mods' own rulesets, as <see cref="ExpansionGame.RandomGeneration"/>. A ruleset is defined while mods load; the game draws with its
/// own random numbers, so a generation is the same on every machine with the same mod set and seed.
/// </summary>
public sealed class GameRandomGeneration
{
    /// <summary>The native entry points and layouts generation needs.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions:
        [
            "GetRandomSpecies(u32,ptr)->u32", "GetRandomItem(u32,ptr)->u32", "GetRandomBall()->u32",
            "ADMG_GetRandomSpeciesOptions(u32)->ptr", "ADMG_GetRandomItemOptions(u32)->ptr",
            "ADMG_CountRandomSpeciesCandidates(u32,ptr)->u32", "ADMG_CountRandomItemCandidates(u32,ptr)->u32",
        ],
        fields:
        [
            "RandomSpeciesGeneratorOptions.bannedSpecies:ptr", "RandomSpeciesGeneratorOptions.speciesPool:ptr", "RandomSpeciesGeneratorOptions.filterFunc:ptr",
            "RandomItemGeneratorOptions.heldItemPool:ptr", "RandomItemGeneratorOptions.bannedHoldEffects:ptr", "RandomItemGeneratorOptions.filterFunc:ptr",
            "FilterFuncArgs.arg1", "FilterFuncArgs.arg2",
        ],
        constants: ["RANDOM_SPECIES_OPTIONS_COUNT", "RANDOM_ITEM_OPTIONS_COUNT", "FILTER_FUNC_ARG_NONE", "RANDOM_MON_DEX_HOENN"]);

    private const string SpeciesPrefix = "game:random-species/", ItemPrefix = "game:random-items/";

    // Keys every mod declared, by kind; option IDs are assigned in sorted key order once mods have loaded
    private static readonly SortedSet<string> s_speciesKeys = new(StringComparer.Ordinal), s_itemKeys = new(StringComparer.Ordinal);
    private static Dictionary<string, uint>? s_speciesIds, s_itemIds;
    private static Dictionary<string, uint> s_built => s_placed.Current.Built;

    // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
    private static readonly PerMachine<Placed> s_placed = new();

    private sealed class Placed
    {
        internal readonly Dictionary<string, uint> Built = new(StringComparer.Ordinal);
    }

    private static readonly Lock s_sync = new();

    private readonly ExpansionGame _game;
    private bool _installed;

    internal GameRandomGeneration(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "random species and item generation");
        // A reset keeps the rulesets, their option IDs and their built tables: mods don't load again to define them
    }

    /// <summary>A species ruleset for <c>getrandomspecies</c> and <see cref="GenerateSpecies"/>, keyed <c>mod-id:name</c>. The key holds
    /// your mod's ID, so no other mod defines the same ruleset; defining the name again replaces your mod's
    /// earlier definition.</summary>
    /// <exception cref="InvalidOperationException">Mods have finished loading.</exception>
    public RandomRuleset DefineSpecies(string name, SpeciesRuleset rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Pool is { } pool && Expand(pool).Count is var count && (count == 0 || count > 2047))
            throw new ArgumentException("A species pool holds 1 to 2047 entries after weighting.", nameof(rules));
        if (rules.BannedSpecies.Count > 2047) throw new ArgumentException("At most 2047 banned species.", nameof(rules));
        if (rules.Filter is RandomFilter.HeldItems) throw new ArgumentException("HeldItemsOnly filters items, not species.", nameof(rules));
        (uint, uint)? args = rules.Filter is RandomFilter.BaseStat bst ? (bst.Centre, bst.Leniency) : null;
        return Define(SpeciesPrefix, name, new SpeciesDefinition(this, rules, CustomFilter(name, rules.Filter)), species: true, args);
    }

    /// <summary>An item ruleset for <c>getrandomitem</c> and <see cref="GenerateItem"/>, keyed <c>mod-id:name</c>.</summary>
    /// <exception cref="InvalidOperationException">Mods have finished loading.</exception>
    public RandomRuleset DefineItems(string name, ItemRuleset rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Pool is { } pool && Expand(pool).Count is var count && (count == 0 || count > ushort.MaxValue))
            throw new ArgumentException("An item pool holds 1 to 65535 entries after weighting.", nameof(rules));
        if (rules.BannedHoldEffects.Count > ushort.MaxValue) throw new ArgumentException("Too many banned hold effects.", nameof(rules));
        if (rules.Filter is RandomFilter.BaseStat) throw new ArgumentException("BaseStatTotal filters species, not items.", nameof(rules));
        return Define(ItemPrefix, name, new ItemDefinition(this, rules, CustomFilter(name, rules.Filter)), species: false);
    }

    /// <summary>One of the game's own option IDs by its source name (<c>SPECIES_GENERATOR_NO_SUPERMONS</c>, <c>ITEM_GENERATOR_STANDARD</c>, ...).</summary>
    public RandomRuleset BuiltIn(string sourceName)
    {
        uint id = checked((uint)_game.Layout.Constant(sourceName));
        bool species = sourceName.StartsWith("SPECIES_GENERATOR_", StringComparison.Ordinal);
        if (!species && !sourceName.StartsWith("ITEM_GENERATOR_", StringComparison.Ordinal))
            throw new ArgumentException($"{sourceName} is not a random generator option.", nameof(sourceName));
        return new RandomRuleset(sourceName, species, () => id);
    }

    /// <summary>Draws a species with the game's own generator (its random numbers advance as the game's would).</summary>
    public RandomResult GenerateSpecies(GuestContext context, RandomRuleset ruleset, uint arg1 = uint.MaxValue, uint arg2 = uint.MaxValue)
    {
        if (!ruleset.IsSpecies) throw new ArgumentException($"{ruleset.Key} is an item ruleset.", nameof(ruleset));
        return Generate(context, ruleset, arg1, arg2, "GetRandomSpecies", "ADMG_CountRandomSpeciesCandidates");
    }

    /// <summary>Draws an item with the game's own generator.</summary>
    public RandomResult GenerateItem(GuestContext context, RandomRuleset ruleset, uint arg1 = uint.MaxValue, uint arg2 = uint.MaxValue)
    {
        if (ruleset.IsSpecies) throw new ArgumentException($"{ruleset.Key} is a species ruleset.", nameof(ruleset));
        return Generate(context, ruleset, arg1, arg2, "GetRandomItem", "ADMG_CountRandomItemCandidates");
    }

    /// <summary>How many species the ruleset allows, without drawing (the game's random numbers are untouched).</summary>
    public uint CountSpecies(GuestContext context, RandomRuleset ruleset, uint arg1 = uint.MaxValue, uint arg2 = uint.MaxValue) =>
        WithArgs(context, ruleset, arg1, arg2, args => _game.Functions.Call(context, "ADMG_CountRandomSpeciesCandidates", ruleset.OptionId, args).Value);

    /// <summary>How many items the ruleset allows, without drawing.</summary>
    public uint CountItems(GuestContext context, RandomRuleset ruleset, uint arg1 = uint.MaxValue, uint arg2 = uint.MaxValue) =>
        WithArgs(context, ruleset, arg1, arg2, args => _game.Functions.Call(context, "ADMG_CountRandomItemCandidates", ruleset.OptionId, args).Value);

    /// <summary>A random Poké Ball as the game picks one for <c>BALL_RANDOM</c>.</summary>
    public uint RandomBall(GuestContext context) => _game.Functions.Call(context, "GetRandomBall").Value;

    private RandomResult Generate(GuestContext context, RandomRuleset ruleset, uint arg1, uint arg2, string generate, string count) =>
        WithArgs(context, ruleset, arg1, arg2, args =>
        {
            // Counted first (no random numbers): with nothing eligible the game's generator would stop on its own error, so it is
            // not asked to draw
            uint eligible = _game.Functions.Call(context, count, ruleset.OptionId, args).Value;
            if (eligible == 0) return new RandomResult(RandomGenerationStatus.NoEligibleCandidate, 0, 0);
            uint id = _game.Functions.Call(context, generate, ruleset.OptionId, args).Value;
            return new RandomResult(id != 0 ? RandomGenerationStatus.Generated : RandomGenerationStatus.SearchExhausted, id, eligible);
        });

    // The filter arguments live in native memory for the call; FILTER_FUNC_ARG_NONE stands for "not given"
    private T WithArgs<T>(GuestContext context, RandomRuleset ruleset, uint arg1, uint arg2, Func<uint, T> call)
    {
        if (arg1 == uint.MaxValue && arg2 == uint.MaxValue && ruleset.DefaultArgs is { } defaults) (arg1, arg2) = defaults;
        var layout = _game.Layout.Struct("FilterFuncArgs");
        uint none = checked((uint)_game.Layout.Constant("FILTER_FUNC_ARG_NONE"));
        uint args = Guest.Machine.NativeMemory.Allocate(layout.Size, "random-generation:filter-args");
        try
        {
            Guest.Memory.Write32(args + (uint)layout["arg1"].Offset, arg1 == uint.MaxValue ? none : arg1);
            Guest.Memory.Write32(args + (uint)layout["arg2"].Offset, arg2 == uint.MaxValue ? none : arg2);
            return call(args);
        }
        finally { Guest.Machine.NativeMemory.Free(args); }
    }

    private RandomRuleset Define<T>(string prefix, string name, T definition, bool species, (uint, uint)? defaultArgs = null) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Define random generation rulesets while mods load.");
        // Keyed by mod and name (a key the platform validates: letters, digits, . _ - and / in the name)
        string key = $"{_game.Mod.Manifest.Id}/{name}";
        var modKey = ModKey.Parse(prefix + key);
        lock (s_sync) (species ? s_speciesKeys : s_itemKeys).Add(key);
        _game.Mod.Provide(modKey, definition);
        Install();
        return new RandomRuleset($"{_game.Mod.Manifest.Id}:{name}", species, () => OptionIdOf(key, species), defaultArgs);
    }

    private uint OptionIdOf(string key, bool species)
    {
        if (!Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Option IDs are assigned once mods have loaded.");
        var ids = Assign(species);
        return ids.TryGetValue(key, out uint id) ? id : throw new KeyNotFoundException($"No random generation ruleset {key}.");
    }

    // Mods' rulesets take the IDs after the game's own, in sorted key order (the same IDs for the same mod set)
    private Dictionary<string, uint> Assign(bool species)
    {
        lock (s_sync)
        {
            ref var ids = ref species ? ref s_speciesIds : ref s_itemIds;
            if (ids is not null) return ids;
            uint first = checked((uint)_game.Layout.Constant(species ? "RANDOM_SPECIES_OPTIONS_COUNT" : "RANDOM_ITEM_OPTIONS_COUNT"));
            ids = (species ? s_speciesKeys : s_itemKeys).Select((key, i) => (key, id: first + (uint)i)).ToDictionary(p => p.key, p => p.id, StringComparer.Ordinal);
            if (ids.Count > 0 && ids.Values.Max() > ushort.MaxValue) throw new InvalidOperationException("Too many random generation rulesets (option IDs are 16-bit in scripts).");
            return ids;
        }
    }

    // The game asks for an option ID's options: a mod's ruleset answers for its ID, built in native memory once
    private void Install()
    {
        if (_installed) return;
        _installed = true;
        _game.Functions.Wrap("ADMG_GetRandomSpeciesOptions", (context, next) => Answer(context, next, species: true));
        _game.Functions.Wrap("ADMG_GetRandomItemOptions", (context, next) => Answer(context, next, species: false));
    }

    private void Answer(GuestContext context, Action next, bool species)
    {
        uint optionId = context.Argument(0);
        string? key = Assign(species).FirstOrDefault(p => p.Value == optionId).Key;
        if (key is null) { next(); return; }
        string prefix = species ? SpeciesPrefix : ItemPrefix;
        lock (s_sync)
        {
            if (s_built.TryGetValue(prefix + key, out uint built)) { context.Result = built; return; }
        }
        uint address = species
            ? (SdkHost.Mod.Providers.TryGetKeyed<SpeciesDefinition>(ModKey.Parse(prefix + key), out var s, out _) ? s.Build() : 0)
            : (SdkHost.Mod.Providers.TryGetKeyed<ItemDefinition>(ModKey.Parse(prefix + key), out var i, out _) ? i.Build() : 0);
        if (address == 0) { next(); return; }
        lock (s_sync) s_built[prefix + key] = address;
        context.Result = address;
    }

    // A custom filter is a native function this mod registers, keyed by the ruleset
    private uint CustomFilter(string name, RandomFilter? filter)
    {
        if (filter is not RandomFilter.CustomFilter custom) return 0;
        return _game.Mod.RegisterNativeFunction("random:filter:" + name, "u32(u32,ptr)", call => custom.Keep(call[0]) ? 1u : 0u);
    }

    private uint FilterAddress(RandomFilter? filter, uint custom) => filter switch
    {
        null => 0,
        RandomFilter.BaseStat => _game.Symbols.Address("IsInBstRangeFilterFunc") | 1u,
        RandomFilter.HeldItems => _game.Symbols.Address("IsHeldItemFilterFunc") | 1u,
        _ => custom,
    };

    private static List<uint> Expand(IReadOnlyList<WeightedId> pool) =>
        [.. pool.SelectMany(entry => entry.Weight > 0 ? Enumerable.Repeat(entry.Id, entry.Weight) : throw new ArgumentException("Weights are positive."))];

    private uint Place(IReadOnlyList<uint> values, int elementSize, string owner)
    {
        if (values.Count == 0) return 0;
        uint address = Guest.Machine.NativeMemory.Allocate(values.Count * elementSize, owner);
        for (int i = 0; i < values.Count; i++)
        {
            if (elementSize == 2) Guest.Memory.Write16(address + (uint)(i * 2), checked((ushort)values[i]));
            else Guest.Memory.Write32(address + (uint)(i * 4), values[i]);
        }
        return address;
    }

    // Writes a member through the build's layout: whole fields as little-endian values, bit-fields within their storage unit
    private static void Write(StructLayout layout, uint address, string name, uint value)
    {
        var field = layout[name];
        uint at = address + (uint)field.Offset;
        if (!field.IsBitField)
        {
            for (int i = 0; i < field.Size; i++) Guest.Memory.Write8(at + (uint)i, (byte)(value >> (8 * i)));
            return;
        }

        ulong raw = 0;
        for (int i = 0; i < field.Size; i++) raw |= (ulong)Guest.Memory.Read8(at + (uint)i) << (8 * i);
        ulong mask = ((1UL << field.BitCount) - 1) << field.BitShift;
        raw = (raw & ~mask) | (((ulong)value << field.BitShift) & mask);
        for (int i = 0; i < field.Size; i++) Guest.Memory.Write8(at + (uint)i, (byte)(raw >> (8 * i)));
    }

    private sealed record SpeciesDefinition(GameRandomGeneration Owner, SpeciesRuleset Rules, uint Custom)
    {
        public uint Build()
        {
            var game = Owner._game;
            var layout = game.Layout.Struct("RandomSpeciesGeneratorOptions");
            uint address = Guest.Machine.NativeMemory.Allocate(layout.Size, "random-generation:species-options");
            for (int i = 0; i < layout.Size; i++) Guest.Memory.Write8(address + (uint)i, 0);
            const int speciesSize = 4; // const enum Species *: a C enum, 32-bit in this build (no -fshort-enums)
            var pool = Rules.Pool is { } p ? Expand(p) : [];
            Write(layout, address, "speciesPool", Owner.Place(pool, speciesSize, "random-generation:species-pool"));
            Write(layout, address, "speciesPoolCount", (uint)pool.Count);
            Write(layout, address, "bannedSpecies", Owner.Place(Rules.BannedSpecies, speciesSize, "random-generation:banned-species"));
            Write(layout, address, "bannedSpeciesCount", (uint)Rules.BannedSpecies.Count);
            Write(layout, address, "filterFunc", Owner.FilterAddress(Rules.Filter, Custom));
            Write(layout, address, "banLegendary", Rules.BanRestrictedLegendary ? 1u : 0u);
            Write(layout, address, "banMythical", Rules.BanMythical ? 1u : 0u);
            Write(layout, address, "banSubLegendary", Rules.BanSubLegendary ? 1u : 0u);
            Write(layout, address, "banUltraBeast", Rules.BanUltraBeast ? 1u : 0u);
            Write(layout, address, "banParadox", Rules.BanParadox ? 1u : 0u);
            Write(layout, address, "randomizeForms", Rules.RandomizeForms ? 1u : 0u);
            Write(layout, address, "dexMode", Rules.HoennDex ? checked((uint)game.Layout.Constant("RANDOM_MON_DEX_HOENN")) : 0u);
            return address;
        }
    }

    private sealed record ItemDefinition(GameRandomGeneration Owner, ItemRuleset Rules, uint Custom)
    {
        public uint Build()
        {
            var layout = Owner._game.Layout.Struct("RandomItemGeneratorOptions");
            uint address = Guest.Machine.NativeMemory.Allocate(layout.Size, "random-generation:item-options");
            for (int i = 0; i < layout.Size; i++) Guest.Memory.Write8(address + (uint)i, 0);
            var pool = Rules.Pool is { } p ? Expand(p) : [];
            Write(layout, address, "heldItemPool", Owner.Place(pool, 4, "random-generation:item-pool")); // enum Item entries are u32
            Write(layout, address, "heldItemPoolCount", (uint)pool.Count);
            Write(layout, address, "bannedHoldEffects", Owner.Place(Rules.BannedHoldEffects, 4, "random-generation:banned-hold-effects"));
            Write(layout, address, "bannedHoldEffectsCount", (uint)Rules.BannedHoldEffects.Count);
            Write(layout, address, "filterFunc", Owner.FilterAddress(Rules.Filter, Custom));
            return address;
        }
    }
}

public sealed partial class ExpansionGame
{
    private GameRandomGeneration? _randomGeneration;

    /// <summary>Random species and item generation with mods' own rulesets (<see cref="GameRandomGeneration"/>).</summary>
    public GameRandomGeneration RandomGeneration => CreateOnce(ref _randomGeneration, () => new GameRandomGeneration(this));
}
