using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // random-generation rulesets (GameRandomGeneration), EE_R38_VERIFY_FEATURE=field/random-generation: rulesets
    // defined while mods load, drawn by the game's own GetRandomSpecies/GetRandomItem and its getrandomspecies script command.
    private sealed class RandomRulesets
    {
        public RandomRuleset Pool = null!, Banned = null!, Hoenn = null!, Forms = null!, Bst = null!, Even = null!, Empty = null!, Held = null!, ItemPool = null!;
    }

    private static RandomRulesets? s_randomRulesets;

    private static void ConfigureRandomGeneration(ExpansionGame game)
    {
        var random = game.RandomGeneration;
        uint S(string name) => (uint)game.Ids.Species[name];
        uint I(string name) => (uint)game.Ids.Items[name];
        s_randomRulesets = new RandomRulesets
        {
            Pool = random.DefineSpecies("pool", new SpeciesRuleset { Pool = [new(S("SPECIES_PIKACHU")), new(S("SPECIES_EEVEE"), 3)] }),
            Banned = random.DefineSpecies("banned", new SpeciesRuleset
            {
                Pool = [new(S("SPECIES_PIKACHU")), new(S("SPECIES_EEVEE")), new(S("SPECIES_MEW"))], BannedSpecies = [S("SPECIES_EEVEE")], BanMythical = true,
            }),
            Hoenn = random.DefineSpecies("hoenn", new SpeciesRuleset { HoennDex = true }),
            Forms = random.DefineSpecies("forms", new SpeciesRuleset { Pool = [new(S("SPECIES_ROTOM"))], RandomizeForms = true }),
            Bst = random.DefineSpecies("bst-600", new SpeciesRuleset { Filter = RandomFilter.BaseStatTotal(600, 0) }),
            Even = random.DefineSpecies("even", new SpeciesRuleset
            {
                Pool = [.. Enumerable.Range(1, 40).Select(i => new WeightedId((uint)i))], Filter = RandomFilter.Custom(id => id % 2 == 0),
            }),
            Empty = random.DefineSpecies("empty", new SpeciesRuleset { Pool = [new(S("SPECIES_MEW"))], BanMythical = true }),
            Held = random.DefineItems("held", new ItemRuleset { Filter = RandomFilter.HeldItemsOnly }),
            ItemPool = random.DefineItems("item-pool", new ItemRuleset { Pool = [new(I("ITEM_POTION"), 2), new(I("ITEM_LEFTOVERS"))] }),
        };
    }

    private static void VerifyRandomGenerationRulesets(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        var random = game.RandomGeneration;
        var r = s_randomRulesets ?? throw new InvalidOperationException("The rulesets were not defined while mods loaded.");
        var ctx = scene.Context;
        uint S(string name) => (uint)game.Ids.Species[name];
        uint I(string name) => (uint)game.Ids.Items[name];
        List<uint> Draw(RandomRuleset ruleset, int times) => [.. Enumerable.Range(0, times).Select(_ =>
        {
            var result = random.GenerateSpecies(ctx, ruleset);
            Assert.Equal(RandomGenerationStatus.Generated, result.Status);
            return result.Id;
        })];

        // The options the game receives for the pool ruleset, for failure reports
        uint options = scene.Call("ADMG_GetRandomSpeciesOptions", r.Pool.OptionId);
        string Dump() => options == 0 ? "no options" : $"options 0x{options:X8}: " + string.Join(" ", Enumerable.Range(0, 16).Select(i => Memory.Read8(options + (uint)i).ToString("X2")))
            + $"; pool {string.Join(",", Enumerable.Range(0, 4).Select(i => Memory.Read32(Memory.Read32(options + 4) + (uint)(4 * i))))}; option id {r.Pool.OptionId}; count {random.CountSpecies(ctx, r.Pool)}";
        Assert.True(options != 0 && random.CountSpecies(ctx, r.Pool) == 4, Dump());
        // allowed-species-pools: only pool members, the weighted one drawn more often
        var pool = Draw(r.Pool, 80);
        Assert.All(pool, s => Assert.Contains(s, new[] { S("SPECIES_PIKACHU"), S("SPECIES_EEVEE") }));
        int eevees = pool.Count(s => s == S("SPECIES_EEVEE")), pikachus = pool.Count(s => s == S("SPECIES_PIKACHU"));
        Assert.True(eevees > pikachus && pikachus > 0, $"weights 1:3 drew {pikachus} Pikachu and {eevees} Eevee");
        Assert.Equal(4u, random.CountSpecies(ctx, r.Pool));
        cases.Add(new { feature = "random-generation/allowed-species-pools", draws = 80, pikachus, eevees });

        // banned-species-and-categories: a banned species and a banned category leave one candidate
        Assert.All(Draw(r.Banned, 20), s => Assert.Equal(S("SPECIES_PIKACHU"), s));
        Assert.Equal(1u, random.CountSpecies(ctx, r.Banned));
        var empty = random.GenerateSpecies(ctx, r.Empty);
        Assert.Equal(RandomGenerationStatus.NoEligibleCandidate, empty.Status);
        Assert.Equal(0u, empty.Id);
        cases.Add(new { feature = "random-generation/banned-species-and-categories", bannedLeaves = "SPECIES_PIKACHU", emptyRuleset = empty.Status.ToString() });

        // pokedex-and-form-filters: the Hoenn dex draws Hoenn species; randomized forms draw Rotom's forms
        var hoenn = Draw(r.Hoenn, 30);
        Assert.All(hoenn, s => Assert.NotEqual(0u, scene.Call("SpeciesToHoennPokedexNum", s)));
        var forms = Draw(r.Forms, 40);
        var rotoms = game.Ids.Species.Where(p => p.Key.StartsWith("SPECIES_ROTOM", StringComparison.Ordinal)).Select(p => (uint)p.Value).ToHashSet();
        Assert.All(forms, s => Assert.Contains(s, rotoms));
        Assert.True(forms.Distinct().Count() > 1, "randomized forms drew one form only");
        cases.Add(new { feature = "random-generation/pokedex-and-form-filters", hoennDraws = hoenn.Count, rotomForms = forms.Distinct().Count() });

        // base-stat-and-custom-filters: the game's own BST filter (exactly 600) and a mod's own filter (even IDs)
        var bst = Draw(r.Bst, 20);
        Assert.All(bst, s => Assert.Equal(600u, scene.Call("GetSpeciesBaseStatTotal", s)));
        var even = Draw(r.Even, 30);
        Assert.All(even, s => Assert.Equal(0u, s % 2));
        Assert.Equal(20u, random.CountSpecies(ctx, r.Even));
        cases.Add(new { feature = "random-generation/base-stat-and-custom-filters", bst600 = bst.Distinct().Count(), evenDraws = even.Count });

        // random-held-items: the game's held-item filter and a weighted item pool
        for (int i = 0; i < 20; i++)
        {
            var item = random.GenerateItem(ctx, r.Held);
            Assert.Equal(RandomGenerationStatus.Generated, item.Status);
            Assert.NotEqual(0u, scene.Call("GetItemHoldEffect", item.Id));
            var pooled = random.GenerateItem(ctx, r.ItemPool);
            Assert.Contains(pooled.Id, new[] { I("ITEM_POTION"), I("ITEM_LEFTOVERS") });
        }
        cases.Add(new { feature = "random-generation/random-held-items", draws = 20 });

        // named-generation-rulesets: IDs follow the game's own in sorted key order, and a script draws by that ID
        uint first = scene.Named("RANDOM_SPECIES_OPTIONS_COUNT");
        Assert.True(r.Pool.OptionId >= first);
        string[] keys = ["banned", "bst-600", "empty", "even", "forms", "hoenn", "pool"];
        for (int i = 0; i < keys.Length; i++)
        {
            var ruleset = new[] { r.Banned, r.Bst, r.Empty, r.Even, r.Forms, r.Hoenn, r.Pool }[i];
            Assert.Equal(first + (uint)i, ruleset.OptionId);
        }
        ushort result = checked((ushort)game.Ids.Vars["VAR_RESULT"]);
        var script = new List<byte> { checked((byte)scene.Named("SCR_OP_CALLNATIVE")) };
        script.AddRange(BitConverter.GetBytes((scene.Address("ScrCmd_getrandomspecies") | 1u) + scene.Named("SCRIPT_NATIVE_EFFECTS_OFFSET")));
        foreach (ushort half in new[] { result, (ushort)r.Banned.OptionId, (ushort)0xFFFF, (ushort)0xFFFF }) script.AddRange(BitConverter.GetBytes(half));
        script.Add(checked((byte)scene.Named("SCR_OP_END")));
        uint address = NativeMemory.Allocate(script.Count, "random-generation-test:script");
        try
        {
            for (int i = 0; i < script.Count; i++) Memory.Write8(address + (uint)i, script[i]);
            scene.Call("ScriptContext_SetupScript", address);
            scene.Call("ScriptContext_RunScript");
            Assert.Equal(S("SPECIES_PIKACHU"), scene.Call("VarGet", result));
        }
        finally { NativeMemory.Free(address); }
        var builtIn = random.GenerateSpecies(ctx, random.BuiltIn("SPECIES_GENERATOR_NO_SUPERMONS"));
        Assert.Equal(RandomGenerationStatus.Generated, builtIn.Status); // the game's own (empty) option draws from the national dex
        cases.Add(new { feature = "random-generation/named-generation-rulesets", optionIds = keys.Zip(new[] { r.Banned, r.Bst, r.Empty, r.Even, r.Forms, r.Hoenn, r.Pool }.Select(x => x.OptionId)),
            scriptDraw = "getrandomspecies VAR_RESULT, banned -> SPECIES_PIKACHU", builtIn = builtIn.Id });
    }
}
