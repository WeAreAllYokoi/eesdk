using System.Collections.Frozen;
using System.Text.Json;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>A measured native setting value, with the source name and a human-readable meaning.</summary>
internal sealed record FeatureSettingValue(string Constant, uint Value, string DisplayName);

/// <summary>The measured inclusive range of a numeric setting.</summary>
internal sealed record FeatureSettingRange(uint Minimum, uint Maximum, string MinimumConstant, string MaximumConstant);

/// <summary>One independently selected source setting and its measured enum values, or its measured numeric range.</summary>
// aislop-ignore-next-line complexity/too-many-params -- a positional record: these are its properties
internal sealed record FeatureSettingDefinition(string Key, uint Id, string IdConstant, string SourceSwitch,
    string DisplayName, string Description, IReadOnlyDictionary<string, FeatureSettingValue> Values, FeatureSettingRange? Range = null)
{
    /// <summary>Whether the setting allows <paramref name="value"/>: one of its named values, or within its range.</summary>
    public bool Allows(uint value) => Values.Values.Any(candidate => candidate.Value == value)
        || (Range is { } range && value >= range.Minimum && value <= range.Maximum);
}

/// <summary>
/// The native value selectors behind <see cref="GameConfig"/>: non-Boolean options of <c>include/config/*.h</c>, named by their
/// source option (<c>OW_BERRY_GROWTH_RATE</c>, <c>WE_OWE_SPECIAL_ONLY</c>, ...) with their measured values. Selecting one does
/// not certify its scenes, resources or native state prerequisites.
/// </summary>
internal sealed class GameFeatureSettings
{
    private const string Getter = "ADMG_GetFeatureSetting", DefaultGetter = "ADMG_GetFeatureSettingDefault", Known = "ADMG_IsFeatureSettingKnown";
    private static readonly string[] Pins = [Getter + "(u32)->u32", DefaultGetter + "(u32)->u32", Known + "(u32)->u32"];
    private readonly ExpansionGame _game;
    private readonly IReadOnlyDictionary<string, FeatureSettingDefinition> _definitions;
    private readonly IReadOnlyDictionary<uint, FeatureSettingDefinition> _byId;
    private bool _installed;
    private sealed record Selection(uint Value);

    /// <summary>Shared native setting functions. Each setting also requires its own measured identity and value rules.</summary>
    internal static Requirements Requirements { get; } = Requirements.Create(functions: Pins);

