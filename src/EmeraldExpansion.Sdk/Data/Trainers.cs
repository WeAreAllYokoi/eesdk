using System.Collections;
using System.Globalization;

namespace EmeraldExpansion.Sdk.Data;

/// <summary>
/// The build's Hoenn trainers, <c>gTrainers[DIFFICULTY_NORMAL][id]</c>: the row the game falls back to for every trainer whose
/// other difficulty has no party of its own (<c>GetTrainerDifficultyLevel</c>). Ids run from <c>TRAINER_NONE</c> to
/// <c>TRAINERS_COUNT - 1</c>. The ADMG Kanto trainers (ids 0x400-0x6FF) live in <c>gADMG_KantoTrainers</c>, which the SDK does
/// not read; asking for one throws <see cref="NotSupportedException"/>. Battle partners (<c>gBattlePartners</c>) are not here either.
/// </summary>
public sealed class TrainerTable : IReadOnlyList<Trainer>
{
    private const string Symbol = "gTrainers";
    private const string KantoSymbol = "gADMG_KantoTrainers";

    // enum DifficultyLevel (include/constants/difficulty.h) is DIFFICULTY_EASY, DIFFICULTY_NORMAL, DIFFICULTY_HARD.
    // Used when the layout doesn't carry DIFFICULTY_NORMAL itself.
    private const int NormalDifficultyInSource = 1;

    private readonly DataContext _data;
    private readonly int _stride;
    private readonly int _kantoFirst;
    private readonly int _kantoLast;
    private readonly uint _symbolAddress;

    internal TrainerTable(DataContext data)
    {
        _data = data;
        var table = data.Layout.Table(Symbol);
        int difficulties = data.Constant("DIFFICULTY_COUNT");
        if (table.Dimensions is not [var rows, var count] || rows != difficulties)
        {
            throw new InvalidDataException($"{Symbol} is not a [DIFFICULTY_COUNT][TRAINERS_COUNT] table in the {data.Layout.Identity.GameId} layout.");
        }

        Difficulty = data.Layout.Constants.TryGetValue("DIFFICULTY_NORMAL", out long normal) ? checked((int)normal) : NormalDifficultyInSource;
        if (Difficulty < 0 || Difficulty >= difficulties)
        {
            throw new InvalidDataException($"DIFFICULTY_NORMAL ({Difficulty}) is not a row of {Symbol}.");
        }

        Count = count;
        _stride = data.Layout.Struct(table.Element
            ?? throw new InvalidDataException($"{Symbol} has no element struct in the {data.Layout.Identity.GameId} layout.")).Size;
        _symbolAddress = data.Game.Symbols.Address(Symbol);
        _kantoFirst = data.Constant("ADMG_KANTO_TRAINER_FIRST");
        _kantoLast = data.Constant("ADMG_KANTO_TRAINER_LAST");
    }

    /// <summary>The difficulty row the table reads: <c>DIFFICULTY_NORMAL</c>.</summary>
    public int Difficulty { get; }

    /// <summary>
    /// Where the row starts: <c>&amp;gTrainers[DIFFICULTY_NORMAL][0]</c>, wherever the table is now (composing content that
    /// patches base trainers moves it, with the same shape).
    /// </summary>
    public uint Address => (Guest.Machine.Relocations.Contains(Symbol) ? Guest.Machine.Relocations.AddressOf(Symbol) : _symbolAddress) + (uint)(Difficulty * Count * _stride);

    /// <summary>How many Hoenn trainers the build has (<c>TRAINERS_COUNT</c>).</summary>
    public int Count { get; }

    /// <summary>The trainer with Hoenn id <paramref name="id"/>.</summary>
    /// <exception cref="NotSupportedException"><paramref name="id"/> is an ADMG Kanto trainer (0x400-0x6FF).</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is no trainer of the table.</exception>
    public Trainer this[int id]
    {
        get
        {
            if (Contains(id))
            {
                return new Trainer(_data, id, Address + (uint)(id * _stride));
            }

            if (id >= _kantoFirst && id <= _kantoLast)
            {
                throw new NotSupportedException(
                    $"Trainer 0x{id:X} is an ADMG Kanto trainer (0x{_kantoFirst:X}-0x{_kantoLast:X}); those live in {KantoSymbol}, which the SDK does not read.");
            }

            throw new ArgumentOutOfRangeException(nameof(id), id, $"{Symbol} has Hoenn trainers 0 to {Count - 1}; battle partners and other ids are not in it.");
        }
    }

