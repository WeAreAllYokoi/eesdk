namespace EmeraldExpansion.Sdk;

/// <summary>
/// The fishing chain (<c>I_FISHING_CHAIN</c>, turned on with <c>game.Config.Configure("I_FISHING_CHAIN", 1u)</c>): the game counts
/// consecutive qualifying fishing encounters in <c>gChainFishingDexNavStreak</c>, saturating at 255, and its extra shiny rolls stop
/// growing at 20.
/// </summary>
public static class FishingChain
{
    /// <summary>The current streak, the byte the game keeps in <c>gChainFishingDexNavStreak</c>.</summary>
    public static int Streak(ExpansionGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Guest.Memory.Peek<byte>(game.Symbols.Address("gChainFishingDexNavStreak"));
    }

    /// <summary>
    /// Runs <paramref name="advanced"/> each time the game's <c>UpdateChainFishingStreak</c> returns, with the streak it left. Resets
    /// (a map change, not even a nibble, a Pokémon that got away, a battle with a shiny one hooked) are direct writes elsewhere in the game that no hook sees; read
    /// <see cref="Streak"/> when you need the value.
    /// </summary>
    public static void OnAdvanced(ExpansionGame game, Action<GuestContext, int> advanced)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(advanced);
        uint streak = game.Symbols.Address("gChainFishingDexNavStreak");
        game.Functions.HookReturn("UpdateChainFishingStreak", ctx => advanced(ctx, ctx.Read8(streak)));
    }
}
