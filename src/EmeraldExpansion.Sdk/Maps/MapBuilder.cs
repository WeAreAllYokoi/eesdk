using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Maps;

/// <summary>Which side of a map a connection is on (<c>CONNECTION_</c>), or the map below or above it for Dive.</summary>
public enum ConnectionDirection
{
    /// <summary><c>CONNECTION_SOUTH</c>: the map below this one on the screen.</summary>
    South,

    /// <summary><c>CONNECTION_NORTH</c>.</summary>
    North,

    /// <summary><c>CONNECTION_WEST</c>.</summary>
    West,

    /// <summary><c>CONNECTION_EAST</c>.</summary>
    East,

    /// <summary><c>CONNECTION_DIVE</c>: the underwater map Dive goes down to.</summary>
    Dive,

    /// <summary><c>CONNECTION_EMERGE</c>: the map Dive comes back up to.</summary>
    Emerge,
}

/// <summary>When a map script runs (<c>MAP_SCRIPT_</c>).</summary>
public enum MapScriptType
{
    /// <summary><c>MAP_SCRIPT_ON_LOAD</c>: as the map's layout is loaded, before it is drawn (metatile changes).</summary>
    OnLoad,

    /// <summary><c>MAP_SCRIPT_ON_TRANSITION</c>: on entering the map, before the screen fades in (flags, vars, weather).</summary>
    OnTransition,

    /// <summary><c>MAP_SCRIPT_ON_RESUME</c>: whenever the field resumes on the map (after a menu, a battle or a warp).</summary>
    OnResume,

    /// <summary><c>MAP_SCRIPT_ON_DIVE_WARP</c>: when Dive arrives on the map.</summary>
    OnDiveWarp,

    /// <summary><c>MAP_SCRIPT_ON_RETURN_TO_FIELD</c>: on returning to the field from a menu or a battle.</summary>
    OnReturnToField,

    /// <summary><c>MAP_SCRIPT_ON_FRAME_TABLE</c>: each frame, the first entry whose var holds its value (cutscenes on entry).</summary>
    OnFrame,

    /// <summary><c>MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE</c>: after a warp into the map, the first entry whose var holds its value (object placement).</summary>
    OnWarpInto,
}

