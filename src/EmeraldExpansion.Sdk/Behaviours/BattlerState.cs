using EmeraldExpansion.Sdk.Data;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Behaviours;

/// <summary>The game's battle stats, as indices of <see cref="BattlerState.StatStage"/> (the build's <c>enum Stat</c>).</summary>
public enum BattleStat
{
    /// <summary><c>STAT_HP</c>.</summary>
    Hp,

    /// <summary><c>STAT_ATK</c>.</summary>
    Attack,

    /// <summary><c>STAT_DEF</c>.</summary>
    Defense,

    /// <summary><c>STAT_SPEED</c>.</summary>
    Speed,

    /// <summary><c>STAT_SPATK</c>.</summary>
    SpAttack,

    /// <summary><c>STAT_SPDEF</c>.</summary>
    SpDefense,

    /// <summary><c>STAT_ACC</c>.</summary>
    Accuracy,

    /// <summary><c>STAT_EVASION</c>.</summary>
    Evasion,
}

/// <summary>
/// One battler (<c>gBattleMons[i]</c>, a <c>struct BattlePokemon</c>), read in place and changed in place for behaviour
/// providers. Reads and writes cost the game no cycles (<see cref="IGuestMemory.Peek{T}"/>, <see cref="IGuestMemory.Poke{T}"/>), so a
/// provider that changes a battler and then throws is undone exactly. Get one with <see cref="Battle.Battler"/>.
/// </summary>
/// <param name="address">Where the battler is.</param>
public readonly struct BattlerState(uint address)
{
    /// <summary>Where the battler is.</summary>
    public uint Address { get; } = address;

    /// <summary>Its species.</summary>
    public uint Species => BattleLayout.Current.Species.ReadUInt(Address);

    /// <summary>Its ability as the battle has it now.</summary>
    public uint Ability => BattleLayout.Current.Ability.ReadUInt(Address);

    /// <summary>Its held item.</summary>
    public uint Item => BattleLayout.Current.Item.ReadUInt(Address);

    /// <summary>Its HP.</summary>
    public int Hp => (int)BattleLayout.Current.Hp.ReadUInt(Address);

    /// <summary>Its maximum HP.</summary>
    public int MaxHp => (int)BattleLayout.Current.MaxHp.ReadUInt(Address);

    /// <summary>Its level.</summary>
    public int Level => (int)BattleLayout.Current.Level.ReadUInt(Address);

    /// <summary>The move in a slot (0-3).</summary>
    public uint Move(int index) => BattleLayout.Current.Moves.ReadElement(Address, index);

    /// <summary>A stat stage, from 0 to 12; 6 is unchanged (<c>DEFAULT_STAT_STAGE</c>).</summary>
    public int StatStage(BattleStat stat) => BattleLayout.Current.StatStages.ReadElementInt(Address, (int)stat);

    /// <summary>Sets a stat stage, kept between 0 and 12 (<c>MAX_STAT_STAGE</c>).</summary>
    public void SetStatStage(BattleStat stat, int stage) =>
        Guest.Memory.Poke<sbyte>(BattleLayout.Current.StatStages.ElementAddress(Address, (int)stat)) = (sbyte)Math.Clamp(stage, 0, 12);

    /// <summary>Sets its HP, kept between 0 and its maximum.</summary>
    public void SetHp(int hp) => Guest.Memory.Poke<ushort>(BattleLayout.Current.Hp.AddressIn(Address)) = (ushort)Math.Clamp(hp, 0, MaxHp);
}

/// <summary>The battle's battlers, for behaviour providers.</summary>
public static class Battle
{
    /// <summary>Battler <paramref name="index"/> (0-3) as it is now.</summary>
    /// <exception cref="InvalidOperationException">Behaviours are not installed for this build (it has no battle layout).</exception>
    public static BattlerState Battler(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, 3);
        var layout = BattleLayout.Current;
        return new BattlerState(layout.BattleMons + (uint)(index * layout.BattlerBytes));
    }
}

/// <summary>Where the battle state the behaviours read lives in the running build, from its descriptor.</summary>
internal sealed class BattleLayout
{
    private static BattleLayout? s_current;

    private BattleLayout(GameApiDescriptor descriptor, uint battleMons)
    {
        BattleMons = battleMons;
        BattlerBytes = descriptor.Struct("BattlePokemon").Size;
        Species = descriptor.Access("BattlePokemon", "species");
        Ability = descriptor.Access("BattlePokemon", "ability");
        Item = descriptor.Access("BattlePokemon", "item");
        Hp = descriptor.Access("BattlePokemon", "hp");
        MaxHp = descriptor.Access("BattlePokemon", "maxHP");
        Level = descriptor.Access("BattlePokemon", "level");
        Moves = descriptor.Access("BattlePokemon", "moves");
        StatStages = descriptor.Access("BattlePokemon", "statStages");
        CalcAttacker = descriptor.Access("BattleCalcValues", "battlerAtk");
        CalcDefender = descriptor.Access("BattleCalcValues", "battlerDef");
        CalcMove = descriptor.Access("BattleCalcValues", "move");
        AiScore = descriptor.Access("AiThinkingStruct", "score");
        DamageAttacker = descriptor.Access("DamageContext", "battlerAtk");
        DamageDefender = descriptor.Access("DamageContext", "battlerDef");
        DamageMove = descriptor.Access("DamageContext", "move");
        DamageMoveType = descriptor.Access("DamageContext", "moveType");
        DamageIsCrit = descriptor.Access("DamageContext", "isCrit");
        DamageAiCalc = descriptor.Access("DamageContext", "aiCalc");
    }

