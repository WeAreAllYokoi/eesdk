
namespace EmeraldExpansion.Sdk;

/// <summary>An immediate native map-request outcome. No value represents queued or deferred success.</summary>
public enum OverworldEncounterRequestStatus
{
    /// <summary>The native object and its sprite were created, and the result contains its actual slot.</summary>
    Spawned,
    /// <summary>Native cleanup removed the matching manual object.</summary>
    Removed,
    /// <summary>The callback, battle, script or player control state does not permit field work.</summary>
    FieldNotIdle,
    /// <summary>Required native overworld object support is unavailable.</summary>
    Unavailable,
    /// <summary>The live map has no declared object template with this local ID.</summary>
    MissingMapTemplate,
    /// <summary>The declared object is not a valid manual encounter or contains invalid source values.</summary>
    InvalidTemplate,
    /// <summary>The hiding flag of the declared template is currently set.</summary>
    HiddenByFlag,
    /// <summary>An active object already uses this local ID.</summary>
    AlreadyPresent,
    /// <summary>The requested position is unavailable for this encounter.</summary>
    PositionUnavailable,
    /// <summary>No native object slot is free.</summary>
    ObjectCapacity,
    /// <summary>Too few sprite slots are free for the object and spawn effect.</summary>
    SpriteCapacity,
    /// <summary>The native palette capacity check refused this species.</summary>
    PaletteCapacity,
    /// <summary>The native tile capacity check refused this species.</summary>
    TileCapacity,
    /// <summary>Template conversion could not resolve a valid species and level.</summary>
    NoEncounterData,
    /// <summary>The native graphics required for this encounter are unavailable.</summary>
    GraphicsUnavailable,
    /// <summary>Native object setup failed after preflight and newly loaded resources were cleaned up.</summary>
    SpawnFailed,
    /// <summary>The current map differs from the map of the returned handle.</summary>
    WrongMap,
    /// <summary>The expected manual object no longer occupies its slot.</summary>
    NotPresent,
    /// <summary>The local ID or request arguments are reserved or invalid.</summary>
    InvalidRequest,
}

/// <summary>Zero-based local map tile coordinates; these exclude the engine's map-buffer border.</summary>
public readonly record struct OverworldEncounterPosition(int X, int Y);

/// <summary>Spawn the declared manual encounter with this local ID, optionally overriding its position for this instance.</summary>
public sealed record ManualEncounterSpawnRequest(byte LocalId, OverworldEncounterPosition? Position = null);

/// <summary>A live manual encounter returned to its requesting mod. It is a session handle, not a saved record.</summary>
public sealed class ManualOverworldEncounter
{
    internal string Owner { get; }
    /// <summary>The live/composed map in which the object was created.</summary>
    public MapId Map { get; }
    /// <summary>The declared map template's local ID, preserving its flag and script binding.</summary>
    public byte LocalId { get; }
    /// <summary>The current native ObjectEvent slot; map changes or native removal may invalidate it.</summary>
    public uint ObjectEventId { get; }
    /// <summary>The species actually selected by the native template converter.</summary>
    public uint Species { get; }
    /// <summary>The level actually selected by the native template converter.</summary>
    public byte Level { get; }
    internal ManualOverworldEncounter(string owner, MapId map, byte localId, uint objectEventId, uint species, byte level)
    {
        Owner = owner; Map = map; LocalId = localId; ObjectEventId = objectEventId; Species = species; Level = level;
    }
}

/// <summary>The synchronous result; Encounter is present only after the native spawn completed.</summary>
public sealed record ManualEncounterSpawnResult(OverworldEncounterRequestStatus Status, ManualOverworldEncounter? Encounter)
{
    /// <summary>Whether a native manual object was created during this call.</summary>
    public bool Spawned => Status == OverworldEncounterRequestStatus.Spawned && Encounter is not null;
}