    /// <summary>The trainer with a <c>TRAINER_</c> name of the build, like <c>TRAINER_ROXANNE_1</c>.</summary>
    /// <exception cref="KeyNotFoundException">The build has no such name.</exception>
    public Trainer this[string name]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(name);
            return this[_data.Ids.Trainers[name]];
        }
    }

    /// <summary>Whether <paramref name="id"/> is a Hoenn trainer of the table.</summary>
    public bool Contains(int id) => (uint)id < (uint)Count;

    /// <inheritdoc/>
    public IEnumerator<Trainer> GetEnumerator()
    {
        for (int id = 0; id < Count; id++)
        {
            yield return this[id];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>One trainer of the build, read from the cartridge in place. Every member is on <see cref="View"/>.</summary>
public readonly struct Trainer
{
    private readonly DataContext _data;

    internal Trainer(DataContext data, int id, uint address)
    {
        _data = data;
        Id = id;
        Address = address;
    }

    /// <summary>The trainer id (<c>TRAINER_SAWYER_1</c> is 1).</summary>
    public int Id { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct Trainer</c>.</summary>
    public TrainerView View => new(Address);

    /// <summary>The build's name for the id, like <c>TRAINER_ROXANNE_1</c>, or null if the source names none.</summary>
    public string? ConstantName => _data.Ids.Trainers.NameOf(Id);

    /// <summary>The name the game shows, decoded from the game's character encoding.</summary>
    public string Name => _data.InlineText(_data.Field("Trainer", "trainerName"), Address);

    /// <summary>The trainer class (<c>TRAINER_CLASS_</c>).</summary>
    public int TrainerClass => checked((int)View.TrainerClass);

    /// <summary>The trainer picture (<c>TRAINER_PIC_</c>).</summary>
    public int TrainerPic => checked((int)View.TrainerPic);

    /// <summary>0 for a male trainer, 1 for a female one.</summary>
    public int Gender => View.Gender;

    /// <summary>The battle type (2 bits, <c>enum TrainerBattleType</c>): <c>TRAINER_BATTLE_TYPE_SINGLES</c> or <c>TRAINER_BATTLE_TYPE_DOUBLES</c>.</summary>
    public int BattleType => View.BattleType;

    /// <summary>The AI flags (<c>AI_FLAG_</c> bits).</summary>
    public ulong AiFlags => View.AiFlags;

    /// <summary>The items it uses in battle (<c>MAX_TRAINER_ITEMS</c> slots, 0 for an empty one).</summary>
    public IReadOnlyList<int> Items
    {
        get
        {
            var view = View;
            int slots = _data.Constant("MAX_TRAINER_ITEMS");
            var items = new int[slots];
            for (int i = 0; i < slots; i++)
            {
                items[i] = checked((int)view.Items(i));
            }

            return items;
        }
    }

    /// <summary>How many Pokémon it sends into battle (<c>partySize</c>).</summary>
    public int PartySize => View.PartySize;

    /// <summary>How many Pokémon its pool holds when it picks its team from one; 0 when it does not.</summary>
    public int PoolSize => View.PoolSize;

    /// <summary>Whether it has a party at all.</summary>
    public bool HasParty => View.Party != 0;

    /// <summary>
    /// The Pokémon its party data lists, in order: <see cref="PoolSize"/> of them when it picks from a pool, otherwise
    /// <see cref="PartySize"/>. These are the templates the game generates the battle party from (<c>GenerateMonFromTrainerMon</c>).
    /// </summary>
    public IReadOnlyList<TrainerMon> Party
    {
        get
        {
            var view = View;
            uint party = view.Party;
            if (party == 0)
            {
                return [];
            }

            int count = view.PoolSize != 0 ? view.PoolSize : view.PartySize;
            int stride = _data.Layout.Struct("TrainerMon").Size;
            var mons = new TrainerMon[count];
            for (int i = 0; i < count; i++)
            {
                mons[i] = new TrainerMon(_data, i, party + (uint)(i * stride));
            }

            return mons;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{ConstantName ?? Id.ToString(CultureInfo.InvariantCulture)} at 0x{Address:X8}";
}

/// <summary>One Pokémon of a trainer's party data, <c>struct TrainerMon</c>, read from the cartridge in place.</summary>
public readonly struct TrainerMon
{
    private const int IvBits = 5;

    private readonly DataContext _data;

    internal TrainerMon(DataContext data, int index, uint address)
    {
        _data = data;
        Index = index;
        Address = address;
    }

    /// <summary>Its place in the party data.</summary>
    public int Index { get; }

    /// <summary>Where the entry is.</summary>
    public uint Address { get; }

    /// <summary>Every member of <c>struct TrainerMon</c>.</summary>
    public TrainerMonView View => new(Address);

    /// <summary>The species, a <c>SPECIES_</c> id.</summary>
    public int Species => checked((int)View.Species);

    /// <summary>The level this Pokémon has in the trainer's party.</summary>
    public int Level => View.Lvl;

    /// <summary>The held item, an <c>ITEM_</c> id; 0 for none.</summary>
    public int HeldItem => checked((int)View.HeldItem);

    /// <summary>The ability, an <c>ABILITY_</c> id; 0 lets the game choose.</summary>
    public int Ability => checked((int)View.Ability);

    /// <summary>The moves (<c>MAX_MON_MOVES</c> slots); all 0 gives the species' default level-up moves.</summary>
    public IReadOnlyList<int> Moves
    {
        get
        {
            var view = View;
            int slots = _data.Constant("MAX_MON_MOVES");
            var moves = new int[slots];
            for (int i = 0; i < slots; i++)
            {
                moves[i] = checked((int)view.Moves(i));
            }

            return moves;
        }
    }

    /// <summary>The nature, a <c>NATURE_</c> id (5 bits).</summary>
    public int Nature => checked((int)View.Nature);

    /// <summary>
    /// How the game picks its gender (2 bits): 1 <c>TRAINER_MON_MALE</c>, 2 <c>TRAINER_MON_FEMALE</c> or 3
    /// <c>TRAINER_MON_RANDOM_GENDER</c> (<c>GenerateMonFromTrainerMon</c>).
    /// </summary>
    public int Gender => (int)_data.Field("TrainerMon", "gender").ReadUInt(Address);

    /// <summary>Whether it is shiny.</summary>
    public bool IsShiny => View.IsShiny;

    /// <summary>
    /// The Poké Ball: a <c>BALL_</c> id below <c>POKEBALL_COUNT</c>, or <c>POKEBALL_COUNT</c> itself, which the party data holds when it
    /// names no ball and which leaves the ball to the game (the trainer class's, or a Poké Ball).
    /// </summary>
    public int Ball => View.Ball;

    /// <summary>Its friendship.</summary>
    public int Friendship => View.Friendship;

    /// <summary>Its Tera type, a <c>TYPE_</c> id (5 bits).</summary>
    public int TeraType => checked((int)View.TeraType);

    /// <summary>
    /// One IV, by game stat index (0 HP, 1 Attack, 2 Defense, 3 Speed, 4 Special Attack, 5 Special Defense), unpacked from the
    /// 5-bit fields <c>TRAINER_PARTY_IVS</c> packs into <c>iv</c>.
    /// </summary>
    public int Iv(int stat)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stat);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stat, 5);
        return (int)(View.Iv >> (stat * IvBits)) & ((1 << IvBits) - 1);
    }

    /// <summary>
    /// The six EVs the party data gives, in the order it stores them (HP, Attack, Defense, Special Attack, Special Defense,
    /// Speed), or null when it gives none.
    /// </summary>
    public IReadOnlyList<int>? Evs
    {
        get
        {
            uint evs = View.Ev;
            if (evs == 0)
            {
                return null;
            }

            var values = new int[6];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = Guest.Memory.Peek<byte>(evs + (uint)i);
            }

            return values;
        }
    }

    /// <summary>The nickname it is given, or null when it keeps its species name.</summary>
    public string? Nickname => _data.PointedText(View.Nickname);

    /// <inheritdoc/>
    public override string ToString() => $"{_data.Ids.Species.NameOf(Species) ?? Species.ToString(CultureInfo.InvariantCulture)} Lv{Level}";
}
