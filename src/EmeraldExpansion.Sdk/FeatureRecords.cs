using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>Inputs to the native form-change decision. IDs use the running target's full-width registries.</summary>
public sealed record FormChangeQuery
{
    /// <summary>
    /// The trigger to decide for, as its <c>FORM_CHANGE_*</c> number. Only the species' rows with this trigger are
    /// considered.
    /// </summary>
    public ushort Method { get; init; }
    /// <summary>The Pokémon's current species. Rows whose target is this species are skipped.</summary>
    public uint Species { get; init; }
    /// <summary>The item being used on the Pokémon, for <c>ITEM_USE</c> and <c>ITEM_USE_MULTICHOICE</c>.</summary>
    public uint PartyItemUsed { get; init; }
    /// <summary>The multichoice entry picked, counting from 0, for <c>ITEM_USE_MULTICHOICE</c>.</summary>
    public ushort MultichoiceSelection { get; init; }
    /// <summary>The item the Pokémon holds, for the triggers that check one, such as <c>ITEM_HOLD</c>.</summary>
    public uint HeldItem { get; init; }
    /// <summary>The Pokémon's ability, for the triggers that check one.</summary>
    public uint Ability { get; init; }
    /// <summary>
    /// Copied into the record's <c>learnedMove</c> field. This build's form-change decision doesn't read it; the
    /// <c>MOVE</c> trigger looks at <see cref="Moves"/> instead.
    /// </summary>
    public uint LearnedMove { get; init; }
    /// <summary>The Pokémon's status bits, for <c>STATUS</c> and the status check of <c>ITEM_USE</c>.</summary>
    public uint Status { get; init; }
    /// <summary>
    /// The Pokémon's moves, for the <c>MOVE</c> and <c>BATTLE_MEGA_EVOLUTION_MOVE</c> triggers. It must have exactly as many entries as the build has move slots
    /// (4), or the query throws.
    /// </summary>
    public IReadOnlyList<uint> Moves { get; init; } = new uint[4];
    /// <summary>Current HP, for the HP-percentage triggers.</summary>
    public ushort Hp { get; init; }
    /// <summary>Max HP, for the HP-percentage triggers.</summary>
    public ushort MaxHp { get; init; }
    /// <summary>Whether the Pokémon has the Gigantamax factor, for <c>BATTLE_GIGANTAMAX</c>.</summary>
    public bool GigantamaxFactor { get; init; }
    /// <summary>The Pokémon's Tera type, for <c>BATTLE_TERASTALLIZATION</c>.</summary>
    public uint TeraType { get; init; }
    /// <summary>
    /// The Pokémon's level, for the minimum level of <c>BATTLE_HP_PERCENT_TURN_END</c> and <c>BATTLE_HP_PERCENT_SEND_OUT</c>.
    /// The record keeps 7 bits, so the query throws above 127.
    /// </summary>
    public byte Level { get; init; }
}

/// <summary>A copied static outbreak definition. Querying it does not start an outbreak or alter saved state.</summary>
public sealed record StaticOutbreak(uint Species, IReadOnlyList<uint> Moves, byte Level, byte Probability, byte Duration, uint Location);

/// <summary>Native record queries through measured layouts and pointer adapters, inside an existing guest context.</summary>
public sealed class GameFeatureRecords
{
    private readonly ExpansionGame _game;
    internal GameFeatureRecords(ExpansionGame game) => _game = game;

    /// <summary>The native pointer adapter and scalar fields the form query marshals.</summary>
    public static Requirements FormChangeRequirements { get; } = Requirements.Create(
        functions: ["ADMG_GetFormChangeTargetSpecies(ptr)->u32"],
        fields: ["FormChangeContext.method:u16", "FormChangeContext.currentSpecies:u32", "FormChangeContext.partyItemUsed:u32",
            "FormChangeContext.multichoiceSelection:u16", "FormChangeContext.heldItem:u32", "FormChangeContext.ability:u32",
            "FormChangeContext.learnedMove:u32", "FormChangeContext.status:u32", "FormChangeContext.moves:u32[]",
            "FormChangeContext.hp:u16", "FormChangeContext.maxHP:u16", "FormChangeContext.gmaxFactor:u8",
            "FormChangeContext.teraType:u32", "FormChangeContext.level:u8"]);

    /// <summary>The native pointer adapter and fields read from a copied outbreak definition.</summary>
    public static Requirements OutbreakRequirements { get; } = Requirements.Create(
        functions: ["ADMG_CopyStaticOutbreak(u32,ptr)->u32"],
        fields: ["MassOutbreak.species:u32", "MassOutbreak.moves:u32[]", "MassOutbreak.level:u8", "MassOutbreak.probability:u8",
            "MassOutbreak.duration:u8", "MassOutbreak.location:u32"]);

