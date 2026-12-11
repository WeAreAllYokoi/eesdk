namespace EmeraldExpansion.Sdk.Data;

/// <summary>
/// One species of the build, <c>gSpeciesInfo[id]</c>, read from the cartridge in place. The members mods use most are here;
/// every member of the C struct is on <see cref="View"/>.
/// </summary>
public readonly struct SpeciesInfo
{
    private readonly DataContext _data;

    internal SpeciesInfo(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The species id (<c>SPECIES_BULBASAUR</c> is 1).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct SpeciesInfo</c>.</summary>
    public SpeciesInfoView View => new(Address);

    /// <summary>The build's name for the id, like <c>SPECIES_BULBASAUR</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Species.NameOf(Id);

    /// <summary>The name the game shows (<c>speciesName</c>), decoded from the game's character encoding.</summary>
    public string Name => _data.InlineText(_data.Field("SpeciesInfo", "speciesName"), Address);

    /// <summary>
    /// Whether the build has the species: the game's <c>IsSpeciesEnabled</c>, a base HP above 0 or <c>SPECIES_EGG</c>. Species the
    /// build's config leaves out are all zero.
    /// </summary>
    public bool IsEnabled => View.BaseHP > 0 || Id == _data.Constant("SPECIES_EGG");

    /// <summary>Base HP.</summary>
    public int BaseHP => View.BaseHP;

    /// <summary>Base Attack.</summary>
    public int BaseAttack => View.BaseAttack;

    /// <summary>Base Defense.</summary>
    public int BaseDefense => View.BaseDefense;

    /// <summary>Base Speed.</summary>
    public int BaseSpeed => View.BaseSpeed;

    /// <summary>Base Special Attack.</summary>
    public int BaseSpAttack => View.BaseSpAttack;

    /// <summary>Base Special Defense.</summary>
    public int BaseSpDefense => View.BaseSpDefense;

    /// <summary>The first type, a <c>TYPE_</c> id (<see cref="GameIds.Types"/>).</summary>
    public int Type1 => checked((int)View.Types(0));

    /// <summary>The second type; the same as <see cref="Type1"/> for a single-type species.</summary>
    public int Type2 => checked((int)View.Types(1));

    /// <summary>The three ability slots (the last is the hidden ability), <c>ABILITY_</c> ids; 0 is an empty slot.</summary>
    public IReadOnlyList<int> Abilities
    {
        get
        {
            var view = View;
            int slots = _data.Constant("NUM_ABILITY_SLOTS");
            var abilities = new int[slots];
            for (int i = 0; i < slots; i++)
            {
                abilities[i] = checked((int)view.Abilities(i));
            }

            return abilities;
        }
    }

    /// <summary>The species' catch rate, 0 to 255 (one byte of its species info).</summary>
    public int CatchRate => View.CatchRate;

    /// <summary>The base experience yield.</summary>
    public int ExpYield => View.ExpYield;

    /// <summary>The gender ratio: <c>MON_MALE</c> 0, <c>MON_FEMALE</c> 254, <c>MON_GENDERLESS</c> 255, otherwise the female threshold.</summary>
    public int GenderRatio => View.GenderRatio;

    /// <summary>Egg cycles to hatch.</summary>
    public int EggCycles => View.EggCycles;

    /// <summary>The friendship a newly caught one starts with.</summary>
    public int Friendship => View.Friendship;

    /// <summary>The growth rate, an index into the game's experience tables.</summary>
    public int GrowthRate => View.GrowthRate;

    /// <summary>The National Pokédex number.</summary>
    public int NatDexNum => checked((int)View.NatDexNum);

    /// <summary>The cry (<c>cryId</c>, a 16-bit bit field).</summary>
    public int CryId => View.CryId;

    /// <summary>Height in decimetres.</summary>
    public int Height => View.Height;

    /// <summary>Weight in hectograms.</summary>
    public int Weight => View.Weight;

    /// <summary>
    /// The moves it learns by level, in order, up to the game's <c>LEVEL_UP_MOVE_END</c>. Like the game's
    /// <c>GetSpeciesLevelUpLearnset</c>, a species without a learnset of its own gets <c>SPECIES_NONE</c>'s.
    /// </summary>
    /// <exception cref="InvalidDataException">The list has no end marker within <c>MOVES_COUNT_ALL</c> entries.</exception>
    public IReadOnlyList<LearnsetMove> LevelUpLearnset
    {
        get
        {
            uint list = View.LevelUpLearnset;
            if (list == 0)
            {
                list = new SpeciesInfoView(_data.Game.Species.AddressOf(0)).LevelUpLearnset;
            }

            if (list == 0)
            {
                return [];
            }

            return [.. _data.TerminatedList("SpeciesInfo.levelUpLearnset", list, _data.Constant("MOVES_COUNT_ALL"))
                .Select(entry => new LevelUpMoveView(entry))
                .Select(entry => new LearnsetMove(checked((int)entry.Move), entry.Level))];
        }
    }

    /// <summary>
    /// How it evolves, in order, up to the game's <c>EVOLUTIONS_END</c>; empty when it does not. Each evolution carries its extra
    /// conditions, up to <c>CONDITIONS_END</c>.
    /// </summary>
    /// <exception cref="InvalidDataException">A list has no end marker where the layout says it ends.</exception>
    public IReadOnlyList<Evolution> Evolutions
    {
        get
        {
            uint list = View.Evolutions;
            if (list == 0)
            {
                return [];
            }

            var data = _data;
            return [.. data.TerminatedList("SpeciesInfo.evolutions", list, data.Constant("NUM_SPECIES"))
                .Select(entry => new EvolutionView(entry))
                .Select(entry => new Evolution(entry.Method, checked((int)entry.Param), checked((int)entry.TargetSpecies), Conditions(data, entry.Params)))];
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(System.Globalization.CultureInfo.InvariantCulture)} at 0x{Address:X8}";

    private static IReadOnlyList<EvolutionCondition> Conditions(DataContext data, uint list)
    {
        if (list == 0)
        {
            return [];
        }

        return [.. data.TerminatedList("Evolution.params", list, data.Constant("CONDITIONS_END"))
            .Select(entry => new EvolutionParamView(entry))
            .Select(entry => new EvolutionCondition(entry.Condition, checked((int)entry.Arg1), checked((int)entry.Arg2), checked((int)entry.Arg3)))];
    }
}

/// <summary>A move a species learns by level.</summary>
/// <param name="Move">The move, a <c>MOVE_</c> id.</param>
/// <param name="Level">The level it is learned at; 0 is on evolution.</param>
public readonly record struct LearnsetMove(int Move, int Level);

/// <summary>One way a species evolves: <c>struct Evolution</c>.</summary>
/// <param name="Method">The <c>EVO_</c> method.</param>
/// <param name="Param">The method's parameter (a level, an item...).</param>
/// <param name="TargetSpecies">What it evolves into, a <c>SPECIES_</c> id.</param>
/// <param name="Conditions">The extra conditions (<c>params</c>), all of which must hold; empty for none.</param>
public sealed record Evolution(int Method, int Param, int TargetSpecies, IReadOnlyList<EvolutionCondition> Conditions);

/// <summary>An extra condition of an evolution: <c>struct EvolutionParam</c>.</summary>
/// <param name="Condition">The <c>IF_</c> condition.</param>
/// <param name="Arg1">Its first argument.</param>
/// <param name="Arg2">Its second argument.</param>
/// <param name="Arg3">Its third argument.</param>
public readonly record struct EvolutionCondition(int Condition, int Arg1, int Arg2, int Arg3);
