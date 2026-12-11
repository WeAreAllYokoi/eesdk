
namespace EmeraldExpansion.Sdk;

/// <summary>
/// An outbreak: on land encounters of one map, the species at a level with these moves, at this percent chance, for so many days.
/// IDs are the running build's full-width species, move and map IDs (added content included). Moves may hold MOVE_NONE.
/// </summary>
public sealed record OutbreakDefinition(uint Species, IReadOnlyList<uint> Moves, int Level, int Probability, int Days, uint Location);

/// <summary>The outbreak running now, full-width (getmassoutbreakdata packs its map into 16 bits).</summary>
public sealed record ActiveOutbreak(uint Species, IReadOnlyList<uint> Moves, int Level, int Probability, int DaysLeft, uint Location);

/// <summary>The answer to starting or validating an outbreak: started, or the first check that failed.</summary>
public enum OutbreakStartStatus
{
    /// <summary>The outbreak started. From <see cref="GameOutbreaks.Validate"/>, it means the definition is valid.</summary>
    Started,

    /// <summary>An outbreak is already running and replacing it wasn't asked for.</summary>
    AlreadyActive,

    /// <summary>The species is none, an egg, outside this build's species, or not enabled in it.</summary>
    InvalidSpecies,

    /// <summary>The level is outside 1 to <c>MAX_LEVEL</c>.</summary>
    InvalidLevel,

    /// <summary>A move isn't a regular move of this build, or more moves were given than a Pokémon has slots.</summary>
    InvalidMove,

    /// <summary>The chance is outside 0 to 100 percent.</summary>
    InvalidProbability,

    /// <summary>The number of days is outside 1 to 65535, the range the save's day count can hold.</summary>
    InvalidDuration,

    /// <summary>The map can't be loaded in this build.</summary>
    InvalidMap,

    /// <summary>The index isn't a row of the game's outbreak table.</summary>
    InvalidIndex,

    /// <summary>The game hasn't set up its save blocks yet, so nothing can be started. <see cref="GameOutbreaks.Validate"/> never reports it.</summary>
    Unavailable
}

