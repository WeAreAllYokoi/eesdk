using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;
using EmeraldExpansion.Sdk.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>How the game reads an option; it decides which values the option takes.</summary>
public enum ConfigOptionKind
{
    /// <summary>Expansion's <c>GetConfig</c> table: a generation (<c>GEN_*</c>) or number, such as <c>B_CRIT_CHANCE</c>.</summary>
    Table,
    /// <summary>An on/off option: <c>TRUE</c> or <c>FALSE</c>, such as <c>OW_BERRY_MOISTURE</c>.</summary>
    Switch,
    /// <summary>A choice among named values or a numeric range, such as <c>OW_BERRY_GROWTH_RATE</c>.</summary>
    Setting,
    /// <summary>A flag or variable ID (<c>B_FLAG_*</c>, <c>B_VAR_*</c>): <c>TRUE</c> binds the target's reserved storage, <c>FALSE</c> leaves it 0.</summary>
    Binding,
    /// <summary>
    /// An option the game reads only in compiled data, such as <c>I_GEM_BOOST_POWER</c> (gem items' power): selecting a value
    /// writes the data the build measured for it into the composed tables. It takes the values measured.
    /// </summary>
    Data,
}

/// <summary>A named value an option accepts.</summary>
public sealed record ConfigOptionValue(string Constant, uint Value, string DisplayName);

/// <summary>
/// What an option is: its source name, how the game reads it, whether it can be selected in this build (and why not), and
/// the values it takes where the build describes them.
/// </summary>
public sealed record ConfigOption(string Name, ConfigOptionKind Kind, bool IsSelectable, string? Reason, string? DisplayName,
    string? Description, IReadOnlyList<ConfigOptionValue> Values, uint? Minimum, uint? Maximum);

/// <summary>
/// Emerald Expansion's configuration, set from a mod the way a romhack sets <c>include/config/*.h</c>: by the option's source
/// name and its source value, without recompiling. <c>B_CRIT_CHANCE</c> takes <c>GEN_*</c> constants, <c>OW_BERRY_MOISTURE</c>
/// takes <c>TRUE</c> or <c>FALSE</c>, <c>OW_BERRY_GROWTH_RATE</c> takes its own named values, <c>B_FLAG_INVERSE_BATTLE</c>
/// takes <c>TRUE</c> to bind a flag.
/// <code>
/// game.Config.ConfigureNamed("B_CRIT_CHANCE", "GEN_5");
/// game.Config.ConfigureNamed("OW_BERRY_MOISTURE", "TRUE");
/// game.Config.ConfigureNamed("P_BALL_INHERITANCE", "GEN_6");
/// game.Config.ConfigureNamed("B_FLAG_INVERSE_BATTLE", "TRUE");
/// </code>
/// <para>
/// Every read in the game goes through a native selector, so a selection applies everywhere at once. Without a selection an
/// option keeps its compiled value. Selections are made while mods load; where mods differ, the mod highest in the player's list wins.
/// </para>
/// <para>
/// An option that cannot be switched at run time in this build is refused with the reason (<see cref="Describe"/>): for
/// example a fixed <c>GetConfig</c> option (one whose value is also baked into data tables, header constants or battle-script
/// assembly) that the build has no measured data for, which selecting would apply only partly. A fixed option with measured
/// data is judged by that data: the build measures an option only when every read outside <c>GetConfig</c> is in a data
/// table it measures, so selecting it writes that data and nothing keeps the old value.
/// </para>
/// </summary>
public sealed class GameConfig
{
    private const string Getter = "ADMG_GetConfig", DefaultGetter = "ADMG_GetConfigDefault", Maximum = "ADMG_GetConfigMaximum", Known = "ADMG_IsConfigKnown";
    private static readonly string[] Pins = [Getter + "(u32)->u32", DefaultGetter + "(u32)->u32", Maximum + "(u32)->u32", Known + "(u32)->u32"];
    private static readonly IReadOnlyList<ConfigOptionValue> Booleans = [new("FALSE", 0, "Off"), new("TRUE", 1, "On")];
    private readonly ExpansionGame _game;
    private readonly Dictionary<string, uint> _tableTags = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, string> _tagNames = [];
    private readonly Dictionary<string, string> _tagConstants = new(StringComparer.Ordinal);
    private readonly HashSet<string> _fixed = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, string> _selected = [];
    private readonly Dictionary<ContentRef, uint> _trainerIds = [];
    private readonly Dictionary<string, IReadOnlyDictionary<uint, IReadOnlyList<DataWrite>>> _dataVariants = new(StringComparer.Ordinal);
    private readonly HashSet<string> _declared = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _dataOnly = new(StringComparer.Ordinal); // option -> source default
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<ContentRef, ModKey>> s_trainerKeys = new(StringComparer.Ordinal);
    private IReadOnlySet<string>? _settingSources;
    private bool _installed;
    private sealed record Selection(uint Value);

