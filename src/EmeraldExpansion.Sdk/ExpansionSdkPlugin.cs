using System.Text.Json;
using ADMG101.ModApi.Plugins;
using ADMG101.ModApi.Presentation;
using EmeraldExpansion.Sdk.Assets;
using EmeraldExpansion.Sdk.Audio;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Maps;
using EmeraldExpansion.Sdk.Scripts;
using EmeraldExpansion.Sdk.Travel;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// The Emerald Expansion SDK as a game SDK plugin: the host starts it before mods load and calls its steps in order. It
/// selects the build's descriptor and registers the SDK's capabilities, installs the content registry, the game's graphics and
/// sounds, behaviour dispatch and event scripts; once mods have loaded it provides the link session, the audio mixer, the scene
/// presentation and the maps' clashes; and once the game is prepared its asset catalog reads the ROM the game holds. The game's
/// graphics, sounds and event scripts are each installed on their own: one that fails is logged and the others are installed.
/// A failure in the content registry or behaviour dispatch stops the plugin.
/// </summary>
public sealed class ExpansionSdkPlugin : IGamePlugin
{
    private bool _described;

    /// <inheritdoc/>
    public string GameId => ExpansionSdk.ModGameId;

    /// <summary>The ModApi version the SDK is built against.</summary>
    public SemanticVersion ApiVersion { get; } = new(0, 1, 11);

    /// <inheritdoc/>
    /// <exception cref="InvalidDataException">The build's carried descriptor is malformed; nothing was registered.</exception>
    public bool Register(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        SdkHost.Bind(context);
        try
        {
            _described = ExpansionSdk.RegisterTarget(context.RomSha1);
        }
        catch (Exception error) when (error is InvalidDataException or JsonException or KeyNotFoundException)
        {
            throw new InvalidDataException($"The game API descriptor of {context.GameId} could not be read: {error.Message}", error);
        }

        ExpansionSdk.RegisterCapabilities();
        return _described;
    }

    /// <inheritdoc/>
    public void Install(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var descriptor = context.Descriptor;
        // A registry-capable build composes the content mods declare while they load, just before the game starts
        if (descriptor is not null && ExpansionContent.IsRegistryCapable(descriptor))
        {
            var text = SdkLayout.From(descriptor).StateLayout?.Text;
            ExpansionContent.Install(descriptor, context.ContentStore,
                value => text?.Encode(value, value.Length + 1, value.Length)
                    ?? throw new NotSupportedException($"The SDK carries no text encoding for {context.GameId}."));
            context.Info($"Content registry installed: {string.Join(", ", ExpansionContent.Kinds(descriptor).Select(k => k.Name))}.");

            // The game's graphics as resources, named from the validated ROM before any mod manifest is checked, so a mod can
            // require one and replace it; replacements are served as the game starts
            InstallGameAssets(context, descriptor);

            // Behaviour providers: mods claim abilities, items, moves and evolution methods while they load; the game's dispatch
            // points are hooked as the game starts, only for claimed kinds
            BehaviourDispatch.Install(descriptor, context.Surface, context.Info, context.Warn);

            // Event scripts: mods define scripts while they load, keyed mod-id:name; they are placed in native memory and linked to
            // each other and to the game functions they call as the game starts
            try
            {
                ScriptRegistry.Install(ScriptEncoding.For(SdkLayout.From(descriptor)), context.Info, context.Warn,
                    ScriptGameFunctions.For(context.CreateSymbols(descriptor)));
            }
            catch (Exception error) when (error is NotSupportedException or KeyNotFoundException)
            {
                context.Warn($"Mods cannot define event scripts on this build: {error.Message}");
            }
        }

        // The build's sounds, named before mods load and routed as the game starts, only when some mod replaces or adds one
        InstallGameSounds(context);

        // Built-in fast-travel resources (e.g. cloud-edge cover for BalloonJourney)
        CloudEdgeArt.Register(context.Mod);
    }

    /// <inheritdoc/>
    public void ModsLoaded(IPluginContext context)
    {
    }

