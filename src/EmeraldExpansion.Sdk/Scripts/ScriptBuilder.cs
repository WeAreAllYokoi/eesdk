using System.Buffers.Binary;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>A place in the script being built, for <c>goto</c> and <c>call</c> (<see cref="ScriptBuilder.DefineLabel"/>).</summary>
public readonly record struct ScriptLabel(int Index, string Name);

/// <summary>
/// The built-in speaker names of <c>setspeaker</c> (<c>enum SpeakerNames</c>, include/constants/speaker_names.h): indices of
/// <c>gSpeakerNamesTable</c>. The script fixture checks them against the build's assembler.
/// </summary>
public enum SpeakerName
{
    /// <summary><c>SP_NAME_NONE</c>: no name box on the next message.</summary>
    None = 0,

    /// <summary><c>SP_NAME_MOM</c>.</summary>
    Mom = 1,

    /// <summary><c>SP_NAME_PLAYER</c>: the player's name.</summary>
    Player = 2,
}

/// <summary>A C# function scripts call with <c>callnative</c> (<see cref="GameScripts.Native"/>).</summary>
public sealed class ScriptNative
{
    internal ScriptNative(string owner, string name, uint address)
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
/// Builds event script bytecode for one build: a curated set of the game's script commands, each encoded exactly as the build's
/// own assembler macros (asm/macros/event.inc) encode it, checked byte for byte against that assembler by the SDK's script
/// fixture. Jumps go to labels in the same script or to other scripts by key (<c>name</c> for your mod's own, <c>mod-id:name</c>
/// for another mod's); message text is placed after the code. Script keys are resolved when the scripts are composed, as the
/// game starts.
/// <para>
/// Flags and vars are checked against the ids the build's accessors accept, and every operand against its width: nothing is
/// cut to fit. The builder doesn't cover the full command set or assemble script text.
/// </para>
/// </summary>
/// <example>
/// <code>
/// game.Scripts.Define("greeting", s => s
///     .Lock()
///     .GotoIfSet("FLAG_TEMP_1", s.Label("seen"))
///     .MsgBox("Hello, {PLAYER}!", MessageBox.Default)
///     .SetFlag("FLAG_TEMP_1")
///     .Mark(s.Label("seen"))
///     .Release()
///     .End());
/// </code>
/// </example>
public sealed class ScriptBuilder
{
    private const byte True = 1, False = 0;  // TRUE and FALSE as goto_if conditions (event.inc's goto_if_set and goto_if_unset)

    private readonly ScriptEncoding _encoding;
    private readonly string? _owner;
    private readonly List<byte> _code = [];
    private readonly List<int?> _labels = [];
    private readonly Dictionary<string, ScriptLabel> _named = new(StringComparer.Ordinal);
    private readonly List<(int Offset, int Label)> _labelUses = [];
    private readonly List<(int Offset, int Text)> _textUses = [];
    private readonly List<(int Offset, ContentKey Key)> _scriptUses = [];
    private readonly List<byte[]> _texts = [];
    private readonly Dictionary<string, int> _textIndex = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _dataIndex = new(StringComparer.Ordinal);
    private readonly List<(int Offset, ContentRef[] Items)> _itemLists = [];
    private readonly List<(int Offset, ContentRef Item)> _itemWords = [];
    private readonly List<(int Offset, ContentRef Map)> _mapWords = [];
    private readonly List<(int Offset, string Function, uint Addend)> _functionUses = [];
    private readonly List<(int Offset, string Function)> _specialUses = [];
    private readonly List<(int Offset, string Label)> _gameScriptUses = [];
    private readonly List<(int Offset, ContentRef Trainer)> _trainerWords = [];
    private int _implicitWaitState = -1;  // where the last implicit waitstate ended (event.inc's _last_implicit_waitstate)

    /// <summary>A builder for scripts of the build <paramref name="encoding"/> describes.</summary>
    /// <param name="encoding">The build's script facts.</param>
    /// <param name="owner">The mod the script belongs to: a script key without <c>mod-id:</c> is one of its scripts.</param>
    public ScriptBuilder(ScriptEncoding encoding, string? owner = null)
    {
        _encoding = encoding ?? throw new ArgumentNullException(nameof(encoding));
        _owner = owner;
    }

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
    public ScriptBuilder Mark(ScriptLabel label)
    {
        CheckLabel(label);
        if (_labels[label.Index] is not null)
        {
            throw new InvalidOperationException($"Label {label.Name} is placed twice.");
        }

        _labels[label.Index] = _code.Count;
        return this;
    }

    /// <summary><c>nop</c>: does nothing.</summary>
    public ScriptBuilder Nop() => Op("NOP");

    /// <summary><c>end</c>: ends the script.</summary>
    public ScriptBuilder End() => Op("END");

    /// <summary><c>return</c>: goes back to after the last <c>call</c>.</summary>
    public ScriptBuilder Return() => Op("RETURN");

    /// <summary><c>goto</c> a label.</summary>
    public ScriptBuilder Goto(ScriptLabel target) => Op("GOTO").Target(target);

    /// <summary><c>goto</c> a script by key (<c>name</c> or <c>mod-id:name</c>).</summary>
    public ScriptBuilder Goto(string script) => Op("GOTO").Target(script);

    /// <summary><c>call</c> a label; it comes back on <c>return</c>.</summary>
    public ScriptBuilder Call(ScriptLabel target) => Op("CALL").Target(target);

    /// <summary><c>call</c> a script by key (<c>name</c> or <c>mod-id:name</c>); it comes back on <c>return</c>.</summary>
    public ScriptBuilder Call(string script) => Op("CALL").Target(script);

    /// <summary><c>goto_if</c>: jumps when the last comparison matches.</summary>
    public ScriptBuilder GotoIf(Comparison condition, ScriptLabel target) => Op("GOTO_IF").Byte(_encoding.ComparisonValue(condition)).Target(target);

    /// <summary><c>goto_if</c> to a script by key.</summary>
    public ScriptBuilder GotoIf(Comparison condition, string script) => Op("GOTO_IF").Byte(_encoding.ComparisonValue(condition)).Target(script);

    /// <summary><c>call_if</c>: calls when the last comparison matches.</summary>
    public ScriptBuilder CallIf(Comparison condition, ScriptLabel target) => Op("CALL_IF").Byte(_encoding.ComparisonValue(condition)).Target(target);

    /// <summary><c>call_if</c> a script by key.</summary>
    public ScriptBuilder CallIf(Comparison condition, string script) => Op("CALL_IF").Byte(_encoding.ComparisonValue(condition)).Target(script);

    /// <summary><c>setflag</c>.</summary>
    public ScriptBuilder SetFlag(string flag) => Op("SETFLAG").Half(_encoding.Flag(flag));

    /// <summary><c>clearflag</c>.</summary>
    public ScriptBuilder ClearFlag(string flag) => Op("CLEARFLAG").Half(_encoding.Flag(flag));

    /// <summary><c>checkflag</c>: the comparison result is the flag (for <c>goto_if</c> 1 or 0).</summary>
    public ScriptBuilder CheckFlag(string flag) => Op("CHECKFLAG").Half(_encoding.Flag(flag));

    /// <summary><c>goto_if_set</c>: <c>checkflag</c>, then <c>goto_if TRUE</c>.</summary>
    public ScriptBuilder GotoIfSet(string flag, ScriptLabel target) => CheckFlag(flag).Op("GOTO_IF").Byte(True).Target(target);

