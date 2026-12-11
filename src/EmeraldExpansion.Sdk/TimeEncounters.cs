using EmeraldExpansion.Sdk.Data;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>A named encounter period. SDK ordinals are not native time identities.</summary>
public enum EncounterPeriod
{
    /// <summary>Morning encounter tables.</summary>
    Morning,
    /// <summary>Day encounter tables.</summary>
    Day,
    /// <summary>Evening encounter tables.</summary>
    Evening,
    /// <summary>Night encounter tables.</summary>
    Night,
}
/// <summary>The native fishing slot group, resolved from measured rod identities.</summary>
public enum EncounterRod
{
    /// <summary>Old Rod slot probabilities.</summary>
    Old,
    /// <summary>Good Rod slot probabilities.</summary>
    Good,
    /// <summary>Super Rod slot probabilities.</summary>
    Super,
}
/// <summary>One full-width species reference and its inclusive native level range.</summary>
public sealed record EncounterSlot(ContentRef Species, byte MinLevel, byte MaxLevel);
/// <summary>One category's exact native slot list. Slot order preserves the native land/water/rod probabilities.</summary>
public sealed record EncounterTableDefinition(byte EncounterRate, IReadOnlyList<EncounterSlot> Slots);
/// <summary>The native effective period and table for a map/category at the actual game clock time. Null Table means no encounters.</summary>
public sealed record EffectiveEncounters(MapId Map, WildArea Area, EncounterPeriod Period, WildEncounterArea? Table);

