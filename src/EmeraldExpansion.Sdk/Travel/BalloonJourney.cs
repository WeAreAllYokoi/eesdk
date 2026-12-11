using System.Buffers.Binary;
using System.Collections.Concurrent;
using ADMG101.ModApi.Presentation;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// Balloon art supplied by a mod for <see cref="BalloonJourney"/>. The PNG is a horizontal strip of
/// <see cref="FrameCount"/> 64x96 frames (width <c>FrameCount * 64</c>, height 96, at most 16 colours for 4bpp OAM
/// sprites); the balloon shows its first frame, standing still.
/// </summary>
/// <param name="Frames">Mod resource key of the 64x96 horizontal strip PNG.</param>
/// <param name="Front">
/// Mod resource key of a 64x96 PNG laid over the first frame: each pixel that isn't fully transparent marks the art
/// pixel under it as drawn in front of the rider (the basket's front and rim). Only rows 64 to 95 can be marked.
/// </param>
/// <param name="FrameCount">Number of 64x96 frames in the horizontal strip (at least 1); only the first is shown.</param>
/// <param name="RiderOffsetX">
/// Pixels the rider sits right of the frame's centre column (negative: left), from -16 to 16, so the rider can be
/// centred on a basket that isn't centred in the frame.
/// </param>
/// <param name="CloudEdge">Optional image resource key for <see cref="PictureCover.Edge"/>; defaults to <see cref="DefaultCloudEdge"/>.</param>
public sealed record BalloonArt(ModKey Frames, ModKey Front, int FrameCount = 1, int RiderOffsetX = 0, ModKey? CloudEdge = null)
{
    /// <summary>Width of one balloon frame in pixels.</summary>
    public const int FrameWidth = 64;

    /// <summary>Height of one balloon frame in pixels.</summary>
    public const int FrameHeight = 96;

    /// <summary>Minimum valid <see cref="RiderOffsetX"/>.</summary>
    public const int MinRiderOffsetX = -16;

    /// <summary>Maximum valid <see cref="RiderOffsetX"/>.</summary>
    public const int MaxRiderOffsetX = 16;

    /// <summary>The SDK's built-in 64x24 cloud-edge strip resource key (<c>emerald-expansion-sdk:travel/cloud-edge</c>).</summary>
    public static ModKey DefaultCloudEdge => CloudEdgeArt.Key;

    internal void Validate()
    {
        if (Frames == default)
            throw new ArgumentException("BalloonArt.Frames cannot be empty.", nameof(Frames));
        if (Front == default)
            throw new ArgumentException("BalloonArt.Front cannot be empty.", nameof(Front));
        if (FrameCount < 1)
            throw new ArgumentOutOfRangeException(nameof(FrameCount), FrameCount, "BalloonArt.FrameCount must be at least 1.");
        if (RiderOffsetX is < MinRiderOffsetX or > MaxRiderOffsetX)
            throw new ArgumentOutOfRangeException(nameof(RiderOffsetX), RiderOffsetX, $"BalloonArt.RiderOffsetX must be between {MinRiderOffsetX} and {MaxRiderOffsetX}.");
        if (CloudEdge is { } edge && edge == default)
            throw new ArgumentException("BalloonArt.CloudEdge cannot be an empty ModKey.", nameof(CloudEdge));
    }
}

/// <summary>
/// Hot air balloon fast-travel journey: displays a parked balloon beside the Captain on their map, hops the
/// player into the basket (layered between the balloon interior and basket front for any character), lifts off while
/// the camera follows upward and zooms out to 75% behind a 4-sided cloud cover before fading to white, and plays the
/// reverse descent and hop-out on arrival.
/// </summary>
public sealed class BalloonJourney : ITravelJourney
{
    private const uint TagNone = 0xFFFF;
    private const uint BalloonPaletteTag = 0x7B10;
    private const int TopBytesPerFrame = 64 * 64 / 2;   // 2048 bytes (64 tiles)
    private const int LowerBytesPerFrame = 64 * 32 / 2; // 1024 bytes (32 tiles)
    private const int TopSpriteWidthPx = 64;
    private const int TopSpriteHeightPx = 64;
    private const int LowerSpriteWidthPx = 64;
    private const int LowerSpriteHeightPx = 32;
    // The GBA screen (include/gba/defines.h, DISPLAY_WIDTH/DISPLAY_HEIGHT). Build 46's descriptor has no such
    // constants, so the hardware values are used here rather than read through GameConstant.
    private const int DisplayWidthPx = 240;
    private const int DisplayHeightPx = 160;
    private const int MaxSprites = 64;
    private const int MaxCameraStepPx = 8;
    private const int StandOffsetPx = 20;
    private const int SeatOffsetY = -6;
    private const int TopSpriteOffsetY = -48;
    private const float HopArcHeightPx = 22f;

    // Direction constants (include/constants/global.h)
    private const uint DirSouth = 1;
    private const uint DirNorth = 2;
    private const uint DirWest = 3;
    private const uint DirEast = 4;

    // Standard object-event sprite animation indices (data/event_object_graphics_info.h)
    private const uint AnimFaceSouth = 0;
    private const uint AnimFaceNorth = 1;
    private const uint AnimFaceWest = 2;
    private const uint AnimFaceEast = 3;
    private const uint AnimGoWest = 6;
    private const uint AnimGoEast = 7;

    // OAM priorities and subpriorities (lower sorts earlier = drawn in front)
    private const byte BalloonOamPriority = 1;
    private const byte BasketFrontSubpriority = 8;
    private const byte PlayerOutsideSubpriority = 6;
    private const byte PlayerInsideSubpriority = 10;
    private const byte BalloonBackSubpriority = 12;

    private static readonly ConcurrentDictionary<BalloonArt, DecodedArt> ArtCache = new();
    private static readonly ConcurrentDictionary<BalloonArt, string> FailedArt = new();

    private readonly Func<BalloonArt> _pickArt;
    private bool _pickFailureReported;

    /// <summary>Creates a balloon journey using one fixed <see cref="BalloonArt"/>.</summary>
    /// <param name="art">The balloon art to use for parked display, take-off, and arrival.</param>
    /// <param name="basketOffsetTilesX">Horizontal tile offset from the Captain's tile to the balloon's resting tile.</param>
    /// <param name="basketOffsetTilesY">Vertical tile offset from the Captain's tile to the balloon's resting tile.</param>
    /// <exception cref="ArgumentNullException"><paramref name="art"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="art"/> has an empty <see cref="BalloonArt.Frames"/>, <see cref="BalloonArt.Front"/>, or <see cref="BalloonArt.CloudEdge"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="art"/> has <see cref="BalloonArt.FrameCount"/> &lt; 1 or <see cref="BalloonArt.RiderOffsetX"/> outside -16 to 16.</exception>
    public BalloonJourney(BalloonArt art, int basketOffsetTilesX = 2, int basketOffsetTilesY = 0)
    {
        ArgumentNullException.ThrowIfNull(art);
        art.Validate();
        _pickArt = () => art;
        BasketOffsetTilesX = basketOffsetTilesX;
        BasketOffsetTilesY = basketOffsetTilesY;
    }