    /// <summary><c>goto_if_unset</c>: <c>checkflag</c>, then <c>goto_if FALSE</c>.</summary>
    public ScriptBuilder GotoIfUnset(string flag, ScriptLabel target) => CheckFlag(flag).Op("GOTO_IF").Byte(False).Target(target);

    /// <summary><c>setvar</c>: a var to a value.</summary>
    public ScriptBuilder SetVar(string var, int value) => Op("SETVAR").Half(_encoding.Var(var)).Half(Value(value));

    /// <summary><c>addvar</c>: adds a value to a var (wrapping at 16 bits, as the game does).</summary>
    public ScriptBuilder AddVar(string var, int value) => Op("ADDVAR").Half(_encoding.Var(var)).Half(Value(value));

    /// <summary><c>subvar</c>: subtracts a value from a var.</summary>
    public ScriptBuilder SubVar(string var, int value) => Op("SUBVAR").Half(_encoding.Var(var)).Half(Value(value));

    /// <summary><c>copyvar</c>: one var to another.</summary>
    public ScriptBuilder CopyVar(string destination, string source) => Op("COPYVAR").Half(_encoding.Var(destination)).Half(_encoding.Var(source));

    /// <summary><c>compare_var_to_value</c>.</summary>
    public ScriptBuilder CompareVar(string var, int value) => Op("COMPARE_VAR_TO_VALUE").Half(_encoding.Var(var)).Half(Value(value));

    /// <summary><c>compare_var_to_var</c>.</summary>
    public ScriptBuilder CompareVars(string var1, string var2) => Op("COMPARE_VAR_TO_VAR").Half(_encoding.Var(var1)).Half(_encoding.Var(var2));

    /// <summary><c>compare_var_to_value</c>, then <c>goto_if</c>: jumps when <c>var condition value</c>.</summary>
    public ScriptBuilder GotoIf(string var, Comparison condition, int value, ScriptLabel target) => CompareVar(var, value).GotoIf(condition, target);

    /// <summary><c>lock</c>: freezes the object the player talks to and the player.</summary>
    public ScriptBuilder Lock() => Op("LOCK");

    /// <summary><c>faceplayer</c>: turns the object the player talks to toward the player.</summary>
    public ScriptBuilder FacePlayer() => Op("FACEPLAYER");

    /// <summary><c>release</c>: undoes <see cref="Lock"/>.</summary>
    public ScriptBuilder Release() => Op("RELEASE");

    /// <summary><c>lockall</c>: freezes every object.</summary>
    public ScriptBuilder LockAll() => Op("LOCKALL");

    /// <summary><c>releaseall</c>: undoes <see cref="LockAll"/>.</summary>
    public ScriptBuilder ReleaseAll() => Op("RELEASEALL");

    /// <summary><c>loadword</c>: a 32-bit value into the script context's <c>data[index]</c>.</summary>
    public ScriptBuilder LoadWord(int index, uint value) => Op("LOAD_WORD").Byte(Index(index)).Word(value);

    /// <summary><c>loadword</c> with the address of message text.</summary>
    public ScriptBuilder LoadText(int index, string text) => Op("LOAD_WORD").Byte(Index(index)).Text(text);

    /// <summary><c>callstd</c>: calls a standard script (<c>gStdScripts[function]</c>).</summary>
    public ScriptBuilder CallStd(byte function) => Op("CALL_STD").Byte(function);

    /// <summary><c>msgbox</c>: <c>loadword 0, text</c>, then <c>callstd type</c>.</summary>
    public ScriptBuilder MsgBox(string text, MessageBox type = MessageBox.Default) => LoadText(0, text).CallStd((byte)type);

    /// <summary><c>message</c>: starts showing text (see <see cref="WaitMessage"/>).</summary>
    public ScriptBuilder Message(string text) => Op("MESSAGE").Text(text);

    /// <summary><c>message NULL</c>: starts showing the text whose address is in <c>ctx->data[0]</c>, as <c>std_msgbox.inc</c> does.</summary>
    internal ScriptBuilder MessageFromData() => Op("MESSAGE").Word(0);

    /// <summary><c>waitmessage</c>: waits until the text is shown.</summary>
    public ScriptBuilder WaitMessage() => Op("WAITMESSAGE");

    /// <summary><c>closemessage</c>.</summary>
    public ScriptBuilder CloseMessage() => Op("CLOSEMESSAGE");

    /// <summary><c>waitbuttonpress</c>.</summary>
    public ScriptBuilder WaitButtonPress() => Op("WAITBUTTONPRESS");

    /// <summary>
    /// <c>waitstate</c>: stops the script until the game re-enables it (<c>ScriptContext_Enable</c>), as a menu does when it closes.
    /// Right after a command that already waits (a <c>special</c> of a waiting function, <c>callnative ..., waitstate=1</c>) it
    /// writes nothing, as the assembler ignores it there.
    /// </summary>
    public ScriptBuilder WaitState() => _implicitWaitState == _code.Count ? this : Op("WAITSTATE");

    /// <summary><c>callnative</c>: calls a C# function (<see cref="GameScripts.Native"/>).</summary>
    public ScriptBuilder CallNative(ScriptNative native)
    {
        ArgumentNullException.ThrowIfNull(native);
        return Op("CALLNATIVE").Word(native.Address);
    }

    /// <summary>
    /// <c>callnative function, requests_effects, waitstate</c>: calls one of the game's own script functions
    /// (<c>void function(struct ScriptContext *)</c>), resolved in the running build when the scripts are placed. Set
    /// <paramref name="requestsEffects"/> as the game's macros do for a function that calls <c>Script_RequestEffects</c> (it adds
    /// <c>ROM_SIZE</c> to the address, so effect analysis runs it); <paramref name="waitState"/> adds a <c>waitstate</c>. Operands
    /// the function reads are written by the typed commands built on it.
    /// </summary>
    /// <exception cref="NotSupportedException">The build's descriptor has no such function.</exception>
    /// <exception cref="ArgumentException">It is not a function a script can call (it takes other parameters).</exception>
    public ScriptBuilder CallNative(string function, bool requestsEffects = false, bool waitState = false)
    {
        string checkedFunction = GameFunction(function, special: false);
        Op("CALLNATIVE");
        _functionUses.Add((_code.Count, checkedFunction, requestsEffects ? ScriptGameFunctions.RomSize : 0));
        Word(0);
        return waitState ? ImplicitWaitState() : this;
    }

    /// <summary>
    /// <c>special function</c>: calls a function of the build's specials table (data/specials.inc) by name, numbered when the scripts
    /// are placed. A special the game marks as waiting (<c>waitstate=1</c>) is followed by a <c>waitstate</c>, as the macro writes it.
    /// </summary>
    /// <exception cref="NotSupportedException">The build's descriptor has no such function.</exception>
    /// <exception cref="ArgumentException">It takes parameters, so it is no special.</exception>
    public ScriptBuilder Special(string function)
    {
        string checkedFunction = GameFunction(function, special: true);
        return Op("SPECIAL").SpecialOperand(checkedFunction);
    }

    /// <summary><c>specialvar output, function</c>: <see cref="Special"/>, with the function's result in a var.</summary>
    public ScriptBuilder SpecialVar(string output, string function)
    {
        string checkedFunction = GameFunction(function, special: true);
        ushort var = _encoding.Var(output);
        return Op("SPECIALVAR").Half(var).SpecialOperand(checkedFunction);
    }

    /// <summary>
    /// <c>setvarword</c>: a var to a 32-bit value (<c>callnative ScrCmd_setvarword, requests_effects=1</c>). An added item's ID is
    /// filled in when the scripts are linked, as a 32-bit word, so it reaches a command through a var set with
    /// <see cref="SetVarWord(string, ContentRef)"/>.
    /// </summary>
    public ScriptBuilder SetVarWord(string var, uint value)
    {
        ushort id = _encoding.Var(var);
        return CallNative("ScrCmd_setvarword", requestsEffects: true).Half(id).Word(value);
    }

