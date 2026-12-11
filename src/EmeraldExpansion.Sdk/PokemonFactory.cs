using ADMG101.GameState;

namespace EmeraldExpansion.Sdk;

/// <summary>How <c>CreateBoxMon</c> chooses the original trainer ID (<c>enum OtIdMethod</c>).</summary>
public enum TrainerIdMethod
{
    /// <summary>The player's ID; shininess uses the player's odds, including Shiny Charm and chain rerolls (<c>OT_ID_PLAYER_ID</c>).</summary>
    Player,
    /// <summary>A given 32-bit ID; shininess follows from it and the personality (<c>OT_ID_PRESET</c>).</summary>
    Preset,
    /// <summary>A random ID, never shiny (<c>OT_ID_RANDOM_NO_SHINY</c>).</summary>
    RandomNoShiny,
}

/// <summary>The original trainer a created Pokémon records (<c>struct OriginalTrainerId</c>).</summary>
public readonly record struct OriginalTrainer(TrainerIdMethod Method, uint Value)
{
    /// <summary>The player as the original trainer, with the player's own ID (<see cref="TrainerIdMethod.Player"/>).</summary>
    public static OriginalTrainer Player => new(TrainerIdMethod.Player, 0);

    /// <summary>A fixed full 32-bit ID; the ID No. the game shows is its low 16 bits.</summary>
    public static OriginalTrainer Preset(uint id) => new(TrainerIdMethod.Preset, id);

    /// <summary>A random ID that never makes the Pokémon shiny.</summary>
    public static OriginalTrainer RandomNoShiny => new(TrainerIdMethod.RandomNoShiny, 0);
}

/// <summary>Where a created Pokémon came from (<c>enum GeneratedMonOrigin</c>): it decides whether Synchronize and Cute Charm apply.</summary>
public enum PokemonOrigin
{
    /// <summary>Not stated; Synchronize and Cute Charm never apply.</summary>
    Undefined,
    /// <summary>A wild encounter (<c>WILDMON_ORIGIN</c>).</summary>
    Wild,
    /// <summary>A static wild encounter (<c>STATIC_WILDMON_ORIGIN</c>).</summary>
    StaticWild,
    /// <summary>A roaming Pokémon.</summary>
    Roamer,
    /// <summary>A gift, as the <c>givemon</c> script command makes.</summary>
    Gift,
}

/// <summary>A gender a creation request asks for. A species with a fixed gender or no gender ignores it.</summary>
public enum PokemonGender
{
    /// <summary>Male (<c>MON_MALE</c>).</summary>
    Male,
    /// <summary>Female (<c>MON_FEMALE</c>).</summary>
    Female,
}

