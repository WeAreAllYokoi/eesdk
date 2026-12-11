using System.Text.Json.Nodes;
using ADMG101.GameState;
using ADMG101.ModApi.Content;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

public sealed class TrainerScalingTests
{
    // _TrainerBattleParameter is packed, so its opponent IDs are unaligned: write them a byte at a time, as the game does
    private static void WritePacked32(uint address, uint value)
    {
        for (int i = 0; i < 4; i++) Memory.Write8(address + (uint)i, (byte)(value >> (8 * i)));
    }

    [Fact]
    public void TargetLevelAndKeptSlotsFollowTheRulesAndClamp()
    {
        Assert.Equal(15, TrainerScaling.ComputeTargetLevel([10, 15, 12], LevelRule.PlayerHighest, 0, 100));
        Assert.Equal(18, TrainerScaling.ComputeTargetLevel([10, 15, 12], LevelRule.PlayerHighest, 3, 100));
        Assert.Equal(100, TrainerScaling.ComputeTargetLevel([98, 95], LevelRule.PlayerHighest, 10, 100));
        Assert.Equal(1, TrainerScaling.ComputeTargetLevel([3, 5], LevelRule.PlayerHighest, -10, 100));

        // Average of [10, 11] = 10.5 -> rounds to nearest (11).
        Assert.Equal(11, TrainerScaling.ComputeTargetLevel([10, 11], LevelRule.PlayerAverage, 0, 100));
        Assert.Equal(9, TrainerScaling.ComputeTargetLevel([10, 11], LevelRule.PlayerAverage, -2, 100));

        // 6 against 2 keeps slots 0 and 5; 6 against 1 keeps slot 5; 3 against 5 keeps all 3.
        Assert.Equal([0, 5], TrainerScaling.SelectKeptSlots(6, 2));
        Assert.Equal([5], TrainerScaling.SelectKeptSlots(6, 1));
        Assert.Equal([5], TrainerScaling.SelectKeptSlots(6, 0));
        Assert.Equal([0, 1, 2, 5], TrainerScaling.SelectKeptSlots(6, 4));
        Assert.Equal([0, 1, 2], TrainerScaling.SelectKeptSlots(3, 5));
    }

    [Fact]
    public void HookScalesLevelsAndPartySizeInMemoryAndLeavesOthersAlone()
    {
        const string fixture = "trainer_scaling_hook_fixture";
        string[] names = ["CreateNPCTrainerPartyFromTrainer", "CalculateMonStats", "ZeroMonData"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root =>
        {
            root["functions"]!["CreateNPCTrainerPartyFromTrainer"] = TestDescriptors.Prototype("(ptr,ptr)->void");
            root["functions"]!["CalculateMonStats"] = TestDescriptors.Prototype("(ptr)->void");
            root["functions"]!["ZeroMonData"] = TestDescriptors.Prototype("(ptr)->void");
            FixtureFunctionAliases.Add(root, fixture, names);
        }));

        int monSize = layout.Struct("Pokemon").Size;
        int speciesSize = layout.Struct("SpeciesInfo").Size;
        uint maxHpOffset = (uint)layout.Struct("Pokemon")["maxHP"].Offset;

        const uint partiesAddr = 0x02024000;
        const uint partiesCountAddr = 0x02025000;
        const uint battleParamsAddr = 0x02025100;
        const uint speciesInfoAddr = 0x09750000;
        const uint expTablesAddr = 0x09760000;
        const uint countsAddr = 0x09740000;
        const uint addedTrainersAddr = 0x09700000;
        const uint baseTrainersAddr = 0x09720000;

        var trainerKind = ExpansionContent.Kinds(layout.Descriptor).Single(k => k.Name == ExpansionContent.Trainers);
        int trainerStride = layout.Struct(trainerKind.RowStruct!).Size;
        uint tableRows = trainerKind.AddedRowsOnly ? 1 : trainerKind.FirstAdded;
        uint tableSize = tableRows * (uint)trainerKind.Copies * (uint)trainerStride;
        var relocatable = new List<(string Name, uint Address, uint Size)>
        {
            (trainerKind.Table!, addedTrainersAddr, tableSize),
        };
        if (trainerKind.BaseTable is { } baseTable)
        {
            relocatable.Add((baseTable, baseTrainersAddr, trainerKind.BaseTableRows * (uint)trainerKind.Copies * (uint)trainerStride));
        }

