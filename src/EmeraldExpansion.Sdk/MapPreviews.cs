using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk;

/// <summary>A source time-of-day selection; Any is the fallback when no exact time registration wins.</summary>
public enum MapPreviewTime
{
    /// <summary>Any time of day. The SDK uses this registration when the section has none for the current time of day.</summary>
    Any,

    /// <summary>
    /// Morning (<c>TIME_MORNING</c>). The time of day is whatever <c>GetTimeOfDay</c> reports when the game looks the
    /// preview up.
    /// </summary>
    Morning,

    /// <summary>Day (<c>TIME_DAY</c>).</summary>
    Day,

    /// <summary>Evening (<c>TIME_EVENING</c>).</summary>
    Evening,

    /// <summary>Night (<c>TIME_NIGHT</c>).</summary>
    Night
}

/// <summary>Native 4bpp tiles, a 32×32 GBA tilemap (2048 bytes), and RGB555 palette bytes.</summary>
/// <remarks>With three palettes, tilemap palette banks must be 13–15. With all palettes, banks 0–15 are available.</remarks>
public sealed record MapPreviewGraphics(byte[] Tiles, byte[] Tilemap, byte[] Palette, bool UsesAllPalettes = false);

/// <summary>A retained asset name or custom graphics, map-name visibility, duration and an optional existing visited flag.</summary>
public sealed record MapPreviewDefinition
{
    /// <summary>
    /// One of the game's own preview screens to reuse, by name (see <see cref="GameMapPreviews.RetainedAssets"/>). A
    /// definition sets either this or <see cref="Graphics"/>; setting both, or neither, is refused.
    /// </summary>
    public string? RetainedAsset { get; init; }
    /// <summary>Custom graphics for the preview. A definition sets either this or <see cref="RetainedAsset"/>, not both.</summary>
    public MapPreviewGraphics? Graphics { get; init; }
    /// <summary>
    /// Whether the map's name is drawn over the preview. The name takes some tile space, so custom graphics can use up
    /// to 450 tiles with it shown, or 512 without.
    /// </summary>
    public bool ShowMapName { get; init; } = true;
    /// <summary>Frames displayed, 1–32767; zero preserves the native visited/no-flag duration rules.</summary>
    public ushort DurationFrames { get; init; } = 40;
    /// <summary>Existing source flag to mark visited. Zero leaves progression flags untouched.</summary>
    public ushort VisitedFlag { get; init; }
}

/// <summary>Where a <see cref="MapPreviewRequest"/> is, from the moment it's made until it finishes.</summary>
public enum MapPreviewRequestState
{
    /// <summary>Waiting for the next idle field boundary. This is the only state in which a request can be cancelled.</summary>
    Queued,

    /// <summary>
    /// The request has reached the field boundary and gone to the game. If the game accepts it, the field fades out and
    /// the preview starts to show.
    /// </summary>
    Active,

    /// <summary>
    /// The preview has finished. Its return callback gave the player control back and started the return to the field,
    /// which finishes over the following frames.
    /// </summary>
    Completed,

    /// <summary>
    /// The request was cancelled while still queued, or the game reset. A reset also cancels a preview that's already
    /// showing.
    /// </summary>
    Cancelled,

    /// <summary>The game wouldn't show the preview. <see cref="MapPreviewRequest.Rejection"/> says why.</summary>
    Rejected,

    /// <summary>
    /// Something threw while the preview was starting or while it was returning. <see cref="MapPreviewRequest.Failure"/>
    /// holds the exception.
    /// </summary>
    Faulted
}

