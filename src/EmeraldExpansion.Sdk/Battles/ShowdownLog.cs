using System.Text;

namespace EmeraldExpansion.Sdk.Battles;

/// <summary>
/// The battle record as a Showdown battle log (SIM-PROTOCOL), which a server can replay. It is built from plain record
/// data only, so it can be tested without a game. Positions are <c>p1a</c> and <c>p1b</c> for doubles.
/// </summary>
internal static class ShowdownLog
{
    public static string Build(BattleRecordDocument document)
    {
        var log = new StringBuilder();
        Line(log, "|player|p1|p1");
        Line(log, "|player|p2|p2");
        // Eggs are party slots, not team members: they are not in the Showdown team, though the JSON keeps them
        Line(log, $"|teamsize|p1|{document.Sides.P1.Party.Count(mon => !mon.Egg)}");
        Line(log, $"|teamsize|p2|{document.Sides.P2.Party.Count(mon => !mon.Egg)}");
        Line(log, "|gen|9");
        Line(log, $"|gametype|{document.Type}");
        Line(log, "|start|");

        // The Pokémon on the field at the first boundary came in before turn 1, so their switch-ins go before the first turn
        var opening = document.Turns.Count > 0 ? document.Turns[0].Battlers : document.FinalState.Battlers;
        foreach (var battler in opening)
        {
            EmitSwitch(log, battler);
        }

        for (int index = 0; index < document.Turns.Count; index++)
        {
            var turn = document.Turns[index];
            Line(log, $"|turn|{turn.Turn}");

            // A turn's moves and the switches its battlers chose are ordered together. The boundary after the turn shows
            // which party slot (and trainer) each battler has then, so a switch is a change of that identity, not of the
            // species name; the incoming Pokémon's state is at that later boundary.
            var after = index + 1 < document.Turns.Count ? document.Turns[index + 1] : null;
            var afterBattlers = after?.Battlers ?? document.FinalState.Battlers;
            var afterHp = after?.PartyHp ?? document.FinalState.PartyHp;
            var afterActive = after?.Active ?? document.FinalState.Active;
            var chosenSwitches = new HashSet<int>();

            for (int position = 0; position < turn.Order.Count; position++)
            {
                int battler = turn.Order[position];
                var choice = turn.Choices.FirstOrDefault(c => c.Battler == battler);
                if (choice is null)
                {
                    continue;
                }

                // A switch chosen for this turn (the action is not a move and names the slot the battler has after it) runs
                // in the turn's order. A switch into a Pokémon that fainted is a replacement, written after the faint below.
                if (!choice.UsedMove && IdentityChanged(turn.Active, afterActive, battler, out var incoming)
                    && SlotAlive(turn.PartyHp, turn.Active, battler) && incoming!.Slot == choice.SwitchTo)
                {
                    var entering = afterBattlers.FirstOrDefault(b => b.Battler == battler);
                    if (entering is not null)
                    {
                        // The switch-in shows the HP it had when it came in: its party HP at the start of this turn. Its
                        // state at the later boundary may already include damage taken after it switched in, which the
                        // damage line below then adds.
                        EmitSwitch(log, entering, HpAt(turn.PartyHp, incoming.Trainer, incoming.Slot));
                        chosenSwitches.Add(battler);
                    }
                }

                if (!choice.UsedMove || choice.MoveName.Length == 0)
                {
                    continue;
                }

                var actor = turn.Battlers.FirstOrDefault(b => b.Battler == battler);
                if (actor is null || KnockedOutBeforeTurn(turn, afterHp, position))
                {
                    continue;
                }

                string target = TargetLabel(turn.Battlers, choice.Target) ?? $"{Position(battler)}: {actor.SpeciesName}";
                Line(log, $"|move|{Position(battler)}: {actor.SpeciesName}|{choice.MoveName}|{target}");
            }

            EmitHealth(log, document, turn.PartyHp, turn.Active, afterHp, afterActive);

            // Replacements for Pokémon that fainted during the turn, and any other switch not chosen for it, come after the
            // faint and before the next |turn|
            foreach (var entry in afterActive)
            {
                if (chosenSwitches.Contains(entry.Battler)
                    || !IdentityChanged(turn.Active, afterActive, entry.Battler, out _))
                {
                    continue;
                }

                var entering = afterBattlers.FirstOrDefault(b => b.Battler == entry.Battler);
                if (entering is not null)
                {
                    EmitSwitch(log, entering);
                }
            }
        }

        // A battle that ended before a turn still shows the damage its parties took
        if (document.Turns.Count == 0)
        {
            EmitHealth(log, document, InitialPartyHp(document), [], document.FinalState.PartyHp, document.FinalState.Active);
        }

        string? result = document.Outcome switch
        {
            "p1" => "|win|p1",
            // The player forfeiting is the second side's win; a draw is the only tie
            "p2" or "forfeited" => "|win|p2",
            "tie" => "|tie",
            // caught, ran (including a teleport or no Safari Balls), and an outcome the SDK does not know have no result line
            _ => null,
        };
        if (result is not null)
        {
            Line(log, result);
        }

        return log.ToString();
    }

