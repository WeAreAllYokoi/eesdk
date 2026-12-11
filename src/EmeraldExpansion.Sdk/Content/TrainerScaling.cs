using ADMG101.ModApi.Content;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.Sdk.Content;

/// <summary>How a scaled trainer's levels are chosen from the player's able Pokémon (not eggs, Bad Eggs or fainted).</summary>
public enum LevelRule
{
    /// <summary>Keep the levels the party is written with.</summary>
    Unchanged,

    /// <summary>The highest level among the player's able Pokémon.</summary>
    PlayerHighest,

    /// <summary>The average of their levels, rounded to the nearest (a half rounds up).</summary>
    PlayerAverage,
}

/// <summary>One trainer's scaling rule, for <see cref="TrainerScaling.Scale"/>.</summary>
/// <param name="Level">How the trainer's levels are chosen.</param>
/// <param name="LevelOffset">Added to the chosen level, then the result is kept within 1 and <c>MAX_LEVEL</c>.</param>
/// <param name="MatchPartySize">
/// Whether a larger party shrinks to the player's number of able Pokémon, keeping the first ones and always the last, where
/// a trainer's ace sits.
/// </param>
public sealed record PartyScaling(LevelRule Level, int LevelOffset = 0, bool MatchPartySize = false);

/// <summary>
/// Scales the parties of the trainers a mod names as the game creates them for a battle (<c>CreateNPCTrainerPartyFromTrainer</c>):
/// each Pokémon gets the experience for its new level and the game's <c>CalculateMonStats</c> works out its stats.
/// </summary>
public static class TrainerScaling
{
    /// <summary>What scaling needs from the build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["CreateNPCTrainerPartyFromTrainer", "CalculateMonStats(ptr)->void", "ZeroMonData(ptr)->void"],
        symbols: ["gTrainerBattleParameter", "gExperienceTables", "gSpeciesInfo"],
        fields: ["_TrainerBattleParameter.opponentA", "_TrainerBattleParameter.opponentB", "SpeciesInfo.growthRate"],
        constants: ["B_TRAINER_OPPONENT_B", "MAX_LEVEL"]);

    /// <summary>
    /// Scales <paramref name="trainer"/>'s party in each of its battles according to <paramref name="scaling"/>. Call it
    /// while your mod loads; calling it again for the same trainer replaces the earlier rule.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Mods have finished loading, or the build lacks something scaling needs (<see cref="Requirements"/>, or the SDK's
    /// data feature, <see cref="Capabilities.Data"/>, for the species table).
    /// </exception>
    public static void Scale(ExpansionGame game, ContentRef trainer, PartyScaling scaling)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scaling);
        game.TrainerScaler.Scale(trainer, scaling);
    }

    internal static int ComputeTargetLevel(IReadOnlyList<int> ableLevels, LevelRule rule, int offset, int maxLevel)
    {
        int baseLevel = rule switch
        {
            LevelRule.PlayerHighest => ableLevels.Max(),
            LevelRule.PlayerAverage => (int)Math.Round(ableLevels.Average(), MidpointRounding.AwayFromZero),
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Expected a level-scaling rule."),
        };
        return Math.Clamp(baseLevel + offset, 1, maxLevel);
    }

    internal static int[] SelectKeptSlots(int trainerCount, int ableCount)
    {
        int targetCount = Math.Max(1, ableCount);
        if (trainerCount <= targetCount)
        {
            return [.. Enumerable.Range(0, trainerCount)];
        }

        int[] kept = new int[targetCount];
        for (int i = 0; i < targetCount - 1; i++)
        {
            kept[i] = i;
        }

        kept[targetCount - 1] = trainerCount - 1;
        return kept;
    }
}

internal sealed class TrainerScaler
{
    private readonly ExpansionGame _game;
    private readonly Dictionary<ContentRef, PartyScaling> _rules = [];
    private readonly Dictionary<ContentRef, uint> _trainerIds = [];
    private bool _installed;

    internal TrainerScaler(ExpansionGame game) => _game = game;

    internal void Scale(ContentRef trainer, PartyScaling scaling)
    {
        if (Guest.Machine.Relocations.IsFrozen)
        {
            throw new InvalidOperationException("Declare trainer party scaling while mods load, before scene initialization.");
        }

        _game.Validator.Require(TrainerScaling.Requirements, "trainer party scaling");
        // Growth rates come from the species table, which needs the SDK's data feature: check it now, not at battle start
        _game.RequireCapability(Capabilities.Data);
        _rules[trainer] = scaling;
        if (_installed)
        {
            return;
        }

        _game.Functions.Wrap("CreateNPCTrainerPartyFromTrainer", (context, next) =>
        {
            uint partyAddress = context.Argument(0);
            next();
            Apply(context, partyAddress);
        });
        _installed = true;
    }

    private void Apply(GuestContext context, uint partyAddress)
    {
        Party? sideParty = null;
        uint opponentId = 0;
        uint battleParams = _game.Symbols.Address("gTrainerBattleParameter");
        var opponentA = _game.EnemyParty;
        if (partyAddress == opponentA.Address)
        {
            sideParty = opponentA;
            opponentId = _game.Layout.Access("_TrainerBattleParameter", "opponentA").ReadUInt(battleParams);
        }
        else
        {
            var opponentB = new Party(_game, checked((int)_game.Layout.Constant("B_TRAINER_OPPONENT_B")), "gParties[B_TRAINER_OPPONENT_B]");
            if (partyAddress == opponentB.Address)
            {
                sideParty = opponentB;
                opponentId = _game.Layout.Access("_TrainerBattleParameter", "opponentB").ReadUInt(battleParams);
            }
        }

        if (sideParty is null)
        {
            return;
        }

        PartyScaling? scaling = null;
        foreach (var (trainer, rule) in _rules)
        {
            if (ResolveTrainerId(trainer) == opponentId)
            {
                scaling = rule;
                break;
            }
        }

        if (scaling is null)
        {
            return;
        }

        var ableLevels = ReadAblePlayerLevels();
        if (ableLevels.Count == 0)
        {
            return;
        }

        if (scaling.MatchPartySize)
        {
            TrimPartySize(context, sideParty, ableLevels.Count);
        }

        if (scaling.Level != LevelRule.Unchanged)
        {
            ScalePartyLevels(context, sideParty, ableLevels, scaling.Level, scaling.LevelOffset);
        }
    }

