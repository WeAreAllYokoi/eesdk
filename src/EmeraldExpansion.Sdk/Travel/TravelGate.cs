using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>
/// A rule that decides whether a fast-travel destination is open when the player talks to its Captain. Evaluate rules on
/// the game thread inside the Captain's script.
/// </summary>
public abstract record TravelGate
{
    private const int MinBadges = 1;
    private const int MaxBadges = 8;

    private static readonly string[] KantoBadgeFlags =
    [
        "ADMG_KANTO_FLAG_BADGE01_GET",
        "ADMG_KANTO_FLAG_BADGE02_GET",
        "ADMG_KANTO_FLAG_BADGE03_GET",
        "ADMG_KANTO_FLAG_BADGE04_GET",
        "ADMG_KANTO_FLAG_BADGE05_GET",
        "ADMG_KANTO_FLAG_BADGE06_GET",
        "ADMG_KANTO_FLAG_BADGE07_GET",
        "ADMG_KANTO_FLAG_BADGE08_GET",
    ];

    private TravelGate()
    {
    }

    /// <summary>Always open.</summary>
    public static TravelGate Always { get; } = new AlwaysGate();

    /// <summary>Never open.</summary>
    public static TravelGate Never { get; } = new NeverGate();

    /// <summary>Open once the player is a Pokémon League Champion (<c>FLAG_SYS_GAME_CLEAR</c> in Hoenn or <c>ADMG_KANTO_FLAG_SYS_GAME_CLEAR</c> in Kanto).</summary>
    public static TravelGate Champion { get; } = new ChampionGate();

    /// <summary>Open once the player has at least <paramref name="count"/> badges in Hoenn or in Kanto (1 to 8).</summary>
    /// <param name="count">The number of badges required, from 1 to 8.</param>
    /// <returns>The gate.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is outside 1 to 8.</exception>
    public static TravelGate Badges(int count)
    {
        if (count is < MinBadges or > MaxBadges)
            throw new ArgumentOutOfRangeException(nameof(count), count, $"Badge count must be between {MinBadges} and {MaxBadges}.");
        return new BadgesGate(count);
    }

    /// <summary>Open while <paramref name="flag"/> is set (any flag name the game or Kanto's regional bank defines).</summary>
    /// <param name="flag">The flag's name, such as <c>FLAG_SYS_GAME_CLEAR</c> or <c>ADMG_KANTO_FLAG_SYS_GAME_CLEAR</c>.</param>
    /// <returns>The gate.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="flag"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="flag"/> is empty or white space.</exception>
    public static TravelGate Flag(string flag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flag);
        return new FlagGate(flag);
    }

    /// <summary>Open when <paramref name="check"/> returns true; it runs on the game thread inside the Captain's script.</summary>
    /// <param name="check">The rule to evaluate.</param>
    /// <returns>The gate.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is null.</exception>
    public static TravelGate When(Func<ScriptCall, bool> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return new WhenGate(check);
    }

    internal bool Evaluate(ExpansionGame game, ScriptCall call) => this switch
    {
        AlwaysGate => true,
        NeverGate => false,
        ChampionGate => IsChampion(game, call.Context),
        BadgesGate badges => HasBadges(game, call.Context, badges.Count),
        FlagGate flag => game.Flags.Get(call.Context, ResolveFlagId(game, flag.FlagName)),
        WhenGate rule => rule.Check(call),
        _ => false,
    };

    internal static uint ResolveFlagId(ExpansionGame game, string flagName)
    {
        if (TryResolveFlagId(game, flagName, out uint id))
        {
            if (!game.Flags.IsValid(id))
                throw new ArgumentOutOfRangeException(nameof(flagName), flagName, $"{flagName} is flag 0x{id:X4}, which the game refuses.");
            return id;
        }

        throw new KeyNotFoundException($"This build has no flag named {flagName}.");
    }

    private static bool IsChampion(ExpansionGame game, GuestContext context)
    {
        if (game.Flags.Get(context, game.Flags.IdOf("FLAG_SYS_GAME_CLEAR")))
            return true;
        return TryResolveRegionalFlagId(game, "ADMG_KANTO_FLAG_SYS_GAME_CLEAR", out uint kantoClear)
            && game.Flags.IsValid(kantoClear)
            && game.Flags.Get(context, kantoClear);
    }

    private static bool HasBadges(ExpansionGame game, GuestContext context, int required)
    {
        uint hoennFirst = game.Flags.IdOf("FLAG_BADGE01_GET");
        int hoenn = 0;
        for (uint i = 0; i < MaxBadges; i++)
        {
            if (game.Flags.Get(context, hoennFirst + i) && ++hoenn >= required)
                return true;
        }

        int kanto = 0;
        foreach (string name in KantoBadgeFlags)
        {
            if (TryResolveRegionalFlagId(game, name, out uint id) && game.Flags.IsValid(id)
                && game.Flags.Get(context, id) && ++kanto >= required)
                return true;
        }

        return false;
    }

    private static bool TryResolveFlagId(ExpansionGame game, string flagName, out uint id)
    {
        if (game.Ids.Flags.TryGetValue(flagName, out int value) && value >= 0)
        {
            id = (uint)value;
            return true;
        }

        return TryResolveRegionalFlagId(game, flagName, out id);
    }

    private static bool TryResolveRegionalFlagId(ExpansionGame game, string flagName, out uint id)
    {
        if (game.Ids.Tables.TryGetValue("regionalFlags", out var regional) && regional.TryGetValue(flagName, out int value) && value >= 0)
        {
            id = (uint)value;
            return true;
        }

        id = 0;
        return false;
    }

    internal sealed record AlwaysGate : TravelGate;

    internal sealed record NeverGate : TravelGate;

    internal sealed record ChampionGate : TravelGate;

    internal sealed record BadgesGate(int Count) : TravelGate;

    internal sealed record FlagGate(string FlagName) : TravelGate;

    internal sealed record WhenGate(Func<ScriptCall, bool> Check) : TravelGate;
}
