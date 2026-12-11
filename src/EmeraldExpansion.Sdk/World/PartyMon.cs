using ADMG101.GameState;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// One party Pokémon (<c>struct Pokemon</c>) as it was when it was read: decoded by <see cref="PokemonRecord.Decode"/> with the
/// build's state layout, the codec the save editor and the host's scenarios use. It is a copy, so it does not follow later changes;
/// read the party again for those. What is not here is on <see cref="Record"/>.
/// <para>
/// A record whose checksum fails (<see cref="ChecksumValid"/> false) is a Bad Egg to the game, and its other fields mean nothing.
/// </para>
/// </summary>
public sealed class PartyMon
{
    private readonly GameIds _ids;

    internal PartyMon(GameIds ids, int slot, uint address, PokemonRecord record)
    {
        _ids = ids;
        Slot = slot;
        Address = address;
        Record = record;
    }

    /// <summary>Its slot in the party.</summary>
    public int Slot { get; }

    /// <summary>Where its record was when it was read.</summary>
    public uint Address { get; }

    /// <summary>The decoded record: IVs, EVs, experience, met data, PP and the rest.</summary>
    public PokemonRecord Record { get; }

    /// <summary>Whether the record's checksum matches, so the game sees a real Pokémon rather than a Bad Egg.</summary>
    public bool ChecksumValid => Record.ChecksumValid;

    /// <summary>Whether the slot holds a Pokémon at all (<c>hasSpecies</c>).</summary>
    public bool HasSpecies => Record.HasSpecies;

    /// <summary>Whether it is an egg.</summary>
    public bool IsEgg => Record.IsEgg;

    /// <summary>Whether the game has marked it a Bad Egg.</summary>
    public bool IsBadEgg => Record.IsBadEgg;

    /// <summary>The species, a <c>SPECIES_</c> id.</summary>
    public int Species => Record.Species;

    /// <summary>The build's name for <see cref="Species"/>, like <c>SPECIES_MUDKIP</c>, or null if the source names none.</summary>
    public string? SpeciesName => _ids.Species.NameOf(Species);

    /// <summary>The nickname, decoded from the game's character encoding.</summary>
    public string Nickname => Record.Nickname;

    /// <summary>The Pokémon's level, from its party record.</summary>
    public int Level => Record.Level;

    /// <summary>Current HP.</summary>
    public int Hp => Record.Hp;

    /// <summary>Maximum HP.</summary>
    public int MaxHp => Record.MaxHp;

    /// <summary>The status condition bits (<c>STATUS1_</c>); 0 when healthy.</summary>
    public uint Status => Record.Status;

    /// <summary>Attack, as the game last computed it.</summary>
    public int Attack => Record.Stat(1);

    /// <summary>Defense.</summary>
    public int Defense => Record.Stat(2);

    /// <summary>Speed.</summary>
    public int Speed => Record.Stat(3);

    /// <summary>Special Attack.</summary>
    public int SpAttack => Record.Stat(4);

    /// <summary>Special Defense.</summary>
    public int SpDefense => Record.Stat(5);

    /// <summary>A stat by the game's stat index: 0 max HP, 1 Attack, 2 Defense, 3 Speed, 4 Special Attack, 5 Special Defense.</summary>
    public int Stat(int stat) => Record.Stat(stat);

    /// <summary>The held item, an <c>ITEM_</c> id; 0 for none.</summary>
    public int HeldItem => Record.HeldItem;

    /// <summary>The four move slots, <c>MOVE_</c> ids; 0 is an empty slot.</summary>
    public IReadOnlyList<int> Moves => [Record.Move(0), Record.Move(1), Record.Move(2), Record.Move(3)];

    /// <summary>The PP left in a move slot (0-3).</summary>
    public int Pp(int slot) => Record.Pp(slot);

    /// <summary>The nature, a <c>NATURE_</c> id: the personality's, changed by a mint if one was used.</summary>
    public int Nature => Record.Nature;

    /// <summary>Whether it is shiny: the personality and OT id's shiny value, flipped by the Expansion's shiny modifier.</summary>
    public bool IsShiny => Record.IsShiny;

    /// <summary>The Pokémon's 32-bit personality value, from its record.</summary>
    public uint Personality => Record.Personality;

    /// <summary>The original trainer's full 32-bit id; the ID No. the game shows is the low 16 bits.</summary>
    public uint OtId => Record.OtId;

    /// <summary>The original trainer's name.</summary>
    public string OtName => Record.OtName;

    /// <summary>Its friendship, 0-255.</summary>
    public int Friendship => Record.Friendship;

    /// <inheritdoc/>
    public override string ToString() => !ChecksumValid ? $"slot {Slot}: Bad Egg (checksum mismatch)"
        : !HasSpecies ? $"slot {Slot}: empty"
        : IsEgg ? $"slot {Slot}: Egg"
        : $"slot {Slot}: {SpeciesName ?? Species.ToString(System.Globalization.CultureInfo.InvariantCulture)} Lv{Level} \"{Nickname}\"";
}