    internal GameFeatureSettings(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "native feature settings");
        if (!game.Layout.Descriptor.TryGetSection("featureSettings", out var root))
            throw new NotSupportedException("The target has no measured feature-setting definitions.");
        try
        {
            if (root.GetProperty("formatVersion").GetInt32() != 1)
                throw new InvalidDataException("Unsupported feature-setting definition format.");
            foreach (var (role, expected) in new[] { ("current", Getter), ("default", DefaultGetter), ("known", Known) })
                if (root.GetProperty("functions").GetProperty(role).GetString() != expected)
                    throw new InvalidDataException($"The feature-setting {role} function disagrees with its measured interface.");
            var definitions = new Dictionary<string, FeatureSettingDefinition>(StringComparer.Ordinal);
            foreach (var entry in root.GetProperty("settings").EnumerateArray())
            {
                string key = Text(entry, "key"), idConstant = Text(entry, "idConstant");
                uint id = entry.GetProperty("id").GetUInt32();
                if (id == 0 || !game.Layout.Descriptor.TryGetNamedValue(idConstant, out long measured) || measured != id)
                    throw new InvalidDataException($"Setting {key} has no measured native identity.");
                string source = Text(entry, "sourceSwitch"), display = Text(entry, "displayName"), description = Text(entry, "description");
                if (description.Length < 30) throw new InvalidDataException($"Setting {key} needs a real behavioral description.");
                var values = new Dictionary<string, FeatureSettingValue>(StringComparer.Ordinal);
                foreach (var item in entry.GetProperty("values").EnumerateArray())
                {
                    string constant = Text(item, "constant");
                    uint value = item.GetProperty("value").GetUInt32();
                    if (!game.Layout.Descriptor.TryGetNamedValue(constant, out long expected) || expected != value)
                        throw new InvalidDataException($"Setting {key} value {constant} disagrees with the measured source value.");
                    values.Add(constant, new FeatureSettingValue(constant, value, Text(item, "displayName")));
                }
                FeatureSettingRange? range = null;
                if (entry.TryGetProperty("range", out var bounds))
                {
                    (uint Value, string Constant) Bound(string name)
                    {
                        string constant = Text(bounds, name + "Constant");
                        uint measuredBound = bounds.GetProperty(name).GetUInt32();
                        if (!game.Layout.Descriptor.TryGetNamedValue(constant, out long expected) || expected != measuredBound)
                            throw new InvalidDataException($"Setting {key} range bound {constant} disagrees with the measured source value.");
                        return (measuredBound, constant);
                    }
                    var (minimum, minimumConstant) = Bound("minimum");
                    var (maximum, maximumConstant) = Bound("maximum");
                    range = new FeatureSettingRange(minimum, maximum, minimumConstant, maximumConstant);
                    if (range.Minimum > range.Maximum) throw new InvalidDataException($"Setting {key} has an empty range.");
                }
                if (values.Count == 0 && range is null) throw new InvalidDataException($"Setting {key} declares no usable values.");
                definitions.Add(source, new FeatureSettingDefinition(key, id, idConstant, source, display, description,
                    values.ToFrozenDictionary(StringComparer.Ordinal), range));
            }
            _definitions = definitions.ToFrozenDictionary(StringComparer.Ordinal);
            _byId = definitions.Values.ToFrozenDictionary(definition => definition.Id);
        }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException or ArgumentException or FormatException or OverflowException)
        {
            throw new InvalidDataException($"Incomplete or inconsistent native feature-setting rules: {error.Message}", error);
        }
    }

    /// <summary>The source options the descriptor declares as settings, read without the native functions, so recognising an
    /// option never needs them. The full rules are checked when a setting is used.</summary>
    internal static IReadOnlySet<string> DeclaredSources(GameApiDescriptor descriptor)
    {
        var sources = new HashSet<string>(StringComparer.Ordinal);
        if (descriptor.TryGetSection("featureSettings", out var root) && root.TryGetProperty("settings", out var settings)
            && settings.ValueKind == JsonValueKind.Array)
            foreach (var entry in settings.EnumerateArray())
                if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("sourceSwitch", out var source)
                    && source.ValueKind == JsonValueKind.String && source.GetString() is { Length: > 0 } name)
                    sources.Add(name);
        return sources;
    }

    /// <summary>Every setting described by this target, by source option.</summary>
    internal IReadOnlyCollection<FeatureSettingDefinition> AvailableSettings => _definitions.Values.ToArray();

    /// <summary>Describe a setting by its source option; unknown settings fail explicitly.</summary>
    internal FeatureSettingDefinition Describe(string source) => _definitions.TryGetValue(source, out var definition) ? definition
        : throw new NotSupportedException($"The target does not declare native setting {source}.");

    /// <summary>Requirements for one independent setting, without requiring unrelated setting identities.</summary>
    internal Requirements RequirementsFor(string key)
    {
        var definition = Describe(key);
        string[] bounds = definition.Range is { } range ? [range.MinimumConstant, range.MaximumConstant] : [];
        return Requirements.Create(functions: Pins, constants: [definition.IdConstant, .. definition.Values.Keys, .. bounds]);
    }

    /// <summary>Choose an allowed measured value before content composition and game initialization.</summary>
    internal void Configure(string key, uint value)
    {
        var definition = Describe(key);
        Validate(definition, value);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Configure feature settings while mods load, before scene initialization.");
        _game.Mod.Provide(Key(definition), new Selection(value));
        if (_installed) return;
        _game.Functions.Wrap(Getter, (context, next) =>
        {
            if (_byId.TryGetValue(context.Argument(0), out var selected)
                && SdkHost.Mod.Providers.TryGetKeyed<Selection>(Key(selected), out var choice, out _)) context.Result = choice.Value;
            else next();
        });
        _installed = true;
    }

    /// <summary>Select a measured source constant by name, avoiding assumptions about its numeric value.</summary>
    internal void ConfigureNamed(string key, string constant)
    {
        var definition = Describe(key);
        if (!definition.Values.TryGetValue(constant, out var value))
            throw new ArgumentOutOfRangeException(nameof(constant), constant, $"Setting {key} does not allow this source value.");
        Configure(key, value.Value);
    }

    /// <summary>Read the effective native selection, with installed claims applied.</summary>
    internal uint Current(GuestContext context, string key) => Read(context, key, Getter);
    /// <summary>Read the original source default independently of claims.</summary>
    internal uint Default(GuestContext context, string key) => Read(context, key, DefaultGetter);
    /// <summary>Settings two or more mods select, and which one is used (the mod highest in the player's list).</summary>
    internal static IReadOnlyList<ModKeyConflict> Conflicts => SdkHost.Mod.Providers.KeyedConflicts<Selection>();

    private uint Read(GuestContext context, string key, string function)
    {
        var definition = Describe(key);
        uint known = _game.Functions.Call(context, Known, definition.Id).Value;
        if (known == 0) throw new NotSupportedException($"The running target does not know setting {key}.");
        if (known != 1) throw new InvalidDataException($"Native setting {key} returned an invalid known-state result.");
        uint value = _game.Functions.Call(context, function, definition.Id).Value;
        if (!definition.Allows(value))
            throw new InvalidDataException($"Native setting {key} returned an undeclared value {value}.");
        return value;
    }

    private static void Validate(FeatureSettingDefinition definition, uint value)
    {
        if (!definition.Allows(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, $"Setting {definition.Key} does not declare or range over this value.");
    }
    private static ModKey Key(FeatureSettingDefinition definition) => ModKey.Parse("game:config/" + definition.SourceSwitch.ToLowerInvariant());
    private static string Text(JsonElement entry, string name) => entry.GetProperty(name).GetString() is { Length: > 0 } text
        ? text : throw new InvalidDataException($"A native feature setting has no {name}.");
}

public sealed partial class ExpansionGame
{
    private GameFeatureSettings? _featureSettings;
    internal GameFeatureSettings FeatureSettings => CreateOnce(ref _featureSettings, () => new GameFeatureSettings(this));
}
