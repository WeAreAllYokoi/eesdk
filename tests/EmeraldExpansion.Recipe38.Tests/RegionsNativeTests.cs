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
    // The regional banks saved with every save slot, Kanto rematches resumed on continue, the FRLG
    // services chosen by the loaded map, region queries and Kanto's one-time initialization. Each test runs the game's own
    // functions on a private save with the native save hooks installed, as the host installs them.
    private const int MapOffset = 7;               // MAP_OFFSET, include/fieldmap.h
    private const uint Impassable = 0x0C00;        // MAPGRID_IMPASSABLE, include/global.fieldmap.h
    private const uint SaveNormal = 0;             // SAVE_NORMAL, include/save.h
    private const uint SaveStatusOk = 1;           // SAVE_STATUS_OK

    private sealed class RegionFixture(ExpansionGame game, GuestContext context, FrameHarness h, NativeSaveGateway save)
    {
        public FrameHarness H { get; } = h;
        public NativeSaveGateway Save { get; } = save;
        public uint KantoFlags => H.Address("gADMG_KantoFlags");
        public uint KantoVars => H.Address("gADMG_KantoVars");
        public uint Union => H.Address("gADMG_UnionVisibility");
        public uint Readiness => H.Address("gADMG_KantoNpcReadiness");
        public uint Counter => H.Address("gADMG_KantoVsSeekerCounter");
        public uint Context => H.Address("gADMG_RegionalContext");
        public uint Flag(string name) => H.Named(name);
        public uint FlagGet(uint id) => H.Call("FlagGet", id);
        public uint VarGet(uint id) => H.Call("VarGet", id);
        public MapId Map(string name) => game.Ids.Maps[name];

        public byte[] Bank(uint address, int size) => [.. Enumerable.Range(0, size).Select(i => Memory.Read8(address + (uint)i))];
        public bool AllZero(uint address, int size) => Bank(address, size).All(b => b == 0);
        public void Zero(uint address, int size) { for (int i = 0; i < size; i++) Memory.Write8(address + (uint)i, 0); }

        // SaveBlock1's flags and vars, to show what a regional operation leaves alone
        public byte[] SaveBlock1State()
        {
            var flags = game.Layout.Struct("SaveBlock1")["flags"];
            var vars = game.Layout.Struct("SaveBlock1")["vars"];
            return [.. Bank(H.Save1 + (uint)flags.Offset, flags.Size), .. Bank(H.Save1 + (uint)vars.Offset, vars.Size)];
        }

        public uint SavedMusic
        {
            get => Memory.Read16(H.Save1Field("savedMusic"));
            set => Memory.Write16(H.Save1Field("savedMusic"), (ushort)value);
        }

        public uint AvatarFlags
        {
            get => Memory.Read8(H.Address("gPlayerAvatar") + (uint)game.Layout.Struct("PlayerAvatar")["flags"].Offset);
            set => Memory.Write8(H.Address("gPlayerAvatar") + (uint)game.Layout.Struct("PlayerAvatar")["flags"].Offset, (byte)value);
        }

        public uint Metatile(int x, int y) => H.Call("MapGridGetMetatileIdAt", (uint)(x + MapOffset), (uint)(y + MapOffset));
        public uint Behavior(int x, int y) => H.Call("MapGridGetMetatileBehaviorAt", (uint)(x + MapOffset), (uint)(y + MapOffset));
        public (int X, int Y) Player => ((short)Memory.Read16(H.Save1Field("pos")), (short)Memory.Read16(H.Save1Field("pos") + 2));

        /// <summary>The first map position (inside a 24x16 room) whose metatile satisfies <paramref name="match"/>.</summary>
        public (int X, int Y)? Find(Func<int, int, bool> match)
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 24; x++)
                    if (match(x, y)) return (x, y);
            return null;
        }

        /// <summary>The player below (x, y), facing it: a warp there, then Up, which only turns the player toward the blocked tile.</summary>
        public void StandBelow(string map, int x, int y)
        {
            H.Warp(map, x, y + 1);
            for (int i = 0; i < 8; i++) H.Frame(FrameHarness.Up);
            H.Until(H.Idle, "an idle player after turning");
            Assert.Equal((x, y + 1), Player);
        }
    }

    private static RegionFixture StartRegions(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output, string label)
    {
        var descriptor = game.Layout.Descriptor;
        Assert.Contains(descriptor.Durable, region => region.Section == "ADMG_SAVE_SECTION_REGIONAL_FLAGS");
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(output, label + "-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        h.StartPrivateGame();
        return new RegionFixture(game, context, h, save);
    }

    // regions/hoenn-and-kanto-content: the region of every map; a Kanto map loads with its FRLG layout and its own
    // on-transition script writes Kanto's bank; the regional banks go into the save with the game's own save and come back with
    // its own load; a new game clears them; Kanto's rematch record resumes on continue when it matches the map, else starts over.
    private static object VerifyRegionalContent(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var r = StartRegions(game, binding, context, output, "regions-content");
        var h = r.H;
        try
        {
            var regions = game.Regions;
            var kantoMaps = regions.MapsIn(context, Region.Kanto);
            var hoennMaps = regions.MapsIn(context, Region.Hoenn);
            Assert.Contains(r.Map("MAP_PALLET_TOWN"), kantoMaps);
            Assert.Contains(r.Map("MAP_VIRIDIAN_CITY_POKEMON_CENTER_1F"), kantoMaps);
            Assert.Contains(r.Map("MAP_LITTLEROOT_TOWN"), hoennMaps);
            Assert.DoesNotContain(r.Map("MAP_LITTLEROOT_TOWN"), kantoMaps);
            Assert.Equal(Region.None, regions.RegionOf(context, new MapId(0xFFFF_FF00)));

            uint worldMapPallet = r.Flag("ADMG_KANTO_FLAG_WORLD_MAP_PALLET_TOWN");
            Assert.Equal(0u, r.FlagGet(worldMapPallet));
            h.Warp("MAP_ROUTE101", 10, 10);
            Assert.Equal(Region.Hoenn, regions.Current(context));
            Assert.False(regions.IsFrlgContent(context));
            // In front of the player's house (its door warp is at (6, 7), data/maps/PalletTown_Frlg/map.json)
            h.Warp("MAP_PALLET_TOWN", 6, 8);
            Assert.Equal(Region.Kanto, regions.Current(context));
            Assert.True(regions.IsFrlgContent(context));
            // PalletTown_OnTransition: setworldmapflag FLAG_WORLD_MAP_PALLET_TOWN, rewritten into Kanto's bank
            Assert.Equal(1u, r.FlagGet(worldMapPallet));
            int objects = game.ObjectEvents.Active.Count(o => !o.IsPlayer);
            Assert.True(objects > 0, "Pallet Town's object events did not load");

            // The banks as a player would leave them, then the game's own save
            uint hideOak = r.Flag("ADMG_KANTO_FLAG_HIDE_OAK_IN_HIS_LAB");
            uint massage = r.Flag("ADMG_KANTO_VAR_MASSAGE_COOLDOWN_STEP_COUNTER");
            h.Call("FlagSet", hideOak); // FlagSet always returns 0 (src/event_data.c)
            Assert.Equal(1u, r.FlagGet(hideOak));
            Assert.NotEqual(0u, h.Call("VarSet", massage, 0xBEEF));
            Memory.Write8(r.Union + 1, 0x5A);
            Memory.Write8(r.Readiness + 3, 2);
            Memory.Write16(r.Counter, 0x0A05);
            Memory.Write32(r.Context, 1u << (int)Region.Kanto);
            var flagsBefore = r.Bank(r.KantoFlags, 288);
            var varsBefore = r.Bank(r.KantoVars, 224 * 4);
            Assert.Equal(SaveStatusOk, h.Call("TrySavingData", SaveNormal));
            string[] sections = ["game/regional-flags", "game/regional-union-flags", "game/regional-vars", "game/regional-rematch", "game/regional-vs-seeker", "game/regional-context"];
            foreach (string section in sections)
                Assert.NotNull(r.Save.Store.Read(section));

            r.Zero(r.KantoFlags, 288); r.Zero(r.KantoVars, 224 * 4); r.Zero(r.Union, 2); r.Zero(r.Readiness, 100); r.Zero(r.Counter, 2); r.Zero(r.Context, 4);
            Assert.Equal(0u, r.FlagGet(hideOak));
            Assert.Equal(SaveStatusOk, h.Call("LoadGameSave", SaveNormal));
            Assert.Equal(flagsBefore, r.Bank(r.KantoFlags, 288));
            Assert.Equal(varsBefore, r.Bank(r.KantoVars, 224 * 4));
            Assert.Equal(1u, r.FlagGet(hideOak));
            Assert.Equal(0xBEEFu, r.VarGet(massage) & 0xFFFF);
            Assert.Equal(0x5A, Memory.Read8(r.Union + 1));
            Assert.Equal(2, Memory.Read8(r.Readiness + 3));
            Assert.Equal(0x0A05, Memory.Read16(r.Counter));
            Assert.True(regions.IsInitialized(context, Region.Kanto));

            // Continue (CB2_ContinueSavedGame's ADMG_PrepareNativeRematchContinue): readiness for NPC 3, which is no rematch NPC of
            // Pallet Town, does not match the map's declarations, so the record starts over instead of staying refused
            h.Call("ADMG_PrepareNativeRematchContinue");
            Assert.Equal(0u, h.Call("ADMG_IsNativeRematchRestorePending"));
            Assert.True(r.AllZero(r.Readiness, 100));
            Assert.Equal(0, Memory.Read16(r.Counter));
            // A record with no NPC ready (a charge in progress) matches any map: it resumes, bound to the saved map
            Memory.Write16(r.Counter, 0x0007);
            Assert.Equal(SaveStatusOk, h.Call("TrySavingData", SaveNormal));
            Memory.Write16(r.Counter, 0);
            Assert.Equal(SaveStatusOk, h.Call("LoadGameSave", SaveNormal));
            h.Call("ADMG_PrepareNativeRematchContinue");
            Assert.Equal(1u, h.Call("ADMG_HasNativeRematchContext"));
            Assert.Equal(0x0007, Memory.Read16(r.Counter));

            // A new game (InitEventData, as NewGameInitData calls it) clears every regional bank
            h.Call("InitEventData");
            Assert.True(r.AllZero(r.KantoFlags, 288) && r.AllZero(r.KantoVars, 224 * 4) && r.AllZero(r.Union, 2) && r.AllZero(r.Readiness, 100)
                && r.AllZero(r.Counter, 2) && r.AllZero(r.Context, 4));
            Assert.False(regions.IsInitialized(context, Region.Kanto));
            return new
            {
                kantoMaps = kantoMaps.Count, hoennMaps = hoennMaps.Count, palletObjects = objects, savedSections = sections,
                restored = new[] { "Kanto flags (288 bytes)", "Kanto vars (224 words)", "Union Room visibility", "rematch readiness", "VS Seeker counter", "initialized regions" },
                rematchContinue = new[] { "unmatched readiness starts over (not left refused)", "a charge in progress resumes on the saved map" },
                limits = new[] { "Kanto wild encounters are not retained (FRLG-build headers, src/data/wild_encounters.h)", "no Kanto map is reachable by a warp of the Emerald story; a mod warps there" },
            };
        }
        finally { h.FreeAll(); }
    }

    // regions/region-specific-scripts-and-services: on a Kanto map the FRLG arm runs, on a Hoenn map the Emerald arm, through
    // the game's own entry points: the PC's screen (DoPCTurnOffEffect, after the player-in-front-of-PC check), the TV the player
    // reads with A (the interaction script the field input starts), the surfing music (Overworld_PlaySpecialMapMusic) and the
    // cycling music (ForcePlayerOntoBike).
    private static object VerifyRegionalServices(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var r = StartRegions(game, binding, context, output, "regions-services");
        var h = r.H;
        var started = new List<uint>();
        game.Functions.Wrap("ScriptContext_SetupScript", (c, next) => { started.Add(c.Argument(0)); next(); });
        try
        {
            uint pcLocationOther = h.Named("PC_LOCATION_OTHER");
            object Pc(string map, string offName, string onName)
            {
                h.Warp(map, 7, 6);
                uint off = h.Named(offName), on = h.Named(onName);
                var pc = r.Find((x, y) => r.Metatile(x, y) == off) ?? throw new InvalidOperationException($"{map} has no {offName}");
                r.StandBelow(map, pc.X, pc.Y);
                Memory.Write16(h.Address("gSpecialVar_0x8004"), (ushort)pcLocationOther);
                h.Call("MapGridSetMetatileIdAt", (uint)(pc.X + MapOffset), (uint)(pc.Y + MapOffset), on | Impassable);
                h.Call("DoPCTurnOffEffect");
                uint after = r.Metatile(pc.X, pc.Y);
                Assert.Equal(off, after);
                return new { map, pc = new[] { pc.X, pc.Y }, turnedOff = after };
            }
            var kantoPc = Pc("MAP_VIRIDIAN_CITY_POKEMON_CENTER_1F", "METATILE_BuildingFrlg_PCOff", "METATILE_BuildingFrlg_PCOn");
            var hoennPc = Pc("MAP_OLDALE_TOWN_POKEMON_CENTER_1F", "METATILE_Building_PC_Off", "METATILE_Building_PC_On");

            uint television = h.Named("MB_TELEVISION");
            object Tv(IEnumerable<string> maps, string expected)
            {
                foreach (string map in maps)
                {
                    h.Warp(map, 4, 4);
                    if (r.Find((x, y) => r.Behavior(x, y) == television) is not { } tv) continue;
                    r.StandBelow(map, tv.X, tv.Y);
                    started.Clear();
                    for (int i = 0; i < 4 && started.Count == 0; i++) h.Frame(i == 0 ? FrameHarness.A : (ushort)0);
                    Assert.Equal(h.Address(expected), Assert.Single(started));
                    h.PlayUntilIdle("the TV's message", 1200);
                    return new { map, tv = new[] { tv.X, tv.Y }, script = expected };
                }
                throw new InvalidOperationException("None of the maps has a TV: " + string.Join(", ", maps));
            }
            // Not the player's house: its TV has a script of its own (PalletTown_PlayersHouse_1F_EventScript_TV), which wins over the tile
            var kantoTv = Tv(["MAP_PALLET_TOWN_RIVALS_HOUSE"], "EventScript_PlayerFacingTVScreen");
            var hoennTv = Tv(["MAP_OLDALE_TOWN_HOUSE1", "MAP_OLDALE_TOWN_HOUSE2", "MAP_PETALBURG_CITY_HOUSE1", "MAP_PETALBURG_CITY_HOUSE2",
                "MAP_RUSTBORO_CITY_HOUSE1", "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F"], "EventScript_TV");

            uint surfing = 1u << 3; // PLAYER_AVATAR_FLAG_SURFING, include/global.fieldmap.h
            object Music(string map, int x, int y, string surf, string cycling)
            {
                h.Warp(map, x, y);
                uint onFoot = r.AvatarFlags;
                r.SavedMusic = 0;
                r.AvatarFlags = onFoot | surfing;
                h.Call("Overworld_PlaySpecialMapMusic");
                uint surfMusic = h.Call("GetCurrentMapMusic");
                r.AvatarFlags = onFoot;
                Assert.Equal(h.Named(surf), surfMusic);
                h.Call("ForcePlayerOntoBike");
                uint bikeMusic = r.SavedMusic;
                Assert.Equal(h.Named(cycling), bikeMusic);
                r.SavedMusic = 0;
                h.Call("ClearPlayerAvatarInfo");
                return new { map, surfing = surf, cycling };
            }
            var kantoMusic = Music("MAP_PALLET_TOWN", 6, 8, "MUS_RG_SURF", "MUS_RG_CYCLING");
            var hoennMusic = Music("MAP_ROUTE101", 10, 10, "MUS_SURF", "MUS_CYCLING");
            return new
            {
                pc = new[] { kantoPc, hoennPc }, tv = new[] { kantoTv, hoennTv }, music = new[] { kantoMusic, hoennMusic },
                unchangedSites = new[]
                {
                    "new game (src/new_game.c, src/overworld.c CB2_NewGame): Emerald's, never both",
                    "bike kinds (src/field_player_avatar.c): Emerald's two bikes stay two",
                    "field move badges (src/field_move.c): one badge set for both regions",
                    "Hall of Fame record, Pokémon Center monitor sprites, Safari window, rival graphics (src/field_effect.c, src/start_menu.c, src/field_player_avatar.c)",
                    "Cable Club attendants (data/event_scripts.s #if IS_FRLG)",
                },
            };
        }
        finally { h.FreeAll(); }
    }

    // regions/safe-regional-context: the game's new game runs Emerald's reset only and leaves Kanto's banks clear; Kanto's content
    // is initialized once, on its own, by its FRLG reset (now in Kanto's bank), changing no Emerald flag or var; the second time,
    // a new game in progress and a region without retained content are refused; the initialization is saved and a new game clears it.
    private static object VerifyRegionalContext(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var r = StartRegions(game, binding, context, output, "regions-context");
        var h = r.H;
        var scripts = new List<uint>();
        game.Functions.Wrap("RunScriptImmediately", (c, next) => { scripts.Add(c.Argument(0)); next(); });
        try
        {
            var regions = game.Regions;
            uint emeraldReset = h.Address("EventScript_ResetAllMapFlags"), kantoReset = h.Address("EventScript_ResetAllMapFlagsFrlg");
            uint hideOak = r.Flag("ADMG_KANTO_FLAG_HIDE_OAK_IN_HIS_LAB");
            uint massage = r.Flag("ADMG_KANTO_VAR_MASSAGE_COOLDOWN_STEP_COUNTER");
            uint contestBall = r.Flag("FLAG_HIDE_CONTEST_POKE_BALL"); // the Emerald reset's first setflag (data/scripts/new_game.inc)

            // Left over from a previous game: the new game must clear it
            h.Call("FlagSet", hideOak); // FlagSet always returns 0 (src/event_data.c)
            Assert.Equal(1u, r.FlagGet(hideOak));
            Memory.Write32(r.Context, 1u << (int)Region.Kanto);
            h.Call("NewGameInitData");
            Assert.Equal([emeraldReset], scripts);
            Assert.Equal(1u, r.FlagGet(contestBall));
            Assert.True(r.AllZero(r.KantoFlags, 288) && r.AllZero(r.KantoVars, 224 * 4) && r.AllZero(r.Context, 4));
            Assert.Equal(0u, r.FlagGet(hideOak));

            // Refused: a region with no retained reset, and Kanto while a new game is being set up
            Assert.Equal(RegionInitResult.Refused, regions.Initialize(context, Region.Hoenn));
            uint callback2 = game.Layout.Access("Main", "callback2").AddressIn(h.Address("gMain"));
            uint current = Memory.Read32(callback2);
            Memory.Write32(callback2, h.Address("CB2_NewGame") | 1u);
            Assert.Equal(RegionInitResult.Refused, regions.Initialize(context, Region.Kanto));
            Memory.Write32(callback2, current);
            Assert.Equal([emeraldReset], scripts);

            var emeraldState = r.SaveBlock1State();
            Assert.Equal(RegionInitResult.Initialized, regions.Initialize(context, Region.Kanto));
            Assert.Equal([emeraldReset, kantoReset], scripts);
            Assert.Equal(1u, r.FlagGet(hideOak));
            Assert.Equal(500u, r.VarGet(massage));
            Assert.Equal(emeraldState, r.SaveBlock1State()); // no Emerald flag or var changed
            int kantoFlagsSet = r.Bank(r.KantoFlags, 288).Sum(b => System.Numerics.BitOperations.PopCount(b));
            Assert.True(regions.IsInitialized(context, Region.Kanto));

            var kantoState = r.Bank(r.KantoFlags, 288);
            h.Call("FlagClear", hideOak); // a player's progress after the initialization (FlagClear also returns 0)
            Assert.Equal(RegionInitResult.AlreadyInitialized, regions.Initialize(context, Region.Kanto));
            Assert.Equal([emeraldReset, kantoReset], scripts);
            Assert.Equal(0u, r.FlagGet(hideOak));    // kept, not reset again

            // Saved with the slot
            Assert.Equal(SaveStatusOk, h.Call("TrySavingData", SaveNormal));
            r.Zero(r.Context, 4);
            Assert.False(regions.IsInitialized(context, Region.Kanto));
            Assert.Equal(SaveStatusOk, h.Call("LoadGameSave", SaveNormal));
            Assert.True(regions.IsInitialized(context, Region.Kanto));
            Assert.Equal(RegionInitResult.AlreadyInitialized, regions.Initialize(context, Region.Kanto));

            // Another new game: Emerald's reset again, Kanto's not, and Kanto's initialization is gone
            scripts.Clear();
            h.Call("NewGameInitData");
            Assert.Equal([emeraldReset], scripts);
            Assert.False(regions.IsInitialized(context, Region.Kanto));
            Assert.True(r.AllZero(r.KantoFlags, 288));
            return new
            {
                newGameScripts = new[] { "EventScript_ResetAllMapFlags" }, kantoFlagsSetByInitialization = kantoFlagsSet, kantoState.Length,
                refused = new[] { "Region.Hoenn (no retained reset of its own)", "Kanto while CB2_NewGame is the main callback" },
                emeraldFlagsAndVarsUnchanged = true, savedAndRestored = true,
            };
        }
        finally { h.FreeAll(); }
    }
}
