using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // DeclareManual must have run before startup and the native map loader must have loaded that map.
    // This verifies the composed header and live template consumer agree before testing real spawning.
    private static void VerifyDeclaredManualTemplate(ExpansionGame game, GuestContext context,
        uint map, byte localId, uint species, byte level)
    {
        uint header = game.Functions.Call(context, "GetMapHeader", map);
        var headerLayout = game.Layout.Descriptor.Struct("MapHeader");
        var eventLayout = game.Layout.Descriptor.Struct("MapEvents");
        var objectLayout = game.Layout.Descriptor.Struct("ObjectEventTemplate");
        uint events = headerLayout.Access("events").ReadUInt(header);
        Assert.NotEqual(0u, events);
        uint count = eventLayout.Access("objectEventCount").ReadUInt(events);
        uint templates = eventLayout.Access("objectEvents").ReadUInt(events);
        uint declared = 0;
        for (uint i = 0; i < count; i++)
        {
            uint row = templates + i * (uint)objectLayout.Size;
            if (objectLayout.Access("localId").ReadUInt(row) == localId) declared = row;
        }
        Assert.NotEqual(0u, declared);
        Assert.Equal(events, headerLayout.Access("events").ReadUInt(game.Symbols.Address("gMapHeader")));
        uint live = game.Functions.Call(context, "GetObjectEventTemplateByLocalIdAndMap", localId, map);
        Assert.NotEqual(0u, live);
        Assert.NotEqual(declared, live); // The normal loader copied it into SaveBlock1.
        Assert.Equal(objectLayout.Access("script").ReadUInt(declared), objectLayout.Access("script").ReadUInt(live));
        Assert.Equal(objectLayout.Access("flagId").ReadUInt(declared), objectLayout.Access("flagId").ReadUInt(live));
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        foreach (uint row in new[] { declared, live })
        {
            Assert.Equal(localId, objectLayout.Access("localId").ReadUInt(row));
            Assert.Equal(species, objectLayout.Access("graphicsId").ReadUInt(row) & Named("OBJ_EVENT_MON_SPECIES_MASK"));
            Assert.Equal(level, objectLayout.Access("trainerRange_berryTreeId").ReadUInt(row));
            Assert.Equal(Named("TRAINER_TYPE_OW_WILD_ENCOUNTER"), objectLayout.Access("trainerType").ReadUInt(row));
        }
    }

    // Acceptance helper for the isolated native runner after it loads a real idle field and installs
    // an unspawned manual OWE template in that map's live SaveBlock1 objectEventTemplates.
    // The selected local ID must have fixed species/level, no set hiding flag, and a free valid tile.
    // No spawn, conversion, sprite allocation, count, or removal consumer is replaced by this helper.
    private static void VerifyManualOverworldEncounterLifecycle(ExpansionGame game, GuestContext context,
        byte localId, OverworldEncounterPosition position, uint species, byte level)
    {
        Assert.True(game.IsFieldIdle(context));
        Assert.True(game.OverworldEncounters.IsAvailable(context));
        uint manualBefore = game.OverworldEncounters.Count(context, OverworldEncounterKind.Manual);
        uint generatedBefore = game.OverworldEncounters.Count(context, OverworldEncounterKind.Generated);
        ManualOverworldEncounter? encounter = null;
        try
        {
            var result = game.OverworldEncounters.SpawnManual(context, new(localId, position));
            Assert.Equal(OverworldEncounterRequestStatus.Spawned, result.Status);
            Assert.True(result.Spawned);
            encounter = Assert.IsType<ManualOverworldEncounter>(result.Encounter);
            Assert.Equal(localId, encounter.LocalId);
            Assert.Equal(species, encounter.Species);
            Assert.Equal(level, encounter.Level);
            Assert.Equal(manualBefore + 1, game.OverworldEncounters.Count(context, OverworldEncounterKind.Manual));
            Assert.Equal(generatedBefore, game.OverworldEncounters.Count(context, OverworldEncounterKind.Generated));
            var duplicate = game.OverworldEncounters.SpawnManual(context, new(localId, position));
            Assert.Equal(OverworldEncounterRequestStatus.AlreadyPresent, duplicate.Status);
            Assert.False(duplicate.Spawned);
            Assert.Null(duplicate.Encounter);
            Assert.Equal(OverworldEncounterRequestStatus.Removed, game.OverworldEncounters.RemoveManual(context, encounter));
            Assert.Equal(manualBefore, game.OverworldEncounters.Count(context, OverworldEncounterKind.Manual));
            Assert.Equal(generatedBefore, game.OverworldEncounters.Count(context, OverworldEncounterKind.Generated));
            Assert.Equal(OverworldEncounterRequestStatus.NotPresent, game.OverworldEncounters.RemoveManual(context, encounter));
            encounter = null;
        }
        finally
        {
            if (encounter is not null) game.OverworldEncounters.RemoveManual(context, encounter);
        }
    }
}
