using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>
/// One call of a C# script function from a script's <c>callnative</c> (<see cref="GameScripts.Native"/>): the script context the
/// game passed (<c>struct ScriptContext *ctx</c>), the script's flags and vars through the game's own accessors, <c>VAR_RESULT</c>,
/// the comparison result <c>goto_if</c> reads next, and whether the script waits a frame before its next command. Valid only
/// while the function runs.
/// </summary>
public sealed class ScriptCall
{
    private readonly ExpansionGame _game;
    private readonly ScriptContextLayout _layout;

    internal ScriptCall(ExpansionGame game, ScriptContextLayout layout, GuestContext context, uint scriptContext, string? script)
    {
        _game = game;
        _layout = layout;
        Context = context;
        Address = scriptContext;
        Script = script;
    }

    /// <summary>The game's registers and memory while the function runs; pass it to game functions and the SDK's accessors.</summary>
    public GuestContext Context { get; }

    /// <summary>The address of the script context (<c>ctx</c>).</summary>
    public uint Address { get; }

    /// <summary>The key of the composed script that called (<c>mod-id:name</c>), or null when it was not one of them.</summary>
    public string? Script { get; }

    /// <summary><c>VAR_RESULT</c>, which scripts read after a call (<c>compare VAR_RESULT, ...</c>).</summary>
    public uint Result
    {
        get => GetVar(_layout.Result);
        set => SetVar(_layout.Result, value);
    }

    /// <summary><c>ctx->data[index]</c> (0 to 3), what <c>loadword</c> and <c>msgbox</c> load.</summary>
    public uint Data(int index) => Guest.Memory.Peek<uint>(_layout.Data.ElementAddress(Address, CheckIndex(index)));

    /// <summary>Sets <c>ctx->data[index]</c> (0 to 3).</summary>
    public void SetData(int index, uint value) => Guest.Memory.Poke<uint>(_layout.Data.ElementAddress(Address, CheckIndex(index))) = value;

    /// <summary>
    /// Sets the comparison result the script's next <c>goto_if</c> or <c>call_if</c> reads, as <c>checkflag</c> does:
    /// <c>goto_if TRUE</c> jumps when it is true, <c>goto_if FALSE</c> when it is false.
    /// </summary>
    public void SetCondition(bool value) => Guest.Memory.Poke<byte>(_layout.ComparisonResult.AddressIn(Address)) = value ? (byte)1 : (byte)0;

    /// <summary>
    /// Makes the script wait for the next frame before its next command (<c>ctx->waitAfterCallNative</c>), so the game draws a
    /// frame first. The script then carries on where it was.
    /// </summary>
    public void WaitForNextFrame()
    {
        ref byte bits = ref Guest.Memory.Poke<byte>(Address + (uint)_layout.WaitAfterCallNative.Offset);
        bits |= (byte)(1 << _layout.WaitAfterCallNative.BitShift);
    }

    /// <summary>A var, through the game's <c>VarGet</c> (a <c>VAR_</c> name or a number).</summary>
    public uint GetVar(string var) => GetVar(_layout.Encoding.Var(var));

    /// <summary>Sets a var through the game's <c>VarSet</c>.</summary>
    public void SetVar(string var, uint value) => SetVar(_layout.Encoding.Var(var), value);

    /// <summary>A flag, through the game's <c>FlagGet</c> (a <c>FLAG_</c> name or a number).</summary>
    public bool GetFlag(string flag) => _game.Flags.Get(Context, _layout.Encoding.Flag(flag));

    /// <summary>Sets a flag through the game's <c>FlagSet</c>.</summary>
    public void SetFlag(string flag) => _game.Flags.Set(Context, _layout.Encoding.Flag(flag));

    /// <summary>Clears a flag through the game's <c>FlagClear</c>.</summary>
    public void ClearFlag(string flag) => _game.Flags.Clear(Context, _layout.Encoding.Flag(flag));

    private uint GetVar(ushort id) => _game.Vars.Get(Context, id);

    private void SetVar(ushort id, uint value) => _game.Vars.Set(Context, id, value);

    private static int CheckIndex(int index) => index is >= 0 and <= 3
        ? index
        : throw new ArgumentOutOfRangeException(nameof(index), index, "The script context has data[0] to data[3].");
}

/// <summary>Where a build keeps the script context's members, and <c>VAR_RESULT</c>.</summary>
internal sealed class ScriptContextLayout
{
    public ScriptContextLayout(ScriptEncoding encoding)
    {
        Encoding = encoding;
        var layout = encoding.Layout;
        Data = layout.Access("ScriptContext", "data");
        ComparisonResult = layout.Access("ScriptContext", "comparisonResult");
        ScriptPointer = layout.Access("ScriptContext", "scriptPtr");
        WaitAfterCallNative = layout.Struct("ScriptContext")["waitAfterCallNative"];
        if (!WaitAfterCallNative.IsBitField || WaitAfterCallNative.BitCount != 1)
        {
            throw new NotSupportedException($"ScriptContext.waitAfterCallNative of {layout.Identity.GameId} is not a 1-bit field.");
        }

        Result = encoding.Var("VAR_RESULT");
    }

    public ScriptEncoding Encoding { get; }

    public FieldAccess Data { get; }

    public FieldAccess ComparisonResult { get; }

    public FieldAccess ScriptPointer { get; }

    public FieldLayout WaitAfterCallNative { get; }

    public ushort Result { get; }
}
