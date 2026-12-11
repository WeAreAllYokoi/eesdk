using System.Buffers.Binary;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>A C# function battle scripts call with <c>callnative</c> (<see cref="GameBattleScripts.Native"/>).</summary>
public sealed class BattleScriptNative
{
    internal BattleScriptNative(string owner, string name, uint address)
    {
        Owner = owner;
        Name = name;
        Address = address;
    }

    /// <summary>The mod it belongs to.</summary>
    public string Owner { get; }

    /// <summary>Its name, for messages.</summary>
    public string Name { get; }

    /// <summary>Its guest address (Thumb bit set), what <c>callnative</c> carries.</summary>
    public uint Address { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Owner}:{Name} (0x{Address:X8})";
}

/// <summary>
/// Builds battle script bytecode for one build: a curated set of the game's battle script commands, each encoded as the build's
/// assembler macros (asm/macros/battle_script.inc) encode it and checked byte for byte against that assembler by the SDK's
/// battle script fixture. Jumps go to labels in the same script or to the game's own battle scripts by name
/// (<c>BattleScript_MoveEnd</c>). The game runs a move in C: <c>attackcanceler</c> does everything up to the damage, and
/// <c>BattleScript_MoveEnd</c> prints the critical hit and effectiveness messages and applies the additional effects. The
/// game's own script for every move, <c>BattleScript_MoveResolution</c>, is just those two:
/// <code>
/// attackcanceler; goto BattleScript_MoveEnd
/// </code>
/// The builder doesn't cover the full command set.
/// </summary>
public sealed class BattleScriptBuilder
{
    private readonly IdTable _opcodes;
    private readonly string _gameId;
    private readonly List<byte> _code = [];
    private readonly List<int?> _labels = [];
    private readonly Dictionary<string, ScriptLabel> _named = new(StringComparer.Ordinal);
    private readonly List<(int Offset, int Label)> _labelUses = [];
    private readonly List<(int Offset, string Symbol)> _symbolUses = [];

    /// <summary>A builder for battle scripts of the build <paramref name="layout"/> describes.</summary>
    /// <exception cref="NotSupportedException">The build's descriptor has no battle script opcodes.</exception>
    public BattleScriptBuilder(SdkLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _gameId = layout.Identity.GameId;
        _opcodes = layout.Ids.Tables.TryGetValue("battleScriptCommands", out var table) && table.Count > 0
            ? table
            : throw new NotSupportedException($"The API descriptor of {_gameId} has no battleScriptCommands table.");
    }

    /// <summary>The game's script every move ends with, <c>BattleScript_MoveEnd</c> (<c>moveendall</c>, <c>end</c>).</summary>
    public const string MoveEnd = "BattleScript_MoveEnd";

    /// <summary>How many bytes of code there are so far.</summary>
    public int Length => _code.Count;

    /// <summary>A new label, placed later with <see cref="Mark"/>.</summary>
    public ScriptLabel DefineLabel(string? name = null)
    {
        _labels.Add(null);
        return new ScriptLabel(_labels.Count - 1, name ?? $"label{_labels.Count - 1}");
    }

    /// <summary>The label with this name, defined the first time it is asked for.</summary>
    public ScriptLabel Label(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_named.TryGetValue(name, out var label))
        {
            _named[name] = label = DefineLabel(name);
        }

