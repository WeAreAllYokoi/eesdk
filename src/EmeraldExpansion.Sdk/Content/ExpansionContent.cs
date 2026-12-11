using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Content;

/// <summary>
/// The extensible content of a registry-capable Emerald Expansion build: one <see cref="ContentKind"/> per registry of
/// <c>include/admg_registry.h</c>, with every number taken from the build's descriptor.
/// </summary>
public static class ExpansionContent
{
    /// <summary>Species (<c>gSpeciesInfo</c>).</summary>
    public const string Species = "species";

    /// <summary>Moves (<c>gMovesInfo</c>).</summary>
    public const string Moves = "moves";

    /// <summary>Items (<c>gItemsInfo</c>).</summary>
    public const string Items = "items";

    /// <summary>Abilities (<c>gAbilitiesInfo</c>).</summary>
    public const string Abilities = "abilities";

    /// <summary>Types (<c>gTypesInfo</c> and the type chart).</summary>
    public const string Types = "types";

    /// <summary>Natures (<c>gNaturesInfo</c>).</summary>
    public const string Natures = "natures";

    /// <summary>Trainer classes (<c>gTrainerClasses</c>).</summary>
    public const string TrainerClasses = "trainerClasses";

    /// <summary>Trainer pictures (<c>gTrainerPicInfo</c>).</summary>
    public const string TrainerPics = "trainerPics";

    /// <summary>Trainers: added ones in <c>gADMG_AddedTrainers</c>, one row per difficulty; base ones in <c>gTrainers</c>.</summary>
    public const string Trainers = "trainers";

    /// <summary>National Pokédex numbers. An added species gives its <c>natDexNum</c> one of these.</summary>
    public const string NationalDex = "nationalDex";

    /// <summary>
    /// Move effects (<c>gBattleMoveEffects</c>): what a move does, by its <c>effect</c>. An added one is a row with its own battle
    /// script; a move whose <c>effect</c> is that row's ID uses it (<see cref="Scripts.BattleScriptBuilder"/>).
    /// </summary>
    public const string MoveEffects = "moveEffects";

    /// <summary>
    /// Maps added as mod content (<c>gADMG_AddedMaps</c>, from <c>FIRST_ADDED_MAP</c>): the IDs, kept in the save like every kind's;
    /// <see cref="Maps.GameMaps"/> builds their headers. Base maps keep their <c>MAP_</c> values.
    /// </summary>
    public const string Maps = "maps";

    /// <summary>Layouts added with maps (<c>gADMG_AddedLayouts</c>, from <c>FIRST_ADDED_LAYOUT</c>); base layouts are <c>LAYOUT_</c>.</summary>
    public const string Layouts = "layouts";

    /// <summary>Region map sections (<c>gADMG_AddedMapSections</c>, from <c>FIRST_ADDED_MAPSEC</c>): a location's name, place on a region map and Fly data.</summary>
    public const string MapSections = "mapSections";

    /// <summary>Heal locations (<c>gADMG_AddedHealLocations</c>, from <c>FIRST_ADDED_HEAL_LOCATION</c>): where Fly lands and white-outs return.</summary>
    public const string HealLocations = "healLocations";

    /// <summary>Object-event graphics (<c>gADMG_AddedObjectEventGraphics</c>, from <c>FIRST_ADDED_OBJ_EVENT_GFX</c>); base ones are <c>OBJ_EVENT_GFX_</c>.</summary>
    public const string ObjectEventGraphics = "objectEventGraphics";

    /// <summary>Object-event palettes (<c>gADMG_AddedObjectEventPalettes</c>), whose IDs are their palette tags (from <c>FIRST_ADDED_OBJ_EVENT_PAL_TAG</c>).</summary>
    public const string ObjectEventPalettes = "objectEventPalettes";

    /// <summary>The items and moves mods added, once the content is composed (none before): what decoded Pokémon accept besides the build's own.</summary>
    internal static ADMG101.GameState.AddedIds AddedIds()
    {
        HashSet<int> Of(string kind) => SdkHost.Registry?.Report?.Added.GetValueOrDefault(kind) is { } rows ? [.. rows.Values.Select(id => (int)id)] : [];
        return new ADMG101.GameState.AddedIds(Of(Items), Of(Moves));
    }

