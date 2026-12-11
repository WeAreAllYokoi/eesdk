using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>
/// The game's trainer battle snippets (data/scripts/trainer_battle.inc, <c>EventSnippet_*</c>): the steps a <c>trainerbattle</c>
/// runs, which the game's builders choose and a <see cref="GameTrainerScripts"/> composer may change.
/// </summary>
public enum TrainerSnippet
{
    /// <summary><c>EventSnippet_Lock</c>: <c>lock</c>.</summary>
    Lock,

    /// <summary><c>EventSnippet_FacePlayer</c>: the trainer faces the player.</summary>
    FacePlayer,

    /// <summary><c>EventSnippet_StartTrainerApproach</c>: selects the approaching trainer and locks for it.</summary>
    StartTrainerApproach,

    /// <summary><c>EventSnippet_TrainerApproach</c>: the trainer walks up to the player.</summary>
    TrainerApproach,

    /// <summary><c>EventSnippet_RevealTrainer</c>: a hidden trainer reveals itself.</summary>
    RevealTrainer,

    /// <summary><c>EventSnippet_PlayTrainerEncounterMusic</c>: the trainer row's encounter music.</summary>
    PlayEncounterMusic,

    /// <summary><c>EventSnippet_SetTrainerFacingDirection</c>.</summary>
    SetFacingDirection,

    /// <summary><c>EventSnippet_ShowTrainerIntroMsg</c>: the intro text, until a button is pressed.</summary>
    ShowIntroMessage,

    /// <summary><c>EventSnippet_PrepareSecondTrainerApproach</c>.</summary>
    PrepareSecondTrainerApproach,

    /// <summary><c>EventSnippet_GotoPostBattleScript</c>: the script after the battle (or the defeated trainer's script).</summary>
    GotoPostBattleScript,

    /// <summary><c>EventSnippet_DoTrainerBattle</c>: the battle.</summary>
    DoTrainerBattle,

    /// <summary><c>EventSnippet_DoRematchTrainerBattle</c>: the rematch battle.</summary>
    DoRematchTrainerBattle,

    /// <summary><c>EventSnippet_EndTrainerBattle</c>: the trainer's beaten script, <c>releaseall</c>, <c>end</c>.</summary>
    EndTrainerBattle,

    /// <summary><c>EventSnippet_NotEnoughMonsForDoubleBattle</c>: the cannot-battle text, then <c>end</c>.</summary>
    NotEnoughMonsForDoubleBattle,

    /// <summary><c>EventSnippet_ADMG_RefusedTrainerBattle</c>: <c>releaseall</c>, <c>end</c>; what a refused battle runs.</summary>
    Refused,
}

/// <summary>The game script labels of <see cref="TrainerSnippet"/>.</summary>
public static class TrainerSnippets
{
    /// <summary>The label of a snippet (<c>EventSnippet_...</c>).</summary>
    public static string Label(TrainerSnippet snippet) => snippet switch
    {
        TrainerSnippet.Lock => "EventSnippet_Lock",
        TrainerSnippet.FacePlayer => "EventSnippet_FacePlayer",
        TrainerSnippet.StartTrainerApproach => "EventSnippet_StartTrainerApproach",
        TrainerSnippet.TrainerApproach => "EventSnippet_TrainerApproach",
        TrainerSnippet.RevealTrainer => "EventSnippet_RevealTrainer",
        TrainerSnippet.PlayEncounterMusic => "EventSnippet_PlayTrainerEncounterMusic",
        TrainerSnippet.SetFacingDirection => "EventSnippet_SetTrainerFacingDirection",
        TrainerSnippet.ShowIntroMessage => "EventSnippet_ShowTrainerIntroMsg",
        TrainerSnippet.PrepareSecondTrainerApproach => "EventSnippet_PrepareSecondTrainerApproach",
        TrainerSnippet.GotoPostBattleScript => "EventSnippet_GotoPostBattleScript",
        TrainerSnippet.DoTrainerBattle => "EventSnippet_DoTrainerBattle",
        TrainerSnippet.DoRematchTrainerBattle => "EventSnippet_DoRematchTrainerBattle",
        TrainerSnippet.EndTrainerBattle => "EventSnippet_EndTrainerBattle",
        TrainerSnippet.NotEnoughMonsForDoubleBattle => "EventSnippet_NotEnoughMonsForDoubleBattle",
        TrainerSnippet.Refused => "EventSnippet_ADMG_RefusedTrainerBattle",
        _ => throw new ArgumentOutOfRangeException(nameof(snippet), snippet, "Not a trainer battle snippet."),
    };
}

