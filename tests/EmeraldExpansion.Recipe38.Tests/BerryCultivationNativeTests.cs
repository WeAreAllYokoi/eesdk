using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;
using ADMG101.Modding.Binding;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string BerryCultivationFeature = "berries/cultivation";

    // Real native cultivation on isolated controlled memory: the SDK actions call the prepared transactions, and growth runs
    // through the prepared BerryTreeTimeUpdate. Random32 is replaced only to choose the native algorithm's random draws.
    // Not covered here: sprite/palette output, the tree script with its messages, the pest battle and map-object marks.
    private static void VerifyBerryCultivation(ExpansionGame first, ExpansionGame second, GameAssemblyBinding binding, GuestContext context, uint save1)
    {
        Assert.False(Relocations.IsFrozen); // settings are selected before scenes start
        var descriptor = first.Layout.Descriptor;
        uint Call(string name, params uint[] args) => first.Functions.Call(context, name, args).Value;
        uint Named(string name)
        {
            Assert.True(descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint Count(string item) => Call("CountTotalItemQuantityInBag", Named(item));
        uint Var(string name) => first.Vars.Get(context, checked((ushort)Named(name)));
        uint PlantedStat() => Call("GetGameStat", Named("GAME_STAT_PLANTED_BERRIES"));
        void Give(string item, uint count) => Assert.NotEqual(0u, Call("AddBagItem", Named(item), count));
        uint save2Pointer = first.Symbols.Address("gSaveBlock2Ptr");
        if (Memory.Read32(save2Pointer) == 0)
            Memory.Write32(save2Pointer, NativeMemory.Allocate(descriptor.Struct("SaveBlock2").Size, "berry-proof-saveblock2"));
        Assert.Equal(save1, Memory.Read32(first.Symbols.Address("gSaveBlock1Ptr")));
        // Bag pockets allocate from the game heap, as in the other native fixtures.
        uint heap = NativeMemory.Allocate(0x40000, "berry-proof-heap"); Call("InitHeap", heap, 0x40000);

        // The SDK actions require an idle field: overworld callback, no script, unlocked controls, no battle.
        uint callback2 = first.Symbols.Address("gMain") + (uint)descriptor.Struct("Main")["callback2"].Offset;
        uint previousCallback = Memory.Read32(callback2);
        RecompFunc oldRandom = binding.PatchSlot("Random32");
        uint randomValue = 0xFFFFFFFF; // Random() = 0xFFFF: 65535 % 100 = 35, so no weeds, pests or mutation unless chosen
        try
        {
            binding.PatchSlot("Random32") = call => call.R0 = randomValue;
            Memory.Write32(callback2, first.Symbols.Address("CB2_Overworld") | 1u);
            Call("ScriptContext_Init");
            Call("UnlockPlayerFieldControls");
            Assert.True(first.IsFieldIdle(context));
            Call("SetBagItemsPointers");
            Call("ClearBerryTrees");
            var berries = first.Berries;

            // Every control keeps its source default.
            foreach (var policy in new[] { "OW_BERRY_MOISTURE", "OW_BERRY_ALWAYS_WATERABLE", "OW_BERRY_MULCH_USAGE",
                "OW_BERRY_WEEDS", "OW_BERRY_PESTS", "OW_BERRY_SIX_STAGES", "OW_BERRY_IMMORTAL" })
                Assert.False(first.FeaturePolicies.Default(context, policy));
            Assert.Equal(Named("GEN_3"), first.Config.Default(context, "OW_BERRY_GROWTH_RATE"));
            Assert.Equal(Named("GEN_3"), first.Config.Default(context, "OW_BERRY_YIELD_RATE"));
            Assert.Equal(Named("GEN_6_ORAS"), first.Config.Default(context, "OW_BERRY_DRAIN_RATE"));
            Assert.Equal(25u, first.Config.Default(context, "OW_BERRY_MUTATION_CHANCE"));
            Assert.Equal(Named("GEN_6_ORAS"), first.Config.Default(context, "OW_BERRY_COLORS"));
            uint cheri = Named("BERRY_ID_CHERI"), chesto = Named("BERRY_ID_CHESTO");
            Assert.Equal(12u, Call("ADMG_GetBerryGrowthHours", cheri)); // GROWTH_DURATION(12, 12, 18, 24, 16, 24)
            Assert.Equal((3u, 2u), (Call("ADMG_GetBerryMaxYield", cheri), Call("ADMG_GetBerryMinYield", cheri))); // YIELD_RATE(3,5,15,20)/(2,2,4,4)

            // Planting takes one berry from the bag and counts the planting once, through the same transaction as the tree script.
            Give("ITEM_CHERI_BERRY", 2);
            uint cheriBefore = Count("ITEM_CHERI_BERRY"), statBefore = PlantedStat(), dailyBefore = Var("VAR_DAILY_PLANTED_BERRIES");
            var plant = berries.Plant(context, 0, Named("ITEM_CHERI_BERRY"));
            Assert.Equal(BerryActionStatus.Completed, plant.Status);
            Assert.Equal((BerryStage.Planted, cheri, 12 * 60 / 4, 100), (plant.After!.Stage, plant.After!.Berry, plant.After!.MinutesUntilNextStage, plant.After!.Moisture));
            Assert.Equal((cheriBefore - 1, statBefore + 1, dailyBefore + 1), (Count("ITEM_CHERI_BERRY"), PlantedStat(), Var("VAR_DAILY_PLANTED_BERRIES")));
            // Refusals change nothing.
            Assert.Equal(BerryActionStatus.PlotOccupied, berries.Plant(context, 0, Named("ITEM_CHERI_BERRY")).Status);
            Assert.Equal(BerryActionStatus.NotABerry, berries.Plant(context, 1, Named("ITEM_POTION")).Status);
            Assert.Equal(BerryActionStatus.NotInBag, berries.Plant(context, 1, Named("ITEM_LUM_BERRY")).Status);
            Assert.Equal(BerryActionStatus.InvalidTree, berries.CanWater(context, berries.TreeCount));
            Assert.Equal((cheriBefore - 1, statBefore + 1, dailyBefore + 1), (Count("ITEM_CHERI_BERRY"), PlantedStat(), Var("VAR_DAILY_PLANTED_BERRIES")));
            Assert.Equal(BerryStage.NoBerry, berries.Inspect(context, 1).Stage);

            // Watering needs the Wailmer Pail; without moisture each stage is watered once (one bit per stage).
            Assert.Equal(BerryActionStatus.NoWailmerPail, berries.Water(context, 0).Status);
            Give("ITEM_WAILMER_PAIL", 1);
            Assert.Equal(BerryActionStatus.NotWaterable, berries.Water(context, 1).Status);
            for (int stage = 0; stage < 4; stage++)
            {
                var water = berries.Water(context, 0);
                Assert.Equal(BerryActionStatus.Completed, water.Status);
                Assert.Equal(water.Before.Watered | (1 << Math.Min(stage, 3)), water.After!.Watered);
                Call("BerryTreeTimeUpdate", (uint)(12 * 60 / 4)); // the native time update grows it one stage
            }
            // All four stages watered: Cheri's Generation 3 harvest is its maximum, decided as it left flowering.
            var ripe = berries.Inspect(context, 0);
            Assert.Equal((BerryStage.Berries, 3, 15), (ripe.Stage, ripe.Yield, ripe.Watered));
            Assert.Equal(BerryActionStatus.NotWaterable, berries.CanWater(context, 0));
            uint pickedBefore = Var("VAR_DAILY_PICKED_BERRIES");
            var harvest = berries.Harvest(context, 0);
            Assert.Equal((BerryActionStatus.Completed, Named("ITEM_CHERI_BERRY"), 3, 0u), (harvest.Status, harvest.BerryItem, harvest.Count, harvest.MutationItem));
            Assert.Equal(cheriBefore - 1 + 3, Count("ITEM_CHERI_BERRY"));
            Assert.Equal(pickedBefore + 3, Var("VAR_DAILY_PICKED_BERRIES")); // berries, not the item ID
            Assert.Equal(BerryStage.NoBerry, harvest.After!.Stage);
            Assert.Equal(BerryActionStatus.NotRipe, berries.Harvest(context, 0).Status);
            Assert.Equal(cheriBefore + 2, Count("ITEM_CHERI_BERRY"));

            // Presets: Omega Ruby and Alpha Sapphire growth and harvests, six stages.
            first.Config.ConfigureNamed("OW_BERRY_GROWTH_RATE", "GEN_6_ORAS");
            first.Config.ConfigureNamed("OW_BERRY_YIELD_RATE", "GEN_6_ORAS");
            first.Config.Configure("OW_BERRY_SIX_STAGES", 1u);
            Assert.Equal((16u, 20u, 4u), (Call("ADMG_GetBerryGrowthHours", cheri), Call("ADMG_GetBerryMaxYield", cheri), Call("ADMG_GetBerryMinYield", cheri)));
            Assert.Equal(BerryActionStatus.Completed, berries.Plant(context, 1, Named("ITEM_CHERI_BERRY")).Status);
            int stageMinutes = 16 * 60 / 6;
            Assert.Equal(stageMinutes, berries.Inspect(context, 1).MinutesUntilNextStage);
            var seen = new List<BerryStage>();
            for (int step = 0; step < 6; step++)
            {
                Call("BerryTreeTimeUpdate", (uint)stageMinutes);
                seen.Add(berries.Inspect(context, 1).Stage);
            }
            Assert.Equal([BerryStage.Sprouted, BerryStage.Taller, BerryStage.Trunk, BerryStage.Budding, BerryStage.Berries, BerryStage.Berries], seen);
            Assert.Equal(4, berries.Inspect(context, 1).Yield); // never watered: exactly the ORAS minimum
            // Ripe berries fall four stages after ripening (160 minutes have passed), then the plant regrows from the sprout.
            Call("BerryTreeTimeUpdate", (uint)(stageMinutes * 3));
            var regrown = berries.Inspect(context, 1);
            Assert.Equal((BerryStage.Sprouted, 1, 0), (regrown.Stage, regrown.RegrowthCount, regrown.Yield));
            first.Config.Configure("OW_BERRY_IMMORTAL", 1u);
            for (int step = 0; step < 5; step++) Call("BerryTreeTimeUpdate", (uint)stageMinutes);
            Assert.Equal(BerryStage.Berries, berries.Inspect(context, 1).Stage);
            Call("BerryTreeTimeUpdate", (uint)(stageMinutes * 100)); // immortal: ripe berries stay until picked
            Assert.Equal(BerryStage.Berries, berries.Inspect(context, 1).Stage);
            first.Config.Configure("OW_BERRY_IMMORTAL", 0u);
            Call("BerryTreeTimeUpdate", (uint)(stageMinutes * 71)); // left far too long: the tree withers away
            Assert.Equal(BerryStage.NoBerry, berries.Inspect(context, 1).Stage);
            first.Config.Configure("OW_BERRY_SIX_STAGES", 0u);
            first.Config.ConfigureNamed("OW_BERRY_GROWTH_RATE", "GEN_3");
            first.Config.ConfigureNamed("OW_BERRY_YIELD_RATE", "GEN_3");

            // Soil moisture: planted soil is wet, ORAS soil drains 25 an hour, and only dry soil can be watered.
            first.Config.Configure("OW_BERRY_MOISTURE", 1u);
            Assert.Equal(BerryActionStatus.Completed, berries.Plant(context, 2, Named("ITEM_CHERI_BERRY")).Status);
            Assert.Equal(BerryActionStatus.SoilNotDry, berries.Water(context, 2).Status);
            Call("BerryTreeTimeUpdate", 60);
            Assert.Equal(75, berries.Inspect(context, 2).Moisture);
            first.Config.ConfigureNamed("OW_BERRY_DRAIN_RATE", "GEN_6_XY");
            Call("BerryTreeTimeUpdate", 60);
            Assert.Equal(71, berries.Inspect(context, 2).Moisture); // X and Y: 4 an hour
            first.Config.ConfigureNamed("OW_BERRY_DRAIN_RATE", "GEN_6_ORAS");
            Call("BerryTreeTimeUpdate", 180); // 71, 46, 21, then dry
            var dry = berries.Inspect(context, 2);
            Assert.Equal(0, dry.Moisture);
            var watered = berries.Water(context, 2);
            Assert.Equal(BerryActionStatus.Completed, watered.Status);
            Assert.Equal(100, watered.After!.Moisture);
            Assert.Equal((dry.Yield + 1, 0), (watered.After!.Yield, watered.After!.Watered)); // Cheri's water bonus: 10 tenths make one Berry, with none left over
            first.Config.Configure("OW_BERRY_ALWAYS_WATERABLE", 1u);
            Call("BerryTreeTimeUpdate", 60);
            Assert.Equal(BerryActionStatus.Completed, berries.Water(context, 2).Status); // wet soil can be watered
            first.Config.Configure("OW_BERRY_ALWAYS_WATERABLE", 0u);
            first.Config.Configure("OW_BERRY_MOISTURE", 0u);

            // Pests with weeds off: the pest control is independent (the source checked the weeds switch).
            Call("RemoveBerryTree", 2);
            Assert.Equal(BerryActionStatus.Completed, berries.Plant(context, 2, Named("ITEM_CHERI_BERRY")).Status);
            Call("BerryTreeTimeUpdate", (uint)(12 * 60 / 4)); // sprouted: pests come only after planting
            first.Config.Configure("OW_BERRY_PESTS", 1u);
            randomValue = 0; // Random() = 0 < 15%: the two-hourly checks succeed
            Call("BerryTreeTimeUpdate", 120);
            var pests = berries.Inspect(context, 2);
            Assert.Equal((true, false), (pests.Pests, pests.Weeds));
            Assert.Equal(Named("SPECIES_LEDYBA"), berries.PestSpecies(context, cheri)); // red berry
            // The facing-object route needs a loaded map and player; here only the checks before it run.
            Assert.Equal(Named("ADMG_BERRY_PEST_INVALID_TREE"), Call("ADMG_StartBerryPestInteraction", (uint)berries.TreeCount));
            Assert.Equal(Named("ADMG_BERRY_PEST_IDLE"), Call("ADMG_GetBerryPestInteractionState"));
            first.Config.Configure("OW_BERRY_PESTS", 0u);
            Assert.Equal(Named("ADMG_BERRY_PEST_DISABLED"), Call("ADMG_StartBerryPestInteraction", 2));
            Assert.True(berries.Inspect(context, 2).Pests); // turning the control off keeps the tree's state

            // Weeds alone, then pulling them adds Cheri's weeding bonus (10 points: one berry without moisture).
            Assert.Equal(BerryActionStatus.WeedsDisabled, berries.PullWeeds(context, 2).Status);
            first.Config.Configure("OW_BERRY_WEEDS", 1u);
            Call("BerryTreeTimeUpdate", 120);
            Assert.True(berries.Inspect(context, 2).Weeds);
            randomValue = 0xFFFFFFFF;
            var weeded = berries.PullWeeds(context, 2);
            Assert.Equal(BerryActionStatus.Completed, weeded.Status);
            Assert.Equal((false, weeded.Before.Yield + 1), (weeded.After!.Weeds, weeded.After!.Yield));
            Assert.Equal(BerryActionStatus.NoWeeds, berries.PullWeeds(context, 2).Status);
            first.Config.Configure("OW_BERRY_WEEDS", 0u);

            // Colors: Chesto is purple in X and Y (Illumise pests) and blue in Omega Ruby and Alpha Sapphire (Volbeat).
            Assert.Equal(Named("SPECIES_VOLBEAT"), berries.PestSpecies(context, chesto));
            first.Config.ConfigureNamed("OW_BERRY_COLORS", "GEN_6_XY");
            Assert.Equal(Named("SPECIES_ILLUMISE"), berries.PestSpecies(context, chesto));
            first.Config.ConfigureNamed("OW_BERRY_COLORS", "GEN_6_ORAS");

            // Mulch: refused while off (and described as unsuitable), then scattered from the bag on empty soil.
            uint unsuitable = Call("GetItemDescription", Named("ITEM_GROWTH_MULCH"));
            Give("ITEM_GROWTH_MULCH", 1);
            Assert.Equal(BerryActionStatus.MulchDisabled, berries.ApplyMulch(context, 3, Named("ITEM_GROWTH_MULCH")).Status);
            first.Config.Configure("OW_BERRY_MULCH_USAGE", 1u);
            Assert.NotEqual(unsuitable, Call("GetItemDescription", Named("ITEM_GROWTH_MULCH")));
            Assert.Equal(BerryActionStatus.NotMulch, berries.ApplyMulch(context, 3, Named("ITEM_CHERI_BERRY")).Status);
            Assert.Equal(BerryActionStatus.PlotOccupied, berries.ApplyMulch(context, 2, Named("ITEM_GROWTH_MULCH")).Status);
            uint mulchBefore = Count("ITEM_GROWTH_MULCH");
            var mulched = berries.ApplyMulch(context, 3, Named("ITEM_GROWTH_MULCH"));
            Assert.Equal((BerryActionStatus.Completed, Named("ITEM_GROWTH_MULCH")), (mulched.Status, mulched.After!.MulchItem));
            Assert.Equal(mulchBefore - 1, Count("ITEM_GROWTH_MULCH"));
            Assert.Equal(BerryActionStatus.Completed, berries.Plant(context, 3, Named("ITEM_CHERI_BERRY")).Status);
            Assert.Equal(12 * 60 / 4 / 4 * 3, berries.Inspect(context, 3).MinutesUntilNextStage); // Growth Mulch: three quarters
            first.Config.Configure("OW_BERRY_MULCH_USAGE", 0u);
            Assert.Equal(unsuitable, Call("GetItemDescription", Named("ITEM_GROWTH_MULCH")));

            // A second mod reads the same native selections.
            Assert.False((second.Config.Current(context, "OW_BERRY_MULCH_USAGE") != 0));
            Assert.Equal(Named("GEN_6_ORAS"), second.Config.Current(context, "OW_BERRY_COLORS"));
        }
        finally
        {
            binding.PatchSlot("Random32") = oldRandom;
            Memory.Write32(callback2, previousCallback);
        }
    }
}
