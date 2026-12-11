using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // enum CategoryOWE (wild_encounter_ow.c:72-78), stored in ObjectEvent.warpArrowSpriteId: roamer indices first (ROAMER_COUNT = 1,
    // constants/global.h:110), then mass outbreak, Feebas, wild. The level is in trainerRange_berryTreeId, bit 7 = no despawn.
    private const uint OweCategoryRoamer0 = 0, OweCategoryMassOutbreak = 1, OweCategoryFeebas = 2;
    private const uint OweNoDespawnFlag = 0x80;
    private const uint BattleTypeRoamer = 1u << 10; // constants/battle.h:111

    /// <summary>The generated overworld encounters on the loaded map, as the game reports them.</summary>
    private sealed class OweView(ExpansionGame game, GuestContext context, FrameHarness h)
    {
        private readonly ADMG101.ModApi.Descriptors.StructLayout _object = game.Layout.Struct("ObjectEvent");
        public uint Object(uint slot) => h.Address("gObjectEvents") + slot * (uint)_object.Size;
        public uint Read(uint slot, string field) => _object.Access(field).ReadUInt(Object(slot));
        public uint Count => game.OverworldEncounters.Count(context, OverworldEncounterKind.Generated);
        public IEnumerable<uint> Generated() => Enumerable.Range(0, (int)h.Named("OBJECT_EVENTS_COUNT")).Select(i => (uint)i)
            .Where(i => h.Call("IsOverworldWildEncounter", Object(i), h.Named("OWE_GENERATED")) != 0);
        public uint Species(uint slot) => Read(slot, "graphicsId") & h.Named("OBJ_EVENT_MON_SPECIES_MASK");
        public uint Category(uint slot) => Read(slot, "warpArrowSpriteId") & 0x7F;
        public uint LevelByte(uint slot) => Read(slot, "trainerRange_berryTreeId");
        public int X(uint slot) => (short)Memory.Read16(Object(slot) + (uint)_object["currentCoords"].Offset); // struct Coords16 { s16 x, y; }
        public int Y(uint slot) => (short)Memory.Read16(Object(slot) + (uint)_object["currentCoords"].Offset + 2);
        public uint Player => h.Call("GetObjectEventIdByLocalId", h.Named("LOCALID_PLAYER"));

        /// <summary>Real frames (the field's own UpdateOverworldWildEncounter runs in each) until a generated encounter exists.</summary>
        public uint FramesUntilGenerated(int limit)
        {
            for (int i = 0; i < limit; i++)
            {
                if (Count > 0) return Generated().First();
                h.Frame();
            }
            throw new TimeoutException($"No generated overworld encounter in {limit} frames.");
        }

        public void RemoveAll() => game.OverworldEncounters.RemoveGenerated(context);

        /// <summary>The game's contact handler with the player, then its interaction script and battle played to the end.</summary>
        public void Battle(uint slot, string what)
        {
            h.Call("TryTriggerOverworldWildEncounter", Object(slot), Object(Player));
            Assert.Equal(1u, h.Call("ScriptContext_IsEnabled"));
            h.PlayUntilIdle(what, 40_000);
        }
    }

    // owe/roamers-outbreaks-and-feebas-spots, with WE_OWE_SPECIAL_ONLY so every spawn must come from a special source. Real frames
    // on real maps: (1) nothing special set up: no spawn at all; (2) a roamer (Latias) on Route 101 spawns as category roamer and its
    // contact starts a roamer battle; (3) a mass outbreak of Seedot on Route 101 spawns as category outbreak, and the battle uses the
    // outbreak's moves; (4) on Route 119's water next to a Feebas fishing spot (found with the game's own CheckFeebasAtCoords) Feebas
    // spawns as category Feebas, protected from despawning (WE_OWE_PREVENT_FEEBAS_DESPAWN).
    private static object VerifyOweSpecialSources(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        InstallPrivateRegistry(game, binding, output, "owe-special");
        game.Config.Configure("WE_OW_ENCOUNTERS", 1u);
        foreach (string option in new[] { "WE_OWE_SPECIAL_ONLY", "WE_OWE_FEEBAS_SPOTS", "WE_OWE_PREVENT_FEEBAS_DESPAWN" })
            game.Config.ConfigureNamed(option, "TRUE");
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        var owe = new OweView(game, context, h);
        var battleFlags = new List<uint>();
        var enemyMoves = new List<uint[]>();
        game.Functions.Wrap("CB2_InitBattle", (c, next) =>
        {
            battleFlags.Add(Memory.Read32(h.Address("gBattleTypeFlags")));
            enemyMoves.Add([.. Enumerable.Range(0, 4).Select(m => h.CallIn(((LibRecomp.Guest.GuestContext)c), "GetMonData2", h.EnemyMon(0), h.Named("MON_DATA_MOVE4") - 3 + (uint)m))]);
            next();
        });
        try
        {
            h.StartPrivateGame();
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_PSYCHIC");
            Assert.True(game.OverworldEncounters.IsAutomaticSelected(context));
            var route101 = game.Ids.Maps["MAP_ROUTE101"];
            h.Warp("MAP_ROUTE101", 10, 10);

            // (1) Special only, with no roamer and no outbreak: the field never spawns
            for (int i = 0; i < 1500; i++) h.Frame();
            Assert.Equal(0u, owe.Count);

            // (2) A roamer on this map
            uint roamer = h.Save1Field("roamer");
            var roamerLayout = game.Layout.Struct("Roamer");
            void RoamerSet(string field, uint value) { var a = roamerLayout.Access(field); switch (a.Field!.Size) { case 1: Memory.Write8(a.AddressIn(roamer), (byte)value); break; case 2: Memory.Write16(a.AddressIn(roamer), (ushort)value); break; default: Memory.Write32(a.AddressIn(roamer), value); break; } }
            uint latias = (uint)game.Ids.Species["SPECIES_LATIAS"];
            RoamerSet("species", latias); RoamerSet("level", 40); RoamerSet("hp", 120); RoamerSet("ivs", 0x1F); RoamerSet("personality", 0x1234);
            RoamerSet("active", 1);
            uint location = h.Address("sRoamerLocation"); // u8 [ROAMER_COUNT][2]: group, num (roamer.c:20)
            Memory.Write8(location, (byte)(route101.Value >> 8)); Memory.Write8(location + 1, (byte)(route101.Value & 0xFF));
            Assert.Equal(1u, h.Call("IsRoamerAt", 0, route101.Value));
            uint slot = owe.FramesUntilGenerated(30_000);
            var roamerSpawn = new { species = owe.Species(slot), category = owe.Category(slot), level = owe.LevelByte(slot) & 0x7F, frames = h.Frames };
            Assert.Equal((latias, OweCategoryRoamer0, 40u), (roamerSpawn.species, roamerSpawn.category, roamerSpawn.level));
            for (int i = 0; i < 600; i++) h.Frame();
            Assert.Equal(1u, owe.Count); // OWE_DoesOWERoamerExist: no second roamer object while one is out
            owe.Battle(slot, "the roamer battle");
            Assert.NotEqual(0u, battleFlags[^1] & BattleTypeRoamer);
            Assert.Equal(0u, (uint)Memory.Read8(h.Address("gEncounteredRoamerIndex")));
            RoamerSet("active", 0);
            owe.RemoveAll();

            // (3) A mass outbreak on this map
            uint seedot = (uint)game.Ids.Species["SPECIES_SEEDOT"];
            uint[] outbreakMoves = [.. new[] { "MOVE_BIDE", "MOVE_HARDEN", "MOVE_LEECH_SEED", "MOVE_GROWTH" }.Select(m => (uint)game.Ids.Moves[m])];
            var save1 = game.Layout.Struct("SaveBlock1");
            Memory.Write16(h.Save1Field("outbreakPokemonSpecies"), (ushort)seedot);
            Memory.Write8(h.Save1Field("outbreakPokemonLevel"), 7);
            Memory.Write32(h.Save1Field("outbreakLocation"), route101.Value);
            for (int m = 0; m < 4; m++) Memory.Write32(h.Save1Field("outbreakPokemonMoves") + 4u * (uint)m, outbreakMoves[m]); // enum Move: 32-bit
            Memory.Write8(h.Save1Field("outbreakPokemonProbability"), 100);
            Memory.Write16(h.Save1Field("outbreakDaysLeft"), 2);
            slot = owe.FramesUntilGenerated(30_000);
            var outbreakSpawn = new { species = owe.Species(slot), category = owe.Category(slot), level = owe.LevelByte(slot) & 0x7F };
            Assert.Equal((seedot, OweCategoryMassOutbreak, 7u), (outbreakSpawn.species, outbreakSpawn.category, outbreakSpawn.level));
            owe.Battle(slot, "the outbreak battle");
            Assert.Equal(outbreakMoves, enemyMoves[^1]);
            Memory.Write16(h.Save1Field("outbreakDaysLeft"), 0);
            owe.RemoveAll();

            // (4) Feebas: Route 119's water, next to a Feebas spot the game itself reports
            h.Warp("MAP_ROUTE119", 10, 10);
            uint offset = h.Named("MAP_OFFSET");
            (int x, int y)? spot = null;
            for (int y = 0; y < 140 && spot is null; y++)
                for (int x = 0; x < 40 && spot is null; x++)
                {
                    uint gx = (uint)x + offset, gy = (uint)y + offset;
                    if (h.Call("MetatileBehavior_IsWaterWildEncounter", h.Call("MapGridGetMetatileBehaviorAt", gx, gy)) == 0) continue;
                    // CheckFeebasAtCoords rolls 50% before it checks the spot: a spot answers TRUE within a few calls
                    for (int roll = 0; roll < 12 && spot is null; roll++)
                        if (h.Call("CheckFeebasAtCoords", gx, gy) != 0) spot = (x, y);
                }
            Assert.True(spot.HasValue, "the game reports no Feebas spot on Route 119");
            // Stand on water where the spot is a possible spawn tile: while surfing, TrySelectTileForOWE (wild_encounter_ow.c:829-841)
            // picks x offsets -7..-4 or 3..7 and y offsets -4, 3 or 4 from the player. A warp onto water starts the player surfing.
            (int px, int py)? stand = null;
            foreach (var (dx, dy) in new[] { (-3, -3), (-3, -4), (-3, 4), (4, -3), (4, -4), (4, 4), (-4, -3), (-5, -3), (5, -3), (-4, 4) }) // stand = spot + (dx, dy)
            {
                uint gx = (uint)(spot.Value.x + dx) + offset, gy = (uint)(spot.Value.y + dy) + offset;
                if (h.Call("MetatileBehavior_IsSurfableWaterOrUnderwater", h.Call("MapGridGetMetatileBehaviorAt", gx, gy)) != 0 && h.Call("MapGridGetCollisionAt", gx, gy) == 0)
                { stand = (spot.Value.x + dx, spot.Value.y + dy); break; }
            }
            Assert.True(stand.HasValue, $"no open water near the Feebas spot {spot}");
            var feebasChecks = new List<string>();
            bool recordFeebas = false;
            game.Functions.Wrap("CheckFeebasAtCoords", (c, next) => { uint fx = c.Argument(0), fy = c.Argument(1); next(); if (recordFeebas && feebasChecks.Count < 400) feebasChecks.Add($"({(int)(short)fx - (int)offset},{(int)(short)fy - (int)offset})={c.Result}"); });
            h.Warp("MAP_ROUTE119", stand.Value.px, stand.Value.py);
            recordFeebas = true;
            Assert.NotEqual(0u, h.Call("TestPlayerAvatarFlags", 8u /* PLAYER_AVATAR_FLAG_SURFING, global.fieldmap.h:354 */));
            try { slot = owe.FramesUntilGenerated(60_000); }
            catch (TimeoutException error) { throw new TimeoutException($"Feebas spot {spot}, standing {stand}: {feebasChecks.Count} CheckFeebasAtCoords calls during spawning: {string.Join(" ", feebasChecks.Take(60))}", error); }
            uint feebasSpecies = (uint)game.Ids.Species["SPECIES_FEEBAS"];
            var feebasSpawn = new { species = owe.Species(slot), category = owe.Category(slot), levelByte = owe.LevelByte(slot), x = owe.X(slot) - (int)offset, y = owe.Y(slot) - (int)offset };
            Assert.Equal((feebasSpecies, OweCategoryFeebas), (feebasSpawn.species, feebasSpawn.category));
            Assert.NotEqual(0u, feebasSpawn.levelByte & OweNoDespawnFlag);
            Assert.Equal(1u, h.Call("IsOWEDespawnExempt", owe.Object(slot)));
            return new { roamerSpawn, roamerBattleFlags = battleFlags[0], outbreakSpawn, outbreakMoves = enemyMoves[1], feebasSpot = spot, stand, feebasSpawn, frames = h.Frames };
        }
        finally { h.FreeAll(); }
    }
}