/// <summary>
/// A <c>struct PokemonTemplate</c>: the properties the native <c>CreateMonFromTemplate</c> resolves together. A null property
/// keeps the game's default (random IVs, the level-up moveset, a random nature and gender, the species' ability and Tera Type).
/// IDs use the running target's full-width registries.
/// </summary>
public sealed record PokemonCreation
{
    /// <summary>The species, a <c>SPECIES_</c> id; it must exist and be enabled in the build.</summary>
    public required uint Species { get; init; }
    /// <summary>The level, <c>MIN_LEVEL</c> to <c>MAX_LEVEL</c>.</summary>
    public required int Level { get; init; }
    /// <summary>The held item, an <c>ITEM_</c> id; 0 for none. Mail and key items are not held (the game drops them).</summary>
    public uint HeldItem { get; init; }
    /// <summary>The Poké Ball it is in; null keeps the Poké Ball.</summary>
    public uint? Ball { get; init; }
    /// <summary>The gender; null for random.</summary>
    public PokemonGender? Gender { get; init; }
    /// <summary>The nature, a <c>NATURE_</c> id; null for random.</summary>
    public uint? Nature { get; init; }
    /// <summary>Whether it is shiny; null for the game's roll, which depends on <see cref="Trainer"/>.</summary>
    public bool? IsShiny { get; init; }
    /// <summary>The ability slot; null keeps the slot the personality chooses.</summary>
    public int? AbilityNum { get; init; }
    /// <summary>Effort values in stat order (HP, Attack, Defense, Speed, Sp. Atk, Sp. Def); null for none.</summary>
    public IReadOnlyList<int>? Evs { get; init; }
    /// <summary>Individual values in stat order; null, or a null entry, for random (with the species' perfect IVs).</summary>
    public IReadOnlyList<int?>? Ivs { get; init; }
    /// <summary>The four move slots, <c>MOVE_</c> ids (0 empties a slot); null, or a null entry, for the level-up moveset.</summary>
    public IReadOnlyList<uint?>? Moves { get; init; }
    /// <summary>Whether the Pokémon gets the Gigantamax Factor (the template's <c>gmaxFactor</c>).</summary>
    public bool GigantamaxFactor { get; init; }
    /// <summary>The Tera Type, a <c>TYPE_</c> id; null keeps the species' default.</summary>
    public uint? TeraType { get; init; }
    /// <summary>The Dynamax Level, 0 to <c>MAX_DYNAMAX_LEVEL</c>.</summary>
    public int DynamaxLevel { get; init; }
    /// <summary>Whether to mark the record an egg. For a hatchable daycare egg use <see cref="GamePokemonFactory.CreateEgg"/>.</summary>
    public bool IsEgg { get; init; }
    /// <summary>Where it came from; gifts by default.</summary>
    public PokemonOrigin Origin { get; init; } = PokemonOrigin.Gift;
    /// <summary>Skip the total EV limit (<c>MAX_TOTAL_EVS</c>); each stat stays limited.</summary>
    public bool IgnoreTotalEvCheck { get; init; }
    /// <summary>The original trainer; the player by default.</summary>
    public OriginalTrainer Trainer { get; init; } = OriginalTrainer.Player;
    /// <summary>Record it as received in an in-game trade from this trainer; null for none.</summary>
    public TradeOrigin? Trade { get; init; }
}

/// <summary>An in-game trade origin: the original trainer's name and gender, met in an in-game trade (<c>METLOC_IN_GAME_TRADE</c>).</summary>
/// <param name="TrainerName">The original trainer's name, in the game's text, up to the player-name length.</param>
/// <param name="TrainerGender">The original trainer's gender (<c>MALE</c> or <c>FEMALE</c>).</param>
public sealed record TradeOrigin(string TrainerName, PokemonGender TrainerGender);

/// <summary>
/// A Pokémon the native creation functions built, decoded from the record they wrote with the build's state-layout codec, the
/// codec <see cref="World.Party"/> uses. It is a copy: it does not follow the record afterwards.
/// </summary>
public sealed class CreatedPokemon
{
    internal CreatedPokemon(PokemonRecord record, bool isBoxRecord)
    {
        Record = record;
        IsBoxRecord = isBoxRecord;
    }

    /// <summary>The decoded record: IVs, EVs, moves, met data and the rest.</summary>
    public PokemonRecord Record { get; }
    /// <summary>Whether it is a <c>struct BoxPokemon</c> (no level, stats or HP) rather than a party <c>struct Pokemon</c>.</summary>
    public bool IsBoxRecord { get; }
    /// <summary>Whether its checksum matches, as the native creation keeps it.</summary>
    public bool ChecksumValid => Record.ChecksumValid;
    /// <summary>The species, a <c>SPECIES_</c> id.</summary>
    public int Species => Record.Species;
    /// <summary>The level, for a party record; a box record has none (<see cref="PokemonRecord.Level"/> throws).</summary>
    public int Level => Record.Level;
    /// <summary>The Pokémon's 32-bit personality value, from its record.</summary>
    public uint Personality => Record.Personality;
    /// <summary>The original trainer's full 32-bit ID.</summary>
    public uint OtId => Record.OtId;
    /// <summary>The original trainer's name.</summary>
    public string OtName => Record.OtName;
    /// <summary>Whether it is shiny.</summary>
    public bool IsShiny => Record.IsShiny;
    /// <summary>Whether it is an egg.</summary>
    public bool IsEgg => Record.IsEgg;
}

/// <summary>Where <see cref="GamePokemonFactory.Give"/> put a Pokémon.</summary>
public enum GiveDestination
{
    /// <summary>The first empty slot of the player's party (<c>MON_GIVEN_TO_PARTY</c>).</summary>
    Party,
    /// <summary>The PC, because the party was full (<c>MON_GIVEN_TO_PC</c>).</summary>
    Storage,
    /// <summary>Nowhere: the party was full and the request did not allow the PC. The game was not called to give it.</summary>
    PartyFull,
    /// <summary>Nowhere: the party and the PC were full (<c>MON_CANT_GIVE</c>).</summary>
    NoSpace,
}