    /// <summary>
    /// Creates a balloon journey that calls <paramref name="pickArt"/> for each balloon a Captain's map shows (for
    /// example, to pick a random design or one from a server setting). The pick holds while the balloon is parked and
    /// through the trip, so the player arrives in the balloon they boarded.
    /// </summary>
    /// <param name="pickArt">Selector returning a valid <see cref="BalloonArt"/>.</param>
    /// <param name="basketOffsetTilesX">Horizontal tile offset from the Captain's tile to the balloon's resting tile.</param>
    /// <param name="basketOffsetTilesY">Vertical tile offset from the Captain's tile to the balloon's resting tile.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pickArt"/> is null.</exception>
    public BalloonJourney(Func<BalloonArt> pickArt, int basketOffsetTilesX = 2, int basketOffsetTilesY = 0)
    {
        ArgumentNullException.ThrowIfNull(pickArt);
        _pickArt = pickArt;
        BasketOffsetTilesX = basketOffsetTilesX;
        BasketOffsetTilesY = basketOffsetTilesY;
    }

    /// <summary>Horizontal tile offset from the Captain's tile to the balloon's resting tile.</summary>
    public int BasketOffsetTilesX { get; }

    /// <summary>Vertical tile offset from the Captain's tile to the balloon's resting tile.</summary>
    public int BasketOffsetTilesY { get; }

    /// <inheritdoc/>
    public void OnMapReady(TravelJourneyContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var state = GetOrCreateState(context);
        var layout = SpriteLayout.For(context.Game);

        if (!AreBalloonSpritesAlive(context, state, layout))
        {
            TryPickAndSpawnBalloon(
                context,
                state,
                layout,
                context.Captain.Spot.X + BasketOffsetTilesX,
                context.Captain.Spot.Y + BasketOffsetTilesY);
        }

        UpdateBalloonVisibility(context, state, layout);
    }

    /// <inheritdoc/>
    public bool StepTakeOff(TravelJourneyContext context, int frame)
    {
        ArgumentNullException.ThrowIfNull(context);
        var state = GetOrCreateState(context);
        var layout = SpriteLayout.For(context.Game);

        if (frame == 0)
        {
            state.FallbackMode = false;
            state.LastAnim = uint.MaxValue;
            context.Game.Functions.Call(context.Guest, "LockPlayerFieldControls");
            context.Game.Functions.Call(context.Guest, "FreezeObjectEvents");

            int basketTileX = context.Captain.Spot.X + BasketOffsetTilesX;
            int basketTileY = context.Captain.Spot.Y + BasketOffsetTilesY;

            if (!AreBalloonSpritesAlive(context, state, layout))
            {
                if (!TryPickAndSpawnBalloon(context, state, layout, basketTileX, basketTileY))
                {
                    state.FallbackMode = true;
                }
            }
            else if (TryGetPlayerAndBasketAnchor(context, layout, basketTileX, basketTileY, out var anchor))
            {
                state.BasketCenterX = anchor.BasketX;
                state.BasketBaseY = anchor.BasketY;
            }

            if (!state.FallbackMode && !InitTakeOffActors(context, state, layout, basketTileX, basketTileY))
            {
                DestroyBalloonSprites(context, state, layout);
                state.FallbackMode = true;
            }
        }

        if (state.FallbackMode)
        {
            float t = Math.Clamp(frame / (float)BalloonTimeline.FallbackFadeFrames, 0f, 1f);
            byte alpha = (byte)Math.Round(255f * BalloonTimeline.Ease(t));
            context.SetPictureEffect(BalloonTimeline.PlainFadeEffect(alpha));
            if (frame >= BalloonTimeline.FallbackFadeFrames)
                return false;
            return true;
        }

        if (frame >= BalloonTimeline.TakeOffTotalFrames)
        {
            context.SetPictureEffect(BalloonTimeline.FullWhiteEffect(state.CloudEdge));
            RestoreCameraTarget(context, state, layout);
            RestorePlayerPriority(context, state, layout);
            return false;
        }

        var sample = BalloonTimeline.SampleTakeOff(frame);

        int alt = (int)MathF.Round(sample.Altitude);
        SetBalloonPosition(context, state, layout, state.BasketCenterX, state.BasketBaseY - alt + sample.BasketDip);

        UpdateTakeOffPlayer(context, state, layout, sample, alt);
        UpdateTakeOffCamera(context, state, layout, sample);
        context.SetPictureEffect(sample.ToPictureEffect(state.CloudEdge));
        return true;
    }

    /// <inheritdoc/>
    public bool StepArrival(TravelJourneyContext context, int frame)
    {
        ArgumentNullException.ThrowIfNull(context);
        var state = GetOrCreateState(context);
        var layout = SpriteLayout.For(context.Game);

        if (frame == 0)
        {
            state.PlayerLifted = false; // the arrival's sprite and positions belong to the new map
            state.FallbackMode = false;
            state.LastAnim = uint.MaxValue;
            context.Game.Functions.Call(context.Guest, "LockPlayerFieldControls");
            context.Game.Functions.Call(context.Guest, "FreezeObjectEvents");

            var landSpot = context.Destination?.LandsAt ?? context.Captain.Spot;
            int basketTileX = context.AdjacentCaptainSpot is { } adjCap
                ? adjCap.X + BasketOffsetTilesX
                : landSpot.X + 1;
            int basketTileY = context.AdjacentCaptainSpot is { } adjCapY
                ? adjCapY.Y + BasketOffsetTilesY
                : landSpot.Y;

            // Ensure no stale sprites remain from before the warp
            DestroyBalloonSprites(context, state, layout);
            if (!TryPickAndSpawnBalloon(context, state, layout, basketTileX, basketTileY)
                || !InitArrivalActors(context, state, layout, basketTileX, basketTileY))
            {
                DestroyBalloonSprites(context, state, layout);
                state.FallbackMode = true;
            }
        }

        if (state.FallbackMode)
        {
            float t = Math.Clamp(frame / (float)BalloonTimeline.FallbackFadeFrames, 0f, 1f);
            byte alpha = (byte)Math.Round(255f * (1f - BalloonTimeline.Ease(t)));
            if (frame >= BalloonTimeline.FallbackFadeFrames)
            {
                context.ClearPictureEffect();
                TurnPlayerAfterArrival(context);
                context.Game.Functions.Call(context.Guest, "UnfreezeObjectEvents");
                context.Game.Functions.Call(context.Guest, "UnlockPlayerFieldControls");
                return false;
            }

            context.SetPictureEffect(BalloonTimeline.PlainFadeEffect(alpha));
            return true;
        }

        if (frame >= BalloonTimeline.ArrivalTotalFrames)
        {
            FinishArrival(context, state, layout);
            return false;
        }

        var sample = BalloonTimeline.SampleArrival(frame);

        int alt = (int)MathF.Round(sample.Altitude);
        SetBalloonPosition(context, state, layout, state.BasketCenterX, state.BasketBaseY - alt + sample.BasketDip);

        UpdateArrivalPlayer(context, state, layout, sample, alt);
        UpdateArrivalCamera(context, state, layout, sample);
        context.SetPictureEffect(sample.ToPictureEffect(state.CloudEdge));
        return true;
    }

    /// <inheritdoc/>
    public void Cleanup(TravelJourneyContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.State is not RuntimeState state)
        {
            context.ClearPictureEffect();
            return;
        }

