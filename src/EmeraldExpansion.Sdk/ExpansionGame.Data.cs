using EmeraldExpansion.Sdk.Data;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private DataContext? _data;
    private DataTable<SpeciesInfo>? _species;
    private DataTable<MoveInfo>? _moves;
    private DataTable<ItemInfo>? _items;
    private DataTable<AbilityInfo>? _abilities;
    private DataTable<TypeInfo>? _types;
    private TypeChart? _typeChart;
    private DataTable<NatureInfo>? _natures;
    private TrainerTable? _trainers;
    private WildEncounterTable? _wildEncounters;
    private DataTable<BattleMoveEffectInfo>? _battleMoveEffects;

    /// <summary>
    /// The build's species, <c>gSpeciesInfo</c>, by <c>SPECIES_</c> id or name: base stats, types, abilities, the name the game
    /// shows, the level-up learnset and evolutions. Ids run from <c>SPECIES_NONE</c> to <c>NUM_SPECIES</c>; the build leaves some
    /// out (<see cref="SpeciesInfo.IsEnabled"/>).
    /// </summary>
    /// <example>
    /// <code>
    /// var mudkip = game.Species["SPECIES_MUDKIP"];
    /// foreach (var move in mudkip.LevelUpLearnset)
    /// {
    ///     mod.Log.Info($"Lv{move.Level}: {game.Moves[move.Move].Name}");
    /// }
    /// </code>
    /// </example>
    public DataTable<SpeciesInfo> Species => CreateOnce(ref _species,
        () => DataTable<SpeciesInfo>.Create(DataContext, "gSpeciesInfo", Ids.Species, (id, address) => new SpeciesInfo(DataContext, id, address)));

    /// <summary>The build's moves, <c>gMovesInfo</c>, by <c>MOVE_</c> id or name, Z-Moves and Max Moves included.</summary>
    public DataTable<MoveInfo> Moves => CreateOnce(ref _moves,
        () => DataTable<MoveInfo>.Create(DataContext, "gMovesInfo", Ids.Moves, (id, address) => new MoveInfo(DataContext, id, address)));

    /// <summary>The build's items, <c>gItemsInfo</c>, by <c>ITEM_</c> id or name.</summary>
    public DataTable<ItemInfo> Items => CreateOnce(ref _items,
        () => DataTable<ItemInfo>.Create(DataContext, "gItemsInfo", Ids.Items, (id, address) => new ItemInfo(DataContext, id, address)));

    /// <summary>The build's abilities, <c>gAbilitiesInfo</c>, by <c>ABILITY_</c> id or name.</summary>
    public DataTable<AbilityInfo> Abilities => CreateOnce(ref _abilities,
        () => DataTable<AbilityInfo>.Create(DataContext, "gAbilitiesInfo", Ids.Abilities, (id, address) => new AbilityInfo(DataContext, id, address)));

    /// <summary>The build's types, <c>gTypesInfo</c>, by <c>TYPE_</c> id or name. See <see cref="TypeEffectiveness(int, int)"/> for the type chart.</summary>
    public DataTable<TypeInfo> Types => CreateOnce(ref _types,
        () => DataTable<TypeInfo>.Create(DataContext, "gTypesInfo", Ids.Types, (id, address) => new TypeInfo(DataContext, id, address)));

    /// <summary>The build's natures, <c>gNaturesInfo</c>, by <c>NATURE_</c> id or name.</summary>
    public DataTable<NatureInfo> Natures => CreateOnce(ref _natures,
        () => DataTable<NatureInfo>.Create(DataContext, "gNaturesInfo", Ids.Natures, (id, address) => new NatureInfo(DataContext, id, address)));

    /// <summary>
    /// The build's Hoenn trainers and their parties, as the <c>DIFFICULTY_NORMAL</c> row of <c>gTrainers</c> has them. The ADMG
    /// Kanto trainers are not here.
    /// </summary>
    public TrainerTable Trainers => CreateOnce(ref _trainers, () => new TrainerTable(DataContext));

    /// <summary>The build's wild Pokémon by map, <c>gWildMonHeaders</c>.</summary>
    public WildEncounterTable WildEncounters => CreateOnce(ref _wildEncounters, () => new WildEncounterTable(DataContext));

    /// <summary>
    /// The build's battle move effects, <c>gBattleMoveEffects</c>, by the effect id a move carries (<see cref="MoveInfo.Effect"/>).
    /// The layout has no names for effect ids.
    /// </summary>
    public DataTable<BattleMoveEffectInfo> BattleMoveEffects => CreateOnce(ref _battleMoveEffects,
        () => DataTable<BattleMoveEffectInfo>.Create(DataContext, "gBattleMoveEffects", null, (id, address) => new BattleMoveEffectInfo(id, address)));

    internal DataContext DataContext => CreateOnce(ref _data, () =>
    {
        // Every table checks the data capability first: the table symbols and the members the typed entries read, with their API types
        RequireCapability(Capabilities.Data);
        return new DataContext(this);
    });

    private TypeChart TypeChart => CreateOnce(ref _typeChart, () => new TypeChart(DataContext));

    /// <summary>
    /// How effective a move of <paramref name="attackingType"/> is against a Pokémon of <paramref name="defendingType"/>, from
    /// the game's type chart (<c>gTypeEffectivenessTable[attacker][defender]</c>): 0, 0.5, 1 or 2 for the standard types. The
    /// chart is the one battles read when Inverse Battle is off; abilities, items and the like are not taken into account.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A type is not in the chart: <c>NUMBER_OF_MON_TYPES</c> types from 0, and the types mods added once the content is composed.
    /// </exception>
    public double TypeEffectiveness(int attackingType, int defendingType) => TypeChart.Multiplier(attackingType, defendingType);

    /// <summary>The type chart's multiplier for two <c>TYPE_</c> names, like <c>TypeEffectiveness("TYPE_FIRE", "TYPE_GRASS")</c>.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such type name.</exception>
    public double TypeEffectiveness(string attackingType, string defendingType)
    {
        ArgumentNullException.ThrowIfNull(attackingType);
        ArgumentNullException.ThrowIfNull(defendingType);
        return TypeEffectiveness(Ids.Types[attackingType], Ids.Types[defendingType]);
    }
}
