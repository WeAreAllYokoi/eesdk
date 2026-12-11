using ADMG101.ModApi.Presentation;
using ADMG101.ModApi.UI;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// Pure 60 fps animation math for <see cref="BalloonJourney"/>. The milestones are counted in frames of a 20 fps
/// animation of the take-off, arrival and cloud cover; each is 3 game frames.
/// </summary>
internal static class BalloonTimeline
{
    public const int GameFramesPerMockupFrame = 3;
    public const int TakeOffTotalFrames = 176 * GameFramesPerMockupFrame; // 528 frames (~8.8 s)
    public const int ArrivalTotalFrames = 160 * GameFramesPerMockupFrame; // 480 frames (~8.0 s)
    public const int FallbackFadeFrames = 20;
    public const float MaxZoomOut = 0.25f;

    public static readonly UiColor CloudFill = new(248, 248, 248, 255);

    // Take-off mockup frame milestones (at 20 fps)
    private const float TakeOffWalkStart = 10f;
    private const float TakeOffWalkEnd = 26f;
    private const float TakeOffHopStart = 30f;
    private const float TakeOffHopEnd = 40f;
    private const float TakeOffCoverStart = 46f;
    private const float TakeOffCoverDuration = 24f;
    private const float TakeOffLiftStart = 50f;
    private const float TakeOffLiftEnd = 150f;
    private const float TakeOffZoomStart = 70f;
    private const float TakeOffZoomEnd = 165f;
    private const float TakeOffFadeStart = 150f;
    private const float TakeOffFadeEnd = 170f;

    // Arrival mockup frame milestones (at 20 fps)
    private const float ArrivalDownEnd = 110f;
    private const float ArrivalZoomStart = 20f;
    private const float ArrivalZoomEnd = 112f;
    private const float ArrivalFadeEnd = 18f;
    private const float ArrivalCoverStart = 112f;
    private const float ArrivalCoverDuration = 24f;
    private const float ArrivalLand = 110f;
    private const float ArrivalHopStart = 122f;
    private const float ArrivalHopEnd = 132f;