        return label;
    }

    /// <summary>Places a label here.</summary>
    /// <exception cref="InvalidOperationException">It is placed already.</exception>
    public BattleScriptBuilder Mark(ScriptLabel label)
    {
        CheckLabel(label);
        if (_labels[label.Index] is not null)
        {
            throw new InvalidOperationException($"Label {label.Name} is placed twice.");
        }

        _labels[label.Index] = _code.Count;
        return this;
    }

    /// <summary>
    /// <c>attackcanceler</c>: runs the move up to its damage: whether it can be used, accuracy, animation and the HP it takes.
    /// A move that fails, or misses every target, goes straight to the move's end, so the rest of the script doesn't run.
    /// </summary>
    public BattleScriptBuilder AttackCanceler() => Op("ATTACKCANCELER");

    /// <summary><c>attackanimation</c>.</summary>
    public BattleScriptBuilder AttackAnimation() => Op("ATTACKANIMATION");

    /// <summary><c>waitanimation</c>.</summary>
    public BattleScriptBuilder WaitAnimation() => Op("WAITANIMATION");

    /// <summary>
    /// <c>waitmessage</c>: waits for the message. A plain number is frames; build 41's <c>B_WAIT_TIME_LONG</c> (and _MED, _SHORT) is a
    /// count of units marked with <c>B_WAIT_TIME_UNITS</c>, which the game turns into frames with <c>B_WAIT_TIME_MULTIPLIER</c>.
    /// </summary>
    public BattleScriptBuilder WaitMessage(int frames) => Op("WAITMESSAGE").Half(Value(frames));

    /// <summary><c>pause</c>: waits a number of frames.</summary>
    public BattleScriptBuilder Pause(int frames) => Op("PAUSE").Half(Value(frames));

    /// <summary><c>printstring</c>: shows a battle string (<c>STRINGID_</c>), printed for the attacker.</summary>
    public BattleScriptBuilder PrintString(int stringId)
    {
        Op("PRINTSTRING").Half(Value(stringId));
        _code.Add(1);  // BS_ATTACKER, the macro's default
        return this;
    }

    /// <summary><c>playse</c>: plays a sound effect.</summary>
    public BattleScriptBuilder PlaySe(int song) => Op("PLAYSE").Half(Value(song));

    /// <summary><c>goto</c> a label.</summary>
    public BattleScriptBuilder Goto(ScriptLabel target) => Op("GOTO").Target(target);

    /// <summary><c>goto</c> one of the game's battle scripts by name (<c>BattleScript_MoveEnd</c>).</summary>
    public BattleScriptBuilder Goto(string gameScript) => Op("GOTO").Target(gameScript);

    /// <summary><c>goto BattleScript_MoveEnd</c>: the end every move's script reaches.</summary>
    public BattleScriptBuilder GotoMoveEnd() => Goto(MoveEnd);

    /// <summary><c>call</c> a label; it comes back on <c>return</c>.</summary>
    public BattleScriptBuilder Call(ScriptLabel target) => Op("CALL").Target(target);

    /// <summary><c>call</c> one of the game's battle scripts by name; it comes back on <c>return</c>.</summary>
    public BattleScriptBuilder Call(string gameScript) => Op("CALL").Target(gameScript);

    /// <summary><c>return</c>.</summary>
    public BattleScriptBuilder Return() => Op("RETURN");

    /// <summary><c>end</c>.</summary>
    public BattleScriptBuilder End() => Op("END");

    /// <summary><c>callnative</c>: calls a C# function (<see cref="GameBattleScripts.Native"/>); the script goes on after it.</summary>
    public BattleScriptBuilder CallNative(BattleScriptNative native)
    {
        ArgumentNullException.ThrowIfNull(native);
        return Op("CALLNATIVE").Word(native.Address);
    }

    /// <summary>The script, every label placed.</summary>
    /// <exception cref="InvalidOperationException">A label used is never placed.</exception>
    public BattleScriptProgram Build()
    {
        foreach (var (_, label) in _labelUses)
        {
            if (_labels[label] is null)
            {
                string name = _named.FirstOrDefault(n => n.Value.Index == label).Key ?? $"label{label}";
                throw new InvalidOperationException($"Label {name} is used but never placed.");
            }
        }

        return new BattleScriptProgram([.. _code], [.. _labelUses.Select(u => (u.Offset, _labels[u.Label] ?? throw new InvalidOperationException("A label is used but never placed.")))], [.. _symbolUses]);
    }

    /// <summary>The opcode of a battle script command (<c>B_SCR_OP_</c> without the prefix).</summary>
    /// <exception cref="NotSupportedException">The build has no such command.</exception>
    public byte Opcode(string command) => _opcodes.TryGetValue("B_SCR_OP_" + command, out int value) && value is >= 0 and <= byte.MaxValue
        ? (byte)value
        : throw new NotSupportedException($"{_gameId} has no battle script command B_SCR_OP_{command}.");

    private BattleScriptBuilder Op(string command)
    {
        _code.Add(Opcode(command));
        return this;
    }

    private BattleScriptBuilder Half(ushort value)
    {
        _code.Add((byte)value);
        _code.Add((byte)(value >> 8));
        return this;
    }

    private BattleScriptBuilder Word(uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        _code.AddRange(bytes);
        return this;
    }

    private BattleScriptBuilder Target(ScriptLabel label)
    {
        CheckLabel(label);
        _labelUses.Add((_code.Count, label.Index));
        return Word(0);
    }

    private BattleScriptBuilder Target(string gameScript)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameScript);
        _symbolUses.Add((_code.Count, gameScript));
        return Word(0);
    }

    private void CheckLabel(ScriptLabel label)
    {
        if (label.Index < 0 || label.Index >= _labels.Count)
        {
            throw new ArgumentException($"Label {label.Name} belongs to another builder.", nameof(label));
        }
    }

    private static ushort Value(int value) => value is >= 0 and <= ushort.MaxValue
        ? (ushort)value
        : throw new ArgumentOutOfRangeException(nameof(value), value, "A battle script's 2-byte operand holds 0 to 65535.");
}

