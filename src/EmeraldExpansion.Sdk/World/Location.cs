using System.Globalization;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// Where the player is: the map the game has loaded (<c>gSaveBlock1Ptr-&gt;location</c>) and the position the camera follows on
/// it (<c>gSaveBlock1Ptr-&gt;pos</c>), in map coordinates. Object events add <c>MAP_OFFSET</c> to the same coordinates.
/// </summary>
/// <param name="Map">The map's group and number.</param>
/// <param name="MapName">The build's name for the map, like <c>MAP_ROUTE101</c>, or null if the source names none.</param>
/// <param name="X">The x coordinate on the map.</param>
/// <param name="Y">The y coordinate on the map.</param>
public sealed record PlayerLocation(MapId Map, string? MapName, int X, int Y)
{
    internal static PlayerLocation Read(ExpansionGame game)
    {
        var save = new SaveBlock1View(game.SaveBlocks.RequireSaveBlock1("The player's location"));
        var location = save.Location;
        var map = new MapField(game.Layout, "WarpData").Read(location.Address);
        var pos = save.Pos;
        return new PlayerLocation(map, game.Ids.Maps.NameOf(map), pos.X, pos.Y);
    }

    /// <inheritdoc/>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{MapName ?? Map.ToString()} ({X}, {Y})");
}

/// <summary>
/// The game's main state, <c>gMain</c>: which callbacks run each frame and whether a battle is on. Every property reads the game
/// now. Every member of the C struct is on <see cref="View"/>.
/// </summary>
public sealed class GameMain
{
    private readonly IGameSymbols _symbols;

    internal GameMain(IGameSymbols symbols)
    {
        _symbols = symbols;
        Address = symbols.Address("gMain");
    }

    /// <summary>Where <c>gMain</c> is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct Main</c>.</summary>
    public MainView View => new(Address);

    /// <summary><c>callback1</c>, run first each frame: a guest address with the Thumb bit, or 0.</summary>
    public uint Callback1 => View.Callback1;

    /// <summary><c>callback2</c>, the frame's main callback (<c>CB2_Overworld</c> in the field): a guest address with the Thumb bit, or 0.</summary>
    public uint Callback2 => View.Callback2;

    /// <summary>The name of the function <see cref="Callback1"/> points at, or null for none or one the build does not name.</summary>
    public string? Callback1Name => Callback1 is 0 ? null : _symbols.Function(Callback1);

    /// <summary>The name of the function <see cref="Callback2"/> points at, or null for none or one the build does not name.</summary>
    public string? Callback2Name => Callback2 is 0 ? null : _symbols.Function(Callback2);

    /// <summary>
    /// <c>gMain.inBattle</c>: set from the moment <c>CB2_InitBattleInternal</c> sets up a battle until the game clears it when
    /// the battle ends.
    /// </summary>
    public bool InBattle => View.InBattle != 0;

    /// <inheritdoc/>
    public override string ToString() => $"gMain: callback2 {Callback2Name ?? $"0x{Callback2:X8}"}{(InBattle ? ", in battle" : "")}";
}