    /// <summary><c>setvarword</c> with an item's ID, added items getting their composed IDs when the scripts are linked.</summary>
    public ScriptBuilder SetVarWord(string var, ContentRef item)
    {
        ushort id = _encoding.Var(var);
        CallNative("ScrCmd_setvarword", requestsEffects: true).Half(id);
        _itemWords.Add((_code.Count, item));
        return Word(0);
    }

    /// <summary>
    /// <c>warp map, warp, x, y</c>: fades out and warps the player through the game's own warp (music, weather and the map's
    /// scripts behave as for any warp). <paramref name="map"/> is a base map (<c>MAP_ROUTE101</c>) or one a mod added
    /// (<c>mod-id:name</c>), resolved to its <c>MapId</c> when the scripts are linked. With <paramref name="warpId"/> 0 or more the player
    /// arrives on that warp of the map; otherwise at <paramref name="x"/>, <paramref name="y"/>. A <c>waitstate</c> follows, as the game's
    /// own scripts write it: the script must not end while the warp runs.
    /// </summary>
    public ScriptBuilder Warp(ContentRef map, int warpId = -1, int x = -1, int y = -1) => WarpCommand("WARP", map, warpId, x, y);

    /// <summary><c>warpsilent</c>: <see cref="Warp"/> without the warp sound.</summary>
    public ScriptBuilder WarpSilent(ContentRef map, int warpId = -1, int x = -1, int y = -1) => WarpCommand("WARPSILENT", map, warpId, x, y);

    /// <summary><c>warpdoor</c>: <see cref="Warp"/> with the door's closing animation.</summary>
    public ScriptBuilder WarpDoor(ContentRef map, int warpId = -1, int x = -1, int y = -1) => WarpCommand("WARPDOOR", map, warpId, x, y);

    private ScriptBuilder WarpCommand(string command, ContentRef map, int warpId, int x, int y)
    {
        if (warpId is < -1 or > 254)
            throw new ArgumentOutOfRangeException(nameof(warpId), warpId, "A warp ID is 0 to 254, or -1 for coordinates.");
        Op(command);
        _mapWords.Add((_code.Count, map));
        Word(0);
        return Byte(unchecked((byte)(sbyte)warpId)).Half(Coordinate(x)).Half(Coordinate(y)).ImplicitWaitState();
    }

    private static ushort Coordinate(int value) => value is >= -1 and <= short.MaxValue
        ? unchecked((ushort)(short)value)
        : throw new ArgumentOutOfRangeException(nameof(value), value, "A warp coordinate is 0 to 32767, or -1 for the warp's own.");

    /// <summary>
    /// <c>setspeaker</c> with text: the next message has a name box showing it (<c>callnative SetSpeaker</c>, <c>.4byte name</c>).
    /// The text is placed after the code like message text, so it lasts as long as the script. <c>release</c>, <c>releaseall</c>
    /// and <c>closemessage</c> end the speaker.
    /// </summary>
    public ScriptBuilder SetSpeaker(string text)
    {
        _encoding.EncodeText(text);  // refused before anything is written
        return CallNative("SetSpeaker").Text(text);
    }

    /// <summary><c>setspeaker SP_NAME_...</c>: a built-in name from <c>gSpeakerNamesTable</c>, or <see cref="SpeakerName.None"/> for no box.</summary>
    public ScriptBuilder SetSpeaker(SpeakerName name) =>
        Enum.IsDefined(name) ? CallNative("SetSpeaker").Word((uint)name) : throw new ArgumentOutOfRangeException(nameof(name), name, "Not an SP_NAME_ constant.");

    /// <summary>
    /// <c>setspeaker</c> with a mod's speaker (<see cref="GameSpeakers.Define"/>): its ID, read when this command is added, so a
    /// script defined while your mod loads reads it then. Reading a speaker's ID assigns every speaker's ID, after which no mod
    /// can define another speaker (<see cref="Speaker.Id"/>).
    /// </summary>
    public ScriptBuilder SetSpeaker(Speaker speaker) =>
        CallNative("SetSpeaker").Word((speaker ?? throw new ArgumentNullException(nameof(speaker))).Id);

    /// <summary>
    /// <c>showitemdescription</c>: shows the description header and icon of the item in <c>VAR_0x8006</c>, as the build's
    /// <c>OW_SHOW_ITEM_DESCRIPTIONS</c> selects (nothing when it is off). Pair it with <see cref="HideItemDescription"/>.
    /// </summary>
    public ScriptBuilder ShowItemDescription() => CallNative("ScriptShowItemDescription", requestsEffects: true).Byte(0);

    /// <summary><c>showberrydescription</c>: <see cref="ShowItemDescription"/> as berry scripts write it.</summary>
    public ScriptBuilder ShowBerryDescription() => CallNative("ScriptShowItemDescription", requestsEffects: true).Byte(1);

    /// <summary><c>hideitemdescription</c>: removes what <see cref="ShowItemDescription"/> showed.</summary>
    public ScriptBuilder HideItemDescription() => CallNative("ScriptHideItemDescription", requestsEffects: true);

    /// <summary><c>waitmovement localId</c>: waits until the object's movement ends.</summary>
    public ScriptBuilder WaitMovement(int localId) => Op("WAITMOVEMENT").Half(Value(localId));

    /// <summary>
    /// <c>applymovement localId, movements</c>: the object (a local ID or an <c>OBJ_EVENT_ID_</c>, such as the follower NPC) runs these
    /// <c>MOVEMENT_ACTION_</c> steps; the closing <c>step_end</c> is added. Wait for it with <see cref="WaitMovement"/>.
    /// </summary>
    public ScriptBuilder ApplyMovement(int localId, IReadOnlyList<int> actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ushort id = Value(localId);
        byte[] steps = [.. actions.Select(a => ByteValue(a, nameof(actions))), (byte)Named("MOVEMENT_ACTION_STEP_END")];
        Op("APPLYMOVEMENT").Half(id);
        return Data(steps);
    }

    /// <summary><c>hidefollower wait</c>: puts the following Pokémon away.</summary>
    public ScriptBuilder HideFollower(int wait = 1) => Op("HIDEFOLLOWER").Half(Value(wait));

    /// <summary>
    /// <c>setfollowernpc localId, flags, script, battlePartner</c>: an existing NPC starts following the player (<c>FNPC_</c> flags),
    /// after the following Pokémon is put away; nothing happens when there already is a follower NPC. <paramref name="script"/> is
    /// a script key run when the player talks to it.
    /// </summary>
    public ScriptBuilder SetFollowerNpc(int localId, int flags, string? script = null, int battlePartner = 0)
    {
        byte id = ByteValue(localId, nameof(localId));
        ushort flagBits = Value(flags), partner = Value(battlePartner);
        var done = DefineLabel();
        CheckFollowerNpc().CompareVar("VAR_RESULT", False).GotoIf(Comparison.NotEqual, done)
            .HideFollower().WaitMovement(Named("OBJ_EVENT_ID_FOLLOWER"))
            .CallNative("ScriptSetFollowerNPC").Byte(id).Half(flagBits).Byte(script is null ? False : True).Half(partner);
        (script is null ? Word(0) : Target(script)).UpdateFollowingMon();
        return Mark(done);
    }

