
namespace EmeraldExpansion.Sdk.Content;

/// <summary>Where a semi-invulnerable move's user is during its charging turn (<c>enum SemiInvulnerableState</c>).</summary>
public enum SemiInvulnerablePhase
{
    /// <summary><c>STATE_UNDERGROUND</c> (Dig): Earthquake and Magnitude hit it, for double damage.</summary>
    Underground,

    /// <summary><c>STATE_UNDERWATER</c> (Dive): Surf and Whirlpool hit it, for double damage.</summary>
    Underwater,

    /// <summary><c>STATE_ON_AIR</c> (Fly, Bounce): Gust, Twister, Thunder, Sky Uppercut and Hurricane hit it.</summary>
    InTheAir,

    /// <summary><c>STATE_PHANTOM_FORCE</c> (Phantom Force, Shadow Force): nothing hits it.</summary>
    Vanished,
}

/// <summary>
/// Two-turn and semi-invulnerable moves (upstream: <c>EFFECT_TWO_TURNS_ATTACK</c>, <c>EFFECT_SOLAR_BEAM</c>,
/// <c>EFFECT_SEMI_INVULNERABLE</c>), for <see cref="ExpansionContent.Moves"/> and <see cref="ExpansionContent.MoveEffects"/>
/// rows. The first turn charges (the move's charge message, <c>BattleScript_TwoTurnMoveCharging</c>), the second turn the
/// effect's own script runs; Power Herb and the move's weather skip the charge. An added move effect may be two-turn or
/// semi-invulnerable too.
/// </summary>
public static class MoveRows
{
    /// <summary>
    /// A move effect row that charges for a turn (<c>twoTurnEffect</c>); with <paramref name="semiInvulnerable"/> its user is also
    /// out of reach during the charge (<c>semiInvulnerableEffect</c>).
    /// </summary>
    public static IRowWriter SetTwoTurn(this IRowWriter effect, bool semiInvulnerable = false) =>
        effect.Set("twoTurnEffect", 1).Set("semiInvulnerableEffect", semiInvulnerable ? 1 : 0);

    /// <summary>
    /// A two-turn move's charge: the battle string shown on the charging turn (a <c>STRINGID_*</c> value of the build, such as
    /// <c>STRINGID_PKMNTOOKSUNLIGHT</c>) and, optionally, the <c>BATTLE_WEATHER_*</c> in which it fires at once (Solar Beam's sun;
    /// 0, <c>BATTLE_WEATHER_NONE</c>, never).
    /// </summary>
    public static IRowWriter SetTwoTurnAttack(this IRowWriter move, int chargeStringId, int fireAtOnceInWeather = 0) =>
        move.Set("argument.twoTurnAttack.stringId", chargeStringId).Set("argument.twoTurnAttack.state", 0)
            .Set("argument.twoTurnAttack.weather", fireAtOnceInWeather);

    /// <summary>
    /// A semi-invulnerable move's charge: the battle string of the charging turn (a <c>STRINGID_*</c> value) and where its user is
    /// meanwhile, as <paramref name="game"/>'s build numbers it (<c>STATE_*</c>).
    /// </summary>
    public static IRowWriter SetSemiInvulnerableAttack(this IRowWriter move, ExpansionGame game, int chargeStringId, SemiInvulnerablePhase phase)
    {
        ArgumentNullException.ThrowIfNull(game);
        string state = phase switch
        {
            SemiInvulnerablePhase.Underground => "STATE_UNDERGROUND",
            SemiInvulnerablePhase.Underwater => "STATE_UNDERWATER",
            SemiInvulnerablePhase.InTheAir => "STATE_ON_AIR",
            SemiInvulnerablePhase.Vanished => "STATE_PHANTOM_FORCE",
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Not a phase a move may use (Sky Drop's and Commander's states belong to them)."),
        };
        long value = game.Layout.Descriptor.TryGetNamedValue(state, out long found) ? found : throw new NotSupportedException($"{game.Identity.GameId} has no {state}.");
        return move.Set("argument.twoTurnAttack.stringId", chargeStringId).Set("argument.twoTurnAttack.state", value).Set("argument.twoTurnAttack.weather", 0);
    }
}