/// <summary>
/// Mass outbreaks for mods: define one and start it, or start a row of the game's table, through the game's one checked
/// transaction (the one behind <c>setdynamicoutbreak</c>), read the active outbreak and end it. Nothing is written unless every value
/// is valid. The game runs the outbreak itself: land encounters on its map, the daily countdown, its end when the days run out.
/// Scripts can do the same with the ScriptBuilder's outbreak commands.
/// </summary>
public sealed class GameOutbreaks
{
    private static readonly string[] Statuses = ["ADMG_OUTBREAK_STARTED", "ADMG_OUTBREAK_ALREADY_ACTIVE", "ADMG_OUTBREAK_INVALID_SPECIES", "ADMG_OUTBREAK_INVALID_LEVEL",
        "ADMG_OUTBREAK_INVALID_MOVE", "ADMG_OUTBREAK_INVALID_PROBABILITY", "ADMG_OUTBREAK_INVALID_DURATION", "ADMG_OUTBREAK_INVALID_MAP", "ADMG_OUTBREAK_INVALID_INDEX",
        "ADMG_OUTBREAK_UNAVAILABLE"];
    /// <summary>
    /// The native functions, fields and constants the outbreak API uses. They are checked the first time
    /// <see cref="ExpansionGame.Outbreaks"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_ValidateOutbreak(ptr)->u32", "ADMG_StartOutbreak(ptr,u32)->u32", "ADMG_StartStaticOutbreak(u32,u32)->u32", "ADMG_ReadActiveOutbreak(ptr)->u32",
            "ADMG_EndOutbreak()->u32"],
        fields: ["ADMG_OutbreakRequest.species:u32", "ADMG_OutbreakRequest.moves:u32[]", "ADMG_OutbreakRequest.level:u32", "ADMG_OutbreakRequest.probability:u32",
            "ADMG_OutbreakRequest.daysLeft:u32", "ADMG_OutbreakRequest.location:u32"],
        constants: ["MAX_LEVEL", "OUTBREAK_COUNT", .. Statuses]);

    private readonly ExpansionGame _game;

    internal GameOutbreaks(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "mass outbreaks");
    }

    /// <summary>The game's own outbreak rows (setstaticoutbreak's choices).</summary>
    public int StaticCount => (int)Named("OUTBREAK_COUNT");

    /// <summary>A row of the game's table, copied (null for an unknown index).</summary>
    public StaticOutbreak? Static(GuestContext context, uint index) => _game.FeatureRecords.StaticOutbreak(context, index);

    /// <summary>What the game would answer for this definition, without starting anything (Started means it is valid).</summary>
    public OutbreakStartStatus Validate(GuestContext context, OutbreakDefinition definition)
    {
        var shape = Check(definition);
        return shape ?? Status(_game.Functions.Call(context, "ADMG_ValidateOutbreak", Write(context, definition)).Value);
    }

    /// <summary>Starts an outbreak. With an outbreak running it is refused unless <paramref name="replace"/>.</summary>
    public OutbreakStartStatus Start(GuestContext context, OutbreakDefinition definition, bool replace = false)
    {
        var shape = Check(definition);
        return shape ?? Status(_game.Functions.Call(context, "ADMG_StartOutbreak", Write(context, definition), replace ? 1u : 0).Value);
    }

    /// <summary>Starts a row of the game's table through the same transaction.</summary>
    public OutbreakStartStatus StartStatic(GuestContext context, uint index, bool replace = false) =>
        Status(_game.Functions.Call(context, "ADMG_StartStaticOutbreak", index, replace ? 1u : 0).Value);

    /// <summary>The outbreak running now, or null.</summary>
    public ActiveOutbreak? Query(GuestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var layout = _game.Layout.Descriptor.Struct("ADMG_OutbreakRequest");
        uint pointer = context.Reserve(layout.Size);
        if (_game.Functions.Call(context, "ADMG_ReadActiveOutbreak", pointer).Value == 0) return null;
        uint Read(string field) => layout.Access(field).ReadUInt(pointer);
        var moves = layout.Access("moves");
        return new ActiveOutbreak(Read("species"), Array.AsReadOnly(Enumerable.Range(0, MoveSlots).Select(i => moves.ReadElement(pointer, i)).ToArray()),
            (int)Read("level"), (int)Read("probability"), (int)Read("daysLeft"), Read("location"));
    }

    /// <summary>Ends the running outbreak whole (as its expiry does). Returns false without a save.</summary>
    public bool End(GuestContext context) => _game.Functions.Call(context, "ADMG_EndOutbreak").Value != 0;

    private int MoveSlots => _game.Layout.Descriptor.Struct("ADMG_OutbreakRequest")["moves"].Dimensions.Aggregate(1, (a, b) => checked(a * b));

    // The shape C# can see without the game: the native check covers species, moves and maps the build defines
    private OutbreakStartStatus? Check(OutbreakDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Moves);
        if (definition.Moves.Count > MoveSlots) return OutbreakStartStatus.InvalidMove;
        if (definition.Level < 1 || definition.Level > Named("MAX_LEVEL")) return OutbreakStartStatus.InvalidLevel;
        if (definition.Probability is < 0 or > 100) return OutbreakStartStatus.InvalidProbability;
        if (definition.Days is < 1 or > 0xFFFF) return OutbreakStartStatus.InvalidDuration;
        return null;
    }

    private uint Write(GuestContext context, OutbreakDefinition definition)
    {
        var layout = _game.Layout.Descriptor.Struct("ADMG_OutbreakRequest");
        var bytes = new byte[layout.Size];
        RecordWords.Set(layout, bytes, "species", definition.Species);
        for (int i = 0; i < MoveSlots; i++) RecordWords.Set(layout, bytes, "moves", i < definition.Moves.Count ? definition.Moves[i] : 0, i);
        RecordWords.Set(layout, bytes, "level", (uint)definition.Level);
        RecordWords.Set(layout, bytes, "probability", (uint)definition.Probability);
        RecordWords.Set(layout, bytes, "daysLeft", (uint)definition.Days);
        RecordWords.Set(layout, bytes, "location", definition.Location);
        uint pointer = context.Reserve(bytes.Length);
        for (int i = 0; i < bytes.Length; i++) Guest.Memory.Write8(pointer + (uint)i, bytes[i]);
        return pointer;
    }

    private OutbreakStartStatus Status(uint value)
    {
        for (int i = 0; i < Statuses.Length; i++)
            if (Named(Statuses[i]) == value) return (OutbreakStartStatus)i;
        throw new InvalidDataException($"Unknown outbreak status {value}.");
    }

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no outbreak identity {name}.");
}

public sealed partial class ExpansionGame
{
    private GameOutbreaks? _outbreaks;
    /// <summary>Mass outbreaks (<see cref="GameOutbreaks"/>).</summary>
    public GameOutbreaks Outbreaks => CreateOnce(ref _outbreaks, () => new GameOutbreaks(this));
}
