using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using LibRecomp.Mods;
using System.Text.Json;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private static void VerifyDexNavSearchHistory(ExpansionGame first, ExpansionGame second,
        GameAssemblyBinding binding, GuestContext context, string work)
    {
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(first.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        var descriptor = first.Layout.Descriptor;
        var history = first.DexNav;
        Assert.False((first.Config.Default(context, "DEXNAV_ENABLED") != 0));
        Assert.False((first.Config.Default(context, "USE_DEXNAV_SEARCH_LEVELS") != 0));
        Assert.False(history.SearchLevelsAvailable(context));
        uint pikachu = (uint)first.Ids.Species["SPECIES_PIKACHU"], bulbasaur = (uint)first.Ids.Species["SPECIES_BULBASAUR"];
        Assert.Throws<InvalidOperationException>(() => history.GetSearchLevel(context, pikachu));
        string directory = Directory.CreateDirectory(Path.Combine(work, "dexnav-native-save-" + Guid.NewGuid().ToString("N"))).FullName;
        string path = Path.Combine(directory, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        long beforeAttach = NativeMemory.AllocatedBytes;
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        Assert.Equal(beforeAttach, NativeMemory.AllocatedBytes);
        Assert.True(history.SearchLevelsAvailable(context));
        Assert.Equal(0u, Call("ADMG_DexNavEnabled"));
        Assert.Equal((byte)0, history.GetSearchLevel(context, pikachu));
        history.SetSearchLevel(context, pikachu, 7);
        history.SetSearchLevel(context, bulbasaur, 12);
        Assert.Equal((byte)7, history.GetSearchLevel(context, pikachu));
        Assert.Equal((byte)12, history.GetSearchLevel(context, bulbasaur));
        Assert.Equal((byte)0, history.EffectiveSearchLevel(context, pikachu));
        first.Config.Configure("USE_DEXNAV_SEARCH_LEVELS", 1u);
        Assert.Equal((byte)7, history.EffectiveSearchLevel(context, pikachu));
        Memory.Write32(first.Symbols.Address("gDexNavSpecies"), pikachu);
        // The native battle consumer reads gDexNavSpecies and the real map's frontier exclusion.
        Call("TryIncrementSpeciesSearchLevel");
        Assert.Equal((byte)8, history.GetSearchLevel(context, pikachu));
        ModManager.SetIndex(second.Mod.Manifest.Id, 0); // the second mod above the first: its selection wins
        second.Config.Configure("USE_DEXNAV_SEARCH_LEVELS", 0u);
        Call("TryIncrementSpeciesSearchLevel");
        Assert.Equal((byte)8, history.GetSearchLevel(context, pikachu));
        Assert.Equal((byte)0, history.EffectiveSearchLevel(context, pikachu));
        Assert.Equal((byte)12, history.GetSearchLevel(context, bulbasaur));
        uint worldSize = (uint)descriptor.Struct("SaveBlock1").Size;
        uint world = NativeMemory.Allocate((int)worldSize, "dexnav-proof-world");
        uint regions = NativeMemory.Allocate(12, "dexnav-proof-save-regions");
        Memory.Write32(regions, descriptor.Durable.Single(region => region.Struct == "SaveBlock1").Value);
        Memory.Write32(regions + 4, world);
        Memory.Write32(regions + 8, worldSize);
        Assert.Equal(1u, Call("ADMG_NativeSaveWrite", regions, 1, 0));
        history.SetSearchLevel(context, pikachu, 1);
        history.SetSearchLevel(context, bulbasaur, 2);
        Assert.Equal(1u, Call("ADMG_NativeSaveRead", regions, 1));
        Assert.Equal((byte)8, history.GetSearchLevel(context, pikachu));
        Assert.Equal((byte)12, history.GetSearchLevel(context, bulbasaur));
        Assert.Equal((byte)0, history.EffectiveSearchLevel(context, pikachu));
        history.ResetSearchLevels(context);
        Assert.Equal((byte)0, history.GetSearchLevel(context, pikachu));
        Assert.Equal((byte)0, history.GetSearchLevel(context, bulbasaur));
        string? report = Environment.GetEnvironmentVariable("EE_R38_DEXNAV_REPORT");
        if (!string.IsNullOrWhiteSpace(report))
        {
            Assert.False(File.Exists(report));
            File.WriteAllText(report, JsonSerializer.Serialize(new
            {
                feature = "dexnav-search-levels", result = "pass", capacity = history.SearchLevelCapacity(context),
                cases = new[] { "missing-host-provider", "first-use-allocation", "independent-species-records", "native-battle-increment", "disabled-gameplay-keeps-history", "native-save-read-restores-history", "explicit-domain-reset" },
                limitations = new[] { "GUI and field-search scene execution are not qualified", "new-game reset is wired in source; full NewGameInitData is not executed" },
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
