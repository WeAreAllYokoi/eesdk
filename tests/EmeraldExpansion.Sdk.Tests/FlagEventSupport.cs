using System.Reflection;
using AGBModern;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Behaviour for the fake game's flag and var accessors and event anchors, modelled on build 46's event_data.c and
/// battle_main.c: 32-bit flag ids and var values. It is installed once, as replacements owned by <see cref="TestMods.C"/>, so
/// the hooks of the mods under test run around it exactly as they run around the game's own functions.
/// </summary>
internal static class FakeAccessors
{
    public const uint SaveBlock1 = 0x02030000;
    public const uint InBattleByte = FakeGame.Main + 0x439;

    private static readonly Lazy<bool> Installed = new(Install);
    private static readonly Dictionary<uint, bool> UnsavedFlags = [];
    private static readonly uint[] UnsavedVars = new uint[0x10000];

    /// <summary>The build the accessors model: <see cref="FakeGame.Layout"/> unless a test resets to another.</summary>
    public static SdkLayout Layout { get; private set; } = FakeGame.Layout;

    /// <summary>Every accessor call, as "FlagSet 20" (hex id).</summary>
    public static List<string> Calls { get; } = [];

    /// <summary>The state rejections the game would have recorded (sADMG_StateRejectionGeneration).</summary>
    public static int Rejections { get; private set; }

    /// <summary>Whether the next CB2_InitBattleInternal reaches its commit point instead of taking an ADMG early return.</summary>
    public static bool BattleInitCommits { get; set; }

    /// <summary>Whether ReturnFromBattleToOverworld returns early, as it does while linked players are connected.</summary>
    public static bool LinkedPlayersConnected { get; set; }

    /// <summary>
    /// Whether NewGameInitData and CopyPartyAndObjectsFromSave take a jump the recompiled code cannot follow
    /// (<see cref="FakeGame.UnwindTarget"/>), so the game unwinds through their return hooks.
    /// </summary>
    public static bool AnchorsUnwind { get; set; }

    public static uint SaveBlock1Pointer => FakeGame.Game.Binding.FindData("gSaveBlock1Ptr", out uint address) == SymbolLookup.Found ? address : throw new InvalidOperationException();

    private static uint FlagsOffset => (uint)FakeGame.Layout.Struct("SaveBlock1")["flags"].Offset;

    private static uint VarsOffset => (uint)FakeGame.Layout.Struct("SaveBlock1")["vars"].Offset;

    /// <summary>
    /// Installs the behaviour if it is not yet, and starts every test from the same state: save blocks set up, nothing set, no
    /// added trainers, and the accessors modelling <paramref name="layout"/> (<see cref="FakeGame.Layout"/> by default).
    /// </summary>
    public static void Reset(bool saveBlocks = true, SdkLayout? layout = null)
    {
        _ = Installed.Value;
        Layout = layout ?? FakeGame.Layout;
        SetAddedTrainers(0);
        lock (Calls)
        {
            Calls.Clear();
        }

        Rejections = 0;
        BattleInitCommits = false;
        LinkedPlayersConnected = false;
        AnchorsUnwind = false;
        UnsavedFlags.Clear();
        Array.Clear(UnsavedVars);
        for (uint a = SaveBlock1; a < SaveBlock1 + (uint)FakeGame.Layout.Struct("SaveBlock1").Size; a += 4)
        {
            Memory.Poke<uint>(a) = 0;
        }

        Memory.Poke<uint>(SaveBlock1Pointer) = saveBlocks ? SaveBlock1 : 0;
        Memory.Poke<byte>(InBattleByte) = 0;
        Memory.Poke<byte>(FakeGame.LinkMaster) = 0;
    }

    public static void SetSaveBlocks(bool present) => Memory.Poke<uint>(SaveBlock1Pointer) = present ? SaveBlock1 : 0;

    /// <summary>How many trainers mods added (<c>gADMG_RegistryCounts.addedTrainers</c>), so how many defeat flags from 0x10000 the game holds.</summary>
    public static void SetAddedTrainers(uint count) => Memory.Poke<uint>(FakeGame.RegistryCounts + AddedTrainersOffset) = count;

    // offsetof(struct ADMG_RegistryCounts, addedTrainers) on build 46
    private const uint AddedTrainersOffset = 32;