    private List<int> ReadAblePlayerLevels()
    {
        var playerParty = _game.Party;
        int count = FilledSlots(playerParty);
        var levels = new List<int>(count);
        for (int slot = 0; slot < count; slot++)
        {
            var mon = playerParty.Read(slot);
            if (mon.ChecksumValid && mon.HasSpecies && !mon.IsEgg && !mon.IsBadEgg && mon.Hp > 0)
            {
                levels.Add(mon.Level);
            }
        }

        return levels;
    }

    private void TrimPartySize(GuestContext context, Party sideParty, int ableCount)
    {
        int trainerCount = FilledSlots(sideParty);
        int[] kept = TrainerScaling.SelectKeptSlots(trainerCount, ableCount);
        if (kept.Length == trainerCount)
        {
            return;
        }

        // The slots before the last keep their Pokémon; the ace moves from its slot to the new last one
        int targetCount = kept.Length;
        int aceSourceSlot = kept[^1];
        int aceTargetSlot = targetCount - 1;
        int recordSize = _game.Layout.Struct(_game.Layout.Table("gParties").Element!).Size;
        byte[] aceBytes = new byte[recordSize];
        uint aceSourceAddr = sideParty.AddressOf(aceSourceSlot);
        for (int i = 0; i < recordSize; i++)
        {
            aceBytes[i] = Guest.Memory.Read8(aceSourceAddr + (uint)i);
        }

        for (int slot = aceTargetSlot; slot < aceSourceSlot; slot++)
        {
            _game.Functions.Call(context, "ZeroMonData", sideParty.AddressOf(slot));
        }

        uint aceTargetAddr = sideParty.AddressOf(aceTargetSlot);
        for (int i = 0; i < recordSize; i++)
        {
            Guest.Memory.Write8(aceTargetAddr + (uint)i, aceBytes[i]);
        }

        _game.Functions.Call(context, "ZeroMonData", aceSourceAddr);
        Guest.Memory.Write8(sideParty.CountAddress, checked((byte)targetCount));
    }

    private void ScalePartyLevels(GuestContext context, Party sideParty, IReadOnlyList<int> ableLevels, LevelRule rule, int offset)
    {
        int maxLevel = checked((int)_game.Layout.Constant("MAX_LEVEL"));
        int targetLevel = TrainerScaling.ComputeTargetLevel(ableLevels, rule, offset, maxLevel);
        // The descriptor lists gExperienceTables only as a symbol with no dimensions, so its shape comes from include/pokemon.h:
        // const u32 gExperienceTables[][MAX_LEVEL + 1].
        int levelCount = maxLevel + 1;

        uint expTableAddr = _game.Symbols.Address("gExperienceTables");
        var species = SpeciesWithAddedRows();
        var growthRateAccess = _game.Layout.Access("SpeciesInfo", "growthRate");

        int count = FilledSlots(sideParty);
        for (int slot = 0; slot < count; slot++)
        {
            var mon = sideParty.Read(slot);
            if (!mon.ChecksumValid || !mon.HasSpecies)
            {
                continue;
            }

            // A species the table doesn't hold keeps the level it was given, rather than failing the battle's start
            if (!species.Contains(mon.Species))
            {
                continue;
            }

            uint growthRate = growthRateAccess.ReadUInt(species.AddressOf(mon.Species));
            uint rowBase = expTableAddr + growthRate * (uint)levelCount * 4u;
            uint exp0 = Guest.Memory.Read32(rowBase);
            uint exp1 = Guest.Memory.Read32(rowBase + 4u);
            uint exp = Guest.Memory.Read32(rowBase + (uint)targetLevel * 4u);
            if (exp0 != 0 || exp1 != 1 || (targetLevel >= 2 && exp < Guest.Memory.Read32(rowBase + (uint)(targetLevel - 1) * 4u)))
            {
                throw new InvalidDataException($"gExperienceTables row for species {mon.Species} (growth rate {growthRate}) is invalid.");
            }

            sideParty.Edit(slot, record => record.Experience = exp);
            _game.Functions.Call(context, "CalculateMonStats", sideParty.AddressOf(slot));
        }
    }

    // How many Pokémon the party holds, counted from its records: when CreateNPCTrainerPartyFromTrainer returns, the game
    // hasn't counted the new party yet (gPartiesCount is set later in the battle's setup), and a party has no gaps
    private static int FilledSlots(Party party)
    {
        int count = 0;
        while (count < party.Capacity && party.Read(count).HasSpecies) count++;
        return count;
    }

    // gSpeciesInfo with the rows mods added, once content is composed and the build composes species; the build's own rows otherwise
    private DataTable<SpeciesInfo> SpeciesWithAddedRows()
    {
        try
        {
            return _game.Species.WithComposedContent();
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException)
        {
            return _game.Species;
        }
    }

    private uint ResolveTrainerId(ContentRef trainer)
    {
        if (_trainerIds.TryGetValue(trainer, out uint id))
        {
            return id;
        }

        id = _game.ContentId(ExpansionContent.Trainers, trainer);
        _trainerIds[trainer] = id;
        return id;
    }
}