    // The record holds the turn's order and its boundaries, not each move as it ran, so a battler counts as knocked out
    // before acting when it ends the turn fainted and an earlier battler in the order had chosen it as its target.
    private static bool KnockedOutBeforeTurn(BattleRecordTurn turn, IReadOnlyDictionary<string, IReadOnlyList<int>> afterHp, int position)
    {
        int battler = turn.Order[position];
        var active = ActiveOf(turn.Active, battler);
        if (active is null)
        {
            return false;
        }

        if (HpAt(turn.PartyHp, active.Trainer, active.Slot) <= 0 || HpAt(afterHp, active.Trainer, active.Slot) != 0)
        {
            return false;
        }

        for (int earlier = 0; earlier < position; earlier++)
        {
            int attacker = turn.Order[earlier];
            foreach (var choice in turn.Choices)
            {
                if (choice.Battler == attacker && choice.UsedMove && choice.Target == battler)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static BattleRecordActive? ActiveOf(IReadOnlyList<BattleRecordActive> active, int battler)
    {
        foreach (var entry in active)
        {
            if (entry.Battler == battler)
            {
                return entry;
            }
        }

        return null;
    }

    // A battler's party slot, and its trainer's party, is its identity on the field. A species name can repeat (two
    // Wurmple), and a transformation can change it without a switch.
    private static bool IdentityChanged(
        IReadOnlyList<BattleRecordActive> before,
        IReadOnlyList<BattleRecordActive> after,
        int battler,
        out BattleRecordActive? incoming)
    {
        var was = ActiveOf(before, battler);
        incoming = ActiveOf(after, battler);
        return was is not null && incoming is not null
            && (was.Trainer != incoming.Trainer || was.Slot != incoming.Slot);
    }

    // A switch away from a Pokémon with HP left is one its battler chose; a switch away from a fainted one replaces it
    private static bool SlotAlive(
        IReadOnlyDictionary<string, IReadOnlyList<int>> hp,
        IReadOnlyList<BattleRecordActive> active,
        int battler)
    {
        var entry = ActiveOf(active, battler);
        return entry is not null && HpAt(hp, entry.Trainer, entry.Slot) != 0;
    }

    private static int HpAt(IReadOnlyDictionary<string, IReadOnlyList<int>> hp, string trainer, int slot)
    {
        return hp.TryGetValue(trainer, out var values) && slot >= 0 && slot < values.Count ? values[slot] : -1;
    }

    private static void EmitSwitch(StringBuilder log, BattleRecordBattler battler, int hp = -1)
    {
        // Callers without a start-of-turn HP (the opening switch-ins) use the battler's own state
        int shown = hp >= 0 ? hp : battler.Hp;
        Line(log, $"|switch|{Position(battler.Battler)}: {battler.SpeciesName}|{battler.SpeciesName}, L{battler.Level}|{shown}/{battler.MaxHp}");
    }

    // Each trainer's party between two boundaries, by party slot: a change is damage or healing to that Pokémon, and reaching
    // 0 is a faint. The boundary before the change says where the Pokémon was active, or the boundary after it for one that
    // came in during the turn. An egg is not in the battle and gets no line.
    private static void EmitHealth(
        StringBuilder log,
        BattleRecordDocument document,
        IReadOnlyDictionary<string, IReadOnlyList<int>> before,
        IReadOnlyList<BattleRecordActive> beforeActive,
        IReadOnlyDictionary<string, IReadOnlyList<int>> after,
        IReadOnlyList<BattleRecordActive> afterActive)
    {
        foreach (var mon in AllMons(document))
        {
            if (mon.Egg)
            {
                continue;
            }

            int from = HpAt(before, mon.Trainer, mon.Slot);
            int to = HpAt(after, mon.Trainer, mon.Slot);
            if (from < 0 || to < 0 || from == to)
            {
                continue;
            }

            string position = PositionOf(mon.Trainer, mon.Slot, beforeActive, afterActive);
            // Showdown writes a fainted Pokémon's HP as "0 fnt", not "0/max"
            string hp = to == 0 ? "0 fnt" : $"{to}/{mon.MaxHp}";
            Line(log, $"|{(to < from ? "-damage" : "-heal")}|{position}: {mon.SpeciesName}|{hp}");
            if (to == 0 && from != 0)
            {
                Line(log, $"|faint|{position}: {mon.SpeciesName}");
            }
        }
    }

    private static string PositionOf(
        string trainer,
        int slot,
        IReadOnlyList<BattleRecordActive> before,
        IReadOnlyList<BattleRecordActive> after)
    {
        foreach (var entry in before)
        {
            if (entry.Trainer == trainer && entry.Slot == slot)
            {
                return Position(entry.Battler);
            }
        }

        foreach (var entry in after)
        {
            if (entry.Trainer == trainer && entry.Slot == slot)
            {
                return Position(entry.Battler);
            }
        }

        // No boundary places it: the trainer's own position on its side
        return Position(BaseBattler(trainer));
    }

    private static int BaseBattler(string trainer) => trainer switch
    {
        "opponentA" => 1,
        "partner" => 2,
        "opponentB" => 3,
        _ => 0,
    };

    private static IReadOnlyDictionary<string, IReadOnlyList<int>> InitialPartyHp(BattleRecordDocument document)
    {
        var byTrainer = new Dictionary<string, List<int>>();
        foreach (var mon in AllMons(document))
        {
            if (!byTrainer.TryGetValue(mon.Trainer, out var values))
            {
                byTrainer[mon.Trainer] = values = [];
            }

            values.Add(mon.Hp);
        }

        return byTrainer.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<int>)pair.Value);
    }

    private static IEnumerable<BattleRecordMon> AllMons(BattleRecordDocument document) =>
        document.Sides.P1.Party.Concat(document.Sides.P2.Party);

    private static string? TargetLabel(IReadOnlyList<BattleRecordBattler> battlers, int target)
    {
        var battler = battlers.FirstOrDefault(b => b.Battler == target);
        return battler is null ? null : $"{Position(battler.Battler)}: {battler.SpeciesName}";
    }

    private static string Position(int battler) =>
        (battler & 1) == 0
            ? $"p1{(char)('a' + (battler >> 1))}"
            : $"p2{(char)('a' + (battler >> 1))}";

    private static void Line(StringBuilder log, string line) => log.Append(line).Append('\n');
}
