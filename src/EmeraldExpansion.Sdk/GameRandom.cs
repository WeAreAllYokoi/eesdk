namespace EmeraldExpansion.Sdk;

/// <summary>
/// The game's own random number generator (<c>src/random.c</c>, an SFC32 generator in <c>gRngValue</c>), used from a mod so its
/// choices replay with the game. For a plain draw call it: <c>game.Functions.Call(ctx, "Random32").AsUInt32()</c>.
/// </summary>
public static class GameRandom
{
    // sizeof(rng_value_t), struct Sfc32State in include/random.h, for a descriptor that does not measure it
    private const int SourceStateBytes = 16;

    /// <summary>
    /// Runs <paramref name="draw"/> on a stream seeded with <paramref name="seed"/> (the game's <c>SeedRng</c>), then puts the game's
    /// own generator state back, so the same seed gives the same draws every time and the game's stream is as it was.
    /// <paramref name="draw"/> gets a function that draws the next 32-bit number (<c>Random32</c>).
    /// </summary>
    /// <exception cref="InvalidOperationException">Not on the game thread inside <paramref name="ctx"/> (see <see cref="IGameFunctions.Call"/>).</exception>
    public static T WithSeed<T>(ExpansionGame game, GuestContext ctx, uint seed, Func<Func<uint>, T> draw)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(draw);
        T[] result = [];
        Seeded(game, ctx, seed, () => result = [draw(() => game.Functions.Call(ctx, "Random32").AsUInt32())]);
        return result is [var value] ? value : throw new InvalidOperationException("The seeded draw did not run.");
    }

    /// <summary>
    /// An index into <paramref name="weights"/> drawn from the game's generator in proportion to its weight (the game's
    /// <c>RandomWeightedIndex</c>). The weights are copied to the guest stack for the call; each is 0-255 and there are 1-255 of them.
    /// Do not call it from a wrapper before its <c>next</c> has run (the stack is reserved).
    /// </summary>
    /// <exception cref="ArgumentException">No weights, more than 255, or all of them zero.</exception>
    public static byte WeightedIndex(ExpansionGame game, GuestContext ctx, ReadOnlySpan<byte> weights)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(ctx);
        if (weights.Length is 0 or > byte.MaxValue)
        {
            throw new ArgumentException($"RandomWeightedIndex takes 1 to 255 weights, not {weights.Length}.", nameof(weights));
        }

        int total = 0;
        foreach (byte weight in weights)
        {
            total += weight;
        }

        if (total == 0)
        {
            throw new ArgumentException("Every weight is zero; at least one must be above zero.", nameof(weights));
        }

        uint address = ctx.Reserve(weights.Length);
        ctx.WriteBytes(address, weights);
        return game.Functions.Call(ctx, "RandomWeightedIndex", address, (uint)weights.Length).AsByte();
    }

    /// <summary>Runs <paramref name="body"/> with the game's generator seeded with <paramref name="seed"/>, then restores its state.</summary>
    internal static void Seeded(ExpansionGame game, GuestContext ctx, uint seed, Action body)
    {
        uint state = game.Symbols.Address("gRngValue");
        int size = game.Layout?.Structs.TryGetValue("Sfc32State", out var layout) == true ? layout.Size : SourceStateBytes;
        byte[] saved = new byte[size];
        ctx.ReadBytes(state, saved);
        try
        {
            game.Functions.Call(ctx, "SeedRng", seed);
            body();
        }
        finally
        {
            ctx.WriteBytes(state, saved);
        }
    }
}
