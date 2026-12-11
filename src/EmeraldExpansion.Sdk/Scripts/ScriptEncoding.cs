using ADMG101.GameState;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>A comparison of the script engine (<c>enum ComparisonOperators</c>), as <c>goto_if</c> and <c>call_if</c> take it.</summary>
public enum Comparison
{
    /// <summary><c>LESS_THAN</c>.</summary>
    LessThan,

    /// <summary><c>EQUAL</c>.</summary>
    Equal,

    /// <summary><c>GREATER_THAN</c>.</summary>
    GreaterThan,

    /// <summary><c>LESS_THAN_OR_EQUAL</c>.</summary>
    LessThanOrEqual,

    /// <summary><c>GREATER_THAN_OR_EQUAL</c>.</summary>
    GreaterThanOrEqual,

    /// <summary><c>NOT_EQUAL</c>.</summary>
    NotEqual,
}

/// <summary>
/// The standard message boxes of <c>msgbox</c> (<c>MSGBOX_</c> in asm/macros/event.inc, indices of <c>gStdScripts</c>). They are
/// assembler constants, not C ones, so the descriptor cannot carry them; the script fixture checks them against the build's
/// assembler.
/// </summary>
public enum MessageBox : byte
{
    /// <summary><c>MSGBOX_NPC</c>: locks, faces the player, shows the text, waits for a button and releases.</summary>
    Npc = 2,

    /// <summary><c>MSGBOX_SIGN</c>: like <see cref="Npc"/> without facing the player.</summary>
    Sign = 3,

    /// <summary><c>MSGBOX_DEFAULT</c>: shows the text and waits for a button.</summary>
    Default = 4,

    /// <summary><c>MSGBOX_YESNO</c>: shows the text with a yes/no menu; <c>VAR_RESULT</c> is 1 for yes, 0 for no.</summary>
    YesNo = 5,

    /// <summary><c>MSGBOX_AUTOCLOSE</c>: shows the text, waits for a button and closes it.</summary>
    AutoClose = 6,
}

/// <summary>The fade modes of <c>fadescreen</c> and <c>fadescreenspeed</c> (<c>FADE_</c> in include/constants/field_weather.h).</summary>
public enum ScreenFade : byte
{
    /// <summary><c>FADE_FROM_BLACK</c>: fades in from black.</summary>
    FromBlack = 0,

    /// <summary><c>FADE_TO_BLACK</c>: fades out to black.</summary>
    ToBlack = 1,

    /// <summary><c>FADE_FROM_WHITE</c>: fades in from white.</summary>
    FromWhite = 2,

    /// <summary><c>FADE_TO_WHITE</c>: fades out to white.</summary>
    ToWhite = 3,
}

/// <summary>
/// What the script builder needs from one build: its opcode values (<c>enum ScrOp</c>), comparison operators, the flag and var
/// ids its accessors accept, and its text encoding. Everything comes from the build's API descriptor and state layout.
/// </summary>
public sealed class ScriptEncoding
{
    // Control codes the builder writes in message text, as the build's charmap.txt has them; the script fixture checks each
    private static readonly Dictionary<string, byte[]> Placeholders = new(StringComparer.Ordinal)
    {
        ["PLAYER"] = [0xFD, 0x01],
        ["STR_VAR_1"] = [0xFD, 0x02],
        ["STR_VAR_2"] = [0xFD, 0x03],
        ["STR_VAR_3"] = [0xFD, 0x04],
        ["RIVAL"] = [0xFD, 0x06],
    };

    private static readonly Dictionary<char, byte> Escapes = new()
    {
        ['n'] = 0xFE,  // new line
        ['l'] = 0xFA,  // scroll up a line
        ['p'] = 0xFB,  // new paragraph
    };

    // Characters charmap.txt writes escaped ('\'' = B4), which the state layout's charmap does not carry
    private static readonly Dictionary<char, byte> Escaped = new()
    {
        ['\''] = 0xB4,
    };

    private readonly IdTable _opcodes;
    private readonly IdTable _comparisons;
    private readonly GameText? _text;

    private ScriptEncoding(SdkLayout layout, GameText? text)
    {
        Layout = layout;
        _opcodes = Table(layout, "scriptCommands");
        _comparisons = Table(layout, "comparisonOperators");
        _text = text;
    }

    /// <summary>The build's layout the encoding comes from.</summary>
    public SdkLayout Layout { get; }

    /// <summary>Whether this build supplies the text encoding needed for message-bearing scripts.</summary>
    public bool HasTextEncoding => _text is not null;

    /// <summary>The script encoding of a build.</summary>
    /// <exception cref="NotSupportedException">The build's descriptor has no script opcodes or comparison operators.</exception>
    public static ScriptEncoding For(SdkLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return new ScriptEncoding(layout, layout.StateLayout?.Text);
    }