    public static bool InBattle => (Memory.Peek<byte>(InBattleByte) & 0x02) != 0;

    // SaveBlock1.location.mapId: one 32-bit MapId (group << 8 | num) in build 46
    public static void SetLocation(int group, int num)
    {
        uint location = SaveBlock1 + (uint)FakeGame.Layout.Struct("SaveBlock1")["location"].Offset + (uint)FakeGame.Layout.Struct("WarpData")["mapId"].Offset;
        Memory.Poke<uint>(location) = new MapId(group, num).Value;
    }

    /// <summary>Calls a function of the fake game on a thread named Game, the way the game's own code calls it.</summary>
    public static RecompContext Run(string function, params uint[] arguments)
    {
        var ctx = new RecompContext { R13 = 0x03007E00 };
        ctx.R0 = arguments.Length > 0 ? arguments[0] : 0;
        ctx.R1 = arguments.Length > 1 ? arguments[1] : 0;
        ctx.R2 = arguments.Length > 2 ? arguments[2] : 0;
        ctx.R3 = arguments.Length > 3 ? arguments[3] : 0;
        Threads.Run(() => FakeGame.Game.Function(function)(ctx));
        return ctx;
    }

    public static IReadOnlyList<string> TakeCalls()
    {
        lock (Calls)
        {
            var calls = Calls.ToList();
            Calls.Clear();
            return calls;
        }
    }

    private static void Note(string call)
    {
        lock (Calls)
        {
            Calls.Add(call);
        }
    }

    private static bool Install()
    {
        var mod = TestMods.C;
        var binding = FakeGame.Game.Binding;
        void Replace(string name, RecompFunc body) => ModApiMod.RuntimeOf(mod).Replace(ref binding.PatchSlot(name), body, "Funcs.Patches." + name);

        Replace("FlagGet", ctx =>
        {
            uint id = FlagId("FlagGet", ctx);
            Note($"FlagGet {id:X}");
            ctx.R0 = TryFlag(id, out uint address, out uint key) ? (address != 0 ? (uint)((Memory.Read8(address) >> (int)(id & 7)) & 1) : UnsavedFlags.GetValueOrDefault(key) ? 1u : 0u) : 0;
        });
        Replace("FlagSet", ctx => WriteFlag("FlagSet", ctx, (_, _) => true));
        Replace("FlagClear", ctx => WriteFlag("FlagClear", ctx, (_, _) => false));
        Replace("FlagToggle", ctx => WriteFlag("FlagToggle", ctx, (_, old) => !old));
        Replace("VarGet", ctx =>
        {
            ushort id = (ushort)ctx.R0;
            Note($"VarGet {id:X}");
            ctx.R0 = id < 0x4000 ? id : TryVar(id, out uint address) ? (address != 0 ? Memory.Read32(address) : UnsavedVars[id]) : 0xFFFFu;
        });
        Replace("VarSet", ctx =>
        {
            ushort id = (ushort)ctx.R0;
            uint value = ctx.R1;   // VarSet(u16, u32)
            Note($"VarSet {id:X}");
            if (id >= 0x4000 && TryVar(id, out uint address))
            {
                if (address != 0)
                {
                    Memory.Write32(address, value);
                }
                else
                {
                    UnsavedVars[id] = value;
                }

                ctx.R0 = 1;
            }
            else
            {
                ctx.R0 = 0;
            }

            ctx.R1 = 0xBAD1;
        });

        // Commits only when told to; otherwise the ADMG early return that leaves gMain.inBattle clear
        Replace("CB2_InitBattleInternal", ctx =>
        {
            Note("CB2_InitBattleInternal");
            if (BattleInitCommits)
            {
                Memory.Write8(InBattleByte, (byte)(Memory.Read8(InBattleByte) | 0x02));
            }

            ctx.R0 = 0xBAD0;
        });
        Replace("ReturnFromBattleToOverworld", ctx =>
        {
            Note("ReturnFromBattleToOverworld");
            if (!LinkedPlayersConnected)
            {
                Memory.Write8(InBattleByte, (byte)(Memory.Read8(InBattleByte) & ~0x02));
            }
        });

        foreach (string anchor in (string[])["NewGameInitData", "CopyPartyAndObjectsFromSave"])
        {
            Replace(anchor, ctx =>
            {
                if (AnchorsUnwind)
                {
                    Recomp.IndirectJump(ctx, FakeGame.UnwindTarget);
                }
            });
        }

        // Fills in the personality and leaves nothing of its arguments in r0-r3, as the real one does
        Replace("CreateBoxMon", ctx =>
        {
            Note("CreateBoxMon");
            Memory.Write32(ctx.R0, ctx.R3);
            Memory.Write16(ctx.R0 + 0x20, (ushort)ctx.R1);
            (ctx.R0, ctx.R1, ctx.R2, ctx.R3) = (0xBAD0, 0xBAD1, 0xBAD2, 0xBAD3);
        });
        return true;
    }

