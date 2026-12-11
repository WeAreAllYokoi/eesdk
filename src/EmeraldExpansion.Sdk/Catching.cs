using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Refusing Poké Ball throws for a single battle with a mod's own message.
/// <para>
/// Accessing <see cref="ExpansionGame.Catching"/> during <see cref="IMod.Load"/> binds <c>WE_FLAG_NO_CATCHING</c> to its
/// reserved feature-binding flag and installs the battle/save hooks. Every mod that uses <see cref="ExpansionGame.Catching"/>
/// enables the same <c>WE_FLAG_NO_CATCHING</c> binding (all agree on <c>1</c>, so <see cref="GameConfig"/> records no
/// conflict), and shares the per-machine battle state so the first <see cref="RefuseCatching"/> message in a battle wins
/// across all mods. During a battle, <see cref="RefuseCatching"/> sets that flag and records the message;
/// <c>CannotUseItemsInBattle</c> compares <c>gStringVar4</c> against <c>sText_CantThrowPokeBall_Disabled</c> and replaces it
/// with the mod's message before <c>DisplayItemMessage</c> (or <c>DisplayItemMessageInBattlePyramid</c>) prints it.
/// </para>
/// <para>
/// The refusal ends when the battle ends (<see cref="GameEvents.BattleEnded"/>), when a save is loaded or continued
/// (<see cref="GameEvents.SaveLoaded"/>, <see cref="GameEvents.ContinueGame"/>, so a save written mid-battle cannot keep a
/// refusal active across a reload), and at the start of the next battle (<c>CB2_InitBattleInternal</c> clears the refusal
/// before calling the original function while <c>gMain.inBattle</c> is still clear, which covers battles that end without
/// <c>ReturnFromBattleToOverworld</c> such as a whiteout via <c>CB2_WhiteOut</c>). <c>WE_FLAG_NO_CATCHING</c> is cleared
/// only when <see cref="RefuseCatching"/> set it in that battle (leaving a flag set by another mod or script alone), while
/// the recorded message is always cleared. Because that clear runs before any mod's <see cref="GameEvents.BattleStarted"/>
/// handler, a mod that calls <see cref="RefuseCatching"/> in <see cref="GameEvents.BattleStarted"/> always wins against the
/// clear.
/// </para>
/// </summary>
public sealed class GameCatching
{
    private const string BindingOption = "WE_FLAG_NO_CATCHING";

    // Shared across every mod's ExpansionGame so the first RefuseCatching call in a battle wins across mods
    private static readonly PerMachine<CatchingBattleState> BattleState = new();

    private readonly ExpansionGame _game;
    private readonly ushort _catchFlag;
    private readonly uint _main;
    private readonly FieldAccess _inBattle;
    private readonly uint _stringVar4;
    private readonly uint _disabledTextAddress;
    private readonly ScriptEncoding _encoding;
    private byte[]? _disabledText;

    private sealed class CatchingBattleState
    {
        public byte[]? EncodedMessage;
        public bool FlagSetBySdk;
    }

    internal GameCatching(ExpansionGame game)
    {
        _game = game;
        game.Config.Configure(BindingOption, 1u);
        _catchFlag = game.Config.SlotOf(BindingOption);
        _main = game.Symbols.Address("gMain");
        _inBattle = game.Layout.Access("Main", "inBattle");
        _stringVar4 = game.Symbols.Address("gStringVar4");
        _disabledTextAddress = game.Symbols.Address("sText_CantThrowPokeBall_Disabled");
        _encoding = ScriptEncoding.For(game.Layout);

        game.Events.BattleEnded += e => ClearBattleRefusal(e.Guest);
        game.Events.SaveLoaded += e => ClearBattleRefusal(e.Guest);
        game.Events.ContinueGame += e => ClearBattleRefusal(e.Guest);
        game.Functions.Wrap("CB2_InitBattleInternal", OnInitBattleInternal);
        game.Functions.Wrap("CannotUseItemsInBattle", OnCannotUseItemsInBattle);
    }

