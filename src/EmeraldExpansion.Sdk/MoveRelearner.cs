
namespace EmeraldExpansion.Sdk;

/// <summary>The relearner's lists (<c>enum MoveRelearnerStates</c>).</summary>
public enum RelearnerList
{
    /// <summary>
    /// Level-up moves from the species' learnset, up to the Pokémon's level, or at every level when
    /// <c>P_ENABLE_ALL_LEVEL_UP_MOVES</c> is set, plus its pre-evolutions' when <c>P_PRE_EVO_MOVES</c> is set
    /// (<c>MOVE_RELEARNER_LEVEL_UP_MOVES</c>). Moves the Pokémon already knows are left out.
    /// </summary>
    LevelUp,
    /// <summary>
    /// Egg moves of the species' earliest pre-evolution, or of the species itself when it has none (<c>MOVE_RELEARNER_EGG_MOVES</c>). Moves the Pokémon already
    /// knows are left out.
    /// </summary>
    Egg,
    /// <summary>
    /// TM and HM moves the species can learn, from the machines the game counts as available (<c>MOVE_RELEARNER_TM_MOVES</c>).
    /// Moves the Pokémon already knows are left out.
    /// </summary>
    Machine,
    /// <summary>
    /// Tutor moves the species can learn (<c>MOVE_RELEARNER_TUTOR_MOVES</c>). Moves the Pokémon already knows are left out.
    /// </summary>
    Tutor,
}

/// <summary>Which Pokémon a relearner query is about: a party slot, or a box and position.</summary>
public readonly record struct PokemonLocation(int PartySlot = -1, int Box = -1, int Position = -1)
{
    /// <summary>The Pokémon in a party slot.</summary>
    public static PokemonLocation Party(int slot) => new(slot);
    /// <summary>The Pokémon at a position in a PC box.</summary>
    public static PokemonLocation Stored(int box, int position) => new(-1, box, position);
}

/// <summary>One list being built: the Pokémon (its stored record's address), its species and level, and the list.</summary>
public sealed record RelearnerQuery(uint BoxMon, uint Species, uint Level, RelearnerList List, bool FromScript);

/// <summary>A mod's rule for a relearner list: it may add moves (taught in the list's order) and remove moves.</summary>
public interface IRelearnerEligibility
{
    /// <summary>Change <paramref name="moves"/>, the moves the game's rules offer. Moves the Pokémon knows are dropped afterwards.</summary>
    void Adjust(RelearnerQuery query, IList<uint> moves);
}

/// <summary>
/// The move relearner's eligibility for mods: which lists are offered under the selected rules (P_ENABLE_MOVE_RELEARNERS,
/// P_TM_MOVES_RELEARNER, the egg and tutor flags), the moves each list offers a party or stored Pokémon (one native collector,
/// <c>ADMG_CollectRelearnerMoves</c>, builds both the relearner's list and its "has moves" prompt), and mods' rules that add or
/// remove moves in them. A rule's moves appear in the relearner, the summary's prompt and the party menu alike.
/// </summary>
public sealed class GameMoveRelearner
{
    private readonly ExpansionGame _game;
    private readonly List<(RelearnerList List, IRelearnerEligibility Rule)> _rules = [];
    private readonly int _moveSize;
    private ref uint _buffer => ref _placed.Current.Buffer;

    // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
    private readonly PerMachine<Placed> _placed = new();

    private sealed class Placed
    {
        internal uint Buffer;
    }

    private bool _hooked;

