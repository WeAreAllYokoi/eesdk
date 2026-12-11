using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// A code the player can enter (<see cref="GameCodes.Register"/>): up to <see cref="MaxLength"/> characters the code screen's
/// keyboard can type (letters, digits, space and <c>. , ! ? ♂ ♀ / - … “ ” ‘ '</c>).
/// </summary>
/// <param name="Code">The text the player types.</param>
public sealed record CodeDefinition(string Code)
{
    /// <summary><c>CODE_NAME_LENGTH</c>: the most characters the code screen takes.</summary>
    public const int MaxLength = 11;

    // The code screen's keys (sKeyboardChars, src/naming_screen.c), besides letters
    private const string Keys = "0123456789 .,!?♂♀/-…“”‘'";

    /// <summary>Whether upper and lower case must match (the game's own <c>GetCodeFeedback</c> compares exactly).</summary>
    public bool CaseSensitive { get; init; } = true;

    /// <summary>Whether it works once per save: entering it again gives <see cref="CodeResult.AlreadyRedeemed"/>.</summary>
    public bool OneTime { get; init; }

    /// <summary>The code in the game's text, checked to be one the code screen can produce.</summary>
    /// <exception cref="ArgumentException">It is empty, too long, starts or ends with a space, or has a character the keyboard lacks.</exception>
    public byte[] Encode(ScriptEncoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (string.IsNullOrEmpty(Code) || Code.Length > MaxLength)
            throw new ArgumentException($"A code has 1 to {MaxLength} characters (CODE_NAME_LENGTH); \"{Code}\" has {Code?.Length ?? 0}.", nameof(Code));
        if (Code[0] == ' ' || Code[^1] == ' ')
            throw new ArgumentException($"\"{Code}\" starts or ends with a space, which the code screen does not keep apart from no character.", nameof(Code));
        foreach (char c in Code)
        {
            if (!char.IsAsciiLetter(c) && !Keys.Contains(c, StringComparison.Ordinal))
                throw new ArgumentException($"'{c}' in \"{Code}\" is not on the code screen's keyboard, so no player could enter it.", nameof(Code));
        }

        byte[] bytes = encoding.EncodeText(Code);
        return bytes.Length == Code.Length + 1 ? bytes[..^1] : throw new ArgumentException($"\"{Code}\" does not encode one byte per character.", nameof(Code));
    }
}

/// <summary>What entering a code gave, as the script reads it from <c>VAR_RESULT</c>.</summary>
public enum CodeResult
{
    /// <summary>0: no registered code matches (or nothing was entered).</summary>
    NoMatch = 0,

    /// <summary>1: a registered code matched and its owner's redemption ran.</summary>
    Matched = 1,

    /// <summary>2: a one-time code this save has redeemed already; nothing ran.</summary>
    AlreadyRedeemed = 2,
}

/// <summary>A code being redeemed: given to the registering mod's handler on the game thread, inside the script command.</summary>
public sealed class CodeRedemption
{
    internal CodeRedemption(GuestContext context, ContentKey code) => (Context, Code) = (context, code);

    /// <summary>The game thread's context, for the SDK services that grant things (flags, vars, items).</summary>
    public GuestContext Context { get; }

    /// <summary>The registered code that matched.</summary>
    public ContentKey Code { get; }
}

/// <summary>Where a <see cref="GameCodes.RequestEntry"/> is.</summary>
public enum CodeEntryState
{
    /// <summary>Waiting for an idle field.</summary>
    Queued,

    /// <summary>The code screen is open (or the runner is on its way to it).</summary>
    Open,

    /// <summary>The player entered a code and it was checked: see <see cref="CodeEntryRequest.Result"/>.</summary>
    Completed,

    /// <summary>The runner could not start, or a redemption handler threw.</summary>
    Failed,

    /// <summary>The game was reset before the player entered a code.</summary>
    Cancelled,

    /// <summary>Another code entry of this mod was still open when this one reached the field, so it didn't open.</summary>
    Busy,
}

