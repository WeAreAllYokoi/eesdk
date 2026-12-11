namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// The SDK's own 64x24 cloud-edge strip for <see cref="BalloonArt.DefaultCloudEdge"/>: row 0 is the cover side and the
/// puffs hang down toward the picture. It's the embedded <c>Travel/cloud-edge.png</c>.
/// </summary>
internal static class CloudEdgeArt
{
    private const string EmbeddedName = "EmeraldExpansion.Sdk.Travel.cloud-edge.png";

    private static readonly Lazy<byte[]> CachedPng = new(LoadPng);

    public static ModKey Key { get; } = ModKey.Of(ExpansionSdk.ModId, "travel/cloud-edge");

    public static byte[] PngBytes => CachedPng.Value;

    public static void Register(Mod sdkMod)
    {
        ArgumentNullException.ThrowIfNull(sdkMod);
        if (sdkMod.Resources.TryGetSource(Key, out _))
            return;

        sdkMod.Resources.Add(sdkMod, Key, GbaFormats.Png, () => PngBytes);
    }

    private static byte[] LoadPng()
    {
        using var stream = typeof(CloudEdgeArt).Assembly.GetManifestResourceStream(EmbeddedName)
            ?? throw new InvalidOperationException($"The SDK's cloud edge ({EmbeddedName}) isn't embedded in the assembly.");
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