        var functions = new (string Name, uint Address, string Body)[]
        {
            ("CreateNPCTrainerPartyFromTrainer", 0x081DC000, ""),
            ("CalculateMonStats", 0x081DC010, $"AGBModern.Memory.Write16(ctx.R0 + {maxHpOffset}u, 777);"),
            ("ZeroMonData", 0x081DC020, $"for (uint i = 0; i < {(uint)monSize}u; i++) AGBModern.Memory.Write8(ctx.R0 + i, 0);"),
        };
        var symbols = new List<(string Name, uint Address)>
        {
            ("gParties", partiesAddr),
            ("gPartiesCount", partiesCountAddr),
            ("gTrainerBattleParameter", battleParamsAddr),
            ("gSpeciesInfo", speciesInfoAddr),
            ("gExperienceTables", expTablesAddr),
            ("gADMG_RegistryCounts", countsAddr),
        };
        // game.Species needs every table of the SDK's data feature to exist; the others are only placed, never read here
        string[] otherDataTables = ["gMovesInfo", "gItemsInfo", "gAbilitiesInfo", "gTypesInfo", "gNaturesInfo", "gWildMonHeaders",
            "gBattleMoveEffects", "gTypeEffectivenessTable"];
        symbols.AddRange(otherDataTables.Select((name, i) => (name, 0x09780000u + (uint)i * 0x1000u)));
        symbols.AddRange(relocatable.Select(r => (r.Name, r.Address)));

        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(
            symbols,
            functions.Select(f => (FixtureFunctionAliases.Prefix(fixture) + f.Name, f.Address, f.Body))));

        Relocations.Reset();
        ContentRegistry.Reset();
        try
        {
            var countsLayout = layout.Struct("ADMG_RegistryCounts");
            Guest.U32(countsAddr + (uint)countsLayout[trainerKind.CountField].Offset, trainerKind.AddedRowsOnly ? 0 : trainerKind.FirstAdded);
            Relocations.Register([.. relocatable], [], (_, _) => { });
            var text = layout.StateLayout!.Text;
            var registry = new ContentRegistry(layout.Descriptor, new GameSymbols(native.Binding, layout.Descriptor), [trainerKind],
                value => text.Encode(value, value.Length + 1, value.Length), _ => { });
            registry.Install(null);

            ExpansionGame? game = null;
            using var session = ModSession.Load(ModLoadFailurePolicy.StopGame,
                mod => game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
            Assert.Empty(session.Errors);

            var roxanne = ContentRef.Base("TRAINER_ROXANNE_1");
            uint roxanneId = (uint)layout.Ids.Trainers["TRAINER_ROXANNE_1"];
            uint brawlyId = roxanneId + 1;
            var brawly = ContentRef.Of(brawlyId);
            uint unscaledId = roxanneId + 2;

            // Calling twice replaces the earlier rule.
            TrainerScaling.Scale(game!, roxanne, new PartyScaling(LevelRule.PlayerHighest, LevelOffset: 99));
            TrainerScaling.Scale(game!, roxanne, new PartyScaling(LevelRule.PlayerHighest, LevelOffset: 2, MatchPartySize: true));
            TrainerScaling.Scale(game!, brawly, new PartyScaling(LevelRule.PlayerAverage, LevelOffset: -1));

            Relocations.Freeze();
            Assert.Throws<InvalidOperationException>(() => TrainerScaling.Scale(game!, roxanne, new PartyScaling(LevelRule.Unchanged)));

            StateLayout state = layout.StateLayout!;
            int playerIdx = checked((int)layout.Constant("B_TRAINER_PLAYER"));
            int oppAIdx = checked((int)layout.Constant("B_TRAINER_OPPONENT_A"));
            int oppBIdx = checked((int)layout.Constant("B_TRAINER_OPPONENT_B"));
            int partyCapacity = layout.Table("gParties").Dimensions[1];
            uint PartyAddr(int side) => partiesAddr + (uint)(side * partyCapacity * monSize);

            void WriteBytes(uint addr, byte[] bytes)
            {
                for (int i = 0; i < bytes.Length; i++) Memory.Write8(addr + (uint)i, bytes[i]);
            }

            uint isEggOffset = (uint)(layout.Struct("Pokemon")["box"].Offset + layout.Struct("BoxPokemon")["isEgg"].Offset);

            byte[] MakeMon(ushort species, byte level, ushort hp, bool isEgg = false)
            {
                byte[] raw = SyntheticPokemon.Party(state, 24024, 0x5DD8, mon =>
                {
                    mon.Sub(0, "bf0_species", species);
                    mon.PartyU8("mon_level", level);
                    mon.PartyU16("mon_hp", hp);
                    mon.PartyU16("mon_maxHP", 50);
                });
                var record = PokemonRecord.Decode(state, raw);
                record.Experience = 100;
                byte[] encoded = record.Encode();
                if (isEgg) encoded[isEggOffset] = 1;
                return encoded;
            }

            // Species 1 (growthRate 1), Species 2 (growthRate 2), Species 3 (invalid growthRate 3).
            uint growthOffset = (uint)layout.Struct("SpeciesInfo")["growthRate"].Offset;
            Guest.Bytes(speciesInfoAddr + 1u * (uint)speciesSize + growthOffset, [1]);
            Guest.Bytes(speciesInfoAddr + 2u * (uint)speciesSize + growthOffset, [2]);
            Guest.Bytes(speciesInfoAddr + 3u * (uint)speciesSize + growthOffset, [3]);

            int levelCount = checked((int)layout.Constant("MAX_LEVEL")) + 1;
            Guest.U32(expTablesAddr + (1u * (uint)levelCount + 0u) * 4u, 0u);
            Guest.U32(expTablesAddr + (1u * (uint)levelCount + 1u) * 4u, 1u);
            Guest.U32(expTablesAddr + (1u * (uint)levelCount + 14u) * 4u, 14000u);
            Guest.U32(expTablesAddr + (1u * (uint)levelCount + 15u) * 4u, 15151u);
            Guest.U32(expTablesAddr + (1u * (uint)levelCount + 21u) * 4u, 21000u);
            Guest.U32(expTablesAddr + (1u * (uint)levelCount + 22u) * 4u, 22222u);

            Guest.U32(expTablesAddr + (2u * (uint)levelCount + 0u) * 4u, 0u);
            Guest.U32(expTablesAddr + (2u * (uint)levelCount + 1u) * 4u, 1u);
            Guest.U32(expTablesAddr + (2u * (uint)levelCount + 21u) * 4u, 31000u);
            Guest.U32(expTablesAddr + (2u * (uint)levelCount + 22u) * 4u, 33333u);

            Guest.U32(expTablesAddr + (3u * (uint)levelCount + 1u) * 4u, 99u);

            // Player party: slot 0 Lv12 HP 20, slot 1 Lv20 HP 20, slot 2 Lv50 HP 0 (fainted), slot 3 Lv40 Egg, slot 4 Lv60 Bad Egg.
            uint playerBase = PartyAddr(playerIdx);
            WriteBytes(playerBase + 0u * (uint)monSize, MakeMon(1, 12, 20));
            WriteBytes(playerBase + 1u * (uint)monSize, MakeMon(1, 20, 20));
            WriteBytes(playerBase + 2u * (uint)monSize, MakeMon(1, 50, 0));
            WriteBytes(playerBase + 3u * (uint)monSize, MakeMon(1, 40, 20, isEgg: true));
            byte[] badEgg = MakeMon(1, 60, 20);
            badEgg[state["box_secure"] + 5] ^= 0x42;
            WriteBytes(playerBase + 4u * (uint)monSize, badEgg);
            Memory.Write8(partiesCountAddr + (uint)playerIdx, 5);

            // Opponent A: 6 mons (slot 0 = species 1, slots 1-4 = species 1, slot 5 ace = species 2).
            uint oppABase = PartyAddr(oppAIdx);
            for (int i = 0; i < 5; i++) WriteBytes(oppABase + (uint)(i * monSize), MakeMon(1, 10, 30));
            WriteBytes(oppABase + 5u * (uint)monSize, MakeMon(2, 15, 30));
            // As in the game, the new party isn't counted yet when CreateNPCTrainerPartyFromTrainer returns
            Memory.Write8(partiesCountAddr + (uint)oppAIdx, 0);

            uint oppAOffset = (uint)layout.Struct("_TrainerBattleParameter")["opponentA"].Offset;
            uint oppBOffset = (uint)layout.Struct("_TrainerBattleParameter")["opponentB"].Offset;
            WritePacked32(battleParamsAddr + oppAOffset, roxanneId);
            WritePacked32(battleParamsAddr + oppBOffset, brawlyId);

            Threads.InContext(new RecompContext { R13 = 0x03007E00 }, context =>
            {
                // Scale Opponent A (Roxanne): MatchPartySize 6 -> 2 (keeps slot 0 and ace slot 5 -> moved to slot 1),
                // level = max(12, 20) + 2 = 22.
                game!.Functions.Call(context, "CreateNPCTrainerPartyFromTrainer", oppABase, 0);
                Assert.Equal(2, game.EnemyParty.Count);
                Assert.Equal(1, game.EnemyParty[0].Species);
                Assert.Equal(22222u, game.EnemyParty[0].Record.Experience);
                Assert.Equal(777, game.EnemyParty[0].MaxHp);
                Assert.Equal(2, game.EnemyParty[1].Species);
                Assert.Equal(33333u, game.EnemyParty[1].Record.Experience);
                Assert.Equal(777, game.EnemyParty[1].MaxHp);
                // Removed slots 2..5 were zeroed.
                for (int slot = 2; slot < 6; slot++) Assert.False(game.EnemyParty.Read(slot).HasSpecies);

                // Scale Opponent B (Brawly): average(12, 20) - 1 = 16 - 1 = 15.
                uint oppBBase = PartyAddr(oppBIdx);
                WriteBytes(oppBBase, MakeMon(1, 10, 30));
                Memory.Write8(partiesCountAddr + (uint)oppBIdx, 0);
                game.Functions.Call(context, "CreateNPCTrainerPartyFromTrainer", oppBBase, 0);
                var oppBParty = new World.Party(game, oppBIdx, "gParties[B_TRAINER_OPPONENT_B]");
                Assert.Equal(15151u, oppBParty.Read(0).Record.Experience);
                Assert.Equal(777, oppBParty.Read(0).MaxHp);

                // Unscaled trainer is untouched.
                WritePacked32(battleParamsAddr + oppAOffset, unscaledId);
                WriteBytes(oppABase, MakeMon(1, 10, 30));
                Memory.Write8(partiesCountAddr + (uint)oppAIdx, 0);
                game!.Functions.Call(context, "CreateNPCTrainerPartyFromTrainer", oppABase, 0);
                Assert.Equal(100u, game.EnemyParty.Read(0).Record.Experience);
                Assert.Equal(50, game.EnemyParty.Read(0).MaxHp);

                // No able player Pokémon leaves the scaled trainer's party untouched.
                WritePacked32(battleParamsAddr + oppAOffset, roxanneId);
                byte[] playerParty = new byte[6 * monSize];
                for (int i = 0; i < playerParty.Length; i++) playerParty[i] = Memory.Read8(playerBase + (uint)i);
                for (int i = 0; i < playerParty.Length; i++) Memory.Write8(playerBase + (uint)i, 0);
                game!.Functions.Call(context, "CreateNPCTrainerPartyFromTrainer", oppABase, 0);
                Assert.Equal(100u, game.EnemyParty.Read(0).Record.Experience);
                Assert.Equal(50, game.EnemyParty.Read(0).MaxHp);
                WriteBytes(playerBase, playerParty);

                // Bad experience row (row[1] != 1) is refused with InvalidDataException.
                WriteBytes(oppABase, MakeMon(3, 10, 30));
                Assert.Throws<InvalidDataException>(() => game.Functions.Call(context, "CreateNPCTrainerPartyFromTrainer", oppABase, 0));
            });
        }
        finally
        {
            Relocations.Reset();
            ContentRegistry.Reset();
        }
    }
}