public sealed partial class GameOverworldEncounters
{
    private static readonly IReadOnlyDictionary<OverworldEncounterRequestStatus, string> RequestStatuses = new Dictionary<OverworldEncounterRequestStatus, string>
    {
        [OverworldEncounterRequestStatus.Spawned] = "ADMG_OWE_REQUEST_SPAWNED",
        [OverworldEncounterRequestStatus.Removed] = "ADMG_OWE_REQUEST_REMOVED",
        [OverworldEncounterRequestStatus.FieldNotIdle] = "ADMG_OWE_REQUEST_FIELD_NOT_IDLE",
        [OverworldEncounterRequestStatus.Unavailable] = "ADMG_OWE_REQUEST_UNAVAILABLE",
        [OverworldEncounterRequestStatus.MissingMapTemplate] = "ADMG_OWE_REQUEST_MISSING_TEMPLATE",
        [OverworldEncounterRequestStatus.InvalidTemplate] = "ADMG_OWE_REQUEST_INVALID_TEMPLATE",
        [OverworldEncounterRequestStatus.HiddenByFlag] = "ADMG_OWE_REQUEST_HIDDEN_BY_FLAG",
        [OverworldEncounterRequestStatus.AlreadyPresent] = "ADMG_OWE_REQUEST_ALREADY_PRESENT",
        [OverworldEncounterRequestStatus.PositionUnavailable] = "ADMG_OWE_REQUEST_POSITION_UNAVAILABLE",
        [OverworldEncounterRequestStatus.ObjectCapacity] = "ADMG_OWE_REQUEST_OBJECT_CAPACITY",
        [OverworldEncounterRequestStatus.SpriteCapacity] = "ADMG_OWE_REQUEST_SPRITE_CAPACITY",
        [OverworldEncounterRequestStatus.PaletteCapacity] = "ADMG_OWE_REQUEST_PALETTE_CAPACITY",
        [OverworldEncounterRequestStatus.TileCapacity] = "ADMG_OWE_REQUEST_TILE_CAPACITY",
        [OverworldEncounterRequestStatus.NoEncounterData] = "ADMG_OWE_REQUEST_NO_ENCOUNTER_DATA",
        [OverworldEncounterRequestStatus.GraphicsUnavailable] = "ADMG_OWE_REQUEST_GRAPHICS_UNAVAILABLE",
        [OverworldEncounterRequestStatus.SpawnFailed] = "ADMG_OWE_REQUEST_SPAWN_FAILED",
        [OverworldEncounterRequestStatus.WrongMap] = "ADMG_OWE_REQUEST_WRONG_MAP",
        [OverworldEncounterRequestStatus.NotPresent] = "ADMG_OWE_REQUEST_NOT_PRESENT",
        [OverworldEncounterRequestStatus.InvalidRequest] = "ADMG_OWE_REQUEST_INVALID_REQUEST",
    };
    /// <summary>The real native request adapters, their measured result record and source-defined outcome identities.</summary>
    public static Requirements ManualSpawnRequirements { get; } = Requirements.Create(
        functions: ["ADMG_SpawnManualOverworldEncounter(u32,s32,s32,u32,ptr)->u32", "ADMG_RemoveManualOverworldEncounter(u32,u32,u32)->u32"],
        fields: ["ADMG_ManualEncounterResult.status:u32", "ADMG_ManualEncounterResult.objectEventId:u32", "ADMG_ManualEncounterResult.localId:u32",
                 "ADMG_ManualEncounterResult.mapId:u32", "ADMG_ManualEncounterResult.species:u32", "ADMG_ManualEncounterResult.level:u32"],
        constants: RequestStatuses.Values.ToArray());

    /// <summary>
    /// Spawn a manual encounter now, from an idle field-boundary callback. The current live/composed map must declare
    /// this local ID as a manual wild encounter; its flag, script and normal template conversion remain authoritative.
    /// Refused field/map/template/resource conditions return a precise status and no handle. This method does not queue.
    /// </summary>
    public ManualEncounterSpawnResult SpawnManual(GuestContext context, ManualEncounterSpawnRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _game.Validator.Require(ManualSpawnRequirements, "spawn a manual overworld encounter");
        if (!_game.IsFieldIdle(context)) return new(OverworldEncounterRequestStatus.FieldNotIdle, null);
        var layout = _game.Layout.Descriptor.Struct("ADMG_ManualEncounterResult");
        uint output = context.Reserve(layout.Size);
        uint result = _game.Functions.Call(context, "ADMG_SpawnManualOverworldEncounter", request.LocalId,
            unchecked((uint)(request.Position?.X ?? 0)), unchecked((uint)(request.Position?.Y ?? 0)), request.Position.HasValue ? 1u : 0u, output);
        uint Read(string field) => layout.Access(field).ReadUInt(output);
        if (Read("status") != result) throw new InvalidDataException("The native encounter request disagreed with its result record.");
        var status = ReadRequestStatus(result);
        if (status != OverworldEncounterRequestStatus.Spawned)
        {
            if (status == OverworldEncounterRequestStatus.Removed) throw new InvalidDataException("A spawn request returned a removal result.");
            return new(status, null);
        }
        var handle = new ManualOverworldEncounter(_game.Mod.Manifest.Id, new MapId(Read("mapId")), checked((byte)Read("localId")),
            Read("objectEventId"), Read("species"), checked((byte)Read("level")));
        return new(status, handle);
    }

    /// <summary>
    /// Remove this mod's current manual encounter instance synchronously at an idle field boundary. Native map/local ID
    /// and object-slot checks prevent removal after the instance has gone or the map changed. This does not set its map flag.
    /// </summary>
    public OverworldEncounterRequestStatus RemoveManual(GuestContext context, ManualOverworldEncounter encounter)
    {
        ArgumentNullException.ThrowIfNull(encounter);
        if (!StringComparer.Ordinal.Equals(encounter.Owner, _game.Mod.Manifest.Id))
            throw new InvalidOperationException("Only the mod that requested this manual encounter may remove its handle.");
        _game.Validator.Require(ManualSpawnRequirements, "remove a manual overworld encounter");
        if (!_game.IsFieldIdle(context)) return OverworldEncounterRequestStatus.FieldNotIdle;
        var status = ReadRequestStatus(_game.Functions.Call(context, "ADMG_RemoveManualOverworldEncounter", encounter.LocalId, encounter.Map.Value, encounter.ObjectEventId));
        if (status == OverworldEncounterRequestStatus.Spawned) throw new InvalidDataException("A removal request returned a spawn result.");
        return status;
    }
    private OverworldEncounterRequestStatus ReadRequestStatus(uint native)
    {
        foreach (var (status, constant) in RequestStatuses)
            if (_game.Layout.Descriptor.TryGetNamedValue(constant, out long value) && value == native) return status;
        throw new InvalidDataException($"The native encounter request returned undeclared outcome {native}.");
    }
}