/// <summary>
/// What a <c>trainerbattle</c> command carries (<c>struct _TrainerBattleParameter</c>), written by
/// <see cref="ScriptBuilder.TrainerBattle"/>. Texts are placed after the script's code; scripts are keys (<c>name</c> or
/// <c>mod-id:name</c>); trainers are base (<c>TRAINER_...</c>) or added ones. Upstream's tutorial is
/// docs/tutorials/how_to_dynamic_trainer_script.md.
/// </summary>
/// <param name="TrainerA">The trainer fought (<c>opponentA</c>).</param>
public sealed record TrainerBattle(ContentRef TrainerA)
{
    /// <summary>The map object of trainer A (<c>objEventLocalIdA</c>), <c>LOCALID_NONE</c> (0) for the object talked to.</summary>
    public int LocalIdA { get; init; }

    /// <summary>Trainer A's intro text; null shows no intro (no <c>ShowIntroMessage</c> step).</summary>
    public string? IntroTextA { get; init; }

    /// <summary>Trainer A's text when beaten, shown in battle.</summary>
    public string? DefeatTextA { get; init; }

    /// <summary>A script run after winning (<c>battleScriptRetAddrA</c>), instead of the trainer object's own script.</summary>
    public string? AfterWinScriptA { get; init; }

    /// <summary>A second trainer: the player battles both at once (two Pokémon a side), as <c>trainerbattle_two_trainers</c>.</summary>
    public ContentRef? TrainerB { get; init; }

    /// <summary>The map object of trainer B.</summary>
    public int LocalIdB { get; init; }

    /// <summary>Trainer B's intro text (shown when B approaches the player).</summary>
    public string? IntroTextB { get; init; }

    /// <summary>Trainer B's text when beaten.</summary>
    public string? DefeatTextB { get; init; }

    /// <summary>A script run after winning, for trainer B.</summary>
    public string? AfterWinScriptB { get; init; }

    /// <summary>The trainer's text when the player loses (<c>victoryText</c>; early rival battles).</summary>
    public string? VictoryText { get; init; }

    /// <summary>The text when the player has too few Pokémon for a <see cref="Double"/> battle.</summary>
    public string? CannotBattleText { get; init; }

    /// <summary><c>isDoubleBattle</c>: the player needs two usable Pokémon (else <see cref="CannotBattleText"/>). The battle's format comes from the trainer row.</summary>
    public bool Double { get; init; }

    /// <summary><c>playMusicA</c>: trainer A's encounter music plays before the intro.</summary>
    public bool PlayMusicA { get; init; } = true;

    /// <summary><c>playMusicB</c>.</summary>
    public bool PlayMusicB { get; init; }

    /// <summary><c>isRematch</c>: a rematch (the team the rematch table picks), only when the trainer is ready for one.</summary>
    public bool Rematch { get; init; }

    /// <summary><c>continueScript</c>: after a won battle the script goes on with the commands written after the trainerbattle.</summary>
    public bool ContinueScript { get; init; }

    /// <summary><c>facePlayer</c>: the trainer turns to the player.</summary>
    public bool FacePlayer { get; init; } = true;

    /// <summary><c>skipFlagCheck</c>: battle even when the trainer was already beaten.</summary>
    public bool SkipDefeatedCheck { get; init; }
}
