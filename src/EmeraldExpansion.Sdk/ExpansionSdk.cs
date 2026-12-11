using System.Runtime.CompilerServices;
using EmeraldExpansion.Sdk.Battles;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Presentation;
using ADMG101.ModApi.Plugins;
using ADMG101.ModApi.Servers;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// The Emerald Expansion mod SDK. Your mod attaches to the running game in <see cref="IMod.Load"/> and declares
/// <c>"dependencies": ["emerald-expansion-sdk:^0.2.0"]</c> in its <c>mod.json</c>, so a host without the SDK refuses it
/// cleanly. The SDK runs on every Emerald Expansion build: it never refuses one for being another build. The running build's
/// facts (offsets, names, prototypes) come from the game API descriptor whose ROM SHA-1 is the running ROM's; a build without
/// a descriptor still gets symbols, functions and hooks, and only features that need its facts refuse ("this build has no API
/// descriptor"). Whether your mod's requirements hold is checked from its <c>requires</c> block and from each feature you use.
/// </summary>
/// <example>
/// <code>
/// public sealed class MyMod : IMod
/// {
///     public void Load(Mod mod)
///     {
///         var game = ExpansionSdk.Attach(mod);
///         int pikachu = game.Ids.Species["SPECIES_PIKACHU"];
///         game.Functions.Hook("FlagSet", ctx => mod.Log.Info($"FlagSet(0x{ctx.Argument(0):X})"));
///     }
/// }
/// </code>
/// </example>
public static class ExpansionSdk
{
    /// <summary>The id of the SDK's built-in mod, which mods using the SDK depend on.</summary>
    public const string ModId = "emerald-expansion-sdk";

    /// <summary>The mod game id of Emerald Expansion builds.</summary>
    public const string ModGameId = "emerald-expansion";

    /// <summary>The dependency entry a mod's <c>mod.json</c> carries: any SDK 0.2.x.</summary>
    public const string Dependency = ModId + ":^0.2.0";

    private static readonly Lock Sync = new();
    private static readonly ConditionalWeakTable<Mod, ExpansionGame> Attached = [];
    private static SdkLayout? s_layout;
    private static string? s_romSha1;

    /// <summary>The SDK's version, which is also its built-in mod's. Mods depend on it through <see cref="Dependency"/>.</summary>
    public static SemanticVersion Version { get; } = new(0, 2, 11);

    /// <summary>The game ids of the builds whose API descriptor the platform carries (facts, not a support list).</summary>
    public static IReadOnlyList<string> DescribedGameIds => SdkLayout.EmbeddedGameIds;

    /// <summary>The layout of the registered build, or null when the host registered none or the build has no descriptor.</summary>
    public static SdkLayout? Layout
    {
        get
        {
            lock (Sync)
            {
                return s_layout;
            }
        }
    }

    /// <summary>
    /// Tells the SDK which ROM the host is about to run, before mods load, so the views are bound to its build's descriptor
    /// before any mod code runs. It selects the descriptor whose ROM SHA-1 is <paramref name="romSha1"/>; no descriptor is not an
    /// error. <see cref="Attach"/> selects again from the ROM in memory, which is authoritative; the host declares the file it
    /// verified as the running ROM before the plugin registers, which <see cref="Attach"/> uses when the cartridge's GPIO port
    /// overlays bytes 0xC4-0xC9 of the ROM in memory.
    /// </summary>
    /// <returns>Whether the build has a descriptor.</returns>
    /// <exception cref="InvalidDataException">The carried descriptor of the build is malformed.</exception>
    internal static bool RegisterTarget(string romSha1)
    {
        ArgumentNullException.ThrowIfNull(romSha1);
        var descriptor = SdkHost.Context.Descriptors.ForRom(romSha1);
        Bind(descriptor is null ? null : SdkLayout.From(descriptor), romSha1);
                return descriptor is not null;
    }