    /// <summary><c>createfollowernpc gfx, flags, script, battlePartner</c>: a new follower NPC with these graphics.</summary>
    public ScriptBuilder CreateFollowerNpc(int graphicsId, int flags, string? script = null, int battlePartner = 0)
    {
        ushort gfx = Value(graphicsId), flagBits = Value(flags), partner = Value(battlePartner);
        CallNative("ScriptCreateFollowerNPC").Half(gfx).Half(flagBits);
        return (script is null ? Word(0) : Target(script)).Half(partner);
    }

    /// <summary><c>destroyfollowernpc</c>: removes the follower NPC.</summary>
    public ScriptBuilder DestroyFollowerNpc() => CallNative("ScriptDestroyFollowerNPC");

    /// <summary><c>facefollowernpc</c>: the player and the follower NPC face each other.</summary>
    public ScriptBuilder FaceFollowerNpc() => CallNative("ScriptFaceFollowerNPC");

    /// <summary><c>hidefollowernpc speed</c>: the follower NPC walks into the player and is hidden (speed 0 slow to 3 faster).</summary>
    public ScriptBuilder HideFollowerNpc(int speed = 1)
    {
        byte value = ByteValue(speed, nameof(speed));
        return CallNative("ScriptHideNPCFollower").Byte(value).WaitMovement(Named("OBJ_EVENT_ID_NPC_FOLLOWER")).CallNative("HideNPCFollower");
    }

    /// <summary><c>checkfollowernpc</c>: <c>VAR_RESULT</c> is whether there is a follower NPC.</summary>
    public ScriptBuilder CheckFollowerNpc() => CallNative("ScriptCheckFollowerNPC");

    /// <summary><c>updatefollowingmon</c>: updates the following Pokémon.</summary>
    public ScriptBuilder UpdateFollowingMon() => CallNative("ScriptUpdateFollowingMon");

    /// <summary><c>changefollowerbattler battlePartner</c>: the follower NPC's battle partner.</summary>
    public ScriptBuilder ChangeFollowerBattler(int battlePartner)
    {
        ushort partner = Value(battlePartner);
        return CallNative("ScriptChangeFollowerNPCBattlePartner").Half(partner);
    }

    /// <summary><c>setstaticoutbreak outbreakIndex, noReplacement</c>: starts one of the build's outbreaks (<c>OUTBREAK_ID_</c>).</summary>
    public ScriptBuilder SetStaticOutbreak(int outbreak, bool noReplacement = true)
    {
        ushort index = Value(outbreak);
        return CallNative("ScrCmd_setstaticoutbreak").Half(index).Byte(noReplacement ? True : False);
    }

    /// <summary><c>setdynamicoutbreak</c>: starts the outbreak described; with <paramref name="noReplacement"/> it fails while one is active.</summary>
    public ScriptBuilder SetDynamicOutbreak(int species, int level, int move1, int move2, int move3, int move4, int probability, int daysLeft, int map,
        bool noReplacement = true)
    {
        ushort[] fields = Values(species, level, move1, move2, move3, move4, probability, daysLeft, map);
        return CallNative("ScrCmd_setdynamicoutbreak").Halves(fields).Byte(noReplacement ? True : False);
    }

    /// <summary>
    /// <c>editoutbreak</c>: changes the active outbreak; a value left out keeps what the outbreak has (the macro's defaults:
    /// <c>SPECIES_NONE</c>, level 0, <c>MOVES_COUNT</c>, probability 0xFF, 0x3FFF days, <c>MAP_UNDEFINED</c>).
    /// </summary>
    public ScriptBuilder EditOutbreak(int? species = null, int? level = null, int? move1 = null, int? move2 = null, int? move3 = null, int? move4 = null,
        int? probability = null, int? daysLeft = null, int? map = null)
    {
        ushort[] fields = OutbreakFields(species, level, move1, move2, move3, move4, probability, daysLeft, map);
        return CallNative("ScrCmd_editoutbreak").Halves(fields);
    }

    /// <summary><c>clearactiveoutbreak</c>: ends the active outbreak (<c>editoutbreak daysLeft=0</c>).</summary>
    public ScriptBuilder ClearActiveOutbreak() => EditOutbreak(daysLeft: 0);

    /// <summary>
    /// <c>startoutbreak</c>: with <paramref name="outbreak"/>, that outbreak changed by the values given (<c>setstaticoutbreak</c>,
    /// then <c>editoutbreak</c>); without it, an outbreak of those values (<c>setdynamicoutbreak</c>).
    /// </summary>
    public ScriptBuilder StartOutbreak(int? outbreak = null, bool noReplacement = true, int? species = null, int? level = null, int? move1 = null,
        int? move2 = null, int? move3 = null, int? move4 = null, int? probability = null, int? daysLeft = null, int? map = null)
    {
        ushort[] fields = OutbreakFields(species, level, move1, move2, move3, move4, probability, daysLeft, map);
        if (outbreak is { } index)
        {
            SetStaticOutbreak(index, noReplacement);
            return CallNative("ScrCmd_editoutbreak").Halves(fields);
        }

        return CallNative("ScrCmd_setdynamicoutbreak").Halves(fields).Byte(noReplacement ? True : False);
    }

    /// <summary><c>checkhasactiveoutbreak</c>: <c>VAR_RESULT</c> is whether an outbreak is active.</summary>
    public ScriptBuilder CheckHasActiveOutbreak() => CallNative("ScrCmd_checkhasactiveoutbreak");

    /// <summary><c>getmassoutbreakdata var, dataField</c>: a field of the active outbreak (<c>OUTBREAK_DATA_</c>) into a var.</summary>
    public ScriptBuilder GetMassOutbreakData(string var, int dataField)
    {
        ushort id = _encoding.Var(var);
        byte field = ByteValue(dataField, nameof(dataField));
        return CallNative("ScrCmd_getmassoutbreakdata").Half(id).Byte(field);
    }

    /// <summary>
    /// <c>call</c> one of the game's own scripts by its label (such as <c>EventSnippet_RevealTrainer</c> or
    /// <c>Common_EventScript_OutOfCenterPartyHeal</c>), resolved in the running build when the scripts are placed. It comes back on
    /// its <c>return</c>; a label that ends with <c>end</c> ends the script.
    /// </summary>
    public ScriptBuilder CallGameScript(string label) => Op("CALL").GameScript(label);

    /// <summary><c>goto</c> one of the game's own scripts by its label.</summary>
    public ScriptBuilder GotoGameScript(string label) => Op("GOTO").GameScript(label);

    /// <summary><c>call</c> one of the game's trainer battle snippets (<see cref="TrainerSnippet"/>).</summary>
    public ScriptBuilder Call(TrainerSnippet snippet) => CallGameScript(TrainerSnippets.Label(snippet));