    /// <summary>
    /// The native functions and constants the relearner API uses. They are checked the first time
    /// <see cref="ExpansionGame.MoveRelearner"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_CollectRelearnerMoves", "ADMG_IsRelearnerListActive", "GetBoxedMonPtr", "GetBoxMonData2", "GetLevelFromBoxMonExp", "BoxMonKnowsMove"],
        constants: ["MAX_RELEARNER_MOVES", "MON_DATA_SPECIES"]);

    internal GameMoveRelearner(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "move relearner eligibility");
        _moveSize = game.Layout.Struct("LevelUpMove")["move"].Size;
    }

    /// <summary>Whether the relearner offers <paramref name="list"/> now (a script's relearner offers every list).</summary>
    public bool IsActive(GuestContext context, RelearnerList list) => Call(context, "ADMG_IsRelearnerListActive", ListValue(list)) != 0;

    /// <summary>
    /// The moves <paramref name="list"/> offers the Pokémon now, in the game's order (before <c>P_SORT_MOVES</c> sorts the
    /// menu), mods' rules applied. <paramref name="fromScript"/>: as the script relearner builds it (every TM, bag or not).
    /// </summary>
    public IReadOnlyList<uint> Moves(GuestContext context, PokemonLocation where, RelearnerList list, bool fromScript = false)
    {
        uint boxMon = BoxMon(context, where);
        uint capacity = Named("MAX_RELEARNER_MOVES");
        uint buffer = Buffer(capacity);
        uint count = Math.Min(Call(context, "ADMG_CollectRelearnerMoves", boxMon, ListValue(list), fromScript ? 1u : 0u, buffer, capacity), capacity);
        return Enumerable.Range(0, (int)count).Select(i => ReadMove(buffer + (uint)(i * _moveSize))).ToArray();
    }

    /// <summary>Add a rule for <paramref name="list"/>. Rules run in the order mods add them, after the game's own rules.</summary>
    public void AddEligibility(RelearnerList list, IRelearnerEligibility rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        _rules.Add((list, rule));
        if (_hooked) return;
        _hooked = true;
        _game.Functions.Wrap("ADMG_CollectRelearnerMoves", (c, next) =>
        {
            uint boxMon = c.Argument(0), listValue = c.Argument(1), script = c.Argument(2), output = c.Argument(3);
            uint capacity = Guest.Memory.Peek<uint>(c.Registers.R13); // the fifth argument, on the stack
            next();
            var rules = _rules.Where(r => ListValue(r.List) == listValue).ToArray();
            if (rules.Length == 0) return;
            uint total = c.Result;
            uint shown = Math.Min(total, capacity);
            var moves = Enumerable.Range(0, (int)shown).Select(i => ReadMove(output + (uint)(i * _moveSize))).ToList();
            var query = new RelearnerQuery(boxMon, Call(c, "GetBoxMonData2", boxMon, Named("MON_DATA_SPECIES")), Call(c, "GetLevelFromBoxMonExp", boxMon),
                rules[0].List, script != 0);
            foreach (var (_, rule) in rules) rule.Adjust(query, moves);
            // As the game's own lists: each move once, none the Pokémon knows
            var kept = moves.Where(move => move != 0).Distinct().Where(move => (Call(c, "BoxMonKnowsMove", boxMon, move) & 0xFF) == 0).ToArray();
            for (int i = 0; i < kept.Length && i < capacity; i++) WriteMove(output + (uint)(i * _moveSize), kept[i]);
            c.Result = (uint)kept.Length + (total - shown);
        });
    }

    private uint BoxMon(GuestContext context, PokemonLocation where)
    {
        if (where.PartySlot >= 0)
        {
            if (where.PartySlot >= _game.Party.Count) throw new ArgumentOutOfRangeException(nameof(where), $"The party has {_game.Party.Count} Pokémon.");
            return _game.Party.AddressOf(where.PartySlot); // struct Pokemon begins with its BoxPokemon
        }
        uint boxMon = Call(context, "GetBoxedMonPtr", (uint)where.Box, (uint)where.Position);
        return boxMon != 0 ? boxMon : throw new ArgumentOutOfRangeException(nameof(where), "No such box position.");
    }

    private uint Buffer(uint capacity) => _buffer != 0 ? _buffer : _buffer = Guest.Machine.NativeMemory.Allocate((int)capacity * _moveSize, "sdk-relearner-moves");
    private uint ReadMove(uint at) => _moveSize == 2 ? Guest.Memory.Read16(at) : Guest.Memory.Read32(at);
    private void WriteMove(uint at, uint move) { if (_moveSize == 2) Guest.Memory.Write16(at, checked((ushort)move)); else Guest.Memory.Write32(at, move); }

    private uint ListValue(RelearnerList list) => Named(list switch
    {
        RelearnerList.LevelUp => "MOVE_RELEARNER_LEVEL_UP_MOVES",
        RelearnerList.Egg => "MOVE_RELEARNER_EGG_MOVES",
        RelearnerList.Machine => "MOVE_RELEARNER_TM_MOVES",
        RelearnerList.Tutor => "MOVE_RELEARNER_TUTOR_MOVES",
        _ => throw new ArgumentOutOfRangeException(nameof(list)),
    });

    private uint Call(GuestContext context, string name, params uint[] args) => _game.Functions.Call(context, name, args).Value;
    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? unchecked((uint)value) : throw new InvalidDataException($"The descriptor measures no {name}.");
}

public sealed partial class ExpansionGame
{
    private GameMoveRelearner? _moveRelearner;
    /// <summary>The move relearner's lists and their eligibility, with mods' rules.</summary>
    public GameMoveRelearner MoveRelearner => CreateOnce(ref _moveRelearner, () => new GameMoveRelearner(this));
}
