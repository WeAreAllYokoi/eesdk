using System.Reflection;
using System.Text.Json;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // The native tests of single features, selected with EE_R38_VERIFY_FEATURE=c-tests/<feature key>. Reports and the private
    // save go to EE_R38_C_OUT, never into the preparation.
    private const string BucketCFeaturePrefix = "c-tests/";

    private static void VerifyBucketCFeature(ExpansionGame game, ExpansionGame other, GameAssemblyBinding binding, GuestContext context, string feature)
    {
        string output = Environment.GetEnvironmentVariable("EE_R38_C_OUT") ?? throw new InvalidOperationException("Set EE_R38_C_OUT to a folder for reports and the private save.");
        Directory.CreateDirectory(output);
        FrameHarness.ProgressPath = Path.Combine(output, "progress-" + feature.Replace('/', '_') + ".log");
        object result = feature switch
        {
            "battle-mechanics/frostbite" => VerifyFrostbite(game, binding, context, output),
            "battle-mechanics/fog-battle-condition" => VerifyFogBattleCondition(game, binding, context, output),
            "random-generation/random-moves-and-balls" => VerifyRandomMovesAndBalls(game, binding, context, output),
            "owe/roamers-outbreaks-and-feebas-spots" => VerifyOweSpecialSources(game, binding, context, output),
            "owe/shiny-presentation-and-protection" => VerifyOweShinyProtection(game, binding, context, output),
            "owe/wander-chase-and-flee" => VerifyOweMovements(game, binding, context, output, chaseFamily: true),
            "owe/watch-approach-or-disappear" => VerifyOweMovements(game, binding, context, output, chaseFamily: false),
            "vs-seeker/charge-the-vs-seeker" => VerifyVsSeekerCharge(game, binding, context, output),
            "object-palettes/dynamic-overworld-palettes" => VerifyDynamicOverworldPalettes(game, context),
            "battle-pacing/simultaneous-hp-bar-changes" => VerifySimultaneousHpBars(game, context),
            "vs-seeker/choose-the-rematch-team" => VerifyVsSeekerRematchTeam(game, binding, context, output),
            "vs-seeker/reset-after-a-rematch" => VerifyVsSeekerReset(game, binding, context, output),
            "trainer-ai/max-ai-timing" => VerifyMaxAiTiming(game, binding, context, output),
            "arrivals/first-arrival" => VerifyFirstArrivals(game, binding, context, output),
            "weather/current-and-next-weather" or "weather/custom-weather-cycles" or "weather/map-specific-weather-probabilities"
                or "outbreaks/define-an-outbreak" or "outbreaks/start-or-choose-an-outbreak-dynamically"
                or "vs-seeker/find-eligible-nearby-trainers" or "vs-seeker/signal-ready-trainers"
                or "spots/custom-spot-shapes-and-positions" or "spots/associate-patterns-with-other-species"
                or "owe/detection-and-movement-limits"
                or "apricorns/define-an-apricorn-tree" or "apricorns/pick-and-count-apricorns" or "apricorns/remember-a-picked-tree" or "apricorns/daily-tree-reset"
                or "npc-followers/assign-hide-or-dismiss-a-companion" or "npc-followers/follow-across-movement-and-map-changes"
                or "npc-followers/follower-dialogue-and-scripts" or "npc-followers/companion-as-a-battle-partner"
                => VerifyWorldFeature(game, other, binding, context, output, feature),
            _ when IsDeveloperToolsFeature(feature) => VerifyDeveloperTools(game, other, binding, context, output, feature),
            "start-menu/added-options" => VerifyStartMenuOptions(game, other, new FrameHarness(game, context)),
            "regions/hoenn-and-kanto-content" => VerifyRegionalContent(game, binding, context, output),
            "regions/region-specific-scripts-and-services" => VerifyRegionalServices(game, binding, context, output),
            "regions/safe-regional-context" => VerifyRegionalContext(game, binding, context, output),
            "new-game/extended-stores" => VerifyNewGameClearsExtendedStores(game, binding, context, output),
            _ when BattleScriptingFeatures.Contains(feature) => VerifyBattleScripting(game, other, binding, context, output, feature),
            "battle-records/recorder" => VerifyBattleRecords(game, binding, context, output),
            _ => throw new InvalidOperationException("No feature test for " + feature),
        };
        File.WriteAllText(Path.Combine(output, feature.Replace('/', '_') + ".json"), JsonSerializer.Serialize(new { status = "PASS", feature, result },
            new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>
    /// The settings-smoke frame loop (SettingsSmokeNativeTests): a private save, the game's own main callbacks, then VBlankIntrWait,
    /// through which the game's own V-count and V-blank interrupts run (DoMapLoadLoop, for one, waits on the DMA they service).
    /// </summary>
    private sealed class FrameHarness
    {
        public const ushort A = 0x1, B = 0x2, Start = 0x8, Right = 0x10, Left = 0x20, Up = 0x40, Down = 0x80;
        private readonly ExpansionGame _game;
        private readonly GuestContext _context;
        private readonly List<uint> _allocations = [];
        private readonly uint _callback1, _callback2, _newKeys, _heldKeys, _repeatKeys;
        public long Frames { get; private set; }
        // A progress trail (EE_R38_C_OUT/progress-<feature>.log) so a run that stalls shows where
        public static string? ProgressPath { get; set; }
        public void Log(string message) { if (ProgressPath is { } path) File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} frame {Frames}: {message}{Environment.NewLine}"); }
        public List<string> Asserts { get; } = [];

        public FrameHarness(ExpansionGame game, GuestContext context)
        {
            _game = game;
            _context = context;
            uint main = game.Symbols.Address("gMain");
            var layout = game.Layout.Struct("Main");
            uint Member(string name) => main + (uint)layout[name].Offset;
            _callback1 = Member("callback1"); _callback2 = Member("callback2");
            _newKeys = Member("newKeys"); _heldKeys = Member("heldKeys"); _repeatKeys = Member("newAndRepeatedKeys");
        }

        public GuestContext Context => _context;
        /// <summary>Runs each frame after callback2, before VBlankIntrWait.</summary>
        public Action? AfterCallbacks { get; set; }
        public ExpansionGame Game => _game;
        public uint Call(string name, params uint[] args) => _game.Functions.Call(_context, name, args).Value;
        /// <summary>A call from inside a wrapper, on the wrapper's own context.</summary>
        public uint CallIn(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
        public uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        public uint Address(string name) => _game.Symbols.Address(name);
        public uint Save1 => Memory.Read32(Address("gSaveBlock1Ptr"));
        public uint Save1Field(string field) => Save1 + (uint)_game.Layout.Struct("SaveBlock1")[field].Offset;
        public uint MonSize => (uint)_game.Layout.Struct("Pokemon").Size;
        public uint PlayerMon(uint index) => Address("gParties") + Named("B_TRAINER_PLAYER") * Named("PARTY_SIZE") * MonSize + index * MonSize;
        public uint EnemyMon(uint index) => Address("gParties") + Named("B_TRAINER_OPPONENT_A") * Named("PARTY_SIZE") * MonSize + index * MonSize;
        public uint BattleMon(uint battler) => Address("gBattleMons") + battler * (uint)_game.Layout.Struct("BattlePokemon").Size;
        public uint BattleMonField(uint battler, string field) => _game.Layout.Access("BattlePokemon", field).ReadUInt(BattleMon(battler));
        public string Callback2 => _game.Symbols.Function(Memory.Read32(_callback2));
        public uint MapId() => Memory.Read32(Save1Field("location"));

        public uint Allocate(int size, string label)
        {
            uint address = NativeMemory.Allocate(size, "bucket-c-" + label);
            _allocations.Add(address);
            return address;
        }

        public void FreeAll()
        {
            foreach (uint address in _allocations) NativeMemory.Free(address);
            _allocations.Clear();
        }

        /// <summary>Private save blocks, a player name, a heap, the graphics, sound and interrupt services, all eight badges.</summary>
        public void StartPrivateGame()
        {
            Memory.Write32(Address("gSaveBlock1Ptr"), Allocate(_game.Layout.Struct("SaveBlock1").Size, "save1"));
            uint save2 = Allocate(_game.Layout.Struct("SaveBlock2").Size, "save2");
            Memory.Write32(Address("gSaveBlock2Ptr"), save2);
            Memory.Write32(Address("gSaveBlock3Ptr"), Allocate(_game.Layout.Struct("SaveBlock3").Size, "save3"));
            Memory.Write32(Address("gPokemonStoragePtr"), Allocate(_game.Layout.Struct("PokemonStorage").Size, "storage"));
            uint playerName = save2 + (uint)_game.Layout.Struct("SaveBlock2")["playerName"].Offset;
            Memory.Write8(playerName, 0xBB); Memory.Write8(playerName + 1, 0xFF);
            Call("InitHeap", Allocate(0x80000, "heap"), 0x80000);
            Call("ADMG_InitExtendedStores"); // as AgbMain: the added trainers' defeat flags and added species' Pokédex bits
            Call("SetDefaultFontsPointer");
            Call("ResetTasks");
            Call("ResetSpriteData");
            Call("ResetPaletteFade");
            Call("FreeAllSpritePalettes");
            Call("FieldEffectActiveListClear");
            typeof(Video).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [false]);
            typeof(APU).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            Call("m4aSoundInit");
            Call("InitIntrHandlers");
            Call("EnableVCountIntrAtLine150"); // as AgbMain
            Call("ClearDma3Requests");
            Call("ScriptContext_Init");
            Call("SetBagItemsPointers");
            Call("SetMoney", Save1Field("money"), 3000);
            Call("FlagSet", Named("FLAG_SYS_POKEDEX_GET"));
            Call("FlagSet", Named("FLAG_RECEIVED_POKEDEX_FROM_BIRCH"));
            // All eight badges: the default obedience rules (B_OBEDIENCE_MECHANICS) make a player's own level-100 Pokémon disobey without them
            for (int badge = 1; badge <= 8; badge++) Call("FlagSet", Named($"FLAG_BADGE0{badge}_GET"));
            // Route 101's opening-scene objects (Birch, his bag, the Zigzagoon, a boy) stay hidden, as after the intro
            foreach (string scene in new[] { "FLAG_HIDE_ROUTE_101_BIRCH", "FLAG_HIDE_ROUTE_101_BIRCH_STARTERS_BAG", "FLAG_HIDE_ROUTE_101_BIRCH_ZIGZAGOON_BATTLE", "FLAG_HIDE_ROUTE_101_BOY", "FLAG_HIDE_ROUTE_101_ZIGZAGOON" })
                Call("FlagSet", Named(scene));
            // Battle style Set (OPTIONS_BATTLE_STYLE_SET = 1): no "switch Pokémon?" prompt after a trainer's Pokémon faints
            WriteField("SaveBlock2", "optionsBattleStyle", save2, 1);
            // An assertf names its failure before the crash screen
            _game.Functions.Wrap("AssertfCrashScreen", (c, next) =>
            {
                var text = new System.Text.StringBuilder();
                for (uint at = c.Argument(1); at != 0 && Memory.Read8(at) != 0 && text.Length < 120; at++) text.Append((char)Memory.Read8(at));
                Asserts.Add($"assert '{text}' args {c.Argument(2)} {c.Argument(3)} at frame {Frames}");
                throw new InvalidOperationException("Guest assert: " + Asserts[^1]);
            });
        }

        /// <summary>Writes a struct field through its measured layout, bit-field aware.</summary>
        public void WriteField(string type, string field, uint address, uint value)
        {
            var access = _game.Layout.Access(type, field);
            uint at = access.AddressIn(address);
            int size = access.Field!.Size;
            uint original = size switch { 1 => Memory.Read8(at), 2 => Memory.Read16(at), _ => Memory.Read32(at) };
            if (access.Field.IsBitField)
            {
                uint mask = ((1u << access.Field.BitCount) - 1) << access.Field.BitShift;
                value = (original & ~mask) | ((value << access.Field.BitShift) & mask);
            }
            switch (size) { case 1: Memory.Write8(at, (byte)value); break; case 2: Memory.Write16(at, (ushort)value); break; default: Memory.Write32(at, value); break; }
        }

        public void Frame(ushort keys = 0)
        {
            if (Frames < 4) Log($"frame start, callback2 {Callback2}");
            Memory.Write16(_newKeys, keys);
            Memory.Write16(_heldKeys, keys);
            Memory.Write16(_repeatKeys, keys);
            Call("Overworld_SendKeysToLinkIsRunning");
            string stage = "callback1";
            try
            {
                Invoke(Memory.Read32(_callback1), "bucket-c callback1");
                stage = "callback2";
                Invoke(Memory.Read32(_callback2), "bucket-c callback2");
                AfterCallbacks?.Invoke(); // optional: what AgbMain runs after the callbacks (MapMusicMain)
                stage = "VBlankIntrWait";
                Call("VBlankIntrWait"); // as the settings smoke loop: the game's own interrupt delivery
            }
            catch (Exception error) when (error is not TimeoutException)
            {
                throw new InvalidOperationException($"Frame {Frames} ({stage}; callback1 {_game.Symbols.Function(Memory.Read32(_callback1))}, callback2 {Callback2}) failed: {error.Message}", error);
            }
            Frames++;
            if (Frames % 1000 == 0) Log($"callback2 {Callback2}");
        }

        private void Invoke(uint address, string label)
        {
            if (address != 0) GuestCall.Invoke(_context, label, Recomp.LookupFunc(address), []);
        }

        public bool OnCallback(string function) => (Memory.Read32(_callback2) & ~1u) == Address(function);
        public bool Idle() => OnCallback("CB2_Overworld") && _game.IsFieldIdle(_context) && Call("ArePlayerFieldControlsLocked") == 0;

        public void Until(Func<bool> done, string what, int limit = 1800, ushort keys = 0)
        {
            for (int i = 0; !done(); i++)
            {
                if (i >= limit) throw new TimeoutException($"Did not reach: {what} in {limit} frames (callback2 {Callback2}).");
                Frame(keys);
            }
        }

        /// <summary>A on alternate frames (text, menus, the first move in battle) until the overworld is idle again.</summary>
        public void PlayUntilIdle(string what, int limit, Action? perFrame = null)
        {
            Log("playing " + what);
            for (int i = 0; !Idle(); i++)
            {
                if (i >= limit) throw new TimeoutException($"Did not return to the overworld after {what} (callback2 {Callback2}).");
                Frame(i % 2 == 0 ? A : (ushort)0);
                perFrame?.Invoke();
            }
        }

        /// <summary>A warp the way DoWarp does it, then CB2_LoadMap played until the overworld is idle.</summary>
        public void Warp(string map, int x, int y)
        {
            Log($"warp to {map} ({x}, {y})");
            Call("SetWarpDestination", _game.Ids.Maps[map].Value, 0xFFFFFFFF, (uint)x, (uint)y);
            Call("WarpIntoMap");
            Call("ResetInitialPlayerAvatarState");
            Memory.Write32(Address("gFieldCallback"), 0);
            Call("SetMainCallback2", Address("CB2_LoadMap") | 1u);
            Until(Idle, "an idle overworld on " + map);
        }

        public void GiveMon(string species, uint level, string? move = null)
        {
            Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", (uint)_game.Ids.Species[species], level, 0));
            uint count = Call("CalculatePlayerPartyCount");
            Assert.InRange(count, 1u, Named("PARTY_SIZE"));
            if (move is not null) Call("SetMonMoveSlot", PlayerMon(count - 1), (uint)_game.Ids.Moves[move], 0);
        }

        /// <summary>A scripted wild battle against one Pokémon, as setwildbattle + dowildbattle start it.</summary>
        public void StartScriptedWildBattle(string species, uint level)
        {
            Call("CreateScriptedWildMon", (uint)_game.Ids.Species[species], level, 0);
            Call("BattleSetup_StartScriptedWildBattle");
        }
    }

    /// <summary>The content registry over every kind, so options that change compiled data compose their measured writes.</summary>
    private static void InstallPrivateRegistry(ExpansionGame game, GameAssemblyBinding binding, string output, string label)
    {
        var descriptor = game.Layout.Descriptor;
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(output, label + "-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);
    }
}
