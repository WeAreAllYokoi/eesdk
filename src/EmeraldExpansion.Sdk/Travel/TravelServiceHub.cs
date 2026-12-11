using ADMG101.ModApi.Presentation;
using ADMG101.ModApi.Servers;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>Per-game-instance state for fast-travel journeys and the active <see cref="PictureEffect"/>.</summary>
internal sealed class JourneyMachineState
{
    public PictureEffect Effect { get; set; } = PictureEffect.None;

    public TravelCaptain? ActiveTakeOffCaptain { get; set; }

    public TravelDestination? ActiveTakeOffDestination { get; set; }

    public ITravelJourney? ActiveTakeOffJourney { get; set; }

    public int TakeOffFrame { get; set; }

    public PendingArrival? PendingArrival { get; set; }

    public ActiveArrival? ActiveArrival { get; set; }

    public TravelCaptain? ParkedCaptain { get; set; }

    /// <summary>The parked Captain's own mod's game, which their journey's context carries.</summary>
    public ExpansionGame? ParkedGame { get; set; }

    public ITravelJourney? ParkedJourney { get; set; }

    public MapId ParkedMap { get; set; }

    /// <summary>Each journey's own scratch state, so two journeys never read each other's.</summary>
    public Dictionary<ITravelJourney, object?> Scratch { get; } = [];

    /// <summary>
    /// The one mod's <see cref="FastTravel"/> whose hooks drive journeys on this game instance. Every mod with a journey
    /// Captain installs hooks; the first to run claims the machine, and the others return, so nothing steps twice.
    /// </summary>
    public FastTravel? HookOwner { get; set; }

    /// <summary>A trip to another server that is waiting for its save or the server's answer.</summary>
    public Departure? Departure { get; set; }

    /// <summary>Where the game's FieldInput for this frame is, so it can be dropped while a trip waits.</summary>
    public uint FieldInputAddress { get; set; }

    /// <summary>The frame of a refused trip's fade back in, or -1.</summary>
    public int ReturnFrame { get; set; } = -1;

    /// <summary>The Captain's script that explains a refused trip, run once the picture has faded back in.</summary>
    public string? ReturnScript { get; set; }

    public void ClearAll()
    {
        Effect = PictureEffect.None;
        ActiveTakeOffCaptain = null;
        ActiveTakeOffDestination = null;
        ActiveTakeOffJourney = null;
        TakeOffFrame = 0;
        PendingArrival = null;
        ActiveArrival = null;
        ParkedCaptain = null;
        ParkedGame = null;
        ParkedJourney = null;
        ParkedMap = default;
        Scratch.Clear();
        Departure = null;
        FieldInputAddress = 0;
        ReturnFrame = -1;
        ReturnScript = null;
    }
}

internal sealed record PendingArrival(ExpansionGame Game, TravelCaptain DepartureCaptain, TravelDestination Destination, ITravelJourney Journey);

internal sealed class ActiveArrival(ExpansionGame game, TravelCaptain captain, TravelDestination destination, ITravelJourney journey)
{
    public ExpansionGame Game { get; } = game;

    public TravelCaptain Captain { get; } = captain;

    public TravelDestination Destination { get; } = destination;

    public ITravelJourney Journey { get; } = journey;

    public int Frame { get; set; }
}

/// <summary>
/// SDK-wide <see cref="IPictureEffectSource"/> provided through <see cref="Mod.Provide{T}(T)"/> during plugin freeze.
/// One picture effect is shown at a time: the host invokes the first provider that answers, and this hub answers from
/// the current game's <see cref="PerMachine{T}"/> state, catching any error and returning
/// <see cref="PictureEffect.None"/> so the source is never retired.
/// </summary>
internal sealed class TravelServiceHub : IPictureEffectSource, IServerTravelUser
{
    private static readonly PerMachine<JourneyMachineState> States = new();

    private TravelServiceHub()
    {
    }

    public static TravelServiceHub Instance { get; } = new();

    /// <summary>The game server's travel service, once a server attached it; null in single player.</summary>
    public static IServerTravel? ServerTravel { get; private set; }

    /// <summary>Takes the server's travel service, as the server prepares, before any player joins.</summary>
    public void Attach(IServerTravel travel) => ServerTravel = travel;

    public static JourneyMachineState CurrentState => States.Current;

    public static void SetPictureEffect(PictureEffect effect) => States.Current.Effect = effect;

    public static void ClearPictureEffect() => States.Current.Effect = PictureEffect.None;

    public static void ResetForTests()
    {
        States.Clear();
        ServerTravel = null;
        FastTravel.ResetJourneyTravelsForTests();
    }

    /// <summary>
    /// Returns the active fast-travel picture effect for the current game instance, or <see cref="PictureEffect.None"/>
    /// when no journey effect is active. One picture effect is shown at a time.
    /// </summary>
    public PictureEffect Current()
    {
        try
        {
            return States.Current.Effect;
        }
        catch
        {
            return PictureEffect.None;
        }
    }
}