    private static void WriteFlag(string function, RecompContext ctx, Func<uint, bool, bool> change)
    {
        uint id = FlagId(function, ctx);
        Note($"{function} {id:X}");
        if (TryFlag(id, out uint address, out uint key))
        {
            if (address != 0)
            {
                bool old = ((Memory.Read8(address) >> (int)(id & 7)) & 1) != 0;
                byte bit = (byte)(1 << (int)(id & 7));
                Memory.Write8(address, change(id, old) ? (byte)(Memory.Read8(address) | bit) : (byte)(Memory.Read8(address) & ~bit));
            }
            else if (key != 0)
            {
                UnsavedFlags[key] = change(id, UnsavedFlags.GetValueOrDefault(key));
            }
        }

        ctx.R0 = 0;
    }

    // The flag id the accessor takes from r0, as wide as the modelled layout's prototype says (u32 in build 46)
    private static uint FlagId(string function, RecompContext ctx) =>
        Layout.Descriptor.TryGetPrototype(function, out var prototype) && prototype.Parameters[0].Bits == 32 ? ctx.R0 : (ushort)ctx.R0;

    // GetFlagPointer: id 0 has no storage and no rejection; a saved id needs gSaveBlock1Ptr; an added trainer's defeat flag
    // needs that many added trainers; anything else the layout refuses is a rejection
    private static bool TryFlag(uint id, out uint address, out uint key)
    {
        address = 0;
        key = 0;
        if (id == 0)
        {
            return true;
        }

        var region = Layout.Flags.RegionOf(id);
        uint saveBlock1 = Memory.Peek<uint>(SaveBlock1Pointer);
        if (region is null || (region.IsSaved && saveBlock1 == 0)
            || (region.Count is not null && id - region.First >= Memory.Peek<uint>(FakeGame.RegistryCounts + AddedTrainersOffset)))
        {
            Rejections++;
            return false;
        }

        if (region.IsSaved)
        {
            address = saveBlock1 + FlagsOffset + id / 8;
        }
        else
        {
            key = id;
        }

        return true;
    }

    private static bool TryVar(ushort id, out uint address)
    {
        address = 0;
        var region = Layout.Vars.RegionOf(id);
        uint saveBlock1 = Memory.Peek<uint>(SaveBlock1Pointer);
        if (region is null || (region.IsSaved && saveBlock1 == 0))
        {
            Rejections++;
            return false;
        }

        if (region.IsSaved)
        {
            address = saveBlock1 + VarsOffset + (uint)(4 * (id - 0x4000));   // u32 vars[]
        }

        return true;
    }
}

/// <summary>What the code mods of a <see cref="ModSession"/> do in their Load, by mod id.</summary>
public static class ModScripts
{
    private static readonly Dictionary<string, Action<Mod>> Scripts = [];

    /// <summary>Called by every code mod a <see cref="ModSession"/> compiles.</summary>
    public static void Run(Mod mod)
    {
        Action<Mod>? script;
        lock (Scripts)
        {
            script = Scripts.GetValueOrDefault(mod.Manifest.Id);
        }

        script?.Invoke(mod);
    }

    internal static void Set(string id, Action<Mod>? script)
    {
        lock (Scripts)
        {
            if (script is null)
            {
                Scripts.Remove(id);
            }
            else
            {
                Scripts[id] = script;
            }
        }
    }
}

/// <summary>
/// Code mods loaded by the real <c>ModManager.Load</c>, the way the host loads them before the game starts: each has a
/// <c>mod.json</c> that depends on the SDK and a compiled entry point that runs its <see cref="ModScripts"/> script. Disposing
/// it rolls every mod back.
/// </summary>
internal sealed class ModSession : IDisposable
{
    private static readonly MethodInfo LoadMethod = typeof(ModManager).GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly Lazy<byte[]> TestAssembly = new(() => File.ReadAllBytes(typeof(ModScripts).Assembly.Location));
    private static int s_sessions;