    /// <summary>Whether a build has maps, region map sections, heal locations and object-event graphics as content.</summary>
    public static bool HasMapContent(GameApiDescriptor descriptor) =>
        descriptor.Constants.ContainsKey("FIRST_ADDED_MAP") && descriptor.Constants.ContainsKey("FIRST_ADDED_OBJ_EVENT_GFX")
        && descriptor.Structs.ContainsKey("ADMG_AddedMapSection") && descriptor.Structs.ContainsKey("Tileset");

    /// <summary>The type chart's value for a normally effective pair, <c>UQ_4_12(1.0)</c>.</summary>
    public const uint NormalEffectiveness = 1 << 12;

    /// <summary>
    /// Whether a build has content registries: its descriptor has the counts table and where each kind's added IDs start, move
    /// effects included.
    /// </summary>
    public static bool IsRegistryCapable(GameApiDescriptor descriptor) =>
        descriptor.Structs.ContainsKey("ADMG_RegistryCounts") && descriptor.Constants.ContainsKey("FIRST_ADDED_SPECIES")
        && descriptor.Constants.ContainsKey("FIRST_ADDED_MOVE_EFFECT");

    /// <summary>The build's content kinds.</summary>
    /// <exception cref="NotSupportedException">The build has no content registries.</exception>
    public static IReadOnlyList<ContentKind> Kinds(GameApiDescriptor descriptor)
    {
        if (!IsRegistryCapable(descriptor))
        {
            throw new NotSupportedException($"{descriptor.Identity.GameId} has no content registries.");
        }

        uint C(string name) => checked((uint)descriptor.Constant(name));
        int difficulties = checked((int)descriptor.Constant("DIFFICULTY_COUNT"));
        List<ContentKind> map = !HasMapContent(descriptor) ? [] :
        [
            // Kinds whose tables hold pointers (maps, layouts, graphics): the registry gives the IDs and counts, and the map SDK
            // builds the rows they point at and moves the tables (Maps.MapComposer), after the scripts the rows refer to are placed
            new() { Name = Maps, CountField = "addedMaps", FirstAdded = C("FIRST_ADDED_MAP"), AddedRowsOnly = true, Names = "maps" },
            new() { Name = Layouts, CountField = "addedLayouts", FirstAdded = C("FIRST_ADDED_LAYOUT"), AddedRowsOnly = true, Names = "layouts" },
            new()
            {
                Name = MapSections, CountField = "addedMapSections", FirstAdded = C("FIRST_ADDED_MAPSEC"), Table = "gADMG_AddedMapSections",
                RowStruct = "ADMG_AddedMapSection", AddedRowsOnly = true, Names = "mapSections",
            },
            new()
            {
                Name = HealLocations, CountField = "addedHealLocations", FirstAdded = C("FIRST_ADDED_HEAL_LOCATION"), Table = "gADMG_AddedHealLocations",
                RowStruct = "ADMG_AddedHealLocation", AddedRowsOnly = true, Names = "healLocations",
            },
            new() { Name = ObjectEventGraphics, CountField = "addedObjectEventGraphics", FirstAdded = C("FIRST_ADDED_OBJ_EVENT_GFX"), AddedRowsOnly = true, Names = "objectEventGraphics" },
            new()
            {
                Name = ObjectEventPalettes, CountField = "addedObjectEventPalettes", FirstAdded = C("FIRST_ADDED_OBJ_EVENT_PAL_TAG"), Table = "gADMG_AddedObjectEventPalettes",
                RowStruct = "SpritePalette", AddedRowsOnly = true, Names = "objectEventPaletteTags",
            },
        ];
        return
        [
            new() { Name = Species, CountField = "species", FirstAdded = C("FIRST_ADDED_SPECIES"), Table = "gSpeciesInfo", RowStruct = "SpeciesInfo", Names = "species" },
            new() { Name = Moves, CountField = "moves", FirstAdded = C("FIRST_ADDED_MOVE"), Table = "gMovesInfo", RowStruct = "MoveInfo", Names = "moves" },
            new() { Name = Items, CountField = "items", FirstAdded = C("FIRST_ADDED_ITEM"), Table = "gItemsInfo", RowStruct = "ItemInfo", Names = "items" },
            new() { Name = Abilities, CountField = "abilities", FirstAdded = C("FIRST_ADDED_ABILITY"), Table = "gAbilitiesInfo", RowStruct = "AbilityInfo", Names = "abilities" },
            new()
            {
                Name = Types, CountField = "types", FirstAdded = C("FIRST_ADDED_TYPE"), Table = "gTypesInfo", RowStruct = "TypeInfo", Names = "types",
                Matrix = "gTypeEffectivenessTable", MatrixElementSize = 4, MatrixDefault = NormalEffectiveness,
            },
            new() { Name = Natures, CountField = "natures", FirstAdded = C("FIRST_ADDED_NATURE"), Table = "gNaturesInfo", RowStruct = "NatureInfo", Names = "natures" },
            new() { Name = TrainerClasses, CountField = "trainerClasses", FirstAdded = C("FIRST_ADDED_TRAINER_CLASS"), Table = "gTrainerClasses", RowStruct = "TrainerClass", Names = "trainerClasses" },
            new() { Name = TrainerPics, CountField = "trainerPics", FirstAdded = C("FIRST_ADDED_TRAINER_PIC"), Table = "gTrainerPicInfo", RowStruct = "TrainerPicInfo", Names = "trainerPics" },
            new()
            {
                Name = Trainers, CountField = "addedTrainers", FirstAdded = C("FIRST_ADDED_TRAINER"), Table = "gADMG_AddedTrainers", RowStruct = "Trainer", Names = "trainers",
                AddedRowsOnly = true, Copies = difficulties, BaseTable = "gTrainers", BaseTableRows = C("TRAINERS_COUNT"),
                // GetTrainerDifficultyLevel: a difficulty's row with no party is the Normal row
                FallbackCopy = descriptor.TryGetNamedValue("DIFFICULTY_NORMAL", out long normal) ? checked((int)normal) : null,
                IsAbsentCopy = (layout, row) => BitConverter.ToUInt32(row, layout["party"].Offset) == 0,
            },
            new() { Name = NationalDex, CountField = "nationalDex", FirstAdded = C("FIRST_ADDED_NATIONAL_DEX"), Names = "nationalDex" },

            // New rows start from EFFECT_PLACEHOLDER (row 0), whose battle script is the game's own "not done yet"
            new()
            {
                Name = MoveEffects, CountField = "moveEffects", FirstAdded = C("FIRST_ADDED_MOVE_EFFECT"), Table = "gBattleMoveEffects", RowStruct = "BattleMoveEffect",
                Names = "moveEffects", ValidateRow = ValidateTwoTurnMoveEffect,
            },
            .. map,
        ];
    }

