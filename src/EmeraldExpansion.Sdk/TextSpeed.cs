namespace EmeraldExpansion.Sdk;

/// <summary>Dialogue text speed decided by a mod, without touching the player's saved option.</summary>
public static class TextSpeed
{
    // Build 41 never calls GetPlayerTextSpeed's body directly: GCC split it into an inlined head (the gTextFlags.forceMidTextSpeed
    // test) and this clone, which every text speed getter and RenderText/RunTextPrinters call
    private const string SpeedFunction = "GetPlayerTextSpeed.part.0";

    /// <summary>
    /// Forces a text speed while <paramref name="speed"/> returns one (<c>OPTIONS_TEXT_SPEED_SLOW</c> 0, <c>MID</c> 1, <c>FAST</c> 2,
    /// <c>INSTANT</c> 3); null leaves the player's. It wraps the part of <c>GetPlayerTextSpeed</c> that reads the player's option
    /// (build 41's <c>GetPlayerTextSpeed.part.0</c>), which every text printer reaches: the frame delay, the speed modifier, the scroll
    /// speed and the instant-text check all come from the game's own tables for the forced speed. <paramref name="speed"/> is asked
    /// each time the game reads the speed, several times a frame while text prints. The game's own forced mid speed
    /// (<c>messageautoscroll</c>) still wins, and the <c>FLAG_TEXT_SPEED_INSTANT</c> binding and <c>TEXT_SPEED_INSTANT</c> apply only
    /// while <paramref name="speed"/> returns null.
    /// </summary>
    /// <exception cref="ArgumentException">The loaded game has no <c>GetPlayerTextSpeed.part.0</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">(When the game reads the speed) <paramref name="speed"/> returned a value outside 0-3.</exception>
    public static void Force(ExpansionGame game, Func<GuestContext, int?> speed)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(speed);
        game.Functions.Wrap(SpeedFunction, (ctx, next) =>
        {
            if (speed(ctx) is not { } forced)
            {
                next();
                return;
            }

            ctx.Result = forced is >= 0 and <= 3 ? (uint)forced
                : throw new ArgumentOutOfRangeException(nameof(speed), forced, "Text speeds are 0 (slow) to 3 (instant).");
        });
    }
}
