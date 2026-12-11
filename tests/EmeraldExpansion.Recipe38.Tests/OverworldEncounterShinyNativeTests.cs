using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const uint WildCheckRepel = 1, OweSpawnsMax = 4; // constants/wild_encounter.h:28, wild_encounter_ow.h:4

    // owe/shiny-presentation-and-protection: automatic encounters on Route 101's grass with WE_OWE_SHINY_SPARKLE,
    // WE_OWE_PREVENT_SHINY_DESPAWN and WE_OWE_SPAWN_REPLACEMENT selected, over real frames. A lure keeps the four slots full
    // and, with WE_OWE_NO_REPEL_DEXNAV_COLLISION, keeps encounters from starting battles. The first spawn is forced shiny
    // (P_FLAG_FORCE_SHINY): it has the shiny graphics, its spawn plays the shiny sparkle field effect, and it carries the
    // no-despawn bit. While the field replaces the other encounters (every 240 frames when full) the shiny stays. A Repel's
    // cleanup removes the others but not the shiny; only the forced reclaim (RemoveOldestGeneratedOWE) removes it.
    private static object VerifyOweShinyProtection(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        InstallPrivateRegistry(game, binding, output, "owe-shiny");
        game.Config.Configure("WE_OW_ENCOUNTERS", 1u);
        foreach (string option in new[] { "WE_OWE_SHINY_SPARKLE", "WE_OWE_PREVENT_SHINY_DESPAWN", "WE_OWE_SPAWN_REPLACEMENT", "WE_OWE_NO_REPEL_DEXNAV_COLLISION" })
            game.Config.ConfigureNamed(option, "TRUE");
        game.FeatureBindings.Configure("P_FLAG_FORCE_SHINY", true);
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        var owe = new OweView(game, context, h);
        int sparkles = 0, cries = 0, battles = 0, removals = 0;
        uint shinyLocalId = 0xFFFF;
        var shinyRemovals = new List<string>();
        // The forced capacity reclaim (wild_encounter_ow.c GetOldestActiveOWESlot(TRUE)), which LoadSpritePalette also calls when every
        // sprite palette slot is taken: the one path that may remove a protected encounter (upstream, tutorial "despawn protection")
        var reclaims = new List<long>();
        game.Functions.Wrap("RemoveOldestGeneratedOWE", (_, next) => { reclaims.Add(h.Frames); next(); });
        // Every removal of a generated encounter other than the shiny (replacement, off-screen, its own movement)
        game.Functions.Wrap("RemoveObjectEvent", (c, next) =>
        {
            if (Memory.Read8(c.Argument(0) + (uint)game.Layout.Struct("ObjectEvent")["localId"].Offset) == shinyLocalId) shinyRemovals.Add($"frame {h.Frames} from {game.Symbols.Function(c.Registers.R14 & ~1u)} (0x{c.Registers.R14:X8})");
            if (h.CallIn(((LibRecomp.Guest.GuestContext)c), "IsOverworldWildEncounter", c.Argument(0), h.Named("OWE_GENERATED")) != 0 && Memory.Read8(c.Argument(0) + (uint)game.Layout.Struct("ObjectEvent")["localId"].Offset) != shinyLocalId) removals++;
            next();
        });
        game.Functions.Wrap("FieldEffectStart", (c, next) =>
        {
            if (c.Argument(0) == h.Named("FLDEFF_OW_ENCOUNTER_SPAWN_ANIM") && Memory.Read32(h.Address("gFieldEffectArguments") + 8) == h.Named("OWE_SPAWN_ANIM_SHINY")) sparkles++;
            next();
        });
        game.Functions.Wrap("PlayCry_NormalNoDucking", (_, next) => { cries++; next(); });
        game.Functions.Wrap("CB2_InitBattle", (_, next) => { battles++; next(); });
        try
        {
            h.StartPrivateGame();
            h.GiveMon("SPECIES_MEWTWO", 100, "MOVE_PSYCHIC");
            ushort repel = checked((ushort)game.Ids.Vars["VAR_REPEL_STEP_COUNT"]);
            ushort forceShiny = game.Config.SlotOf("P_FLAG_FORCE_SHINY");
            h.Warp("MAP_ROUTE101", 7, 15); // open ground beside the western grass (x 0-5, y 13-17), away from the wandering Youngster (16, 8)
            game.Vars.Set(context, repel, h.Named("REPEL_LURE_MASK") | 200u);
            game.Flags.Set(context, forceShiny);
            uint shiny = owe.FramesUntilGenerated(6000);
            game.Flags.Clear(context, forceShiny);
            uint shinyLocal = owe.Read(shiny, "localId"), shinyGraphics = owe.Read(shiny, "graphicsId");
            shinyLocalId = shinyLocal;
            Assert.NotEqual(0u, shinyGraphics & h.Named("OBJ_EVENT_MON_SHINY"));
            Assert.NotEqual(0u, owe.LevelByte(shiny) & OweNoDespawnFlag);
            Assert.Equal(1u, h.Call("IsOWEDespawnExempt", owe.Object(shiny)));
            Assert.Equal(0u, h.Call("CanRemoveObjectForOWEMovement", owe.Object(shiny)));
            for (int i = 0; i < 60; i++) h.Frame(); // the spawn animation plays
            Assert.True(sparkles > 0, "the shiny spawn played no sparkle field effect");
            int sparklesAtShiny = sparkles, criesAtShiny = cries;

            // The field fills its slots and keeps replacing the oldest ordinary encounter; the shiny is never chosen
            bool ShinyPresent() => owe.Generated().Any(s => owe.Read(s, "localId") == shinyLocal && (owe.Read(s, "graphicsId") & h.Named("OBJ_EVENT_MON_SHINY")) != 0);
            string Objects() => string.Join(" ", Enumerable.Range(0, (int)h.Named("OBJECT_EVENTS_COUNT")).Select(i => (uint)i).Where(i => owe.Read(i, "active") != 0)
                .Select(i => $"[{i}: local {owe.Read(i, "localId")} gfx 0x{owe.Read(i, "graphicsId"):X} mv {owe.Read(i, "movementType")} lvl 0x{owe.LevelByte(i):X} at {owe.X(i)},{owe.Y(i)} gen {h.Call("IsOverworldWildEncounter", owe.Object(i), h.Named("OWE_GENERATED"))}]"));
            // A Repel's cleanup once the slots are full: ordinary encounters below the lead's level go, the protected shiny stays
            uint beforeRepel = 0, afterRepel = 0;
            h.Until(() => owe.Count >= OweSpawnsMax || !ShinyPresent(), "four generated encounters", 6000);
            Assert.True(ShinyPresent(), "the shiny left before the slots filled; objects " + Objects());
            beforeRepel = owe.Count;
            game.Vars.Set(context, repel, 100);
            h.Call("DespawnAllOverworldWildEncounters", h.Named("OWE_GENERATED"), WildCheckRepel);
            afterRepel = owe.Count;
            Assert.Equal(1u, afterRepel);
            Assert.True(ShinyPresent());
            game.Vars.Set(context, repel, h.Named("REPEL_LURE_MASK") | 200u);

            int fullFrames = 0, removalsBefore = removals;
            var shinyTrail = new Queue<string>();
            long reclaimedAt = -1;
            for (int i = 0; i < 20_000 && removals - removalsBefore < 4; i++)
            {
                h.Frame();
                if (owe.Generated().FirstOrDefault(s => owe.Read(s, "localId") == shinyLocal, 0xFFu) is var tracked && tracked != 0xFF)
                    shinyTrail.Enqueue($"frame {h.Frames}: slot {tracked} mv {owe.Read(tracked, "movementType")} act {owe.Read(tracked, "movementActionId")} lvl 0x{owe.LevelByte(tracked):X} at {owe.X(tracked)},{owe.Y(tracked)} count {owe.Count}");
                while (shinyTrail.Count > 4) shinyTrail.Dequeue();
                if (!ShinyPresent() && reclaims.Count > 0 && reclaims[^1] >= h.Frames - 1) { reclaimedAt = h.Frames; break; }
                Assert.True(ShinyPresent(), $"reclaims at frames {string.Join(",", reclaims)}; last seen: " + string.Join(" / ", shinyTrail) + "; " + $"the shiny encounter left at frame {h.Frames} after {removals - removalsBefore} removals; shiny removed: {string.Join(" | ", shinyRemovals)}; shiny was local {shinyLocal} gfx 0x{shinyGraphics:X}; objects now {Objects()}");
                if (owe.Count >= OweSpawnsMax) fullFrames++;
            }
            Assert.Equal(0, battles); // the lure with WE_OWE_NO_REPEL_DEXNAV_COLLISION refuses contact
            Assert.True(fullFrames > 0, "the four slots never filled");
            // (cries counts PlayCry_NormalNoDucking calls; the spawn cry path may not call it, so it is reported, not asserted)
            // An NPC walking into a protected generated encounter no longer removes it (DespawnOWEDueToNPCCollision now
            // checks IsOWEDespawnExempt; upstream removed it, and Route 101's wandering Youngster took the protected shiny at
            // frame 873 with the player beside the eastern grass, which is why the player stands by the western grass here).
            uint npcCollision = 0;
            if (reclaimedAt < 0)
            {
                Assert.True(ShinyPresent());
                uint youngster = h.Call("GetObjectEventIdByLocalId", 1);
                Assert.True(youngster < h.Named("OBJECT_EVENTS_COUNT"), "Route 101's Youngster is not loaded");
                uint shinySlot = owe.Generated().First(s => owe.Read(s, "localId") == shinyLocal);
                npcCollision = h.Call("DespawnOWEDueToNPCCollision", owe.Object(shinySlot), owe.Object(youngster));
                Assert.Equal(0u, npcCollision); // refused: the protected shiny blocks the NPC instead
                Assert.True(ShinyPresent());
            }
            return new { shinyLocal, shinyGraphics, sparklesAtShiny, criesAtShiny, cries, repelCleanup = new { beforeRepel, afterRepel }, ordinaryRemovals = removals - removalsBefore,
                forcedReclaimRemovedShinyAtFrame = reclaimedAt, reclaimFrames = reclaims, npcCollisionRemovesProtectedShiny = npcCollision == 1, npcCollisionRefused = npcCollision == 0, fullFrames, frames = h.Frames,
                notCovered = "WE_OWE_SHINY_SPARKLE FALSE (the cry instead of the sparkle) needs a second process with the opposite selection" };
        }
        finally { h.FreeAll(); }
    }
}
