using System.Reflection;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using EmeraldExpansion.Sdk.World;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Build 46's <c>UpdateFollowingPokemon</c> (src/event_object_movement.c) removes the follower, before it asks for the lead
/// Pokémon, when <c>OW_POKEMON_OBJECT_EVENTS</c> is FALSE (read through <c>ADMG_GetConfig</c>) or the flag
/// <c>B_FLAG_FOLLOWERS_DISABLED</c> is bound to is set (<c>FlagGet(ADMG_GetFeatureBinding(...))</c>). The SDK's own replacement
/// body (<see cref="GamePokemonFollowers"/>) and the follower example's must check both, in the game's order. A fixture game logs
/// the natives the body calls, so each case compares the calls with the game's.
/// </summary>
public sealed class FollowerTests
{
    private const string Fixture = "follower_fixture";

    // Build 46's own identities: the extra config tag of OW_POKEMON_OBJECT_EVENTS and the binding slot of B_FLAG_FOLLOWERS_DISABLED
    private const uint PokemonObjectEventsTag = 4461;
    private const uint FollowersDisabledSlot = 4706;
    private const uint DisableFlag = 0x200;

    private static readonly string[] Functions =
    [
        "UpdateFollowingPokemon", "RemoveFollowingPokemon", "GetFollowerObject", "GetFollowerInfo", "SpeciesToGraphicsInfo", "FlagGet",
        "PlayerHasFollowerNPC", "GetGraphicsIdForMon", "SpawnSpecialObjectEventParameterized", "MoveObjectEventToMapCoords", "FollowerSetGraphics",
        "ADMG_GetConfig", "ADMG_GetConfigDefault", "ADMG_GetConfigMaximum", "ADMG_IsConfigKnown",
        "ADMG_GetFeatureBinding", "ADMG_GetFeatureBindingDefault", "ADMG_GetFeatureBindingSlot", "ADMG_GetFeatureBindingKind",
        "ADMG_GetFeatureSetting", "ADMG_GetFeatureSettingDefault", "ADMG_IsFeatureSettingKnown",
        "ADMG_GetFeaturePolicy", "ADMG_GetFeaturePolicyDefault", "ADMG_IsFeaturePolicyKnown",
    ];

    private static string P => FixtureFunctionAliases.Prefix(Fixture);

