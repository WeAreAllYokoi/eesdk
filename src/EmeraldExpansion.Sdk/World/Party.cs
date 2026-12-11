using System.Collections;
using ADMG101.GameState;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// One of the game's battle parties, <c>gParties[trainer]</c>, with its count <c>gPartiesCount[trainer]</c>: the player's live party
/// (<c>B_TRAINER_PLAYER</c>) or the opponent's (<c>B_TRAINER_OPPONENT_A</c>, which also holds the wild Pokémon of a wild battle).
/// Each read decodes the Pokémon as they are at that moment, with the ADMG101.GameState codec and the build's state layout.
/// </summary>
/// <example>
/// <code>
/// foreach (var mon in game.Party)
/// {
///     mod.Log.Info($"{mon.Nickname}: {game.Species[mon.Species].Name} Lv{mon.Level}, {mon.Hp}/{mon.MaxHp} HP");
/// }
/// </code>
/// </example>
public sealed class Party : IReadOnlyList<PartyMon>
{
    private readonly ExpansionGame _game;
    private readonly int _recordSize;

    internal Party(ExpansionGame game, int trainer, string name)
    {
        _game = game;
        Name = name;
        Trainer = trainer;
        var parties = game.Layout.Table("gParties");
        var counts = game.Layout.Table("gPartiesCount");
        if (parties.Dimensions is not [var trainers, var capacity] || counts.Dimensions is not [var countTrainers] || countTrainers != trainers
            || counts.Element != "u8" || (uint)trainer >= (uint)trainers)
        {
            throw new InvalidDataException(
                $"gParties and gPartiesCount are not [MAX_BATTLE_TRAINERS][PARTY_SIZE] and [MAX_BATTLE_TRAINERS] u8 in the {game.Layout.Identity.GameId} layout.");
        }

        _recordSize = game.Layout.Struct(parties.Element
            ?? throw new InvalidDataException($"gParties has no element struct in the {game.Layout.Identity.GameId} layout.")).Size;
        if (game.Layout.StateLayout is { } state)
        {
            CheckCodec(game, state, _recordSize);
        }

        Capacity = capacity;
        Address = game.Symbols.Address("gParties") + (uint)(trainer * capacity * _recordSize);
        CountAddress = game.Symbols.Address("gPartiesCount") + (uint)trainer;
    }

    /// <summary>Which party it is, for messages (<c>gParties[B_TRAINER_PLAYER]</c>...).</summary>
    public string Name { get; }

    /// <summary>The <c>enum BattleTrainer</c> index of the party in <c>gParties</c>.</summary>
    public int Trainer { get; }

    /// <summary>Where the party's first Pokémon is.</summary>
    public uint Address { get; }

    /// <summary>Where its count is.</summary>
    public uint CountAddress { get; }

    /// <summary>How many Pokémon a party holds (<c>PARTY_SIZE</c>).</summary>
    public int Capacity { get; }

    /// <summary>
    /// How many Pokémon it has: the count the game last worked out (<c>CalculatePlayerPartyCount</c>, <c>CalculateEnemyPartyCount</c>
    /// and battle setup set it), at most <see cref="Capacity"/>. Outside a battle the opponent's party holds whatever the game
    /// last put there.
    /// </summary>
    public int Count => Math.Min(Guest.Memory.Peek<byte>(CountAddress), Capacity);

    /// <summary>The Pokémon in <paramref name="slot"/>, decoded now.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The party has fewer Pokémon.</exception>
    /// <exception cref="NotSupportedException">The SDK carries no state layout, and so no Pokémon codec, for the build.</exception>
    public PartyMon this[int slot]
    {
        get
        {
            int count = Count;
            if ((uint)slot >= (uint)count)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, $"{Name} has {count} Pokémon.");
            }