/// <summary>The outcome of giving a created Pokémon to the player.</summary>
/// <param name="Destination">Where it went.</param>
/// <param name="PartySlot">Its party slot when <paramref name="Destination"/> is <see cref="GiveDestination.Party"/>.</param>
/// <param name="Pokemon">The Pokémon that was created for the request, whether or not it was given.</param>
public sealed record GiveResult(GiveDestination Destination, int? PartySlot, CreatedPokemon Pokemon)
{
    /// <summary>Whether the player received it, in the party or the PC.</summary>
    public bool Given => Destination is GiveDestination.Party or GiveDestination.Storage;
}

/// <summary>
/// Pokémon creation through the game's own functions: <c>CreateMon</c>, <c>CreateBoxMon</c>, <c>CreateMonFromTemplate</c> and the
/// daycare's <c>CreateEgg</c> build and encrypt the record and keep its checksum, and <c>GiveScriptedMonToPlayer</c> gives it the
/// way the <c>givemon</c> script command does. They take <c>struct OriginalTrainerId</c> by value, so the pointer
/// adapters <c>ADMG_Create*</c> call them. Every operation runs inside a guest context (a hook, a native callback or
/// <see cref="ExpansionGame.RunAtFieldBoundary"/> work); records are built in that context's reserved stack, which is released
/// when the operation returns.
/// </summary>
/// <example>
/// <code>
/// game.RunAtFieldBoundary(context =>
/// {
///     var result = game.PokemonFactory.Give(context, new PokemonCreation { Species = mudkip, Level = 5, Trainer = OriginalTrainer.Preset(0x0001E240) });
///     mod.Log.Info(result.Given ? $"Gave {result.Pokemon.Species} to {result.Destination}" : $"Not given: {result.Destination}");
/// });
/// </code>
/// </example>
public sealed class GamePokemonFactory
{
    private const int StatCount = 6;
    private readonly ExpansionGame _game;

    internal GamePokemonFactory(ExpansionGame game) => _game = game;

    /// <summary>The adapters, records and constants every creation needs.</summary>
    public static Requirements CreateRequirements { get; } = Requirements.Create(
        functions: ["ADMG_CreateMon(ptr,u32,u32,u32,ptr)->u32", "ADMG_CreateBoxMon(ptr,u32,u32,u32,ptr)->u32",
            "ADMG_CreateMonFromTemplate(ptr,ptr,ptr)->u32", "ADMG_CreateEgg(ptr,u32,u32)->u32", "ADMG_SetMonTradeOrigin(ptr,ptr,u32)->u32"],
        fields: ["OriginalTrainerId.method:u32", "OriginalTrainerId.value:u32",
            "PokemonTemplate.species:u32", "PokemonTemplate.heldItem:u32", "PokemonTemplate.level:u16", "PokemonTemplate.ball:u16",
            "PokemonTemplate.gender:u16", "PokemonTemplate.nature:u32", "PokemonTemplate.isShiny:bool", "PokemonTemplate.abilityNum:u16",
            "PokemonTemplate.evs:u16[]", "PokemonTemplate.ivs:u16[]", "PokemonTemplate.moves:u32[]", "PokemonTemplate.gmaxFactor:bool",
            "PokemonTemplate.teraType:u32", "PokemonTemplate.dmaxLevel:u16", "PokemonTemplate.isEgg:bool", "PokemonTemplate.origin:u32",
            "PokemonTemplate.ignoreTotalEvCheck:u8", "PokemonTemplate.doNotUseDefaultShinyness:u8", "PokemonTemplate.doNotUseDefaultBall:u8",
            "PokemonTemplate.doNotUseDefaultAbility:u8", "PokemonTemplate.doNotUseDefaultTeraType:u8"],
        constants: ["OT_ID_PLAYER_ID", "OT_ID_PRESET", "OT_ID_RANDOM_NO_SHINY", "MIN_LEVEL", "MAX_LEVEL", "NUM_STATS", "MAX_PER_STAT_IVS",
            "USE_RANDOM_IVS", "MAX_TOTAL_EVS", "MOVE_DEFAULT", "NATURE_RANDOM", "MON_GENDER_RANDOM", "MON_MALE",
            "MON_FEMALE", "MAX_DYNAMAX_LEVEL", "UNDEFINED_MON_ORIGIN", "WILDMON_ORIGIN", "STATIC_WILDMON_ORIGIN", "ROAMER_ORIGIN",
            "GIFTMON_ORIGIN", "MALE", "FEMALE"]);

