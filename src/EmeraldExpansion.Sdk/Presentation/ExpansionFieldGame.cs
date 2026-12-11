using ADMG101.Gen3Field;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Presentation;

/// <summary>
/// The running Expansion build as the Gen III field readers see it: its symbols, its descriptor (which uses the readers' own
/// names), <c>gSaveBlock1Ptr</c> and its <c>MAP_</c> names.
/// </summary>
internal sealed class ExpansionFieldGame : IGen3FieldGame
{
    private readonly ExpansionGame _game;

    public ExpansionFieldGame(ExpansionGame game)
    {
        _game = game;
        MapNames = map => _game.Ids.Maps.NameOf((MapId)map);
    }

    public ModKey Game => EmeraldScenePresentation.GameKey;

    public Gen3Engine Engine => Gen3Engine.Expansion;

    public ADMG101.ModApi.Symbols.IGameSymbols Symbols => _game.Symbols;

    public GameApiDescriptor Descriptor => _game.Layout.Descriptor;

    public Gen3Names Names => Gen3Names.Identity;

    public Gen3SaveBlock1 SaveBlock1 { get; } = Gen3SaveBlock1.Pointer("gSaveBlock1Ptr");

    public Func<Gen3MapId, string?>? MapNames { get; }
}