            return Read(slot);
        }
    }

    /// <summary>Where the record of <paramref name="slot"/> is, for any of the <see cref="Capacity"/> slots.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A party has no such slot.</exception>
    public uint AddressOf(int slot)
    {
        if ((uint)slot >= (uint)Capacity)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"A party has {Capacity} slots, 0 to {Capacity - 1}.");
        }

        return Address + (uint)(slot * _recordSize);
    }

    /// <summary>
    /// The record in any of the <see cref="Capacity"/> slots, decoded now, whatever the count says: an empty slot reads as a
    /// Pokémon without <see cref="PartyMon.HasSpecies"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A party has no such slot.</exception>
    /// <exception cref="NotSupportedException">The SDK carries no state layout, and so no Pokémon codec, for the build.</exception>
    public PartyMon Read(int slot)
    {
        uint address = AddressOf(slot);
        var layout = _game.Layout.StateLayout
            ?? throw new NotSupportedException($"The SDK carries no state layout, and so no Pokémon codec, for {_game.Layout.Identity.GameId}.");
        if (!Guest.Memory.TryGetSpan(address, _recordSize, out var stored))
        {
            throw new InvalidOperationException($"{Name}[{slot}] at 0x{address:X8} is not in RAM.");
        }

        return new PartyMon(_game.Ids, slot, address, PokemonRecord.Decode(layout, stored, Content.ExpansionContent.AddedIds()));
    }

    /// <summary>
    /// Changes the Pokémon in <paramref name="slot"/>: decodes its record, lets <paramref name="edit"/> change it with the
    /// <see cref="PokemonRecord"/> setters (nickname, held item, moves, friendship, experience, <see cref="PokemonRecord.Heal"/>),
    /// and writes it back encoded as the game stores it, checksum and encryption included. Edit at a safe point
    /// (<see cref="ExpansionGame.RunAtFieldBoundary"/>), not in the middle of a game routine that holds the record. Stats are
    /// not recalculated: call the game's <c>CalculateMonStats</c> afterwards when the change affects them.
    /// </summary>
    /// <returns>The Pokémon as now stored.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A party has no such slot.</exception>
    /// <exception cref="InvalidOperationException">The slot holds no Pokémon, or its record fails its checksum (a Bad Egg).</exception>
    public PartyMon Edit(int slot, Action<PokemonRecord> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var mon = Read(slot);
        if (!mon.ChecksumValid || !mon.HasSpecies)
        {
            throw new InvalidOperationException($"{Name}[{slot}] holds {(mon.ChecksumValid ? "no Pokémon" : "a Bad Egg")}, which is not edited.");
        }

        edit(mon.Record);
        byte[] encoded = mon.Record.Encode();
        for (int i = 0; i < encoded.Length; i++)
        {
            Guest.Memory.Write8(mon.Address + (uint)i, encoded[i]);
        }

        return Read(slot);
    }

    /// <inheritdoc/>
    public IEnumerator<PartyMon> GetEnumerator()
    {
        int count = Count;
        for (int slot = 0; slot < count; slot++)
        {
            yield return Read(slot);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public override string ToString() => $"{Name}: {Count} Pokémon";

    /// <summary>
    /// The state layout's codec (<see cref="PokemonRecord"/>) reads struct Pokemon at its own offsets. They must be the
    /// descriptor's, member by member, or the party would be decoded from the wrong bytes: the SDK refuses the parties instead.
    /// The encrypted substructs inside <c>secure</c> are not in the descriptor and are taken from the state layout alone.
    /// </summary>
    internal static void CheckCodec(ExpansionGame game, StateLayout state, int recordSize)
    {
        var layout = game.Layout;
        var pokemon = layout.Struct("Pokemon");
        var box = layout.Struct("BoxPokemon");
        int boxOffset = pokemon["box"].Offset;
        var pairs = new (string Key, string Member, int Expected)[]
        {
            ("pokemon", "sizeof(struct Pokemon)", recordSize),
            ("boxPokemon", "sizeof(struct BoxPokemon)", box.Size),
            ("mon_status", "Pokemon.status", pokemon["status"].Offset),
            ("mon_level", "Pokemon.level", pokemon["level"].Offset),
            ("mon_mail", "Pokemon.mail", pokemon["mail"].Offset),
            ("mon_hp", "Pokemon.hp", pokemon["hp"].Offset),
            ("mon_maxHP", "Pokemon.maxHP", pokemon["maxHP"].Offset),
            ("mon_attack", "Pokemon.attack", pokemon["attack"].Offset),
            ("mon_defense", "Pokemon.defense", pokemon["defense"].Offset),
            ("mon_speed", "Pokemon.speed", pokemon["speed"].Offset),
            ("mon_spAttack", "Pokemon.spAttack", pokemon["spAttack"].Offset),
            ("mon_spDefense", "Pokemon.spDefense", pokemon["spDefense"].Offset),
            ("box_personality", "BoxPokemon.personality", boxOffset + box["personality"].Offset),
            ("box_otId", "BoxPokemon.otId", boxOffset + box["otId"].Offset),
            ("box_nickname", "BoxPokemon.nickname", boxOffset + box["nickname"].Offset),
            ("box_otName", "BoxPokemon.otName", boxOffset + box["otName"].Offset),
            ("box_checksum", "BoxPokemon.checksum", boxOffset + box["checksum"].Offset),
            ("box_secure", "BoxPokemon.secure", boxOffset + box["secure"].Offset),
        };
        var wrong = pairs.Where(p => state[p.Key] != p.Expected)
            .Select(p => $"{p.Member} is {p.Expected} in the API descriptor and {state[p.Key]} in the state layout").ToList();
        if (wrong.Count > 0)
        {
            throw new InvalidOperationException(
                $"The parties cannot be read on {layout.Identity.GameId}: the state layout's Pokémon codec does not match the build's struct Pokemon ({string.Join("; ", wrong)}).");
        }
    }
}