    /// <summary>
    /// Refuses Poké Ball throws for the remainder of the current battle and shows <paramref name="message"/> when the player
    /// tries to use a ball.
    /// <para>
    /// <paramref name="message"/> uses the script text syntax (<see cref="ScriptEncoding.EncodeText"/>): two lines separated by
    /// <c>\n</c> and the game's control codes (<c>{PLAYER}</c>, <c>{COLOR RED}</c>, etc.) are supported. If several mods call
    /// this in the same battle, the first message wins.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="message"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="message"/> is empty or contains characters or control codes the game cannot encode.</exception>
    /// <exception cref="InvalidOperationException">Not on the game thread, <paramref name="context"/> is not current, or the game is not in a battle (<c>gMain.inBattle</c> is clear).</exception>
    public void RefuseCatching(GuestContext context, string message)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrEmpty(message);
        if (!Guest.Machine.IsGameThread)
        {
            throw new InvalidOperationException("RefuseCatching can only be called on the game thread.");
        }

        context.ThrowIfNotCurrent();
        if (!_inBattle.ReadBool(_main))
        {
            throw new InvalidOperationException("RefuseCatching can only be called during a battle.");
        }

        byte[] encoded = _encoding.EncodeText(message);
        var state = BattleState.Current;
        state.EncodedMessage ??= encoded;
        state.FlagSetBySdk = true;
        _game.Flags.Set(context, _catchFlag);
    }

    private void ClearBattleRefusal(GuestContext context)
    {
        var state = BattleState.Current;
        bool shouldClearFlag = state.FlagSetBySdk;
        state.EncodedMessage = null;
        state.FlagSetBySdk = false;
        if (shouldClearFlag)
        {
            _game.Flags.Clear(context, _catchFlag);
        }
    }

    private void OnInitBattleInternal(GuestContext context, Action next)
    {
        if (!_inBattle.ReadBool(_main))
        {
            ClearBattleRefusal(context);
        }

        next();
    }

    private void OnCannotUseItemsInBattle(GuestContext context, Action next)
    {
        next();
        if (Guest.Machine.IsUnwinding || context.Result == 0)
        {
            return;
        }

        if (BattleState.Current.EncodedMessage is not { } message)
        {
            return;
        }

        if (MatchesBytes(_stringVar4, GetDisabledText()))
        {
            uint buffer = context.Reserve(message.Length);
            context.WriteBytes(buffer, message);
            _game.Functions.Call(context, "StringExpandPlaceholders", _stringVar4, buffer);
        }
    }

    private byte[] GetDisabledText()
    {
        if (_disabledText is not null)
        {
            return _disabledText;
        }

        var bytes = new List<byte>();
        for (uint offset = 0; ; offset++)
        {
            byte value = Guest.Memory.Read8(_disabledTextAddress + offset);
            bytes.Add(value);
            if (value == 0xFF)
            {
                break;
            }
        }

        return _disabledText = [.. bytes];
    }

    private static bool MatchesBytes(uint address, byte[] expected)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            if (Guest.Memory.Read8(address + (uint)i) != expected[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Pure comparison helper for tests.</summary>
    internal static bool MatchesEncodedText(ReadOnlySpan<byte> actual, ReadOnlySpan<byte> expected) =>
        actual.Length >= expected.Length && actual[..expected.Length].SequenceEqual(expected);
}

public sealed partial class ExpansionGame
{
    private GameCatching? _catching;

    /// <summary>
    /// Refusing Poké Ball throws for one battle with a mod's own message (<see cref="GameCatching"/>). Access this in
    /// <see cref="IMod.Load"/> so <c>WE_FLAG_NO_CATCHING</c> can be bound before relocations freeze.
    /// </summary>
    public GameCatching Catching => CreateOnce(ref _catching, () =>
    {
        RequireCapability(Capabilities.Catching);
        return new GameCatching(this);
    });
}