    /// <summary>
    /// Attaches your mod to the running build. Call it in <see cref="IMod.Load"/>; calling it again for the same mod returns the
    /// same game. It does not refuse a build for being another one.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// No game assembly is loaded, your <c>mod.json</c> does not depend on <see cref="ModId"/>, or a requirement in its
    /// <c>requires</c> block does not hold on this build (the message names the item).
    /// </exception>
    public static ExpansionGame Attach(Mod mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        string romSha1 = SdkHost.Context.Descriptors.RunningRomSha1();
        SdkLayout? layout;
        lock (Sync)
        {
            layout = s_romSha1 == romSha1 ? s_layout : null;
        }

        if (layout is null && SdkHost.Context.Descriptors.ForRom(romSha1) is { } descriptor)
        {
            layout = SdkLayout.From(descriptor);
            Bind(layout, romSha1);
        }

        return AttachCore(mod, layout, SdkHost.Context.Surface, SdkHost.Context.Descriptors.IsValidated(romSha1));
    }

    /// <summary>
    /// Provides the game's scene source (<see cref="ADMG101.ModApi.Presentation.IScenePresentationSource"/>, an
    /// <see cref="Presentation.EmeraldScenePresentation"/>, which is also its
    /// <see cref="ADMG101.ModApi.Presentation.IPresentationImageSource"/>) from the SDK's own mod, so a world renderer finds it
    /// among the mods' services. The SDK's plugin calls this as the relocations freeze, once the mods have loaded, passing the
    /// <see cref="ModId"/> mod.
    /// </summary>
    /// <returns>The source it provided.</returns>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    /// <exception cref="InvalidOperationException">No game assembly is loaded, or the build has no API descriptor.</exception>
    internal static Presentation.EmeraldScenePresentation ProvideScenePresentation(Mod sdkMod) =>
        ProvideScenePresentation(SdkGame(sdkMod, "scene source"));

    /// <summary>
    /// Provides the game's own save on request (<see cref="IGameSaveRequests"/>, a <see cref="GameSaves"/>) from the SDK's own
    /// mod as a platform service, so a host that saves for its players finds it ahead of any mod's. The SDK's plugin calls this
    /// as the relocations freeze, passing the <see cref="ModId"/> mod; on a build that lacks what the save needs
    /// (<see cref="Capabilities.GameSave"/>) it provides nothing and says why.
    /// </summary>
    /// <returns>Null when it provided the save; otherwise why it didn't.</returns>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    internal static string? ProvideGameSaves(Mod sdkMod)
    {
        var game = SdkGame(sdkMod, "game's save");
        try
        {
            sdkMod.ProvidePlatform<IGameSaveRequests>(new GameSaves(game));
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException)
        {
            return error.Message;
        }
    }

    /// <summary>
    /// Provides the moments worth saving at once (<see cref="IGameSaveMoments"/>, a <see cref="GameSaveMoments"/>) from the SDK's
    /// own mod as a platform service, so a host that saves for its players finds it ahead of any mod's. The SDK's plugin calls
    /// this as the relocations freeze, passing the <see cref="ModId"/> mod; on a build that lacks what the moments need
    /// (<see cref="Capabilities.GameSaveMoments"/>) it provides nothing and says why.
    /// </summary>
    /// <returns>Null when it provided the moments; otherwise why it didn't.</returns>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    internal static string? ProvideGameSaveMoments(Mod sdkMod)
    {
        var game = SdkGame(sdkMod, "moments worth saving");
        try
        {
            sdkMod.ProvidePlatform<IGameSaveMoments>(new GameSaveMoments(game));
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException or KeyNotFoundException or ArgumentOutOfRangeException)
        {
            return error.Message;
        }
    }

