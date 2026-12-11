using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using ADMG101.ModApi.Audio;
using ADMG101.ModApi.Capabilities;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Guest;
using ADMG101.ModApi.Link;
using ADMG101.ModApi.Netplay;
using ADMG101.ModApi.Persistence;
using ADMG101.ModApi.Plugins;
using ADMG101.ModApi.Resources;
using ADMG101.ModApi.Symbols;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.World;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class ArrivalsTests
{
    private const uint MainAddr = 0x03001000;
    private const uint SaveBlock1PtrAddr = 0x03002000;
    private const uint SaveBlock1Addr = 0x02021000;
    private const uint MapHeaderAddr = 0x02021800;
    private const uint ScriptFlagAddr = 0x02020000;
    private const uint LockFlagAddr = 0x02020001;
    private const uint OnFrameScriptAddr = 0x02020004;

    private static readonly string[] FunctionNames =
    [
        "MapHeaderCheckScriptTable",
        "ScriptContext_IsEnabled",
        "ArePlayerFieldControlsLocked",
        "Overworld_SendKeysToLinkIsRunning",
        "RunOnTransitionMapScript",
        "CB2_ContinueSavedGame",
        "CB2_Overworld",
    ];

    private static (SdkLayout Layout, SyntheticGame Native, uint Cb2OverworldAddr) CreateHarness(string fixture)
    {
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            var functions = root["functions"]!.AsObject();
            functions["MapHeaderCheckScriptTable"] = TestDescriptors.Prototype("(u8)->ptr");
            functions["ScriptContext_IsEnabled"] = TestDescriptors.Prototype("()->u8");
            functions["ArePlayerFieldControlsLocked"] = TestDescriptors.Prototype("()->u8");
            functions["Overworld_SendKeysToLinkIsRunning"] = TestDescriptors.Prototype("()->u8");
            functions["RunOnTransitionMapScript"] = TestDescriptors.Prototype("()->void");
            functions["CB2_ContinueSavedGame"] = TestDescriptors.Prototype("()->void");
            functions["CB2_Overworld"] = TestDescriptors.Prototype("()->void");
            FixtureFunctionAliases.Add(root, fixture, FunctionNames);
        }));

        const uint cb2OverworldAddr = 0x081DD060;
        var functions = new (string Name, uint Address, string Body)[]
        {
            ("MapHeaderCheckScriptTable", 0x081DD000, $"ctx.R0 = AGBModern.Memory.Read32(0x{OnFrameScriptAddr:X8}u);"),
            ("ScriptContext_IsEnabled", 0x081DD010, $"ctx.R0 = AGBModern.Memory.Read8(0x{ScriptFlagAddr:X8}u);"),
            ("ArePlayerFieldControlsLocked", 0x081DD020, $"ctx.R0 = AGBModern.Memory.Read8(0x{LockFlagAddr:X8}u);"),
            ("Overworld_SendKeysToLinkIsRunning", 0x081DD030, "ctx.R0 = 0;"),
            ("RunOnTransitionMapScript", 0x081DD040, ""),
            ("CB2_ContinueSavedGame", 0x081DD050, ""),
            ("CB2_Overworld", cb2OverworldAddr, ""),
        };

        var symbols = new (string Name, uint Address)[]
        {
            ("gMain", MainAddr),
            ("gSaveBlock1Ptr", SaveBlock1PtrAddr),
            ("gMapHeader", MapHeaderAddr),
        };

        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(
            symbols,
            functions.Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));

        Memory.Write32(SaveBlock1PtrAddr, SaveBlock1Addr);
        return (layout, native, cb2OverworldAddr);
    }

    private static void SetCurrentMap(SdkLayout layout, MapId map, int section)
    {
        uint locationAddr = SaveBlock1Addr + (uint)layout.Struct("SaveBlock1")["location"].Offset;
        uint mapIdAddr = locationAddr + (uint)layout.Struct("WarpData")["mapId"].Offset;
        Memory.Write32(mapIdAddr, map.Value);

        var sectionField = layout.Struct("MapHeader")["regionMapSectionId"];
        uint sectionAddr = MapHeaderAddr + (uint)sectionField.Offset;
        switch (sectionField.Size)
        {
            case 1: Memory.Write8(sectionAddr, checked((byte)section)); break;
            case 2: Memory.Write16(sectionAddr, checked((ushort)section)); break;
            default: Memory.Write32(sectionAddr, unchecked((uint)section)); break;
        }
    }

    private static void SetField(SdkLayout layout, uint cb2OverworldAddr, bool overworld = true, bool script = false, bool locked = false, bool battle = false, uint onFrameScript = 0)
    {
        uint callback2Offset = (uint)layout.Struct("Main")["callback2"].Offset;
        uint inBattleOffset = (uint)layout.Struct("Main")["inBattle"].Offset;
        Memory.Write32(MainAddr + callback2Offset, overworld ? cb2OverworldAddr | 1u : 0x08ABCDE1u);
        Memory.Write8(MainAddr + inBattleOffset, (byte)(battle ? 0x02 : 0x00));
        Memory.Write8(ScriptFlagAddr, (byte)(script ? 1 : 0));
        Memory.Write8(LockFlagAddr, (byte)(locked ? 1 : 0));
        Memory.Write32(OnFrameScriptAddr, onFrameScript);
    }

    private static void EnterMap(SyntheticGame native, string fixture) =>
        Threads.Run(() => native.Function(FixtureFunctionAliases.Prefix(fixture) + "RunOnTransitionMapScript")(new RecompContext { R13 = 0x03007E00 }));

    private static void ContinueGame(SyntheticGame native, string fixture) =>
        Threads.Run(() => native.Function(FixtureFunctionAliases.Prefix(fixture) + "CB2_ContinueSavedGame")(new RecompContext { R13 = 0x03007E00 }));

    private static void Boundary(SyntheticGame native, string fixture) =>
        Threads.Run(() => native.Function(FixtureFunctionAliases.Prefix(fixture) + "Overworld_SendKeysToLinkIsRunning")(new RecompContext { R13 = 0x03007E00 }));

    private static ExpansionGame AttachWithSaveStore(ADMG101.ModApi.Mod mod, SdkLayout layout, ADMG101.Modding.Binding.IGameSurface surface, ISaveStore saveStore)
    {
        var inner = new SdkTestHost.Context(mod, surface, layout.Descriptor, "");
        var context = new SaveStorePluginContext(inner, saveStore);
        SdkHost.Bind(context);
        SdkHost.Registry = ContentRegistry.Current;
        return ExpansionSdk.AttachCore(mod, layout, context.Surface, isValidatedBuild: false);
    }

    [Fact]
    public void FirstArrivalLifecycleSceneWaitEarlyExitAndPersistenceWork()
    {
        const string fixture = "arrivals_lifecycle_fixture";
        var (layout, native, cb2Overworld) = CreateHarness(fixture);
        var saveStore = new InMemorySaveStore();

        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore));
        Assert.Empty(session.Errors);

        MapId littleroot = game!.Ids.Maps["MAP_LITTLEROOT_TOWN"];
        MapId route101 = game.Ids.Maps["MAP_ROUTE101"];
        MapId oldale = game.Ids.Maps["MAP_OLDALE_TOWN"];
        int secLittleroot = game.Arrivals.MapSection("MAPSEC_LITTLEROOT_TOWN");
        int secRoute101 = game.Arrivals.MapSection("MAPSEC_ROUTE_101");
        int secOldale = game.Arrivals.MapSection("MAPSEC_OLDALE_TOWN");

        Assert.Throws<KeyNotFoundException>(() => game.Arrivals.MapSection("MAPSEC_DOES_NOT_EXIST"));

        var arrivals = new List<FirstArrivalContext>();
        game.Arrivals.FirstArrival += e => arrivals.Add(e);

        Assert.False(game.Arrivals.HasArrived(secLittleroot));
        Assert.False(game.Arrivals.HasArrived(secOldale));

        // 1. Littleroot has an on-frame scene active: wait until it clears before raising FirstArrival.
        SetCurrentMap(layout, littleroot, secLittleroot);
        SetField(layout, cb2Overworld, onFrameScript: 0x08200000);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Empty(arrivals);
        Assert.False(game.Arrivals.HasArrived(secLittleroot));

        // Scene clears on the next idle frame: now FirstArrival fires once.
        SetField(layout, cb2Overworld, onFrameScript: 0);
        Boundary(native, fixture);
        Assert.Single(arrivals);
        Assert.Equal(secLittleroot, arrivals[0].MapSection);
        Assert.Equal("MAPSEC_LITTLEROOT_TOWN", arrivals[0].MapSectionName);
        Assert.Equal(littleroot, arrivals[0].Map);
        Assert.True(game.Arrivals.HasArrived(secLittleroot));

        // Re-entering Littleroot does not raise FirstArrival again.
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Single(arrivals);

        // 2. Enter Route 101, then leave to Oldale before the field goes idle: Route 101 is dropped, Oldale is raised.
        SetField(layout, cb2Overworld, overworld: false);
        SetCurrentMap(layout, route101, secRoute101);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Single(arrivals);

        SetCurrentMap(layout, oldale, secOldale);
        EnterMap(native, fixture);
        SetField(layout, cb2Overworld, overworld: true);
        Boundary(native, fixture);
        Assert.Equal(2, arrivals.Count);
        Assert.Equal(secOldale, arrivals[1].MapSection);
        Assert.Equal("MAPSEC_OLDALE_TOWN", arrivals[1].MapSectionName);
        Assert.False(game.Arrivals.HasArrived(secRoute101));
        Assert.True(game.Arrivals.HasArrived(secOldale));

        // Entering Route 101 again when the field goes idle now raises FirstArrival for Route 101.
        SetCurrentMap(layout, route101, secRoute101);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Equal(3, arrivals.Count);
        Assert.Equal(secRoute101, arrivals[2].MapSection);
        Assert.True(game.Arrivals.HasArrived(secRoute101));
    }

    [Fact]
    public void ContinueGameAndPreRecordedSetAndSeparateModSetsWork()
    {
        const string fixture = "arrivals_mods_fixture";
        var (layout, native, cb2Overworld) = CreateHarness(fixture);
        var saveStore = new InMemorySaveStore();

        ExpansionGame? modA = null, modB = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => modA = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore),
            mod => modB = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore));
        Assert.Empty(session.Errors);

        MapId oldale = modA!.Ids.Maps["MAP_OLDALE_TOWN"];
        int secOldale = modA.Arrivals.MapSection("MAPSEC_OLDALE_TOWN");

        // Pre-record Oldale in Mod A's save data before Mod A subscribes.
        byte[] preRecorded = new byte[(secOldale >> 3) + 1];
        preRecorded[secOldale >> 3] = (byte)(1 << (secOldale & 7));
        modA.SaveData.Set("first-arrivals", preRecorded);

        var arrivalsA = new List<int>();
        var arrivalsB = new List<int>();
        modA.Arrivals.FirstArrival += e => arrivalsA.Add(e.MapSection);
        modB!.Arrivals.FirstArrival += e => arrivalsB.Add(e.MapSection);

        Assert.True(modA.Arrivals.HasArrived(secOldale));
        Assert.False(modB.Arrivals.HasArrived(secOldale));

        // ContinueGame in Oldale: gMapHeader is not loaded at ContinueGame time, only by the first idle frame.
        SetCurrentMap(layout, default, 0);
        SetField(layout, cb2Overworld);
        ContinueGame(native, fixture);
        SetCurrentMap(layout, oldale, secOldale);
        Boundary(native, fixture);

        Assert.Empty(arrivalsA);
        Assert.Equal([secOldale], arrivalsB);
        Assert.True(modB.Arrivals.HasArrived(secOldale));
    }

    [Fact]
    public void ThrowingHandlerDoesNotBreakLaterArrivals()
    {
        const string fixture = "arrivals_throw_fixture";
        var (layout, native, cb2Overworld) = CreateHarness(fixture);
        var saveStore = new InMemorySaveStore();

        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore));
        Assert.Empty(session.Errors);

        MapId littleroot = game!.Ids.Maps["MAP_LITTLEROOT_TOWN"];
        MapId oldale = game.Ids.Maps["MAP_OLDALE_TOWN"];
        int secLittleroot = game.Arrivals.MapSection("MAPSEC_LITTLEROOT_TOWN");
        int secOldale = game.Arrivals.MapSection("MAPSEC_OLDALE_TOWN");

        var seenFirst = new List<int>();
        var seenSecond = new List<int>();
        game.Arrivals.FirstArrival += e =>
        {
            seenFirst.Add(e.MapSection);
            if (e.MapSection == secLittleroot)
            {
                throw new InvalidOperationException("handler boom");
            }
        };
        game.Arrivals.FirstArrival += e => seenSecond.Add(e.MapSection);

        SetCurrentMap(layout, littleroot, secLittleroot);
        SetField(layout, cb2Overworld);
        EnterMap(native, fixture);
        Assert.Throws<InvalidOperationException>(() => Boundary(native, fixture));
        Assert.Equal([secLittleroot], seenFirst);
        Assert.Equal([secLittleroot], seenSecond);
        Assert.True(game.Arrivals.HasArrived(secLittleroot));

        SetCurrentMap(layout, oldale, secOldale);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Equal([secLittleroot, secOldale], seenFirst);
        Assert.Equal([secLittleroot, secOldale], seenSecond);
        Assert.True(game.Arrivals.HasArrived(secOldale));
    }

    [Fact]
    public void LeavingToArrivedSectionBeforeIdleDropsPendingSection()
    {
        const string fixture = "arrivals_leave_arrived_fixture";
        var (layout, native, cb2Overworld) = CreateHarness(fixture);
        var saveStore = new InMemorySaveStore();

        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore));
        Assert.Empty(session.Errors);

        MapId route101 = game!.Ids.Maps["MAP_ROUTE101"];
        MapId oldale = game.Ids.Maps["MAP_OLDALE_TOWN"];
        int secRoute101 = game.Arrivals.MapSection("MAPSEC_ROUTE_101");
        int secOldale = game.Arrivals.MapSection("MAPSEC_OLDALE_TOWN");

        var arrivals = new List<int>();
        game.Arrivals.FirstArrival += e => arrivals.Add(e.MapSection);

        // Arrive in Oldale first so it is already recorded.
        SetCurrentMap(layout, oldale, secOldale);
        SetField(layout, cb2Overworld);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Equal([secOldale], arrivals);

        // Enter unvisited Route 101 while not idle, then leave to already-arrived Oldale before idle.
        SetField(layout, cb2Overworld, overworld: false);
        SetCurrentMap(layout, route101, secRoute101);
        EnterMap(native, fixture);
        SetCurrentMap(layout, oldale, secOldale);
        EnterMap(native, fixture);
        SetField(layout, cb2Overworld, overworld: true);
        Boundary(native, fixture);

        Assert.Equal([secOldale], arrivals);
        Assert.False(game.Arrivals.HasArrived(secRoute101));

        // Re-entering Route 101 with an idle boundary now raises FirstArrival once.
        SetCurrentMap(layout, route101, secRoute101);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Equal([secOldale, secRoute101], arrivals);
        Assert.True(game.Arrivals.HasArrived(secRoute101));
    }

    [Fact]
    public void DynamicSectionIsNeverRaisedOrRecorded()
    {
        const string fixture = "arrivals_dynamic_fixture";
        var (layout, native, cb2Overworld) = CreateHarness(fixture);
        var saveStore = new InMemorySaveStore();

        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore));
        Assert.Empty(session.Errors);

        MapId littleroot = game!.Ids.Maps["MAP_LITTLEROOT_TOWN"];
        int secDynamic = game.Arrivals.MapSection("MAPSEC_DYNAMIC");

        var arrivals = new List<int>();
        game.Arrivals.FirstArrival += e => arrivals.Add(e.MapSection);

        SetCurrentMap(layout, littleroot, secDynamic);
        SetField(layout, cb2Overworld);
        EnterMap(native, fixture);
        Boundary(native, fixture);

        Assert.Empty(arrivals);
        Assert.False(game.Arrivals.HasArrived(secDynamic));

        ContinueGame(native, fixture);
        SetCurrentMap(layout, littleroot, secDynamic);
        Boundary(native, fixture);

        Assert.Empty(arrivals);
        Assert.False(game.Arrivals.HasArrived(secDynamic));
    }

    [Fact]
    public void UnsubscribingBeforeCheckDoesNotRecordArrival()
    {
        const string fixture = "arrivals_unsub_fixture";
        var (layout, native, cb2Overworld) = CreateHarness(fixture);
        var saveStore = new InMemorySaveStore();

        ExpansionGame? game = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
            mod => game = AttachWithSaveStore(ModApiMod.For(mod), layout, native.Binding, saveStore));
        Assert.Empty(session.Errors);

        MapId littleroot = game!.Ids.Maps["MAP_LITTLEROOT_TOWN"];
        int secLittleroot = game.Arrivals.MapSection("MAPSEC_LITTLEROOT_TOWN");

        var arrivals = new List<int>();
        Action<FirstArrivalContext> handler = e => arrivals.Add(e.MapSection);
        game.Arrivals.FirstArrival += handler;

        SetCurrentMap(layout, littleroot, secLittleroot);
        SetField(layout, cb2Overworld, onFrameScript: 0x08200000);
        EnterMap(native, fixture);
        Boundary(native, fixture);
        Assert.Empty(arrivals);

        // Unsubscribe while the check is still waiting for the on-frame scene to clear.
        game.Arrivals.FirstArrival -= handler;
        SetField(layout, cb2Overworld, onFrameScript: 0);
        Boundary(native, fixture);

        Assert.Empty(arrivals);
        Assert.False(game.Arrivals.HasArrived(secLittleroot));

        // Re-subscribing and entering Littleroot again now records and raises it once.
        game.Arrivals.FirstArrival += handler;
        EnterMap(native, fixture);
        Boundary(native, fixture);

        Assert.Equal([secLittleroot], arrivals);
        Assert.True(game.Arrivals.HasArrived(secLittleroot));
    }

    private sealed class InMemorySaveStore : ISaveStore
    {
        private readonly ConcurrentDictionary<string, InMemoryModSaveData> _mods = new(StringComparer.Ordinal);

        public IModSaveData ForMod(string modId) =>
            _mods.GetOrAdd(modId, static id => new InMemoryModSaveData(id));
    }

    private sealed class InMemoryModSaveData(string modId) : IModSaveData
    {
        private readonly Dictionary<string, byte[]> _blocks = new(StringComparer.Ordinal);

        public string ModId { get; } = modId;

        public IReadOnlyList<string> Names => [.. _blocks.Keys];

        public byte[]? Get(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return _blocks.TryGetValue(name, out byte[]? data) ? [.. data] : null;
        }

        public void Set(string name, ReadOnlySpan<byte> data)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _blocks[name] = data.ToArray();
        }

        public void Remove(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _blocks.Remove(name);
        }

        public void DiscardUncommitted() => _blocks.Clear();
    }

    private sealed class SaveStorePluginContext(IPluginContext inner, ISaveStore saveStore) : IPluginContext
    {
        public ADMG101.ModApi.Mod Mod => inner.Mod;
        public string GameId => inner.GameId;
        public string RomSha1 => inner.RomSha1;
        public IDescriptorCatalog Descriptors => inner.Descriptors;
        public GameApiDescriptor? Descriptor => inner.Descriptor;
        public ADMG101.ModApi.Symbols.IGameSurface Surface => inner.Surface;
        public IGuestMachine Machine => inner.Machine;
        public ReadOnlyMemory<byte>? StoredRom => inner.StoredRom;
        public GameImage? StoredGame => inner.StoredGame;
        public IEnumerable<(string Name, uint Address)> DataSymbols => inner.DataSymbols;
        public ISaveStore? ContentStore => saveStore;
        public IAudioMixer Mixer => inner.Mixer;
        public ILinkSessionSource LinkSession => inner.LinkSession;
        public IAudioRouting AudioRouting => inner.AudioRouting;
        public INetplayRoom? Netplay => inner.Netplay;
        public IGameSymbols CreateSymbols(GameApiDescriptor? descriptor = null) => inner.CreateSymbols(descriptor);
        public IGameFunctions CreateFunctions(ADMG101.ModApi.Mod owner, GameApiDescriptor? descriptor) => inner.CreateFunctions(owner, descriptor);
        public IContentRegistry CreateContentRegistry(GameApiDescriptor descriptor, IEnumerable<ContentKind> kinds, Func<string, byte[]> encodeText, ISaveStore? store) =>
            inner.CreateContentRegistry(descriptor, kinds, encodeText, store);
        public void RegisterCapabilities(CapabilitySet capabilities) => inner.RegisterCapabilities(capabilities);
        public IRequirementChecker CreateRequirementChecker(GameApiDescriptor? descriptor, bool isValidatedBuild) => inner.CreateRequirementChecker(descriptor, isValidatedBuild);
        public Requirements ManifestRequirements(ADMG101.ModApi.Mod mod) => inner.ManifestRequirements(mod);
        public void Info(string message) => inner.Info(message);
        public void Warn(string message) => inner.Warn(message);
        public void Error(string message) => inner.Error(message);
    }
}