/// <summary>
/// A script a map refers to: <c>mod-id:name</c> for a script a mod defines (<see cref="Scripts.GameScripts.Define"/>), or the
/// label of one of the game's own scripts (<c>Common_EventScript_PlayerHandedOverTheItem</c>).
/// </summary>
/// <param name="Name">The key or label.</param>
public readonly record struct MapScript(string Name)
{
    /// <summary>A key or label, implicitly.</summary>
    public static implicit operator MapScript(string name) => new(name);

    internal bool IsModScript => (Name ?? throw new InvalidOperationException("A map script has no name.")).Contains(':', StringComparison.Ordinal);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>
/// A person or thing on a map (<c>struct ObjectEventTemplate</c>): its local ID, graphics (a base <c>OBJ_EVENT_GFX_</c> name or graphics
/// a mod added), place, movement and the script that runs when the player talks to it.
/// </summary>
public sealed record MapObject
{
    /// <summary>The local ID, 1 to 239, unique on the map; scripts refer to the object by it.</summary>
    public required int LocalId { get; init; }

    /// <summary>The graphics: <c>OBJ_EVENT_GFX_</c> or <c>mod-id:name</c> of graphics a mod added.</summary>
    public required ContentRef Graphics { get; init; }

    /// <summary>The x coordinate on the map.</summary>
    public required int X { get; init; }

    /// <summary>The y coordinate on the map.</summary>
    public required int Y { get; init; }

    /// <summary>The elevation (3 is ground level on most maps).</summary>
    public int Elevation { get; init; } = 3;

    /// <summary>How it moves (<c>MOVEMENT_TYPE_</c>).</summary>
    public string MovementType { get; init; } = "MOVEMENT_TYPE_FACE_DOWN";

    /// <summary>How far it wanders from its place, in tiles (0 to 15).</summary>
    public int RangeX { get; init; }

    /// <summary>How far it wanders from its place, in tiles (0 to 15).</summary>
    public int RangeY { get; init; }

    /// <summary>Whether it is a trainer that sees the player (<c>TRAINER_TYPE_</c>).</summary>
    public string TrainerType { get; init; } = "TRAINER_TYPE_NONE";

    /// <summary>How far a trainer sees, or a berry tree's ID.</summary>
    public int SightOrBerryTree { get; init; }

    /// <summary>What runs when the player talks to it, or null.</summary>
    public MapScript? Script { get; init; }

    /// <summary>A flag that hides it while set (<c>FLAG_</c>), or null for always shown.</summary>
    public string? HideFlag { get; init; }
}

/// <summary>A warp event: stepping onto it (a door, stairs, a cave mouth) warps the player to a warp of another map.</summary>
/// <param name="X">The x coordinate.</param>
/// <param name="Y">The y coordinate.</param>
/// <param name="Destination">The map it leads to: a base map (<c>MAP_</c>) or one a mod added (<c>mod-id:name</c>).</param>
/// <param name="DestinationWarp">The warp of that map the player arrives on (its index in that map's warp list).</param>
/// <param name="Elevation">The elevation, 0 for any.</param>
public sealed record MapWarp(int X, int Y, ContentRef Destination, int DestinationWarp, int Elevation = 0);

/// <summary>A coordinate event: stepping onto it while <paramref name="Var"/> holds <paramref name="Value"/> runs the script.</summary>
public sealed record MapTrigger(int X, int Y, string Var, int Value, MapScript Script, int Elevation = 0);

/// <summary>A background event the player reads by facing it and pressing A (a sign).</summary>
/// <param name="X">The x coordinate.</param>
/// <param name="Y">The y coordinate.</param>
/// <param name="Script">The script that runs when the player reads it.</param>
/// <param name="Elevation">The elevation, 0 for any.</param>
/// <param name="Facing">Which way the player must face (<c>BG_EVENT_PLAYER_FACING_</c>).</param>
public sealed record MapSign(int X, int Y, MapScript Script, int Elevation = 0, string Facing = "BG_EVENT_PLAYER_FACING_ANY");

/// <summary>A connection: the map next to this one on a side, <paramref name="Offset"/> tiles along it, walked and drawn by the game's own code.</summary>
public sealed record MapConnection(ConnectionDirection Direction, int Offset, ContentRef Map);

/// <summary>An entry of an <see cref="MapScriptType.OnFrame"/> or <see cref="MapScriptType.OnWarpInto"/> table.</summary>
public sealed record MapScriptEntry(string Var, int Value, MapScript Script);

/// <summary>
/// One map a mod adds: its header, its layout (size, metatiles, border and tilesets), its events, connections and map scripts.
/// The platform builds the game's own structures from it as the game starts and refuses, naming the map and the reason, a map that
/// breaks one of the loader's or renderer's limits.
/// </summary>
public sealed class MapBuilder
{
    internal MapBuilder(ContentKey key) => Key = key;

    /// <summary>The map's key, <c>mod-id:name</c>.</summary>
    public ContentKey Key { get; }

    internal int Width { get; private set; }
    internal int Height { get; private set; }
    internal ushort[]? BlockData { get; private set; }
    internal int BorderWidth { get; private set; } = 2;
    internal int BorderHeight { get; private set; } = 2;
    internal ushort[]? BorderData { get; private set; }
    internal string? PrimaryTileset { get; private set; }
    internal string? SecondaryTileset { get; private set; }
    internal bool IsFrlg { get; private set; }
    internal ContentRef? SharedLayoutRef { get; private set; }
    internal string MusicName { get; private set; } = "MUS_NONE";
    internal string? NightMusicName { get; private set; }
    internal string WeatherName { get; private set; } = "WEATHER_SUNNY";
    internal string MapTypeName { get; private set; } = "MAP_TYPE_TOWN";
    internal string BattleSceneName { get; private set; } = "MAP_BATTLE_SCENE_NORMAL";
    internal ContentRef? SectionRef { get; private set; }
    internal int FloorNumber { get; private set; }
    internal bool AllowCycling { get; private set; } = true;
    internal bool AllowEscaping { get; private set; }
    internal bool AllowRunning { get; private set; } = true;
    internal bool ShowMapName { get; private set; } = true;
    internal bool IsCave { get; private set; }
    internal List<MapObject> Objects { get; } = [];
    internal List<MapWarp> Warps { get; } = [];
    internal List<MapTrigger> Triggers { get; } = [];
    internal List<MapSign> Signs { get; } = [];
    internal List<MapConnection> Connections { get; } = [];
    internal Dictionary<MapScriptType, MapScript> Scripts { get; } = [];
    internal Dictionary<MapScriptType, List<MapScriptEntry>> Tables { get; } = [];
    internal (int X, int Y)? Arrival { get; private set; }

    /// <summary>The map's size in metatiles. Every block starts as metatile 0, passable, at elevation 3.</summary>
    public MapBuilder Size(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), $"{Key}: a map is at least 1 x 1 metatiles.");
        (Width, Height) = (width, height);
        BlockData = new ushort[checked(width * height)];
        Array.Fill(BlockData, Block(0, 0, 3));
        return this;
    }

    /// <summary>
    /// The tilesets the layout draws with: each the symbol of a base tileset (<c>gTileset_General</c>) or <c>mod-id:name</c> of a
    /// tileset a mod adds (<see cref="GameMaps.AddTileset"/>). <paramref name="frlg"/> marks the FRLG split (640 primary tiles and
    /// metatiles, 7 palettes) that FRLG's own tilesets use.
    /// </summary>
    public MapBuilder Tilesets(string primary, string secondary, bool frlg = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(primary);
        ArgumentException.ThrowIfNullOrWhiteSpace(secondary);
        (PrimaryTileset, SecondaryTileset, IsFrlg) = (primary, secondary, frlg);
        return this;
    }

    /// <summary>
    /// Uses another layout instead of one of its own: a base layout (<c>LAYOUT_LITTLEROOT_TOWN</c>) or the layout of a map a mod adds
    /// (<c>mod-id:name</c> of that map). Its size, blocks, border and tilesets come with it.
    /// </summary>
    public MapBuilder SharedLayout(ContentRef layout)
    {
        SharedLayoutRef = layout;
        return this;
    }

    /// <summary>Every block, row by row: the game's map grid values (metatile ID in bits 0-9, collision 10-11, elevation 12-15).</summary>
    public MapBuilder Blocks(IReadOnlyList<ushort> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        if (BlockData is null) throw new InvalidOperationException($"{Key}: give the map's Size before its blocks.");
        if (blocks.Count != BlockData.Length) throw new ArgumentException($"{Key}: {Width} x {Height} metatiles is {BlockData.Length} blocks, not {blocks.Count}.", nameof(blocks));
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- copies blocks[i] into BlockData[i]
        for (int i = 0; i < blocks.Count; i++) BlockData[i] = blocks[i];
        return this;
    }

    /// <summary>Sets every block to one metatile.</summary>
    public MapBuilder Fill(int metatile, int collision = 0, int elevation = 3)
    {
        if (BlockData is null) throw new InvalidOperationException($"{Key}: give the map's Size before its blocks.");
        Array.Fill(BlockData, Block(metatile, collision, elevation));
        return this;
    }

    /// <summary>Sets one block: a metatile, its collision (0 passable, 1 impassable) and its elevation.</summary>
    public MapBuilder SetBlock(int x, int y, int metatile, int collision = 0, int elevation = 3)
    {
        if (BlockData is null) throw new InvalidOperationException($"{Key}: give the map's Size before its blocks.");
        if (x < 0 || y < 0 || x >= Width || y >= Height) throw new ArgumentOutOfRangeException(nameof(x), $"{Key}: ({x}, {y}) is outside the {Width} x {Height} map.");
        BlockData[y * Width + x] = Block(metatile, collision, elevation);
        return this;
    }

    /// <summary>The border drawn beyond the map's edges where no connection is: <paramref name="width"/> x <paramref name="height"/> blocks, row by row (2 x 2 for Hoenn maps).</summary>
    public MapBuilder Border(int width, int height, params ushort[] blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        if (width <= 0 || height <= 0 || width > 255 || height > 255) throw new ArgumentOutOfRangeException(nameof(width), $"{Key}: a border is 1 to 255 blocks a side.");
        if (blocks.Length != width * height) throw new ArgumentException($"{Key}: a {width} x {height} border is {width * height} blocks, not {blocks.Length}.", nameof(blocks));
        (BorderWidth, BorderHeight, BorderData) = (width, height, blocks);
        return this;
    }

    /// <summary>A block value: metatile ID, collision and elevation in the game's map grid layout.</summary>
    public static ushort Block(int metatile, int collision = 0, int elevation = 3)
    {
        if (metatile is < 0 or > 0x3FF) throw new ArgumentOutOfRangeException(nameof(metatile), metatile, "A metatile ID is 0 to 1023.");
        if (collision is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(collision), collision, "Collision is 0 to 3.");
        if (elevation is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(elevation), elevation, "Elevation is 0 to 15.");
        return (ushort)(metatile | collision << 10 | elevation << 12);
    }

    /// <summary>The map's music (<c>MUS_</c>), and optionally its night-time music.</summary>
    public MapBuilder Music(string song, string? nightSong = null) { MusicName = song; NightMusicName = nightSong; return this; }

    /// <summary>The map's weather (<c>WEATHER_</c>).</summary>
    public MapBuilder Weather(string weather) { WeatherName = weather; return this; }

    /// <summary>The kind of map (<c>MAP_TYPE_</c>): town, city, route, indoor, underground...</summary>
    public MapBuilder Type(string mapType) { MapTypeName = mapType; return this; }

    /// <summary>The battle scene of battles on the map (<c>MAP_BATTLE_SCENE_</c>).</summary>
    public MapBuilder BattleScene(string scene) { BattleSceneName = scene; return this; }

    /// <summary>The region map section the map belongs to: its name in the popup and the summary screen, and where it is on the region map (<c>MAPSEC_</c> or a section a mod adds).</summary>
    public MapBuilder Section(ContentRef section) { SectionRef = section; return this; }

    /// <summary>The floor number elevators and the popup show.</summary>
    public MapBuilder Floor(int floor) { FloorNumber = floor; return this; }

    /// <summary>What the player may do here: ride a bike, use Escape Rope and Dig, run; whether the name pops up on entry; whether it is a cave (Flash).</summary>
    public MapBuilder Flags(bool cycling = true, bool escaping = false, bool running = true, bool showName = true, bool cave = false)
    {
        (AllowCycling, AllowEscaping, AllowRunning, ShowMapName, IsCave) = (cycling, escaping, running, showName, cave);
        return this;
    }

    /// <summary>Adds a person or thing.</summary>
    public MapBuilder Object(MapObject obj) { Objects.Add(obj ?? throw new ArgumentNullException(nameof(obj))); return this; }

    /// <summary>Adds a person with base graphics who says or does what <paramref name="script"/> does when talked to.</summary>
    public MapBuilder Npc(int localId, ContentRef graphics, int x, int y, MapScript? script = null, string movementType = "MOVEMENT_TYPE_FACE_DOWN", int elevation = 3) =>
        Object(new MapObject { LocalId = localId, Graphics = graphics, X = x, Y = y, Script = script, MovementType = movementType, Elevation = elevation });

    /// <summary>Adds a warp event (a door, stairs): stepping onto it leads to <paramref name="destination"/>'s warp <paramref name="destinationWarp"/>.</summary>
    public MapBuilder Warp(int x, int y, ContentRef destination, int destinationWarp, int elevation = 0)
    {
        Warps.Add(new MapWarp(x, y, destination, destinationWarp, elevation));
        return this;
    }

    /// <summary>Adds a coordinate event that runs <paramref name="script"/> when stepped on while <paramref name="var"/> holds <paramref name="value"/>.</summary>
    public MapBuilder Trigger(int x, int y, string var, int value, MapScript script, int elevation = 0)
    {
        Triggers.Add(new MapTrigger(x, y, var, value, script, elevation));
        return this;
    }

    /// <summary>Adds a sign the player reads by facing it.</summary>
    public MapBuilder Sign(int x, int y, MapScript script, int elevation = 0, string facing = "BG_EVENT_PLAYER_FACING_ANY")
    {
        Signs.Add(new MapSign(x, y, script, elevation, facing));
        return this;
    }

    /// <summary>
    /// Connects <paramref name="map"/> on one side, <paramref name="offset"/> tiles along it. The other map must have the mirrored
    /// connection (opposite side, opposite offset): a base map gets it through <see cref="GameMaps.Patch"/>.
    /// </summary>
    public MapBuilder Connect(ConnectionDirection direction, int offset, ContentRef map)
    {
        Connections.Add(new MapConnection(direction, offset, map));
        return this;
    }

    /// <summary>The script of one kind of map script (<see cref="MapScriptType.OnLoad"/>, <see cref="MapScriptType.OnTransition"/>...).</summary>
    public MapBuilder Script(MapScriptType type, MapScript script)
    {
        if (type is MapScriptType.OnFrame or MapScriptType.OnWarpInto)
            throw new ArgumentException($"{type} scripts are tables of var conditions: use {nameof(TableScript)}.", nameof(type));
        Scripts[type] = script;
        return this;
    }

    /// <summary>An entry of the <see cref="MapScriptType.OnFrame"/> or <see cref="MapScriptType.OnWarpInto"/> table: runs while <paramref name="var"/> holds <paramref name="value"/>.</summary>
    public MapBuilder TableScript(MapScriptType type, string var, int value, MapScript script)
    {
        if (type is not (MapScriptType.OnFrame or MapScriptType.OnWarpInto))
            throw new ArgumentException($"{type} is a single script: use {nameof(Script)}.", nameof(type));
        if (!Tables.TryGetValue(type, out var entries)) Tables[type] = entries = [];
        entries.Add(new MapScriptEntry(var, value, script));
        return this;
    }

    /// <summary>Where <see cref="GameMaps.Teleport"/> lands with the default arrival, if not the map's first warp.</summary>
    public MapBuilder DefaultArrival(int x, int y)
    {
        Arrival = (x, y);
        return this;
    }
}

