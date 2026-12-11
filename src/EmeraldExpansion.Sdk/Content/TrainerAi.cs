using EmeraldExpansion.Sdk.Behaviours;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Content;

/// <summary>Trainer AI choices made in C#, on top of the AI options a trainer row carries (<see cref="AiFlag"/>).</summary>
public static class TrainerAi
{
    /// <summary>
    /// Decides which party member is a trainer's ace: wraps <c>IsAceMon(battler, monId)</c>, which the game's switching asks before
    /// sending a Pokémon out. <paramref name="isAce"/> gets the battler and party slot; true or false is the answer, null leaves it
    /// to the game (the last slot, with <see cref="AiFlag.AcePokemon"/>). Call sites where the compiler inlined <c>IsAceMon</c> are
    /// not reached.
    /// </summary>
    public static void AceSlot(ExpansionGame game, Func<GuestContext, int, int, bool?> isAce)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(isAce);
        game.Functions.Wrap("IsAceMon", (ctx, next) =>
        {
            int battler = (int)ctx.Argument(0), slot = (int)ctx.Argument(1);
            if (isAce(ctx, battler, slot) is { } answer)
            {
                ctx.Result = answer ? 1u : 0u;
                return;
            }

            next();
        });
    }

    /// <summary>
    /// Gives <paramref name="trainer"/> a battle-specific move scorer: sets <see cref="AiFlag.DynamicFunc"/> in its row, so its battles
    /// run <c>AI_DynamicFunc(battlerAtk, battlerDef, move, score)</c> on every move's score, and wraps that function:
    /// <paramref name="scorer"/> gets the move and the score so far and returns the new score. The wrap isn't tied to the trainer: it
    /// runs for every AI battler the game gives the flag, which includes every AI battler while a script's <c>setdynamicaifunc</c> or
    /// <see cref="GameBattleAi.UseScorer"/> has a dynamic function set. Declare it while your mod loads, as content.
    /// </summary>
    public static void UseDynamicScorer(ExpansionGame game, ContentRef trainer, Func<AiScoreQuery, int, int> scorer)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scorer);
        game.Content.Patch(ExpansionContent.Trainers, trainer, row => row.WithAiFlags(AiFlag.DynamicFunc));
        game.Functions.Wrap("AI_DynamicFunc", (ctx, next) =>
        {
            // The arguments are read before the game's body runs, which may reuse r0-r3; the move index is not an argument
            var query = new AiScoreQuery((int)ctx.Argument(0), (int)ctx.Argument(1), ctx.Argument(2), -1);
            next();
            int score = unchecked((int)ctx.Result);
            try
            {
                ctx.Result = unchecked((uint)scorer(query, score));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                ctx.Result = unchecked((uint)score);   // as a claimed behaviour's: a scorer that throws leaves the score unchanged
            }
        });
    }
}

/// <summary>
/// AI behaviours of a mod's own (upstream's docs/tutorials/ai_logic.md: a new <c>AI_FLAG_*</c> bit with a scoring function in
/// <c>sBattleAiFuncTable</c>). The bits no upstream behaviour uses, 38-59 (<c>ADMG_AI_FLAG_MOD_FIRST</c>..<c>LAST</c>), each run
/// <c>ADMG_ModAiFlagScore</c> in flag order, for every move the AI considers, after the game's own move filters (PP,
/// score, <c>ShouldConsiderMoveForBattler</c>).
/// </summary>
public static class AiBehaviours
{
    private static readonly Lock s_sync = new();
    private static readonly Dictionary<string, int> s_bits = new(StringComparer.Ordinal);

    /// <summary>
    /// Claims an AI flag for <paramref name="key"/> (<c>mod-id:name</c>; the same key gets the same flag in this session) and makes
    /// <paramref name="score"/> its behaviour: it gets the query (its <see cref="AiScoreQuery.MoveIndex"/> is -1) and the score so far
    /// and returns the new score. Give trainers the flag with <see cref="TrainerRows.WithAiFlags"/>; trainers without it never run it.
    /// A behaviour that throws leaves the score unchanged. Declare it while your mod loads.
    /// </summary>
    /// <exception cref="InvalidOperationException">All 23 flags are claimed.</exception>
    /// <exception cref="NotSupportedException">The build has no mod AI flags.</exception>
    public static AiFlag Claim(ExpansionGame game, string key, Func<AiScoreQuery, int, int> score)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(score);
        var descriptor = game.Layout.Descriptor;
        if (!descriptor.TryGetNamedValue("ADMG_AI_FLAG_MOD_FIRST", out long first) || !descriptor.TryGetNamedValue("ADMG_AI_FLAG_MOD_LAST", out long last)
            || !game.Functions.Exists("ADMG_ModAiFlagScore"))
            throw new NotSupportedException($"{game.Identity.GameId} has no mod AI flags.");
        int bit;
        lock (s_sync)
        {
            if (!s_bits.TryGetValue(key, out bit))
            {
                bit = (int)first + s_bits.Count;
                if (bit > last) throw new InvalidOperationException($"All {last - first + 1} mod AI flags are claimed; {key} gets none.");
                s_bits[key] = bit;
            }
        }

        uint thinking = game.Symbols.Address("gAiThinkingStruct");
        var logicId = game.Layout.Access("AiThinkingStruct", "aiLogicId");
        game.Functions.Wrap("ADMG_ModAiFlagScore", (ctx, next) =>
        {
            var query = new AiScoreQuery((int)ctx.Argument(0), (int)ctx.Argument(1), ctx.Argument(2), -1);
            int input = unchecked((int)ctx.Argument(3));
            if (logicId.ReadUInt(Guest.Memory.Read32(thinking)) != (uint)bit)
            {
                next();
                return;
            }

            try
            {
                ctx.Result = unchecked((uint)score(query, input));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                ctx.Result = unchecked((uint)input);
            }
        });
        return (AiFlag)(1UL << bit);
    }

    /// <summary>The flag claimed for <paramref name="key"/>, or null.</summary>
    public static AiFlag? FlagOf(string key)
    {
        lock (s_sync) return s_bits.TryGetValue(key, out int bit) ? (AiFlag)(1UL << bit) : null;
    }
}

/// <summary>Trainer party pools (<see cref="TrainerRows.PartyPool"/>) picked in a way a mod controls.</summary>
public static class TrainerPools
{
    /// <summary>
    /// Makes pool picks repeatable: wraps <c>DoTrainerPartyPool</c> so it runs with the game's generator seeded with
    /// <paramref name="seedFor"/>'s seed (the same seed picks the same party), then restores the game's own generator, so the rest
    /// of the game's random numbers are as they would have been. Restrictions on what is picked come from the trainer's ruleset
    /// (<see cref="PoolRuleset"/>) or from writing a pool that already meets them.
    /// </summary>
    public static void UseSeed(ExpansionGame game, Func<GuestContext, uint> seedFor)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(seedFor);
        game.Functions.Wrap("DoTrainerPartyPool", (ctx, next) => GameRandom.Seeded(game, ctx, seedFor(ctx), next));
    }
}
