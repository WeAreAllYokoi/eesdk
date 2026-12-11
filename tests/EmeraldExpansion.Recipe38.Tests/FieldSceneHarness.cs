using System.Reflection;
using System.Text;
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
    private const string FieldFeaturePrefix = "field/";

    // Field and UI features: EE_R38_VERIFY_FEATURE=field/<group> with EE_R38_FIELD_VARIANT naming the option selection. Options
    // are selected while mods load, before content freezes (as a mod selects them), so each variant is its own process; each case
    // drives the game's own code on real frames. The report goes to EE_R38_FIELD_REPORT.
    private static void VerifyFieldGroup(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work, string group)
    {
        string variant = Environment.GetEnvironmentVariable("EE_R38_FIELD_VARIANT") is { Length: > 0 } v ? v : "default";
        (Action<GameConfig> Configure, Action<FieldScene, List<object>> Verify) run = group switch
        {
            "instant-text" => (c => ConfigureInstantText(c, variant), (s, cases) => VerifyInstantText(s, variant, cases)),
            "item-descriptions" => (c => ConfigureItemDescriptions(c, variant), (s, cases) => VerifyItemDescriptions(s, variant, cases)),
            "forget-hms" => (c => ConfigureForgetHms(c, variant), (s, cases) => VerifyForgetHms(s, variant, cases)),
            "boxes" => (c => ConfigureBoxes(c, variant), (s, cases) => VerifyBoxes(s, variant, cases)),
            "npc-followers" => (c => ConfigureNpcFollowers(c, variant), (s, cases) => VerifyNpcFollowers(s, variant, cases)),
            "text-speed" => (_ => { }, VerifyTextSpeedForce),
            "object-palettes" => (_ => { }, VerifyObjectGraphicsIds),
            "dexnav-levels" => (c => c.Configure("USE_DEXNAV_SEARCH_LEVELS", 1), VerifyDexNavLevelBoundaries),
            "spots" => (_ => { }, VerifySpindaSpots),
            "outbreaks" => (_ => { }, VerifyOutbreakExpiry),
            "fixes" => (_ => { }, VerifyGameFixes),
            "random-generation" => (_ => ConfigureRandomGeneration(game), VerifyRandomGenerationRulesets),
            "hgss" => (c => ConfigureHgss(c, variant), (s, cases) => VerifyHgssPokedex(s, variant, cases)),
            "forms" or "party-ui" or "storage" or "evolution" or "relearner" =>
                (c => ConfigureFormsParty(game, c, group, variant), (s, cases) => VerifyFormsParty(s, group, variant, cases)),
            "maps" => (_ => ConfigureMaps(game, context, variant), (s, cases) => VerifyMaps(s, variant, cases)),
            _ => throw new ArgumentException("No field test group " + group),
        };
        // A variant whose content composition must be refused records the refusal; the scene then only reports it
        Action<Exception>? refused = group == "maps" && variant == "remove-refused" ? e => s_removeRefusal = string.Join(" | ", Unwrap(e)) : null;
        using var scene = new FieldScene(game, binding, context, work, () => run.Configure(game.Config), refused);
        var cases = new List<object>();
        run.Verify(scene, cases);
        string report = Environment.GetEnvironmentVariable("EE_R38_FIELD_REPORT") ?? Path.Combine(work, $"field-{group}-{variant}.json");
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            status = "PASS", group, variant, cases, framesRun = scene.Frames, callbacks = scene.Callbacks,
            evidenceBoundary = "The prepared build 46 game's own functions on a private save, on real frames of its main loop (callbacks, "
                + "V-count and V-blank handlers) driven with keys; options selected through game.Config while mods load, before content freezes.",
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    // A private game session on the field: private save blocks and storage, a heap, graphics, sound and interrupt services, the
    // host feature-state store, and the main loop's frame (as SettingsSmokeNativeTests runs it).
    private sealed class FieldScene : IDisposable
    {
        public const ushort A = 0x1, B = 0x2, Select = 0x4, Start = 0x8, Right = 0x10, Left = 0x20, Up = 0x40, Down = 0x80;
        public readonly ExpansionGame Game;
        public readonly GuestContext Context;
        public long Frames;
        public readonly SortedSet<string> Callbacks = new(StringComparer.Ordinal);
        private readonly List<uint> _allocations = [];
        private readonly uint _callback1, _callback2, _vblank, _newKeys, _heldKeys, _repeatKeys;

        public FieldScene(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work, Action configure, Action<Exception>? freezeRefused = null)
        {
            Game = game;
            Context = context;
            var descriptor = game.Layout.Descriptor;
            uint main = Address("gMain");
            var mainLayout = game.Layout.Struct("Main");
            uint Member(string name) => main + (uint)mainLayout[name].Offset;
            (_callback1, _callback2, _vblank) = (Member("callback1"), Member("callback2"), Member("vblankCallback"));
            (_newKeys, _heldKeys, _repeatKeys) = (Member("newKeys"), Member("heldKeys"), Member("newAndRepeatedKeys"));

            // The host feature-state store (item seen bits, DexNav search levels, the NPC follower record)
            string directory = Directory.CreateDirectory(Path.Combine(work, "field-save-" + Guid.NewGuid().ToString("N"))).FullName;
            var save = NativeSaveGateway.Open(Path.Combine(directory, NativeSaveContainer.FileName), descriptor.Identity.GameId, descriptor.Identity.RomSha1,
                descriptor, owner => owner != "platform:native-section");
            // Every content kind installed, as the host does (map, species and item tables are read through them)
            var text = EmeraldExpansion.Sdk.Scripts.ScriptEncoding.For(game.Layout);
            var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor), text.EncodeText, _ => { });
            registry.InstallForSdk(save.Store);
            configure();
            if (freezeRefused is null) Relocations.Freeze();
            else
            {
                try { Relocations.Freeze(); }
                catch (Exception e) { freezeRefused(e); return; }
                throw new InvalidOperationException("Content composition was expected to be refused, and it composed.");
            }
            save.AttachFeatureState(binding);
            save.InstallHooks(binding);
            Trace("session ready");

            Memory.Write32(Address("gSaveBlock1Ptr"), Allocate(game.Layout.Struct("SaveBlock1").Size, "save1"));
            uint save2 = Allocate(game.Layout.Struct("SaveBlock2").Size, "save2");
            Memory.Write32(Address("gSaveBlock2Ptr"), save2);
            Memory.Write32(Address("gSaveBlock3Ptr"), Allocate(game.Layout.Struct("SaveBlock3").Size, "save3"));
            Memory.Write32(Address("gPokemonStoragePtr"), Allocate(game.Layout.Struct("PokemonStorage").Size, "storage"));
            uint playerName = save2 + (uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset;
            Memory.Write8(playerName, 0xBB); Memory.Write8(playerName + 1, 0xFF);
            Call("InitHeap", Allocate(0x80000, "heap"), 0x80000);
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
            Call("EnableVCountIntrAtLine150"); // as AgbMain: the V-count interrupt restarts the sound DMA each frame
            Call("ClearDma3Requests");
            Call("ScriptContext_Init");
            Call("FlagSet", Named("FLAG_SYS_POKEDEX_GET"));
            for (int badge = 1; badge <= 8; badge++) Call("FlagSet", Named($"FLAG_BADGE0{badge}_GET"));
            // An assertf names its failure before the crash screen
            game.Functions.Wrap("AssertfCrashScreen", (c, next) =>
            {
                var text = new StringBuilder();
                for (uint at = c.Argument(1); at != 0 && Memory.Read8(at) != 0 && text.Length < 120; at++) text.Append((char)Memory.Read8(at));
                throw new InvalidOperationException($"Guest assert '{text}' args {c.Argument(2)} {c.Argument(3)} from {game.Symbols.Function(c.Argument(0))} at frame {Frames}");
            });
        }

        // Progress on stderr, so a run that stops shows where
        public void Trace(string what) => Console.Error.WriteLine($"[field] frame {Frames}: {what} (callback2 {(Frames >= 0 ? Callback2Name : "")})");

        public uint Call(string name, params uint[] args) => Game.Functions.Call(Context, name, args).Value;
        public uint Address(string symbol) => Game.Symbols.Address(symbol);
        public uint Named(string name) => Game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        public uint Species(string name) => (uint)Game.Ids.Species[name];
        public uint Move(string name) => (uint)Game.Ids.Moves[name];
        public uint Item(string name) => (uint)Game.Ids.Items[name];
        public uint Offset(string structName, string member) => (uint)Game.Layout.Struct(structName)[member].Offset;
        // A measured struct member (an array element with index), read or written at its own width
        public uint Get(string structName, string member, uint at, int index = 0)
        {
            var field = Game.Layout.Struct(structName)[member];
            int size = field.Element?.Size ?? field.Size;
            uint address = at + (uint)field.Offset + (uint)(index * size);
            uint raw = size switch { 1 => Memory.Read8(address), 2 => Memory.Read16(address), _ => Memory.Read32(address) };
            return field.IsBitField ? (raw >> field.BitShift) & ((1u << field.BitCount) - 1) : raw;
        }

        public void Set(string structName, string member, uint at, uint value, int index = 0)
        {
            var field = Game.Layout.Struct(structName)[member];
            int size = field.Element?.Size ?? field.Size;
            uint address = at + (uint)field.Offset + (uint)(index * size);
            if (field.IsBitField)
            {
                uint mask = ((1u << field.BitCount) - 1) << field.BitShift;
                uint raw = size switch { 1 => Memory.Read8(address), 2 => Memory.Read16(address), _ => Memory.Read32(address) };
                value = (raw & ~mask) | ((value << field.BitShift) & mask);
            }
            switch (size)
            {
                case 1: Memory.Write8(address, checked((byte)value)); break;
                case 2: Memory.Write16(address, checked((ushort)value)); break;
                default: Memory.Write32(address, value); break;
            }
        }

        public uint SaveBlock1 => Memory.Read32(Address("gSaveBlock1Ptr"));
        public uint SaveBlock2 => Memory.Read32(Address("gSaveBlock2Ptr"));
        public uint SaveBlock3 => Memory.Read32(Address("gSaveBlock3Ptr"));
        public uint MonSize => (uint)Game.Layout.Struct("Pokemon").Size;
        public uint PartyMon(int slot) => Address("gParties") + Named("B_TRAINER_PLAYER") * Named("PARTY_SIZE") * MonSize + (uint)slot * MonSize;
        public uint OpponentMon(int slot) => Address("gParties") + Named("B_TRAINER_OPPONENT_A") * Named("PARTY_SIZE") * MonSize + (uint)slot * MonSize;
        public uint MonData(uint mon, string field) => Call("GetMonData2", mon, Named(field));
        public uint Callback2 => Memory.Read32(_callback2);
        public string Callback2Name => Game.Symbols.Function(Callback2);
        public bool OnCallback(string function) => (Callback2 & ~1u) == Address(function);
        public bool Idle() => OnCallback("CB2_Overworld") && Game.IsFieldIdle(Context) && Call("ArePlayerFieldControlsLocked") == 0;
        public bool TaskActive(string function) => Call("FindTaskIdByFunc", Address(function) | 1u) != 0xFF;
        public void Write16(uint address, uint value) => Memory.Write16(address, checked((ushort)value));

        public uint Allocate(int size, string label)
        {
            uint address = NativeMemory.Allocate(size, "field-" + label);
            _allocations.Add(address);
            return address;
        }

        public void Frame(ushort keys = 0)
        {
            // The main loop's order: keys, callback1, callback2, then WaitForVBlank: the runtime delivers the interrupts, so the
            // game's own V-count and V-blank handlers run with interrupts masked, once each, as on the hardware
            // (SettingsSmokeNativeTests: calling a handler from here instead lets the scheduler re-enter it)
            Memory.Write16(_newKeys, keys);
            Memory.Write16(_heldKeys, keys);
            Memory.Write16(_repeatKeys, keys);
            Call("Overworld_SendKeysToLinkIsRunning");
            string stage = "callback1";
            try
            {
                Invoke(Memory.Read32(_callback1), "field callback1");
                stage = "callback2";
                Invoke(Memory.Read32(_callback2), "field callback2");
                stage = "VBlankIntrWait";
                Call("VBlankIntrWait");
            }
            catch (Exception error) when (error is not TimeoutException)
            {
                throw new InvalidOperationException($"Frame {Frames} ({stage}; callback1 {Game.Symbols.Function(Memory.Read32(_callback1))}, callback2 {Callback2Name}, "
                    + $"VBlank {Game.Symbols.Function(Memory.Read32(_vblank))}) failed: {error.Message}", error);
            }
            if (Callback2Name is { Length: > 0 } name) Callbacks.Add(name);
            if (Frames % 1000 == 999) Trace("running");
            Frames++;
        }

        private void Invoke(uint address, string label)
        {
            if (address != 0) GuestCall.Invoke(Context, label, Recomp.LookupFunc(address), []);
        }

        public void Wait(int frames) { for (int i = 0; i < frames; i++) Frame(); }
        public void Press(ushort key, int after = 2) { Frame(key); Wait(after); }

        public int Until(Func<bool> done, string what, int limit = 1800)
        {
            for (int i = 0; ; i++)
            {
                if (done()) return i;
                if (i >= limit) throw new TimeoutException($"Did not reach {what} in {limit} frames (callback2 {Callback2Name}).");
                Frame();
            }
        }

        // Plays whatever the game shows until an idle overworld: A on alternate frames (text, menus, the first move in battle)
        public int PlayUntilIdle(string what, int limit = 6000)
        {
            for (int i = 0; ; i++)
            {
                if (Idle()) return i;
                if (i >= limit) throw new TimeoutException($"Did not return to the overworld after {what} (callback2 {Callback2Name}).");
                Frame(i % 2 == 0 ? A : (ushort)0);
            }
        }

        // WarpData.mapId, the 32-bit map identity, first in the player's location
        public uint MapId() => Memory.Read32(SaveBlock1 + Offset("SaveBlock1", "location"));

        public void Warp(string map, int x, int y, string? fieldCallback = null, bool waitIdle = true)
        {
            Trace($"warp to {map} ({x}, {y})");
            Call("SetWarpDestination", Game.Ids.Maps[map].Value, 0xFFFFFFFF, (uint)x, (uint)y);
            Call("WarpIntoMap");
            Call("ResetInitialPlayerAvatarState");
            Memory.Write32(Address("gFieldCallback"), fieldCallback is null ? 0 : Address(fieldCallback) | 1u);
            Call("SetMainCallback2", Address("CB2_LoadMap") | 1u);
            if (waitIdle) Until(Idle, "an idle overworld on " + map);
        }

        // A script in native memory, built from the measured SCR_OP_* bytecodes, then run from an idle overworld
        public sealed class Script
        {
            private readonly FieldScene _scene;
            public readonly List<byte> Bytes = [];
            public Script(FieldScene scene) => _scene = scene;
            public Script Op(string name) { Bytes.Add(checked((byte)_scene.Named("SCR_OP_" + name))); return this; }
            public Script Byte(uint value) { Bytes.Add(checked((byte)value)); return this; }
            public Script Half(uint value) { Bytes.AddRange(BitConverter.GetBytes(checked((ushort)value))); return this; }
            public Script Word(uint value) { Bytes.AddRange(BitConverter.GetBytes(value)); return this; }
        }

        public Script NewScript() => new(this);

        public void RunScript(Script script, string label)
        {
            uint address = Allocate(script.Bytes.Count, "script-" + label);
            for (int i = 0; i < script.Bytes.Count; i++) Memory.Write8(address + (uint)i, script.Bytes[i]);
            Trace("script " + label);
            Call("ScriptContext_SetupScript", address);
        }

        // Game text in native memory (the Emerald charmap; '|' is the paragraph prompt \p, '\n' a line break)
        public uint Text(string text)
        {
            var bytes = new List<byte>();
            foreach (char ch in text)
                bytes.Add(ch switch
                {
                    ' ' => 0x00, '\n' => 0xFE, '|' => 0xFA, '!' => 0xAB, '?' => 0xAC, '.' => 0xAD, '-' => 0xAE, ',' => 0xB8,
                    >= '0' and <= '9' => (byte)(0xA1 + ch - '0'), >= 'A' and <= 'Z' => (byte)(0xBB + ch - 'A'), >= 'a' and <= 'z' => (byte)(0xD5 + ch - 'a'),
                    _ => throw new ArgumentException("No charmap byte for " + ch),
                });
            bytes.Add(0xFF);
            uint address = Allocate(bytes.Count, "text");
            for (int i = 0; i < bytes.Count; i++) Memory.Write8(address + (uint)i, bytes[i]);
            return address;
        }

        // Game text read back (letters, digits and common punctuation; other bytes as '~')
        public static string Decode(uint address, int limit = 400)
        {
            var text = new StringBuilder();
            for (int i = 0; i < limit; i++)
            {
                byte b = Memory.Read8(address + (uint)i);
                if (b == 0xFF) break;
                if (b is 0xFC or 0xFD) { i++; text.Append('~'); continue; } // control code and its argument
                text.Append(b switch
                {
                    0x00 => ' ', 0xFE or 0xFA or 0xFB => '\n', 0xAB => '!', 0xAC => '?', 0xAD => '.', 0xAE => '-', 0xB8 => ',', 0xBA => '/', 0xF0 => ':', 0x1B => 'e',
                    >= 0xA1 and <= 0xAA => (char)('0' + b - 0xA1), >= 0xBB and <= 0xD4 => (char)('A' + b - 0xBB), >= 0xD5 and <= 0xEE => (char)('a' + b - 0xD5),
                    _ => '~',
                });
            }
            return text.ToString();
        }

        // A party Pokémon given the game's own way, with chosen moves in its first slots
        public void GiveMon(string species, uint level, params string[] moves)
        {
            Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", Species(species), level, 0));
            uint count = Call("CalculatePlayerPartyCount");
            for (int i = 0; i < moves.Length; i++) Call("SetMonMoveSlot", PartyMon((int)count - 1), Move(moves[i]), (uint)i);
        }

        public void ClearParty()
        {
            for (int i = 0; i < 6; i++) Call("ZeroMonData", PartyMon(i));
            Call("CalculatePlayerPartyCount");
        }

        public void Dispose()
        {
            foreach (uint address in _allocations) NativeMemory.Free(address);
        }
    }
}
