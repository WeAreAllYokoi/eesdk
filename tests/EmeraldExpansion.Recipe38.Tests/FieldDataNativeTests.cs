using AGBModern;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // A wild battle from Route 101's land table through the game's own StandardWildEncounter, played to its end with A
    // (the level-100 lead's first move); returns the opponent's species
    private static uint PlayWildBattle(FieldScene scene, string what)
    {
        uint opponent = 0;
        const uint grass = 2; // MB_TALL_GRASS (include/constants/metatile_behaviors.h)
        int attempts = 0;
        while (scene.Call("StandardWildEncounter", grass, grass) == 0)
            if (++attempts > 2000) throw new InvalidOperationException("StandardWildEncounter started no battle in 2000 tries.");
        scene.Trace($"{what}: battle after {attempts} tries");
        opponent = scene.MonData(scene.OpponentMon(0), "MON_DATA_SPECIES");
        scene.PlayUntilIdle(what, 40_000);
        scene.Call("HealPlayerParty");
        return opponent;
    }

    private static void GiveStrongLead(FieldScene scene)
    {
        scene.GiveMon("SPECIES_RAYQUAZA", 100, "MOVE_DRAGON_CLAW", "MOVE_FLY");
        scene.Game.Vars.Set(scene.Context, checked((ushort)scene.Game.Ids.Vars["VAR_REPEL_STEP_COUNT"]), 0);
    }

    // object-palettes/event-ids-beyond-255: object graphics IDs are 16 bits wide (include/constants/event_objects.h: "expanded from
    // 255 to 65535"); GetObjectEventGraphicsInfo, spawning, changing graphics and the dynamic VAR_OBJ_GFX_ID_* route keep all of them
    private static void VerifyObjectGraphicsIds(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        // Base IDs from the enum (event_objects.h, line order from OBJ_EVENT_GFX_BRENDAN_NORMAL = 0): NINJA_BOY 5, PROF_OAK 293,
        // BLUE 294, BREAKABLE_ROCK_FRLG 387, NUM_OBJ_EVENT_GFX 388; checked against the pointer table by symbol below
        const uint ninjaBoy = 5, profOak = 293, blue = 294, last = 387, count = 388, varBase = count + 1;
        uint Info(uint id) => scene.Call("GetObjectEventGraphicsInfo", id);
        uint oakInfo = scene.Address("gObjectEventGraphicsInfo_ProfOak"), blueInfo = scene.Address("gObjectEventGraphicsInfo_Blue"), ninjaInfo = scene.Address("gObjectEventGraphicsInfo_NinjaBoy");
        Assert.Equal(ninjaInfo, Info(ninjaBoy));
        Assert.Equal(oakInfo, Info(profOak));
        Assert.Equal(blueInfo, Info(blue));
        Assert.NotEqual(oakInfo, Info(profOak & 0xFF)); // not truncated to a byte (37)
        Assert.NotEqual(ninjaInfo, Info(last));
        Assert.Equal(ninjaInfo, Info(count)); // past the table: the Ninja Boy fallback
        // Dynamic graphics: OBJ_EVENT_GFX_VAR_0 reads VAR_OBJ_GFX_ID_0, a 16-bit variable holding a wide ID
        ushort gfxVar = checked((ushort)scene.Named("VAR_OBJ_GFX_ID_0"));
        game.Vars.Set(scene.Context, gfxVar, (ushort)profOak);
        Assert.Equal(oakInfo, Info(varBase));
        // Pokémon objects: OBJ_EVENT_MON | species (16384 and up)
        uint monGfx = scene.Named("OBJ_EVENT_MON") | scene.Species("SPECIES_BULBASAUR");
        uint monInfo = Info(monGfx);
        Assert.NotEqual(ninjaInfo, monInfo);

        // Spawned on a loaded map with a wide ID, then changed to another wide ID
        scene.Warp("MAP_ROUTE101", 10, 10);
        var objectEvent = game.Layout.Struct("ObjectEvent");
        var spriteLayout = game.Layout.Struct("Sprite");
        uint objects = scene.Address("gObjectEvents"), sprites = scene.Address("gSprites");
        const uint mapOffset = 7; // MAP_OFFSET: the spawn takes offset coordinates
        uint id = scene.Call("SpawnSpecialObjectEventParameterized", profOak, scene.Named("MOVEMENT_TYPE_FACE_DOWN"), 40, 12 + mapOffset, 10 + mapOffset, 3);
        Assert.True(id < scene.Named("OBJECT_EVENTS_COUNT"), $"spawn returned {id}");
        uint obj = objects + id * (uint)objectEvent.Size;
        uint SpriteImages() => scene.Get("Sprite", "images", sprites + scene.Get("ObjectEvent", "spriteId", obj) * (uint)spriteLayout.Size);
        uint ImagesOf(uint info) => scene.Get("ObjectEventGraphicsInfo", "images", info);
        uint spawnedGfx = scene.Get("ObjectEvent", "graphicsId", obj);
        bool spawnedImages = SpriteImages() == ImagesOf(oakInfo);
        scene.Wait(4);
        scene.Call("ObjectEventSetGraphicsId", obj, blue);
        scene.Wait(4);
        uint changedGfx = scene.Get("ObjectEvent", "graphicsId", obj);
        bool changedImages = SpriteImages() == ImagesOf(blueInfo);
        scene.Call("ObjectEventSetGraphicsId", obj, monGfx);
        scene.Wait(4);
        uint monObjectGfx = scene.Get("ObjectEvent", "graphicsId", obj);
        scene.Call("RemoveObjectEvent", obj);
        Assert.Equal(profOak, spawnedGfx);
        Assert.True(spawnedImages, "the spawned sprite does not use Prof. Oak's frames");
        Assert.Equal(blue, changedGfx);
        Assert.True(changedImages, "the changed sprite does not use Blue's frames");
        Assert.Equal(monGfx, monObjectGfx);
        scene.Until(scene.Idle, "idle after the spawn", 120);
        cases.Add(new { feature = "object-palettes/event-ids-beyond-255", meaning = "object graphics IDs (u16), not local IDs (u8, upstream unchanged)",
            lookups = new { ninjaBoy, profOak, blue, numObjectEventGfx = count, truncatedLookupDiffers = true, fallbackPastTable = true, dynamicVar0Holds = profOak, pokemonObjectGfx = monGfx },
            spawned = new { localId = 40, graphicsId = spawnedGfx, spriteUsesItsFrames = spawnedImages }, changedTo = new { graphicsId = changedGfx, spriteUsesItsFrames = changedImages },
            changedToPokemonObject = monObjectGfx,
            surveyCorrection = "OBJ_EVENT_GFX_RED_NORMAL is 243 in this build, below 256; the test uses PROF_OAK 293 and BLUE 294" });
    }

    // spots/spinda-style-spot-generation: LoadSpecialPokePic draws Spinda's four spots from its personality (pokemon_spots.c
    // DrawPokemonSpots), byte for byte as a C# model of the same rules computes them from the undecorated picture
    private static void VerifySpindaSpots(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        bool suppress = false;
        game.Functions.Wrap("ShouldDrawSpotsOnSpecies", (c, next) => { if (suppress) c.Result = 0; else next(); });
        uint spinda = scene.Species("SPECIES_SPINDA");
        Assert.Equal(1u, scene.Call("ShouldDrawSpotsOnSpecies", spinda));
        Assert.Equal(0u, scene.Call("ShouldDrawSpotsOnSpecies", scene.Species("SPECIES_BULBASAUR")));
        const int picBytes = 64 * 64 / 2 * 2; // MON_PIC_WIDTH x MON_PIC_HEIGHT at 4 bpp, MAX_MON_PIC_FRAMES
        Assert.Equal(2u, scene.Named("MAX_MON_PIC_FRAMES"));
        uint dest = scene.Allocate(0x2000, "spinda-pic");
        byte[] Load(uint personality, bool front, bool egg, bool spotless)
        {
            for (uint i = 0; i < 0x2000; i += 4) Memory.Write32(dest + i, 0);
            suppress = spotless;
            scene.Call("LoadSpecialPokePicIsEgg", dest, spinda, personality, front ? 1u : 0, egg ? 1u : 0);
            suppress = false;
            var bytes = new byte[picBytes];
            for (int i = 0; i < picBytes; i++) bytes[i] = Memory.Read8(dest + (uint)i);
            return bytes;
        }
        // gSpindaSpotTemplate through the measured MonSpotTemplate / MonSpot layouts
        uint template = scene.Address("gSpindaSpotTemplate");
        uint spotList = scene.Get("MonSpotTemplate", "spots", template), spotCount = scene.Get("MonSpotTemplate", "count", template), scale = scene.Get("MonSpotTemplate", "scale", template);
        int xOffset2 = (sbyte)scene.Get("MonSpotTemplate", "xOffsetFrame2", template), yOffset2 = (sbyte)scene.Get("MonSpotTemplate", "yOffsetFrame2", template);
        uint first = scene.Get("MonSpotTemplate", "firstColor", template), lastColor = scene.Get("MonSpotTemplate", "lastColor", template), adjust = scene.Get("MonSpotTemplate", "colorAdjust", template);
        int spotSize = game.Layout.Struct("MonSpot").Size;
        var spots = Enumerable.Range(0, (int)spotCount).Select(i => spotList + (uint)(i * spotSize))
            .Select(s => (X: (int)scene.Get("MonSpot", "x", s), Y: (int)scene.Get("MonSpot", "y", s), Image: scene.Get("MonSpot", "image", s))).ToArray();
        byte[] Model(byte[] basePic, uint personality)
        {
            var pic = (byte[])basePic.Clone();
            int size = 8 * (int)scale;
            foreach (int frame in new[] { 0, 1 })
                for (int i = 0; i < spots.Length; i++)
                {
                    uint pid = (personality >> (8 * (3 - i))) & 0xFF;
                    int x = spots[i].X + (int)(pid & 0xF) * ((int)scale / 2), y = spots[i].Y + (int)(pid >> 4) * ((int)scale / 2);
                    if (frame == 0) { x -= size / 2; y -= size / 2; }
                    else { x += xOffset2 - size / 2; y += 64 + yOffset2 - size / 2; } // FRAME_SIZE 64
                    for (int r = 0; r < size; r++)
                    {
                        uint bits = scale switch
                        {
                            1 => (Memory.Read32(spots[i].Image + (uint)(r / 4) * 4) >> (r % 4 * 8)) & 0xFF,
                            2 => (Memory.Read32(spots[i].Image + (uint)(r / 2) * 4) >> (r % 2 * 16)) & 0xFFFF,
                            _ => Memory.Read32(spots[i].Image + (uint)r * 4),
                        };
                        int row = y + r;
                        for (int j = 0; j < size; j++)
                        {
                            int col = x + j;
                            if (((bits >> j) & 1) == 0 || col < 0 || col >= 64 || row < 0 || row >= 128) continue;
                            int at = col / 8 * 32 + col % 8 / 2 + row / 8 * 32 * 8 + row % 8 * 4;
                            int shift = (col & 1) != 0 ? 4 : 0;
                            int pixel = (pic[at] >> shift) & 0xF;
                            if (first <= pixel && pixel <= lastColor) pic[at] = (byte)(pic[at] + (adjust << shift));
                        }
                    }
                }
            return pic;
        }
        byte[] plain = Load(0, front: true, egg: false, spotless: true);
        var results = new List<object>();
        var pictures = new Dictionary<uint, byte[]>();
        foreach (uint personality in new uint[] { 0x00000000, 0xFFFFFFFF, 0x87654321, 0x12345678, 0xDEADBEEF, 0x0F0F0F0F, 0xF0F0F0F0 })
        {
            byte[] drawn = Load(personality, front: true, egg: false, spotless: false);
            byte[] expected = Model(plain, personality);
            int mismatch = Enumerable.Range(0, picBytes).FirstOrDefault(i => drawn[i] != expected[i], -1);
            int changed = Enumerable.Range(0, picBytes).Count(i => drawn[i] != plain[i]);
            Assert.True(mismatch < 0, $"personality 0x{personality:X8}: byte {mismatch} is 0x{(mismatch < 0 ? 0 : drawn[mismatch]):X2}, the model gives 0x{(mismatch < 0 ? 0 : expected[mismatch]):X2}");
            Assert.True(changed > 0, $"personality 0x{personality:X8} drew no spots");
            pictures[personality] = drawn;
            results.Add(new { personality = $"0x{personality:X8}", bytesChanged = changed, matchesModel = true });
        }
        Assert.False(pictures[0].SequenceEqual(pictures[0xFFFFFFFF]));
        Assert.False(pictures[0x0F0F0F0F].SequenceEqual(pictures[0xF0F0F0F0])); // the high nibble moves y, the low nibble x
        // Back pictures and eggs have no spots
        bool backPlain = Load(0x87654321, front: false, egg: false, spotless: false).SequenceEqual(Load(0x87654321, front: false, egg: false, spotless: true));
        bool eggPlain = Load(0x87654321, front: true, egg: true, spotless: false).SequenceEqual(Load(0x87654321, front: true, egg: true, spotless: true));
        Assert.True(backPlain && eggPlain);
        cases.Add(new { feature = "spots/spinda-style-spot-generation", template = new { count = spotCount, scale, frame2Offset = new[] { xOffset2, yOffset2 }, colors = new[] { first, lastColor }, colorAdjust = adjust },
            personalities = results, backPictureUnspotted = backPlain, eggUnspotted = eggPlain, onlySpinda = true });
    }

    // outbreaks/outbreak-duration-and-expiry: outbreakDaysLeft counts down through the daily update (clock.c DoDailyEvents ->
    // UpdateMassOutbreakDaysLeft); while it is above zero the land encounters on its map are the outbreak (wild_encounter.c)
    private static void VerifyOutbreakExpiry(FieldScene scene, List<object> cases)
    {
        uint Field(string member, int index = 0) => scene.Get("SaveBlock1", member, scene.SaveBlock1, index);
        void SetField(string member, uint value, int index = 0) => scene.Set("SaveBlock1", member, scene.SaveBlock1, value, index);
        scene.Warp("MAP_ROUTE101", 10, 10);
        GiveStrongLead(scene);
        uint seedot = scene.Species("SPECIES_SEEDOT"), route101 = scene.MapId();
        void Start(uint days)
        {
            SetField("outbreakPokemonSpecies", seedot);
            SetField("outbreakPokemonLevel", 5);
            SetField("outbreakLocation", route101);
            SetField("outbreakPokemonMoves", scene.Move("MOVE_BIDE"), 0);
            SetField("outbreakPokemonMoves", scene.Move("MOVE_HARDEN"), 1);
            SetField("outbreakPokemonMoves", scene.Move("MOVE_LEECH_SEED"), 2);
            SetField("outbreakPokemonMoves", scene.Move("MOVE_GROWTH"), 3);
            SetField("outbreakPokemonProbability", 100);
            SetField("outbreakDaysLeft", days);
        }
        uint Active() => scene.Call("IsMassOutbreakActive");

        Start(2);
        Assert.Equal(1u, Active());
        uint during = PlayWildBattle(scene, "the outbreak battle");
        scene.Call("DoDailyEvents", 1);
        uint afterOneDay = Field("outbreakDaysLeft");
        uint activeAfterOneDay = Active();
        uint stillDuring = PlayWildBattle(scene, "the outbreak battle on its last day");
        scene.Call("DoDailyEvents", 1);
        uint afterTwoDays = Field("outbreakDaysLeft");
        uint activeAfterTwoDays = Active(), testAfterExpiry = scene.Call("DoMassOutbreakEncounterTest");
        var afterExpiry = new List<uint>();
        for (int i = 0; i < 3; i++) afterExpiry.Add(PlayWildBattle(scene, "a battle after the outbreak expired"));
        uint staleSpecies = Field("outbreakPokemonSpecies");
        Assert.True(during == seedot && stillDuring == seedot, $"outbreak battles fought species {during} and {stillDuring}");
        Assert.True(afterOneDay == 1 && activeAfterOneDay == 1 && afterTwoDays == 0 && activeAfterTwoDays == 0 && testAfterExpiry == 0,
            $"days left {afterOneDay} then {afterTwoDays}; active {activeAfterOneDay} then {activeAfterTwoDays}; encounter test {testAfterExpiry}");
        Assert.DoesNotContain(seedot, afterExpiry);
        // Several days at once saturate at zero
        Start(3);
        scene.Call("DoDailyEvents", 5);
        uint saturated = Field("outbreakDaysLeft");
        Assert.Equal(0u, saturated);
        // A static row starts with its table duration (mass_outbreak.c sPokeOutbreakSpeciesList)
        scene.Call("StartStaticMassOutbreak", 0);
        uint staticDays = Field("outbreakDaysLeft"), staticSpecies = Field("outbreakPokemonSpecies");
        Assert.True(staticDays > 0 && Active() == 1, $"static outbreak 0: {staticDays} days");
        scene.Call("DoDailyEvents", staticDays);
        Assert.Equal(0u, Active());

        // Expiry clears the whole outbreak (UpdateMassOutbreakDaysLeft calls ZeroMassOutbreak, as vanilla Emerald's
        // EndMassOutbreak did), so the TV's next outbreak, which waits for outbreakPokemonSpecies == SPECIES_NONE (tv.c
        // UpdateTimeBeforeMassOutbreak), counts down.
        // TVShow.massOutbreak (include/global.tv.h): kind, active, two u8, moves[4], species, outbreakIndex, three u8, MapId
        // locationMap, four u8, u16 daysBeforeOutbreak; enum widths taken from the measured SaveBlock1 outbreak fields
        var block1 = scene.Game.Layout.Struct("SaveBlock1");
        int moveSize = block1["outbreakPokemonMoves"].Element!.Size, speciesSize = block1["outbreakPokemonSpecies"].Size, indexSize = speciesSize == 2 ? 1 : 4;
        int Align(int at, int to) => (at + to - 1) / to * to;
        int daysBefore = Align(Align(Align(Align(4 + 4 * moveSize, speciesSize) + speciesSize, indexSize) + indexSize + 3, 4) + 4 + 4, 2);
        uint show = scene.SaveBlock1 + (uint)block1["tvShows"].Offset; // read again after every frame-driven step: the save blocks move
        Memory.Write8(show, 41); // TVSHOW_MASS_OUTBREAK (include/constants/tv.h)
        Memory.Write8(show + 1, 1);
        Memory.Write16(show + (uint)daysBefore, 2);
        uint stale = Field("outbreakPokemonSpecies");
        Assert.Equal(0u, stale); // the expired outbreak's species is cleared
        scene.Call("DoDailyEvents", 1);
        uint countdownAfterADay = Memory.Read16(show + (uint)daysBefore);
        for (int i = 0; i < block1["tvShows"].Element!.Size; i++) Memory.Write8(show + (uint)i, 0);
        Assert.Equal(1u, countdownAfterADay); // the next TV outbreak counts down
        cases.Add(new { feature = "outbreaks/outbreak-duration-and-expiry", outbreak = new { species = "SPECIES_SEEDOT", level = 5, probability = 100, days = 2, map = "MAP_ROUTE101" },
            battleSpecies = new[] { during, stillDuring }, daysLeftAfterDailyUpdates = new[] { afterOneDay, afterTwoDays }, activeAfter = new[] { activeAfterOneDay, activeAfterTwoDays },
            encounterTestAfterExpiry = testAfterExpiry, speciesAfterExpiry = afterExpiry, threeDaysThenFive = saturated, staticRow0 = new { species = staticSpecies, days = staticDays },
            speciesFieldAfterExpiry = staleSpecies,
            tvOutbreakCountdown = new { daysBeforeOutbreakOffset = daysBefore, start = 2, afterADay = countdownAfterADay },
            fixedIn = "patch 0083: an expired outbreak is cleared whole (upstream cleared only outbreakDaysLeft, so the species stayed set and no TV outbreak started again)" });
    }

    // dexnav-levels/increment-reset-and-save-search-progress: the per-species search level at its real boundaries: a won DexNav
    // battle (battle_main.c FreeResetData_ReturnToOvOrDoEvolutions), the Battle Frontier exclusion, saturation at 255, the native
    // save, and a new game (new_game.c NewGameInitData -> ResetDexNav)
    private static void VerifyDexNavLevelBoundaries(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        var dexNav = game.DexNav;
        Assert.True(dexNav.SearchLevelsAvailable(scene.Context));
        uint zigzagoon = scene.Species("SPECIES_ZIGZAGOON"), wurmple = scene.Species("SPECIES_WURMPLE");
        uint speciesVar = scene.Address("gDexNavSpecies");
        uint Chain() => scene.Get("SaveBlock3", "dexNavChain", scene.SaveBlock3);
        byte Level(uint species) => dexNav.GetSearchLevel(scene.Context, species);
        scene.Warp("MAP_ROUTE101", 10, 10);
        GiveStrongLead(scene);

        // Won battles with a DexNav species: its level and the chain go up, the species is cleared
        dexNav.SetSearchLevel(scene.Context, zigzagoon, 10);
        Memory.Write16(speciesVar, (ushort)zigzagoon);
        PlayWildBattle(scene, "a DexNav battle");
        byte afterWin = Level(zigzagoon);
        uint chainAfterWin = Chain(), speciesAfterWin = Memory.Read16(speciesVar);
        Memory.Write16(speciesVar, (ushort)zigzagoon);
        PlayWildBattle(scene, "a second DexNav battle");
        byte afterSecondWin = Level(zigzagoon);
        uint chainAfterSecond = Chain();
        // An ordinary battle (no DexNav species) breaks the chain and changes no level
        PlayWildBattle(scene, "an ordinary battle");
        uint chainAfterOrdinary = Chain();
        Assert.True(afterWin == 11 && afterSecondWin == 12 && speciesAfterWin == 0, $"levels {afterWin} {afterSecondWin}, species after the battle {speciesAfterWin}");
        Assert.True(chainAfterSecond == chainAfterWin + 1 && chainAfterOrdinary == 0, $"chain {chainAfterWin} {chainAfterSecond} {chainAfterOrdinary}");
        Assert.Equal((byte)12, Level(zigzagoon));
        Assert.Equal((byte)0, Level(wurmple));

        // Saturation at 255 (ADMG_IncrementDexNavSearchLevel) through the battle consumer's own call
        dexNav.SetSearchLevel(scene.Context, wurmple, 254);
        Memory.Write16(speciesVar, (ushort)wurmple);
        scene.Call("TryIncrementSpeciesSearchLevel");
        byte at255 = Level(wurmple);
        scene.Call("TryIncrementSpeciesSearchLevel");
        byte stays255 = Level(wurmple);
        Assert.True(at255 == 255 && stays255 == 255, $"{at255} {stays255}");
        // The Battle Frontier's map section never counts
        uint header = scene.Address("gMapHeader");
        uint frontierHeader = scene.Call("GetMapHeader", game.Ids.Maps["MAP_BATTLE_FRONTIER_OUTSIDE_WEST"].Value);
        uint frontierSection = scene.Get("MapHeader", "regionMapSectionId", frontierHeader), section = scene.Get("MapHeader", "regionMapSectionId", header);
        scene.Set("MapHeader", "regionMapSectionId", header, frontierSection);
        Memory.Write16(speciesVar, (ushort)zigzagoon);
        scene.Call("TryIncrementSpeciesSearchLevel");
        byte inFrontier = Level(zigzagoon);
        scene.Set("MapHeader", "regionMapSectionId", header, section);
        Memory.Write16(speciesVar, 0);
        Assert.Equal((byte)12, inFrontier);

        // The native save keeps the levels; reading it back restores them
        var descriptor = game.Layout.Descriptor;
        uint worldSize = (uint)descriptor.Struct("SaveBlock1").Size;
        uint world = scene.Allocate((int)worldSize, "dexnav-world"), regions = scene.Allocate(12, "dexnav-regions");
        Memory.Write32(regions, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
        Memory.Write32(regions + 4, world);
        Memory.Write32(regions + 8, worldSize);
        Assert.Equal(1u, scene.Call("ADMG_NativeSaveWrite", regions, 1, 0));
        dexNav.SetSearchLevel(scene.Context, zigzagoon, 1);
        Assert.Equal(1u, scene.Call("ADMG_NativeSaveRead", regions, 1));
        byte restored = Level(zigzagoon);
        Assert.Equal((byte)12, restored);

        // A new game resets every level and the chain
        scene.Set("SaveBlock3", "dexNavChain", scene.SaveBlock3, 7);
        scene.Call("NewGameInitData");
        byte afterNewGame = Level(zigzagoon), wurmpleAfterNewGame = Level(wurmple);
        uint chainAfterNewGame = Chain();
        Assert.True(afterNewGame == 0 && wurmpleAfterNewGame == 0 && chainAfterNewGame == 0, $"after a new game: {afterNewGame} {wurmpleAfterNewGame} chain {chainAfterNewGame}");
        cases.Add(new { feature = "dexnav-levels/increment-reset-and-save-search-progress", option = "USE_DEXNAV_SEARCH_LEVELS",
            battles = new { levelAfterWin = afterWin, levelAfterSecondWin = afterSecondWin, dexNavSpeciesClearedAfterBattle = speciesAfterWin == 0, chain = new[] { chainAfterWin, chainAfterSecond }, chainAfterOrdinaryBattle = chainAfterOrdinary },
            saturation = new[] { at255, stays255 }, battleFrontierUnchanged = inFrontier, restoredFromNativeSave = restored,
            newGame = new { level = afterNewGame, otherSpecies = wurmpleAfterNewGame, chain = chainAfterNewGame } });
    }
}