    /// <summary>
    /// <c>trainerbattle</c>: the 44 operand bytes of <c>struct _TrainerBattleParameter</c>, as asm/macros/event.inc writes them. The
    /// game builds the battle's steps from them (lock, face the player, reveal, music, intro, the battle, the defeat or post-battle
    /// script; a composer of <see cref="GameTrainerScripts"/> may change them). With <see cref="TrainerBattle.ContinueScript"/>, the
    /// commands written after this one run after the battle is won; otherwise the battle ends the script. The commands after it also
    /// run, with no battle, when the trainer is beaten already (and it isn't a rematch), or for a rematch the trainer isn't ready for
    /// or that has no rematch team.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A local id is not 0-255.</exception>
    public ScriptBuilder TrainerBattle(TrainerBattle battle)
    {
        ArgumentNullException.ThrowIfNull(battle);
        byte localA = ByteValue(battle.LocalIdA, nameof(battle.LocalIdA)), localB = ByteValue(battle.LocalIdB, nameof(battle.LocalIdB));
        foreach (string? text in (ReadOnlySpan<string?>)[battle.IntroTextA, battle.DefeatTextA, battle.IntroTextB, battle.DefeatTextB, battle.VictoryText, battle.CannotBattleText])
        {
            if (text is not null) _encoding.EncodeText(text); // refused before anything is written
        }

        int flags = (battle.Double ? 1 << 0 : 0) | (battle.Rematch ? 1 << 1 : 0) | (battle.PlayMusicA ? 1 << 2 : 0) | (battle.PlayMusicB ? 1 << 3 : 0)
            | (battle.ContinueScript ? 1 << 4 : 0) | (battle.FacePlayer ? 1 << 5 : 0) | (battle.SkipDefeatedCheck ? 1 << 7 : 0);
        int start = _code.Count + 1;
        Op("TRAINERBATTLE").Byte((byte)flags).Byte(localA).TrainerWord(battle.TrainerA)
            .TextOrNull(battle.IntroTextA).TextOrNull(battle.DefeatTextA).ScriptOrNull(battle.AfterWinScriptA)
            .Byte(localB);
        (battle.TrainerB is { } trainerB ? TrainerWord(trainerB) : Word(0))
            .TextOrNull(battle.IntroTextB).TextOrNull(battle.DefeatTextB).ScriptOrNull(battle.AfterWinScriptB)
            .TextOrNull(battle.VictoryText).TextOrNull(battle.CannotBattleText).Byte(0);
        int size = _encoding.Layout.Descriptor.Structs.TryGetValue("_TrainerBattleParameter", out var parameter) ? parameter.Size : TrainerBattleParameterSize;
        return _code.Count - start == size ? this
            : throw new NotSupportedException($"{_encoding.Layout.Identity.GameId}'s trainerbattle operand is {size} bytes, not the {TrainerBattleParameterSize} the SDK writes.");
    }

    /// <summary>
    /// Starts a multi battle (<see cref="MultiBattle"/>) and waits for it, as upstream's <c>multi_fixed_2_vs_2</c> /
    /// <c>multi_fixed_2_vs_1</c> do (<c>special SavePlayerParty</c>, the start, <c>waitstate</c>, the frontier party save,
    /// <c>special LoadPlayerParty</c>), with the start checked first (<c>callnative ADMG_ScriptStartMultiBattle</c>): when the game
    /// refuses it, nothing starts, the party is restored and the script goes to <paramref name="refused"/> with a
    /// <see cref="MultiBattleRefusal"/> in <c>VAR_RESULT</c>. After a battle <c>VAR_RESULT</c> is its outcome (<c>B_OUTCOME_*</c>); a
    /// multi battle never whites out and sets no defeat flags, so the script decides what follows.
    /// </summary>
    public ScriptBuilder StartMultiBattle(MultiBattle battle, ScriptLabel refused)
    {
        ArgumentNullException.ThrowIfNull(battle);
        CheckLabel(refused);
        if (!Enum.IsDefined(battle.Format)) throw new ArgumentOutOfRangeException(nameof(battle), battle.Format, "Not a multi battle format.");
        ushort partner = Value(battle.Partner);
        foreach (string? text in (ReadOnlySpan<string?>)[battle.DefeatTextA, battle.DefeatTextB])
        {
            if (text is not null) _encoding.EncodeText(text);
        }

        var notStarted = DefineLabel();
        var done = DefineLabel();
        Special("SavePlayerParty");
        CallNative("ADMG_ScriptStartMultiBattle").Half((ushort)battle.Format).TrainerWord(battle.OpponentA).TextOrNull(battle.DefeatTextA);
        (battle.OpponentB is { } opponentB ? TrainerWord(opponentB) : Word(0)).TextOrNull(battle.DefeatTextB).Half(partner);
        return GotoIf("VAR_RESULT", Comparison.GreaterThanOrEqual, (int)MultiBattleRefusal.InvalidFormat, notStarted)
            .Op("WAITSTATE")
            .SetVar("VAR_0x8004", Named("FRONTIER_UTIL_FUNC_SAVE_PARTY")).Special("CallFrontierUtilFunc").Special("LoadPlayerParty").Goto(done)
            .Mark(notStarted).Special("LoadPlayerParty").Goto(refused)
            .Mark(done);
    }

    // sizeof(struct _TrainerBattleParameter), packed: what trainerbattle's macro writes after the opcode
    private const int TrainerBattleParameterSize = 44;

    /// <summary>
    /// <c>pokenavcall text</c>: the PokéNav call window shows <paramref name="text"/>; follow it with <see cref="WaitMessage"/>, as
    /// the game's own scripts do. Text that starts with a speaker, or a <see cref="SetSpeaker(string)"/> before it, shows a PokéNav-style
    /// name box.
    /// </summary>
    public ScriptBuilder PokenavCall(string text) => Op("POKENAVCALL").Text(text);

    /// <summary><c>delay</c>: waits a number of frames.</summary>
    public ScriptBuilder Delay(int frames) => Op("DELAY").Half(Value(frames));

    /// <summary><c>playse</c>: plays a sound effect (a <c>SE_</c> song number).</summary>
    public ScriptBuilder PlaySe(int song) => Op("PLAYSE").Half(Value(song));

    /// <summary><c>waitse</c>: waits until the sound effect ends.</summary>
    public ScriptBuilder WaitSe() => Op("WAITSE");

    /// <summary>
    /// <c>pokemart</c>: opens the normal shop with these items, in this order. The list is placed after the script's texts as the
    /// build's mart lists are (<c>.align 2</c>, one <c>.4byte</c> item ID each, then <c>ITEM_NONE</c>); added items get their
    /// composed IDs when the scripts are linked. The script stops here and goes on when the player quits the shop.
    /// </summary>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    public ScriptBuilder Pokemart(IEnumerable<ContentRef> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ContentRef[] list = [.. items];
        if (list.Length == 0) throw new ArgumentException("A shop needs at least one item.", nameof(items));
        Op("POKEMART");
        _itemLists.Add((_code.Count, list));
        return Word(0);
    }

    /// <summary><c>pokemart</c> with a list the game already has (its address, such as <c>Pokemart_DefaultItemList</c>'s).</summary>
    public ScriptBuilder Pokemart(uint nativeList) =>
        nativeList == 0 ? throw new ArgumentOutOfRangeException(nameof(nativeList), "A shop list cannot be NULL.") : Op("POKEMART").Word(nativeList);

    /// <summary>The script: every label placed, every text encoded.</summary>
    /// <exception cref="InvalidOperationException">A label used is never placed.</exception>
    public ScriptProgram Build()
    {
        foreach (var (_, label) in _labelUses)
        {
            if (_labels[label] is null)
            {
                string name = _named.FirstOrDefault(n => n.Value.Index == label).Key ?? $"label{label}";
                throw new InvalidOperationException($"Label {name} is used but never placed.");
            }
        }

        // Code, then each text once in the order the code first uses it
        var image = new List<byte>(_code);
        var textOffsets = new int[_texts.Count];
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- writes textOffsets[i] for _texts[i]
        for (int i = 0; i < _texts.Count; i++)
        {
            textOffsets[i] = image.Count;
            image.AddRange(_texts[i]);
        }

        // Then each shop list, word aligned (scripts are placed on 4-byte boundaries): its IDs and an ITEM_NONE word
        var listOffsets = new List<(int Offset, int Target)>();
        var itemUses = new List<(int Offset, ContentRef Item)>(_itemWords);
        foreach (var (offset, items) in _itemLists)
        {
            while (image.Count % 4 != 0) image.Add(0);
            listOffsets.Add((offset, image.Count));
            foreach (var item in items)
            {
                itemUses.Add((image.Count, item));
                image.AddRange(new byte[4]);
            }

            image.AddRange(new byte[4]);
        }

        var local = _labelUses.Select(u => (u.Offset, _labels[u.Label] ?? throw new InvalidOperationException("A label is used but never placed.")))
            .Concat(_textUses.Select(u => (u.Offset, textOffsets[u.Text])))
            .Concat(listOffsets)
            .OrderBy(u => u.Offset)
            .ToList();
        return new ScriptProgram([.. image], _code.Count, local, [.. _scriptUses], itemUses, [.. _functionUses], [.. _specialUses], [.. _mapWords], [.. _gameScriptUses], [.. _trainerWords]);
    }

