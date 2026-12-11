using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using System.Text.Json;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyDexNavRegisteredSelection(ExpansionGame first, GameAssemblyBinding binding, GuestContext context, string work)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        var descriptor = first.Layout.Descriptor;
        var dexnav = first.DexNav;
        Assert.False(dexnav.SelectionAvailable(context));
        foreach (var field in new[] { "DN_FLAG_SEARCHING", "DN_FLAG_DETECTOR_MODE", "DN_VAR_SPECIES", "DN_VAR_STEP_COUNTER" })
            first.FeatureBindings.Configure(field, true);
        first.Config.Configure("DEXNAV_ENABLED", 1u);
        Assert.False(dexnav.SelectionAvailable(context)); // Bindings cannot invent a host state provider.
        Assert.False(dexnav.IsEnabled(context));
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "dexnav-selection-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        const uint addedSpecies = 70000; // An actually composed registered species, not a patched count with no row.
        var key = new ContentKey("native-proof-a", "registered-dexnav-species");
        var map = new RegistryMap(descriptor.Identity.GameId);
        map.Set(ExpansionContent.Species, key, addedSpecies);
        var seed = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        seed.Store.RegisterPlatformSection(RegistryMap.Section, map.Serialize);
        seed.Store.Commit(new Dictionary<string, byte[]>(), _ => false);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor).Where(kind => kind.Name == ExpansionContent.Species),
            _ => throw new InvalidOperationException("This fixture copies a real species and adds no text."), _ => { });
        registry.InstallForSdk(save.Store);
        registry.For("native-proof-a").Add(ExpansionContent.Species, key.Name, row => row.CopyFrom(ContentRef.Base("SPECIES_PIKACHU")));
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        Relocations.Freeze();
        Assert.True(dexnav.SelectionAvailable(context));
        Assert.True(dexnav.IsEnabled(context));
        Assert.Null(dexnav.GetSelection(context));
        ushort speciesBinding = first.Config.SlotOf("DN_VAR_SPECIES");
        foreach (var environment in Enum.GetValues<DexNavEnvironment>())
        {
            dexnav.Select(context, addedSpecies, environment);
            Assert.Equal(addedSpecies, first.Vars.Get(context, speciesBinding));
            Assert.Equal(new DexNavSelection(addedSpecies, environment), dexnav.GetSelection(context));
        }
        dexnav.Select(context, addedSpecies, DexNavEnvironment.Hidden);
        RecompFunc startSearch = binding.PatchSlot("InitDexNavSearch");
        RecompFunc sound = binding.PatchSlot("PlaySE");
        var routed = new List<(uint Species, uint Environment)>();
        try
        {
            // Exercise the real R-button consumer; only intercept the subsequent scene initializer and sound output.
            binding.PatchSlot("InitDexNavSearch") = registers => { routed.Add((registers.R0, registers.R1)); registers.R0 = 0; };
            binding.PatchSlot("PlaySE") = _ => { };
            Assert.Equal(0u, Call("TryStartDexNavSearch"));
            Assert.Equal(new[] { (addedSpecies, Named("ENCOUNTER_TYPE_HIDDEN")) }, routed);
        }
        finally
        {
            binding.PatchSlot("InitDexNavSearch") = startSearch;
            binding.PatchSlot("PlaySE") = sound;
        }
        uint worldSize = (uint)descriptor.Struct("SaveBlock1").Size;
        uint world = NativeMemory.Allocate((int)worldSize, "dexnav-selection-proof-world");
        uint regions = NativeMemory.Allocate(12, "dexnav-selection-proof-save-regions");
        Memory.Write32(regions, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
        Memory.Write32(regions + 4, world);
        Memory.Write32(regions + 8, worldSize);
        Assert.Equal(1u, Call("ADMG_NativeSaveWrite", regions, 1, 0));
        dexnav.Select(context, (uint)first.Ids.Species["SPECIES_BULBASAUR"], DexNavEnvironment.Land);
        Assert.Equal(1u, Call("ADMG_NativeSaveRead", regions, 1));
        Assert.Equal(new DexNavSelection(addedSpecies, DexNavEnvironment.Hidden), dexnav.GetSelection(context));
        Assert.Equal(addedSpecies, first.Vars.Get(context, speciesBinding));
        dexnav.ClearSelection(context);
        Assert.Null(dexnav.GetSelection(context));
        Assert.Equal(0u, first.Vars.Get(context, speciesBinding));
        Assert.Equal(Named("ENCOUNTER_TYPE_LAND"), Call("ADMG_GetDexNavRegisteredEnvironment"));
        string? report = Environment.GetEnvironmentVariable("EE_R38_DEXNAV_SELECTION_REPORT");
        if (!string.IsNullOrWhiteSpace(report))
        {
            Assert.False(File.Exists(report));
            File.WriteAllText(report, JsonSerializer.Serialize(new
            {
                feature = "dexnav-registered-selection", result = "pass", addedSpecies,
                cases = new[] { "absent-binding", "missing-host-provider", "real-added-species-composition", "independent-environment-values", "native-r-button-routing", "native-save-read-restores-both-values", "clear-selection" },
                limitations = new[] { "R-button routing intercepts the subsequent search scene initializer; full search/GUI execution is not qualified", "new-game reset is wired in source; full NewGameInitData is not executed" },
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
