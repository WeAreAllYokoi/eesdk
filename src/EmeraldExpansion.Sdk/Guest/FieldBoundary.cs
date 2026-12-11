using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Work a mod queued for the next gameplay-safe moment in the overworld. It runs inside the mod's own entry hook on
/// <c>Overworld_SendKeysToLinkIsRunning</c>, which <c>AgbMainLoop</c> calls once per frame right after reading the keys and
/// before any callback, task or script of that frame runs (src/main.c). That alone is only a frame boundary, so the work also
/// waits until the field is idle: the main callback is <c>CB2_Overworld</c>, no script is running
/// (<c>ScriptContext_IsEnabled() == 0</c>), the player's field controls are not locked (<c>ArePlayerFieldControlsLocked() == 0</c>)
/// and no battle is on (<c>gMain.inBattle == 0</c>). Until then it stays queued. The native host's scenario bridge waits for the
/// same predicate (GameStateBridge.IsFieldIdle), without the battle check.
/// </summary>
internal sealed class FieldBoundary
{
    internal const string BoundaryFunction = "Overworld_SendKeysToLinkIsRunning";

    private readonly ExpansionGame _game;
    private Queue<Action<GuestContext>> _queue => _inFlight.Current.Queue;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly Queue<Action<GuestContext>> Queue = new();
    }

    private readonly Lock _sync = new();
    private readonly uint _mainAddress;
    private readonly uint _callback2;
    private readonly uint _overworld;
    private readonly FieldAccess _inBattle;
    private bool _isInstalled;

    public FieldBoundary(ExpansionGame game)
    {
        _game = game;
        uint main = game.Symbols.Address("gMain");
        _callback2 = game.Layout.Access("Main", "callback2").AddressIn(main);
        _inBattle = game.Layout.Access("Main", "inBattle");
        _mainAddress = main;
        _overworld = game.Symbols.Address("CB2_Overworld") & ~1u;
    }

    /// <summary>How much work is waiting.</summary>
    public int Pending
    {
        get
        {
            lock (_sync)
            {
                return _queue.Count;
            }
        }
    }

    public void Enqueue(Action<GuestContext> work)
    {
        lock (_sync)
        {
            if (!_isInstalled)
            {
                // The hook belongs to the mod, so the mod runtime takes it back if the mod fails to load and blames the mod for
                // what the work throws.
                _game.Functions.Hook(BoundaryFunction, OnBoundary);
                _game.Mod.Resetting += Clear;
                _isInstalled = true;
            }

            _queue.Enqueue(work);
        }
    }

    /// <summary>The gameplay-safe predicate, at a moment no game code is mid-step.</summary>
    public bool IsFieldIdle(GuestContext context)
    {
        context.ThrowIfNotCurrent();
        return (Guest.Memory.Peek<uint>(_callback2) & ~1u) == _overworld
            && !_inBattle.ReadBool(_mainAddress)
            && (_game.Functions.Call(context, "ScriptContext_IsEnabled") & 0xFF) == 0
            && (_game.Functions.Call(context, "ArePlayerFieldControlsLocked") & 0xFF) == 0;
    }

    // Work queued while the boundary runs waits for the next one; the field is checked again before each item, because the
    // one before it may have started a script, a warp or a battle.
    private void OnBoundary(GuestContext context)
    {
        int count;
        lock (_sync)
        {
            count = _queue.Count;
        }

        for (int i = 0; i < count; i++)
        {
            if (!IsFieldIdle(context))
            {
                return;
            }

            Action<GuestContext>? work;
            lock (_sync)
            {
                if (!_queue.TryDequeue(out work))
                {
                    return;
                }
            }

            context.RunNested(work);
        }
    }

    // A reset starts the game over; work queued for the game that was running no longer applies.
    private void Clear()
    {
        lock (_sync)
        {
            _queue.Clear();
        }
    }
}