    // Seen[0]: OW_POKEMON_OBJECT_EVENTS is FALSE; Seen[1]: the lead's species (0 = none); Seen[2]: the flag B_FLAG_FOLLOWERS_DISABLED
    // is bound to (0 = none); Seen[3]: the one flag that is set
    private static readonly Lazy<SyntheticGame> Native = new(() => SyntheticGame.Load(new GameLoadContext("follower-tests"), SyntheticGame.Source(
        [("gMain", 0x03001000u), ("gObjectEvents", 0x02038000u), ("gSprites", 0x02038800u), ("gSaveBlock1Ptr", 0x03006000u),
         ("gMapHeader", 0x0203E000u), ("gPlayerAvatar", 0x0203E100u)],
        new (string Name, uint Address, string Body)[]
        {
            ("UpdateFollowingPokemon", 0x081A0000, $"Log.Add(\"compiled out\"); Funcs.{P}RemoveFollowingPokemon(ctx);"),
            ("RemoveFollowingPokemon", 0x081A0010, "Log.Add(\"remove\");"),
            ("GetFollowerObject", 0x081A0020, "ctx.R0 = 0;"),
            ("GetFollowerInfo", 0x081A0030, "Log.Add(\"info\"); Memory.Write32(ctx.R0, Seen[1]); Memory.Write32(ctx.R1, 0); Memory.Write32(ctx.R2, 0); ctx.R0 = Seen[1] != 0 ? 1u : 0u;"),
            ("SpeciesToGraphicsInfo", 0x081A0040, "Log.Add(\"graphics \" + ctx.R0); ctx.R0 = 0;"),
            ("FlagGet", 0x081A0050, "Log.Add(\"flag \" + ctx.R0); ctx.R0 = ctx.R0 != 0 && ctx.R0 == Seen[3] ? 1u : 0u;"),
            ("PlayerHasFollowerNPC", 0x081A0060, "ctx.R0 = 0;"),
            ("GetGraphicsIdForMon", 0x081A0070, ""),
            ("SpawnSpecialObjectEventParameterized", 0x081A0080, ""),
            ("MoveObjectEventToMapCoords", 0x081A0090, ""),
            ("FollowerSetGraphics", 0x081A00A0, ""),
            ("ADMG_GetConfig", 0x081A00B0, $"Log.Add(\"config \" + ctx.R0); ctx.R0 = ctx.R0 == {PokemonObjectEventsTag} && Seen[0] != 0 ? 0u : 1u;"),
            ("ADMG_GetConfigDefault", 0x081A00C0, "ctx.R0 = 1;"),
            ("ADMG_GetConfigMaximum", 0x081A00D0, "ctx.R0 = 1;"),
            ("ADMG_IsConfigKnown", 0x081A00E0, "ctx.R0 = 1;"),
            ("ADMG_GetFeatureBinding", 0x081A00F0, "Log.Add(\"binding \" + ctx.R0); ctx.R0 = Seen[2];"),
            ("ADMG_GetFeatureBindingDefault", 0x081A0100, "ctx.R0 = 0;"),
            ("ADMG_GetFeatureBindingSlot", 0x081A0110, ""),                     // the slot asked for
            ("ADMG_GetFeatureBindingKind", 0x081A0120, "ctx.R0 = 1;"),          // ADMG_BINDING_KIND_FLAG
            ("ADMG_GetFeatureSetting", 0x081A0130, "ctx.R0 = 0;"),
            ("ADMG_GetFeatureSettingDefault", 0x081A0140, "ctx.R0 = 0;"),
            ("ADMG_IsFeatureSettingKnown", 0x081A0150, "ctx.R0 = 0;"),
            ("ADMG_GetFeaturePolicy", 0x081A0160, "ctx.R0 = 0;"),
            ("ADMG_GetFeaturePolicyDefault", 0x081A0170, "ctx.R0 = 0;"),
            ("ADMG_IsFeaturePolicyKnown", 0x081A0180, "ctx.R0 = 0;"),
        }.Select(f => (P + f.Name, f.Address, f.Body)))));

    // Build 46 with the fixture's functions; selectable is false for a build where OW_FOLLOWERS_ENABLED is no run-time option, so
    // Followers.Enable falls back to replacing UpdateFollowingPokemon
    private static SdkLayout Layout(bool followersSelectable) => SdkLayout.From(TestDescriptors.Edited(root =>
    {
        if (!followersSelectable)
        {
            root["ids"]!["configExtraTags"]!["names"]!.AsObject().Remove("CONFIG_OW_FOLLOWERS_ENABLED");
        }

        FixtureFunctionAliases.Add(root, Fixture, Functions);
    }));

    public static TheoryData<string> Bodies => new() { "sdk", "example" };

