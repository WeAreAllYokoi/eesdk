using System.Text.Json;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyAutomaticOverworldEncounterConsumers(ExpansionGame game, GuestContext context, string work,
        Func<int, string, uint> allocate)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        uint Count() => game.OverworldEncounters.Count(context, OverworldEncounterKind.Generated);
        var objectLayout = game.Layout.Struct("ObjectEvent");
        uint objects = game.Symbols.Address("gObjectEvents");
        uint Object(uint slot) => objects + slot * (uint)objectLayout.Size;
        uint Read(uint slot, string field) => objectLayout.Access(field).ReadUInt(Object(slot));
        uint Generated()
        {
            for (uint i = 0; i < Named("OBJECT_EVENTS_COUNT"); i++)
                if (Call("IsOverworldWildEncounter", Object(i), Named("OWE_GENERATED")) != 0) return i;
            throw new InvalidOperationException("No real generated encounter exists.");
        }
        var cases = new List<object>();
        Assert.True(game.OverworldEncounters.IsAutomaticSelected(context));
        Assert.Equal(0u, Count());
        Assert.Equal(Named("MON_GIVEN_TO_PARTY"), Call("ScriptGiveMon", (uint)game.Ids.Species["SPECIES_PIKACHU"], 5, 0));
        Assert.Equal((byte)1, Memory.Read8(game.Symbols.Address("gPartiesCount") + Named("B_TRAINER_PLAYER")));
        ushort disabled = game.Config.SlotOf("WE_OWE_FLAG_DISABLED");
        ushort searching = game.Config.SlotOf("DN_FLAG_SEARCHING");
        ushort shiny = game.Config.SlotOf("P_FLAG_FORCE_SHINY");
        game.Flags.Set(context, shiny);
        uint sparkleCalls = 0;
        game.Functions.Wrap("FieldEffectStart", (call, next) =>
        {
            if (call.Argument(0) == Named("FLDEFF_OW_ENCOUNTER_SPAWN_ANIM")
                && Memory.Read32(game.Symbols.Address("gFieldEffectArguments") + 8) == Named("OWE_SPAWN_ANIM_SHINY")) sparkleCalls++;
            next(); // Real field-effect palette, tile and sprite allocation still runs.
        });
        uint UpdateUntilGenerated()
        {
            Call("SetMinimumOWESpawnTimer");
            uint updates = 0;
            while (Count() == 0 && updates < 4096)
            {
                Call("UpdateOverworldWildEncounter");
                updates++;
            }
            Assert.True(Count() > 0, $"Native Route101 generation produced no encounter in {updates} direct update calls.");
            return updates;
        }
        ushort repel = checked((ushort)game.Ids.Vars["VAR_REPEL_STEP_COUNT"]);
        game.Vars.Set(context, repel, Named("REPEL_LURE_MASK") | 100u);
        uint updates = UpdateUntilGenerated();
        uint first = Generated();
        uint graphics = Read(first, "graphicsId"), species = graphics & Named("OBJ_EVENT_MON_SPECIES_MASK");
        Assert.NotEqual(0u, species);
        Assert.True((graphics & Named("OBJ_EVENT_MON_SHINY")) != 0);
        Assert.True(sparkleCalls > 0);
        Assert.Equal(1u, Call("IsOWEDespawnExempt", Object(first)));
        Assert.Equal(0u, Call("CanRemoveObjectForOWEMovement", Object(first)));
        cases.Add(new { name = "ordinary-generation-with-lure", updates, species, shinySparkles = sparkleCalls, generated = Count() });

        // The generated object's movement comes from its real species behavior record, not a fixture object rewrite.
        uint speciesAddress = game.Symbols.Address("gSpeciesInfo") + species * (uint)game.Layout.Struct("SpeciesInfo").Size;
        uint behavior = game.Layout.Struct("SpeciesInfo").Access("overworldEncounterBehavior").ReadUInt(speciesAddress);
        uint behaviorAddress = game.Symbols.Address("gOWESpeciesBehavior") + behavior * (uint)game.Layout.Struct("BehaviorOWE").Size;
        uint movement = game.Layout.Struct("BehaviorOWE").Access("movementType").ReadUInt(behaviorAddress);
        Assert.Equal(movement, Read(first, "movementType"));
        cases.Add(new { name = "source-species-movement-selected", behavior, movement });

        uint player = Call("GetObjectEventIdByLocalId", Named("LOCALID_PLAYER"));
        Assert.True(player < Named("OBJECT_EVENTS_COUNT"));
        // Repel and an active DexNav search refuse contact before changing the real script context.
        game.Vars.Set(context, repel, 100);
        Call("TryTriggerOverworldWildEncounter", Object(first), Object(player));
        Assert.Equal(0u, Call("ScriptContext_IsEnabled"));
        game.Vars.Set(context, repel, 0);
        game.Flags.Set(context, searching);
        Call("TryTriggerOverworldWildEncounter", Object(first), Object(player));
        Assert.Equal(0u, Call("ScriptContext_IsEnabled"));
        game.Flags.Clear(context, searching);
        cases.Add(new { name = "repel-and-dexnav-contact-refused" });

        // A selected runtime disable binding cleans generated objects through the normal update consumer.
        game.Flags.Set(context, disabled);
        Call("UpdateOverworldWildEncounter");
        Assert.Equal(0u, Count());
        game.Flags.Clear(context, disabled);
        updates = UpdateUntilGenerated();
        cases.Add(new { name = "runtime-disable-cleanup-and-regenerate", updates });

        // Warp to an actual town, load its real grid, and use the native connection-cleanup consumer.
        var town = game.Ids.Maps["MAP_LITTLEROOT_TOWN"];
        Call("SetWarpDestination", town.Value, 0xFFFFFFFF, 10, 10);
        Call("WarpIntoMap"); Call("LoadObjEventTemplatesFromHeader"); Call("InitMap");
        Call("TryDespawnOWEsCrossingMapConnection");
        Assert.Equal(0u, Count());
        cases.Add(new { name = "real-town-map-cleanup", map = town.Value });

        // Return to the source map and obtain another real generated instance for contact and battle handoff.
        var route = game.Ids.Maps["MAP_ROUTE101"];
        Call("SetWarpDestination", route.Value, 0xFFFFFFFF, 10, 10);
        Call("WarpIntoMap"); Call("LoadObjEventTemplatesFromHeader"); Call("InitMap");
        game.Vars.Set(context, repel, 0);
        UpdateUntilGenerated();
        uint encounter = Generated(), localId = Read(encounter, "localId");
        species = Read(encounter, "graphicsId") & Named("OBJ_EVENT_MON_SPECIES_MASK");
        Assert.Equal(game.Symbols.Address("InteractWithOverworldWildEncounter"), Call("GetOverworlWildEncounterScript", encounter));
        Call("TryTriggerOverworldWildEncounter", Object(encounter), Object(player));
        Assert.Equal(1u, Call("ScriptContext_IsEnabled"));
        Assert.Equal(localId, Memory.Read16(game.Symbols.Address("gSpecialVar_LastTalked")));
        Assert.Equal((byte)encounter, Memory.Read8(game.Symbols.Address("gSelectedObjectEvent")));
        cases.Add(new { name = "native-contact-selects-default-interaction", localId });

        // Execute the same effect-instrumented callnative battle command used by the default interaction script.
        // Animation/wait commands of that script require frames; this checks its actual battle handoff separately.
        var script = new List<byte> { checked((byte)Named("SCR_OP_CALLNATIVE")) };
        script.AddRange(BitConverter.GetBytes((game.Symbols.Address("StartWildBattleWithOWE") | 1u) + Named("SCRIPT_NATIVE_EFFECTS_OFFSET")));
        script.AddRange(BitConverter.GetBytes(checked((ushort)game.Ids.Vars["VAR_LAST_TALKED"])));
        // Like InteractWithOverworldWildEncounter, wait after the battle command: an end would shut the context down
        // and unlock field controls in the same ScriptContext_RunScript.
        script.Add(checked((byte)Named("SCR_OP_WAITSTATE")));
        uint scriptAddress = allocate(script.Count, "battle-command");
        for (int i = 0; i < script.Count; i++) Memory.Write8(scriptAddress + (uint)i, script[i]);
        uint battlesBefore = Call("GetGameStat", Named("GAME_STAT_WILD_BATTLES"));
        Call("ScriptContext_SetupScript", scriptAddress);
        Call("ScriptContext_RunScript");
        Assert.Equal(battlesBefore + 1, Call("GetGameStat", Named("GAME_STAT_WILD_BATTLES")));
        Assert.Equal(1u, Call("ArePlayerFieldControlsLocked"));
        uint battleTask = Call("FindTaskIdByFunc", game.Symbols.Address("Task_BattleStart") | 1u);
        Assert.True(battleTask < Named("NUM_TASKS"));
        uint enemy = game.Symbols.Address("gParties") + Named("B_TRAINER_OPPONENT_A") * Named("PARTY_SIZE") * (uint)game.Layout.Struct("Pokemon").Size;
        Assert.Equal(species, Call("GetMonData2", enemy, Named("MON_DATA_SPECIES")));
        // Native battle-start cleanup runs after the transition in normal play; execute that same consumer directly.
        Call("DespawnOWEOnBattleStart");
        Assert.Equal(0u, Read(encounter, "active"));
        cases.Add(new { name = "real-battle-command-prepares-enemy-and-queues-start-task", species, battleTask });

        string path = Environment.GetEnvironmentVariable("EE_R38_OWE_REPORT") ?? Path.Combine(work, "native-automatic-overworld-encounter.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            status = "PASS", selector = "overworld-automatic-encounter", cases,
            evidenceBoundary = "Direct native field consumers; battle task queued, default-script animations and battle transition not advanced.",
            nativeConsumersReplaced = false, framesRun = 0, installationOrSaveAccess = false,
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
