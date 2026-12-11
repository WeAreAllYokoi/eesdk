using ADMG101.Modding.Binding;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Values the descriptor does not measure, from the pinned source
    private const uint Status1Freeze = 1u << 5, Status1Frostbite = 1u << 12;          // include/constants/battle.h:169,174
    private const uint MoveEffectFreeze = 4, MoveEffectFrostbite = 7;                  // include/constants/battle_set_effect.h:11,14
    private const uint OverworldWeatherNone = 0, OverworldWeatherFogHorizontal = 6;     // include/constants/weather.h enum OverworldWeather
    private const uint BattleWeatherFog = 1u << 9;                                       // B_WEATHER_FOG, BATTLE_WEATHER_FOG = 9 (battle.h:493,510)
    private const uint StartingStatusWeatherFog = 56;                                    // 57th STARTING_STATUS_DEFINITIONS entry (battle.h:725)

    private sealed record FrostbiteTurn(uint Battler, uint Status1, uint Hp, uint MaxHP, int Damage);

    // battle-mechanics/frostbite: B_USE_FROSTBITE selected through game.Config. The measured data writes land (Ice Beam's
    // secondary effect becomes MOVE_EFFECT_FROSTBITE), then a real wild battle played with keys: the player's Ice Beam inflicts
    // frostbite (its 10% roll forced to 100 by wrapping CalcSecondaryEffectChance, the only fixture change) and the game's own
    // end-turn handler takes 1/16 of the target's max HP (B_BURN_DAMAGE GEN_LATEST) through BattleScript_FrostbiteTurnDmg.
    private static object VerifyFrostbite(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        const string option = "B_USE_FROSTBITE";
        var config = game.Config;
        var descriptor = game.Layout.Descriptor;
        InstallPrivateRegistry(game, binding, output, "frostbite"); // selecting a data option needs the content registries
        Assert.Contains(option, config.FixedOptions);                          // compiled data reads it ...
        Assert.True(config.IsSelectable(option), config.Describe(option).Reason); // ... measured per value
        Assert.True(descriptor.TryGetSection("configVariants", out var variants));
        Assert.True(descriptor.TryGetSection("structs", out var structs));
        var writes = variants.GetProperty("options").GetProperty(option).GetProperty("values").GetProperty("1").EnumerateArray().ToArray();
        Assert.NotEmpty(writes);
        uint iceBeam = (uint)game.Ids.Moves["MOVE_ICE_BEAM"];
        uint MoveEffect(uint move)
        {
            uint table = Relocations.Symbols.Any(s => s.Name == "gMovesInfo") ? Relocations.AddressOf("gMovesInfo") : game.Symbols.Address("gMovesInfo");
            uint row = table + move * (uint)game.Layout.Struct("MoveInfo").Size;
            Assert.True(game.Layout.Access("MoveInfo", "numAdditionalEffects").ReadUInt(row) > 0);
            return game.Layout.Access("AdditionalEffect", "moveEffect").ReadUInt(game.Layout.Access("MoveInfo", "additionalEffects").ReadUInt(row));
        }
        uint compiledEffect = MoveEffect(iceBeam);
        Assert.Equal(MoveEffectFreeze, compiledEffect); // the source default: Ice Beam freezes

        config.ConfigureNamed(option, "TRUE");
        Relocations.Freeze();
        Assert.Equal(1u, config.Current(context, option));
        foreach (string table in writes.Select(w => w.GetProperty("table").GetString()!).Distinct())
            AssertConfigWrites(game, structs, [.. writes.Where(w => w.GetProperty("table").GetString() == table)], table, descriptor.Table(table).Element!);
        Assert.Equal(MoveEffectFrostbite, MoveEffect(iceBeam));

        var h = new FrameHarness(game, context);
        var endTurns = new List<FrostbiteTurn>();
        int frostbiteScripts = 0, forcedRolls = 0;
        var rolls = new List<string>();
        uint frostbiteScript = h.Address("BattleScript_FrostbiteTurnDmg");
        game.Functions.Wrap("CalcSecondaryEffectChance", (c, next) =>
        {
            uint battler = c.Argument(0); // before next(): r0 then holds the result
            next();
            rolls.Add($"{battler}:{Memory.Read16(h.Address("gCurrentMove"))}");
            if (Memory.Read16(h.Address("gCurrentMove")) == iceBeam && battler == 0) { c.Result = 100; forcedRolls++; }
        });
        game.Functions.Wrap("HandleEndTurnFrostbite", (c, next) =>
        {
            uint battler = c.Argument(1);
            uint status = h.BattleMonField(battler, "status1"), hp = h.BattleMonField(battler, "hp");
            next();
            if (c.Result != 0)
                endTurns.Add(new FrostbiteTurn(battler, status, hp, h.BattleMonField(battler, "maxHP"), (short)game.Layout.Access("BattleStruct", "passiveHpUpdate").ReadElement(Memory.Read32(h.Address("gBattleStruct")), (int)battler)));
        });
        game.Functions.Wrap("BattleScriptCall", (c, next) => { if ((c.Argument(0) & ~1u) == frostbiteScript) frostbiteScripts++; next(); });
        try
        {
            h.StartPrivateGame();
            h.GiveMon("SPECIES_MEWTWO", 60, "MOVE_ICE_BEAM");
            h.Warp("MAP_ROUTE101", 10, 10);
            uint enemyStatus = 0;
            h.StartScriptedWildBattle("SPECIES_BLISSEY", 40);
            h.PlayUntilIdle("the frostbite battle", 40_000, () =>
            {
                if (h.OnCallback("BattleMainCB2")) enemyStatus |= h.BattleMonField(1, "status1");
            });
            Assert.True(forcedRolls > 0, "Ice Beam's secondary-effect roll never ran; rolls (battler:move) " + string.Join(",", rolls));
            Assert.True((enemyStatus & Status1Frostbite) != 0, $"the target was never frostbitten (status1 seen 0x{enemyStatus:X})");
            Assert.Equal(0u, enemyStatus & Status1Freeze); // frostbite replaces freeze
            Assert.NotEmpty(endTurns);
            foreach (var turn in endTurns)
            {
                Assert.Equal(1u, turn.Battler);
                Assert.Equal((int)(turn.MaxHP / 16), turn.Damage); // B_BURN_DAMAGE GEN_LATEST: 1/16
            }
            Assert.Equal(endTurns.Count, frostbiteScripts);
            return new { compiledEffect, selectedEffect = MoveEffectFrostbite, measuredWrites = writes.Length, forcedRolls, enemyStatus, endTurns, frostbiteScripts, frames = h.Frames,
                fixture = "CalcSecondaryEffectChance wrapped to 100 for the player's Ice Beam; everything else is the game's own battle played with A" };
        }
        finally { h.FreeAll(); }
    }

    // battle-mechanics/fog-battle-condition: B_OVERWORLD_FOG selected GEN_4 through game.Config. Two real wild battles played
    // with keys: (1) overworld fog on Route 101 becomes battle fog through TryFieldEffects(FIELD_EFFECT_OVERWORLD_WEATHER) and the
    // player's 100%-accurate move is checked at 60 (GetTotalAccuracy's 3/5); (2) clear weather plus SetStartingStatus(
    // STARTING_STATUS_WEATHER_FOG) starts the next battle in fog through the trainer-statuses field effect, and the request is consumed.
    private static object VerifyFogBattleCondition(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        const string option = "B_OVERWORLD_FOG";
        var config = game.Config;
        Assert.True(config.Describe(option).IsSelectable, config.Describe(option).Reason);
        InstallPrivateRegistry(game, binding, output, "fog");
        config.ConfigureNamed(option, "GEN_4");
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        Assert.Equal(h.Named("GEN_4"), config.Current(context, option));
        Assert.NotEqual(h.Named("GEN_4"), config.Default(context, option));

        uint tackle = (uint)game.Ids.Moves["MOVE_TACKLE"];
        var accuracy = new List<(uint weather, uint result)>();
        game.Functions.Wrap("GetTotalAccuracy", (c, next) =>
        {
            uint battlerAtk = game.Layout.Access("BattleCalcValues", "battlerAtk").ReadUInt(c.Argument(0));
            uint weather = c.Argument(1);
            next();
            if (battlerAtk == 0 && Memory.Read16(h.Address("gCurrentMove")) == tackle) accuracy.Add((weather, c.Result));
        });
        uint startingStatuses = h.Address("gStartingStatuses");
        uint FogRequested() => game.Layout.Access("StartingStatuses", "weatherFog").ReadUInt(startingStatuses);
        try
        {
            h.StartPrivateGame();
            // Mewtwo (Pressure): an Air Lock or Cloud Nine holder would hide the weather from GetWeather
            h.GiveMon("SPECIES_MEWTWO", 60, "MOVE_TACKLE");
            h.Warp("MAP_ROUTE101", 10, 10);
            var battles = new List<object>();
            foreach (bool overworld in new[] { true, false })
            {
                h.Call("SetCurrentAndNextWeatherNoDelay", overworld ? OverworldWeatherFogHorizontal : OverworldWeatherNone);
                Assert.Equal(overworld ? OverworldWeatherFogHorizontal : OverworldWeatherNone, h.Call("GetCurrentWeather"));
                if (!overworld)
                {
                    h.Call("SetStartingStatus", StartingStatusWeatherFog);
                    Assert.Equal(1u, FogRequested());
                }
                accuracy.Clear();
                uint weatherSeen = 0;
                h.StartScriptedWildBattle("SPECIES_BLISSEY", 40);
                h.PlayUntilIdle(overworld ? "the overworld-fog battle" : "the starting-status fog battle", 40_000, () =>
                {
                    if (h.OnCallback("BattleMainCB2")) weatherSeen |= Memory.Read16(h.Address("gBattleWeather"));
                });
                Assert.True((weatherSeen & BattleWeatherFog) != 0, $"no battle fog (gBattleWeather seen 0x{weatherSeen:X})");
                Assert.NotEmpty(accuracy);
                Assert.All(accuracy, a => Assert.True((a.weather & BattleWeatherFog) != 0 && a.result == 60, $"accuracy {a.result} in weather 0x{a.weather:X}"));
                Assert.Equal(0u, FogRequested()); // consumed by the battle (or never set)
                battles.Add(new { source = overworld ? "overworld WEATHER_FOG_HORIZONTAL" : "SetStartingStatus(STARTING_STATUS_WEATHER_FOG)", weatherSeen, accuracyChecks = accuracy.Select(a => a.result).ToArray() });
            }
            return new { selected = "GEN_4", battles, frames = h.Frames };
        }
        finally { h.FreeAll(); }
    }
}