    // One measured change a value makes to compiled data: a field's value, or bytes the field points at (text, effect lists).
    // A measured field: a value, placed data, a pointer to a global the game already has (Symbol + Addend), or a constant
    // pointer such as NULL. Index is the element of an array field a value is for.
    // aislop-ignore-next-line complexity/too-many-params -- a positional record: these are its properties
    private sealed record DataWrite(string Table, uint Row, string Field, long? Value, byte[]? Data, string? Symbol = null, uint Addend = 0,
        uint? Pointer = null, int Index = 0)
    {
        // Writes reads a measured write without a "value" as data or a pointer, so only those leave Value null
        public long ScalarValue => Value ?? throw new InvalidDataException($"The measured write to {Table}[{Row}].{Field} has no value.");
    }

    /// <summary>The native functions of Expansion's <c>GetConfig</c> table.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(functions: Pins);

    /// <summary>
    /// What setting a table option for one trainer's battles needs: the <c>GetConfig</c> functions and the battle globals that
    /// tell whose battle is running.
    /// </summary>
    public static Requirements TrainerRequirements { get; } = Requirements.Create(
        functions: Pins,
        symbols: ["gTrainerBattleParameter", "gMain", "gBattleTypeFlags"],
        fields: ["_TrainerBattleParameter.opponentA", "_TrainerBattleParameter.opponentB", "Main.inBattle"],
        constants: ["BATTLE_TYPE_TRAINER", "BATTLE_TYPE_LINK"]);

    internal GameConfig(ExpansionGame game)
    {
        _game = game;
        var tables = game.Ids.Tables;
        if (!tables.TryGetValue("configTags", out var tags)) return;
        if (!tables.TryGetValue("configFixed", out var fixedTags) || !tables.TryGetValue("configSourcePrefixed", out var prefixed))
            throw new NotSupportedException("This build does not describe its configuration catalog, so no table option can be selected safely.");
        var sourceNames = prefixed.ToDictionary(entry => (uint)entry.Value, entry => entry.Key["ADMG_CONFIG_SOURCE_".Length..]);
        var fixedIds = fixedTags.Select(entry => (uint)entry.Value).ToHashSet();
        foreach (var (tagName, value) in tags)
        {
            if (tagName == "CONFIG_COUNT") continue;
            uint tag = checked((uint)value);
            string name = sourceNames.TryGetValue(tag, out string? source) ? source : tagName["CONFIG_".Length..];
            _tableTags.Add(name, tag);
            _tagNames[tag] = name;
            _tagConstants.Add(name, tagName);
            if (fixedIds.Contains(tag)) _fixed.Add(name);
        }

        // Options the platform added to the same selector (ADMG_CONFIG_EXTRA_DEFINITIONS): include/config options Expansion
        // reads directly rather than through GetConfig. Their tags are named CONFIG_<source name>.
        if (tables.TryGetValue("configExtraTags", out var extraTags))
            foreach (var (tagName, value) in extraTags)
            {
                string name = tagName["CONFIG_".Length..];
                uint tag = checked((uint)value);
                _tableTags.Add(name, tag);
                _tagNames[tag] = name;
                _tagConstants.Add(name, tagName);
            }

        // Options whose compiled data the build measured per value: selector
        // options also read in data, and options read only in data (ConfigOptionKind.Data)
        if (!game.Layout.Descriptor.TryGetSection("configVariants", out var variants)) return;
        foreach (var option in variants.GetProperty("options").EnumerateObject())
        {
            string macro = option.Value.RequiredString("macro");
            string name = _tableTags.ContainsKey(macro) ? macro : option.Name;
            if (!_tableTags.ContainsKey(name)) _dataOnly[name] = option.Value.RequiredString("default");
            var byValue = new Dictionary<uint, IReadOnlyList<DataWrite>>();
            foreach (var value in option.Value.GetProperty("values").EnumerateObject())
                byValue[uint.Parse(value.Name)] = [.. value.Value.EnumerateArray().SelectMany(write => Writes(game, write))];
            _dataVariants[name] = byValue;
        }
    }