/// <summary>
/// Changes to a base map's events, connections and map scripts. Each change is claimed by the mod that makes it: where two mods
/// change the same warp, object, side or script, the mod higher in the player's list keeps its change, and the clash is reported.
/// </summary>
public sealed class MapPatch
{
    internal MapPatch(ContentRef map) => Map = map;

    /// <summary>The base map the patch changes.</summary>
    public ContentRef Map { get; }

    internal List<MapObject> AddedObjects { get; } = [];
    internal HashSet<int> RemovedObjects { get; } = [];
    internal List<MapWarp> AddedWarps { get; } = [];
    internal Dictionary<int, MapWarp> ReplacedWarps { get; } = [];
    internal List<MapTrigger> AddedTriggers { get; } = [];
    internal List<MapSign> AddedSigns { get; } = [];
    internal Dictionary<ConnectionDirection, MapConnection?> ConnectionChanges { get; } = [];
    internal Dictionary<MapScriptType, MapScript> Scripts { get; } = [];

    /// <summary>Adds a person or thing (its local ID must be free on the map).</summary>
    public MapPatch AddObject(MapObject obj) { AddedObjects.Add(obj ?? throw new ArgumentNullException(nameof(obj))); return this; }

    /// <summary>Removes the person or thing with this local ID.</summary>
    public MapPatch RemoveObject(int localId) { RemovedObjects.Add(localId); return this; }

