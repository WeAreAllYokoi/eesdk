using System.Globalization;

namespace EmeraldExpansion.Sdk.Data;

/// <summary>One item of the build, <c>gItemsInfo[id]</c>, read from the cartridge in place. Every member is on <see cref="View"/>.</summary>
public readonly struct ItemInfo
{
    private readonly DataContext _data;

    internal ItemInfo(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The item id (<c>ITEM_POTION</c>...).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct ItemInfo</c>.</summary>
    public ItemInfoView View => new(Address);

    /// <summary>The build's name for the id, like <c>ITEM_POTION</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Items.NameOf(Id);

    /// <summary>The name the game shows, decoded from the game's character encoding; null when the item has none.</summary>
    public string? Name => _data.PointedText(View.Name);

    /// <summary>The price in a Poké Mart.</summary>
    public uint Price => View.Price;

    /// <summary>The hold effect (<c>HOLD_EFFECT_</c>).</summary>
    public int HoldEffect => View.HoldEffect;

    /// <summary>The hold effect's parameter.</summary>
    public int HoldEffectParam => View.HoldEffectParam;

    /// <summary>The bag pocket (<c>enum Pocket</c>); <c>POCKETS_COUNT</c> or more cannot go in the bag.</summary>
    public int Pocket => View.Pocket;

    /// <summary>How important it is (2 bits): key items are at least 1.</summary>
    public int Importance => View.Importance;

    /// <summary>Whether using it does not use it up.</summary>
    public bool NotConsumed => View.NotConsumed != 0;

    /// <summary>The item type, which says how the bag uses it.</summary>
    public int Type => View.Type;

    /// <summary>How it is used in battle (<c>EFFECT_ITEM_</c> kinds); 0 when it cannot be.</summary>
    public int BattleUsage => View.BattleUsage;

    /// <summary>A second id some items carry, like a TM's move.</summary>
    public int SecondaryId => View.SecondaryId;

    /// <summary>Fling's power with it.</summary>
    public int FlingPower => View.FlingPower;

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(CultureInfo.InvariantCulture)} at 0x{Address:X8}";
}

/// <summary>One ability of the build, <c>gAbilitiesInfo[id]</c>, read from the cartridge in place.</summary>
public readonly struct AbilityInfo
{
    private readonly DataContext _data;

    internal AbilityInfo(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The ability id (<c>ABILITY_STENCH</c> is 1).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct AbilityInfo</c>.</summary>
    public AbilityInfoView View => new(Address);

    /// <summary>The build's name for the id, like <c>ABILITY_OVERGROW</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Abilities.NameOf(Id);

    /// <summary>The name the game shows, decoded from the game's character encoding.</summary>
    public string Name => _data.InlineText(_data.Field("AbilityInfo", "name"), Address);

    /// <summary>How the AI rates it.</summary>
    public int AiRating => View.AiRating;

    /// <summary>Whether Role Play and the like cannot copy it.</summary>
    public bool CantBeCopied => View.CantBeCopied != 0;

    /// <summary>Whether Skill Swap cannot swap it.</summary>
    public bool CantBeSwapped => View.CantBeSwapped != 0;

    /// <summary>Whether Trace cannot trace it.</summary>
    public bool CantBeTraced => View.CantBeTraced != 0;

    /// <summary>Whether Gastro Acid and the like cannot suppress it.</summary>
    public bool CantBeSuppressed => View.CantBeSuppressed != 0;

    /// <summary>Whether Worry Seed and the like cannot overwrite it.</summary>
    public bool CantBeOverwritten => View.CantBeOverwritten != 0;

    /// <summary>Whether Mold Breaker ignores it.</summary>
    public bool Breakable => View.Breakable != 0;

    /// <summary>Whether Imposter fails against it.</summary>
    public bool FailsOnImposter => View.FailsOnImposter != 0;

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(CultureInfo.InvariantCulture)} at 0x{Address:X8}";
}

/// <summary>One nature of the build, <c>gNaturesInfo[id]</c>, read from the cartridge in place.</summary>
public readonly struct NatureInfo
{
    private readonly DataContext _data;

    internal NatureInfo(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The nature id (<c>NATURE_HARDY</c> is 0).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct NatureInfo</c>.</summary>
    public NatureInfoView View => new(Address);

    /// <summary>The build's name for the id, like <c>NATURE_ADAMANT</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Natures.NameOf(Id);

    /// <summary>The name the game shows, decoded from the game's character encoding.</summary>
    public string? Name => _data.PointedText(View.Name);

    /// <summary>The stat it raises by 10%, a game stat index (<c>STAT_ATK</c> 1 ... <c>STAT_SPDEF</c> 5).</summary>
    public int StatUp => View.StatUp;

    /// <summary>The stat it lowers by 10%.</summary>
    public int StatDown => View.StatDown;

    /// <summary>Whether it changes no stat: it raises and lowers the same one.</summary>
    public bool IsNeutral => StatUp == StatDown;

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(CultureInfo.InvariantCulture)} at 0x{Address:X8}";
}