    public static BattleLayout Current => s_current
        ?? throw new InvalidOperationException("Behaviours are not installed for this build: it has no battle layout in its descriptor.");

    public uint BattleMons { get; }

    public int BattlerBytes { get; }

    public FieldAccess Species { get; }

    public FieldAccess Ability { get; }

    public FieldAccess Item { get; }

    public FieldAccess Hp { get; }

    public FieldAccess MaxHp { get; }

    public FieldAccess Level { get; }

    public FieldAccess Moves { get; }

    public FieldAccess StatStages { get; }

    public FieldAccess CalcAttacker { get; }

    public FieldAccess CalcDefender { get; }

    public FieldAccess CalcMove { get; }

    public FieldAccess AiScore { get; }

    public FieldAccess DamageAttacker { get; }

    public FieldAccess DamageDefender { get; }

    public FieldAccess DamageMove { get; }

    public FieldAccess DamageMoveType { get; }

    public FieldAccess DamageIsCrit { get; }

    public FieldAccess DamageAiCalc { get; }

    /// <summary>A <c>struct DamageContext</c> as a query.</summary>
    public DamageQuery DamageQueryAt(uint context, bool forAi) => new((int)DamageAttacker.ReadUInt(context), (int)DamageDefender.ReadUInt(context),
        DamageMove.ReadUInt(context), DamageMoveType.ReadUInt(context), DamageIsCrit.ReadUInt(context) != 0, forAi || DamageAiCalc.ReadUInt(context) != 0);

    /// <summary>Binds the layout of a build whose descriptor has the battle structs.</summary>
    /// <exception cref="KeyNotFoundException">The descriptor lacks a struct or member the behaviours read.</exception>
    public static void Bind(GameApiDescriptor descriptor, uint battleMons) => s_current = new BattleLayout(descriptor, battleMons);
}

/// <summary>Evolution rows of a species (<c>gSpeciesInfo[species].evolutions</c>), read from wherever the registry placed the table.</summary>
internal sealed class SpeciesEvolutions
{
    private readonly FieldAccess _evolutions;
    private readonly int _rowBytes;
    private readonly int _evolutionBytes;
    private readonly uint _end;
    private readonly uint _fixedTable;
    private readonly FieldAccess _param;
    private readonly FieldAccess _target;
    private readonly FieldAccess? _params;

    private SpeciesEvolutions(GameApiDescriptor descriptor, FieldAccess evolutions, int rowBytes, int evolutionBytes, uint end, uint fixedTable)
    {
        (_evolutions, _rowBytes, _evolutionBytes, _end, _fixedTable) = (evolutions, rowBytes, evolutionBytes, end, fixedTable);
        _param = descriptor.Access("Evolution", "param");
        _target = descriptor.Access("Evolution", "targetSpecies");
        _params = descriptor.Struct("Evolution").TryGetField("params", out _) ? descriptor.Access("Evolution", "params") : null;
    }

    public static SpeciesEvolutions? TryCreate(GameApiDescriptor descriptor, IGameSymbols symbols)
    {
        if (!descriptor.Structs.ContainsKey("SpeciesInfo") || !descriptor.Structs.ContainsKey("Evolution"))
        {
            return null;
        }

        uint table = symbols.TryGetAddress("gSpeciesInfo", out uint address) ? address : 0;
        return new SpeciesEvolutions(descriptor, descriptor.Access("SpeciesInfo", "evolutions"), descriptor.Struct("SpeciesInfo").Size, descriptor.Struct("Evolution").Size,
            (uint)descriptor.Constant("EVOLUTIONS_END"), table);
    }

    /// <summary>Each row's method, parameter, target and its additional conditions (<c>params</c>, 0 for none).</summary>
    public IEnumerable<(ushort Method, uint Parameter, uint Target, uint Conditions)> Rows(uint species)
    {
        uint table = Guest.Machine.Relocations.Contains("gSpeciesInfo") ? Guest.Machine.Relocations.AddressOf("gSpeciesInfo") : _fixedTable;
        uint list = table == 0 ? 0 : _evolutions.ReadUInt(table + (species * (uint)_rowBytes));
        for (int i = 0; list != 0 && i < 64; i++)
        {
            uint row = list + (uint)(i * _evolutionBytes);
            if (!Guest.Memory.TryGetSpan(row, _evolutionBytes, out _))
            {
                yield break;
            }

            ushort method = Guest.Memory.Peek<ushort>(row);
            if (method == _end)
            {
                yield break;
            }

            yield return (method, _param.ReadUInt(row), _target.ReadUInt(row), _params?.ReadUInt(row) ?? 0);
        }
    }
}