    // STD_OBTAIN_ITEM in asm/macros/event.inc: gStdScripts[0], which no descriptor measures
    private const byte StdObtainItem = 0;

    // VARS_START: setorcopyvar copies the var a source of this or above names instead of the number
    private const int VarsStart = 0x4000;

    /// <summary>
    /// <c>giveitem</c>: gives the player <paramref name="quantity"/> of <paramref name="item"/> (an <c>ITEM_</c> id) with the game's
    /// "obtained" message, as the macro does: <c>setorcopyvar VAR_0x8000, item</c>, <c>setorcopyvar VAR_0x8001, quantity</c>,
    /// <c>callstd STD_OBTAIN_ITEM</c>. <c>VAR_RESULT</c> is 0 when the bag had no room.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or 0x4000 or above, which <c>setorcopyvar</c> reads as a var.</exception>
    public ScriptBuilder GiveItem(int item, int quantity = 1)
    {
        ushort itemId = LiteralValue("giveitem", nameof(item), item, "setorcopyvar");
        ushort qty = LiteralValue("giveitem", nameof(quantity), quantity, "setorcopyvar");
        return Op("SETORCOPYVAR").Half(_encoding.Var("VAR_0x8000")).Half(itemId)
            .Op("SETORCOPYVAR").Half(_encoding.Var("VAR_0x8001")).Half(qty)
            .CallStd(StdObtainItem);
    }

    /// <summary>
    /// <c>giveitem</c> with a <see cref="ContentRef"/> item: writes <c>setvarword VAR_0x8000, item</c> in place of the first
    /// <c>setorcopyvar</c> (an added item's ID is filled in when the scripts are linked, as a 32-bit word, which only
    /// <c>setvarword</c>'s 4-byte operand takes), then <c>setorcopyvar VAR_0x8001, quantity</c> and <c>callstd STD_OBTAIN_ITEM</c>.
    /// <c>VAR_RESULT</c> is 0 when the bag had no room.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is negative or 0x4000 or above, which <c>setorcopyvar</c> reads as a var.</exception>
    public ScriptBuilder GiveItem(ContentRef item, int quantity = 1)
    {
        ushort qty = LiteralValue("giveitem", nameof(quantity), quantity, "setorcopyvar");
        return SetVarWord("VAR_0x8000", item)
            .Op("SETORCOPYVAR").Half(_encoding.Var("VAR_0x8001")).Half(qty)
            .CallStd(StdObtainItem);
    }

    /// <summary><c>checkitem</c>: sets <c>VAR_RESULT</c> to 1 if the bag has at least <paramref name="quantity"/> of <paramref name="item"/>, else 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder CheckItem(int item, int quantity = 1) => ItemCommand("CHECKITEM", "checkitem", item, quantity);

    /// <summary>
    /// <c>checkitem</c> with a <see cref="ContentRef"/> item: sets <paramref name="itemVar"/> with <see cref="SetVarWord(string, ContentRef)"/>
    /// (overwriting it) and passes that var's ID to <c>checkitem</c>. <c>VAR_RESULT</c> is 1 if the bag has at least <paramref name="quantity"/>, else 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder CheckItem(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005") =>
        ItemCommand("CHECKITEM", "checkitem", item, quantity, itemVar);

    /// <summary><c>additem</c>: adds <paramref name="quantity"/> of <paramref name="item"/> to the bag; <c>VAR_RESULT</c> is 1 on success, 0 if there was no room.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder AddItem(int item, int quantity = 1) => ItemCommand("ADDITEM", "additem", item, quantity);

    /// <summary>
    /// <c>additem</c> with a <see cref="ContentRef"/> item: sets <paramref name="itemVar"/> with <see cref="SetVarWord(string, ContentRef)"/>
    /// (overwriting it) and passes that var's ID to <c>additem</c>. <c>VAR_RESULT</c> is 1 on success, 0 if there was no room.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder AddItem(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005") =>
        ItemCommand("ADDITEM", "additem", item, quantity, itemVar);

    /// <summary><c>removeitem</c>: removes <paramref name="quantity"/> of <paramref name="item"/> from the bag; <c>VAR_RESULT</c> is 1 on success, 0 if the bag had fewer.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder RemoveItem(int item, int quantity = 1) => ItemCommand("REMOVEITEM", "removeitem", item, quantity);

    /// <summary>
    /// <c>removeitem</c> with a <see cref="ContentRef"/> item: sets <paramref name="itemVar"/> with <see cref="SetVarWord(string, ContentRef)"/>
    /// (overwriting it) and passes that var's ID to <c>removeitem</c>. <c>VAR_RESULT</c> is 1 on success, 0 if the bag had fewer.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder RemoveItem(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005") =>
        ItemCommand("REMOVEITEM", "removeitem", item, quantity, itemVar);

    /// <summary><c>checkitemspace</c>: sets <c>VAR_RESULT</c> to 1 if the bag has room for <paramref name="quantity"/> of <paramref name="item"/>, else 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder CheckItemSpace(int item, int quantity = 1) => ItemCommand("CHECKITEMSPACE", "checkitemspace", item, quantity);

    /// <summary>
    /// <c>checkitemspace</c> with a <see cref="ContentRef"/> item: sets <paramref name="itemVar"/> with <see cref="SetVarWord(string, ContentRef)"/>
    /// (overwriting it) and passes that var's ID to <c>checkitemspace</c>. <c>VAR_RESULT</c> is 1 if the bag has room, else 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is negative or 0x4000 or above, which the command reads as a var.</exception>
    public ScriptBuilder CheckItemSpace(ContentRef item, int quantity = 1, string itemVar = "VAR_0x8005") =>
        ItemCommand("CHECKITEMSPACE", "checkitemspace", item, quantity, itemVar);

    /// <summary><c>checkmoney</c>: sets <c>VAR_RESULT</c> to 1 if the player has at least <paramref name="amount"/> money, else 0.</summary>
    public ScriptBuilder CheckMoney(uint amount) => Op("CHECKMONEY").Word(amount);

    /// <summary><c>removemoney</c>: subtracts <paramref name="amount"/> from the player's money (clamped at 0).</summary>
    public ScriptBuilder RemoveMoney(uint amount) => Op("REMOVEMONEY").Word(amount);

    /// <summary><c>addmoney</c>: adds <paramref name="amount"/> to the player's money (clamped at <c>MAX_MONEY</c>).</summary>
    public ScriptBuilder AddMoney(uint amount) => Op("ADDMONEY").Word(amount);