/// <summary>A code entry asked for from C# (<see cref="GameCodes.RequestEntry"/>).</summary>
public sealed class CodeEntryRequest
{
    private readonly Lock _sync = new();
    private CodeEntryState _state = CodeEntryState.Queued;
    private CodeResult _result;
    private ContentKey? _code;
    private Exception? _failure;

    internal CodeEntryRequest()
    {
    }

    /// <summary>Where it is.</summary>
    public CodeEntryState State { get { lock (_sync) return _state; } }

    /// <summary>What the entry gave, once <see cref="CodeEntryState.Completed"/>.</summary>
    public CodeResult Result { get { lock (_sync) return _result; } }

    /// <summary>The registered code that matched, if one did.</summary>
    public ContentKey? Code { get { lock (_sync) return _code; } }

    /// <summary>Why it failed.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }

    internal void Set(CodeEntryState state, CodeResult result = CodeResult.NoMatch, ContentKey? code = null, Exception? failure = null)
    {
        lock (_sync) (_state, _result, _code, _failure) = (state, result, code, failure);
    }
}

/// <summary>
/// Codes the player enters: mods register codes while they load, the game's own code screen collects what the
/// player types (the upstream <c>special EnterCode</c>: the naming screen titled "Enter code:", into <c>gStringVar2</c>), and the
/// SDK compares it byte for byte with every mod's codes. A match runs the registering mod's handler and the script reads the
/// result from <c>VAR_RESULT</c> (<see cref="CodeResult"/>) to branch on what to say or give. The entered text is only compared,
/// never decoded or run. A code two mods register (equal once case is folded where either ignores case) fails the second load.
/// One-time codes are remembered in the registering mod's save data, so a new save can redeem them again.
/// </summary>
/// <example>
/// <code>
/// game.Codes.Register("bonus", new CodeDefinition("RARECANDY") { OneTime = true },
///     redemption => game.Vars.Set(redemption.Context, 0x4001, 1));
/// game.Scripts.Define("code-desk", s => game.Codes.EnterCode(s.Lock())
///     .GotoIf("VAR_RESULT", Comparison.Equal, (int)CodeResult.Matched, s.Label("ok"))
///     .MsgBox("Nothing happened.").Release().End()
///     .Mark(s.Label("ok")).MsgBox("The code worked!").Release().End());
/// </code>
/// </example>
public sealed class GameCodes
{
    private const string RunnerName = "admg-code-entry";
    private const string RedeemedPrefix = "code-redeemed:";
    private static readonly Lock s_sync = new();
    private static readonly List<Registration> s_codes = [];

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private ScriptNative? _check;
    private string? _runner;
    private ref CodeEntryRequest? _current => ref _inFlight.Current.Current;
    private HashSet<CodeEntryRequest> _open => _inFlight.Current.Open;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal CodeEntryRequest? Current;
        internal readonly HashSet<CodeEntryRequest> Open = [];
    }

    // A reset ends the entries waiting or open; the registered codes stay, as mods don't load again
    internal GameCodes(ExpansionGame game)
    {
        _game = game;
        game.Mod.Resetting += () =>
        {
            lock (_sync)
            {
                foreach (var request in _open) request.Set(CodeEntryState.Cancelled);
                _open.Clear();
                _current = null;
            }
        };
    }

    /// <summary>What code entry needs of the build: the upstream special and the buffer it fills.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(functions: ["EnterCode()->void", "ScrCmd_special"], symbols: ["gStringVar2", "gSpecials", "gSpecialsEnd"]);

    /// <summary>
    /// Registers a code of your mod, <c>your-mod-id:name</c>, while it loads. <paramref name="redeemed"/> runs on the game thread when
    /// a player enters it (each time, or once per save for a <see cref="CodeDefinition.OneTime"/> code); if it throws, the game stops
    /// and your mod is named, as for any script function.
    /// </summary>
    /// <exception cref="ArgumentException">The code cannot be entered (see <see cref="CodeDefinition.Encode"/>).</exception>
    /// <exception cref="InvalidOperationException">Another code, of any mod, already matches the same entry, or the name is taken.</exception>
    public ContentKey Register(string name, CodeDefinition definition, Action<CodeRedemption>? redeemed = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var key = new ContentKey(_game.Mod.Manifest.Id, name);
        key.Validate();
        _game.Validator.Require(Requirements, "code entry");
        var registration = new Registration(key, definition, definition.Encode(_game.Scripts.Encoding), redeemed, () => _game.SaveData);
        Add(registration, _game.Scripts.Encoding);
        return key;
    }

    /// <summary>
    /// Writes code entry into a script: <c>special EnterCode</c>, <c>waitstate</c>, then the SDK's check, which leaves a
    /// <see cref="CodeResult"/> in <c>VAR_RESULT</c>. Call it while your mod loads (the check is a script function of your mod).
    /// </summary>
    public ScriptBuilder EnterCode(ScriptBuilder script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return Entry(script, Check());
    }

    // special EnterCode; waitstate; callnative check
    internal static ScriptBuilder Entry(ScriptBuilder script, ScriptNative check) => script.Special("EnterCode").WaitState().CallNative(check);

    /// <summary>Writes only the check of what is in <c>gStringVar2</c>, for a script that opened the code screen itself.</summary>
    public ScriptBuilder CheckCode(ScriptBuilder script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return script.CallNative(Check());
    }

    /// <summary>Defines the SDK's code entry runner for <see cref="RequestEntry"/>; call it while your mod loads.</summary>
    public void Prepare()
    {
        lock (_sync)
        {
            if (_runner is not null) return;
            _game.Validator.Require(Requirements, "code entry");
            _game.RequireCapability(Capabilities.FieldBoundary);
            try
            {
                _game.Scripts.Define(RunnerName, s => EnterCode(s.LockAll()).ReleaseAll().End());
            }
            catch (InvalidOperationException e)
            {
                throw new InvalidOperationException("Code entry needs its runner script, defined while the mod loads: call game.Codes.Prepare() from your mod's load, not after the game starts.", e);
            }

            _runner = RunnerName;
        }
    }

    /// <summary>Opens the code screen at the next idle field moment and reports what the player entered.</summary>
    /// <exception cref="InvalidOperationException"><see cref="Prepare"/> was not called while the mod loaded.</exception>
    public CodeEntryRequest RequestEntry()
    {
        lock (_sync)
        {
            if (_runner is null) throw new InvalidOperationException("This mod has no code entry runner: call game.Codes.Prepare() while the mod loads.");
        }

        var request = new CodeEntryRequest();
        lock (_sync) _open.Add(request);
        _game.RunAtFieldBoundary(context =>
        {
            lock (_sync)
            {
                if (_current is not null)
                {
                    // One entry at a time: the code screen fills one buffer
                    _open.Remove(request);
                    request.Set(CodeEntryState.Busy);
                    return;
                }
                _current = request;
            }

            try
            {
                request.Set(CodeEntryState.Open);
                // RequestEntry checked the runner, which is never unset
                _game.Scripts.Run(context, _runner ?? throw new InvalidOperationException("This mod has no code entry runner."));
            }
            catch (Exception e)
            {
                lock (_sync) { _current = null; _open.Remove(request); }
                request.Set(CodeEntryState.Failed, failure: e);
                throw;
            }
        });
        return request;
    }

    /// <summary>
    /// Compares <paramref name="entered"/> (game text, up to its EOS) with every registered code: a match runs its redemption and,
    /// for a one-time code, records it. This is what the script check does with <c>gStringVar2</c>.
    /// </summary>
    public (CodeResult Result, ContentKey? Code) Redeem(GuestContext context, ReadOnlySpan<byte> entered) => Redeem(context, entered, _game.Scripts.Encoding);

    internal static (CodeResult Result, ContentKey? Code) Redeem(GuestContext context, ReadOnlySpan<byte> entered, ScriptEncoding encoding)
    {
        var match = Match(entered, encoding);
        if (match is null) return (CodeResult.NoMatch, null);
        string record = RedeemedPrefix + match.Key.Name;
        IModSaveData? save = match.Definition.OneTime ? match.Save() : null;
        if (save?.Get(record) is not null) return (CodeResult.AlreadyRedeemed, match.Key);
        match.Redeemed?.Invoke(new CodeRedemption(context, match.Key));
        save?.Set(record, [1]);
        return (CodeResult.Matched, match.Key);
    }

    // callnative check: gStringVar2 up to EOS, compared and redeemed; VAR_RESULT carries the result
    private ScriptNative Check()
    {
        lock (_sync)
        {
            return _check ??= _game.Scripts.Native("code-check", call =>
            {
                uint buffer = _game.Symbols.Address("gStringVar2");
                var entered = new List<byte>();
                for (uint i = 0; i < 0x100; i++)
                {
                    byte value = Guest.Memory.Read8(buffer + i);
                    if (value == GameTextEnd) break;
                    entered.Add(value);
                }

                CodeEntryRequest? request;
                lock (_sync)
                {
                    (request, _current) = (_current, null);
                    if (request is not null) _open.Remove(request);
                }
                try
                {
                    var (result, code) = Redeem(call.Context, [.. entered]);
                    call.SetVar("VAR_RESULT", (uint)result);
                    request?.Set(CodeEntryState.Completed, result, code);
                }
                catch (Exception e)
                {
                    request?.Set(CodeEntryState.Failed, failure: e);
                    throw;
                }
            });
        }
    }

    private const byte GameTextEnd = 0xFF;  // EOS

    internal sealed record Registration(ContentKey Key, CodeDefinition Definition, byte[] Bytes, Action<CodeRedemption>? Redeemed, Func<IModSaveData> Save);

    internal static void Add(Registration registration, ScriptEncoding encoding)
    {
        lock (s_sync)
        {
            foreach (var other in s_codes)
            {
                if (other.Key == registration.Key)
                    throw new InvalidOperationException($"Code {registration.Key} is registered twice.");
                bool fold = !other.Definition.CaseSensitive || !registration.Definition.CaseSensitive;
                if (Same(other.Bytes, registration.Bytes, fold, encoding))
                    throw new InvalidOperationException($"Code {registration.Key} (\"{registration.Definition.Code}\") is entered the same way as {other.Key} (\"{other.Definition.Code}\"); a player's entry must pick out one code.");
            }

            s_codes.Add(registration);
        }
    }

    internal static Registration? Match(ReadOnlySpan<byte> entered, ScriptEncoding encoding)
    {
        lock (s_sync)
        {
            foreach (var code in s_codes)
            {
                if (Same(code.Bytes, entered, !code.Definition.CaseSensitive, encoding)) return code;
            }
        }

        return null;
    }

    internal static void Remove(ContentKey key)
    {
        lock (s_sync) s_codes.RemoveAll(c => c.Key == key);
    }

    internal static void Reset()
    {
        lock (s_sync) s_codes.Clear();
    }

    // Byte for byte, or with the game's lower-case letters read as upper case (one charmap run each, a-z after A-Z)
    private static bool Same(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, bool fold, ScriptEncoding encoding)
    {
        if (a.Length != b.Length) return false;
        if (!fold) return a.SequenceEqual(b);
        byte upperA = encoding.EncodeText("A")[0], lowerA = encoding.EncodeText("a")[0], lowerZ = encoding.EncodeText("z")[0];
        static byte Fold(byte value, byte lowerA, byte lowerZ, byte upperA) => value >= lowerA && value <= lowerZ ? (byte)(value - lowerA + upperA) : value;
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- compares a[i] with b[i]
        for (int i = 0; i < a.Length; i++)
        {
            if (Fold(a[i], lowerA, lowerZ, upperA) != Fold(b[i], lowerA, lowerZ, upperA)) return false;
        }

        return true;
    }
}

public sealed partial class ExpansionGame
{
    private GameCodes? _codes;

    /// <summary>Codes the player enters on the game's code screen (<see cref="GameCodes"/>).</summary>
    public GameCodes Codes => CreateOnce(ref _codes, () => new GameCodes(this));
}