    // Build 41's two-turn behaviour follows the effect flags (ADMG_TWO_TURN_EFFECT_FLAGS), so it takes added two-turn and
    // semi-invulnerable effects. The canceler sets the phase only inside its two-turn branch, so a semi-invulnerable effect must also
    // be two-turn
    private static string? ValidateTwoTurnMoveEffect(StructLayout layout, byte[] row, byte[]? before) =>
        Flag(layout, row, "semiInvulnerableEffect") && !Flag(layout, row, "twoTurnEffect")
            ? "it sets semiInvulnerableEffect without twoTurnEffect; the semi-invulnerable phase is the charging turn of a two-turn effect"
            : null;

    private static bool Flag(StructLayout layout, byte[] row, string name)
    {
        var field = layout[name];
        ulong value = 0;
        for (int i = field.Size - 1; i >= 0; i--)
        {
            value = (value << 8) | row[field.Offset + i];
        }

        return field.IsBitField ? ((value >> field.BitShift) & ((1UL << field.BitCount) - 1)) != 0 : value != 0;
    }

    /// <summary>
    /// Installs the content registry of a registry-capable build, before mods load: mods then declare content through
    /// <see cref="ExpansionGame.Content"/>, and the registry composes it when the game starts. Returns null for a build
    /// without registries.
    /// </summary>
    public static IContentRegistry? Install(GameApiDescriptor descriptor, ISaveStore? store, Func<string, byte[]> encodeText)
    {
        if (!IsRegistryCapable(descriptor))
        {
            return null;
        }

        var registry = SdkHost.Context.CreateContentRegistry(descriptor, Kinds(descriptor), encodeText, store);
        SdkHost.Registry = registry;
        return registry;
    }
}