    [Theory]
    [MemberData(nameof(Bodies))]
    public void TheReplacementBodyChecksBuild46sGatesBeforeTheLeadPokemon(string body)
    {
        var native = Native.Value;
        var layout = Layout(followersSelectable: false);
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
            if (body == "sdk")
            {
                game.Followers.Enable();
            }
            else
            {
                BindExample(game);
            }
        });
        Assert.Empty(session.Errors);

        List<string> Run(uint objectsOff, uint species, uint boundFlag, uint setFlag)
        {
            (native.Seen[0], native.Seen[1], native.Seen[2], native.Seen[3]) = (objectsOff, species, boundFlag, setFlag);
            native.Log.Clear();
            Threads.Run(() => native.Function(P + "UpdateFollowingPokemon")(new RecompContext { R13 = 0x03007E00 }));
            return [.. native.Log];
        }

        // OW_POKEMON_OBJECT_EVENTS FALSE: removed before anything else is asked
        Assert.Equal(["config 4461", "remove"], Run(objectsOff: 1, species: 25, boundFlag: 0, setFlag: 0));
        // B_FLAG_FOLLOWERS_DISABLED bound to a flag that is set
        Assert.Equal(["config 4461", $"binding {FollowersDisabledSlot}", $"flag {DisableFlag}", "remove"], Run(0, 25, DisableFlag, DisableFlag));
        // Bound but clear, then unbound (FlagGet(0), as the game calls it): the lead is asked for; a 32-bit species is passed whole
        Assert.Equal(["config 4461", $"binding {FollowersDisabledSlot}", $"flag {DisableFlag}", "info", "graphics 65561", "remove"], Run(0, 0x10019, DisableFlag, 0));
        Assert.Equal(["config 4461", $"binding {FollowersDisabledSlot}", "flag 0", "info", "remove"], Run(0, 0, 0, 0));
    }

    [Fact]
    public void Build46EnablesFollowersThroughItsRunTimeOptionAndKeepsTheGamesBody()
    {
        var native = Native.Value;
        GamePokemonFollowers? followers = null;
        using var session = ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = SdkTestHost.Attach(ModApiMod.For(mod), Layout(followersSelectable: true), native.Binding, false);
            Assert.True(game.Config.IsSelectable("OW_FOLLOWERS_ENABLED"));
            game.Followers.Enable();
            followers = game.Followers;
        });
        Assert.Empty(session.Errors);
        Assert.NotNull(followers);

        // No replacement: the game's own body runs (here the fixture's), with its own gates
        native.Log.Clear();
        Threads.Run(() => native.Function(P + "UpdateFollowingPokemon")(new RecompContext { R13 = 0x03007E00 }));
        Assert.Equal(["compiled out", "remove"], native.Log);

        // Remove asks the game
        native.Log.Clear();
        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, followers!.Remove);
        Assert.Equal(["remove"], native.Log);
    }

    [Fact]
    public void TheExampleRequiresTheOptionsItReads()
    {
        var game = SdkTestHost.Game(TestMods.C, Layout(followersSelectable: true), Native.Value.Binding, false);
        var example = ModRequirements.FromManifest(File.ReadAllBytes(Path.Combine(ExampleRoot, "mod.json")));
        foreach (string option in (string[])["OW_POKEMON_OBJECT_EVENTS", "B_FLAG_FOLLOWERS_DISABLED"])
        {
            var needed = game.Config.RequirementsFor(option);
            Assert.All(needed.Functions, f => Assert.Contains(example.Functions, p => p.ToString() == f.ToString()));
            Assert.All(needed.Constants, c => Assert.Contains(c, example.Constants));
        }
    }

    // The follower example as built (mods/emerald-expansion/sdk-examples/follower-pokemon-sdk), bound to this game the way its Load
    // binds the running one. Its Load attaches through the loaded game assembly, which a test process with several fixture games
    // does not have, so the test calls the private Bind that Load calls.
    private static void BindExample(ExpansionGame game)
    {
        var assembly = Assembly.LoadFrom(Path.Combine(ExampleRoot, "bin", Metadata("SdkExamplesConfiguration"), "net10.0", "follower-pokemon-sdk.dll"));
        var mod = Activator.CreateInstance(assembly.GetType("FollowerPokemonSdk.FollowerPokemonSdkMod", throwOnError: true)!)!;
        var bind = mod.GetType().GetMethod("Bind", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The follower example has no Bind(ExpansionGame).");
        bind.Invoke(mod, [game]);
    }

    private static string ExampleRoot => Path.Combine(Metadata("SdkExamples"), "follower-pokemon-sdk");

    private static string Metadata(string key) => typeof(FollowerTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == key).Value!;
}