    public static float Ease(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public static TakeOffSample SampleTakeOff(int frame)
    {
        float m = Math.Max(0, frame) / (float)GameFramesPerMockupFrame;

        float walkT = Math.Clamp((m - TakeOffWalkStart) / (TakeOffWalkEnd - TakeOffWalkStart), 0f, 1f);
        bool isWalking = m >= TakeOffWalkStart && m < TakeOffWalkEnd;

        float hopT = Math.Clamp((m - TakeOffHopStart) / (TakeOffHopEnd - TakeOffHopStart), 0f, 1f);
        bool isHopping = m >= TakeOffHopStart && m < TakeOffHopEnd;
        bool isSeated = m >= TakeOffHopEnd;
        bool playerInside = isSeated || (isHopping && hopT > 0.6f);

        int basketDip = m >= TakeOffHopEnd && m < TakeOffHopEnd + 2f ? 1 : 0;
        int playerBounce = m >= TakeOffHopEnd && m < TakeOffHopEnd + 2f ? 2
            : m >= TakeOffHopEnd + 2f && m < TakeOffHopEnd + 3f ? 1
            : 0;

        float altitude = 0f;
        if (m >= TakeOffLiftStart)
        {
            float liftEase = Ease((m - TakeOffLiftStart) / (TakeOffLiftEnd - TakeOffLiftStart));
            float drift = MathF.Max(0f, m - TakeOffLiftEnd) * 1.5f;
            float bobScale = Math.Clamp((m - TakeOffLiftStart) / 8f, 0f, 1f);
            float bob = MathF.Sin(m * 0.45f) * 1.5f * bobScale;
            altitude = 150f * liftEase + drift + bob;
        }

        float cameraFollow = Ease((m - TakeOffLiftStart) / (TakeOffLiftEnd - TakeOffLiftStart));
        float cameraOffsetY = -0.7f * altitude;
        float zoomOut = MaxZoomOut * Ease((m - TakeOffZoomStart) / (TakeOffZoomEnd - TakeOffZoomStart));
        float coverIn = Ease((m - TakeOffCoverStart) / TakeOffCoverDuration);
        byte fadeAlpha = (byte)Math.Round(255f * Ease((m - TakeOffFadeStart) / (TakeOffFadeEnd - TakeOffFadeStart)));

        return new TakeOffSample(
            WalkT: walkT,
            IsWalking: isWalking,
            HopT: hopT,
            IsHopping: isHopping,
            IsSeated: isSeated,
            PlayerInside: playerInside,
            BasketDip: basketDip,
            PlayerBounce: playerBounce,
            Altitude: altitude,
            CameraFollow: cameraFollow,
            CameraOffsetY: cameraOffsetY,
            ZoomOut: zoomOut,
            CoverIn: coverIn,
            FadeAlpha: fadeAlpha);
    }

    public static ArrivalSample SampleArrival(int frame)
    {
        float m = Math.Max(0, frame) / (float)GameFramesPerMockupFrame;

        float altitude = 0f;
        if (m < ArrivalDownEnd)
        {
            float baseAlt = 180f * (1f - Ease(m / ArrivalDownEnd));
            float bob = MathF.Sin(m * 0.45f) * 1.5f * MathF.Min(1f, baseAlt / 20f);
            altitude = baseAlt + bob;
        }

        int basketDip = m >= ArrivalLand && m < ArrivalLand + 2f ? 1 : 0;

        float hopT = Math.Clamp((m - ArrivalHopStart) / (ArrivalHopEnd - ArrivalHopStart), 0f, 1f);
        bool isHopping = m >= ArrivalHopStart && m < ArrivalHopEnd;
        bool hasLanded = m >= ArrivalHopEnd;
        bool playerInside = !hasLanded && (!isHopping || hopT < 0.4f);

        float cameraReturn = Ease(m / ArrivalDownEnd);
        float cameraOffsetY = -0.7f * altitude;
        float zoomOut = MaxZoomOut * (1f - Ease((m - ArrivalZoomStart) / (ArrivalZoomEnd - ArrivalZoomStart)));
        float coverIn = 1f - Ease((m - ArrivalCoverStart) / ArrivalCoverDuration);
        byte fadeAlpha = (byte)Math.Round(255f * (1f - Ease(m / ArrivalFadeEnd)));

        return new ArrivalSample(
            Altitude: altitude,
            BasketDip: basketDip,
            HopT: hopT,
            IsHopping: isHopping,
            HasLanded: hasLanded,
            PlayerInside: playerInside,
            CameraReturn: cameraReturn,
            CameraOffsetY: cameraOffsetY,
            ZoomOut: zoomOut,
            CoverIn: coverIn,
            FadeAlpha: fadeAlpha);
    }

    public static PictureEffect FullWhiteEffect(ModKey cloudEdge) =>
        new(MaxZoomOut, new UiColor(255, 255, 255, 255), new PictureCover(cloudEdge, CloudFill, 1f));

    public static PictureEffect PlainFadeEffect(byte alpha) =>
        new(0f, new UiColor(255, 255, 255, alpha), default);
}

internal readonly record struct TakeOffSample(
    float WalkT,
    bool IsWalking,
    float HopT,
    bool IsHopping,
    bool IsSeated,
    bool PlayerInside,
    int BasketDip,
    int PlayerBounce,
    float Altitude,
    float CameraFollow,
    float CameraOffsetY,
    float ZoomOut,
    float CoverIn,
    byte FadeAlpha)
{
    public PictureEffect ToPictureEffect(ModKey cloudEdge) =>
        new(ZoomOut, new UiColor(255, 255, 255, FadeAlpha), new PictureCover(cloudEdge, BalloonTimeline.CloudFill, CoverIn));
}

internal readonly record struct ArrivalSample(
    float Altitude,
    int BasketDip,
    float HopT,
    bool IsHopping,
    bool HasLanded,
    bool PlayerInside,
    float CameraReturn,
    float CameraOffsetY,
    float ZoomOut,
    float CoverIn,
    byte FadeAlpha)
{
    public PictureEffect ToPictureEffect(ModKey cloudEdge) =>
        new(ZoomOut, new UiColor(255, 255, 255, FadeAlpha), new PictureCover(cloudEdge, BalloonTimeline.CloudFill, CoverIn));
}