    /// <summary>Adds a warp event after the map's own (its index is the next one).</summary>
    public MapPatch AddWarp(int x, int y, ContentRef destination, int destinationWarp, int elevation = 0)
    {
        AddedWarps.Add(new MapWarp(x, y, destination, destinationWarp, elevation));
        return this;
    }

    /// <summary>Points the map's warp <paramref name="index"/> somewhere else (a door of a base town leading into an added house).</summary>
    public MapPatch ReplaceWarp(int index, ContentRef destination, int destinationWarp)
    {
        ReplacedWarps[index] = new MapWarp(-1, -1, destination, destinationWarp);
        return this;
    }

    /// <summary>Adds a coordinate event.</summary>
    public MapPatch AddTrigger(int x, int y, string var, int value, MapScript script, int elevation = 0)
    {
        AddedTriggers.Add(new MapTrigger(x, y, var, value, script, elevation));
        return this;
    }

    /// <summary>Adds a sign.</summary>
    public MapPatch AddSign(int x, int y, MapScript script, int elevation = 0, string facing = "BG_EVENT_PLAYER_FACING_ANY")
    {
        AddedSigns.Add(new MapSign(x, y, script, elevation, facing));
        return this;
    }

    /// <summary>Connects <paramref name="map"/> on a side, replacing the map's own connection on that side if it has one.</summary>
    public MapPatch Connect(ConnectionDirection direction, int offset, ContentRef map)
    {
        ConnectionChanges[direction] = new MapConnection(direction, offset, map);
        return this;
    }

