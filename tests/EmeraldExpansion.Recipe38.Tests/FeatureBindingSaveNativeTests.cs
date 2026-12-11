using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using System.Text.Json;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string FeatureBindingSaveFeature = "feature-binding-save";

    // Binding slots go into the platform's feature-state save section and come back when the save is read, and a new game
    // clears them (InitEventData -> ADMG_InitRegionalEventData). Two flag bindings and two var bindings, as a player who saves
    // and continues later would see them.
    private static void VerifyFeatureBindingSave(ExpansionGame first, GameAssemblyBinding binding, GuestContext context, string work)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        var descriptor = first.Layout.Descriptor;
        var bindings = first.FeatureBindings;
        string[] names = ["B_VAR_DIFFICULTY", "DN_VAR_SPECIES", "I_VS_SEEKER_CHARGING", "DN_FLAG_DEXNAV_GET"];
        foreach (string name in names) bindings.Configure(name, true);
        var slots = names.ToDictionary(name => name, name => bindings.Slot(name));
        var flagSlots = slots.Where(slot => slot.Value < 0x4000).ToDictionary();
        var varSlots = slots.Where(slot => slot.Value >= 0x4000).ToDictionary();
        Assert.Equal((2, 2), (flagSlots.Count, varSlots.Count));
        Assert.All(flagSlots.Values, slot => Assert.Equal(FlagVarKind.SavedExtended, first.Flags.Kind(slot)));
        Assert.All(varSlots.Values, slot => Assert.Equal(FlagVarKind.SavedExtended, first.Vars.Kind(slot)));

        uint worldSize = (uint)descriptor.Struct("SaveBlock1").Size;
        uint world = NativeMemory.Allocate((int)worldSize, "feature-binding-save-world");
        Memory.Write32(first.Symbols.Address("gSaveBlock1Ptr"), world);
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "feature-binding-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        Relocations.Freeze();

        // What the player had when they saved
        var values = varSlots.Keys.Select((name, i) => (name, value: name == "DN_VAR_SPECIES" ? (uint)first.Ids.Species["SPECIES_PIKACHU"] : 2u + (uint)i))
            .ToDictionary(pair => pair.name, pair => pair.value);
        foreach (var (name, slot) in varSlots) first.Vars.Set(context, slot, values[name]);
        foreach (ushort slot in flagSlots.Values) first.Flags.Set(context, slot);
        void AssertSaved()
        {
            foreach (var (name, slot) in varSlots) Assert.Equal(values[name], first.Vars.Get(context, slot));
            Assert.All(flagSlots.Values, slot => Assert.True(first.Flags.Get(context, slot)));
        }
        AssertSaved();

        uint regions = NativeMemory.Allocate(12, "feature-binding-save-regions");
        Memory.Write32(regions, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
        Memory.Write32(regions + 4, world);
        Memory.Write32(regions + 8, worldSize);
        Assert.Equal(1u, Call("ADMG_NativeSaveWrite", regions, 1, 0));

        // A new game clears every slot
        Call("InitEventData");
        Assert.All(varSlots.Values, slot => Assert.Equal(0u, first.Vars.Get(context, slot)));
        Assert.All(flagSlots.Values, slot => Assert.False(first.Flags.Get(context, slot)));

        // Continuing the save brings back what was saved
        Assert.Equal(1u, Call("ADMG_NativeSaveRead", regions, 1));
        AssertSaved();

        string? report = Environment.GetEnvironmentVariable("EE_R38_FEATURE_BINDING_SAVE_REPORT");
        if (!string.IsNullOrWhiteSpace(report))
        {
            Assert.False(File.Exists(report));
            File.WriteAllText(report, JsonSerializer.Serialize(new
            {
                feature = FeatureBindingSaveFeature, result = "pass", slots = slots.ToDictionary(slot => slot.Key, slot => $"0x{slot.Value:X4}"),
                cases = new[] { "kind-saved-extended", "native-save-write", "new-game-clears-bindings", "native-save-read-restores-bindings" },
                limitations = new[] { "the save is read back in the same process; a second process reading the file is not exercised here" },
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
