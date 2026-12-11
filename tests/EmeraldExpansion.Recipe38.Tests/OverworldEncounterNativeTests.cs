using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using LibRecomp.Mods;
using ADMG101.Modding.Binding;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // The parent runner invokes this only for the prepared native OWE acceptance selection.
    // It does not render a scene, replace the native update/timer/count functions, or build a mod.
    private static void VerifyOverworldEncounterControls(ExpansionGame first, ExpansionGame second, GameAssemblyBinding binding, GuestContext context)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        Assert.False((first.Config.Default(context, "WE_OW_ENCOUNTERS") != 0));
        Assert.False((first.Config.Current(context, "WE_OW_ENCOUNTERS") != 0));
        Assert.Equal(1u, Call("ADMG_OverworldEncountersAvailable"));
        Assert.False(first.OverworldEncounters.IsAutomaticSelected(context));
        first.Config.Configure("WE_OW_ENCOUNTERS", 1u);
        Assert.True(first.OverworldEncounters.IsAutomaticSelected(context));
        Assert.False((first.Config.Default(context, "WE_OW_ENCOUNTERS") != 0));

        uint savePointer = first.Symbols.Address("gSaveBlock1Ptr");
        uint originalSave = Memory.Read32(savePointer);
        uint privateSave = NativeMemory.Allocate(first.Layout.Descriptor.Struct("SaveBlock1").Size, "native-proof-owe-saveblock1");
        Memory.Write32(savePointer, privateSave);
        uint objects = first.Symbols.Address("gObjectEvents");
        var objectLayout = first.Layout.Descriptor.Struct("ObjectEvent");
        int bytes = checked((int)Named("OBJECT_EVENTS_COUNT") * objectLayout.Size);
        Assert.True(Memory.TryGetSpan(objects, bytes, out var objectBytes));
        byte[] previousObjects = objectBytes.ToArray();
        uint timer = first.Symbols.Address("sOWESpawnCountdown");
        byte previousTimer = Memory.Read8(timer);
        try
        {
            for (int i = 0; i < bytes; i++) Memory.Write8(objects + (uint)i, 0);
            Assert.Equal(0u, first.OverworldEncounters.Count(context));
            foreach (var (index, localId) in new[] { (1, Named("LOCALID_OW_ENCOUNTER_END")), (2, 23u) })
            {
                var record = new byte[objectLayout.Size];
                RecordWords.Set(objectLayout, record, "active", 1);
                RecordWords.Set(objectLayout, record, "trainerType", Named("TRAINER_TYPE_OW_WILD_ENCOUNTER"));
                RecordWords.Set(objectLayout, record, "localId", localId);
                for (int i = 0; i < record.Length; i++) Memory.Write8(objects + (uint)(index * objectLayout.Size + i), record[i]);
            }
            Assert.Equal(2u, first.OverworldEncounters.Count(context));
            Assert.Equal(1u, first.OverworldEncounters.Count(context, OverworldEncounterKind.Generated));
            Assert.Equal(1u, first.OverworldEncounters.Count(context, OverworldEncounterKind.Manual));

            Memory.Write8(timer, 17);
            Call("SetMinimumOWESpawnTimer");
            Assert.Equal((byte)30, Memory.Read8(timer)); // Pinned source's normal minimum; no Lure is active in the private save.
            ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
            second.Config.Configure("WE_OW_ENCOUNTERS", 0u);
            Assert.False(first.OverworldEncounters.IsAutomaticSelected(context));
            Memory.Write8(timer, 17);
            Call("SetMinimumOWESpawnTimer");
            Assert.Equal((byte)17, Memory.Read8(timer));
            Assert.Equal(1u, first.OverworldEncounters.Count(context, OverworldEncounterKind.Manual));

            foreach (var (option, setting) in new[] { ("WE_OWE_SHINY_SPARKLE", "ADMG_SETTING_OWE_SHINY_SPARKLE"), ("WE_OWE_SPAWN_REPLACEMENT", "ADMG_SETTING_OWE_SPAWN_REPLACEMENT") })
            {
                Assert.Equal(0u, Call("ADMG_GetFeatureSettingDefault", Named(setting)));
                first.Config.ConfigureNamed(option, "TRUE");
                Assert.Equal(1u, Call("ADMG_GetFeatureSetting", Named(setting)));
            }
            second.Config.ConfigureNamed("WE_OWE_SHINY_SPARKLE", "FALSE");
            Assert.Equal(0u, Call("ADMG_GetFeatureSetting", Named("ADMG_SETTING_OWE_SHINY_SPARKLE")));
            Assert.Equal(1u, Call("ADMG_GetFeatureSetting", Named("ADMG_SETTING_OWE_SPAWN_REPLACEMENT")));
            Assert.True(first.Symbols.Address("gOverworldWildEncounterFieldEffectInfo") != 0);
        }
        finally
        {
            for (int i = 0; i < previousObjects.Length; i++) Memory.Write8(objects + (uint)i, previousObjects[i]);
            Memory.Write8(timer, previousTimer);
            Memory.Write32(savePointer, originalSave);
            NativeMemory.Free(privateSave);
        }
    }
}
