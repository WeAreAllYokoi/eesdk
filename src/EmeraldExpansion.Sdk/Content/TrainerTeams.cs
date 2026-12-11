using System.Globalization;
using System.Text;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Content;

/// <summary>
/// Trainer teams written as text, in the Showdown-style format of upstream's <c>src/data/trainers.party</c> (read at build time
/// by <c>tools/trainerproc</c>), turned into party member writers for a trainer's <c>party</c> list:
/// <code>
/// game.Content.Patch(ExpansionContent.Trainers, ContentRef.Base("TRAINER_ROXANNE_1"),
///     t =&gt; t.SetList("party", TrainerTeams.FromShowdown(text)));
/// </code>
/// One Pokémon per block, blocks separated by an empty line: a header <c>Nickname (Species) (M) @ Item</c> (nickname, gender and
/// item optional), then <c>Key: value</c> lines (<c>EVs</c>, <c>IVs</c>, <c>Ability</c>, <c>Level</c>, <c>Ball</c>,
/// <c>Happiness</c>, <c>Nature</c>, <c>Shiny</c>, <c>Dynamax Level</c>, <c>Gigantamax</c>, <c>Tera Type</c>), and up to four
/// <c>- Move</c> lines. A <c>Nature</c> line may also be written <c>Adamant Nature</c>. Names become constants as trainerproc makes
/// them (<c>Rock Tomb</c> is <c>MOVE_ROCK_TOMB</c>, <c>Mr. Mime</c> <c>SPECIES_MR_MIME</c>), and are resolved when the registry
/// composes, so a name the build lacks fails composition naming the mod. Defaults are trainerproc's: level 100, IVs 31, a
/// random gender, <c>NATURE_HARDY</c>, <c>MAX_DYNAMAX_LEVEL</c>. trainerproc's swaps of gendered or item-dependent forms are not
/// made: name the form's species. <c>Tags</c> lines are refused (use <see cref="TrainerRows.Tags"/>).
/// </summary>
public static class TrainerTeams
{
    private const int MaxMoves = 4;
    private const int MaxPartySize = 6;
    private const int MaleGender = 1, FemaleGender = 2, RandomGender = 3; // TRAINER_MON_MALE, _FEMALE, _RANDOM_GENDER
    private const int MaxDynamaxLevel = 10;

    /// <summary>The party members of <paramref name="text"/>, in order: one writer per Pokémon.</summary>
    /// <exception cref="FormatException">A line is not in the format; the message gives its line number.</exception>
    public static IReadOnlyList<Action<IRowWriter>> FromShowdown(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var members = new List<Action<IRowWriter>>();
        var block = new List<(int Line, string Text)>();
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i <= lines.Length; i++)
        {
            string line = i < lines.Length ? lines[i].Trim() : "";
            if (line.Length > 0)
            {
                block.Add((i + 1, line));
                continue;
            }

            if (block.Count > 0)
            {
                members.Add(Member(block));
                block = [];
            }
        }

