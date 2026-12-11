using ADMG101.ModApi.Servers;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Maps;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk.Travel;

// Trips to another game server of a cluster (TravelDestination.Server), through the server's IServerTravel.
//
// Leaving: the take-off ends at white (a trip without a journey fades to white here instead) and the Captain's script
// ends, because the trip's save waits for an idle field (no script, controls unlocked). Where the game can't save, the
// trip is refused at once. Until the game stops or the trip is refused, the picture stays white and the player's field
// input is dropped. When the game saves for the trip, the save's continue warp is set to the landing
// spot: the cluster sends a joining character to the server hosting the map that warp names, and the destination's
// CB2_ContinueSavedGame warps there. Refused: the continue warp is cleared, the journey cleans up, a take-off warps the
// player back onto their own tile, the picture fades in and the Captain says TravelLines.Unavailable and gives the ticket
// back. SameServer: an ordinary warp and arrival.
//
// Arriving: the destination's CB2_ContinueSavedGame reads IServerTravel.Arrival; when it names one of the loaded mods'
// Captains and destinations and the save's continue warp is set, the picture starts white and the arrival plays once the
// warp lands, as after a warp on one server.
public sealed partial class FastTravel
{
    internal const string ArrivalPrefix = "fast-travel:";
    private const int ReturnFadeFrames = 20;
    private const uint WarpIdNone = 0xFF;
    private const uint FieldInputBytes = 3;
    private const int ReturnWaitingForWarp = -2;

    /// <summary>The arrival text a trip to <paramref name="destination"/> carries: <c>fast-travel:mod:captain:destination</c>.</summary>
    internal static string ArrivalFor(string modId, TravelCaptain captain, TravelDestination destination) =>
        $"{ArrivalPrefix}{modId}:{captain.Name}:{destination.Name}";

    /// <summary>The mod id, Captain name and destination name in an arrival text, or null when it isn't fast travel's.</summary>
    internal static (string Mod, string Captain, string Destination)? ParseArrival(string? arrival)
    {
        if (arrival is null || !arrival.StartsWith(ArrivalPrefix, StringComparison.Ordinal))
            return null;

        string[] parts = arrival[ArrivalPrefix.Length..].Split(':');
        return parts is [{ Length: > 0 } mod, { Length: > 0 } captain, { Length: > 0 } destination] ? (mod, captain, destination) : null;
    }

    // Script native, after the take-off: starts the trip when the chosen destination is on another server and the server
    // offers travel. Result 1: the script ends and the white hold begins; 0: the script warps as on one server.
    private void Depart(TravelCaptain captain, TravelDestination[] destinations, ScriptCall call)
    {
        call.Result = 0;
        int index = (int)call.GetVar("VAR_0x8004");
        if ((uint)index >= (uint)destinations.Length
            || destinations[index] is not { Server: { } server } destination
            || TravelServiceHub.ServerTravel is not { } travel)
        {
            return;
        }

        var state = TravelServiceHub.CurrentState;
        var departure = new Departure(this, captain, destination, destination.Journey ?? captain.Journey);
        state.Departure = departure;
        state.Effect = BalloonTimeline.PlainFadeEffect(departure.Journey is null ? (byte)0 : (byte)255);

        // Where the game can't save (link play, the Union Room, the Safari Zone, the Battle Pike or Pyramid, the
        // multi-partner room, or another save file on disk) the trip's save would never come: the Captain says
        // Unavailable instead
        if (GameSaves.Instance is { } saves && !saves.IsSaveOffered(call.Context))
        {
            departure.Refusal = TravelRefusal.Busy;
            state.PendingArrival = null;
            call.Result = 1;
            return;
        }

        travel.Travel(server, ArrivalFor(_game.Mod.Manifest.Id, captain, destination), refusal => departure.Refusal = refusal);
        // The take-off's arrival here isn't used: the other server plays its own, and WarpHere sets it again for
        // SameServer
        state.PendingArrival = null;
        call.Result = 1;
    }

    private void InstallServerHooks()
    {
        _game.Functions.Hook("FieldGetPlayerInput", RememberFieldInput);
        _game.Functions.HookReturn("FieldGetPlayerInput", DropFieldInput);
        _game.Events.Saving += OnSaving;
        _game.Events.ContinueGame += OnContinueGame;
    }

    private void RememberFieldInput(GuestContext guest)
    {
        var state = TravelServiceHub.CurrentState;
        if (DrivesJourneys(state))
            state.FieldInputAddress = guest.Argument(0);
    }

