
namespace EmeraldExpansion.Sdk.Content;

/// <summary>Roles a trainer's party pool member can play (<c>MON_POOL_TAG_*</c> in <c>include/trainer_pools.h</c>).</summary>
[Flags]
public enum PoolTag
{
    /// <summary>No role.</summary>
    None = 0,
    /// <summary><c>MON_POOL_TAG_LEAD</c>: sent out first; the basic ruleset allows one.</summary>
    Lead = 1 << 0,
    /// <summary><c>MON_POOL_TAG_ACE</c>: sent out last; the basic ruleset allows one.</summary>
    Ace = 1 << 1,
    /// <summary><c>MON_POOL_TAG_WEATHER_SETTER</c>.</summary>
    WeatherSetter = 1 << 2,
    /// <summary><c>MON_POOL_TAG_WEATHER_ABUSER</c>.</summary>
    WeatherAbuser = 1 << 3,
    /// <summary><c>MON_POOL_TAG_SUPPORT</c>.</summary>
    Support = 1 << 4,
    /// <summary><c>MON_POOL_TAG_TAG6</c>.</summary>
    Tag6 = 1 << 5,
    /// <summary><c>MON_POOL_TAG_TAG7</c>.</summary>
    Tag7 = 1 << 6,
    /// <summary><c>MON_POOL_TAG_TAG8</c>.</summary>
    Tag8 = 1 << 7,
}

/// <summary>The compiled pool rulesets a trainer can pick from (<c>POOL_RULESET_*</c>).</summary>
public enum PoolRuleset
{
    /// <summary><c>POOL_RULESET_BASIC</c>: at most one lead and one ace.</summary>
    Basic,
    /// <summary><c>POOL_RULESET_DOUBLES</c>.</summary>
    Doubles,
    /// <summary><c>POOL_RULESET_WEATHER_SINGLES</c>: needs a weather setter and a weather abuser.</summary>
    WeatherSingles,
    /// <summary><c>POOL_RULESET_WEATHER_DOUBLES</c>.</summary>
    WeatherDoubles,
    /// <summary><c>POOL_RULESET_SUPPORT_DOUBLES</c>.</summary>
    SupportDoubles,
}

/// <summary>How members are picked from a pool (<c>POOL_PICK_*</c>).</summary>
public enum PoolPick
{
    /// <summary><c>POOL_PICK_DEFAULT</c>: at random.</summary>
    Default,
    /// <summary><c>POOL_PICK_LOWEST</c>: the first eligible members in pool order.</summary>
    Lowest,
}

/// <summary>Which members are removed from a pool before picking (<c>POOL_PRUNE_*</c>).</summary>
public enum PoolPrune
{
    /// <summary><c>POOL_PRUNE_NONE</c>.</summary>
    None,
    /// <summary><c>POOL_PRUNE_TEST</c>.</summary>
    Test,
    /// <summary><c>POOL_PRUNE_RANDOM_TAG</c>.</summary>
    RandomTag,
}

/// <summary>
/// Trainer and trainer party rows written the way <c>src/data/trainers.h</c> writes them, for
/// <see cref="ExpansionContent.Trainers"/> rows (<c>struct Trainer</c>) and their <c>party</c> members (<c>struct TrainerMon</c>).
/// </summary>
public static class TrainerRows
{
    private const int IvBits = 5;

    /// <summary>
    /// A party member's IVs, in the argument order of <c>TRAINER_PARTY_IVS(hp, atk, def, speed, spatk, spdef)</c>, packed into
    /// <c>iv</c> as that macro does.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An IV is not 0-31.</exception>
    public static IRowWriter Ivs(this IRowWriter member, int hp, int attack, int defense, int speed, int spAttack, int spDefense)
    {
        long packed = 0;
        int stat = 0;
        foreach (int iv in (ReadOnlySpan<int>)[hp, attack, defense, speed, spAttack, spDefense])
        {
            if (iv is < 0 or > 31)
            {
                throw new ArgumentOutOfRangeException(nameof(member), iv, $"IV {stat} is {iv}; IVs are 0-31.");
            }

            packed |= (long)iv << (stat++ * IvBits);
        }

        return member.Set("iv", packed);
    }

    /// <summary>
    /// A party member's EVs, in the argument order of <c>TRAINER_PARTY_EVS(hp, atk, def, speed, spatk, spdef)</c>, placed as the
    /// six bytes that macro stores (HP, Attack, Defense, Special Attack, Special Defense, Speed).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An EV is not 0-255.</exception>
    public static IRowWriter Evs(this IRowWriter member, int hp, int attack, int defense, int speed, int spAttack, int spDefense)
    {
        int[] stored = [hp, attack, defense, spAttack, spDefense, speed];
        foreach (int ev in stored)
        {
            if (ev is < 0 or > 255)
            {
                throw new ArgumentOutOfRangeException(nameof(member), ev, $"An EV is {ev}; EVs are 0-255.");
            }
        }

        return member.SetData("ev", stored.Select(ev => (byte)ev).ToArray(), alignment: 1);
    }

    /// <summary>
    /// Adds AI options to the trainer's <c>aiFlags</c>, keeping the ones the row has (a patched base trainer's, or what
    /// <see cref="IRowWriter.CopyFrom"/> copied). All 64 bits can be set.
    /// </summary>
    public static IRowWriter WithAiFlags(this IRowWriter trainer, AiFlag flags) =>
        trainer.SetUnsigned("aiFlags", trainer.GetUnsigned("aiFlags") | (ulong)flags);

    /// <summary>
    /// Gives the trainer an ace (<see cref="AiFlag.AcePokemon"/>): the game's switching holds the last party member back until it
    /// is the last one left, so put the ace last. A pool trainer also tags it (<see cref="PoolTag.Ace"/>).
    /// </summary>
    public static IRowWriter WithAce(this IRowWriter trainer) => trainer.WithAiFlags(AiFlag.AcePokemon);

    /// <summary>A party member's pool roles (<c>tags</c>).</summary>
    public static IRowWriter Tags(this IRowWriter member, PoolTag tags) => member.Set("tags", (long)tags);

    /// <summary>
    /// Makes the trainer pick its party from a pool: <paramref name="pool"/> becomes the party data, and the game sends
    /// <paramref name="sendOut"/> of them into battle, chosen by the ruleset, pick and prune rules (<c>DoTrainerPartyPool</c>).
    /// Writing the list sets <c>partySize</c> to the pool's length, so it is set to <paramref name="sendOut"/> after it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The trainer would send out none, or more than the pool holds.</exception>
    public static IRowWriter PartyPool(this IRowWriter trainer, int sendOut, IReadOnlyList<Action<IRowWriter>> pool,
        PoolRuleset ruleset = PoolRuleset.Basic, PoolPick pick = PoolPick.Default, PoolPrune prune = PoolPrune.None)
    {
        ArgumentNullException.ThrowIfNull(pool);
        if (sendOut < 1 || sendOut > pool.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sendOut), sendOut, $"A pool of {pool.Count} sends out 1 to {pool.Count}.");
        }

        return trainer.SetList("party", pool)
            .Set("poolSize", pool.Count)
            .Set("partySize", sendOut)
            .Set("poolRuleIndex", (long)ruleset)
            .Set("poolPickIndex", (long)pick)
            .Set("poolPruneIndex", (long)prune);
    }
}