    /// <summary>
    /// Provides link trades started from the overworld (<see cref="IGameLinkTrades"/>, a <see cref="GameLinkTrades"/>) from the
    /// SDK's own mod as a platform service, so a game server finds it ahead of any mod's. The SDK's plugin calls this as the
    /// relocations freeze, passing the <see cref="ModId"/> mod; on a build that lacks what the trades need
    /// (<see cref="Capabilities.LinkTrades"/>) it provides nothing and says why.
    /// </summary>
    /// <returns>Null when it provided the trades; otherwise why it didn't.</returns>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    internal static string? ProvideLinkTrades(Mod sdkMod)
    {
        var game = SdkGame(sdkMod, "link trades");
        try
        {
            sdkMod.ProvidePlatform<IGameLinkTrades>(new GameLinkTrades(game));
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException)
        {
            return error.Message;
        }
    }

    /// <summary>
    /// Provides link battles started from the overworld (<see cref="IGameLinkBattles"/>, a <see cref="GameLinkBattles"/>)
    /// from the SDK's own mod as a platform service, so a game server finds it ahead of any mod's. The SDK's plugin calls
    /// this as the relocations freeze, passing the <see cref="ModId"/> mod; on a build that lacks what the battles need
    /// (<see cref="Capabilities.LinkBattles"/>) it provides nothing and says why.
    /// </summary>
    /// <returns>Null when it provided the battles; otherwise why it didn't.</returns>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    internal static string? ProvideLinkBattles(Mod sdkMod)
    {
        var game = SdkGame(sdkMod, "link battles");
        try
        {
            sdkMod.ProvidePlatform<IGameLinkBattles>(new GameLinkBattles(game));
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException)
        {
            return error.Message;
        }
    }