    /// <summary>
    /// <c>showmoneybox</c>: opens the money box at (<paramref name="x"/>, <paramref name="y"/>), the tile of the box's top-left
    /// border corner (the game's 10x2-tile money window opens inside its border at <c>x + 1, y + 1</c>; operands 0 to 255).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/> or <paramref name="y"/> is outside 0 to 255.</exception>
    public ScriptBuilder ShowMoneyBox(int x = 0, int y = 0)
    {
        byte bx = ByteValue(x, nameof(x)), by = ByteValue(y, nameof(y));
        return Op("SHOWMONEYBOX").Byte(bx).Byte(by);
    }

    /// <summary><c>hidemoneybox</c>: closes the money box opened by <see cref="ShowMoneyBox"/>.</summary>
    public ScriptBuilder HideMoneyBox() => Op("HIDEMONEYBOX");

    /// <summary><c>updatemoneybox</c>: refreshes the money box opened by <see cref="ShowMoneyBox"/>.</summary>
    public ScriptBuilder UpdateMoneyBox() => Op("UPDATEMONEYBOX");

    /// <summary><c>fadescreen</c>: fades the screen to or from black or white and waits until the fade finishes (<c>gPaletteFade.active</c>).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a <see cref="ScreenFade"/> value.</exception>
    public ScriptBuilder FadeScreen(ScreenFade mode) =>
        Enum.IsDefined(mode) ? Op("FADESCREEN").Byte((byte)mode)
            : throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not a FADE_ constant.");

    /// <summary>
    /// <c>fadescreenspeed</c>: fades the screen with <paramref name="speed"/> (frames to wait between the fade's steps: 0 is
    /// <c>fadescreen</c>'s own pace, and larger is slower, 0 to 127) and waits until the fade finishes (<c>gPaletteFade.active</c>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a <see cref="ScreenFade"/> value, or <paramref name="speed"/> is outside 0 to 127.</exception>
    public ScriptBuilder FadeScreen(ScreenFade mode, int speed)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not a FADE_ constant.");
        if (speed is < 0 or > sbyte.MaxValue) throw new ArgumentOutOfRangeException(nameof(speed), speed, "Fade delay is 0 to 127.");
        return Op("FADESCREENSPEED").Byte((byte)mode).Byte((byte)speed);
    }

    // A game function a script calls, checked against the build's descriptor now; its address is resolved when the scripts are placed
    private string GameFunction(string function, bool special)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(function);
        string command = special ? "special" : "callnative";
        var layout = _encoding.Layout;
        if (!layout.Descriptor.TryGetPrototype(function, out var prototype))
            throw new NotSupportedException($"{layout.Identity.GameId} has no function {function}, so a script cannot {command} it.");
        if (prototype.IsConflicting)
            throw new ArgumentException($"{function} names static functions of several files in {layout.Identity.GameId}; a script cannot {command} it by name.", nameof(function));
        bool fits = special ? prototype.Parameters.Count == 0
            : prototype.Parameters.Count == 0 || (prototype.Parameters.Count == 1 && prototype.Parameters[0].Code == "ptr");
        return fits ? function : throw new ArgumentException(
            $"{function} is {prototype}; {command} calls {(special ? "a function of no parameters" : "a function of the script context")}.", nameof(function));
    }

    private ScriptBuilder SpecialOperand(string function)
    {
        _specialUses.Add((_code.Count, function));
        Half(0);
        return SpecialWaitStates.Names.Contains(function) ? ImplicitWaitState() : this;
    }

    private ScriptBuilder ImplicitWaitState()
    {
        Op("WAITSTATE");
        _implicitWaitState = _code.Count;
        return this;
    }

    // editoutbreak's and startoutbreak's operands, a value left out taking the macro's default from the build's names
    private ushort[] OutbreakFields(int? species, int? level, int? move1, int? move2, int? move3, int? move4, int? probability, int? daysLeft, int? map)
    {
        int moves = Named("MOVES_COUNT");
        return Values(species ?? Named("SPECIES_NONE"), level ?? 0, move1 ?? moves, move2 ?? moves, move3 ?? moves, move4 ?? moves, probability ?? 0xFF,
            daysLeft ?? 0x3FFF, map ?? Named("MAP_UNDEFINED"));
    }

    private int Named(string name) => _encoding.Layout.Descriptor.TryGetNamedValue(name, out long value) && value is >= 0 and <= ushort.MaxValue
        ? (int)value : throw new NotSupportedException($"{_encoding.Layout.Identity.GameId} has no {name}.");

    private static ushort[] Values(params int[] values) => [.. values.Select(Value)];

    private ScriptBuilder Halves(ushort[] values)
    {
        foreach (ushort value in values) Half(value);
        return this;
    }

    private ScriptBuilder Op(string command)
    {
        _code.Add(_encoding.Opcode(command));
        return this;
    }

    private ScriptBuilder Byte(byte value)
    {
        _code.Add(value);
        return this;
    }

    private ScriptBuilder Half(ushort value)
    {
        _code.Add((byte)value);
        _code.Add((byte)(value >> 8));
        return this;
    }

    private ScriptBuilder Word(uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        _code.AddRange(bytes);
        return this;
    }

    private ScriptBuilder Target(ScriptLabel label)
    {
        CheckLabel(label);
        _labelUses.Add((_code.Count, label.Index));
        return Word(0);
    }

    private ScriptBuilder Target(string script)
    {
        _scriptUses.Add((_code.Count, KeyOf(script)));
        return Word(0);
    }

    private ScriptBuilder TextOrNull(string? text) => text is null ? Word(0) : Text(text);

    private ScriptBuilder ScriptOrNull(string? script) => script is null ? Word(0) : Target(script);

    private ScriptBuilder TrainerWord(ContentRef trainer)
    {
        _trainerWords.Add((_code.Count, trainer));
        return Word(0);
    }

    private ScriptBuilder GameScript(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        _gameScriptUses.Add((_code.Count, label));
        return Word(0);
    }

    private ScriptBuilder Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!_textIndex.TryGetValue(text, out int index))
        {
            _texts.Add(_encoding.EncodeText(text));
            _textIndex[text] = index = _texts.Count - 1;
        }

        _textUses.Add((_code.Count, index));
        return Word(0);
    }

    // Raw bytes the script points at (movement steps), placed with its texts
    private ScriptBuilder Data(byte[] bytes)
    {
        string key = Convert.ToHexString(bytes);
        if (!_dataIndex.TryGetValue(key, out int index))
        {
            _texts.Add(bytes);
            _dataIndex[key] = index = _texts.Count - 1;
        }

        _textUses.Add((_code.Count, index));
        return Word(0);
    }

    private ContentKey KeyOf(string script)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(script);
        if (script.Contains(':', StringComparison.Ordinal))
        {
            return ContentKey.Parse(script);
        }

        var key = new ContentKey(_owner ?? throw new InvalidOperationException($"Script {script} has no mod id; write mod-id:{script}."), script);
        key.Validate();
        return key;
    }

    private void CheckLabel(ScriptLabel label)
    {
        if (label.Index < 0 || label.Index >= _labels.Count)
        {
            throw new ArgumentException($"Label {label.Name} belongs to another builder.", nameof(label));
        }
    }

    private ScriptBuilder ItemCommand(string op, string command, int item, int quantity) =>
        Op(op).Half(LiteralValue(command, nameof(item), item)).Half(LiteralValue(command, nameof(quantity), quantity));

    private ScriptBuilder ItemCommand(string op, string command, ContentRef item, int quantity, string itemVar)
    {
        ushort qty = LiteralValue(command, nameof(quantity), quantity);
        ushort var = _encoding.Var(itemVar);
        return SetVarWord(itemVar, item).Op(op).Half(var).Half(qty);
    }

    private static ushort LiteralValue(string command, string name, int value, string varReader = "the command") =>
        value is >= 0 and < VarsStart
            ? (ushort)value
            : throw new ArgumentOutOfRangeException(name, value, $"{command}'s {name} is 0 to 0x3FFF; {varReader} reads 0x4000 and above as a var.");

    private static ushort Value(int value) => value is >= 0 and <= ushort.MaxValue
        ? (ushort)value
        : throw new ArgumentOutOfRangeException(nameof(value), value, "A script's 2-byte operand holds 0 to 65535.");

    private static byte ByteValue(int value, string name) => value is >= 0 and <= byte.MaxValue
        ? (byte)value
        : throw new ArgumentOutOfRangeException(name, value, "A script's 1-byte operand holds 0 to 255.");

    private static byte Index(int index) => index is >= 0 and <= 3
        ? (byte)index
        : throw new ArgumentOutOfRangeException(nameof(index), index, "The script context has data[0] to data[3].");
}