    // While a trip waits or a refused one fades back in, the dropped FieldInput keeps the player from walking, running,
    // talking or opening the menu; held buttons still reach PlayerStep, so on the Acro Bike they can hop or wheelie
    // in place
    private void DropFieldInput(GuestContext guest)
    {
        var state = TravelServiceHub.CurrentState;
        if (!DrivesJourneys(state) || (state.Departure is null && state.ReturnFrame == -1) || state.FieldInputAddress == 0)
            return;

        // struct FieldInput (include/field_control_avatar.h): two bytes of button flags, then dpadDirection; the API
        // descriptor doesn't describe it
        for (uint i = 0; i < FieldInputBytes; i++)
            guest.Write8(state.FieldInputAddress + i, 0);
    }

    // The trip's save (and any other save while it waits) says the player continues at the landing spot
    private void OnSaving(GameEventContext e)
    {
        var state = TravelServiceHub.CurrentState;
        if (!DrivesJourneys(state) || state.Departure is not { Refusal: null } departure
            || departure.Travel.ResolveMapId(departure.Destination.LandsAt.Map) is not { } map)
        {
            return;
        }

        uint saveBlock1 = Guest.Memory.Read32(_game.Symbols.Address("gSaveBlock1Ptr"));
        uint warp = saveBlock1 + (uint)_game.Layout.Struct("SaveBlock1")["continueGameWarp"].Offset;
        var data = _game.Layout.Struct("WarpData");
        var land = departure.Destination.LandsAt;
        uint mapField = warp + (uint)data["mapId"].Offset;
        if (data["mapId"].Size == 4)
            e.Guest.Write32(mapField, map);
        else
            e.Guest.Write16(mapField, (ushort)map);
        e.Guest.Write8(warp + (uint)data["warpId"].Offset, (byte)WarpIdNone);
        e.Guest.Write16(warp + (uint)data["x"].Offset, (ushort)land.X);
        e.Guest.Write16(warp + (uint)data["y"].Offset, (ushort)land.Y);
        _game.Functions.Call(e.Guest, "SetContinueGameWarpStatus");
    }

    private void OnContinueGame(GameEventContext e)
    {
        var state = TravelServiceHub.CurrentState;
        if (!DrivesJourneys(state)
            || ParseArrival(TravelServiceHub.ServerTravel?.Arrival?.Arrival) is not var (mod, captainName, destinationName)
            || (_game.Functions.Call(e.Guest, "UseContinueGameWarp") & 0xFF) == 0)
        {
            return;
        }

        foreach (var (travel, captain) in AllCaptains())
        {
            if (travel._game.Mod.Manifest.Id != mod || captain.Name != captainName)
                continue;

            foreach (var destination in captain.Destinations)
            {
                if (destination.Name != destinationName)
                    continue;

                state.PendingArrival = new PendingArrival(travel._game, captain, destination,
                    destination.Journey ?? captain.Journey ?? PlainFadeJourney.Instance);
                state.Effect = BalloonTimeline.PlainFadeEffect(255);
                return;
            }
        }
    }

