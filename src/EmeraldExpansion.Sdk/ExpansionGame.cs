using System.Collections.Concurrent;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Capabilities;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// The running Emerald Expansion build, as one mod sees it. Get it from <see cref="ExpansionSdk.Attach"/> in your
/// <see cref="IMod.Load"/>; everything it installs (hooks, wrappers, field-boundary work) belongs to that mod.
/// <para>
/// Symbols, functions and hooks work on every build. Everything that needs the build's facts (struct layouts, names,
/// prototypes) needs its game API descriptor, and on a build without one (<see cref="HasDescriptor"/> false) it refuses with a
/// message saying "this build has no API descriptor". <see cref="Layout"/>, <see cref="Ids"/> and the features checked
/// through <see cref="RequireCapability"/> (<see cref="Flags"/>, <see cref="Vars"/>, the <see cref="Events"/> that need facts)
/// throw <see cref="NotSupportedException"/>; the features that check their own list of requirements (most of them:
/// <see cref="Apricorns"/>, the berries, the battle AI...) throw <see cref="InvalidOperationException"/>, as they do for any
/// requirement the build lacks. Each feature checks its own requirements (<see cref="Capabilities"/>) the first time you use it and refuses
/// with the exact item when the build lacks one.
/// </para>
/// </summary>
public sealed partial class ExpansionGame
{
    private readonly SdkLayout? _layout;
    private readonly ConcurrentDictionary<string, bool> _checkedCapabilities = new(StringComparer.Ordinal);
    private FieldBoundary? _boundary;
    private OverworldLink? _overworldLink;
    private Content.TrainerScaler? _trainerScaler;

    internal ExpansionGame(Mod mod, SdkLayout? layout, IGameSurface surface, bool isValidatedBuild)
    {
        Mod = mod;
        _layout = layout;
        Surface = surface;
        IsValidatedBuild = isValidatedBuild;
        Symbols = SdkHost.Context.CreateSymbols(layout?.Descriptor);
        Functions = SdkHost.Context.CreateFunctions(mod, layout?.Descriptor);
        Validator = SdkHost.Context.CreateRequirementChecker(layout?.Descriptor, isValidatedBuild);
    }

    /// <summary>The mod this game belongs to.</summary>
    public Mod Mod { get; }

    /// <summary>Whether the running build has a game API descriptor, so features that need its facts work.</summary>
    public bool HasDescriptor => _layout is not null;

    /// <summary>Whether the running build passed the SDK verification (ADMG-101's target-profiles/api-descriptors/validated.json).</summary>
    public bool IsValidatedBuild { get; }

    /// <summary>The build's layout: struct offsets, constants, tables, flag and var rules, names and prototypes.</summary>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public SdkLayout Layout => _layout ?? throw new NotSupportedException($"{CompatibilityResult.NoDescriptorMessage} ({Surface.Description}), so the SDK has no struct layouts, names or prototypes for it.");

    /// <summary>Which build is running (the descriptor's provenance).</summary>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public ApiDescriptorIdentity Identity => Layout.Identity;

    /// <summary>The build's names for species, moves, items, flags, maps and the rest.</summary>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public GameIds Ids => Layout.Ids;

    /// <summary>Addresses of the build's symbols, resolved in the loaded game.</summary>
    public IGameSymbols Symbols { get; }

    /// <summary>The build's functions: hook, wrap, replace and call them by name.</summary>
    public IGameFunctions Functions { get; }

    internal IGameSurface Surface { get; }

    internal IRequirementChecker Validator { get; }

    /// <summary>How much field-boundary work of this mod is still waiting.</summary>
    internal int PendingFieldWork => _boundary?.Pending ?? 0;

    /// <summary>The shared overworld link session (one trade or battle at a time for this game).</summary>
    internal OverworldLink OverworldLink => CreateOnce(ref _overworldLink, () => new OverworldLink(this));

    /// <summary>Trainer party scaling rules for this game.</summary>
    internal Content.TrainerScaler TrainerScaler => CreateOnce(ref _trainerScaler, () => new Content.TrainerScaler(this));

    private FieldBoundary Boundary
    {
        get
        {
            RequireCapability(Capabilities.FieldBoundary);
            return CreateOnce(ref _boundary, () => new FieldBoundary(this));
        }
    }

    /// <summary>
    /// Checks the requirements of an SDK capability (<see cref="Capabilities"/>) against the running build, once per mod.
    /// </summary>
    /// <exception cref="InvalidOperationException">A requirement does not hold; the message names it.</exception>
    /// <exception cref="NotSupportedException">The capability needs the build's API descriptor and there is none.</exception>
    public void RequireCapability(string capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        if (_checkedCapabilities.ContainsKey(capability))
        {
            return;
        }

        var result = Validator.Check(capability);
        if (result.Outcome == CompatibilityOutcome.Incompatible)
        {
            throw new InvalidOperationException($"The SDK feature {capability} cannot be used on this build: {string.Join("; ", result.Issues.Where(i => i.Kind != RequirementIssueKind.NoDescriptor).Select(i => i.Message))}.");
        }

        if (result.Outcome == CompatibilityOutcome.NoDescriptor && result.NeedsDescriptor)
        {
            throw new NotSupportedException($"The SDK feature {capability} needs the build's facts: {CompatibilityResult.NoDescriptorMessage} ({Surface.Description}).");
        }

        _checkedCapabilities.TryAdd(capability, true);
    }

    /// <summary>
    /// Runs <paramref name="work"/> at the next moment it is safe to change gameplay state from the overworld: at the start of a
    /// frame, before any of the frame's callbacks, tasks or scripts run, when the player is in the field with no script running,
    /// field controls unlocked and no battle on. Until then the work waits, across as many frames as it takes; work queued
    /// earlier runs first. It runs on the game thread inside your mod's hook, so what it throws is blamed on your mod. A game
    /// reset drops work still waiting. You can call this from any thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">The build lacks something the field boundary needs (<see cref="Capabilities.FieldBoundary"/>).</exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public void RunAtFieldBoundary(Action<GuestContext> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Boundary.Enqueue(work);
    }

    /// <summary>
    /// Whether the field is idle: the main callback is <c>CB2_Overworld</c>, no script runs, field controls are not locked and no
    /// battle is on. It calls game functions, so it needs a current <paramref name="context"/> on the game thread.
    /// </summary>
    public bool IsFieldIdle(GuestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Boundary.IsFieldIdle(context);
    }
}