    /// <summary>
    /// Provides the game server's way to hand its battle-records service to the SDK
    /// (<see cref="IServerBattleRecordsUser"/>) and starts recording, from the SDK's own mod. The SDK's plugin calls this as
    /// the relocations freeze; on a build that lacks what records need (<see cref="Capabilities.BattleRecords"/>) it provides
    /// nothing and says why.
    /// </summary>
    /// <returns>Null when it started recording; otherwise why it didn't.</returns>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    internal static string? ProvideBattleRecords(Mod sdkMod)
    {
        var game = SdkGame(sdkMod, "battle records");
        try
        {
            _ = game.BattleRecords;
            sdkMod.Provide<IServerBattleRecordsUser>(BattleRecordsHub.Instance);
            return null;
        }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException or KeyNotFoundException or ArgumentOutOfRangeException)
        {
            return error.Message;
        }
    }

    // The SDK's built-in mod's game, attached once
    private static ExpansionGame SdkGame(Mod sdkMod, string what)
    {
        ArgumentNullException.ThrowIfNull(sdkMod);
        if (sdkMod.Manifest.Id != ModId)
            throw new ArgumentException($"The {what} is provided by the SDK's built-in mod {ModId}, not {sdkMod.Manifest.Id}.", nameof(sdkMod));
        string romSha1 = SdkHost.Context.Descriptors.RunningRomSha1();
        SdkLayout? layout;
        lock (Sync)
        {
            layout = s_romSha1 == romSha1 ? s_layout : null;
        }

        layout ??= SdkHost.Context.Descriptors.ForRom(romSha1) is { } descriptor ? SdkLayout.From(descriptor) : null;
        var game = Attached.TryGetValue(sdkMod, out var existing) ? existing
            : new ExpansionGame(sdkMod, layout, SdkHost.Context.Surface, SdkHost.Context.Descriptors.IsValidated(romSha1));
        Attached.AddOrUpdate(sdkMod, game);
        return game;
    }

    internal static Presentation.EmeraldScenePresentation ProvideScenePresentation(ExpansionGame game)
    {
        // One source serves both: the scene samples and the metatile atlases its chunks name
        var source = game.CreateScenePresentation();
        game.Mod.Provide<ADMG101.ModApi.Presentation.IScenePresentationSource>(source);
        game.Mod.Provide<ADMG101.ModApi.Presentation.IPresentationImageSource>(source);
        return source;
    }

    /// <summary>
    /// Hands the host's link session to every mod's <see cref="ExpansionGame.Link"/> and provides it from the SDK's built-in mod
    /// (<see cref="ADMG101.ModApi.Link.ILinkSessionSource"/>, found among the mods' services). The SDK's plugin calls this as the
    /// relocations freeze, once the mods have loaded, with or without link play: until then the session stays <c>None</c>. Mods read the session through
    /// the SDK only, so another mod's provider cannot stand in for the host's.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="sdkMod"/> is not the SDK's built-in mod.</exception>
    internal static void ProvideLinkSession(Mod sdkMod, ADMG101.ModApi.Link.ILinkSessionSource session)
    {
        ArgumentNullException.ThrowIfNull(sdkMod);
        ArgumentNullException.ThrowIfNull(session);
        if (sdkMod.Manifest.Id != ModId)
            throw new ArgumentException($"The link session is provided by the SDK's built-in mod {ModId}, not {sdkMod.Manifest.Id}.", nameof(sdkMod));
        // The platform's: no player mod's session source can stand in for the host's
        sdkMod.ProvidePlatform(session);
        LinkSessionHub.Attach(session);
    }

    /// <summary>Registers the SDK's capabilities with the host, which checks every mod's requirements against them.</summary>
    internal static void RegisterCapabilities() => SdkHost.Context.RegisterCapabilities(Capabilities.Registration);

    internal static ExpansionGame AttachCore(Mod mod, SdkLayout? layout, IGameSurface surface, bool isValidatedBuild)
    {
        if (Attached.TryGetValue(mod, out var existing))
        {
            // A mod attaches once, to the running build: attaching it again to another layout or game would hand back a game
            // that doesn't match what the caller asked for
            if (!ReferenceEquals(existing.HasDescriptor ? existing.Layout : null, layout) || !SameGame(existing.Surface, surface))
            {
                throw new InvalidOperationException($"{mod.Manifest.Id} is attached already, to another layout or game; a mod attaches once, to the running build.");
            }

            return existing;
        }

        if (!mod.Manifest.Dependencies.Any(dependency => DependencyId(dependency) == ModId))
        {
            throw new InvalidOperationException(
                $"{mod.Manifest.Id} uses the Emerald Expansion SDK but its mod.json does not depend on it; add \"{Dependency}\" to \"dependencies\", so hosts without the SDK refuse the mod instead of failing inside it.");
        }

        var game = new ExpansionGame(mod, layout, surface, isValidatedBuild);

        // The mod's own requirements, as the host checked them before the start: here too, so a host that did not (tests,
        // older hosts) still refuses with the exact item instead of a failure deep inside the mod
        var requirements = ReadRequirements(mod);
        if (!requirements.IsEmpty)
        {
            var result = game.Validator.Evaluate(requirements);
            if (!result.CanLoad)
            {
                throw new InvalidOperationException($"{mod.Manifest.Id} cannot run on this build: {result.Describe()}.");
            }
        }

        Attached.AddOrUpdate(mod, game);
        return game;
    }

    // The host hands the SDK one surface for the game it runs, so the same game is the same surface
    private static bool SameGame(IGameSurface a, IGameSurface b) => ReferenceEquals(a, b);

    // A dependency's mod id: the text before its version range (id:^0.2.0), as mod.json writes it
    private static string DependencyId(string dependency) =>
        dependency.Split(':', 2)[0].Trim();

    internal static Requirements ReadRequirements(Mod mod)
    {
        if (!mod.HasFile("mod.json"))
        {
            return Requirements.Empty;
        }

        try
        {
            return SdkHost.Context.ManifestRequirements(mod);
        }
        catch (FormatException error)
        {
            throw new InvalidOperationException($"{mod.Manifest.Id}'s \"requires\" block is malformed: {error.Message}", error);
        }
    }

    internal static void Bind(SdkLayout? layout, string? romSha1)
    {
        lock (Sync)
        {
            s_layout = layout;
            s_romSha1 = romSha1;
            ViewFields.Bind(layout);
        }
    }

    internal static void ResetForTests()
    {
        Bind(null, null);
        Attached.Clear();
        Travel.TravelServiceHub.ResetForTests();
        BattleRecordsHub.ResetForTests();
    }
}
