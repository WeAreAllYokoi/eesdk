using System.Text;
using EmeraldExpansion.Sdk.Behaviours;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Conditions a battle starts with, set from a mod: field conditions through the game's own <c>SetStartingStatus</c> (what the
/// <c>setstartingstatus</c> script command and a trainer's <c>startingStatus</c> use), and battlers' stat stages when they first
/// come in.
/// </summary>
public static class BattleStart
{
    /// <summary>
    /// Starts the next battle with a field condition: calls <c>SetStartingStatus</c>, as the <c>setstartingstatus</c> script command
    /// does before a battle. <paramref name="status"/> names one of <c>enum StartingStatus</c>, as its constant
    /// (<c>STARTING_STATUS_WEATHER_RAIN</c>) or as its member of <c>struct StartingStatuses</c> (<c>weatherRain</c>): terrains, rooms,
    /// tailwind, pledge effects, hazards and weather, permanent or temporary. The values are the order of that struct's members,
    /// which upstream declares from the same list as the enum, so they come from the running build's descriptor.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The build has no such starting status.</exception>
    public static void QueueStartingStatus(ExpansionGame game, GuestContext ctx, string status)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(ctx);
        game.Functions.Call(ctx, "SetStartingStatus", StartingStatusValue(game, status));
    }

    /// <summary>Starts the next battle with each of <paramref name="statuses"/> (see <see cref="QueueStartingStatus(ExpansionGame, GuestContext, string)"/>).</summary>
    public static void QueueStartingStatus(ExpansionGame game, GuestContext ctx, IEnumerable<string> statuses)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(statuses);
        foreach (uint value in statuses.Select(s => StartingStatusValue(game, s)).ToList())
        {
            game.Functions.Call(ctx, "SetStartingStatus", value);
        }
    }

    /// <summary>
    /// The <c>enum StartingStatus</c> value of <paramref name="status"/>: the index of its member among <c>struct StartingStatuses</c>'s
    /// members (upstream's <c>STARTING_STATUS_DEFINITIONS</c> declares both, in one order).
    /// </summary>
    public static uint StartingStatusValue(ExpansionGame game, string status)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(status);
        var members = game.Layout.Struct("StartingStatuses").Fields.Where(f => !f.IsAggregate).Select(f => f.Name).ToList();
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i] == status || "STARTING_STATUS_" + Constant(members[i]) == status)
            {
                return (uint)i;
            }
        }

        throw new KeyNotFoundException($"The build has no starting status {status}; struct StartingStatuses has {string.Join(", ", members)}.");
    }

    /// <summary>
    /// Gives battlers stat stages when they first come in during a battle: the Pokémon sent out at its start, and each one that
    /// switches in later. The opening Pokémon get them as <c>TryDoEventsBeforeFirstTurn</c> first runs, after the battle intro
    /// set their stages and before any switch-in effect (Intimidate, hazards) applies; a later switch-in gets them after
    /// <c>SwitchInClearSetData</c> clears its stages. <paramref name="stages"/> returns the stages for a battler (0-3), or null
    /// to leave it alone. Each battler gets them once per battle; the next battle starts again (<see cref="GameEvents.BattleEnded"/>).
    /// Stages are 0-12, 6 neutral.
    /// </summary>
    public static void StatStages(ExpansionGame game, Func<int, IReadOnlyDictionary<BattleStat, int>?> stages)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(stages);
        var done = new HashSet<int>();
        uint battlersCount = game.Symbols.Address("gBattlersCount");
        game.Events.BattleEnded += _ =>
        {
            lock (done)
            {
                done.Clear();
            }
        };

        void Give(int battler)
        {
            lock (done)
            {
                if (battler > 3 || done.Contains(battler) || stages(battler) is not { } set)
                {
                    return;
                }

                foreach (var (stat, stage) in set)
                {
                    if (stage is < 0 or > 12)
                    {
                        throw new ArgumentOutOfRangeException(nameof(stages), stage, $"Battler {battler}'s {stat} stage is {stage}; stages are 0-12 (6 neutral).");
                    }
                }

                foreach (var (stat, stage) in set)
                {
                    Battle.Battler(battler).SetStatStage(stat, stage);
                }

                done.Add(battler);
            }
        }

        game.Functions.Wrap("TryDoEventsBeforeFirstTurn", (ctx, next) =>
        {
            // It runs every frame until the first turn; a battler given its stages is not asked again
            int count = Guest.Memory.Read8(battlersCount);
            for (int battler = 0; battler < count; battler++)
            {
                Give(battler);
            }

            next();
        });
        game.Functions.Wrap("SwitchInClearSetData", (ctx, next) =>
        {
            int battler = (int)ctx.Argument(0);
            next();
            Give(battler);
        });
    }

    // weatherRainTemporary -> WEATHER_RAIN_TEMPORARY, toxicSpikesPlayerL1 -> TOXIC_SPIKES_PLAYER_L1
    private static string Constant(string member)
    {
        var s = new StringBuilder();
        foreach (char c in member)
        {
            if (char.IsUpper(c) && s.Length > 0)
            {
                s.Append('_');
            }

            s.Append(char.ToUpperInvariant(c));
        }

        return s.ToString();
    }
}