    /// <summary>What giving needs in addition: the native give and its outcomes.</summary>
    public static Requirements GiveRequirements { get; } = Requirements.Create(
        functions: ["GiveScriptedMonToPlayer(ptr,u8)->u32"],
        constants: ["PARTY_SIZE", "MON_GIVEN_TO_PARTY", "MON_GIVEN_TO_PC", "MON_CANT_GIVE"]);

    /// <summary>
    /// Create a complete party Pokémon from <paramref name="creation"/> with the native <c>CreateMonFromTemplate</c> and the
    /// requested original trainer: moves, IVs, EVs, stats and form are resolved by the game. Nothing is given to the player.
    /// </summary>
    /// <exception cref="ArgumentException">A property is outside the build's range, or the game refused the species.</exception>
    public CreatedPokemon Create(GuestContext context, PokemonCreation creation) =>
        Nested(context, inner => Read(inner, Build(inner, creation), box: false));

    /// <summary>
    /// Run the native <c>CreateMon</c> alone: personality, original trainer, nickname, experience for <paramref name="level"/>,
    /// friendship, met data and the Poké Ball. It sets no IVs, moves or stats, exactly as the game's own callers follow it with
    /// their own steps; use <see cref="Create"/> for a complete Pokémon.
    /// </summary>
    /// <exception cref="ArgumentException">The game refused the species, level or trainer.</exception>
    public CreatedPokemon CreateBase(GuestContext context, uint species, int level, uint personality, OriginalTrainer trainer) =>
        Nested(context, inner => CreateRecord(inner, "ADMG_CreateMon", "Pokemon", species, level, personality, trainer, box: false));

    /// <summary>The native <c>CreateBoxMon</c>: the same as <see cref="CreateBase"/> for a <c>struct BoxPokemon</c>.</summary>
    /// <exception cref="ArgumentException">The game refused the species, level or trainer.</exception>
    public CreatedPokemon CreateBoxBase(GuestContext context, uint species, int level, uint personality, OriginalTrainer trainer) =>
        Nested(context, inner => CreateRecord(inner, "ADMG_CreateBoxMon", "BoxPokemon", species, level, personality, trainer, box: true));

    /// <summary>
    /// Create an egg with the daycare's <c>CreateEgg</c>: random IVs, the level-up moveset at the hatch level, the species' egg
    /// cycles as hatch progress and the egg's name; <paramref name="hotSpringsLocation"/> marks it met at the special egg location.
    /// </summary>
    /// <exception cref="ArgumentException">The game refused the species.</exception>
    public CreatedPokemon CreateEgg(GuestContext context, uint species, bool hotSpringsLocation = false) =>
        Nested(context, inner => Read(inner, BuildEgg(inner, species, hotSpringsLocation), box: false));

    /// <summary>
    /// Create a Pokémon as <see cref="Create"/> does and give it to the player with the native <c>GiveScriptedMonToPlayer</c>: the
    /// first empty party slot, otherwise the PC when <paramref name="allowStorage"/>; the Pokédex marks it seen and caught.
    /// With <paramref name="allowStorage"/> false and a full party nothing is given (<see cref="GiveDestination.PartyFull"/>).
    /// Call it where the game may change the party: in the field or from a script, not during a battle.
    /// </summary>
    /// <exception cref="ArgumentException">A property is outside the build's range, or the game refused the species.</exception>
    public GiveResult Give(GuestContext context, PokemonCreation creation, bool allowStorage = true) =>
        Nested(context, inner => GiveBuilt(inner, Build(inner, creation), allowStorage));