    // A measured write as the SDK applies it. A scalar value is the field's bytes read as one little-endian integer; for an
    // array field (a species' types or abilities) that is split into one write per element, so content-ID elements are
    // written through the row writer like any other member.
    private static IEnumerable<DataWrite> Writes(ExpansionGame game, JsonElement write)
    {
        string table = write.RequiredString("table"), field = write.RequiredString("field");
        uint row = write.GetProperty("row").GetUInt32();
        if (!write.TryGetProperty("value", out var scalar))
        {
            yield return new DataWrite(table, row, field, null,
                write.TryGetProperty("data", out var data) ? Convert.FromHexString(data.RequiredString()) : null,
                write.TryGetProperty("symbol", out var symbol) ? symbol.GetString() : null,
                write.TryGetProperty("addend", out var addend) ? addend.GetUInt32() : 0,
                write.TryGetProperty("pointer", out var pointer) ? pointer.GetUInt32() : null);
            yield break;
        }

        var descriptor = game.Layout.Descriptor;
        if (descriptor.Table(table) is { Element: { } element, Dimensions.Count: 2 } && IsScalar(element))
        {
            // A cell of a square table of values (the type chart): the field is "[column]"
            yield return new DataWrite(table, row, field, checked((long)BigInteger.Parse(scalar.GetRawText(), CultureInfo.InvariantCulture)), null);
            yield break;
        }

        var layout = descriptor.Struct(descriptor.Table(table).Element ?? throw new NotSupportedException($"{table} is not a table of structs."))[field];
        var raw = BigInteger.Parse(scalar.GetRawText(), CultureInfo.InvariantCulture);
        if (layout.Kind != FieldKind.Array)
        {
            yield return new DataWrite(table, row, field, checked((long)raw), null);
            yield break;
        }

        int size = layout.Element?.Size ?? throw new NotSupportedException($"{table}.{field} has no element layout.");
        var mask = (BigInteger.One << (8 * size)) - 1;
        for (int index = 0; index < layout.Size / size; index++)
            yield return new DataWrite(table, row, field, checked((long)((raw >> (8 * size * index)) & mask)), null, Index: index);
    }