/// <summary>An owned scene request. Completed is set only by the native post-teardown return callback.</summary>
public sealed class MapPreviewRequest
{
    private readonly Lock _sync = new();
    private MapPreviewRequestState _state = MapPreviewRequestState.Queued;
    /// <summary>Where the request is now. It's safe to read from any thread.</summary>
    public MapPreviewRequestState State { get { lock (_sync) return _state; } }
    /// <summary>
    /// Why the game rejected the request, or null if it didn't.
    /// <list type="bullet">
    /// <item><c>ADMG_MAP_PREVIEW_BUSY</c>: a preview is already showing.</item>
    /// <item><c>ADMG_MAP_PREVIEW_FIELD_NOT_IDLE</c>: the game hasn't set up its save blocks yet, the overworld isn't the
    /// running screen, a battle or a script is running, or the player's controls are locked.</item>
    /// <item><c>ADMG_MAP_PREVIEW_MISSING</c>: the section has no preview the game can use, neither a mod's registration
    /// nor one built into the game.</item>
    /// <item><c>ADMG_MAP_PREVIEW_TASK_CAPACITY</c>: the game had no free task to run the preview screen.</item>
    /// </list>
    /// </summary>
    public string? Rejection { get; private set; }
    /// <summary>The exception, for a faulted request; null otherwise.</summary>
    public Exception? Failure { get; private set; }
    /// <summary>Cancels the request while it's still queued.</summary>
    /// <returns>True if it was queued and is now cancelled; otherwise false.</returns>
    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state != MapPreviewRequestState.Queued) return false;
            _state = MapPreviewRequestState.Cancelled; return true;
        }
    }
    internal bool Start() { lock (_sync) { if (_state != MapPreviewRequestState.Queued) return false; _state = MapPreviewRequestState.Active; return true; } }
    internal void Finish(MapPreviewRequestState state, string? rejection = null, Exception? error = null)
    { lock (_sync) { _state = state; Rejection = rejection; Failure = error; } }
}