    /// <summary>Ask the native form rules for their target species; this does not apply the form or change a Pokémon.</summary>
    public uint FormChangeTarget(GuestContext context, FormChangeQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        _game.Validator.Require(FormChangeRequirements, "form-change record query");
        var layout = _game.Layout.Descriptor.Struct("FormChangeContext");
        var bytes = new byte[layout.Size];
        void Set(string field, uint value, int index = 0) => RecordWords.Set(layout, bytes, field, value, index);
        Set("method", query.Method);
        Set("currentSpecies", query.Species);
        Set("partyItemUsed", query.PartyItemUsed);
        Set("multichoiceSelection", query.MultichoiceSelection);
        Set("heldItem", query.HeldItem);
        Set("ability", query.Ability);
        Set("learnedMove", query.LearnedMove);
        Set("status", query.Status);
        ArgumentNullException.ThrowIfNull(query.Moves);
        if (query.Moves.Count != layout["moves"].Dimensions.Aggregate(1, (a, b) => checked(a * b)))
            throw new ArgumentException("Supply exactly the target's declared number of move slots.", nameof(query));
        for (int i = 0; i < query.Moves.Count; i++) Set("moves", query.Moves[i], i);
        Set("hp", query.Hp);
        Set("maxHP", query.MaxHp);
        Set("gmaxFactor", query.GigantamaxFactor ? 1u : 0u);
        Set("teraType", query.TeraType);
        Set("level", query.Level);
        uint pointer = context.Reserve(bytes.Length);
        for (int i = 0; i < bytes.Length; i++) Guest.Memory.Write8(pointer + (uint)i, bytes[i]);
        return _game.Functions.Call(context, "ADMG_GetFormChangeTargetSpecies", pointer);
    }

    /// <summary>Copy one outbreak definition, or return null for an unavailable index. No output view escapes guest stack storage.</summary>
    public StaticOutbreak? StaticOutbreak(GuestContext context, uint index)
    {
        _game.Validator.Require(OutbreakRequirements, "static outbreak record query");
        var layout = _game.Layout.Descriptor.Struct("MassOutbreak");
        uint pointer = context.Reserve(layout.Size);
        uint result = _game.Functions.Call(context, "ADMG_CopyStaticOutbreak", index, pointer);
        if (result == 0) return null;
        if (result != 1) throw new InvalidDataException($"Native outbreak copy returned invalid result {result}.");
        uint Read(string field) => layout.Access(field).ReadUInt(pointer);
        var moves = layout.Access("moves");
        int count = layout["moves"].Dimensions.Aggregate(1, (a, b) => checked(a * b));
        return new StaticOutbreak(Read("species"), Array.AsReadOnly(Enumerable.Range(0, count).Select(i => moves.ReadElement(pointer, i)).ToArray()),
            checked((byte)Read("level")), checked((byte)Read("probability")), checked((byte)Read("duration")), Read("location"));
    }
}

internal static class RecordWords
{
    // Only unsigned integer/enum fields needed by these records. Refuse a changed target instead of truncating or treating a pointer as an ID.
    internal static void Set(StructLayout layout, byte[] bytes, string name, uint value, int index = 0)
    {
        var field = layout[name];
        int width = field.Size, offset = field.Offset, bits = field.IsBitField ? field.BitCount : width * 8;
        int shift = field.IsBitField ? field.BitShift : 0;
        bool signed = field.IsSigned;
        if (field.Kind == FieldKind.Array && field.Element is { } element && !field.IsBitField)
        {
            int count = field.Dimensions.Aggregate(1, (a, b) => checked(a * b));
            if ((uint)index >= (uint)count) throw new ArgumentOutOfRangeException(nameof(index));
            if (element.Kind is not (FieldKind.UInt or FieldKind.Enum or FieldKind.Bool)) throw new InvalidDataException($"{layout.Name}.{name} is not an unsigned scalar array.");
            width = element.Size;
            offset = checked(offset + index * width);
            bits = width * 8;
            signed = element.IsSigned;
        }
        else if (index != 0 || field.Kind is not (FieldKind.UInt or FieldKind.Enum or FieldKind.Bool))
            throw new InvalidDataException($"{layout.Name}.{name} is not an unsigned scalar.");
        if (signed || width is not (1 or 2 or 4) || bits is < 1 or > 32 || shift < 0 || bits + shift > width * 8)
            throw new InvalidDataException($"{layout.Name}.{name} has an unsupported scalar layout.");
        if (bits < 32 && value >= (1u << bits)) throw new ArgumentOutOfRangeException(nameof(value), value, $"{layout.Name}.{name} holds {bits} bits.");
        uint word = 0;
        for (int i = 0; i < width; i++) word |= (uint)bytes[offset + i] << (8 * i);
        uint mask = (bits == 32 ? uint.MaxValue : (1u << bits) - 1) << shift;
        word = (word & ~mask) | ((value << shift) & mask);
        for (int i = 0; i < width; i++) bytes[offset + i] = (byte)(word >> (8 * i));
    }
}

public sealed partial class ExpansionGame
{
    private GameFeatureRecords? _featureRecords;
    /// <summary>Form and outbreak record queries; each operation checks its own native adapter and measured record.</summary>
    public GameFeatureRecords FeatureRecords => CreateOnce(ref _featureRecords, () => new GameFeatureRecords(this));
}