    /// <summary>Every option this build describes, by source name, selectable or not.</summary>
    public IReadOnlyList<string> Options => [.. Names().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Table options this build cannot switch at run time; <see cref="Describe"/> gives the reason.</summary>
    public IReadOnlyList<string> FixedOptions => [.. _fixed.Order(StringComparer.Ordinal)];

    /// <summary>Whether selecting <paramref name="option"/> applies everywhere the game reads it.</summary>
    /// <exception cref="NotSupportedException">This build has no such run-time option.</exception>
    public bool IsSelectable(string option) => Describe(option).IsSelectable;

    /// <summary>What an option is, the values it takes and whether this build can switch it.</summary>
    /// <exception cref="NotSupportedException">This build has no such run-time option.</exception>
    public ConfigOption Describe(string option)
    {
        ArgumentException.ThrowIfNullOrEmpty(option);
        if (_tableTags.ContainsKey(option))
        {
            // Measured data first: it exists only when it covers every read that makes the option fixed
            if (_dataVariants.TryGetValue(option, out var byValue))
            {
                string? blocker = DataBlocker(byValue);
                return new ConfigOption(option, ConfigOptionKind.Table, blocker is null, blocker, null,
                    $"Also changes compiled data: {byValue.Values.SelectMany(w => w).Select(w => (w.Table, w.Row)).Distinct().Count()} table rows across its values.",
                    [], byValue.Keys.Min(), byValue.Keys.Max());
            }

            bool fixedOption = _fixed.Contains(option);
            return new ConfigOption(option, ConfigOptionKind.Table, !fixedOption,
                fixedOption ? "its value is also baked into data tables, header constants or battle-script assembly in this build, so selecting it would apply only partly" : null,
                null, null, [], null, null);
        }

        if (_dataOnly.ContainsKey(option))
        {
            var byValue = _dataVariants[option];
            string? blocker = DataBlocker(byValue);
            return new ConfigOption(option, ConfigOptionKind.Data, blocker is null, blocker,
                null, $"Changes compiled data: {byValue.Values.SelectMany(w => w).Select(w => (w.Table, w.Row)).Distinct().Count()} table rows across its values.",
                [], byValue.Keys.Min(), byValue.Keys.Max());
        }

        if (GameFeaturePolicies.IsPolicy(option))
        {
            var policy = GameFeaturePolicies.Get(option);
            bool present = _game.FeaturePolicies.Available.Contains(option, StringComparer.Ordinal);
            return new ConfigOption(option, ConfigOptionKind.Switch, present, present ? null : "this build has no native selector for it",
                null, policy.Description, Booleans, 0, 1);
        }

        if (GameFeatureBindings.IsBinding(option))
        {
            bool present = _game.FeatureBindings.Available.Contains(option, StringComparer.Ordinal);
            return new ConfigOption(option, ConfigOptionKind.Binding, present, present ? null : "this build reserves no storage for it",
                null, null, Booleans, 0, 1);
        }

        if (SettingSources.Contains(option))
        {
            // Recognised from the descriptor; only describing a setting needs the setting natives
            var setting = _game.FeatureSettings.Describe(option);
            return new ConfigOption(option, ConfigOptionKind.Setting, true, null, setting.DisplayName, setting.Description,
                [.. setting.Values.Values.Select(v => new ConfigOptionValue(v.Constant, v.Value, v.DisplayName))],
                setting.Range?.Minimum, setting.Range?.Maximum);
        }

        throw new NotSupportedException($"{option} is not a run-time configuration option of this build.");
    }

    /// <summary>Requirements for one option, without requiring unrelated ones.</summary>
    public Requirements RequirementsFor(string option) => Describe(option).Kind switch
    {
        ConfigOptionKind.Table => Requirements.Create(functions: Pins, constants: [_tagConstants[option]]),
        ConfigOptionKind.Switch => GameFeaturePolicies.RequirementsFor(option),
        ConfigOptionKind.Binding => GameFeatureBindings.RequirementsFor(option),
        ConfigOptionKind.Data => Requirements.Create(),
        _ => _game.FeatureSettings.RequirementsFor(option),
    };

    /// <summary>Select a value for an option while mods load.</summary>
    /// <exception cref="NotSupportedException">This build has no such option, or cannot switch it at run time.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The option does not take that value.</exception>
    /// <exception cref="InvalidOperationException">Mods have finished loading.</exception>
    public void Configure(string option, uint value)
    {
        var described = Describe(option);
        if (!described.IsSelectable) throw new NotSupportedException($"{option} cannot be selected in this build: {described.Reason}.");
        if (described.Kind is ConfigOptionKind.Switch or ConfigOptionKind.Binding && value > 1)
            throw new ArgumentOutOfRangeException(nameof(value), value, $"{option} takes TRUE or FALSE.");
        switch (described.Kind)
        {
            case ConfigOptionKind.Switch: _game.FeaturePolicies.Configure(option, value != 0); return;
            case ConfigOptionKind.Binding: _game.FeatureBindings.Configure(option, value != 0); return;
            case ConfigOptionKind.Setting: _game.FeatureSettings.Configure(option, value); return;
            case ConfigOptionKind.Data:
                if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Configure options while mods load, before scene initialization.");
                if (!_dataVariants[option].ContainsKey(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, $"{option} has measured data only for {string.Join(", ", _dataVariants[option].Keys.Order())}.");
                DeclareDataPatches(option, _dataVariants[option]);
                _game.Mod.Provide(Key(option), new Selection(value));
                return;
        }

        uint tag = _tableTags[option];
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Configure options while mods load, before scene initialization.");
        _game.Validator.Require(Requirements, "native configuration options");
        if (_dataVariants.TryGetValue(option, out var variants))
        {
            if (!variants.ContainsKey(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, $"{option} has measured data only for {string.Join(", ", variants.Keys.Order())}.");
            DeclareDataPatches(option, variants);
        }

        _game.Mod.Provide(Key(option), new Selection(value));
        _selected[tag] = option;
        EnsureGetConfigWrapped();
    }

    /// <summary>
    /// Selects a value for a table option during <paramref name="trainer"/>'s battles only, by number, while mods load. During
    /// a trainer battle (not a link battle) with that trainer as either opponent the option reads <paramref name="value"/>,
    /// clamped to its storage; at any other time it reads as it would without this call. Nothing is written to the game.
    /// </summary>
    /// <exception cref="NotSupportedException">This build has no such option, cannot switch it at run time, or it isn't a table option.</exception>
    /// <exception cref="InvalidOperationException">Mods have finished loading, or the build lacks what <see cref="TrainerRequirements"/> lists.</exception>
    public void ConfigureForTrainer(ContentRef trainer, string option, uint value)
    {
        var described = Describe(option);
        if (described.Kind != ConfigOptionKind.Table)
            throw new NotSupportedException($"{option} is a {described.Kind} option; only selector options can be set for one trainer.");
        if (!described.IsSelectable)
            throw new NotSupportedException($"{option} cannot be selected in this build: {described.Reason}.");
        if (Guest.Machine.Relocations.IsFrozen)
            throw new InvalidOperationException("Configure options while mods load, before scene initialization.");
        _game.Validator.Require(TrainerRequirements, "trainer-scoped configuration options");

        var key = TrainerKey(option, trainer);
        _game.Mod.Provide(key, new Selection(value));
        s_trainerKeys.GetOrAdd(option, _ => new ConcurrentDictionary<ContentRef, ModKey>())[trainer] = key;
        EnsureGetConfigWrapped();
    }

    /// <summary>Select a value by its source constant: <c>GEN_5</c>, <c>TRUE</c>, or one of the option's own named values.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The option does not take that constant in this build.</exception>
    public void ConfigureNamed(string option, string constant) => Configure(option, ResolveConstant(option, constant));

    /// <summary>Selects a value for a table option during one trainer's battles by its source constant, as <see cref="ConfigureForTrainer"/>.</summary>
    /// <exception cref="NotSupportedException">This build has no such option, cannot switch it at run time, or it isn't a table option.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The option does not take that constant in this build.</exception>
    /// <exception cref="InvalidOperationException">Mods have finished loading, or the build lacks what <see cref="TrainerRequirements"/> lists.</exception>
    public void ConfigureNamedForTrainer(ContentRef trainer, string option, string constant) =>
        ConfigureForTrainer(trainer, option, ResolveConstant(option, constant));

    private uint ResolveConstant(string option, string constant)
    {
        ArgumentException.ThrowIfNullOrEmpty(constant);
        var described = Describe(option);
        if (described.Values.FirstOrDefault(v => v.Constant == constant) is { } named) return named.Value;
        if (described.Kind is ConfigOptionKind.Table or ConfigOptionKind.Data && _game.Layout.Descriptor.TryGetNamedValue(constant, out long measured) && measured >= 0) return checked((uint)measured);
        throw new ArgumentOutOfRangeException(nameof(constant), constant, $"{option} does not take {constant} in this build.");
    }

    private void EnsureGetConfigWrapped()
    {
        if (_installed) return;
        _game.Functions.Wrap(Getter, (context, next) =>
        {
            uint requested = context.Argument(0);
            if (TryGetTrainerValue(requested, out uint trainerValue))
            {
                context.Result = Math.Min(trainerValue, _game.Functions.Call(context, Maximum, requested).Value);
                return;
            }

            if (_selected.TryGetValue(requested, out string? name) && SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(name), out var choice, out _))
                context.Result = Math.Min(choice.Value, _game.Functions.Call(context, Maximum, requested).Value);
            else next();
        });
        _installed = true;
    }

    private bool TryGetTrainerValue(uint requested, out uint value)
    {
        value = 0;
        if (!_tagNames.TryGetValue(requested, out string? option) || !s_trainerKeys.TryGetValue(option, out var trainers))
            return false;

        List<(ContentRef Trainer, uint Value)>? active = null;
        foreach (var (trainer, key) in trainers)
        {
            if (SdkHost.Mod.Providers.TryGetKeyed<Selection>(key, out var choice, out _))
            {
                active ??= [];
                active.Add((trainer, choice.Value));
            }
        }

        if (active is null) return false;
        if (!TryReadTrainerBattleOpponents(out uint opponentA, out uint opponentB)) return false;

        uint? opponentBMatch = null;
        foreach (var (trainer, trainerValue) in active)
        {
            uint id = ResolveTrainerId(trainer);
            if (id == opponentA)
            {
                value = trainerValue;
                return true;
            }

            if (id == opponentB) opponentBMatch ??= trainerValue;
        }

        if (opponentBMatch is { } matchedB)
        {
            value = matchedB;
            return true;
        }

        return false;
    }

    private bool TryReadTrainerBattleOpponents(out uint opponentA, out uint opponentB)
    {
        opponentA = 0;
        opponentB = 0;
        uint main = _game.Symbols.Address("gMain");
        if (_game.Layout.Access("Main", "inBattle").ReadUInt(main) == 0) return false;

        uint battleTypeFlags = Guest.Memory.Read32(_game.Symbols.Address("gBattleTypeFlags"));
        uint trainerFlag = checked((uint)_game.Layout.Constant("BATTLE_TYPE_TRAINER"));
        uint linkFlag = checked((uint)_game.Layout.Constant("BATTLE_TYPE_LINK"));
        if ((battleTypeFlags & trainerFlag) == 0 || (battleTypeFlags & linkFlag) != 0) return false;

        uint battleParams = _game.Symbols.Address("gTrainerBattleParameter");
        opponentA = _game.Layout.Access("_TrainerBattleParameter", "opponentA").ReadUInt(battleParams);
        opponentB = _game.Layout.Access("_TrainerBattleParameter", "opponentB").ReadUInt(battleParams);
        return true;
    }

    private uint ResolveTrainerId(ContentRef trainer)
    {
        if (_trainerIds.TryGetValue(trainer, out uint id)) return id;
        id = _game.ContentId(ExpansionContent.Trainers, trainer);
        _trainerIds[trainer] = id;
        return id;
    }

    /// <summary>The effective value, with installed selections applied: a generation or number, 1/0 for TRUE/FALSE, or for a
    /// binding the flag or variable ID (0 when off).</summary>
    public uint Current(GuestContext context, string option) => Read(context, option, current: true);

    /// <summary>The compiled value, independent of selections.</summary>
    public uint Default(GuestContext context, string option) => Read(context, option, current: false);

    /// <summary>The largest value a <c>GetConfig</c> table option's storage holds; larger selections are clamped to it.</summary>
    public uint MaximumOf(GuestContext context, string option) => Describe(option).Kind switch
    {
        ConfigOptionKind.Table => TableRead(context, option, Maximum),
        ConfigOptionKind.Data => _dataVariants[option].Keys.Max(),
        _ => throw new NotSupportedException($"{option} is not a GetConfig table or data option."),
    };

    /// <summary>The reserved flag or variable a binding option uses when bound.</summary>
    public ushort SlotOf(string option) => Describe(option).Kind == ConfigOptionKind.Binding ? _game.FeatureBindings.Slot(option)
        : throw new NotSupportedException($"{option} is not a flag or variable option.");

    /// <summary>Options two or more mods select, and which one is used (the mod highest in the player's list).</summary>
    public static IReadOnlyList<ModKeyConflict> Conflicts =>
        [.. SdkHost.Mod.Providers.KeyedConflicts<Selection>(), .. GameFeaturePolicies.Conflicts, .. GameFeatureBindings.Conflicts, .. GameFeatureSettings.Conflicts];

    // Every row any value of the option changes gets one patch from this mod; at composition only the winning mod's patch
    // writes, and it writes the winning value's measured fields (rows that value leaves at the default get no writes).
    private void DeclareDataPatches(string option, IReadOnlyDictionary<uint, IReadOnlyList<DataWrite>> variants)
    {
        if (!_declared.Add(option)) return;
        var registry = SdkHost.Registry ?? throw new NotSupportedException($"{option} also changes compiled data, which needs a build with content registries.");
        var content = _game.Content;
        foreach (string table in variants.Values.SelectMany(w => w).Select(w => w.Table).Distinct().Where(t => KindOf(t) is null))
        {
            if (MatrixKindOf(table) is not null) DeclareMatrixWrites(option, table, variants, registry);
            else DeclareImageWrites(option, table, variants);
        }
        foreach (var (table, row) in variants.Values.SelectMany(w => w).Select(w => (w.Table, w.Row)).Distinct())
        {
            if (KindOf(table) is not { } kind) continue;
            content.Patch(kind.Name, ContentRef.Of(row), writer =>
            {
                if (!SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(option), out var choice, out string? owner) || owner != _game.Mod.Manifest.Id) return;
                foreach (var write in variants[choice.Value].Where(w => w.Table == table && w.Row == row))
                {
                    if (write.Data is { } data) writer.SetData(write.Field, data);
                    else if (PointerOf(write) is { } address) writer.SetPointer(write.Field, address);
                    else writer.Set(write.Field, write.ScalarValue, write.Index);
                }
            });
        }
    }

    private static ContentKind? KindOf(string table) => SdkHost.Registry?.Kinds.Values.FirstOrDefault(k => k.Table == table);

    private static ContentKind? MatrixKindOf(string table) => SdkHost.Registry?.Kinds.Values.FirstOrDefault(k => k.Matrix == table);

    private static bool IsScalar(string element) => element is "u8" or "u16" or "u32" or "s8" or "s16" or "s32";

    // The winning selection's cells of a kind's square table (B_UPDATED_TYPE_MATCHUPS: the type chart), written into the
    // loaded image of the original table as the registry starts composing. The composed table copies the original, so
    // a mod's own pairs (IModContent.SetPair) still override a generation's cells. The ROM file is not touched.
    private void DeclareMatrixWrites(string option, string table, IReadOnlyDictionary<uint, IReadOnlyList<DataWrite>> variants, IContentRegistry registry)
    {
        var layout = _game.Layout.Descriptor.Table(table);
        int columns = layout.Dimensions[1], size = layout.Element switch { "u8" or "s8" => 1, "u16" or "s16" => 2, _ => 4 };
        uint address = _game.Symbols.Address(table);
        registry.Composing += () =>
        {
            if (!SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(option), out var choice, out string? owner) || owner != _game.Mod.Manifest.Id) return;
            foreach (var write in variants[choice.Value].Where(w => w.Table == table))
            {
                uint column = uint.Parse(write.Field.AsSpan(1, write.Field.Length - 2), CultureInfo.InvariantCulture);
                uint at = address + (write.Row * (uint)columns + column) * (uint)size;
                for (int i = 0; i < size; i++)
                {
                    byte b = (byte)(write.ScalarValue >> (8 * i));
                    if (Guest.Memory.TryGetGameData(at + (uint)i, 1, out var data)) data[0] = b; // the game's data: the cartridge or the extended ROM
                    else Guest.Memory.Write8(at + (uint)i, b);
                }
            }
        };
    }

