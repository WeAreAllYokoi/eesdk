using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>A declared map object with native wild encounter interaction and level semantics.</summary>
public sealed record ManualEncounterTemplate(byte LocalId, uint Species, byte Level, OverworldEncounterPosition Position)
{
    /// <summary>Native movement identity. Zero uses the species' normal encounter movement.</summary>
    public byte MovementType { get; init; }
    /// <summary>How far, in tiles, the object may move left and right of its position (<c>movementRangeX</c>), 0 to 15; 0 sets no limit.</summary>
    public byte MovementRangeX { get; init; }
    /// <summary>How far, in tiles, the object may move up and down from its position (<c>movementRangeY</c>), 0 to 15; 0 sets no limit.</summary>
    public byte MovementRangeY { get; init; }
    /// <summary>The object's elevation on the map, 0 to 15.</summary>
    public byte Elevation { get; init; }
    /// <summary>Existing flag ID hiding this object. Zero leaves it unhidden. This API does not allocate flags.</summary>
    public ushort HidingFlag { get; init; }
    /// <summary>Existing script key, such as your-mod:interact; null uses native wild encounter interaction.</summary>
    public string? InteractionScript { get; init; }
    /// <summary>Whether the encounter is shiny (<c>OBJ_EVENT_MON_SHINY</c>). False leaves the usual shiny odds, not a guarantee of a normal one.</summary>
    public bool Shiny { get; init; }
    /// <summary>Whether the encounter is female (<c>OBJ_EVENT_MON_FEMALE</c>); false makes it not female, never a random gender.</summary>
    public bool Female { get; init; }
}

public sealed partial class GameOverworldEncounters
{
    private ManualEncounterTemplateComposer? _templates;

    /// <summary>The retained native map selection boundary and measured template fields needed by declaration composition.</summary>
    public static Requirements ManualTemplateRequirements => ManualEncounterTemplateComposer.Requirements;

    /// <summary>
    /// Add a declared encounter to a supported map while mods load. Native map loading copies the composed template
    /// into live SaveBlock1 state, preserving its local ID, script and hiding flag. This does not spawn an object now.
    /// Duplicate local IDs and native template capacity are refused when the map is composed.
    /// </summary>
    public void DeclareManual(MapId map, ManualEncounterTemplate template)
    {
        _templates ??= new ManualEncounterTemplateComposer(_game);
        _templates.Add(map, template);
    }
}