    /// <summary>The value of a script command (<c>SCR_OP_</c> without the prefix: <c>GOTO_IF</c>).</summary>
    /// <exception cref="NotSupportedException">The build has no such command.</exception>
    public byte Opcode(string command)
    {
        return _opcodes.TryGetValue("SCR_OP_" + command, out int value) && value is >= 0 and <= byte.MaxValue
            ? (byte)value
            : throw new NotSupportedException($"{Layout.Identity.GameId} has no script command SCR_OP_{command}.");
    }

    /// <summary>The byte the game's script comparisons use for <paramref name="comparison"/>, from the build's comparison constants.</summary>
    public byte ComparisonValue(Comparison comparison)
    {
        string name = comparison switch
        {
            Comparison.LessThan => "LESS_THAN",
            Comparison.Equal => "EQUAL",
            Comparison.GreaterThan => "GREATER_THAN",
            Comparison.LessThanOrEqual => "LESS_THAN_OR_EQUAL",
            Comparison.GreaterThanOrEqual => "GREATER_THAN_OR_EQUAL",
            Comparison.NotEqual => "NOT_EQUAL",
            _ => throw new ArgumentOutOfRangeException(nameof(comparison), comparison, null),
        };
        return checked((byte)_comparisons[name]);
    }

    /// <summary>A flag id from a <c>FLAG_</c> name or a number, checked to be one the game's accessors accept.</summary>
    public ushort Flag(string nameOrNumber) => Id(Layout.Flags, Layout.Ids.Flags, nameOrNumber);

    /// <summary>A var id from a <c>VAR_</c> name or a number, checked to be one the game's accessors accept.</summary>
    public ushort Var(string nameOrNumber) => Id(Layout.Vars, Layout.Ids.Vars, nameOrNumber);

    /// <summary>Checks a flag id the game accepts and fits the 2-byte operand.</summary>
    public ushort Flag(int id) => Checked(Layout.Flags, Layout.Ids.Flags, id, id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Checks a var id the game accepts and fits the 2-byte operand.</summary>
    public ushort Var(int id) => Checked(Layout.Vars, Layout.Ids.Vars, id, id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    /// Encodes message text, ended with 0xFF: charmap characters, <c>\n</c> (new line), <c>\l</c> (scroll), <c>\p</c> (paragraph), <c>{PLAYER}</c>,
    /// <c>{RIVAL}</c>, <c>{STR_VAR_1}</c>-<c>{STR_VAR_3}</c>, and the control codes <c>{COLOR c}</c>, <c>{HIGHLIGHT c}</c>, <c>{SHADOW c}</c> (a colour name such as <c>RED</c>, or 0-15), <c>{PAUSE n}</c>, <c>{SPEAKER n}</c> (a speaker ID 0-255), <c>{FONT_...}</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The text has something else, or a <c>$</c> (the terminator).</exception>
    /// <exception cref="NotSupportedException">The build has no text encoding; control-only scripts remain available.</exception>
    public byte[] EncodeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_text is null) throw new NotSupportedException($"{Layout.Identity.GameId} has no text encoding, so scripts cannot carry messages.");
        var bytes = new List<byte>(text.Length + 1);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\')
            {
                if (i + 1 < text.Length && Escapes.TryGetValue(text[i + 1], out byte escape))
                {
                    bytes.Add(escape);
                    i++;
                    continue;
                }

                throw new ArgumentException($"\"{text}\" has an escape the script builder does not write (\\n, \\l and \\p are).", nameof(text));
            }

            if (c == '{')
            {
                int end = text.IndexOf('}', i);
                string name = end > i ? text[(i + 1)..end] : "";
                if (!Placeholders.TryGetValue(name, out var code) && (code = Control(name)) is null)
                {
                    throw new ArgumentException($"\"{text}\" has {{{name}}}; the script builder writes {string.Join(", ", Placeholders.Keys.Select(k => "{" + k + "}"))}, " +
                        "{COLOR c}, {HIGHLIGHT c}, {SHADOW c}, {PAUSE n}, {SPEAKER n} and the {FONT_...} names.", nameof(text));
                }

                bytes.AddRange(code);
                i = end;
                continue;
            }

            if (c == '$' || (!_text.TryEncode(c, out byte value) && !Escaped.TryGetValue(c, out value)))
            {
                throw new ArgumentException($"'{c}' in \"{text}\" cannot be written in this game's text.", nameof(text));
            }

            bytes.Add(value);
        }

