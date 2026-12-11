using ADMG101.Gen3Field;
using EmeraldExpansion.Sdk.Presentation;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private ExpansionFieldGame? _fieldGame;
    private FieldPresentation? _presentation;

    // The game as the Gen III field readers (ADMG101.Gen3Field) see it
    internal IGen3FieldGame FieldGame => CreateOnce(ref _fieldGame, () => new ExpansionFieldGame(this));

    /// <summary>Readers of the field for a renderer that draws it itself (<see cref="FieldPresentation"/>).</summary>
    public FieldPresentation Presentation => CreateOnce(ref _presentation, () => World(() => new FieldPresentation(FieldGame)));

    /// <summary>
    /// A new scene source for this game (<see cref="EmeraldScenePresentation"/>). It keeps the world description it last built,
    /// so sample it every frame through one instance.
    /// </summary>
    public EmeraldScenePresentation CreateScenePresentation() => World(() => new EmeraldScenePresentation(this));
}