        return members.Count is >= 1 and <= MaxPartySize ? members
            : throw new FormatException($"A team has 1 to {MaxPartySize} Pokémon; this text has {members.Count}.");
    }

    private static Action<IRowWriter> Member(List<(int Line, string Text)> block)
    {
        var (headerLine, header) = block[0];
        var writes = new List<Action<IRowWriter>>();
        var (nickname, species, gender, item) = Header(header, headerLine);
        writes.Add(m => m.Set("species", ContentRef.Base(SpeciesConstant(species))));
        writes.Add(m => m.Set("gender", gender));
        if (nickname is not null)
        {
            writes.Add(m => m.SetText("nickname", nickname));
        }

        if (item is not null)
        {
            writes.Add(m => m.Set("heldItem", ContentRef.Base(Constant("ITEM", item))));
        }

        int level = 100, dynamaxLevel = MaxDynamaxLevel;
        int[] ivs = [31, 31, 31, 31, 31, 31];
        int[]? evs = null;
        string nature = "NATURE_HARDY";
        var moves = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (number, line) in block.Skip(1))
        {
            if (line.StartsWith('-'))
            {
                if (moves.Count == MaxMoves)
                {
                    throw new FormatException($"Line {number}: a Pokémon has at most {MaxMoves} moves.");
                }

                moves.Add(Constant("MOVE", line[1..].Trim()));
                continue;
            }

            string key, value;
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0)
            {
                (key, value) = (line[..colon].Trim(), line[(colon + 1)..].Trim());
            }
            else if (line.EndsWith(" Nature", StringComparison.Ordinal))
            {
                (key, value) = ("Nature", line[..^" Nature".Length].Trim());
            }
            else
            {
                throw new FormatException($"Line {number}: expected 'Key: value', 'X Nature' or '- Move', not \"{line}\".");
            }

            if (moves.Count > 0)
            {
                throw new FormatException($"Line {number}: {key} comes after the moves; give it before them.");
            }

            if (!seen.Add(key))
            {
                throw new FormatException($"Line {number}: duplicate '{key}'.");
            }

            switch (key)
            {
                case "EVs":
                    evs = Stats(value, new int[6], 255, number);
                    break;
                case "IVs":
                    ivs = Stats(value, [31, 31, 31, 31, 31, 31], 31, number);
                    break;
                case "Ability":
                    writes.Add(m => m.Set("ability", ContentRef.Base(Constant("ABILITY", value))));
                    break;
                case "Level":
                    level = Integer(value, 1, 100, number);
                    break;
                case "Ball" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int ballId):
                    writes.Add(m => m.Set("ball", ballId));
                    break;
                case "Ball":
                    // No descriptor measures the BALL_ names yet: a name works once one does, a number always
                    string ball = Constant("BALL", value);
                    writes.Add(m => m.Set("ball", m.Descriptor.TryGetNamedValue(ball, out long id) ? id
                        : throw new KeyNotFoundException($"The build's descriptor has no {ball}; give the ball as a number (Ball: 3).")));
                    break;
                case "Happiness":
                    int friendship = Integer(value, 0, 255, number);
                    writes.Add(m => m.Set("friendship", friendship));
                    break;
                case "Nature":
                    nature = Constant("NATURE", value);
                    break;
                case "Shiny":
                    bool shiny = Boolean(value, number);
                    writes.Add(m => m.Set("isShiny", shiny ? 1 : 0));
                    break;
                case "Dynamax Level":
                    dynamaxLevel = Integer(value, 0, MaxDynamaxLevel, number);
                    break;
                case "Gigantamax":
                    bool gigantamax = Boolean(value, number);
                    writes.Add(m => m.Set("gigantamaxFactor", gigantamax ? 1 : 0));
                    break;
                case "Tera Type":
                    writes.Add(m => m.Set("teraType", ContentRef.Base(Constant("TYPE", value))));
                    break;
                default:
                    throw new FormatException($"Line {number}: expected one of 'EVs', 'IVs', 'Ability', 'Level', 'Ball', 'Happiness', 'Nature', 'Shiny', 'Dynamax Level', 'Gigantamax' or 'Tera Type', not '{key}'.");
            }
        }

        return member =>
        {
            foreach (var write in writes)
            {
                write(member);
            }

            member.Set("lvl", level).Set("nature", ContentRef.Base(nature)).Set("dynamaxLevel", dynamaxLevel)
                .Ivs(ivs[0], ivs[1], ivs[2], ivs[5], ivs[3], ivs[4]);
            if (evs is not null)
            {
                member.Evs(evs[0], evs[1], evs[2], evs[5], evs[3], evs[4]);
            }

            for (int i = 0; i < moves.Count; i++)
            {
                member.Set("moves", ContentRef.Base(moves[i]), index: i);
            }
        };
    }

    // "Nickname (Species) (M) @ Item", "Species (F) @ Item", "Nickname (Species)", "Species"
    private static (string? Nickname, string Species, int Gender, string? Item) Header(string header, int line)
    {
        string? item = null;
        int at = header.IndexOf('@', StringComparison.Ordinal);
        if (at >= 0)
        {
            item = header[(at + 1)..].Trim();
            header = header[..at].Trim();
            if (item.Length == 0)
            {
                throw new FormatException($"Line {line}: expected an item after '@'.");
            }
        }

        var parts = new List<string>();
        int open = header.IndexOf('(', StringComparison.Ordinal);
        string first = (open < 0 ? header : header[..open]).Trim();
        parts.Add(first);
        while (open >= 0)
        {
            int close = header.IndexOf(')', open);
            if (close < 0)
            {
                throw new FormatException($"Line {line}: expected ')'.");
            }

            parts.Add(header[(open + 1)..close].Trim());
            open = header.IndexOf('(', close);
        }

        if (parts.Any(p => p.Length == 0) || parts.Count > 3)
        {
            throw new FormatException($"Line {line}: expected 'Nickname (Species) (Gender) @ Item'.");
        }

        return parts.Count switch
        {
            1 => (null, parts[0], RandomGender, item),
            2 when parts[1].Length == 1 => (null, parts[0], Gender(parts[1], line), item),
            2 => (parts[0], parts[1], RandomGender, item),
            _ => (parts[0], parts[1], Gender(parts[2], line), item),
        };
    }

    private static int Gender(string text, int line) => text switch
    {
        "M" => MaleGender,
        "F" => FemaleGender,
        _ => throw new FormatException($"Line {line}: invalid gender '{text}'; use M or F."),
    };

    // "252 HP / 4 Atk / 252 Spe": unnamed stats keep their default. Returned as HP, Atk, Def, SpA, SpD, Spe.
    private static int[] Stats(string text, int[] values, int max, int line)
    {
        string[] names = ["HP", "Atk", "Def", "SpA", "SpD", "Spe"];
        foreach (string part in text.Split('/', StringSplitOptions.TrimEntries))
        {
            string[] pair = part.Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            int stat = pair.Length == 2 ? Array.IndexOf(names, pair[1]) : -1;
            if (stat < 0)
            {
                throw new FormatException($"Line {line}: expected '<number> HP', 'Atk', 'Def', 'SpA', 'SpD' or 'Spe', not \"{part}\".");
            }

            values[stat] = Integer(pair[0], 0, max, line);
        }

        return values;
    }

    private static int Integer(string text, int min, int max, int line) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value >= min && value <= max ? value
            : throw new FormatException($"Line {line}: expected a number from {min} to {max}, not \"{text}\".");

    private static bool Boolean(string text, int line) => text switch
    {
        "Yes" => true,
        "No" => false,
        _ => throw new FormatException($"Line {line}: expected Yes or No, not \"{text}\"."),
    };

    // trainerproc's fprint_constant: letters upper-cased, digits kept, apostrophes dropped, anything else an underscore
    private static string Constant(string prefix, string name)
    {
        if (name.StartsWith(prefix + "_", StringComparison.Ordinal))
        {
            return name;
        }

        var s = new StringBuilder(prefix).Append('_');
        foreach (char c in name)
        {
            s.Append(char.IsAsciiLetterOrDigit(c) ? char.ToUpperInvariant(c) : c == '\'' ? "" : "_");
        }

        return s.ToString();
    }

    // trainerproc's fprint_species: runs of other characters become one underscore, ♂/♀ become _M/_F, é is E
    private static string SpeciesConstant(string name)
    {
        if (name.StartsWith("SPECIES_", StringComparison.Ordinal))
        {
            return name;
        }

        var s = new StringBuilder("SPECIES_");
        bool underscore = false;
        foreach (char c in name)
        {
            if (char.IsAsciiLetterOrDigit(c) || c is 'é' or 'É')
            {
                if (underscore)
                {
                    s.Append('_');
                }

                underscore = false;
                s.Append(c is 'é' or 'É' ? 'E' : char.ToUpperInvariant(c));
            }
            else if (c is '\'' or '%' or '’')
            {
            }
            else if (c is '♂' or '♀')
            {
                underscore = false;
                s.Append(c == '♂' ? "_M" : "_F");
            }
            else
            {
                underscore = true;
            }
        }

        return s.ToString();
    }
}