        bytes.Add(GameText.End);
        return [.. bytes];
    }

    // Text control codes with an operand (EXT_CTRL_CODE_BEGIN 0xFC, then the code), and the charmap's colour and font names
    private static readonly Dictionary<string, byte> ControlCodes = new(StringComparer.Ordinal)
    {
        ["COLOR"] = 0x01,
        ["HIGHLIGHT"] = 0x02,
        ["SHADOW"] = 0x03,
        ["PAUSE"] = 0x08,
        ["SPEAKER"] = 0x19,   // EXT_CTRL_CODE_SPEAKER: the speaker ID (0-255) whose name box the message opens
    };

    private static readonly Dictionary<string, byte> Colors = new(StringComparer.Ordinal)
    {
        ["TRANSPARENT"] = 0x00, ["WHITE"] = 0x01, ["DARK_GRAY"] = 0x02, ["LIGHT_GRAY"] = 0x03, ["RED"] = 0x04, ["LIGHT_RED"] = 0x05,
        ["GREEN"] = 0x06, ["LIGHT_GREEN"] = 0x07, ["BLUE"] = 0x08, ["LIGHT_BLUE"] = 0x09, ["DYNAMIC_COLOR1"] = 0x0A, ["DYNAMIC_COLOR2"] = 0x0B,
        ["DYNAMIC_COLOR3"] = 0x0C, ["DYNAMIC_COLOR4"] = 0x0D, ["DYNAMIC_COLOR5"] = 0x0E, ["DYNAMIC_COLOR6"] = 0x0F,
    };

    private static readonly Dictionary<string, byte> Fonts = new(StringComparer.Ordinal)
    {
        ["FONT_SMALL"] = 0x00, ["FONT_NORMAL"] = 0x01, ["FONT_SHORT"] = 0x02, ["FONT_NARROW"] = 0x07, ["FONT_SMALL_NARROW"] = 0x08,
        ["FONT_NARROWER"] = 0x0A, ["FONT_SMALL_NARROWER"] = 0x0B, ["FONT_SHORT_NARROW"] = 0x0C, ["FONT_SHORT_NARROWER"] = 0x0D,
        ["FONT_MALE"] = 0x01, ["FONT_FEMALE"] = 0x01,
    };

    private const byte ExtendedControl = 0xFC;
    private const byte FontControl = 0x06;

    // {COLOR RED}, {HIGHLIGHT 2}, {SHADOW LIGHT_GRAY}, {PAUSE 30}, {FONT_NARROW}: the bytes charmap.txt gives them
    private static byte[]? Control(string name)
    {
        if (Fonts.TryGetValue(name, out byte font))
        {
            return [ExtendedControl, FontControl, font];
        }

        string[] parts = name.Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !ControlCodes.TryGetValue(parts[0], out byte code))
        {
            return null;
        }

        bool anyByte = parts[0] is "PAUSE" or "SPEAKER";
        byte operand = !anyByte && Colors.TryGetValue(parts[1], out byte color) ? color
            : byte.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out byte number)
              && (anyByte || number < Colors.Count) ? number
            : throw new ArgumentException($"{{{name}}}: {parts[0]} takes {(parts[0] == "PAUSE" ? "a frame count 0-255" : parts[0] == "SPEAKER" ? "a speaker ID 0-255" : "a colour, " + string.Join(", ", Colors.Keys) + " or 0-15")}.", nameof(name));
        return [ExtendedControl, code, operand];
    }

    private static ushort Id(FlagVarRules rules, IdTable names, string nameOrNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameOrNumber);
        string s = nameOrNumber.Trim();
        int value = names.TryGetValue(s, out int named) ? named
            : s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && int.TryParse(s[2..], System.Globalization.NumberStyles.HexNumber, null, out int hex) ? hex
            : int.TryParse(s, out int number) ? number
            : throw new KeyNotFoundException($"This build has no {rules.Kind} named {s}.");
        return Checked(rules, names, value, s);
    }

    private static ushort Checked(FlagVarRules rules, IdTable names, int value, string written)
    {
        // Script operands are two bytes in every build, even where the game's ids are wider: an id beyond them is refused, not cut
        if (value is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"{rules.Kind} {written} (0x{value:X}) does not fit a script's 2-byte operand.");
        }

        if (!rules.IsValid((uint)value))
        {
            string name = names.NameOf(value) is { } n ? $"{n} (0x{value:X4})" : $"0x{value:X4}";
            throw new ArgumentOutOfRangeException(nameof(value), value, $"{rules.Kind} {name} is one the game's accessors refuse; a script using it would record a state rejection.");
        }

        return (ushort)value;
    }

    private static IdTable Table(SdkLayout layout, string name) => layout.Ids.Tables.TryGetValue(name, out var table) && table.Count > 0
        ? table
        : throw new NotSupportedException($"The API descriptor of {layout.Identity.GameId} has no {name} table; regenerate it with the script opcodes.");
}
