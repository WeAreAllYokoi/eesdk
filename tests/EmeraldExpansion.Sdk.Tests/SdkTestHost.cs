using System.Runtime.CompilerServices;
using ADMG101.ModApi.Audio;
using ADMG101.ModApi.Capabilities;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Link;
using ADMG101.ModApi.Persistence;
using ADMG101.ModApi.Plugins;
using IGameSurface = ADMG101.ModApi.Symbols.IGameSurface;
using IGameSymbols = ADMG101.ModApi.Symbols.IGameSymbols;
using IGameFunctions = ADMG101.ModApi.Symbols.IGameFunctions;
using ADMG101.ModApi.Guest;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp.Mods;
using ModApiSurfaceView = ADMG101.Modding.Binding.ModApiSurface;
using PlatformSurface = ADMG101.Modding.Binding.IGameSurface;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The host the SDK tests run the SDK in: a plugin context over a test's game surface, built from the real platform pieces
/// behind ModApi (the runtime's mods and registries, Modding's symbols, functions and content registry), as the native host
/// builds its own. <see cref="Attach"/> binds it and attaches a mod the way <see cref="ExpansionSdk.Attach"/> does.
/// </summary>
internal static class SdkTestHost
{
    // One ModApi view per game, so attaching twice to one game is the same game to the SDK, as in the host: a game assembly's
    // bindings (GameAssemblyBinding.Find makes a new one each time) share their assembly's view
    private static readonly ConditionalWeakTable<object, ModApiSurfaceView> Views = [];

    /// <summary>Binds a context over <paramref name="surface"/> and attaches <paramref name="mod"/>, as the host's plugin does.</summary>
    public static ExpansionGame Attach(ADMG101.ModApi.Mod mod, SdkLayout? layout, PlatformSurface surface, bool isValidatedBuild)
    {
        var context = Bind(mod, surface, layout?.Descriptor);
        return ExpansionSdk.AttachCore(mod, layout, context.Surface, isValidatedBuild);
    }

    /// <summary>A game of <paramref name="mod"/> over <paramref name="surface"/>, made directly, with a context bound over the surface.</summary>
    public static ExpansionGame Game(ADMG101.ModApi.Mod mod, SdkLayout? layout, PlatformSurface surface, bool isValidatedBuild)
    {
        var context = Bind(mod, surface, layout?.Descriptor);
        return new ExpansionGame(mod, layout, context.Surface, isValidatedBuild);
    }

    /// <summary>Binds a context over <paramref name="surface"/> whose own mod is <paramref name="mod"/>, and returns it.</summary>
    public static Context Bind(ADMG101.ModApi.Mod mod, PlatformSurface surface, GameApiDescriptor? descriptor = null, string romSha1 = "")
    {
        var context = new Context(mod, surface, descriptor, romSha1);
        SdkHost.Bind(context);
        // The registry a test installed on the platform is the running game's, as the host's plugin would have installed it
        SdkHost.Registry = ContentRegistry.Current;
        return context;
    }

    /// <summary>
    /// The SDK plugin's package without its code: its <c>mod.json</c> alone, so a test registers the SDK's mod, which mods depend
    /// on, while the test binds the SDK itself.
    /// </summary>
    public static byte[] ManifestOnlyPackage()
    {
        using var buffer = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = zip.CreateEntry("mod.json").Open();
            entry.Write(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "emerald-expansion-sdk.mod.json")));
        }

        return buffer.ToArray();
    }

    /// <summary>The ModApi view of <paramref name="surface"/>, one per surface.</summary>
    public static IGameSurface View(PlatformSurface surface) =>
        Views.GetValue(surface is ADMG101.Modding.Binding.GameAssemblyBinding binding ? binding.Assembly : surface, _ => new ModApiSurfaceView(surface));

    /// <summary>A plugin context over a test's surface.</summary>
    internal sealed class Context(ADMG101.ModApi.Mod mod, PlatformSurface surface, GameApiDescriptor? descriptor, string romSha1) : IPluginContext
    {
        public ADMG101.ModApi.Mod Mod { get; } = mod;

        public string GameId => Descriptor?.Identity.GameId ?? "test-game";

        public string RomSha1 { get; } = romSha1;

        public IDescriptorCatalog Descriptors => ADMG101.Modding.Descriptors.DescriptorCatalog.Instance;

        public GameApiDescriptor? Descriptor { get; } = descriptor;

        public IGameSurface Surface => View(surface);

        public IGuestMachine Machine => ADMG101.ModApi.Guest.Guest.Machine;

        public ReadOnlyMemory<byte>? StoredRom => null;

        public IEnumerable<(string Name, uint Address)> DataSymbols => [];

        public ISaveStore? ContentStore => ADMG101.Modding.Persistence.NativeSaveStore.Current;

        public IAudioMixer Mixer { get; } = new LibRecomp.Audio.AudioMixer();

        public ILinkSessionSource LinkSession => throw new NotSupportedException("The SDK tests hand the SDK a link session themselves.");

        public IAudioRouting AudioRouting => ModApiMod.AudioView;

        public IGameSymbols CreateSymbols(GameApiDescriptor? symbolsDescriptor = null) => new ADMG101.Modding.GameSymbols(surface, symbolsDescriptor);

        public IGameFunctions CreateFunctions(ADMG101.ModApi.Mod owner, GameApiDescriptor? functionsDescriptor) =>
            new ADMG101.Modding.GameFunctions(ModApiMod.RuntimeOf(owner), surface, functionsDescriptor);

        public IContentRegistry CreateContentRegistry(GameApiDescriptor registryDescriptor, IEnumerable<ContentKind> kinds, Func<string, byte[]> encodeText,
            ISaveStore? store)
        {
            var registry = new ContentRegistry(registryDescriptor, new ADMG101.Modding.GameSymbols(surface, registryDescriptor), kinds, encodeText, _ => { });
            ((IContentRegistry)registry).Install(store);
            return registry;
        }

        public void RegisterCapabilities(CapabilitySet capabilities) =>
            LibRecomp.Capabilities.CapabilityRegistry.RegisterGame(LibRecomp.Capabilities.GameCapabilities.From(capabilities));

        // The SDK's own capabilities when none are registered, as the SDK checked against them before it was a plugin
        public IRequirementChecker CreateRequirementChecker(GameApiDescriptor? checkerDescriptor, bool isValidatedBuild) =>
            new LibRecomp.Capabilities.RequirementEvaluator(new ADMG101.Modding.BuildFacts(surface, checkerDescriptor, isValidatedBuild),
                LibRecomp.Capabilities.CapabilityRegistry.Game(ExpansionSdk.ModGameId) ?? LibRecomp.Capabilities.GameCapabilities.From(Capabilities.Registration));

        public Requirements ManifestRequirements(ADMG101.ModApi.Mod manifestMod) =>
            LibRecomp.Capabilities.ModRequirements.FromManifest(manifestMod.ReadFile("mod.json")).ToModApi();

        public void Info(string message)
        {
        }

        public void Warn(string message)
        {
        }

        public void Error(string message)
        {
        }
    }
}