    /// <inheritdoc/>
    public void Freezing(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ExpansionSdk.ProvideLinkSession(context.Mod, context.LinkSession);
        context.Mod.ProvidePlatform(context.Mixer);
        ExpansionSdk.ProvideScenePresentation(context.Mod);
        context.Info("Scene presentation: the Emerald Expansion SDK describes the overworld for the world renderer.");
        if (ExpansionSdk.ProvideGameSaves(context.Mod) is { } noSave)
        {
            context.Warn($"Game saves on request: the Emerald Expansion SDK can't save the game for the host on this build: {noSave}");
        }

        if (ExpansionSdk.ProvideGameSaveMoments(context.Mod) is { } noMoments)
        {
            context.Warn($"Moments worth saving: the Emerald Expansion SDK can't tell the host when to save on this build: {noMoments}");
        }

        if (ExpansionSdk.ProvideLinkTrades(context.Mod) is { } noTrades)
        {
            context.Warn($"Link trades: the Emerald Expansion SDK can't start a trade from the overworld on this build: {noTrades}");
        }

        if (ExpansionSdk.ProvideLinkBattles(context.Mod) is { } noBattles)
        {
            context.Warn($"Link battles: the Emerald Expansion SDK can't start a battle from the overworld on this build: {noBattles}");
        }

        if (ExpansionSdk.ProvideBattleRecords(context.Mod) is { } noRecords)
        {
            context.Warn($"Battle records: the Emerald Expansion SDK can't record battles for a game server on this build: {noRecords}");
        }
        context.Mod.ProvidePlatform<IConflictSource>(new MapConflictSource());
        context.Mod.Provide<IPictureEffectSource>(TravelServiceHub.Instance);
        context.Mod.Provide<ADMG101.ModApi.Servers.IServerTravelUser>(TravelServiceHub.Instance);
    }

    /// <inheritdoc/>
    public void Prepared(IPluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        // The game now holds the ROM: the asset catalog reads that one, and the validated copy it was installed with can go, so
        // the process keeps one copy of the ROM, not two
        if (GameAssets.Current is { } assets && !assets.UseGameRom(context.Machine.Memory.RomImage, context.Machine.Memory))
            context.Warn("The game's ROM differs from the validated copy; the asset catalog keeps its own copy.");
    }

    /// <inheritdoc/>
    public string Describe()
    {
        var context = SdkHost.Context;
        var descriptor = context.Descriptors.Embedded.FirstOrDefault(i => string.Equals(i.RomSha1, context.RomSha1, StringComparison.OrdinalIgnoreCase));
        if (!_described || descriptor is null)
            return $"Emerald Expansion SDK {ExpansionSdk.Version} registered for {context.GameId}; this build has no API descriptor, so SDK features that need its struct layouts, names or prototypes are refused.";
        string validated = context.Descriptors.IsValidated(context.RomSha1) ? "a validated build" : "an unvalidated build (no SDK verification baseline)";
        return $"Emerald Expansion SDK {ExpansionSdk.Version} registered for {context.GameId}: API descriptor {descriptor.GameId}, {validated}.";
    }

    // The game's graphics as resources, named from the validated ROM, which is read here and not kept
    private static void InstallGameAssets(IPluginContext context, GameApiDescriptor descriptor)
    {
        if (context.StoredGame is not { } storedRom)
        {
            return;
        }

        try
        {
            var symbols = context.CreateSymbols();
            var relocations = context.Machine.Relocations;
            var assets = GameAssets.Install(descriptor,
                name => relocations.Contains(name) ? OriginalAddress(relocations, name)
                    : symbols.TryGetAddress(name, out uint address) ? address : null,
                storedRom, context.Info);
            AssetReplacement.Install(assets, context.Surface, context.Info, context.Warn);
        }
        catch (Exception error) when (error is InvalidDataException or KeyNotFoundException or NotSupportedException)
        {
            context.Error($"The game's graphics could not be named as resources: {error.Message} Mods that replace or require them will not find them.");
        }
    }

    // The game's sounds, named from the validated ROM, which is read here and not kept
    private static void InstallGameSounds(IPluginContext context)
    {
        if (context.Descriptor is not { } descriptor || context.StoredGame is not { } rom)
        {
            return;
        }

        try
        {
            var symbols = context.CreateSymbols();
            var sounds = GameSounds.Install(descriptor, name => symbols.TryGetAddress(name, out uint address) ? address : null,
                context.DataSymbols, rom, context.Info);
            GameAudio.Install(sounds, context.Surface, context.Mixer, context.Info, context.Warn);
        }
        catch (Exception error) when (error is InvalidDataException or KeyNotFoundException or NotSupportedException)
        {
            context.Error($"The game's sounds could not be named: {error.Message} Mods that replace them will not be heard; mods' own sounds still play.");
        }
    }

    // A moved table's address in the ROM image, where its original data still is
    private static uint OriginalAddress(IRelocations relocations, string name) =>
        relocations.Symbols.First(symbol => symbol.Name == name).OriginalAddress;
}
