using ADMG101.ModApi.Presentation;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// Per-frame context passed to an <see cref="ITravelJourney"/> during parked map updates, take-off, arrival, and
/// cleanup. Valid only while the callback runs on the game thread.
/// </summary>
public sealed class TravelJourneyContext
{
    private readonly JourneyMachineState _machine;
    private readonly ITravelJourney _journey;

    internal TravelJourneyContext(
        ExpansionGame game,
        GuestContext guest,
        ITravelJourney journey,
        TravelCaptain captain,
        TravelDestination? destination,
        JourneyMachineState machine,
        TravelSpot? adjacentCaptainSpot = null)
    {
        Game = game;
        Guest = guest;
        _journey = journey;
        Captain = captain;
        Destination = destination;
        _machine = machine;
        AdjacentCaptainSpot = adjacentCaptainSpot;
    }

    /// <summary>The attached game instance for the mod that owns this Captain.</summary>
    public ExpansionGame Game { get; }

    /// <summary>The current game-thread guest context for calling game functions and reading or writing memory.</summary>
    public GuestContext Guest { get; }

    /// <summary>The Captain whose trip or parked prop is running.</summary>
    public TravelCaptain Captain { get; }

    /// <summary>The chosen destination during take-off and arrival, or null during parked map updates.</summary>
    public TravelDestination? Destination { get; }

    /// <summary>
    /// During arrival, the tile of a registered fast-travel Captain standing directly adjacent to
    /// <see cref="TravelDestination.LandsAt"/>, or null when none stands next to it.
    /// </summary>
    public TravelSpot? AdjacentCaptainSpot { get; }

    /// <summary>
    /// This journey's own scratch state for the current game instance: each journey object has its own slot, kept until
    /// the game resets.
    /// </summary>
    public object? State
    {
        get => _machine.Scratch.GetValueOrDefault(_journey);
        set => _machine.Scratch[_journey] = value;
    }

    /// <summary>
    /// Sets the active <see cref="PictureEffect"/> for this player's game. One picture effect is shown at a time.
    /// </summary>
    public void SetPictureEffect(PictureEffect effect) => _machine.Effect = effect;

    /// <summary>Clears the active <see cref="PictureEffect"/> for this player's game back to <see cref="PictureEffect.None"/>.</summary>
    public void ClearPictureEffect() => _machine.Effect = PictureEffect.None;
}

/// <summary>
/// Visual journey played on departure and arrival for a <see cref="TravelCaptain"/> or <see cref="TravelDestination"/>,
/// replacing the default plain warp. All methods run synchronously on the game thread with no blocking waits.
/// </summary>
public interface ITravelJourney
{
    /// <summary>
    /// Optional prop and idle update while the player is on the Captain's map (for example, spawning a parked hot air
    /// balloon). Called on overworld frames while the player is on the Captain's map.
    /// </summary>
    /// <param name="context">The current game-thread journey context.</param>
    void OnMapReady(TravelJourneyContext context) { }

    /// <summary>
    /// Advances the take-off animation by one game frame (60 fps). Return <see langword="true"/> to keep advancing on
    /// the next frame, or <see langword="false"/> once finished (typically at full white fade, ready to warp).
    /// </summary>
    /// <param name="context">The current game-thread journey context.</param>
    /// <param name="frame">Zero-based 60 fps frame counter since take-off began.</param>
    /// <returns><see langword="true"/> to continue take-off; <see langword="false"/> when ready to warp.</returns>
    bool StepTakeOff(TravelJourneyContext context, int frame);

    /// <summary>
    /// Advances the arrival animation by one game frame (60 fps) on the destination map. Return <see langword="true"/>
    /// to keep advancing on the next frame, or <see langword="false"/> once finished and field controls can unlock.
    /// </summary>
    /// <param name="context">The current game-thread journey context.</param>
    /// <param name="frame">Zero-based 60 fps frame counter since arrival began.</param>
    /// <returns><see langword="true"/> to continue arrival; <see langword="false"/> when complete.</returns>
    bool StepArrival(TravelJourneyContext context, int frame);

    /// <summary>
    /// Cleans up any sprites, palettes, camera overrides, or <see cref="PictureEffect"/> owned by this journey. Called
    /// when the player leaves the Captain's map, and before another journey takes off from it. A journey cleans up after
    /// its own arrival in <see cref="StepArrival"/>; a reset clears the game's sprites by itself.
    /// </summary>
    /// <param name="context">The current game-thread journey context.</param>
    void Cleanup(TravelJourneyContext context);
}
