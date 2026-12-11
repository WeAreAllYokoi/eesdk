
namespace EmeraldExpansion.Sdk;

/// <summary>What starts an evolution (<c>enum EvolutionMode</c>).</summary>
public enum EvolutionTrigger
{
    /// <summary>Level-up rows and their conditions (<c>EVO_MODE_NORMAL</c>), as after a battle or a Rare Candy.</summary>
    LevelUp,
    /// <summary>An evolution item used from the bag (<c>EVO_MODE_ITEM_USE</c>).</summary>
    Item,
    /// <summary>The script trigger (<c>EVO_MODE_SCRIPT_TRIGGER</c>, <c>tryspecialevo</c>); the parameter is its trigger version.</summary>
    Script,
    /// <summary>Overworld rows (<c>EVO_MODE_OVERWORLD_SPECIAL</c>: spins, steps).</summary>
    OverworldSpecial,
}

/// <summary>The game's evolution check for one Pokémon: its target (0 for none) and whether the player could stop it.</summary>
public sealed record EvolutionCheck(uint Target, bool CanStop);

/// <summary>Where an <see cref="EvolutionRequest"/> is, from asking to finishing.</summary>
public enum EvolutionRequestState
{
    /// <summary>Waiting for an idle overworld boundary.</summary>
    Queued,
    /// <summary>The evolution scene runs.</summary>
    Active,
    /// <summary>The Pokémon evolved; the scene returned through this request.</summary>
    Completed,
    /// <summary>The player stopped it (B), or the request was cancelled before it started or by a reset.</summary>
    Cancelled,
    /// <summary>Nothing to evolve: no such Pokémon, an egg, no evolution for this trigger now, or the item is not in the bag.</summary>
    Refused,
    /// <summary>An exception was thrown while starting the scene or returning from it; <see cref="EvolutionRequest.Failure"/> holds it.</summary>
    Faulted,
    /// <summary>This mod's evolution scene was already running when the request reached the field, so it never started.</summary>
    Busy,
}

/// <summary>An evolution request. The scene's own end supplies completion.</summary>
public sealed class EvolutionRequest
{
    private readonly Lock _sync = new();
    private EvolutionRequestState _state = EvolutionRequestState.Queued;
    private Exception? _failure;
    internal EvolutionRequest(int slot) => Slot = slot;
    /// <summary>The party slot of the Pokémon to evolve.</summary>
    public int Slot { get; }
    /// <summary>Where the request is now. It is safe to read from any thread.</summary>
    public EvolutionRequestState State { get { lock (_sync) return _state; } }
    /// <summary>For a faulted request, the exception; otherwise null.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }
    /// <summary>The species before, and the one the scene evolved into (set when it started).</summary>
    public uint FromSpecies { get; internal set; }
    /// <summary>The species the scene evolves the Pokémon into, set when the scene starts; 0 until then or if it never starts.</summary>
    public uint ToSpecies { get; internal set; }

    /// <summary>
    /// Cancels the request while it is still queued. Once the scene runs, the player can stop it where the game allows,
    /// and a game reset ends it as cancelled.
    /// </summary>
    /// <returns>True when it was queued and is now cancelled.</returns>
    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state != EvolutionRequestState.Queued) return false;
            _state = EvolutionRequestState.Cancelled;
            return true;
        }
    }

    internal bool Start() { lock (_sync) { if (_state != EvolutionRequestState.Queued) return false; _state = EvolutionRequestState.Active; return true; } }
    internal void Finish(EvolutionRequestState state, Exception? failure = null) { lock (_sync) { _state = state; _failure = failure; } }
}