/// <summary>
/// One built battle script: its code, the places that need its own address (labels) and the places that need the address of one
/// of the game's battle scripts (by name). Put it in a move effect's row with <see cref="BattleScriptRows.SetBattleScript"/>.
/// </summary>
public sealed class BattleScriptProgram
{
    private readonly byte[] _code;
    private readonly IReadOnlyList<(int Offset, int Target)> _local;
    private readonly IReadOnlyList<(int Offset, string Symbol)> _symbols;

    internal BattleScriptProgram(byte[] code, IReadOnlyList<(int Offset, int Target)> local, IReadOnlyList<(int Offset, string Symbol)> symbols)
    {
        _code = code;
        _local = local;
        _symbols = symbols;
    }

    /// <summary>How many bytes it takes.</summary>
    public int Length => _code.Length;

    /// <summary>The game's battle scripts it jumps to or calls, each once.</summary>
    public IReadOnlyList<string> References => [.. _symbols.Select(s => s.Symbol).Distinct()];

    /// <summary>The bytes of the script placed at <paramref name="address"/>, with the game's scripts' addresses from <paramref name="symbol"/>.</summary>
    public byte[] Link(uint address, Func<string, uint> symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        byte[] bytes = (byte[])_code.Clone();
        foreach (var (offset, target) in _local)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), checked(address + (uint)target));
        }

        foreach (var (offset, name) in _symbols)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), symbol(name));
        }

        return bytes;
    }
}

/// <summary>
/// One call of a C# battle script function from <c>callnative</c> (<see cref="GameBattleScripts.Native"/>): the battlers it is
/// about and the move. Change battlers through <see cref="Battler"/> (<see cref="BattlerState"/>). When the function returns, the
/// script goes on with its next command. Valid only while the function runs.
/// </summary>
public sealed class BattleScriptCall
{
    private readonly BattleScriptSymbols _symbols;

    internal BattleScriptCall(BattleScriptSymbols symbols, GuestContext context)
    {
        _symbols = symbols;
        Context = context;
    }

    /// <summary>The game's registers and memory while the function runs.</summary>
    public GuestContext Context { get; }

    /// <summary>The attacker (<c>gBattlerAttacker</c>).</summary>
    public int Attacker => Guest.Memory.Peek<byte>(_symbols.Attacker);

    /// <summary>The target (<c>gBattlerTarget</c>).</summary>
    public int Target => Guest.Memory.Peek<byte>(_symbols.Target);

    /// <summary>The move being used (<c>gCurrentMove</c>).</summary>
    public uint Move => Guest.Memory.Peek<uint>(_symbols.CurrentMove);

    /// <summary>A battler, to read and change (<see cref="Battle.Battler"/>).</summary>
    public BattlerState Battler(int index) => Battle.Battler(index);
}

/// <summary>Where a build keeps what battle script functions read.</summary>
internal sealed class BattleScriptSymbols(uint cursor, uint attacker, uint target, uint currentMove)
{
    public uint Cursor { get; } = cursor;

    public uint Attacker { get; } = attacker;

    public uint Target { get; } = target;

    public uint CurrentMove { get; } = currentMove;
}

/// <summary>
/// Your mod's battle scripts: build battle scripts for the move effects you add (<see cref="Content.ExpansionContent.MoveEffects"/>)
/// and give them C# functions to call.
/// </summary>
/// <example>
/// <code>
/// var battle = game.BattleScripts;
/// var boost = battle.Native("boost", call => call.Battler(call.Attacker).SetStatStage(BattleStat.Speed, 7));
/// var script = battle.Build(s => s
///     .AttackCanceler()
///     .CallNative(boost)
///     .GotoMoveEnd());
/// var effect = game.Content.Add(ExpansionContent.MoveEffects, "spark-burst", row => row
///     .CopyFrom("EFFECT_HIT")
///     .SetBattleScript(script, battle));
/// </code>
/// </example>
public sealed class GameBattleScripts
{
    private readonly ExpansionGame _game;
    private readonly BattleScriptSymbols _symbols;
    private readonly byte _callNative;

    internal GameBattleScripts(ExpansionGame game)
    {
        _game = game;
        var symbols = game.Symbols;
        _symbols = new BattleScriptSymbols(symbols.Address("gBattlescriptCurrInstr"), symbols.Address("gBattlerAttacker"),
            symbols.Address("gBattlerTarget"), symbols.Address("gCurrentMove"));
        _callNative = Builder().Opcode("CALLNATIVE");
    }

