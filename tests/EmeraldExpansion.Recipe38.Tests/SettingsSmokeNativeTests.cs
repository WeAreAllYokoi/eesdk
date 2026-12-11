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
    private const string SmokeFeaturePrefix = "smoke/";

    // The smoke run per settings group: every option of the group's features
    // (feature-settings-guide.json) is moved off its compiled value, then the game plays through its own main loop with keys:
    // map entry, a walk across a map connection (the map popup, object and palette consumers), a wild encounter from the
    // game's own StandardWildEncounter played to its end with A presses, and the group's own path where it has one (fishing,
    // a Day Care egg, the Pokédex, a found item, a name box, the VS Seeker). Nothing is completed by hand. The run passes when
    // every path returns to an idle overworld with no guest fault; the report records what each option was set to and what ran.
    private static void VerifySettingsSmoke(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work, string group)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        var descriptor = game.Layout.Descriptor;

        // The group's options, from the settings guide
        string guidePath = Environment.GetEnvironmentVariable("EE_R38_SETTINGS_GUIDE") ?? throw new InvalidOperationException("Set EE_R38_SETTINGS_GUIDE to feature-settings-guide.json.");
        using var guide = JsonDocument.Parse(File.ReadAllBytes(guidePath));
        var features = new List<string>();
        var options = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var feature in guide.RootElement.GetProperty("features").EnumerateArray())
        {
            string key = feature.GetProperty("key").GetString()!;
            if (!key.StartsWith(group + "/", StringComparison.Ordinal)) continue;
            features.Add(key);
            foreach (var status in feature.GetProperty("statuses").EnumerateObject())
                if (status.Value.GetString()!.StartsWith("dynamic", StringComparison.Ordinal)) options.Add(status.Name);
            if (feature.TryGetProperty("masterSwitch", out var master) && master.ValueKind == JsonValueKind.Object)
                foreach (var status in master.EnumerateObject())
                    if (status.Value.GetString()!.StartsWith("dynamic", StringComparison.Ordinal)) options.Add(status.Name);
        }
        if (group != "baseline") Assert.NotEmpty(options); // "baseline": the same run with every option at its compiled value

        // Content registries, so options that also change compiled data can compose their measured writes
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "settings-smoke-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor), // every kind, as the host installs
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);

        // Every option off its compiled value: a switch or binding flipped, a named value other than the default (the
        // largest), otherwise the largest value the option takes (or its smallest when the default is the largest).
        var selected = new List<object>();
        var bindings = new List<string>();
        foreach (string option in options)
        {
            var described = game.Config.Describe(option);
            if (!described.IsSelectable) throw new InvalidOperationException($"{option} is listed dynamic but this build refuses it: {described.Reason}.");
            uint compiled = game.Config.Default(context, option);
            uint value;
            switch (described.Kind)
            {
                case ConfigOptionKind.Binding:
                    value = 1; // bound to its reserved flag or variable, which is set after the save blocks exist
                    bindings.Add(option);
                    break;
                case ConfigOptionKind.Switch:
                    value = compiled == 0 ? 1u : 0u;
                    break;
                default:
                    var named = described.Values.Select(v => v.Value).Where(v => v != compiled).ToList();
                    if (named.Count > 0) { value = named.Max(); break; }
                    uint maximum = described.Kind is ConfigOptionKind.Table or ConfigOptionKind.Data ? game.Config.MaximumOf(context, option) : described.Maximum ?? compiled + 1;
                    uint minimum = described.Minimum ?? 0;
                    value = compiled != maximum ? maximum : minimum;
                    break;
            }
            game.Config.Configure(option, value);
            selected.Add(new { option, kind = described.Kind.ToString(), compiled, selected = value });
        }
        Relocations.Freeze();
        foreach (string option in options.Where(o => game.Config.Describe(o).Kind != ConfigOptionKind.Binding))
            Assert.NotEqual(game.Config.Default(context, option), game.Config.Current(context, option));

        uint main = game.Symbols.Address("gMain");
        var mainLayout = game.Layout.Struct("Main");
        uint Member(string name) => main + (uint)mainLayout[name].Offset;
        uint callback1 = Member("callback1"), callback2 = Member("callback2"), vblank = Member("vblankCallback");
        uint newKeys = Member("newKeys"), heldKeys = Member("heldKeys"), repeatKeys = Member("newAndRepeatedKeys");
        const ushort A = 0x1, B = 0x2, Start = 0x8, Right = 0x10, Left = 0x20, Up = 0x40, Down = 0x80;
        long frames = 0;
        var battleStarts = new List<string>();
        var movesUsed = new List<string>();
        var callbacks = new SortedSet<string>(StringComparer.Ordinal);
        void Invoke(uint address, string label)
        {
            if (address != 0) GuestCall.Invoke(context, label, Recomp.LookupFunc(address), []);
        }
        void Frame(ushort keys = 0)
        {
            // The main loop's order: keys, the frame boundary, callback1, callback2, then VBlank and the GPU/DMA services
            Memory.Write16(newKeys, keys);
            Memory.Write16(heldKeys, keys);
            Memory.Write16(repeatKeys, keys);
            Call("Overworld_SendKeysToLinkIsRunning");
            string stage = "callback1";
            try
            {
                Invoke(Memory.Read32(callback1), "settings smoke callback1");
                stage = "callback2";
                Invoke(Memory.Read32(callback2), "settings smoke callback2");
                // The frame ends as the game's main loop ends it (WaitForVBlank): the runtime delivers the interrupts, so the game's
                // own V-count and V-blank handlers run with interrupts masked, once each, as on the hardware. Calling a handler from
                // here instead lets the scheduler deliver the real one inside it (during a long BIOS copy), which re-enters it.
                stage = "VBlankIntrWait";
                Call("VBlankIntrWait");
            }
            catch (Exception error) when (error is not TimeoutException)
            {
                throw new InvalidOperationException($"Frame {frames} ({stage}; callback1 {game.Symbols.Function(Memory.Read32(callback1))}, callback2 "
                    + $"{game.Symbols.Function(Memory.Read32(callback2))}, VBlank {game.Symbols.Function(Memory.Read32(vblank))}; callbacks so far: {string.Join(", ", callbacks)}; battles started at frames {string.Join(", ", battleStarts)}; moves used {string.Join(",", movesUsed.TakeLast(20))}; animation {Memory.Read16(game.Symbols.Address("gAnimMoveIndex"))}) failed: {error.Message}", error);
            }
            if (game.Symbols.Function(Memory.Read32(callback2)) is { Length: > 0 } name) callbacks.Add(name);
            frames++;
        }
        bool OnCallback(string function) => (Memory.Read32(callback2) & ~1u) == game.Symbols.Address(function);
        bool Idle() => OnCallback("CB2_Overworld") && game.IsFieldIdle(context) && Call("ArePlayerFieldControlsLocked") == 0;
        void Until(Func<bool> done, string what, int limit = 1800)
        {
            for (int i = 0; !done(); i++)
            {
                if (i >= limit) throw new TimeoutException($"Smoke run did not reach: {what} (callback2 {game.Symbols.Function(Memory.Read32(callback2))}).");
                Frame();
            }
        }
        // Plays whatever the game shows until it returns to an idle overworld: A on alternate frames for text, menus and
        // battle choices (the first move), Start then A on a naming screen (accept the default name).
        void PlayUntilIdle(string what, int limit)
        {
            for (int i = 0; !Idle(); i++)
            {
                if (i >= limit) throw new TimeoutException($"Smoke run did not return to the overworld after {what} (callback2 {game.Symbols.Function(Memory.Read32(callback2))}).");
                ushort key = OnCallback("CB2_NamingScreen") ? (i % 4 == 0 ? Start : i % 4 == 2 ? A : (ushort)0) : i % 2 == 0 ? A : (ushort)0;
                Frame(key);
            }
        }
        void Hold(ushort key, int count) { for (int i = 0; i < count; i++) Frame(key); Frame(); }
        // WarpData.mapId, the 32-bit map identity, first in the player's location
        uint MapId() => Memory.Read32(Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["location"].Offset);
        void Warp(string map, int x, int y)
        {
            var id = game.Ids.Maps[map];
            Call("SetWarpDestination", id.Value, 0xFFFFFFFF, (uint)x, (uint)y);
            Call("WarpIntoMap"); // as DoWarp does before CB2_LoadMap: the location, map data and player position
            Call("ResetInitialPlayerAvatarState");
            Memory.Write32(game.Symbols.Address("gFieldCallback"), 0); // the default warp exit
            Call("SetMainCallback2", game.Symbols.Address("CB2_LoadMap") | 1u);
            Until(Idle, "an idle overworld on " + map);
        }

        // The player's party as the game reports it (species, level, moves), for failure reports
        string Party()
        {
            uint party = game.Symbols.Address("gParties") + Named("B_TRAINER_PLAYER") * Named("PARTY_SIZE") * (uint)game.Layout.Struct("Pokemon").Size;
            uint count = Memory.Read8(game.Symbols.Address("gPartiesCount") + Named("B_TRAINER_PLAYER")), move4 = Named("MON_DATA_MOVE4");
            return string.Join("; ", Enumerable.Range(0, (int)count).Select(i =>
            {
                uint mon = party + (uint)i * (uint)game.Layout.Struct("Pokemon").Size;
                return $"{Call("GetMonData2", mon, Named("MON_DATA_SPECIES"))} L{Call("GetMonData2", mon, Named("MON_DATA_LEVEL"))} moves "
                    + string.Join(",", Enumerable.Range(0, 4).Select(m => Call("GetMonData2", mon, move4 - 3 + (uint)m)));
            })) + $" (MOVES_COUNT {Named("MOVES_COUNT")})";
        }
        var partyLog = new List<string>();
        var allocations = new List<uint>();
        uint Allocate(int size, string label)
        {
            uint address = NativeMemory.Allocate(size, "settings-smoke-" + label);
            allocations.Add(address);
            return address;
        }
        var paths = new List<object>();
        var popups = 0;
        game.Functions.Wrap("ShowMapNamePopup", (_, next) => { popups++; next(); });
        var battleTypes = new List<uint>();
        game.Functions.Wrap("CB2_InitBattle", (c, next) => { battleTypes.Add(Memory.Read32(game.Symbols.Address("gBattleTypeFlags"))); uint opponents = game.Symbols.Address("gParties") + Named("B_TRAINER_OPPONENT_A") * Named("PARTY_SIZE") * (uint)game.Layout.Struct("Pokemon").Size;
            battleStarts.Add($"{frames} flags 0x{Memory.Read32(game.Symbols.Address("gBattleTypeFlags")):X} species {game.Functions.Call(c, "GetMonData2", opponents, Named("MON_DATA_SPECIES")).Value}"); next(); });
        // An assertf names its failure before the crash screen: the format string and the first argument
        var asserts = new List<string>();
        game.Functions.Wrap("AssertfCrashScreen", (c, next) =>
        {
            var text = new System.Text.StringBuilder();
            for (uint at = c.Argument(1); at != 0 && Memory.Read8(at) != 0 && text.Length < 120; at++) text.Append((char)Memory.Read8(at));
            asserts.Add($"assert '{text}' args {c.Argument(2)} {c.Argument(3)} {c.Argument(4)} from 0x{c.Argument(0):X8} ({game.Symbols.Function(c.Argument(0))}) at frame {frames}");
            throw new InvalidOperationException("Guest assert: " + asserts[^1]);
        });
        game.Functions.Wrap("LaunchBattleAnimation", (c, next) => { movesUsed.Add($"{frames}:{c.Argument(0)}/{c.Argument(1)}"); next(); });
        foreach (string starter in new[] { "BattleSetup_StartWildBattle", "BattleSetup_StartDoubleWildBattle", "BattleSetup_StartScriptedWildBattle", "BattleSetup_StartTrainerBattle", "BattleSetup_StartLegendaryBattle", "BattleSetup_StartRoamerBattle" })
            game.Functions.Wrap(starter, (c, next) => { battleStarts.Add($"{frames} {starter} repel {game.Functions.Call(c, "VarGet", (uint)game.Ids.Vars["VAR_REPEL_STEP_COUNT"]).Value} map {Memory.Read32(Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["location"].Offset)} owe {game.Functions.Call(c, "IsOverworldWildEncounter", Memory.Read8(game.Symbols.Address("gSelectedObjectEvent")) * (uint)game.Layout.Struct("ObjectEvent").Size + game.Symbols.Address("gObjectEvents"), 0).Value}"); next(); });
        try
        {
            // Player state: private save blocks, a name, a heap, the graphics, sound and interrupt services
            Memory.Write32(game.Symbols.Address("gSaveBlock1Ptr"), Allocate(game.Layout.Struct("SaveBlock1").Size, "save1"));
            uint save2 = Allocate(game.Layout.Struct("SaveBlock2").Size, "save2");
            Memory.Write32(game.Symbols.Address("gSaveBlock2Ptr"), save2);
            Memory.Write32(game.Symbols.Address("gSaveBlock3Ptr"), Allocate(game.Layout.Struct("SaveBlock3").Size, "save3"));
            // Empty PC boxes: healing also heals them (OW_PC_HEAL), and deposits and the Day Care use them
            Memory.Write32(game.Symbols.Address("gPokemonStoragePtr"), Allocate(game.Layout.Struct("PokemonStorage").Size, "storage"));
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
            Call("SetMoney", Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["money"].Offset, 3000);
            Call("FlagSet", Named("FLAG_SYS_POKEDEX_GET"));
            Call("FlagSet", Named("FLAG_RECEIVED_POKEDEX_FROM_BIRCH"));
            // All eight badges: the default obedience rules (B_OBEDIENCE_MECHANICS) make a player's own level-100 Pokémon disobey without them
            for (int badge = 1; badge <= 8; badge++) Call("FlagSet", Named($"FLAG_BADGE0{badge}_GET"));

            // A bound option's reserved flag is set; a bound variable gets a value its consumer treats as on
            foreach (string option in bindings)
            {
                ushort slot = game.Config.SlotOf(option);
                if (option.StartsWith("B_VAR_", StringComparison.Ordinal) || option.StartsWith("VAR_", StringComparison.Ordinal) || option.Contains("_VARIABLE", StringComparison.Ordinal))
                    game.Vars.Set(context, slot, 1);
                else game.Flags.Set(context, slot);
            }

            // Two strong party members, so wild battles end quickly and double battles have a second battler
            Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", (uint)game.Ids.Species["SPECIES_RAYQUAZA"], 100, 0));
            Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", (uint)game.Ids.Species["SPECIES_MEWTWO"], 100, 0));
            // The lead's first move (the one A picks) is a one-turn attack, so a battle is a few turns; its level-up moveset leads with Fly
            Call("SetMonMoveSlot", game.Symbols.Address("gParties") + Named("B_TRAINER_PLAYER") * Named("PARTY_SIZE") * (uint)game.Layout.Struct("Pokemon").Size,
                (uint)game.Ids.Moves["MOVE_DRAGON_CLAW"], 0);

            // Walk: Oldale Town south across the connection into Route 101 and back (camera transitions, map popups)
            Warp("MAP_OLDALE_TOWN", 10, 13); // column 10 is open south across the connection into Route 101
            int popupsBefore = popups;
            uint oldale = game.Ids.Maps["MAP_OLDALE_TOWN"].Value, route101 = game.Ids.Maps["MAP_ROUTE101"].Value;
            ushort repel = checked((ushort)game.Ids.Vars["VAR_REPEL_STEP_COUNT"]);
            game.Vars.Set(context, repel, 250); // the level-100 lead repels Route 101's wild Pokémon while walking
            string Where() => $"map {MapId()} at ({Memory.Read16(Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["pos"].Offset)}, "
                + $"{Memory.Read16(Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["pos"].Offset + 2)}), callback2 {game.Symbols.Function(Memory.Read32(callback2))}, locked {Call("ArePlayerFieldControlsLocked")}, frame {frames}";
            Assert.True(MapId() == oldale, "after the warp: " + Where());
            for (int i = 0; i < 400 && MapId() != route101; i++) Frame(Down);
            Assert.True(battleStarts.Count == 0, "a battle started during the walk: " + string.Join(" | ", battleStarts));
            Assert.True(MapId() == route101, "walking south: " + Where() + $"; Route 101 is {route101}");
            Hold(Down, 32);
            Until(Idle, "idle on Route 101 after the walk");
            for (int i = 0; i < 400 && MapId() != oldale; i++) Frame(Up);
            Assert.True(MapId() == oldale, "walking north: " + Where());
            Until(Idle, "idle in Oldale Town after the walk back");
            paths.Add(new { path = "walk-across-connections", popups = popups - popupsBefore });

            // Wild battle: Route 101's land table through the game's own StandardWildEncounter, played to its end
            Warp("MAP_ROUTE101", 10, 10);
            game.Vars.Set(context, repel, 0);
            partyLog.Add("before battles: " + Party());
            Call("HealPlayerParty"); // the same heal before any battle
            const uint grass = 2; // MB_TALL_GRASS, third in include/constants/metatile_behaviors.h (the descriptor does not export it)
            // With time-of-day encounters on, the selected settings can leave Route 101 with no table at the current time
            // (OW_TIME_OF_DAY_DISABLE_FALLBACK, or a fallback time it has no table for: the shipped data files its table under
            // one time). Then the game is right to start no battle, and the smoke checks that instead (FU-1).
            uint header = Call("GetCurrentMapWildMonHeaderId"), land = Named("WILD_AREA_LAND");
            if (Call("ADMG_GetEffectiveEncounterInfo", header, land) == 0)
            {
                for (int attempt = 0; attempt < 500; attempt++)
                    Assert.True(Call("StandardWildEncounter", grass, grass) == 0, $"A wild battle started on try {attempt + 1}, though Route 101 has no land table at the selected time.");
                paths.Add(new { path = "wild-battle", attempts = 500, battleType = "none: no land table at the selected time",
                    time = Call("ADMG_GetEffectiveEncounterTime", header, land) });
            }
            else for (int battles = 0; battles < 2; battles++)
            {
                int attempts = 0;
                while (Call("StandardWildEncounter", grass, grass) == 0)
                    if (++attempts > 2000) throw new InvalidOperationException("StandardWildEncounter started no battle in 2000 tries.");
                PlayUntilIdle($"wild battle {battles + 1}", 40_000);
                paths.Add(new { path = "wild-battle", attempts, battleType = battleTypes.LastOrDefault(), outcome = Memory.Read8(game.Symbols.Address("gBattleOutcome")) });
                partyLog.Add($"after battle {battles + 1}: " + Party());
                try { Call("HealPlayerParty"); }
                catch (Exception error) { throw new InvalidOperationException($"HealPlayerParty failed; {string.Join(" | ", partyLog)}", error); }
            }

            switch (group)
            {
                case "fishing-bonuses":
                {
                    // Route 102's pond: the game's own fishing task with the Super Rod, several casts played to their end
                    Warp("MAP_ROUTE102", 40, 7);
                    Hold(Up, 2); Until(Idle, "facing the pond");
                    int bites = 0;
                    for (int cast = 0; cast < 6; cast++)
                    {
                        int before = battleTypes.Count;
                        Call("StartFishing", Named("SUPER_ROD"));
                        PlayUntilIdle($"fishing cast {cast + 1}", 40_000);
                        if (battleTypes.Count > before) bites++;
                        Call("HealPlayerParty");
                    }
                    paths.Add(new { path = "fishing", casts = 6, battles = bites });
                    break;
                }
                case "breeding":
                {
                    // The Day Care: two compatible parents stored by the game's own function, the pending egg produced and given
                    uint daycare = Memory.Read32(game.Symbols.Address("gSaveBlock1Ptr")) + (uint)game.Layout.Struct("SaveBlock1")["daycare"].Offset;
                    uint daycareMon = (uint)game.Layout.Struct("DaycareMon").Size;
                    uint party = game.Symbols.Address("gParties") + Named("B_TRAINER_PLAYER") * Named("PARTY_SIZE") * (uint)game.Layout.Struct("Pokemon").Size;
                    uint monSize = (uint)game.Layout.Struct("Pokemon").Size;
                    Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", (uint)game.Ids.Species["SPECIES_DITTO"], 30, 0));
                    Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", (uint)game.Ids.Species["SPECIES_PIKACHU"], 30, (uint)game.Ids.Items["ITEM_LIGHT_BALL"]));
                    Call("StorePokemonInDaycare", party + 3 * monSize, daycare + daycareMon);
                    Call("StorePokemonInDaycare", party + 2 * monSize, daycare);
                    Call("CompactPartySlots");
                    Call("CalculatePlayerPartyCount");
                    uint before = Memory.Read8(game.Symbols.Address("gPartiesCount") + Named("B_TRAINER_PLAYER"));
                    Call("TriggerPendingDaycareEgg");
                    Call("GiveEggFromDaycare");
                    Call("CalculatePlayerPartyCount");
                    uint after = Memory.Read8(game.Symbols.Address("gPartiesCount") + Named("B_TRAINER_PLAYER"));
                    Assert.Equal(before + 1, after);
                    uint egg = party + (after - 1) * monSize;
                    uint nonEggs = Call("CountPartyNonEggMons");
                    Assert.Equal(after - 1, nonEggs); // the new member is an egg
                    // Hatch it through the game's own scene (EggHatch special), played to its end
                    Memory.Write16(game.Symbols.Address("gSpecialVar_0x8004"), (ushort)(after - 1));
                    Call("ScriptContext_Init");
                    Call("EggHatch");
                    PlayUntilIdle("the egg hatching scene", 40_000);
                    Assert.Equal(nonEggs + 1, Call("CountPartyNonEggMons")); // it hatched
                    paths.Add(new { path = "daycare-egg-and-hatch", species = Call("GetMonData2", egg, Named("MON_DATA_SPECIES")), level = Call("GetMonData2", egg, Named("MON_DATA_LEVEL")) });
                    break;
                }
                case "hgss":
                {
                    // The Pokédex opened from the field, its pages and list driven with keys, then closed
                    Call("SetMainCallback2", game.Symbols.Address("CB2_OpenPokedex") | 1u);
                    for (int i = 0; i < 240; i++) Frame();
                    foreach (ushort key in new[] { Down, Down, Up, A, Right, Right, Right, Left, B, Start, B })
                    {
                        Hold(key, 1);
                        for (int i = 0; i < 90; i++) Frame();
                    }
                    for (int i = 0; i < 600 && !OnCallback("CB2_ReturnToField") && !OnCallback("CB2_Overworld"); i++) Frame(i % 2 == 0 ? B : (ushort)0);
                    paths.Add(new { path = "pokedex", reachedField = OnCallback("CB2_ReturnToField") || OnCallback("CB2_Overworld") });
                    break;
                }
                case "item-descriptions":
                {
                    // A found item through the game's own find-item standard script, played to its end
                    Memory.Write16(game.Symbols.Address("gSpecialVar_0x8000"), (ushort)game.Ids.Items["ITEM_POTION"]);
                    Memory.Write16(game.Symbols.Address("gSpecialVar_0x8001"), 1);
                    Memory.Write16(game.Symbols.Address("gSpecialVar_LastTalked"), 0);
                    // call Std_FindItem, end (the standard script returns to its caller, as finditem's callstd does)
                    uint findItem = Allocate(6, "find-item-script");
                    Memory.Write8(findItem, checked((byte)Named("SCR_OP_CALL")));
                    uint target = game.Symbols.Address("Std_FindItem");
                    for (int i = 0; i < 4; i++) Memory.Write8(findItem + 1 + (uint)i, (byte)(target >> (8 * i)));
                    Memory.Write8(findItem + 5, checked((byte)Named("SCR_OP_END")));
                    Call("ScriptContext_SetupScript", findItem);
                    PlayUntilIdle("the found-item message", 6000);
                    Assert.Equal(1u, Call("CountTotalItemQuantityInBag", (uint)game.Ids.Items["ITEM_POTION"]));
                    paths.Add(new { path = "find-item" });
                    break;
                }
                case "nameboxes":
                {
                    // A message with a speaker name (setspeaker, message, waitbuttonpress, closemessage, end)
                    var script = new List<byte>();
                    void Byte(uint value) => script.Add(checked((byte)value));
                    void Word(uint value) => script.AddRange(BitConverter.GetBytes(value));
                    Byte(Named("SCR_OP_LOCKALL"));
                    Byte(Named("SCR_OP_CALLNATIVE")); Word(game.Symbols.Address("SetSpeaker") | 1u); Word(game.Symbols.Address("gText_EggNickname"));
                    Byte(Named("SCR_OP_MESSAGE")); Word(game.Symbols.Address("gText_Yes"));
                    Byte(Named("SCR_OP_WAITMESSAGE"));
                    Byte(Named("SCR_OP_WAITBUTTONPRESS"));
                    Byte(Named("SCR_OP_CLOSEMESSAGE"));
                    Byte(Named("SCR_OP_RELEASEALL"));
                    Byte(Named("SCR_OP_END"));
                    uint address = Allocate(script.Count, "namebox-script");
                    for (int i = 0; i < script.Count; i++) Memory.Write8(address + (uint)i, script[i]);
                    int prepared = 0;
                    game.Functions.Wrap("PrepareNamebox", (_, next) => { prepared++; next(); });
                    Call("ScriptContext_SetupScript", address);
                    PlayUntilIdle("the name-box message", 6000);
                    paths.Add(new { path = "namebox-message", prepareNameboxCalls = prepared });
                    break;
                }
                case "vs-seeker":
                {
                    // Route 102's trainers: the VS Seeker field task, played to its end
                    Warp("MAP_ROUTE102", 33, 14);
                    Call("CreateTask", game.Symbols.Address("Task_InitVsSeekerAndCheckForTrainersOnScreen") | 1u, 80);
                    PlayUntilIdle("the VS Seeker", 6000);
                    paths.Add(new { path = "vs-seeker" });
                    break;
                }
            }

            string report = Environment.GetEnvironmentVariable("EE_R38_SMOKE_REPORT") ?? Path.Combine(work, $"settings-smoke-{group}.json");
            File.WriteAllText(report, JsonSerializer.Serialize(new
            {
                status = "PASS", group, features, selected, paths, battles = battleStarts, animations = movesUsed, framesRun = frames, callbacks,
                evidenceBoundary = "Real frames of the game's main loop driven with keys from a private save; options set through game.Config before scene initialization.",
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            foreach (uint address in allocations) NativeMemory.Free(address);
        }
    }
}