    /// <summary>Create an egg as <see cref="CreateEgg"/> does and give it as <see cref="Give"/> does.</summary>
    /// <exception cref="ArgumentException">The game refused the species.</exception>
    public GiveResult GiveEgg(GuestContext context, uint species, bool hotSpringsLocation = false, bool allowStorage = true) =>
        Nested(context, inner => GiveBuilt(inner, BuildEgg(inner, species, hotSpringsLocation), allowStorage));

    // Each operation reserves its records in a context of its own, so the stack goes back when it returns.
    private static T Nested<T>(GuestContext context, Func<GuestContext, T> work)
    {
        ArgumentNullException.ThrowIfNull(context);
        T[] result = [];
        context.RunNested(inner => result = [work(inner)]);
        return result is [var value] ? value : throw new InvalidOperationException("The nested operation did not run.");
    }

    private GiveResult GiveBuilt(GuestContext context, uint mon, bool allowStorage)
    {
        _game.Validator.Require(GiveRequirements, "Pokémon gifts");
        var created = Read(context, mon, box: false);
        var party = _game.Party;
        // GiveScriptedMonToPlayer fills the first slot whose species is SPECIES_NONE, whatever the count says.
        int? empty = null;
        for (int slot = 0; slot < party.Capacity && empty is null; slot++)
            if (party.Read(slot).Record.Species == 0) empty = slot;
        if (empty is null && !allowStorage) return new GiveResult(GiveDestination.PartyFull, null, created);

        uint outcome = _game.Functions.Call(context, "GiveScriptedMonToPlayer", mon, Word("PARTY_SIZE")).Value;
        if (outcome == Word("MON_GIVEN_TO_PARTY"))
        {
            int slot = empty ?? throw new InvalidDataException("GiveScriptedMonToPlayer reported the party although it had no empty slot.");
            var given = party.Read(slot).Record;
            if (given.Personality != created.Personality || given.OtId != created.OtId || given.Species != created.Species)
                throw new InvalidDataException($"GiveScriptedMonToPlayer reported the party, but slot {slot} does not hold the created Pokémon.");
            return new GiveResult(GiveDestination.Party, slot, created);
        }

        if (outcome == Word("MON_GIVEN_TO_PC")) return new GiveResult(GiveDestination.Storage, null, created);
        if (outcome == Word("MON_CANT_GIVE")) return new GiveResult(GiveDestination.NoSpace, null, created);
        throw new InvalidDataException($"GiveScriptedMonToPlayer returned {outcome}, which is not a give outcome.");
    }