    private readonly string _root;
    private readonly string[] _ids;

    private ModSession(string root, string[] ids, IReadOnlyList<ModError> errors)
    {
        _root = root;
        _ids = ids;
        Errors = errors;
    }

    /// <summary>What the mod runtime reported for the load.</summary>
    public IReadOnlyList<ModError> Errors { get; }

    /// <summary>The mods, in the order given, whether or not they loaded.</summary>
    public IReadOnlyList<Mod> Mods => [.. _ids.Select(id => ModManager.Mods.Single(mod => mod.Manifest.Id == id))];

    public Mod this[int index] => Mods[index];

    public static bool IsLoaded(Mod mod) => ModManager.Loaded.Contains(mod);

    /// <summary>Attaches the way <see cref="ExpansionSdk.Attach"/> does, to the fake game.</summary>
    public static ExpansionGame Attach(Mod mod) => SdkTestHost.Attach(ModApiMod.For(mod), FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);

    private static readonly Lazy<bool> SdkBuiltIn = new(() =>
    {
        ModManager.RegisterEmbeddedMod(ExpansionSdk.ModId, SdkTestHost.ManifestOnlyPackage());
        return true;
    });

    /// <summary>Opens and loads one code mod per script, in that order, under <paramref name="policy"/>.</summary>
    public static ModSession Load(ModLoadFailurePolicy policy, params Action<Mod>[] scripts)
    {
        // TestMods scans its own folder the first time it is used; that must not happen while a session's mods are open
        _ = TestMods.A;
        int session = Interlocked.Increment(ref s_sessions);
        string root = Path.Combine(Path.GetTempPath(), $"ee-sdk-mods-{Environment.ProcessId}-{session}-{Guid.NewGuid():N}");
        string mods = Directory.CreateDirectory(Path.Combine(root, "mods")).FullName;
        // The SDK's built-in mod is built into the project, as the host registers it: below every other mod, the platform
        _ = SdkBuiltIn.Value;

        // Assembly names must be unique in the mod runtime's one mod load context, so ids carry the session
        var ids = new string[scripts.Length];
        for (int i = 0; i < scripts.Length; i++)
        {
            ids[i] = $"sdk-session{session}-mod{i}";
            string folder = Directory.CreateDirectory(Path.Combine(mods, ids[i])).FullName;
            File.WriteAllText(Path.Combine(folder, "mod.json"),
                $$"""{"id": "{{ids[i]}}", "game_id": "emerald-expansion", "display_name": "{{ids[i]}}", "version": "1.0.0", "authors": ["tests"], "minimum_recomp_version": "0.1.0", "dependencies": ["emerald-expansion-sdk:0.1.0"], "enabled_by_default": true}""");
            File.WriteAllBytes(Path.Combine(folder, ids[i] + ".dll"), Compiler.Compile(ids[i], """
                public sealed class Entry : LibRecomp.Mods.IMod
                {
                    public void Load(LibRecomp.Mods.Mod mod) => EmeraldExpansion.Sdk.Tests.ModScripts.Run(mod);
                }
                """, TestAssembly.Value));
            ModScripts.Set(ids[i], scripts[i]);
        }

        Recomp.RegisterConfigPath(root);
        Recomp.Start(new SemanticVersion(0, 1, 0), _ => { });
        ModManager.FailurePolicy = policy;
        var errors = (IReadOnlyList<ModError>)LoadMethod.Invoke(null, [Game("emerald-expansion")])!;
        return new ModSession(root, ids, errors);
    }

    /// <summary>Takes back every loaded mod, as the mod runtime does before it loads mods again.</summary>
    public void RollBack() => LoadMethod.Invoke(null, [Game("sdk-tests-nothing")]);

    public void Dispose()
    {
        RollBack();
        ModManager.FailurePolicy = ModLoadFailurePolicy.StopGame;
        foreach (string id in _ids)
        {
            ModScripts.Set(id, null);
        }

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temporary folder; the system cleans it up eventually
        }
    }

    private static GameEntry Game(string modGameId) => new("sdk-tests", modGameId, "POKEMON EMER", Target.RomSha1, default, default, _ => { });
}
