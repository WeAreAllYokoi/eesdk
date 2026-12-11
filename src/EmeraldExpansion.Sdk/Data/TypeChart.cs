using System.Globalization;
using EmeraldExpansion.Sdk.Content;

namespace EmeraldExpansion.Sdk.Data;

/// <summary>One type of the build, <c>gTypesInfo[id]</c>, read from the cartridge in place.</summary>
public readonly struct TypeInfo
{
    private readonly DataContext _data;

    internal TypeInfo(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The type id (<c>TYPE_NORMAL</c> is 1).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct TypeInfo</c>.</summary>
    public TypeInfoView View => new(Address);

    /// <summary>The build's name for the id, like <c>TYPE_FIRE</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Types.NameOf(Id);

    /// <summary>The name the game shows, decoded from the game's character encoding.</summary>
    public string Name => _data.InlineText(_data.Field("TypeInfo", "name"), Address);

    /// <summary>The type's Z-Move, a <c>MOVE_</c> id.</summary>
    public int ZMove => checked((int)View.ZMove);

    /// <summary>The type's Max Move, a <c>MOVE_</c> id.</summary>
    public int MaxMove => checked((int)View.MaxMove);

    /// <summary>The damage category moves of this type had before the physical/special split.</summary>
    public int DamageCategory => View.DamageCategory;

    /// <summary>Whether it is one of the special-case types (<c>isSpecialCaseType</c>).</summary>
    public bool IsSpecialCaseType => View.IsSpecialCaseType != 0;

    /// <summary>Whether Hidden Power can be this type.</summary>
    public bool IsHiddenPowerType => View.IsHiddenPowerType != 0;

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(CultureInfo.InvariantCulture)} at 0x{Address:X8}";
}

/// <summary>
/// <c>gTypeEffectivenessTable[attacker][defender]</c>: the multiplier of one attacking type against one defending type, stored as
/// unsigned 4.12 fixed point (<c>uq4_12_t</c>, so 4096 is 1x).
/// </summary>
internal sealed class TypeChart
{
    private const string Symbol = "gTypeEffectivenessTable";

    // uq4_12_t (include/fpmath.h): 12 fraction bits
    private const double FixedPointOne = 1 << 12;

    private readonly uint _address;
    private readonly int _types;
    private readonly int _elementSize;

    public TypeChart(DataContext data)
    {
        var table = data.Layout.Table(Symbol);
        if (table.Dimensions is not [var attackers, var defenders] || attackers != defenders || table.Element is not ("u32" or "u16"))
        {
            throw new InvalidDataException($"{Symbol} is not a square table of fixed-point values in the {data.Layout.Identity.GameId} layout.");
        }

        _address = data.Game.Symbols.Address(Symbol);
        _types = attackers;
        _elementSize = table.Element == "u32" ? 4 : 2;
    }

    public double Multiplier(int attackingType, int defendingType) => Raw(attackingType, defendingType) / FixedPointOne;

    public uint Raw(int attackingType, int defendingType)
    {
        // Read at each query: composing content that adds types moves the table and widens it to every type
        var (address, types) = Current();
        CheckType(attackingType, nameof(attackingType), types);
        CheckType(defendingType, nameof(defendingType), types);
        uint element = address + (uint)((attackingType * types + defendingType) * _elementSize);
        return _elementSize == 4 ? Guest.Memory.Peek<uint>(element) : Guest.Memory.Peek<ushort>(element);
    }

    private (uint Address, int Types) Current()
    {
        if (!Guest.Machine.Relocations.Contains(Symbol) || Guest.Machine.Relocations.AddressOf(Symbol) is var moved && moved == Guest.Machine.Relocations.OriginalOf(Symbol).Address)
        {
            return (_address, _types);
        }

        // Moved by the content registry, square in the composed type count
        uint count = SdkHost.Registry?.Report?.Counts.GetValueOrDefault(ExpansionContent.Types)
            ?? throw new InvalidOperationException($"{Symbol} has moved, but no composed type count says how wide it is now.");
        return (moved, checked((int)count));
    }

    private static void CheckType(int type, string name, int types)
    {
        if ((uint)type >= (uint)types)
        {
            throw new ArgumentOutOfRangeException(name, type, $"{Symbol} covers types 0 to {types - 1}.");
        }
    }
}