    private uint Build(GuestContext context, PokemonCreation creation)
    {
        ArgumentNullException.ThrowIfNull(creation);
        _game.Validator.Require(CreateRequirements, "Pokémon creation");
        var layout = _game.Layout.Descriptor.Struct("PokemonTemplate");
        var bytes = new byte[layout.Size];
        void Set(string field, uint value, int index = 0) => RecordWords.Set(layout, bytes, field, value, index);

        Set("species", creation.Species);
        Set("heldItem", creation.HeldItem);
        Set("level", CheckLevel(creation.Level, nameof(creation)));
        if (creation.Ball is { } ball)
        {
            Set("ball", ball);
            Set("doNotUseDefaultBall", 1);
        }

        Set("gender", creation.Gender switch
        {
            null => Word("MON_GENDER_RANDOM"),
            PokemonGender.Male => Word("MON_MALE"),
            PokemonGender.Female => Word("MON_FEMALE"),
            _ => throw new ArgumentOutOfRangeException(nameof(creation), creation.Gender, "Unknown gender."),
        });
        Set("nature", creation.Nature ?? Word("NATURE_RANDOM"));
        if (creation.IsShiny is { } shiny)
        {
            Set("isShiny", shiny ? 1u : 0u);
            Set("doNotUseDefaultShinyness", 1);
        }

        if (creation.AbilityNum is { } ability)
        {
            Set("abilityNum", checked((uint)ability));
            Set("doNotUseDefaultAbility", 1);
        }

        int stats = checked((int)Word("NUM_STATS"));
        var evs = creation.Evs ?? new int[stats];
        var ivs = creation.Ivs ?? new int?[stats];
        if (evs.Count != stats || ivs.Count != stats) throw new ArgumentException($"Give exactly {stats} EVs and IVs.", nameof(creation));
        uint maxEv = MaxPerStatEvs(context), maxIv = Word("MAX_PER_STAT_IVS");
        long evTotal = 0;
        for (int i = 0; i < stats; i++)
        {
            if (evs[i] < 0 || evs[i] > maxEv) throw new ArgumentOutOfRangeException(nameof(creation), evs[i], $"Each EV is 0 to {maxEv}.");
            if (ivs[i] is < 0 || ivs[i] > maxIv) throw new ArgumentOutOfRangeException(nameof(creation), ivs[i], $"Each IV is 0 to {maxIv}.");
            evTotal += evs[i];
            Set("evs", (uint)evs[i], i);
            Set("ivs", ivs[i] is { } iv ? (uint)iv : Word("USE_RANDOM_IVS"), i);
        }

        if (!creation.IgnoreTotalEvCheck && evTotal > Word("MAX_TOTAL_EVS"))
            throw new ArgumentOutOfRangeException(nameof(creation), evTotal, $"The EVs total at most {Word("MAX_TOTAL_EVS")}.");
        if (creation.IgnoreTotalEvCheck) Set("ignoreTotalEvCheck", 1);

        int moveSlots = layout["moves"].Dimensions.Aggregate(1, (a, b) => checked(a * b));
        var moves = creation.Moves ?? new uint?[moveSlots];
        if (moves.Count != moveSlots) throw new ArgumentException($"Give exactly {moveSlots} move slots.", nameof(creation));
        for (int i = 0; i < moveSlots; i++) Set("moves", moves[i] ?? Word("MOVE_DEFAULT"), i);

        Set("gmaxFactor", creation.GigantamaxFactor ? 1u : 0u);
        if (creation.TeraType is { } tera)
        {
            Set("teraType", tera);
            Set("doNotUseDefaultTeraType", 1);
        }

        if (creation.DynamaxLevel < 0 || creation.DynamaxLevel > Word("MAX_DYNAMAX_LEVEL"))
            throw new ArgumentOutOfRangeException(nameof(creation), creation.DynamaxLevel, $"The Dynamax Level is 0 to {Word("MAX_DYNAMAX_LEVEL")}.");
        Set("dmaxLevel", (uint)creation.DynamaxLevel);
        Set("isEgg", creation.IsEgg ? 1u : 0u);
        Set("origin", creation.Origin switch
        {
            PokemonOrigin.Undefined => Word("UNDEFINED_MON_ORIGIN"),
            PokemonOrigin.Wild => Word("WILDMON_ORIGIN"),
            PokemonOrigin.StaticWild => Word("STATIC_WILDMON_ORIGIN"),
            PokemonOrigin.Roamer => Word("ROAMER_ORIGIN"),
            PokemonOrigin.Gift => Word("GIFTMON_ORIGIN"),
            _ => throw new ArgumentOutOfRangeException(nameof(creation), creation.Origin, "Unknown origin."),
        });

        uint template = context.Reserve(bytes.Length);
        context.WriteBytes(template, bytes);
        uint trainer = WriteTrainer(context, creation.Trainer);
        uint mon = context.Reserve(_game.Layout.Descriptor.Struct("Pokemon").Size);
        if (_game.Functions.Call(context, "ADMG_CreateMonFromTemplate", mon, template, trainer).Value != 1)
            throw new ArgumentException($"The game refused to create species {creation.Species}: it is not an enabled species of this build.", nameof(creation));
        if (creation.Trade is { } trade) SetTradeOrigin(context, mon, trade);
        return mon;
    }

    private uint BuildEgg(GuestContext context, uint species, bool hotSpringsLocation)
    {
        _game.Validator.Require(CreateRequirements, "egg creation");
        uint mon = context.Reserve(_game.Layout.Descriptor.Struct("Pokemon").Size);
        if (_game.Functions.Call(context, "ADMG_CreateEgg", mon, species, hotSpringsLocation ? 1u : 0u).Value != 1)
            throw new ArgumentException($"The game refused to create an egg of species {species}: it is not an enabled species of this build.", nameof(species));
        return mon;
    }

