using ADMG101.Gen3Field;
using ADMG101.ModApi.Presentation;

namespace EmeraldExpansion.Sdk.Presentation;

/// <summary>
/// Emerald Expansion's scene source (<see cref="ADMG101.ModApi.Presentation.IScenePresentationSource"/>): the Gen III one
/// (<see cref="Gen3ScenePresentation"/>) over the game's <see cref="ExpansionGame.Presentation"/> readers, under the game's key.
/// </summary>
public sealed class EmeraldScenePresentation : Gen3ScenePresentation
{
    /// <summary>The game's key.</summary>
    public static readonly ModKey GameKey = ModKey.Parse("game:emerald-expansion");

    internal EmeraldScenePresentation(ExpansionGame game)
        : base(game.FieldGame, game.Presentation)
    {
    }
}
