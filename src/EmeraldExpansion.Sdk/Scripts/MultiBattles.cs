using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>A multi battle's format (<c>enum ADMG_MultiBattleFormat</c>).</summary>
public enum MultiBattleFormat
{
    /// <summary>The player and a partner against two trainers (<c>multi_2_vs_2</c>).</summary>
    TwoVsTwo = 1,

    /// <summary>The player and a partner against one trainer who sends out two Pokémon (<c>multi_2_vs_1</c>).</summary>
    TwoVsOne = 2,
}

/// <summary>
/// The result of <see cref="ScriptBuilder.StartMultiBattle"/> in <c>VAR_RESULT</c> when the battle did not start
/// (<c>enum ADMG_BattleRequestStatus</c>); after a battle <c>VAR_RESULT</c> is its <c>B_OUTCOME_*</c> instead.
/// </summary>
public enum MultiBattleRefusal
{
    /// <summary>Not a format the game starts.</summary>
    InvalidFormat = 0x100,

    /// <summary>No such partner (<c>PARTNER_NONE</c>, or past <c>PARTNER_COUNT</c>).</summary>
    InvalidPartner,

    /// <summary>An opponent the game refuses in that role, a missing second opponent (2 vs 2), or a second one given for 2 vs 1.</summary>
    InvalidOpponent,

    /// <summary>None of the player's first three Pokémon can battle.</summary>
    NotEnoughPokemon,

    /// <summary>The battle start was refused after the checks.</summary>
    Refused,
}

/// <summary>
/// A multi battle a script starts (<see cref="ScriptBuilder.StartMultiBattle"/>): the player's first three Pokémon and a partner
/// trainer's team against one or two trainers, as upstream's <c>multi_fixed_2_vs_2</c> and <c>multi_fixed_2_vs_1</c> macros.
/// </summary>
/// <param name="Format">Who is on each side.</param>
/// <param name="OpponentA">The first (or only) opposing trainer.</param>
/// <param name="Partner">The partner's <c>PARTNER_*</c> number (<c>PARTNER_STEVEN</c> is 1).</param>
public sealed record MultiBattle(MultiBattleFormat Format, ContentRef OpponentA, int Partner)
{
    /// <summary>Trainer A's text when beaten.</summary>
    public string? DefeatTextA { get; init; }

    /// <summary>The second opposing trainer (2 vs 2 only).</summary>
    public ContentRef? OpponentB { get; init; }

    /// <summary>Trainer B's text when beaten.</summary>
    public string? DefeatTextB { get; init; }
}