    /// <summary>Removes the map's connection on a side.</summary>
    public MapPatch Disconnect(ConnectionDirection direction)
    {
        ConnectionChanges[direction] = null;
        return this;
    }

    /// <summary>
    /// Sets one kind of map script, replacing the map's own (an <see cref="MapScriptType.OnTransition"/> that still needs the map's own
    /// work can <c>call</c> it by its label).
    /// </summary>
    public MapPatch Script(MapScriptType type, MapScript script)
    {
        if (type is MapScriptType.OnFrame or MapScriptType.OnWarpInto)
            throw new ArgumentException($"{type} tables of base maps are not patched; set a single-script type.", nameof(type));
        Scripts[type] = script;
        return this;
    }
}

/// <summary>Where <see cref="GameMaps.Teleport"/> puts the player.</summary>
public abstract record MapArrival
{
    private MapArrival() { }

    /// <summary>At these coordinates of the map.</summary>
    public static MapArrival At(int x, int y) => new Coordinates(x, y);

    /// <summary>On this warp of the map, as a door leading there does.</summary>
    public static MapArrival OnWarp(int warpId) => new WarpEvent(warpId);

    /// <summary>The map's default arrival: its <see cref="MapBuilder.DefaultArrival"/> (for an added map), else its first warp, else its middle.</summary>
    public static MapArrival Default { get; } = new DefaultArrival();

    /// <summary>Coordinates.</summary>
    public sealed record Coordinates(int X, int Y) : MapArrival;

    /// <summary>On the map's warp with this ID.</summary>
    public sealed record WarpEvent(int WarpId) : MapArrival;

    /// <summary>The map's default arrival: its <see cref="MapBuilder.DefaultArrival"/> (for an added map), else its first warp, else its middle.</summary>
    public sealed record DefaultArrival : MapArrival;
}