        var layout = SpriteLayout.For(context.Game);
        PutPlayerBack(context, state, layout);
        RestoreCameraTarget(context, state, layout);
        RestorePlayerPriority(context, state, layout);
        DestroyBalloonSprites(context, state, layout);
        state.Art = null;
        context.ClearPictureEffect();
    }

    // A take-off that ends without a warp (a trip to another server refused): the player stands where they boarded, facing the
    // Captain, and the camera, which follows their sprite again, comes back down with them
    private static void PutPlayerBack(TravelJourneyContext context, RuntimeState state, SpriteLayout layout)
    {
        if (!state.PlayerLifted || state.PlayerSpriteAddr == 0 || !IsSpriteInUse(context.Guest, layout, state.PlayerSpriteAddr))
            return;

        state.PlayerLifted = false;
        WriteSpritePos(context.Guest, layout, state.PlayerSpriteAddr, state.PlayerStartX, state.PlayerStartY);
        context.Guest.Write16(state.PlayerSpriteAddr + layout.SpriteX2, 0);
        context.Guest.Write16(state.PlayerSpriteAddr + layout.SpriteY2, 0);
        if (context.Game.ObjectEvents.PlayerObject is { } player)
        {
            uint dir = context.Captain.Spot.X < player.MapX ? DirWest : context.Captain.Spot.X > player.MapX ? DirEast
                : context.Captain.Spot.Y < player.MapY ? DirNorth : DirSouth;
            context.Game.Functions.Call(context.Guest, "ObjectEventTurn", player.Address, dir);
        }
    }

    private RuntimeState GetOrCreateState(TravelJourneyContext context)
    {
        if (context.State is RuntimeState existing)
            return existing;

        var created = new RuntimeState();
        context.State = created;
        return created;
    }

    private bool InitTakeOffActors(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, int basketTileX, int basketTileY)
    {
        if (!TryGetPlayerAndBasketAnchor(context, layout, basketTileX, basketTileY, out var anchor))
            return false;

        state.PlayerObjAddr = anchor.PlayerObjAddr;
        state.PlayerSpriteId = anchor.PlayerSpriteId;
        state.PlayerSpriteAddr = anchor.PlayerSpriteAddr;
        state.PlayerStartX = anchor.PlayerX;
        state.PlayerStartY = anchor.PlayerY;
        state.BasketCenterX = anchor.BasketX;
        state.BasketBaseY = anchor.BasketY;

        int sideDir = state.BasketCenterX >= state.PlayerStartX ? -1 : 1;
        state.StandX = state.BasketCenterX + sideDir * StandOffsetPx;
        state.SeatX = state.BasketCenterX + state.Art!.RiderOffsetX;
        state.SeatY = state.BasketBaseY + SeatOffsetY;
        state.WalkFacingEast = state.StandX >= state.PlayerStartX;
        state.HopFacingEast = state.SeatX >= state.StandX;

        SaveAndOverridePlayerPriority(context, state, layout, PlayerOutsideSubpriority);

        if (!SpawnCameraTarget(context, state, layout, state.PlayerStartX, state.PlayerStartY))
        {
            RestorePlayerPriority(context, state, layout);
            return false;
        }

        state.PlayerLifted = true;
        return true;
    }

    private bool InitArrivalActors(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, int basketTileX, int basketTileY)
    {
        if (!TryGetPlayerAndBasketAnchor(context, layout, basketTileX, basketTileY, out var anchor))
            return false;

        state.PlayerObjAddr = anchor.PlayerObjAddr;
        state.PlayerSpriteId = anchor.PlayerSpriteId;
        state.PlayerSpriteAddr = anchor.PlayerSpriteAddr;
        state.PlayerStartX = anchor.PlayerX; // Landing tile X
        state.PlayerStartY = anchor.PlayerY; // Landing tile Y
        state.BasketCenterX = anchor.BasketX;
        state.BasketBaseY = anchor.BasketY;
        state.SeatX = state.BasketCenterX + state.Art!.RiderOffsetX;
        state.SeatY = state.BasketBaseY + SeatOffsetY;
        state.HopFacingEast = state.PlayerStartX >= state.SeatX;

        SaveAndOverridePlayerPriority(context, state, layout, PlayerInsideSubpriority);

        if (!SpawnCameraTarget(context, state, layout, state.PlayerStartX, state.PlayerStartY))
        {
            RestorePlayerPriority(context, state, layout);
            return false;
        }

        // Pre-pan camera synchronously up to initial high altitude while screen is still opaque white
        int targetCamX = state.BasketCenterX;
        int targetCamY = state.PlayerStartY - 126;
        StepCameraSynchronously(context, state, layout, targetCamX, targetCamY);

        // Place balloon and player at initial altitude 180
        SetBalloonPosition(context, state, layout, state.BasketCenterX, state.BasketBaseY - 180);
        WriteSpritePos(context.Guest, layout, state.PlayerSpriteAddr, state.SeatX, state.SeatY - 180);
        SetPlayerAnim(context, state, AnimFaceSouth);
        return true;
    }

    private void FinishArrival(TravelJourneyContext context, RuntimeState state, SpriteLayout layout)
    {
        state.PlayerLifted = false;
        WriteSpritePos(context.Guest, layout, state.PlayerSpriteAddr, state.PlayerStartX, state.PlayerStartY);
        context.Guest.Write16(state.PlayerSpriteAddr + layout.SpriteX2, 0);
        context.Guest.Write16(state.PlayerSpriteAddr + layout.SpriteY2, 0);

        RestoreCameraTarget(context, state, layout);
        RestorePlayerPriority(context, state, layout);
        DestroyBalloonSprites(context, state, layout);
        TurnPlayerAfterArrival(context);
        context.ClearPictureEffect();
        context.Game.Functions.Call(context.Guest, "UnfreezeObjectEvents");
        context.Game.Functions.Call(context.Guest, "UnlockPlayerFieldControls");
    }

    private static void TurnPlayerAfterArrival(TravelJourneyContext context)
    {
        if (context.Game.ObjectEvents.PlayerObject is not { } player)
            return;

        uint dir = DirSouth;
        if (context.AdjacentCaptainSpot is { } cap && context.Destination is { } dest)
        {
            int dx = cap.X - dest.LandsAt.X;
            int dy = cap.Y - dest.LandsAt.Y;
            dir = (dx, dy) switch
            {
                (< 0, _) => DirWest,
                (> 0, _) => DirEast,
                (_, < 0) => DirNorth,
                _ => DirSouth,
            };
        }

        context.Game.Functions.Call(context.Guest, "ObjectEventTurn", player.Address, dir);
    }

    private void UpdateTakeOffPlayer(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, TakeOffSample sample, int alt)
    {
        int px, py;
        uint anim;
        if (!sample.IsWalking && !sample.IsHopping && !sample.IsSeated)
        {
            px = state.PlayerStartX;
            py = state.PlayerStartY;
            anim = state.WalkFacingEast ? AnimFaceEast : AnimFaceWest;
        }
        else if (sample.IsWalking)
        {
            px = (int)MathF.Round(state.PlayerStartX + (state.StandX - state.PlayerStartX) * sample.WalkT);
            py = state.PlayerStartY;
            anim = state.WalkFacingEast ? AnimGoEast : AnimGoWest;
        }
        else if (!sample.IsHopping && !sample.IsSeated)
        {
            px = state.StandX;
            py = state.PlayerStartY;
            anim = state.HopFacingEast ? AnimFaceEast : AnimFaceWest;
        }
        else if (sample.IsHopping)
        {
            px = (int)MathF.Round(state.StandX + (state.SeatX - state.StandX) * sample.HopT);
            int seatY = state.SeatY;
            py = (int)MathF.Round(state.PlayerStartY + (seatY - state.PlayerStartY) * sample.HopT - MathF.Sin(sample.HopT * MathF.PI) * HopArcHeightPx);
            anim = state.HopFacingEast ? AnimFaceEast : AnimFaceWest;
        }
        else
        {
            px = state.SeatX;
            py = state.SeatY + sample.PlayerBounce - alt;
            anim = AnimFaceSouth;
        }

        WriteSpritePos(context.Guest, layout, state.PlayerSpriteAddr, px, py);
        context.Guest.Write8(state.PlayerSpriteAddr + layout.SpriteSubpriority, sample.PlayerInside ? PlayerInsideSubpriority : PlayerOutsideSubpriority);
        SetPlayerAnim(context, state, anim);
    }

    private void UpdateArrivalPlayer(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, ArrivalSample sample, int alt)
    {
        int px, py;
        uint anim;
        if (!sample.IsHopping && !sample.HasLanded)
        {
            px = state.SeatX;
            py = state.SeatY - alt + sample.BasketDip;
            anim = AnimFaceSouth;
        }
        else if (sample.IsHopping)
        {
            px = (int)MathF.Round(state.SeatX + (state.PlayerStartX - state.SeatX) * sample.HopT);
            int seatY = state.SeatY;
            py = (int)MathF.Round(seatY + (state.PlayerStartY - seatY) * sample.HopT - MathF.Sin(sample.HopT * MathF.PI) * HopArcHeightPx);
            anim = state.HopFacingEast ? AnimFaceEast : AnimFaceWest;
        }
        else
        {
            px = state.PlayerStartX;
            py = state.PlayerStartY;
            anim = state.HopFacingEast ? AnimFaceEast : AnimFaceWest;
        }

        WriteSpritePos(context.Guest, layout, state.PlayerSpriteAddr, px, py);
        context.Guest.Write8(state.PlayerSpriteAddr + layout.SpriteSubpriority, sample.PlayerInside ? PlayerInsideSubpriority : PlayerOutsideSubpriority);
        SetPlayerAnim(context, state, anim);
    }

    private static void UpdateTakeOffCamera(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, TakeOffSample sample)
    {
        if (state.CamTargetAddr == 0)
            return;

        int targetX = (int)MathF.Round(state.PlayerStartX + (state.BasketCenterX - state.PlayerStartX) * sample.CameraFollow);
        int targetY = (int)MathF.Round(state.PlayerStartY + sample.CameraOffsetY);
        MoveCameraTargetClamped(context.Guest, layout, state, targetX, targetY);
    }

    private static void UpdateArrivalCamera(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, ArrivalSample sample)
    {
        if (state.CamTargetAddr == 0)
            return;

        int targetX = (int)MathF.Round(state.BasketCenterX + (state.PlayerStartX - state.BasketCenterX) * sample.CameraReturn);
        int targetY = (int)MathF.Round(state.PlayerStartY + sample.CameraOffsetY);
        MoveCameraTargetClamped(context.Guest, layout, state, targetX, targetY);
    }

    private static void MoveCameraTargetClamped(GuestContext guest, SpriteLayout layout, RuntimeState state, int targetX, int targetY)
    {
        int dx = Math.Clamp(targetX - state.CamX, -MaxCameraStepPx, MaxCameraStepPx);
        int dy = Math.Clamp(targetY - state.CamY, -MaxCameraStepPx, MaxCameraStepPx);
        state.CamX += dx;
        state.CamY += dy;
        WriteSpritePos(guest, layout, state.CamTargetAddr, state.CamX, state.CamY);
    }

    private static void StepCameraSynchronously(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, int targetX, int targetY)
    {
        for (int i = 0; i < 64 && (state.CamX != targetX || state.CamY != targetY); i++)
        {
            MoveCameraTargetClamped(context.Guest, layout, state, targetX, targetY);
            context.Game.Functions.Call(context.Guest, "AnimateSprites");
            context.Game.Functions.Call(context.Guest, "CameraUpdate");
        }
    }

    private static bool SpawnCameraTarget(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, int startX, int startY)
    {
        // CreateInvisibleSprite's own way, unchecked: the game's CreateSprite stops the game when no slot is free
        uint dummyTemplate = context.Game.Symbols.Address("gDummySpriteTemplate");
        uint id = context.Game.Functions.Call(context.Guest, "CreateSpriteUnchecked", dummyTemplate, 0u, 0u, 31u).AsUInt32();
        if (id >= MaxSprites)
            return false;

        uint addr = layout.SpritesTable + id * layout.SpriteSize;
        WriteBits(context.Guest, addr, layout.SpriteInvisible, 1);
        context.Guest.Write32(addr + layout.SpriteCallback, context.Game.Symbols.Address("SpriteCallbackDummy") | 1u);
        WriteSpritePos(context.Guest, layout, addr, startX, startY);
        state.CamTargetId = id;
        state.CamTargetAddr = addr;
        state.CamX = startX;
        state.CamY = startY;
        context.Game.Functions.Call(context.Guest, "CameraObjectSetFollowedSpriteId", id);
        return true;
    }

    private static void RestoreCameraTarget(TravelJourneyContext context, RuntimeState state, SpriteLayout layout)
    {
        if (state.CamTargetAddr == 0)
            return;

        if (state.PlayerSpriteId < MaxSprites)
            context.Game.Functions.Call(context.Guest, "CameraObjectSetFollowedSpriteId", state.PlayerSpriteId);

        if (IsSpriteInUse(context.Guest, layout, state.CamTargetAddr))
            context.Game.Functions.Call(context.Guest, "DestroySprite", state.CamTargetAddr);

        state.CamTargetId = MaxSprites;
        state.CamTargetAddr = 0;
    }

    private static void SaveAndOverridePlayerPriority(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, byte subpriority)
    {
        if (!state.PlayerPriorityOverridden)
        {
            state.OrigFixedPriority = ReadBits(context.Guest, state.PlayerObjAddr, layout.ObjFixedPriority);
            state.OrigPlayerOamPriority = ReadBits(context.Guest, state.PlayerSpriteAddr, layout.SpriteOamPriority);
            state.OrigPlayerSubpriority = context.Guest.Read8(state.PlayerSpriteAddr + layout.SpriteSubpriority);
            state.OrigPlayerSubspriteMode = ReadBits(context.Guest, state.PlayerSpriteAddr, layout.SpriteSubspriteMode);
            state.PlayerPriorityOverridden = true;
        }

        WriteBits(context.Guest, state.PlayerObjAddr, layout.ObjFixedPriority, 1);
        WriteBits(context.Guest, state.PlayerSpriteAddr, layout.SpriteOamPriority, BalloonOamPriority);
        context.Guest.Write8(state.PlayerSpriteAddr + layout.SpriteSubpriority, subpriority);
        WriteBits(context.Guest, state.PlayerSpriteAddr, layout.SpriteSubspriteMode, 0); // SUBSPRITES_OFF
    }

    private static void RestorePlayerPriority(TravelJourneyContext context, RuntimeState state, SpriteLayout layout)
    {
        if (!state.PlayerPriorityOverridden)
            return;

        if (state.PlayerObjAddr != 0)
            WriteBits(context.Guest, state.PlayerObjAddr, layout.ObjFixedPriority, state.OrigFixedPriority);

        if (state.PlayerSpriteAddr != 0 && IsSpriteInUse(context.Guest, layout, state.PlayerSpriteAddr))
        {
            WriteBits(context.Guest, state.PlayerSpriteAddr, layout.SpriteOamPriority, state.OrigPlayerOamPriority);
            context.Guest.Write8(state.PlayerSpriteAddr + layout.SpriteSubpriority, state.OrigPlayerSubpriority);
            WriteBits(context.Guest, state.PlayerSpriteAddr, layout.SpriteSubspriteMode, state.OrigPlayerSubspriteMode);
        }

        state.PlayerPriorityOverridden = false;
    }

    private static void SetPlayerAnim(TravelJourneyContext context, RuntimeState state, uint animNum)
    {
        if (state.LastAnim == animNum)
            return;

        state.LastAnim = animNum;
        context.Game.Functions.Call(context.Guest, "StartSpriteAnim", state.PlayerSpriteAddr, animNum);
    }

    private bool TryPickAndSpawnBalloon(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, int basketTileX, int basketTileY)
    {
        // A tile marked by a balloon whose sprites the game has since cleared is put back first, so a failed spawn never
        // leaves an invisible obstacle; a successful one marks it again below
        RestoreBasketTile(context, state);

        // The art is picked once per balloon: kept while the balloon is parked (a battle or menu clears the sprites) and
        // through the trip, so the player arrives in the balloon they boarded
        if (!TryPickArt(state) || !TryDecodeArt(state.Art!, out var art, out var decoded))
        {
            state.Art = null;
            return false;
        }

        state.CloudEdge = art.CloudEdge ?? BalloonArt.DefaultCloudEdge;

        if (!TryGetPlayerAndBasketAnchor(context, layout, basketTileX, basketTileY, out var anchor))
            return false;

        EnsureGuestBuffers(context, state, decoded);

        // Load sprite palette and apply current map weather tint
        uint palSlot = context.Game.Functions.Call(context.Guest, "LoadSpritePalette", state.SpritePaletteAddr).AsUInt32();
        if (palSlot == 0xFF)
            return false;

        context.Game.Functions.Call(context.Guest, "UpdateSpritePaletteWithWeather", palSlot, 0);

        int bx = anchor.BasketX;
        int by = anchor.BasketY;
        uint topId = context.Game.Functions.Call(context.Guest, "CreateSpriteUnchecked", state.TopTemplateAddr, unchecked((ushort)(short)bx), unchecked((ushort)(short)(by + TopSpriteOffsetY)), BalloonBackSubpriority).AsUInt32();
        uint midId = topId < MaxSprites
            ? context.Game.Functions.Call(context.Guest, "CreateSpriteUnchecked", state.MidBackTemplateAddr, unchecked((ushort)(short)bx), unchecked((ushort)(short)by), BalloonBackSubpriority).AsUInt32()
            : MaxSprites;
        uint frontId = midId < MaxSprites
            ? context.Game.Functions.Call(context.Guest, "CreateSpriteUnchecked", state.BasketFrontTemplateAddr, unchecked((ushort)(short)bx), unchecked((ushort)(short)by), BasketFrontSubpriority).AsUInt32()
            : MaxSprites;

        if (topId >= MaxSprites || midId >= MaxSprites || frontId >= MaxSprites)
        {
            if (topId < MaxSprites) context.Game.Functions.Call(context.Guest, "DestroySprite", layout.SpritesTable + topId * layout.SpriteSize);
            if (midId < MaxSprites) context.Game.Functions.Call(context.Guest, "DestroySprite", layout.SpritesTable + midId * layout.SpriteSize);
            if (frontId < MaxSprites) context.Game.Functions.Call(context.Guest, "DestroySprite", layout.SpritesTable + frontId * layout.SpriteSize);
            context.Game.Functions.Call(context.Guest, "FreeSpritePaletteByTag", BalloonPaletteTag);
            return false;
        }

        state.TopSpriteAddr = layout.SpritesTable + topId * layout.SpriteSize;
        state.MidBackSpriteAddr = layout.SpritesTable + midId * layout.SpriteSize;
        state.BasketFrontSpriteAddr = layout.SpritesTable + frontId * layout.SpriteSize;
        state.BasketCenterX = bx;
        state.BasketBaseY = by;

        MarkBasketTileSolid(context, state, basketTileX, basketTileY);

        EnableCoordOffset(context.Guest, layout, state.TopSpriteAddr);
        EnableCoordOffset(context.Guest, layout, state.MidBackSpriteAddr);
        EnableCoordOffset(context.Guest, layout, state.BasketFrontSpriteAddr);

        // Queue frame 0 tile copies into OBJ VRAM immediately
        RequestFrameCopy(context, layout, state.TopSpriteAddr, state.TopImagesAddr);
        RequestFrameCopy(context, layout, state.MidBackSpriteAddr, state.MidBackImagesAddr);
        RequestFrameCopy(context, layout, state.BasketFrontSpriteAddr, state.BasketFrontImagesAddr);

        UpdateBalloonVisibility(context, state, layout);
        return true;
    }

    private static void RequestFrameCopy(TravelJourneyContext context, SpriteLayout layout, uint spriteAddr, uint imagesAddr)
    {
        if (spriteAddr == 0)
            return;

        uint tileNum = ReadBits(context.Guest, spriteAddr, layout.SpriteOamTileNum);
        context.Game.Functions.Call(context.Guest, "RequestSpriteFrameImageCopy", 0u, tileNum, imagesAddr, 0u);
    }

    private static void SetBalloonPosition(TravelJourneyContext context, RuntimeState state, SpriteLayout layout, int x, int baseY)
    {
        WriteSpritePos(context.Guest, layout, state.TopSpriteAddr, x, baseY + TopSpriteOffsetY);
        WriteSpritePos(context.Guest, layout, state.MidBackSpriteAddr, x, baseY);
        WriteSpritePos(context.Guest, layout, state.BasketFrontSpriteAddr, x, baseY);
        UpdateBalloonVisibility(context, state, layout);
    }

    // As the game does for object events (src/event_object_movement.c, UpdateObjectEventOffscreen): OAM y has 8 bits, so
    // a sprite far below the screen would wrap around into view. Hide a balloon sprite while the whole of it is off screen.
    private static void UpdateBalloonVisibility(TravelJourneyContext context, RuntimeState state, SpriteLayout layout)
    {
        int coordOffsetX = (short)context.Guest.Read16(context.Game.Symbols.Address("gSpriteCoordOffsetX"));
        int coordOffsetY = (short)context.Guest.Read16(context.Game.Symbols.Address("gSpriteCoordOffsetY"));
        UpdateSpriteVisibility(
            context.Guest, layout, state.TopSpriteAddr, state.TopTemplateAddr,
            TopSpriteWidthPx, TopSpriteHeightPx, coordOffsetX, coordOffsetY);
        UpdateSpriteVisibility(
            context.Guest, layout, state.MidBackSpriteAddr, state.MidBackTemplateAddr,
            LowerSpriteWidthPx, LowerSpriteHeightPx, coordOffsetX, coordOffsetY);
        UpdateSpriteVisibility(
            context.Guest, layout, state.BasketFrontSpriteAddr, state.BasketFrontTemplateAddr,
            LowerSpriteWidthPx, LowerSpriteHeightPx, coordOffsetX, coordOffsetY);
    }

    private static void UpdateSpriteVisibility(
        GuestContext guest, SpriteLayout layout, uint spriteAddr, uint templateAddr, int width, int height, int coordOffsetX, int coordOffsetY)
    {
        if (!IsMine(guest, layout, spriteAddr, templateAddr))
            return;

        int x = (short)guest.Read16(spriteAddr + layout.SpriteX)
            + (short)guest.Read16(spriteAddr + layout.SpriteX2)
            + (sbyte)ReadBits(guest, spriteAddr, layout.SpriteCenterToCornerVecX);
        int y = (short)guest.Read16(spriteAddr + layout.SpriteY)
            + (short)guest.Read16(spriteAddr + layout.SpriteY2)
            + (sbyte)ReadBits(guest, spriteAddr, layout.SpriteCenterToCornerVecY);
        if (ReadBits(guest, spriteAddr, layout.SpriteCoordOffsetEnabled) != 0)
        {
            x += coordOffsetX;
            y += coordOffsetY;
        }

        bool offScreen = x >= DisplayWidthPx + 16 || x + width < -16
            || y >= DisplayHeightPx + 16 || y + height < -16;
        WriteBits(guest, spriteAddr, layout.SpriteInvisible, offScreen ? 1u : 0u);
    }

    private static bool AreBalloonSpritesAlive(TravelJourneyContext context, RuntimeState state, SpriteLayout layout) =>
        IsMine(context.Guest, layout, state.TopSpriteAddr, state.TopTemplateAddr)
        && IsMine(context.Guest, layout, state.MidBackSpriteAddr, state.MidBackTemplateAddr)
        && IsMine(context.Guest, layout, state.BasketFrontSpriteAddr, state.BasketFrontTemplateAddr)
        && context.Game.Functions.Call(context.Guest, "IndexOfSpritePaletteTag", BalloonPaletteTag).AsUInt32() != 0xFF;

    private static void DestroyBalloonSprites(TravelJourneyContext context, RuntimeState state, SpriteLayout layout)
    {
        if (IsMine(context.Guest, layout, state.TopSpriteAddr, state.TopTemplateAddr))
            context.Game.Functions.Call(context.Guest, "DestroySprite", state.TopSpriteAddr);
        if (IsMine(context.Guest, layout, state.MidBackSpriteAddr, state.MidBackTemplateAddr))
            context.Game.Functions.Call(context.Guest, "DestroySprite", state.MidBackSpriteAddr);
        if (IsMine(context.Guest, layout, state.BasketFrontSpriteAddr, state.BasketFrontTemplateAddr))
            context.Game.Functions.Call(context.Guest, "DestroySprite", state.BasketFrontSpriteAddr);

        state.TopSpriteAddr = 0;
        state.MidBackSpriteAddr = 0;
        state.BasketFrontSpriteAddr = 0;

        if (state.SpritePaletteAddr != 0)
            context.Game.Functions.Call(context.Guest, "FreeSpritePaletteByTag", BalloonPaletteTag);

        RestoreBasketTile(context, state);
    }

    // The Union Room does the same for players drawn as sprites: make the basket's map-grid block impassable so the player
    // and NPCs walk around the basket instead of through it (src/union_room_player_avatar.c, SpawnGroupMember)
    private static void MarkBasketTileSolid(TravelJourneyContext context, RuntimeState state, int tileX, int tileY)
    {
        state.BasketTileMarked = true;
        state.BasketTileX = tileX;
        state.BasketTileY = tileY;
        state.BasketTileMap = context.Game.Location.Map;

        int mapOffset = GameConstant(context.Game, "MAP_OFFSET");
        context.Game.Functions.Call(
            context.Guest,
            "MapGridSetMetatileImpassabilityAt",
            (uint)(tileX + mapOffset),
            (uint)(tileY + mapOffset),
            1u);
    }

    // Gives a marked tile back its map's own collision value (the layout block at that cell); the map can be walked exactly
    // as its layout says again. Once the map has changed the grid belongs to another map, so the tile is only forgotten.
    private static void RestoreBasketTile(TravelJourneyContext context, RuntimeState state)
    {
        if (!state.BasketTileMarked)
            return;

        state.BasketTileMarked = false;
        if (context.Game.Location.Map != state.BasketTileMap)
            return;

        int x = state.BasketTileX;
        int y = state.BasketTileY;
        var mapLayoutAccess = context.Game.Layout;
        uint header = context.Game.Symbols.Address("gMapHeader");
        uint mapLayout = mapLayoutAccess.Access("MapHeader", "mapLayout").ReadUInt(header);
        int width = mapLayoutAccess.Access("MapLayout", "width").ReadInt(mapLayout);
        int height = mapLayoutAccess.Access("MapLayout", "height").ReadInt(mapLayout);
        if (x < 0 || y < 0 || x >= width || y >= height)
            return;

        uint blocks = mapLayoutAccess.Access("MapLayout", "map").ReadUInt(mapLayout);
        ushort block = context.Guest.Read16(blocks + (uint)((y * width + x) * 2));
        bool impassable = (block & GameConstant(context.Game, "MAPGRID_COLLISION_MASK")) != 0;

        int mapOffset = GameConstant(context.Game, "MAP_OFFSET");
        context.Game.Functions.Call(
            context.Guest,
            "MapGridSetMetatileImpassabilityAt",
            (uint)(x + mapOffset),
            (uint)(y + mapOffset),
            impassable ? 1u : 0u);
    }

    private static void EnsureGuestBuffers(TravelJourneyContext context, RuntimeState state, DecodedArt art)
    {
        if (state.TopTilesAddr == 0)
        {
            state.TopTilesAddr = AllocateAndWrite(art.TopFrame);
            state.MidBackTilesAddr = AllocateAndWrite(art.MidBackFrame);
            state.BasketFrontTilesAddr = AllocateAndWrite(art.BasketFrontFrame);
        }
        else
        {
            WriteGuest(state.TopTilesAddr, art.TopFrame);
            WriteGuest(state.MidBackTilesAddr, art.MidBackFrame);
            WriteGuest(state.BasketFrontTilesAddr, art.BasketFrontFrame);
        }

        if (state.PaletteAddr == 0)
        {
            state.PaletteAddr = AllocateAndWrite(art.Palette32);
            state.SpritePaletteAddr = AllocateAndWrite(Words(state.PaletteAddr, BalloonPaletteTag));
        }
        else
        {
            WriteGuest(state.PaletteAddr, art.Palette32);
        }

        // OAM descriptors: 64x64 (shape=0, size=3, prio=1) and 64x32 (shape=1, size=3, prio=1)
        if (state.TopOamAddr == 0)
        {
            state.TopOamAddr = AllocateAndWrite(Words(3u << 30, (uint)BalloonOamPriority << 10));
            state.LowerOamAddr = AllocateAndWrite(Words((1u << 14) | (3u << 30), (uint)BalloonOamPriority << 10));
        }

        // SpriteFrameImage: { data, size, relativeFrames=1 }
        byte[] topImg = Words(state.TopTilesAddr, (uint)TopBytesPerFrame | (1u << 16));
        byte[] midImg = Words(state.MidBackTilesAddr, (uint)LowerBytesPerFrame | (1u << 16));
        byte[] frontImg = Words(state.BasketFrontTilesAddr, (uint)LowerBytesPerFrame | (1u << 16));
        if (state.TopImagesAddr == 0)
        {
            state.TopImagesAddr = AllocateAndWrite(topImg);
            state.MidBackImagesAddr = AllocateAndWrite(midImg);
            state.BasketFrontImagesAddr = AllocateAndWrite(frontImg);
        }
        else
        {
            WriteGuest(state.TopImagesAddr, topImg);
            WriteGuest(state.MidBackImagesAddr, midImg);
            WriteGuest(state.BasketFrontImagesAddr, frontImg);
        }

        if (state.TopTemplateAddr == 0)
        {
            uint dummyAnim = context.Game.Symbols.Address("gDummySpriteAnimTable");
            uint dummyAffine = context.Game.Symbols.Address("gDummySpriteAffineAnimTable");
            uint dummyCb = context.Game.Symbols.Address("SpriteCallbackDummy") | 1u;

            state.TopTemplateAddr = AllocateAndWrite(Words(TagNone, BalloonPaletteTag, state.TopOamAddr, dummyAnim, state.TopImagesAddr, dummyAffine, dummyCb, 0, 0));
            state.MidBackTemplateAddr = AllocateAndWrite(Words(TagNone, BalloonPaletteTag, state.LowerOamAddr, dummyAnim, state.MidBackImagesAddr, dummyAffine, dummyCb, 0, 0));
            state.BasketFrontTemplateAddr = AllocateAndWrite(Words(TagNone, BalloonPaletteTag, state.LowerOamAddr, dummyAnim, state.BasketFrontImagesAddr, dummyAffine, dummyCb, 0, 0));
        }
    }

    internal static DecodedArt DecodeArt(BalloonArt art) =>
        ArtCache.GetOrAdd(art, static key => DecodeArtUncached(key));

    // The mod's picker can fail too: that is reported once for this journey, and the trip uses the plain fade
    private bool TryPickArt(RuntimeState state)
    {
        if (state.Art is not null)
            return true;

        try
        {
            state.Art = _pickArt() ?? throw new InvalidOperationException("the art picker returned no BalloonArt");
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (!_pickFailureReported)
            {
                _pickFailureReported = true;
                SdkHost.Mod.Log.Warn($"Fast travel: a balloon's art couldn't be picked, so its trips fade to white without it: {e.Message}");
            }

            return false;
        }
    }

    // Art that can't be loaded (a bad strip, or the mod's file reader failing) is reported once, and the trip uses the
    // plain fade
    private static bool TryDecodeArt(BalloonArt art, out BalloonArt usable, out DecodedArt decoded)
    {
        usable = art;
        decoded = null!;
        if (FailedArt.ContainsKey(art))
            return false;

        try
        {
            art.Validate();
            decoded = DecodeArt(art);
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (FailedArt.TryAdd(art, e.Message))
                SdkHost.Mod.Log.Warn($"Fast travel: the balloon {art.Frames} can't be drawn, so its trips fade to white without it: {e.Message}");
            return false;
        }
    }

    private static DecodedArt DecodeArtUncached(BalloonArt art)
    {
        art.Validate();
        byte[] pngBytes = SdkHost.Mod.Resources.Resolve(art.Frames, GbaFormats.Png).Bytes;
        byte[] frontBytes = SdkHost.Mod.Resources.Resolve(art.Front, GbaFormats.Png).Bytes;
        return DecodePng(pngBytes, frontBytes, art);
    }

    internal static DecodedArt DecodePng(ReadOnlySpan<byte> pngBytes, ReadOnlySpan<byte> frontBytes, BalloonArt art)
    {
        art.Validate();
        var image = Png.Decode(pngBytes);
        int expectedWidth = art.FrameCount * BalloonArt.FrameWidth;
        if (image.Width != expectedWidth || image.Height != BalloonArt.FrameHeight)
        {
            throw new InvalidDataException(
                $"{art.Frames}: balloon strip is {image.Width}x{image.Height}; expected {expectedWidth}x{BalloonArt.FrameHeight} for {art.FrameCount} frame(s).");
        }

        if (image.MaxIndexUsed >= 16)
        {
            throw new InvalidDataException(
                $"{art.Frames}: balloon strip uses palette index {image.MaxIndexUsed}; 4bpp OAM sprites allow at most 16 colours (indices 0 to 15).");
        }

        var mask = Png.Decode(frontBytes);
        if (mask.Width != BalloonArt.FrameWidth || mask.Height != BalloonArt.FrameHeight)
        {
            throw new InvalidDataException(
                $"{art.Front}: front mask is {mask.Width}x{mask.Height}; expected {BalloonArt.FrameWidth}x{BalloonArt.FrameHeight}.");
        }

        for (int y = 0; y < 64; y++)
        {
            int rowOffset = y * BalloonArt.FrameWidth;
            for (int x = 0; x < BalloonArt.FrameWidth; x++)
            {
                if ((mask.Palette[mask.Indices[rowOffset + x]] >> 24) != 0)
                {
                    throw new InvalidDataException(
                        $"{art.Front}: front mask marks row {y}; only rows 64 to 95 can be in front of the rider.");
                }
            }
        }

        byte[] encodedPalette = GbaGraphics.EncodePalette(image);
        byte[] palette32 = new byte[32];
        encodedPalette.AsSpan(0, Math.Min(32, encodedPalette.Length)).CopyTo(palette32);

        byte[] topPixels = new byte[BalloonArt.FrameWidth * 64];
        byte[] midBackPixels = new byte[BalloonArt.FrameWidth * 32];
        byte[] basketFrontPixels = new byte[BalloonArt.FrameWidth * 32];

        // Top 64x64: rows 0..63 of the first frame (srcX = 0)
        for (int y = 0; y < 64; y++)
        {
            Array.Copy(image.Indices, y * image.Width, topPixels, y * BalloonArt.FrameWidth, BalloonArt.FrameWidth);
        }

        // Lower 64x32: rows 64..95 of the first frame split pixel-by-pixel using the front mask
        for (int y = 64; y < BalloonArt.FrameHeight; y++)
        {
            int srcRow = y * image.Width;
            int maskRow = y * BalloonArt.FrameWidth;
            int dstRow = (y - 64) * BalloonArt.FrameWidth;
            for (int x = 0; x < BalloonArt.FrameWidth; x++)
            {
                byte pixel = image.Indices[srcRow + x];
                if ((mask.Palette[mask.Indices[maskRow + x]] >> 24) != 0)
                    basketFrontPixels[dstRow + x] = pixel;
                else
                    midBackPixels[dstRow + x] = pixel;
            }
        }

        byte[] topFrame = GbaGraphics.EncodeTiles(
            new IndexedImage(BalloonArt.FrameWidth, 64, topPixels, image.Palette), 4);
        byte[] midBackFrame = GbaGraphics.EncodeTiles(
            new IndexedImage(BalloonArt.FrameWidth, 32, midBackPixels, image.Palette), 4);
        byte[] basketFrontFrame = GbaGraphics.EncodeTiles(
            new IndexedImage(BalloonArt.FrameWidth, 32, basketFrontPixels, image.Palette), 4);

        return new DecodedArt(topFrame, midBackFrame, basketFrontFrame, palette32);
    }

    private static bool TryGetPlayerAndBasketAnchor(TravelJourneyContext context, SpriteLayout layout, int basketTileX, int basketTileY, out Anchor anchor)
    {
        if (context.Game.ObjectEvents.PlayerObject is not { } player)
        {
            anchor = default;
            return false;
        }

        int spriteId = player.SpriteId;
        if (spriteId is < 0 or >= MaxSprites)
        {
            anchor = default;
            return false;
        }

        uint playerSpriteAddr = layout.SpritesTable + (uint)spriteId * layout.SpriteSize;
        int playerX = (short)context.Guest.Read16(playerSpriteAddr + layout.SpriteX);
        int playerY = (short)context.Guest.Read16(playerSpriteAddr + layout.SpriteY);
        int basketX = playerX + (basketTileX - player.MapX) * 16;
        int basketY = playerY + (basketTileY - player.MapY) * 16;

        anchor = new Anchor(player.Address, (uint)spriteId, playerSpriteAddr, playerX, playerY, basketX, basketY);
        return true;
    }

    // Constants come from the running build's descriptor, as GameMaps reads them; none is compiled in
    private static int GameConstant(ExpansionGame game, string name) => checked((int)game.Layout.Constant(name));

    private static bool IsMine(GuestContext guest, SpriteLayout layout, uint spriteAddr, uint templateAddr) =>
        spriteAddr != 0 && templateAddr != 0
        && IsSpriteInUse(guest, layout, spriteAddr)
        && guest.Read32(spriteAddr + layout.SpriteTemplate) == templateAddr;

    private static bool IsSpriteInUse(GuestContext guest, SpriteLayout layout, uint spriteAddr) =>
        ReadBits(guest, spriteAddr, layout.SpriteInUse) != 0;

    private static void EnableCoordOffset(GuestContext guest, SpriteLayout layout, uint spriteAddr) =>
        WriteBits(guest, spriteAddr, layout.SpriteCoordOffsetEnabled, 1);

    private static void WriteSpritePos(GuestContext guest, SpriteLayout layout, uint spriteAddr, int x, int y)
    {
        guest.Write16(spriteAddr + layout.SpriteX, unchecked((ushort)(short)x));
        guest.Write16(spriteAddr + layout.SpriteY, unchecked((ushort)(short)y));
    }

    private static uint ReadBits(GuestContext guest, uint structAddr, BitLocation loc)
    {
        uint raw = guest.Read32(structAddr + loc.WordOffset);
        return (raw >> loc.Shift) & loc.Mask;
    }

    private static void WriteBits(GuestContext guest, uint structAddr, BitLocation loc, uint value)
    {
        uint addr = structAddr + loc.WordOffset;
        uint raw = guest.Read32(addr);
        raw = (raw & ~(loc.Mask << loc.Shift)) | ((value & loc.Mask) << loc.Shift);
        guest.Write32(addr, raw);
    }

    private static uint AllocateAndWrite(ReadOnlySpan<byte> bytes)
    {
        uint addr = Guest.Machine.NativeMemory.Allocate(bytes.Length, "fast-travel-balloon");
        WriteGuest(addr, bytes);
        return addr;
    }

    private static void WriteGuest(uint addr, ReadOnlySpan<byte> bytes)
    {
        if (!Guest.Machine.NativeMemory.TryGetSpan(addr, bytes.Length, out var span))
            throw new InvalidOperationException($"Guest memory at 0x{addr:X8} ({bytes.Length} bytes) is not writable.");
        bytes.CopyTo(span);
    }

    private static byte[] Words(params uint[] values)
    {
        byte[] bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4, 4), values[i]);
        return bytes;
    }

    /// <summary>The first frame of the strip, cut into the three sprites, and its palette.</summary>
    internal sealed record DecodedArt(byte[] TopFrame, byte[] MidBackFrame, byte[] BasketFrontFrame, byte[] Palette32);

    private readonly record struct Anchor(uint PlayerObjAddr, uint PlayerSpriteId, uint PlayerSpriteAddr, int PlayerX, int PlayerY, int BasketX, int BasketY);

    private readonly record struct BitLocation(uint WordOffset, int Shift, uint Mask)
    {
        public static BitLocation From(StructLayout container, string fieldName, uint baseOffset = 0)
        {
            var field = container[fieldName];
            uint totalBytes = baseOffset + (uint)field.Offset;
            uint wordOffset = totalBytes & ~3u;
            int bitPos = (int)((totalBytes - wordOffset) * 8) + field.BitShift;
            int bits = field.IsBitField ? field.BitCount : field.Size * 8;
            uint mask = bits >= 32 ? uint.MaxValue : (1u << bits) - 1u;
            return new BitLocation(wordOffset, bitPos, mask);
        }
    }

    private sealed class SpriteLayout
    {
        public uint SpritesTable { get; }
        public uint SpriteSize { get; }
        public uint SpriteTemplate { get; }
        public uint SpriteX { get; }
        public uint SpriteY { get; }
        public uint SpriteX2 { get; }
        public uint SpriteY2 { get; }
        public uint SpriteSubpriority { get; }
        public BitLocation SpriteInUse { get; }
        public BitLocation SpriteInvisible { get; }
        public BitLocation SpriteCenterToCornerVecX { get; }
        public BitLocation SpriteCenterToCornerVecY { get; }
        public uint SpriteCallback { get; }
        public BitLocation SpriteCoordOffsetEnabled { get; }
        public BitLocation SpriteSubspriteMode { get; }
        public BitLocation SpriteOamTileNum { get; }
        public BitLocation SpriteOamPriority { get; }
        public BitLocation ObjFixedPriority { get; }

        private SpriteLayout(ExpansionGame game)
        {
            SpritesTable = game.Symbols.Address("gSprites");
            var sprite = game.Layout.Struct("Sprite");
            var oam = game.Layout.Struct("OamData");
            var obj = game.Layout.Struct("ObjectEvent");
            uint oamOffset = (uint)sprite["oam"].Offset;

            SpriteSize = (uint)sprite.Size;
            SpriteTemplate = (uint)sprite["template"].Offset;
            SpriteX = (uint)sprite["x"].Offset;
            SpriteY = (uint)sprite["y"].Offset;
            SpriteX2 = (uint)sprite["x2"].Offset;
            SpriteY2 = (uint)sprite["y2"].Offset;
            SpriteSubpriority = (uint)sprite["subpriority"].Offset;
            SpriteInUse = BitLocation.From(sprite, "inUse");
            SpriteInvisible = BitLocation.From(sprite, "invisible");
            SpriteCenterToCornerVecX = BitLocation.From(sprite, "centerToCornerVecX");
            SpriteCenterToCornerVecY = BitLocation.From(sprite, "centerToCornerVecY");
            SpriteCallback = (uint)sprite["callback"].Offset;
            SpriteCoordOffsetEnabled = BitLocation.From(sprite, "coordOffsetEnabled");
            SpriteSubspriteMode = BitLocation.From(sprite, "subspriteMode");
            SpriteOamTileNum = BitLocation.From(oam, "tileNum", oamOffset);
            SpriteOamPriority = BitLocation.From(oam, "priority", oamOffset);
            ObjFixedPriority = BitLocation.From(obj, "fixedPriority");
        }

        public static SpriteLayout For(ExpansionGame game) => new(game);
    }

    private sealed class RuntimeState
    {
        public uint TopTilesAddr;
        public uint MidBackTilesAddr;
        public uint BasketFrontTilesAddr;
        public uint PaletteAddr;
        public uint SpritePaletteAddr;
        public uint TopOamAddr;
        public uint LowerOamAddr;
        public uint TopImagesAddr;
        public uint MidBackImagesAddr;
        public uint BasketFrontImagesAddr;
        public uint TopTemplateAddr;
        public uint MidBackTemplateAddr;
        public uint BasketFrontTemplateAddr;

        public uint TopSpriteAddr;
        public uint MidBackSpriteAddr;
        public uint BasketFrontSpriteAddr;
        public BalloonArt? Art;
        public ModKey CloudEdge = BalloonArt.DefaultCloudEdge;

        public bool FallbackMode;
        public uint LastAnim = uint.MaxValue;

        public uint PlayerObjAddr;
        public uint PlayerSpriteId = MaxSprites;
        public uint PlayerSpriteAddr;
        public int PlayerStartX;
        public int PlayerStartY;
        public int BasketCenterX;
        public int BasketBaseY;

        public bool BasketTileMarked;
        public int BasketTileX;
        public int BasketTileY;
        public MapId BasketTileMap;

        public int StandX;
        public int SeatX;
        public int SeatY;
        public bool WalkFacingEast;
        public bool HopFacingEast;

        public bool PlayerPriorityOverridden;
        public bool PlayerLifted;
        public uint OrigFixedPriority;
        public uint OrigPlayerOamPriority;
        public byte OrigPlayerSubpriority;
        public uint OrigPlayerSubspriteMode;

        public uint CamTargetId = MaxSprites;
        public uint CamTargetAddr;
        public int CamX;
        public int CamY;
    }
}