    /// <summary>A builder for one battle script.</summary>
    public BattleScriptBuilder Builder() => new(_game.Layout);

    /// <summary>
    /// Builds a battle script now, so a mistake fails your load; each game script it names must exist in this build, as a label
    /// in the cartridge that is not a C function (see <see cref="ScriptAddress"/>).
    /// </summary>
    /// <exception cref="KeyNotFoundException">The build has no symbol of a name the script uses.</exception>
    /// <exception cref="ArgumentException">A name the script uses is a C function, or data outside the cartridge and the extended ROM.</exception>
    public BattleScriptProgram Build(Action<BattleScriptBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var builder = Builder();
        build(builder);
        var program = builder.Build();
        foreach (string name in program.References)
        {
            _ = ScriptAddress(_game.Symbols, name);
        }

        return program;
    }

    // The game's battle scripts are untyped labels in its data (data/battle_scripts_*.s): in the cartridge, or in an extended
    // ROM's data past it when the build moves them there. What a build's symbols show at run time is a name's address and
    // whether it is a function, so a jump is refused into a C function or into RAM. A label of other game data (a text, a
    // table) cannot be told apart from a battle script by its symbol, and is taken.
    private const uint CartridgeStart = 0x08000000, CartridgeEnd = 0x0A000000, ExtendedStart = 0x40000000, ExtendedEnd = 0x50000000;

    /// <summary>The address of a game battle script a script jumps to.</summary>
    /// <exception cref="KeyNotFoundException">The build has no symbol <paramref name="name"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is a C function, or data outside the cartridge and the extended ROM.</exception>
    internal static uint ScriptAddress(IGameSymbols symbols, string name)
    {
        if (!symbols.TryGetAddress(name, out uint address))
        {
            throw new KeyNotFoundException($"This build has no battle script {name}.");
        }

        if (symbols.Function(address) is { } function)
        {
            throw new ArgumentException($"{name} is the C function {function}, not a battle script; a battle script jumps only to battle script labels.", nameof(name));
        }

        if (address is (< CartridgeStart or >= CartridgeEnd) and (< ExtendedStart or >= ExtendedEnd))
        {
            throw new ArgumentException($"{name} is data at 0x{address:X8}, outside the cartridge and the extended ROM, not a battle script.", nameof(name));
        }

        return address;
    }

    /// <summary>
    /// A C# function battle scripts call with <c>callnative</c>. It runs inside the battle script command, on the game thread;
    /// when it returns the script goes on with its next command. If it throws, the game stops and your mod is named: the battle
    /// would otherwise go on as if the call had done its work.
    /// </summary>
    public BattleScriptNative Native(string name, Action<BattleScriptCall> body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(body);
        string owner = _game.Mod.Manifest.Id;
        uint self = 0;
        self = _game.Mod.RegisterNativeFunction($"battle-script:{name}", "void()", call =>
        {
            // The game's Cmd_callnative calls the function with the cursor still on the command; the function moves it on
            uint cursor = Guest.Memory.Peek<uint>(_symbols.Cursor);
            if (Guest.Memory.Peek<byte>(cursor) != _callNative || Guest.Memory.Peek<uint>(cursor + 1) != self)
            {
                throw new InvalidOperationException($"{owner}'s battle script function {name} was called from 0x{cursor:X8}, which is not a callnative of it.");
            }

            try
            {
                body(new BattleScriptCall(_symbols, call.Context));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                throw new InvalidOperationException($"{owner}'s battle script function {name} failed, so the battle cannot go on: {e.Message}", e);
            }

            Guest.Memory.Poke<uint>(_symbols.Cursor) = cursor + 5;
            return 0;
        });
        return new BattleScriptNative(owner, name, self);
    }

    internal uint SymbolAddress(string name) => ScriptAddress(_game.Symbols, name);
}

/// <summary>Puts battle scripts in content rows.</summary>
public static class BattleScriptRows
{
    /// <summary>
    /// Sets a move effect's battle script: the script is placed in native memory, linked there to the game's scripts it names,
    /// and the row's <paramref name="field"/> points at it.
    /// </summary>
    public static IRowWriter SetBattleScript(this IRowWriter row, BattleScriptProgram program, GameBattleScripts scripts, string field = "battleScript")
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(scripts);
        return row.SetLinkedData(field, program.Length, address => program.Link(address, scripts.SymbolAddress), alignment: 1);
    }
}