/// <summary>
/// One built script: its code and texts as one image, the places that need its own address (labels, texts) and the places that
/// need other scripts' addresses (by key). <see cref="Link"/> writes the final bytes once it is placed.
/// </summary>
public sealed class ScriptProgram
{
    private readonly byte[] _image;
    private readonly IReadOnlyList<(int Offset, int Target)> _local;
    private readonly IReadOnlyList<(int Offset, ContentKey Key)> _scripts;
    private readonly IReadOnlyList<(int Offset, ContentRef Item)> _items;
    private readonly IReadOnlyList<(int Offset, string Function, uint Addend)> _functions;
    private readonly IReadOnlyList<(int Offset, string Function)> _specials;
    private readonly IReadOnlyList<(int Offset, ContentRef Map)> _maps;
    private readonly IReadOnlyList<(int Offset, string Label)> _gameScripts;
    private readonly IReadOnlyList<(int Offset, ContentRef Trainer)> _trainers;

    internal ScriptProgram(byte[] image, int codeLength, IReadOnlyList<(int Offset, int Target)> local, IReadOnlyList<(int Offset, ContentKey Key)> scripts,
        IReadOnlyList<(int Offset, ContentRef Item)>? items = null, IReadOnlyList<(int Offset, string Function, uint Addend)>? functions = null,
        IReadOnlyList<(int Offset, string Function)>? specials = null, IReadOnlyList<(int Offset, ContentRef Map)>? maps = null,
        IReadOnlyList<(int Offset, string Label)>? gameScripts = null, IReadOnlyList<(int Offset, ContentRef Trainer)>? trainers = null)
    {
        _maps = maps ?? [];
        _gameScripts = gameScripts ?? [];
        _trainers = trainers ?? [];
        _image = image;
        CodeLength = codeLength;
        _local = local;
        _scripts = scripts;
        _items = items ?? [];
        _functions = functions ?? [];
        _specials = specials ?? [];
    }

    /// <summary>The items it names (<c>setvarword</c> items, then its shop lists in list order), resolved to IDs when it is linked.</summary>
    public IReadOnlyList<ContentRef> Items => [.. _items.Select(i => i.Item)];

    /// <summary>The maps it warps to, resolved to <c>MapId</c>s when it is linked.</summary>
    public IReadOnlyList<ContentRef> Maps => [.. _maps.Select(m => m.Map)];

    /// <summary>The game functions it calls with <c>callnative</c> or <c>special</c>, each once, resolved in the running build when it is linked.</summary>
    public IReadOnlyList<string> GameFunctions => [.. GameFunctionUses.Select(u => u.Function).Distinct(StringComparer.Ordinal)];

    // Each game function it calls and whether it is called as a special
    internal IEnumerable<(string Function, bool Special)> GameFunctionUses =>
        _functions.Select(f => (f.Function, false)).Concat(_specials.Select(s => (s.Function, true))).Distinct();

    /// <summary>The game's own scripts it calls or jumps to by label, each once, resolved in the running build when it is linked.</summary>
    public IReadOnlyList<string> GameScripts => [.. _gameScripts.Select(s => s.Label).Distinct(StringComparer.Ordinal)];

    /// <summary>The trainers its <c>trainerbattle</c> commands name, resolved to IDs when it is linked (added ones by their composed IDs).</summary>
    public IReadOnlyList<ContentRef> Trainers => [.. _trainers.Select(t => t.Trainer)];

    /// <summary>How many bytes it takes: code, texts and shop lists.</summary>
    public int Length => _image.Length;

    /// <summary>How many bytes of it are code.</summary>
    public int CodeLength { get; }

    /// <summary>The scripts it jumps to or calls, by key, each once.</summary>
    public IReadOnlyList<ContentKey> References => [.. _scripts.Select(s => s.Key).Distinct()];

    /// <summary>
    /// The bytes of the script placed at <paramref name="address"/>, with other scripts' addresses from <paramref name="resolve"/>,
    /// the IDs of the items it names from <paramref name="resolveItem"/> and the game functions it calls from <paramref name="functions"/>.
    /// </summary>
    /// <exception cref="KeyNotFoundException"><paramref name="resolve"/> does not know a script it refers to, or the build lacks a function it calls.</exception>
    /// <exception cref="InvalidOperationException">
    /// It names items and no item resolver was given, or an item resolves to ITEM_NONE; or it calls game functions and none were given.
    /// </exception>
    public byte[] Link(uint address, Func<ContentKey, uint> resolve, Func<ContentRef, uint>? resolveItem = null, ScriptGameFunctions? functions = null,
        Func<ContentRef, uint>? resolveMap = null, Func<ContentRef, uint>? resolveTrainer = null)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        if (_maps.Count > 0 && resolveMap is null)
            throw new InvalidOperationException("This script warps to maps: link it with a map resolver.");
        if (_trainers.Count > 0 && resolveTrainer is null)
            throw new InvalidOperationException("This script names trainers: link it with a trainer resolver.");
        if (_gameScripts.Count > 0 && functions is null)
            throw new InvalidOperationException("This script calls the game's own scripts: link it with the running game's symbols.");
        if (_items.Count > 0 && resolveItem is null)
            throw new InvalidOperationException("This script names items: link it with an item resolver.");
        if ((_functions.Count > 0 || _specials.Count > 0) && functions is null)
            throw new InvalidOperationException("This script calls game functions: link it with the running game's functions.");
        byte[] bytes = (byte[])_image.Clone();
        foreach (var (offset, target) in _local)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), checked(address + (uint)target));
        }

        foreach (var (offset, key) in _scripts)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), resolve(key));
        }

        // The checks above refused a missing resolver for anything the script names, so one that is null has nothing to resolve
        if (resolveItem is not null)
        {
            foreach (var (offset, item) in _items)
            {
                // ITEM_NONE ends a shop list, so an item resolving to 0 would cut it short (and names no item for setvarword)
                uint id = resolveItem(item);
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), id != 0 ? id
                    : throw new InvalidOperationException($"Item {item} is ITEM_NONE, which names no item and ends a shop list."));
            }
        }

        if (resolveMap is not null)
        {
            foreach (var (offset, map) in _maps)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), resolveMap(map));
            }
        }

        if (functions is not null)
        {
            foreach (var (offset, function, addend) in _functions)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), functions.Native(function) + addend);
            }

            foreach (var (offset, label) in _gameScripts)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), functions.Script(label));
            }
        }

        if (resolveTrainer is not null)
        {
            foreach (var (offset, trainer) in _trainers)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), resolveTrainer(trainer));
            }
        }

        if (functions is not null)
        {
            foreach (var (offset, function) in _specials)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), functions.Special(function));
            }
        }

        return bytes;
    }
}