    // The address a pointer write stores: a global the game already has, resolved in this build's symbols, or a constant
    private uint? PointerOf(DataWrite write) => write.Symbol is { } symbol ? _game.Symbols.Address(symbol) + write.Addend : write.Pointer;

    // Why an option's measured data cannot be written in this build, or null. A table without a content kind (the battle
    // environments) takes its scalar fields and pointers in the loaded game image; data placed elsewhere (text, lists) needs a
    // kind, and a pointer to existing game data needs that data in this build.
    private string? DataBlocker(IReadOnlyDictionary<uint, IReadOnlyList<DataWrite>> variants)
    {
        if (SdkHost.Registry is null) return "it changes compiled data, which needs a build with content registries";
        var writes = variants.Values.SelectMany(w => w).ToList();
        if (writes.FirstOrDefault(w => w.Data is not null && KindOf(w.Table) is null) is { } placed)
            return $"it places new data for {placed.Table}.{placed.Field}, which has no content registry in this build";
        return writes.FirstOrDefault(w => w.Symbol is not null && !_game.Symbols.TryGetAddress(w.Symbol, out _)) is { } missing
            ? $"it points {missing.Table}.{missing.Field} at {missing.Symbol}, which this build does not define"
            : null;
    }

    // The winning selection's scalar fields and pointers, written into the loaded image of a table without a content kind once every mod
    // has loaded (Guest.Machine.Relocations.Freezing), before any game code runs. The ROM file is not touched.
    private void DeclareImageWrites(string option, string table, IReadOnlyDictionary<uint, IReadOnlyList<DataWrite>> variants)
    {
        var descriptor = _game.Layout.Descriptor;
        var layout = descriptor.Struct(descriptor.Table(table).Element
            ?? throw new NotSupportedException($"{table} is not a table of structs."));
        uint address = _game.Symbols.Address(table);
        Guest.Machine.Relocations.Freezing += () =>
        {
            if (!SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(option), out var choice, out string? owner) || owner != _game.Mod.Manifest.Id) return;
            foreach (var write in variants[choice.Value].Where(w => w.Table == table))
            {
                var field = layout[write.Field];
                int size = field.Kind == FieldKind.Array // one element of an array
                    ? (field.Element ?? throw new InvalidDataException($"{table}.{write.Field} is an array with no element layout.")).Size
                    : field.Size;
                uint at = address + write.Row * (uint)layout.Size + (uint)field.Offset + (uint)(write.Index * size);
                ulong raw = 0;
                for (int i = 0; i < size; i++) raw |= (ulong)Guest.Memory.Read8(at + (uint)i) << (8 * i);
                ulong value = PointerOf(write) ?? (ulong)write.ScalarValue;
                if (field.IsBitField)
                {
                    ulong mask = ((1UL << field.BitCount) - 1) << field.BitShift;
                    value = (raw & ~mask) | ((value << field.BitShift) & mask);
                }

                for (int i = 0; i < size; i++)
                {
                    byte b = (byte)(value >> (8 * i));
                    if (Guest.Memory.TryGetGameData(at + (uint)i, 1, out var data)) data[0] = b; // the game's data: the cartridge or the extended ROM
                    else Guest.Memory.Write8(at + (uint)i, b);
                }
            }
        };
    }

    private IEnumerable<string> Names()
    {
        foreach (string name in _tableTags.Keys) yield return name;
        foreach (string name in _dataOnly.Keys) yield return name;
        foreach (string source in _game.FeaturePoliciesAvailable()) yield return source;
        foreach (string source in _game.FeatureBindingsAvailable()) yield return source;
        if (SettingSources.Count > 0) foreach (string source in _game.FeatureSettingsAvailable()) yield return source;
    }

    private IReadOnlySet<string> SettingSources => _settingSources ??= GameFeatureSettings.DeclaredSources(_game.Layout.Descriptor);

    private uint Read(GuestContext context, string option, bool current) => Describe(option).Kind switch
    {
        ConfigOptionKind.Switch => (current ? _game.FeaturePolicies.Current(context, option) : _game.FeaturePolicies.Default(context, option)) ? 1u : 0u,
        ConfigOptionKind.Binding => current ? _game.FeatureBindings.Current(context, option) : _game.FeatureBindings.Default(context, option),
        ConfigOptionKind.Setting => current ? _game.FeatureSettings.Current(context, option) : _game.FeatureSettings.Default(context, option),
        ConfigOptionKind.Data => current && SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(option), out var choice, out _) ? choice.Value : DataDefault(option),
        _ => TableRead(context, option, current ? Getter : DefaultGetter),
    };

    // A data option's source value as the build defines it: a constant such as GEN_LATEST or TRUE, or a number.
    private uint DataDefault(string option)
    {
        string source = _dataOnly[option];
        if (source is "TRUE" or "FALSE") return source == "TRUE" ? 1u : 0u;
        if (_game.Layout.Descriptor.TryGetNamedValue(source, out long named)) return checked((uint)named);
        return uint.TryParse(source, out uint number) ? number
            : throw new NotSupportedException($"This build does not measure {option}'s source value {source}.");
    }

    private uint TableRead(GuestContext context, string option, string function)
    {
        _game.Validator.Require(Requirements, "native configuration options");
        uint tag = _tableTags[option];
        if (_game.Functions.Call(context, Known, tag).Value != 1)
            throw new NotSupportedException($"The running target does not know option {option}.");
        return _game.Functions.Call(context, function, tag).Value;
    }

    private static ModKey Key(string option) => ModKey.Parse("game:config/" + option.ToLowerInvariant());

    private static ModKey TrainerKey(string option, ContentRef trainer) =>
        ModKey.Parse($"game:config/{option.ToLowerInvariant()}/trainer/{Convert.ToHexString(Encoding.UTF8.GetBytes(trainer.ToString())).ToLowerInvariant()}");
}

public sealed partial class ExpansionGame
{
    private GameConfig? _config;
    /// <summary>Emerald Expansion's configuration, by the names and values of <c>include/config/*.h</c>.</summary>
    public GameConfig Config => CreateOnce(ref _config, () => new GameConfig(this));

    // A target without the policy, binding or setting selectors still lists its other options.
    internal IEnumerable<string> FeaturePoliciesAvailable()
    {
        try { return FeaturePolicies.Available.ToArray(); }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException) { return []; }
    }

    internal IEnumerable<string> FeatureBindingsAvailable()
    {
        try { return FeatureBindings.Available.ToArray(); }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException) { return []; }
    }

    internal IEnumerable<string> FeatureSettingsAvailable()
    {
        try { return FeatureSettings.AvailableSettings.Select(setting => setting.SourceSwitch).ToArray(); }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException) { return []; }
    }
}