/// <summary>Owned preview registrations and requests using the retained native scene, windows, palettes and task cleanup.</summary>
public sealed class GameMapPreviews
{
    private readonly ExpansionGame _game;
    private readonly StructLayout _record;
    private readonly Lock _sync = new();
    private HashSet<MapPreviewRequest> _requests => _inFlight.Current.Requests;
    private ref MapPreviewRequest? _active => ref _inFlight.Current.Active;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly HashSet<MapPreviewRequest> Requests = [];
        internal MapPreviewRequest? Active;
    }

    private bool _installed;
    private readonly uint _return;
    private static readonly string[] Times = ["TIME_MORNING", "TIME_DAY", "TIME_EVENING", "TIME_NIGHT"];
    private static readonly string[] Outcomes = ["ADMG_MAP_PREVIEW_STARTED", "ADMG_MAP_PREVIEW_BUSY", "ADMG_MAP_PREVIEW_MISSING", "ADMG_MAP_PREVIEW_FIELD_NOT_IDLE", "ADMG_MAP_PREVIEW_TASK_CAPACITY"];
    /// <summary>
    /// What map previews need from the build: native functions, fields and constants. They're checked the first time
    /// <see cref="ExpansionGame.MapPreviews"/> is read, and that read throws if any are missing.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetRegisteredMapPreview(u32,u32)->ptr", "ADMG_GetRetainedMapPreview(u32)->ptr", "ADMG_RequestMapPreview(u32,ptr)->u32",
            "ADMG_IsMapPreviewActive()->u32", "SetMainCallback2(ptr)->void", "CB2_ReturnToField()->void", "UnlockPlayerFieldControls()->void"],
        fields: ["MapPreviewScreen.mapsec:u32", "MapPreviewScreen.type", "MapPreviewScreen.usesAllPalettes", "MapPreviewScreen.nameDisabled",
            "MapPreviewScreen.flagId:u16", "MapPreviewScreen.tilesptr:ptr", "MapPreviewScreen.tilemapptr:ptr", "MapPreviewScreen.palptr:ptr", "MapPreviewScreen.duration:u32"],
        constants: ["MPS_TYPE_FADE_IN", .. Times, .. Outcomes]);
    internal GameMapPreviews(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "native map previews");
        _record = game.Layout.Struct("MapPreviewScreen");
        _return = game.Mod.RegisterNativeFunction("map-preview:return", "void()", call =>
        {
            MapPreviewRequest? request;
            lock (_sync) { request = _active; _active = null; }
            try
            {
                game.Functions.Call(call.Context, "UnlockPlayerFieldControls");
                game.Functions.Call(call.Context, "SetMainCallback2", game.Symbols.Address("CB2_ReturnToField") | 1u);
                request?.Finish(MapPreviewRequestState.Completed);
            }
            catch (Exception error) { request?.Finish(MapPreviewRequestState.Faulted, error: error); throw; }
            finally { if (request is not null) Remove(request); }
            return 0;
        });
        game.Mod.Resetting += Reset;
    }
    /// <summary>
    /// The names of the game's own preview screens, which <see cref="MapPreviewDefinition.RetainedAsset"/> can reuse. They
    /// come from the build's <c>mapPreviewAssets</c> table, and the list is empty if the build doesn't have one.
    /// </summary>
    public IReadOnlyList<string> RetainedAssets => _game.Ids.Tables.TryGetValue("mapPreviewAssets", out var table) ? table.Select(p => p.Key).ToArray() : [];

    /// <summary>
    /// Whether a map preview is on screen right now, whether the game started it on its own, a script asked for it or a
    /// mod requested it.
    /// </summary>
    public bool IsActive(GuestContext context) => _game.Functions.Call(context, "ADMG_IsMapPreviewActive").Value != 0;

    /// <summary>Declare one section/time choice before startup. Exact time registrations precede Any; between mods, the one highest in the player's list wins.</summary>
    public void Register(uint section, MapPreviewDefinition definition, MapPreviewTime time = MapPreviewTime.Any)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Register map previews while mods load.");
        if ((definition.RetainedAsset is null) == (definition.Graphics is null)) throw new ArgumentException("Supply exactly one retained asset name or custom graphics.", nameof(definition));
        if (definition.DurationFrames > short.MaxValue) throw new ArgumentOutOfRangeException(nameof(definition));
        if (definition.VisitedFlag != 0 && _game.Layout.Flags.RegionOf(definition.VisitedFlag) is null) throw new ArgumentException("The visited flag is unavailable.", nameof(definition));
        uint? asset = null;
        if (definition.RetainedAsset is { } name)
        {
            if (!RetainedAssets.Contains(name, StringComparer.Ordinal)) throw new ArgumentException($"Unknown retained preview asset {name}.", nameof(definition));
            asset = Named(name);
        }
        if (definition.Graphics is { } graphics)
        {
            ValidateGraphics(graphics, definition.ShowMapName);
            definition = definition with { Graphics = new(graphics.Tiles.ToArray(), graphics.Tilemap.ToArray(), graphics.Palette.ToArray(), graphics.UsesAllPalettes) };
        }
        uint? nativeTime = Time(time);
        _game.Mod.Provide(Key(section, nativeTime), new Registration(this, section, definition, asset));
        if (_installed) return;
        _game.Functions.Wrap("ADMG_GetRegisteredMapPreview", (context, next) =>
        {
            uint selectedSection = context.Argument(0), selectedTime = context.Argument(1);
            if (SdkHost.Mod.Providers.TryGetKeyed<Registration>(Key(selectedSection, selectedTime), out var exact, out _)) context.Result = exact.Address(context);
            else if (SdkHost.Mod.Providers.TryGetKeyed<Registration>(Key(selectedSection, null), out var fallback, out _)) context.Result = fallback.Address(context);
            else next();
        });
        _installed = true;
    }

    /// <summary>Queue an explicit scene request for the next idle field boundary, independently of automatic-preview policy.</summary>
    public MapPreviewRequest Request(uint section)
    {
        var request = new MapPreviewRequest();
        lock (_sync) _requests.Add(request);
        _game.RunAtFieldBoundary(context =>
        {
            if (!request.Start()) { Remove(request); return; }
            try
            {
                uint result = _game.Functions.Call(context, "ADMG_RequestMapPreview", section, _return);
                if (result == Named(Outcomes[0])) { lock (_sync) _active = request; }
                else
                {
                    string reason = Outcomes.Skip(1).FirstOrDefault(name => Named(name) == result)
                        ?? throw new InvalidDataException($"Unknown map-preview result {result}.");
                    request.Finish(MapPreviewRequestState.Rejected, reason); Remove(request);
                }
            }
            catch (Exception error) { request.Finish(MapPreviewRequestState.Faulted, error: error); Remove(request); throw; }
        });
        return request;
    }
    private void Remove(MapPreviewRequest request) { lock (_sync) _requests.Remove(request); }
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no map-preview identity {name}.");
    private uint? Time(MapPreviewTime time) => time switch
    {
        MapPreviewTime.Any => null, MapPreviewTime.Morning => Named(Times[0]), MapPreviewTime.Day => Named(Times[1]),
        MapPreviewTime.Evening => Named(Times[2]), MapPreviewTime.Night => Named(Times[3]), _ => throw new ArgumentOutOfRangeException(nameof(time)),
    };
    private static ModKey Key(uint section, uint? time) => ModKey.Parse($"game:map-preview/{section}-{(time.HasValue ? time.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "any")}");
    private sealed class Registration(GameMapPreviews owner, uint section, MapPreviewDefinition definition, uint? asset)
    {
        private ref uint _address => ref _placed.Current.Address;

        // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
        private readonly PerMachine<Placed> _placed = new();

        private sealed class Placed
        {
            internal uint Address;
        }

        internal uint Address(GuestContext context)
        {
            if (_address != 0) return _address;
            var bytes = new byte[owner._record.Size];
            if (asset is { } id)
            {
                uint source = owner._game.Functions.Call(context, "ADMG_GetRetainedMapPreview", id);
                if (source == 0 || !Guest.Memory.TryGetSpan(source, bytes.Length, out var original)) throw new InvalidOperationException("The retained preview asset is unavailable.");
                original.CopyTo(bytes);
            }
            else
            {
                // Registration refused a definition with neither an asset nor graphics
                var graphics = definition.Graphics ?? throw new InvalidOperationException("The map preview has neither a retained asset nor custom graphics.");
                owner.Write(bytes, "tilesptr", owner.Place(GbaGraphics.CompressLz77(graphics.Tiles)));
                owner.Write(bytes, "tilemapptr", owner.Place(GbaGraphics.CompressLz77(graphics.Tilemap)));
                owner.Write(bytes, "palptr", owner.Place(graphics.Palette));
                owner.Write(bytes, "usesAllPalettes", graphics.UsesAllPalettes ? 1u : 0u);
            }
            owner.Write(bytes, "mapsec", section);
            owner.Write(bytes, "type", owner.Named("MPS_TYPE_FADE_IN"));
            owner.Write(bytes, "nameDisabled", definition.ShowMapName ? 0u : 1u);
            owner.Write(bytes, "duration", definition.DurationFrames);
            owner.Write(bytes, "flagId", definition.VisitedFlag);
            return _address = owner.Place(bytes);
        }
    }
    private static void ValidateGraphics(MapPreviewGraphics graphics, bool showName)
    {
        ArgumentNullException.ThrowIfNull(graphics.Tiles); ArgumentNullException.ThrowIfNull(graphics.Tilemap); ArgumentNullException.ThrowIfNull(graphics.Palette);
        int maxTiles = showName ? 450 : 512;
        if (graphics.Tiles.Length == 0 || graphics.Tiles.Length % 32 != 0 || graphics.Tiles.Length / 32 > maxTiles
            || graphics.Tilemap.Length != 2048 || graphics.Palette.Length != (graphics.UsesAllPalettes ? 512 : 96))
            throw new ArgumentException("Preview graphics exceed the native tile, 32x32 tilemap or palette layout.", nameof(graphics));
        for (int i = 0; i < graphics.Tilemap.Length; i += 2)
        {
            ushort cell = BitConverter.ToUInt16(graphics.Tilemap, i);
            if ((cell & 1023) >= graphics.Tiles.Length / 32 || (!graphics.UsesAllPalettes && (cell >> 12) < 13))
                throw new ArgumentException("Preview tilemap references an unavailable tile or palette bank.", nameof(graphics));
        }
    }
    private uint Place(byte[] bytes)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(bytes.Length, $"mod:{_game.Mod.Manifest.Id}", 4);
        if (!Guest.Machine.NativeMemory.TryGetSpan(address, bytes.Length, out var target)) throw new InvalidOperationException("Preview memory unavailable.");
        bytes.CopyTo(target); return address;
    }
    private void Write(byte[] bytes, string name, uint value)
    {
        var field = _record[name];
        int bits = field.IsBitField ? field.BitCount : field.Size * 8, shift = field.IsBitField ? field.BitShift : 0;
        if (field.Size is not (1 or 2 or 4) || bits is < 1 or > 32 || bits + shift > field.Size * 8) throw new InvalidDataException($"Unsupported preview field {name}.");
        uint maximum = bits == 32 ? uint.MaxValue : (1u << bits) - 1;
        if (value > maximum) throw new ArgumentOutOfRangeException(nameof(value));
        uint word = 0; for (int i = 0; i < field.Size; i++) word |= (uint)bytes[field.Offset + i] << (8 * i);
        uint mask = maximum << shift; word = (word & ~mask) | ((value << shift) & mask);
        for (int i = 0; i < field.Size; i++) bytes[field.Offset + i] = (byte)(word >> (8 * i));
    }
    // A reset ends the requests; the registrations and the records they placed stay for the session (mods don't load again)
    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _requests) request.Finish(MapPreviewRequestState.Cancelled);
            _requests.Clear(); _active = null;
        }
    }
}

public sealed partial class ExpansionGame
{
    private GameMapPreviews? _mapPreviews;
    /// <summary>Map preview registrations and requests; see <see cref="GameMapPreviews"/>.</summary>
    public GameMapPreviews MapPreviews => CreateOnce(ref _mapPreviews, () => new GameMapPreviews(this));
}