/// <summary>
/// Evolution for mods: the game's own check (<c>GetEvolutionTargetSpecies</c> with CHECK_EVO, mods' evolution methods
/// included) and a request that evolves a party Pokémon from the field as the game's own paths do: DO_EVO uses up what the
/// row's conditions consume, an evolution item is used up unless it is a key item, and the player may stop it only where
/// the game lets them. The scene returns to the field through this service.
/// </summary>
public sealed class GameEvolution
{
    private readonly ExpansionGame _game;
    private readonly uint _returnCallback, _returnToField, _afterEvolution;
    private readonly Lock _sync = new();
    private HashSet<EvolutionRequest> _requests => _inFlight.Current.Requests;
    private ref EvolutionRequest? _active => ref _inFlight.Current.Active;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly HashSet<EvolutionRequest> Requests = [];
        internal EvolutionRequest? Active;
    }

    /// <summary>
    /// The native functions and symbols evolution requests use. They are checked the first time
    /// <see cref="ExpansionGame.Evolution"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetEvolutionTarget", "ADMG_StartEvolution", "SetMainCallback2(ptr)->void", "CB2_ReturnToField()->void"],
        symbols: ["gCB2_AfterEvolution"]);

    internal GameEvolution(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "evolution requests");
        game.RequireCapability(Capabilities.FieldBoundary);
        _returnToField = game.Symbols.Address("CB2_ReturnToField") | 1u;
        _afterEvolution = game.Symbols.Address("gCB2_AfterEvolution");
        _returnCallback = game.Mod.RegisterNativeFunction("evolution:return-to-field", "void()", call =>
        {
            Return(call.Context);
            return 0;
        });
        game.Mod.Resetting += Reset;
    }

    /// <summary>What the party Pokémon in <paramref name="slot"/> would evolve into by <paramref name="trigger"/> now (no change made).</summary>
    public EvolutionCheck Check(GuestContext context, int slot, EvolutionTrigger trigger, uint itemOrParameter = 0)
    {
        if ((uint)slot >= (uint)_game.Party.Count) return new EvolutionCheck(0, false);
        uint stop = Guest.Machine.NativeMemory.Allocate(4, "sdk-evolution-can-stop");
        try
        {
            uint target = _game.Functions.Call(context, "ADMG_GetEvolutionTarget", _game.Party.AddressOf(slot), Mode(trigger), itemOrParameter, stop).Value;
            return new EvolutionCheck(target, target != 0 && Guest.Memory.Read32(stop) != 0);
        }
        finally { Guest.Machine.NativeMemory.Free(stop); }
    }

    /// <summary>
    /// Queue an evolution of the party Pokémon in <paramref name="slot"/>. It waits for an idle field, checks again, then
    /// starts the game's evolution scene; <paramref name="allowCancel"/> false keeps the player from stopping it.
    /// </summary>
    public EvolutionRequest Request(int slot, EvolutionTrigger trigger, uint itemOrParameter = 0, bool allowCancel = true)
    {
        var request = new EvolutionRequest(slot);
        lock (_sync) _requests.Add(request);
        _game.RunAtFieldBoundary(context => Start(context, request, trigger, itemOrParameter, allowCancel));
        return request;
    }

    private void Start(GuestContext context, EvolutionRequest request, EvolutionTrigger trigger, uint item, bool allowCancel)
    {
        if (!request.Start()) { lock (_sync) _requests.Remove(request); return; }
        bool returnSet = false;
        try
        {
            lock (_sync)
            {
                // The game runs one scene at a time, and gCB2_AfterEvolution returns through the active request
                if (_active is not null)
                {
                    request.Finish(EvolutionRequestState.Busy);
                    _requests.Remove(request);
                    return;
                }
            }
            if ((uint)request.Slot >= (uint)_game.Party.Count) { Refuse(request); return; }
            request.FromSpecies = (uint)_game.Party.Read(request.Slot).Species;
            Guest.Memory.Write32(_afterEvolution, _returnCallback);
            returnSet = true;
            lock (_sync) _active = request;
            uint target = _game.Functions.Call(context, "ADMG_StartEvolution", (uint)request.Slot, Mode(trigger), item, allowCancel ? 1u : 0u).Value;
            if (target == 0)
            {
                lock (_sync) _active = null;
                Guest.Memory.Write32(_afterEvolution, 0);
                Refuse(request);
                return;
            }
            request.ToSpecies = target;
        }
        catch (Exception error)
        {
            // No scene runs, so nothing is to return through this service: the game's own evolutions return their own way
            if (returnSet) Guest.Memory.Write32(_afterEvolution, 0);
            request.Finish(EvolutionRequestState.Faulted, error);
            lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
            throw;
        }
    }

    private void Refuse(EvolutionRequest request)
    {
        request.Finish(EvolutionRequestState.Refused);
        lock (_sync) _requests.Remove(request);
    }

    private void Return(GuestContext context)
    {
        EvolutionRequest? request;
        lock (_sync) { request = _active; _active = null; }
        try
        {
            _game.Functions.Call(context, "SetMainCallback2", _returnToField);
            if (request is null) return;
            bool evolved = (uint)request.Slot < (uint)_game.Party.Capacity && (uint)_game.Party.Read(request.Slot).Species == request.ToSpecies;
            request.Finish(evolved ? EvolutionRequestState.Completed : EvolutionRequestState.Cancelled);
        }
        catch (Exception error) { request?.Finish(EvolutionRequestState.Faulted, error); throw; }
        finally { if (request is not null) lock (_sync) _requests.Remove(request); }
    }

    private uint Mode(EvolutionTrigger trigger) => Named(trigger switch
    {
        EvolutionTrigger.LevelUp => "EVO_MODE_NORMAL",
        EvolutionTrigger.Item => "EVO_MODE_ITEM_USE",
        EvolutionTrigger.Script => "EVO_MODE_SCRIPT_TRIGGER",
        EvolutionTrigger.OverworldSpecial => "EVO_MODE_OVERWORLD_SPECIAL",
        _ => throw new ArgumentOutOfRangeException(nameof(trigger)),
    });

    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _requests) request.Finish(EvolutionRequestState.Cancelled);
            _requests.Clear();
            _active = null;
        }
    }

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value) : throw new InvalidDataException($"The descriptor measures no {name}.");
}

public sealed partial class ExpansionGame
{
    private GameEvolution? _evolution;
    /// <summary>Evolution checks and requests that run the game's own evolution scene from the field.</summary>
    public GameEvolution Evolution => CreateOnce(ref _evolution, () => new GameEvolution(this));
}