    private CreatedPokemon CreateRecord(GuestContext context, string adapter, string record, uint species, int level, uint personality, OriginalTrainer trainer, bool box)
    {
        _game.Validator.Require(CreateRequirements, "Pokémon creation");
        uint checkedLevel = CheckLevel(level, nameof(level));
        uint trainerId = WriteTrainer(context, trainer);
        uint output = context.Reserve(_game.Layout.Descriptor.Struct(record).Size);
        if (_game.Functions.Call(context, adapter, output, species, checkedLevel, personality, trainerId).Value != 1)
            throw new ArgumentException($"The game refused to create species {species}: it is not an enabled species of this build.", nameof(species));
        return Read(context, output, box);
    }

    private void SetTradeOrigin(GuestContext context, uint mon, TradeOrigin trade)
    {
        var state = CodecLayout();
        int length = state["playerNameLength"];
        byte[] name = state.Text.Encode(trade.TrainerName, length + 1, length);
        uint pointer = context.Reserve(name.Length);
        context.WriteBytes(pointer, name);
        uint gender = trade.TrainerGender switch
        {
            PokemonGender.Male => Word("MALE"),
            PokemonGender.Female => Word("FEMALE"),
            _ => throw new ArgumentOutOfRangeException(nameof(trade), trade.TrainerGender, "Unknown gender."),
        };
        if (_game.Functions.Call(context, "ADMG_SetMonTradeOrigin", mon, pointer, gender).Value != 1)
            throw new InvalidDataException("The game refused the trade origin of a Pokémon it had just created.");
    }

    private uint WriteTrainer(GuestContext context, OriginalTrainer trainer)
    {
        var layout = _game.Layout.Descriptor.Struct("OriginalTrainerId");
        var bytes = new byte[layout.Size];
        RecordWords.Set(layout, bytes, "method", trainer.Method switch
        {
            TrainerIdMethod.Player => Word("OT_ID_PLAYER_ID"),
            TrainerIdMethod.Preset => Word("OT_ID_PRESET"),
            TrainerIdMethod.RandomNoShiny => Word("OT_ID_RANDOM_NO_SHINY"),
            _ => throw new ArgumentOutOfRangeException(nameof(trainer), trainer.Method, "Unknown trainer ID method."),
        });
        RecordWords.Set(layout, bytes, "value", trainer.Value);
        uint pointer = context.Reserve(bytes.Length);
        context.WriteBytes(pointer, bytes);
        return pointer;
    }

    private CreatedPokemon Read(GuestContext context, uint pointer, bool box)
    {
        var state = CodecLayout();
        var bytes = new byte[box ? state["boxPokemon"] : state["pokemon"]];
        context.ReadBytes(pointer, bytes);
        var record = PokemonRecord.Decode(state, bytes, Content.ExpansionContent.AddedIds());
        if (!record.ChecksumValid) throw new InvalidDataException("The game created a record whose checksum does not match.");
        return new CreatedPokemon(record, box);
    }

    private StateLayout CodecLayout()
    {
        // The party check proves the state-layout codec matches the build's struct Pokemon before any record is decoded with it.
        _ = _game.Party;
        return _game.Layout.StateLayout
            ?? throw new NotSupportedException($"The SDK carries no state layout, and so no Pokémon codec, for {_game.Layout.Identity.GameId}.");
    }

    private uint CheckLevel(int level, string parameter)
    {
        long min = _game.Layout.Constant("MIN_LEVEL"), max = _game.Layout.Constant("MAX_LEVEL");
        if (level < min || level > max) throw new ArgumentOutOfRangeException(parameter, level, $"The level is {min} to {max}.");
        return (uint)level;
    }

    private uint Word(string constant) => checked((uint)_game.Layout.Constant(constant));

    // The per-stat EV limit: a constant on builds that fix it, otherwise the one P_EV_CAP selects now (252 from Gen 6, else 255)
    private uint MaxPerStatEvs(GuestContext context) =>
        _game.Layout.Descriptor.TryGetNamedValue("MAX_PER_STAT_EVS", out long fixedLimit) ? checked((uint)fixedLimit)
            : _game.Config.Current(context, "P_EV_CAP") >= Word("GEN_6") ? 252u : 255u;
}

public sealed partial class ExpansionGame
{
    private GamePokemonFactory? _pokemonFactory;
    /// <summary>Pokémon and egg creation and gifts through the game's own creation functions.</summary>
    public GamePokemonFactory PokemonFactory => CreateOnce(ref _pokemonFactory, () => new GamePokemonFactory(this));
}