/// <summary>Per-map, per-period encounter content and the actual native clock/category selection.</summary>
public sealed class GameTimeEncounters
{
    private const string Symbol = "gWildMonHeaders", Owner = "platform:time-encounters";
    private readonly ExpansionGame _game;
    private bool _registered;
    private static uint s_publishedAddress;
    private sealed record Declaration(ContentRef Map, EncounterPeriod Period, WildArea Area, EncounterTableDefinition? Table);
    private static readonly string[] PeriodNames = ["TIME_MORNING", "TIME_DAY", "TIME_EVENING", "TIME_NIGHT"];
    /// <summary>Measured selection, resource and content-width contracts. Data composition also requires gWildMonHeaders relocation.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetWildEncounterHeaderCount()->u32", "ADMG_FindWildEncounterHeader(u32)->u32", "GetCurrentMapWildMonHeaderId()->u32",
                    "ADMG_GetEffectiveEncounterTime(u32,u32)->u32", "ADMG_GetEffectiveEncounterInfo(u32,u32)->ptr", "ADMG_GetWildEncounterSlotCount(u32)->u32", "ADMG_GetTimeEncounterFallback()->u32",
                    "ADMG_GenerateEffectiveEncounter(u32,u32)->u32"],
        symbols: [Symbol], fields: ["WildPokemonHeader.mapId:u32", "WildPokemonHeader.encounterTypes", "WildPokemonInfo.encounterRate:u8", "WildPokemonInfo.wildPokemon:ptr",
            "WildPokemon.minLevel:u8", "WildPokemon.maxLevel:u8", "WildPokemon.species:u32",
            "WildEncounterTypes.landMonsInfo:ptr", "WildEncounterTypes.waterMonsInfo:ptr", "WildEncounterTypes.rockSmashMonsInfo:ptr",
            "WildEncounterTypes.fishingMonsInfo:ptr", "WildEncounterTypes.hiddenMonsInfo:ptr"],
        constants: [.. PeriodNames, "TIMES_OF_DAY_COUNT", "TIME_OF_DAY_DEFAULT", "HEADER_NONE", "MAX_LEVEL", "WILD_AREA_LAND", "WILD_AREA_WATER", "WILD_AREA_ROCKS", "WILD_AREA_FISHING", "WILD_AREA_HIDDEN",
                    "NUM_LAND_MONS_ENCOUNTER_SLOTS", "NUM_WATER_MONS_ENCOUNTER_SLOTS", "NUM_ROCK_SMASH_MONS_ENCOUNTER_SLOTS", "NUM_FISHING_MONS_ENCOUNTER_SLOTS", "NUM_HIDDEN_MONS_ENCOUNTER_SLOTS",
                    "OLD_ROD", "GOOD_ROD", "SUPER_ROD"]);
    /// <summary>Additional native content-count metadata required when declaring encounter resources.</summary>
    public static Requirements ContentRequirements { get; } = Requirements.Create(symbols: ["gADMG_RegistryCounts"], fields: ["ADMG_RegistryCounts.species:u32"], constants: ["MAP_UNDEFINED"]);
    internal GameTimeEncounters(ExpansionGame game) { _game = game; game.Validator.Require(Requirements, "time-based encounter tables"); }
    /// <summary>Create the actual native enemy record from the current effective table without starting a battle.
    /// Call at an idle field boundary. Returns species zero for a missing table or rejected native generation.
    /// Land, water, Rock Smash and fishing use their real native slot/level generators; hidden detector encounters have their own workflow.</summary>
    public uint Generate(GuestContext context, WildArea area, EncounterRod rod = EncounterRod.Old)
    {
        if (area == WildArea.Hidden) throw new NotSupportedException("Hidden encounters use the native detector/search workflow.");
        if (!_game.IsFieldIdle(context)) throw new InvalidOperationException("Generate an encounter record at an idle field boundary.");
        uint nativeRod = Named(rod switch { EncounterRod.Old => "OLD_ROD", EncounterRod.Good => "GOOD_ROD", EncounterRod.Super => "SUPER_ROD", _ => throw new ArgumentOutOfRangeException(nameof(rod)) });
        return _game.Functions.Call(context, "ADMG_GenerateEffectiveEncounter", AreaValue(area), nativeRod).Value;
    }
    /// <summary>Number of required slots for this category, measured from this build.</summary>
    public int SlotCount(WildArea area) => checked((int)Named(area switch {
        WildArea.Land => "NUM_LAND_MONS_ENCOUNTER_SLOTS", WildArea.Water => "NUM_WATER_MONS_ENCOUNTER_SLOTS", WildArea.RockSmash => "NUM_ROCK_SMASH_MONS_ENCOUNTER_SLOTS",
        WildArea.Fishing => "NUM_FISHING_MONS_ENCOUNTER_SLOTS", WildArea.Hidden => "NUM_HIDDEN_MONS_ENCOUNTER_SLOTS", _ => throw new ArgumentOutOfRangeException(nameof(area)) }));
    /// <summary>Declare one independent map/time/category table while mods load. Null deliberately removes that table.
    /// Undeclared cells retain source data. Base maps are patched in place; a new map gets one header with unspecified cells empty.
    /// References to added maps/species resolve after the existing content registry composes. Where mods define the same table, the mod highest in the player's list wins.</summary>
    public void Define(ContentRef map, EncounterPeriod period, WildArea area, EncounterTableDefinition? table)
    {
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Define encounter tables while mods load, before content freezes.");
        if (!Guest.Machine.Relocations.Contains(Symbol)) throw new NotSupportedException("This target does not expose gWildMonHeaders through the existing relocation API.");
        _ = PeriodValue(period); _ = AreaValue(area);
        if (table is not null)
        {
            ArgumentNullException.ThrowIfNull(table.Slots);
            if (table.Slots.Count != SlotCount(area)) throw new ArgumentException($"{area} needs exactly {SlotCount(area)} native slots.", nameof(table));
            if (area == WildArea.Hidden && table.EncounterRate > 1) throw new ArgumentException("Hidden-table encounter rate selects land (0) or water (1).", nameof(table));
            foreach (var slot in table.Slots)
                if (slot.MinLevel == 0 || slot.MinLevel > slot.MaxLevel || slot.MaxLevel > Named("MAX_LEVEL"))
                    throw new ArgumentException("Encounter levels must be a nonempty native level range.", nameof(table));
            table = table with { Slots = table.Slots.ToArray() };
        }
        _game.Validator.Require(ContentRequirements, "time encounter content composition");
        string identity = map.Key is { } key ? "added/" + key.ModId + "/" + key.Name : Resolve(map, "maps").ToString(System.Globalization.CultureInfo.InvariantCulture);
        _game.Mod.Provide(ModKey.Parse($"game:time-encounters/{identity}/{period.ToString().ToLowerInvariant()}/{area.ToString().ToLowerInvariant()}"), new Declaration(map, period, area, table));
        if (!_registered)
        {
            Guest.Machine.Relocations.Freezing += Compose;
            _game.Mod.Resetting += () => Guest.Machine.Relocations.Freezing -= Compose;
            _registered = true;
        }
    }
    /// <summary>Query a map's actual effective native selection using the current game clock; does not override time.</summary>
    public EffectiveEncounters? Effective(GuestContext context, MapId map, WildArea area)
    {
        uint index = _game.Functions.Call(context, "ADMG_FindWildEncounterHeader", map.Value).Value;
        return Read(context, map, area, index);
    }
    /// <summary>Query the current map's actual selection, including its normal Altering Cave variant binding.</summary>
    public EffectiveEncounters? Current(GuestContext context, WildArea area)
    {
        uint index = _game.Functions.Call(context, "GetCurrentMapWildMonHeaderId").Value;
        if (index == Named("HEADER_NONE")) return null;
        uint address = TableAddress + index * checked((uint)_game.Layout.Struct("WildPokemonHeader").Size);
        return Read(context, new MapId(_game.Layout.Access("WildPokemonHeader", "mapId").ReadUInt(address)), area, index);
    }
    /// <summary>Effective configured fallback period, independently of whether time encounters are enabled.</summary>
    public EncounterPeriod Fallback(GuestContext context) => Period(_game.Functions.Call(context, "ADMG_GetTimeEncounterFallback").Value);
    /// <summary>Native full-width header count after content composition.</summary>
    public uint HeaderCount(GuestContext context) => _game.Functions.Call(context, "ADMG_GetWildEncounterHeaderCount").Value;
    /// <summary>Conflicting declarations reported by the existing owned provider mechanism.</summary>
    public static IReadOnlyList<ModKeyConflict> Conflicts => SdkHost.Mod.Providers.KeyedConflicts<Declaration>();
    private EffectiveEncounters? Read(GuestContext context, MapId map, WildArea area, uint index)
    {
        if (index == Named("HEADER_NONE")) return null;
        uint nativeArea = AreaValue(area);
        uint time = _game.Functions.Call(context, "ADMG_GetEffectiveEncounterTime", index, nativeArea).Value;
        uint info = _game.Functions.Call(context, "ADMG_GetEffectiveEncounterInfo", index, nativeArea).Value;
        return new(map, area, Period(time), info == 0 ? null : new WildEncounterArea(area, info, SlotCount(area)));
    }
    private uint TableAddress => Guest.Machine.Relocations.Contains(Symbol) ? Guest.Machine.Relocations.AddressOf(Symbol) : _game.Symbols.Address(Symbol);
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException($"Missing measured encounter identity {name}.");
    private static string PeriodName(EncounterPeriod period) => Enum.IsDefined(period) ? PeriodNames[(int)period] : throw new ArgumentOutOfRangeException(nameof(period));
    private uint PeriodValue(EncounterPeriod period) => Named(PeriodName(period));
    private EncounterPeriod Period(uint value) => Enum.GetValues<EncounterPeriod>().Single(period => PeriodValue(period) == value);
    private uint AreaValue(WildArea area) => Named(area switch { WildArea.Land => "WILD_AREA_LAND", WildArea.Water => "WILD_AREA_WATER", WildArea.RockSmash => "WILD_AREA_ROCKS", WildArea.Fishing => "WILD_AREA_FISHING", WildArea.Hidden => "WILD_AREA_HIDDEN", _ => throw new ArgumentOutOfRangeException(nameof(area)) });
    private static string AreaField(WildArea area) => area switch { WildArea.Land => "landMonsInfo", WildArea.Water => "waterMonsInfo", WildArea.RockSmash => "rockSmashMonsInfo", WildArea.Fishing => "fishingMonsInfo", WildArea.Hidden => "hiddenMonsInfo", _ => throw new ArgumentOutOfRangeException(nameof(area)) };
    private uint Resolve(ContentRef reference, string kind)
    {
        if (reference.Id is { } id) return id;
        if (reference.BaseName is { } name) return Named(name);
        if (reference.Key is { } key && SdkHost.Registry?.Report?.Added.TryGetValue(kind, out var entries) == true && entries.TryGetValue(key, out uint added)) return added;
        throw new InvalidOperationException($"Encounter {kind} reference {reference} has not been composed by the existing content registry.");
    }
    private void Compose()
    {
        if (Guest.Machine.Relocations.AddressOf(Symbol) == s_publishedAddress && Guest.Machine.NativeMemory.OwnerOf(s_publishedAddress) == Owner) return;
        var declarations = SdkHost.Mod.Providers.KeyedKeys<Declaration>().Select(key => SdkHost.Mod.Providers.TryGetKeyed<Declaration>(key, out var value, out _) ? value : null).OfType<Declaration>().ToArray();
        if (declarations.Length == 0) return;
        var header = _game.Layout.Struct("WildPokemonHeader");
        var types = _game.Layout.Struct("WildEncounterTypes");
        var info = _game.Layout.Struct("WildPokemonInfo");
        var mon = _game.Layout.Struct("WildPokemon");
        var (original, size) = Guest.Machine.Relocations.OriginalOf(Symbol);
        if (size % header.Size != 0) throw new InvalidDataException("The source wild-header table has a partial row.");
        var rows = new List<byte[]>();
        for (int offset = 0; offset < size; offset += header.Size)
        {
            uint address = original + (uint)offset;
            uint map = _game.Layout.Access("WildPokemonHeader", "mapId").ReadUInt(address);
            if (map == Named("MAP_UNDEFINED")) break;
            byte[] row = new byte[header.Size];
            for (int b = 0; b < row.Length; b++) row[b] = Guest.Memory.Read8(address + (uint)b);
            rows.Add(row);
        }
        if (rows.Count == size / header.Size) throw new InvalidDataException("The source wild-header table has no terminator.");
        uint speciesCount = _game.Layout.Access("ADMG_RegistryCounts", "species").ReadUInt(_game.Symbols.Address("gADMG_RegistryCounts"));
        foreach (var declaration in declarations)
        {
            uint map = Resolve(declaration.Map, "maps");
            if (map == Named("MAP_UNDEFINED")) throw new ArgumentException("An encounter definition cannot target the map terminator.");
            // A map can have several headers (Altering Cave: one per encounter set); the table is the map's, so it goes in every one
            var mapRows = rows.Where(row => ReadWord(row, header["mapId"].Offset) == map).ToList();
            if (mapRows.Count == 0)
            {
                var added = new byte[header.Size]; Write(added, header["mapId"].Offset, map, header["mapId"].Size);
                rows.Add(added); mapRows.Add(added);
            }
            uint pointer = 0;
            if (declaration.Table is { } table)
            {
                byte[] slots = new byte[checked(mon.Size * table.Slots.Count)];
                for (int index = 0; index < table.Slots.Count; index++)
                {
                    var slot = table.Slots[index]; uint species = Resolve(slot.Species, "species");
                    if (species == 0 || species >= speciesCount) throw new ArgumentException($"Encounter species {slot.Species} is outside the composed species table.");
                    int start = index * mon.Size;
                    Write(slots, start + mon["species"].Offset, species, mon["species"].Size);
                    Write(slots, start + mon["minLevel"].Offset, slot.MinLevel, mon["minLevel"].Size);
                    Write(slots, start + mon["maxLevel"].Offset, slot.MaxLevel, mon["maxLevel"].Size);
                }
                uint mons = Publish(slots);
                byte[] record = new byte[info.Size];
                Write(record, info["wildPokemon"].Offset, mons, info["wildPokemon"].Size);
                Write(record, info["encounterRate"].Offset, table.EncounterRate, info["encounterRate"].Size);
                pointer = Publish(record);
            }
            int field = checked(header["encounterTypes"].Offset + (int)PeriodValue(declaration.Period) * types.Size + types[AreaField(declaration.Area)].Offset);
            foreach (var row in mapRows) Write(row, field, pointer, types[AreaField(declaration.Area)].Size);
        }
        byte[] sentinel = new byte[header.Size]; Write(sentinel, header["mapId"].Offset, Named("MAP_UNDEFINED"), header["mapId"].Size); rows.Add(sentinel);
        uint published = Publish(rows.SelectMany(row => row).ToArray());
        Guest.Machine.Relocations.Move(Symbol, published, Owner);
        s_publishedAddress = published;
    }
    private static uint Publish(byte[] bytes)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(bytes.Length, Owner, 4);
        if (!Guest.Machine.NativeMemory.TryGetSpan(address, bytes.Length, out var span)) throw new InvalidOperationException("Native encounter allocation was not mapped.");
        bytes.CopyTo(span); return address;
    }
    private static uint ReadWord(byte[] bytes, int offset) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
    private static void Write(byte[] bytes, int offset, uint value, int width)
    {
        for (int b = 0; b < width; b++) bytes[offset + b] = (byte)(value >> (b * 8));
    }
}

public sealed partial class ExpansionGame
{
    private GameTimeEncounters? _timeEncounters;
    /// <summary>Clock-based encounter definitions, independent controls and effective native queries.</summary>
    public GameTimeEncounters TimeEncounters => CreateOnce(ref _timeEncounters, () => new GameTimeEncounters(this));
}