    // Game thread, each overworld frame while a trip waits or a refused one fades back in. True when it handled the frame.
    private bool StepServerTrip(JourneyMachineState state, GuestContext guest)
    {
        if (state.Departure is { } departure)
        {
            if (departure.Refusal is not { } refusal)
            {
                // Without a journey there was no take-off: the picture fades to white here
                if (departure.Journey is null && departure.HoldFrame < ReturnFadeFrames)
                {
                    departure.HoldFrame++;
                    float faded = BalloonTimeline.Ease(departure.HoldFrame / (float)ReturnFadeFrames);
                    state.Effect = BalloonTimeline.PlainFadeEffect((byte)Math.Round(255f * faded));
                }

                return true;
            }

            state.Departure = null;
            if (refusal == TravelRefusal.SameServer)
            {
                WarpHere(state, departure, guest);
                return true;
            }

            _game.Functions.Call(guest, "ClearContinueGameWarpStatus");
            state.ReturnScript = departure.Travel.UnavailableScriptOf(departure.Captain);
            if (departure.Journey is not { } journey)
            {
                // No take-off moved anything: the fade toward white turns back from where it got to, with no warp
                state.ReturnFrame = ReturnFadeFrames - departure.HoldFrame;
                return true;
            }

            journey.Cleanup(new TravelJourneyContext(departure.Travel._game, guest, journey, departure.Captain, departure.Destination, state));
            state.Effect = BalloonTimeline.PlainFadeEffect(255);

            // A warp onto the player's own tile, under the white: the camera followed the balloon up, and moving it back in
            // one frame is more than the game redraws, so the map, camera and objects are loaded again where the player stands
            if (_game.ObjectEvents.PlayerObject is { } player)
            {
                state.ReturnFrame = ReturnWaitingForWarp;
                _game.Functions.Call(guest, "SetWarpDestination", _game.Location.Map.Value, WarpIdNone, (uint)player.MapX & 0xFF, (uint)player.MapY & 0xFF);
                // DoDiveWarp is DoWarp without the door sound; StoreInitialPlayerAvatarState keeps the player's facing
                // and bike
                _game.Functions.Call(guest, "DoDiveWarp");
                _game.Functions.Call(guest, "StoreInitialPlayerAvatarState");
            }
            else
            {
                state.ReturnFrame = 0;
            }

            return true;
        }

        if (state.ReturnFrame == ReturnWaitingForWarp)
            return true;

        if (state.ReturnFrame < 0)
            return false;

        if (state.ReturnFrame >= ReturnFadeFrames)
        {
            state.Effect = ADMG101.ModApi.Presentation.PictureEffect.None;
            state.ReturnFrame = -1;
            if (state.ReturnScript is { } script)
                _game.Scripts.RunAtFieldBoundary(script);
            state.ReturnScript = null;
            return false;
        }

        float t = BalloonTimeline.Ease(state.ReturnFrame++ / (float)ReturnFadeFrames);
        state.Effect = BalloonTimeline.PlainFadeEffect((byte)Math.Round(255f * (1f - t)));
        return false;
    }

    // The server says the destination is this one: warp as the Captain's script would, and play the arrival
    private void WarpHere(JourneyMachineState state, Departure departure, GuestContext guest)
    {
        var land = departure.Destination.LandsAt;
        if (departure.Travel.ResolveMapId(land.Map) is not { } map)
            return;

        state.PendingArrival = new PendingArrival(departure.Travel._game, departure.Captain, departure.Destination,
            departure.Journey ?? PlainFadeJourney.Instance);
        _game.Functions.Call(guest, "SetWarpDestination", map, WarpIdNone, (uint)land.X & 0xFF, (uint)land.Y & 0xFF);
        _game.Functions.Call(guest, "DoWarp");
        _game.Functions.Call(guest, "ResetInitialPlayerAvatarState");
    }

    private string? UnavailableScriptOf(TravelCaptain captain)
    {
        lock (_sync)
            return _unavailableScripts.TryGetValue(captain.Name, out var script) ? script : null;
    }

    internal uint? ResolveMapId(ContentRef map)
    {
        if (map.BaseName is { } baseName)
            return _game.Ids.Maps.TryGetValue(baseName, out var id) ? id.Value : null;
        if (map.Key is { } key && MapComposer.Current?.Result?.Maps.TryGetValue(key, out var added) == true)
            return added.Value;
        return null;
    }
}

/// <summary>A trip to another server, from its start until the game stops or the server refuses it.</summary>
internal sealed class Departure(FastTravel travel, TravelCaptain captain, TravelDestination destination, ITravelJourney? journey)
{
    public FastTravel Travel { get; } = travel;

    public TravelCaptain Captain { get; } = captain;

    public TravelDestination Destination { get; } = destination;

    public ITravelJourney? Journey { get; } = journey;

    /// <summary>Set on the game thread when the server refuses the trip; the next overworld frame handles it.</summary>
    public TravelRefusal? Refusal { get; set; }

    /// <summary>Frames of the fade to white for a trip without a journey.</summary>
    public int HoldFrame { get; set; }
}

/// <summary>The arrival for a destination without a journey: the white fades out.</summary>
internal sealed class PlainFadeJourney : ITravelJourney
{
    private const int Frames = 20;

    public static PlainFadeJourney Instance { get; } = new();

    public bool StepTakeOff(TravelJourneyContext context, int frame)
    {
        context.SetPictureEffect(BalloonTimeline.PlainFadeEffect((byte)Math.Round(255f * BalloonTimeline.Ease(frame / (float)Frames))));
        return frame < Frames;
    }

    public bool StepArrival(TravelJourneyContext context, int frame)
    {
        if (frame >= Frames)
        {
            context.ClearPictureEffect();
            return false;
        }

        context.SetPictureEffect(BalloonTimeline.PlainFadeEffect((byte)Math.Round(255f * (1f - BalloonTimeline.Ease(frame / (float)Frames)))));
        return true;
    }

    public void Cleanup(TravelJourneyContext context) => context.ClearPictureEffect();
}
