using System.Text.Json;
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
    private const string ConfigFollowerFormsFeature = "config/follower-weather-forms";

    // OW_FOLLOWERS_WEATHER_FORMS selected alone: it rewrites Castform's and Cherrim's form-change tables, the same rows
    // B_WEATHER_FORMS writes in the data-variant run, so the two are checked in separate runs. Each of the new tables is
    // placed and reached through gSpeciesInfo.formChangeTable. Isolated private save and registry; nothing is installed.
    private static void VerifyFollowerWeatherForms(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        const string option = "OW_FOLLOWERS_WEATHER_FORMS";
        var descriptor = game.Layout.Descriptor;
        Assert.True(descriptor.TryGetSection("configVariants", out var variants));
        Assert.True(descriptor.TryGetSection("structs", out var structs));
        var writes = variants.GetProperty("options").GetProperty(option).GetProperty("values").GetProperty("1").EnumerateArray().ToArray();
        Assert.Equal(6, writes.Length); // Castform's four forms and Cherrim's two
        Assert.All(writes, w => Assert.Equal(("gSpeciesInfo", "formChangeTable"),
            (w.GetProperty("table").GetString(), w.GetProperty("field").GetString())));
        Assert.All(writes, w => Assert.True(w.TryGetProperty("data", out _))); // placed tables
        Assert.Empty(variants.GetProperty("options").GetProperty(option).GetProperty("values").GetProperty("0").EnumerateArray());

        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "config-follower-forms-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor).Where(kind => kind.Name == ExpansionContent.Species),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);

        var config = game.Config;
        Assert.Equal(ConfigOptionKind.Data, config.Describe(option).Kind);
        Assert.True(config.IsSelectable(option), config.Describe(option).Reason);
        Assert.Equal(0u, config.Default(context, option)); // FALSE in the source
        config.Configure(option, 1);
        Relocations.Freeze();
        AssertConfigWrites(game, structs, writes, "gSpeciesInfo", "SpeciesInfo");
        Assert.Equal(1u, config.Current(context, option));
    }
}
