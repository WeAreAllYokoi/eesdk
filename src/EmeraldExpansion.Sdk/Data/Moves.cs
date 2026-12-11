namespace EmeraldExpansion.Sdk.Data;

/// <summary>
/// One move of the build, <c>gMovesInfo[id]</c>, read from the cartridge in place. The members mods use most are here; every
/// member of the C struct, flags and battle arguments included, is on <see cref="View"/>.
/// </summary>
public readonly struct MoveInfo
{
    private readonly DataContext _data;

    internal MoveInfo(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The move id (<c>MOVE_POUND</c> is 1).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct MoveInfo</c>.</summary>
    public MoveInfoView View => new(Address);

    /// <summary>The build's name for the id, like <c>MOVE_TACKLE</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Moves.NameOf(Id);

    /// <summary>The name the game shows, decoded from the game's character encoding; null when the move has none.</summary>
    public string? Name => _data.PointedText(View.Name);

    /// <summary>The battle effect, an index into <see cref="ExpansionGame.BattleMoveEffects"/>.</summary>
    public int Effect => checked((int)View.Effect);

    /// <summary>The type, a <c>TYPE_</c> id.</summary>
    public int Type => checked((int)View.Type);

    /// <summary>The damage category: <c>DAMAGE_CATEGORY_PHYSICAL</c>, <c>_SPECIAL</c> or <c>_STATUS</c>.</summary>
    public int Category => View.Category;

    /// <summary>The base power; 0 for status moves.</summary>
    public int Power => View.Power;

    /// <summary>The accuracy in percent; 0 never misses.</summary>
    public int Accuracy => View.Accuracy;

    /// <summary>Which battlers it targets: a <c>TARGET_*</c> value of the build's <c>enum MoveTarget</c>.</summary>
    public int Target => View.Target;

    /// <summary>Base PP.</summary>
    public int Pp => View.Pp;

    /// <summary>Priority, -7 to 7 (a signed 4-bit field).</summary>
    public int Priority => View.Priority;

    /// <summary>How many times it strikes, for fixed multi-strike moves.</summary>
    public int StrikeCount => View.StrikeCount;

    /// <summary>The critical-hit stage it adds.</summary>
    public int CriticalHitStage => View.CriticalHitStage;

    /// <summary>Whether it makes contact.</summary>
    public bool MakesContact => View.MakesContact;

    /// <summary>How many additional effects it has (<c>numAdditionalEffects</c>).</summary>
    public int AdditionalEffectCount => View.NumAdditionalEffects;

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(System.Globalization.CultureInfo.InvariantCulture)} at 0x{Address:X8}";
}

/// <summary>
/// One battle move effect of the build, <c>gBattleMoveEffects[id]</c>: a 6-byte entry with the effect's battle script and its
/// flags. The layout has no names for effect ids, so index it by the number a move's <see cref="MoveInfo.Effect"/> holds.
/// </summary>
public readonly struct BattleMoveEffectInfo
{
    internal BattleMoveEffectInfo(int id, uint address)
    {
        Id = id;
        Address = address;
    }

    /// <summary>The effect id (<c>enum BattleMoveEffects</c>).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct BattleMoveEffect</c>.</summary>
    public BattleMoveEffectView View => new(Address);

    /// <summary>The battle script the effect runs, a guest address.</summary>
    public uint BattleScript => View.BattleScript;

    /// <summary>The Battle TV score (3 bits).</summary>
    public int BattleTvScore => View.BattleTvScore;

    /// <summary>The Battle Factory style (4 bits).</summary>
    public int BattleFactoryStyle => View.BattleFactoryStyle;

    /// <summary>Whether the AI favours Encore after it.</summary>
    public bool EncourageEncore => View.EncourageEncore != 0;

    /// <summary>Whether the effect takes two turns.</summary>
    public bool IsTwoTurnEffect => View.TwoTurnEffect != 0;

    /// <summary>Whether the user is semi-invulnerable while charging.</summary>
    public bool IsSemiInvulnerableEffect => View.SemiInvulnerableEffect != 0;

    /// <summary>Whether it uses the protect counter.</summary>
    public bool UsesProtectCounter => View.UsesProtectCounter != 0;

    /// <inheritdoc/>
    public override string ToString() => $"battle move effect {Id} at 0x{Address:X8}";
}