internal sealed class ManualEncounterTemplateComposer
{
    internal static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_ComposeMapObjectHeader(u32,ptr)->ptr"],
        fields: ["MapHeader.events:ptr", "MapEvents.objectEventCount:u8", "MapEvents.objectEvents:ptr",
            "ObjectEventTemplate.localId:u8", "ObjectEventTemplate.graphicsId:u16", "ObjectEventTemplate.kind:u8",
            "ObjectEventTemplate.x:s16", "ObjectEventTemplate.y:s16", "ObjectEventTemplate.trainerType:u16",
            "ObjectEventTemplate.elevation:u8", "ObjectEventTemplate.movementType:u8",
            "ObjectEventTemplate.movementRangeX:u16", "ObjectEventTemplate.movementRangeY:u16",
            "ObjectEventTemplate.trainerRange_berryTreeId:u16", "ObjectEventTemplate.script:ptr", "ObjectEventTemplate.flagId:u16"],
        constants: ["OBJECT_EVENT_TEMPLATES_COUNT", "LOCALID_CAMERA", "LOCALID_BERRY_BLENDER_PLAYER_END", "MAX_RFU_PLAYERS",
            "OBJ_KIND_NORMAL", "OBJ_EVENT_MON", "OBJ_EVENT_MON_SHINY", "OBJ_EVENT_MON_FEMALE", "OBJ_EVENT_MON_SPECIES_MASK",
            "TRAINER_TYPE_OW_WILD_ENCOUNTER", "MAX_LEVEL"]);
    private readonly ExpansionGame _game;
    private readonly SortedDictionary<uint, SortedDictionary<byte, ManualEncounterTemplate>> _maps = [];
    private Dictionary<(uint Map, uint Original), uint> _headers => _placed.Current.Headers;
    private List<uint> _allocations => _placed.Current.Allocations;

    // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
    private readonly PerMachine<Placed> _placed = new();

    private sealed class Placed
    {
        internal readonly Dictionary<(uint Map, uint Original), uint> Headers = [];
        internal readonly List<uint> Allocations = [];
    }

    private readonly StructLayout _header, _events, _object;
    private bool _installed;

    internal ManualEncounterTemplateComposer(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "declared manual map encounter templates");
        _header = game.Layout.Descriptor.Struct("MapHeader");
        _events = game.Layout.Descriptor.Struct("MapEvents");
        _object = game.Layout.Descriptor.Struct("ObjectEventTemplate");
    }

    private uint Named(string name) => checked((uint)_game.Layout.Descriptor.Constant(name));
    internal void Add(MapId map, ManualEncounterTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Declare map encounters while mods load, before map initialization.");
        uint id = template.LocalId;
        uint reservedStart = Named("LOCALID_BERRY_BLENDER_PLAYER_END") - Named("MAX_RFU_PLAYERS") + 1;
        if (id == 0 || id == Named("LOCALID_CAMERA") || id >= reservedStart)
            throw new ArgumentOutOfRangeException(nameof(template), "A declared manual encounter requires an unreserved map local ID.");
        if ((template.Species & ~Named("OBJ_EVENT_MON_SPECIES_MASK")) != 0)
            throw new ArgumentOutOfRangeException(nameof(template), "This native overworld graphics format cannot encode the requested species ID.");
        if (template.Level > Named("MAX_LEVEL") || template.Position.X is < 0 or > short.MaxValue
            || template.Position.Y is < 0 or > short.MaxValue || template.MovementRangeX > 15 || template.MovementRangeY > 15
            || template.Elevation > 15)
            throw new ArgumentOutOfRangeException(nameof(template), "Encounter values exceed the native map template format.");
        if (template.HidingFlag != 0 && _game.Layout.Flags.RegionOf(template.HidingFlag) is null)
            throw new ArgumentOutOfRangeException(nameof(template), "The hiding flag is not defined by this target.");
        if (_game.Ids.MovementTypes.NameOf(template.MovementType) is null)
            throw new ArgumentOutOfRangeException(nameof(template), "The movement type is not defined by this target.");
        if (!_maps.TryGetValue(map.Value, out var templates)) _maps.Add(map.Value, templates = []);
        if (!templates.TryAdd(template.LocalId, template)) throw new InvalidOperationException($"{_game.Mod.Manifest.Id} declares map {map.Value} local ID {id} twice.");
        if (_installed) return;
        _game.Functions.Wrap("ADMG_ComposeMapObjectHeader", (context, next) =>
        {
            uint selectedMap = context.Argument(0);
            next();
            uint original = context.Result;
            if (_maps.TryGetValue(selectedMap, out var declarations)) context.Result = Compose(selectedMap, original, declarations);
        });
        // A reset keeps the declarations and the composed headers: mods don't load again to declare them anew
        _installed = true;
    }

    private uint Compose(uint map, uint original, SortedDictionary<byte, ManualEncounterTemplate> declarations)
    {
        if (_headers.TryGetValue((map, original), out uint cached)) return cached;
        uint events = _header.Access("events").ReadUInt(original);
        if (events == 0) throw new InvalidOperationException($"Map {map} has no native event structure.");
        int count = checked((int)_events.Access("objectEventCount").ReadUInt(events));
        uint objects = _events.Access("objectEvents").ReadUInt(events);
        if (count + declarations.Count > Named("OBJECT_EVENT_TEMPLATES_COUNT"))
            throw new InvalidOperationException($"Map {map} exceeds the native saved template capacity after {_game.Mod.Manifest.Id}'s declarations.");
        var templates = new byte[checked((count + declarations.Count) * _object.Size)];
        Read(objects, count * _object.Size).CopyTo(templates, 0);
        for (int i = 0; i < count; i++)
        {
            uint localId = _object.Access("localId").ReadUInt(objects + (uint)(i * _object.Size));
            if (localId <= byte.MaxValue && declarations.ContainsKey((byte)localId))
                throw new InvalidOperationException($"Map {map} local ID {localId} is already declared; {_game.Mod.Manifest.Id} cannot replace another template.");
        }
        int index = count;
        foreach (var declaration in declarations.Values)
        {
            byte[] row = Encode(declaration);
            row.CopyTo(templates, index++ * _object.Size);
        }
        int checkpoint = _allocations.Count;
        try
        {
            uint objectAddress = Place(templates);
            byte[] eventBytes = Read(events, _events.Size);
            Write(_events, eventBytes, "objectEventCount", (uint)index);
            Write(_events, eventBytes, "objectEvents", objectAddress);
            uint eventAddress = Place(eventBytes);
            byte[] headerBytes = Read(original, _header.Size);
            Write(_header, headerBytes, "events", eventAddress);
            uint headerAddress = Place(headerBytes);
            _headers.Add((map, original), headerAddress);
            return headerAddress;
        }
        catch
        {
            while (_allocations.Count > checkpoint)
            {
                Guest.Machine.NativeMemory.Free(_allocations[^1]);
                _allocations.RemoveAt(_allocations.Count - 1);
            }
            throw;
        }
    }

    private byte[] Encode(ManualEncounterTemplate value)
    {
        var bytes = new byte[_object.Size];
        void Set(string name, uint word) => Write(_object, bytes, name, word);
        Set("localId", value.LocalId);
        Set("kind", Named("OBJ_KIND_NORMAL"));
        Set("graphicsId", value.Species | Named("OBJ_EVENT_MON")
            | (value.Shiny ? Named("OBJ_EVENT_MON_SHINY") : 0) | (value.Female ? Named("OBJ_EVENT_MON_FEMALE") : 0));
        Set("x", (uint)value.Position.X); Set("y", (uint)value.Position.Y);
        Set("elevation", value.Elevation); Set("movementType", value.MovementType);
        Set("movementRangeX", value.MovementRangeX); Set("movementRangeY", value.MovementRangeY);
        Set("trainerType", Named("TRAINER_TYPE_OW_WILD_ENCOUNTER"));
        Set("trainerRange_berryTreeId", value.Level);
        Set("flagId", value.HidingFlag);
        Set("script", value.InteractionScript is null ? 0 : _game.Scripts.AddressOf(value.InteractionScript));
        return bytes;
    }

    private static byte[] Read(uint address, int size)
    {
        if (size == 0) return [];
        if (Guest.Machine.NativeMemory.InRange(address) && Guest.Machine.NativeMemory.TryGetSpan(address, size, out var native)) return native.ToArray();
        if (address == 0 || !Guest.Memory.TryGetSpan(address, size, out var bytes)) throw new InvalidDataException("The native map template data is unavailable.");
        return bytes.ToArray();
    }
    private uint Place(byte[] bytes)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(bytes.Length, $"mod:{_game.Mod.Manifest.Id}", 4);
        _allocations.Add(address);
        if (!Guest.Machine.NativeMemory.TryGetSpan(address, bytes.Length, out var destination)) throw new InvalidOperationException("Native map template allocation is unavailable.");
        bytes.CopyTo(destination);
        return address;
    }
    // Map declarations need signed coordinates and pointers as well as bit fields; all values are checked before encoding.
    private static void Write(StructLayout layout, byte[] bytes, string name, uint value)
    {
        var field = layout[name];
        int width = field.Size, bits = field.IsBitField ? field.BitCount : width * 8;
        int shift = field.IsBitField ? field.BitShift : 0;
        if (width is not (1 or 2 or 4) || bits is < 1 or > 32 || bits + shift > width * 8)
            throw new InvalidDataException($"{layout.Name}.{name} is not a supported map scalar.");
        uint maximum = bits == 32 ? uint.MaxValue : (1u << bits) - 1;
        if (field.IsSigned) maximum >>= 1;
        if (value > maximum) throw new ArgumentOutOfRangeException(nameof(value), $"{layout.Name}.{name} cannot hold {value}.");
        uint word = 0;
        for (int i = 0; i < width; i++) word |= (uint)bytes[field.Offset + i] << (8 * i);
        uint mask = (bits == 32 ? uint.MaxValue : (1u << bits) - 1) << shift;
        word = (word & ~mask) | ((value << shift) & mask);
        for (int i = 0; i < width; i++) bytes[field.Offset + i] = (byte)(word >> (8 * i));
    }
}
