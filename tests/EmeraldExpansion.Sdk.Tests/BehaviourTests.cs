using ADMG101.GameState;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk.Behaviours;
using EmeraldExpansion.Sdk.Layout;
using LibRecomp;
using LibRecomp.Guest;
using LibRecomp.Mods;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;
using ModKey = ADMG101.ModApi.ModKey;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Behaviour providers over build 46's descriptor and synthetic battle memory: the dispatch's handlers are driven the
/// way the wrapped game functions call them, with the game's own behaviour standing in as a callback. Claims live for the
/// whole test run, so each test claims content no other test claims.
/// </summary>
public sealed class BehaviourTests
{
    private const string GameId = Target.GameId;
    private const uint BattleMons = 0x02030000, AiPointer = 0x02031000, AiStruct = 0x02031100, LastUsedItem = 0x02031400;
    private const uint Context = 0x02032000, CalcValues = 0x02032100, Stack = 0x03007E00, Mon = 0x02033000, Evolutions = 0x02034000;
    private const uint SpeciesTable = 0x08400000;

    private static readonly Lazy<GameApiDescriptor> Build46 = new(() =>
    {
        var descriptor = ApiDescriptors.Load(GameId);
        var surface = new PlacedSurface(Symbols);
        SdkTestHost.Bind(TestMods.C, surface, descriptor);
        BehaviourDispatch.Install(descriptor, SdkTestHost.View(surface), _ => { }, _ => { });
        return descriptor;
    });

    private static readonly Dictionary<string, uint> Symbols = new()
    {
        ["gBattleMons"] = BattleMons, ["gAiThinkingStruct"] = AiPointer, ["gLastUsedItem"] = LastUsedItem, ["gSpeciesInfo"] = SpeciesTable,
    };

    private readonly GameApiDescriptor _descriptor = Build46.Value;
    private readonly List<string> _log = [];

    public BehaviourTests()
    {
        Guest.Clear(BattleMons, 4 * _descriptor.Struct("BattlePokemon").Size);
        Guest.U32(AiPointer, AiStruct);
        Guest.Clear(AiStruct, _descriptor.Struct("AiThinkingStruct").Size);
    }

    [Fact]
    public void ClaimsAreKeyedByRegistryIdentityWhicheverWayTheyNameIt()
    {
        uint levitate = Id("ABILITY_LEVITATE");

        var byName = GameBehaviours.Key(TestMods.A, GameBehaviours.Abilities, ContentRef.Base("ABILITY_LEVITATE"));
        var byId = GameBehaviours.Key(TestMods.A, GameBehaviours.Abilities, ContentRef.Of(levitate));
        var added = GameBehaviours.Key(TestMods.A, GameBehaviours.Items, ContentRef.Added(new ContentKey("sdk-test-b", "charm")));
        var unnamed = GameBehaviours.Key(TestMods.A, GameBehaviours.Moves, ContentRef.Of(900_000));

        Assert.Equal(ModKey.Parse("game:abilities/ABILITY_LEVITATE"), byName);
        Assert.Equal(byName, byId);
        Assert.Equal(ModKey.Parse("sdk-test-b:items/charm"), added);
        Assert.Equal(ModKey.Parse("game:moves/id-900000"), unnamed);
    }

    [Fact]
    public void EvolutionMethodsGetNumbersAboveTheGamesAndAKeyKeepsItsNumber()
    {
        ushort first = GameBehaviours.EvolutionMethod(TestMods.A, ModKey.Parse("sdk-test-a:evolution/numbering-one"), new Evolves(_ => false));
        ushort again = GameBehaviours.EvolutionMethod(TestMods.B, ModKey.Parse("sdk-test-a:evolution/numbering-one"), new Evolves(_ => true));
        ushort second = GameBehaviours.EvolutionMethod(TestMods.A, ModKey.Parse("sdk-test-a:evolution/numbering-two"), new Evolves(_ => false));

        Assert.True(first >= GameBehaviours.FirstModEvolutionMethod);
        Assert.Equal(first, again);
        Assert.Equal(first + 1, second);
    }

    [Fact]
    public void AnAbilitysProviderHandlesItsEventsAndTheGameHandlesTheRest()
    {
        uint overclock = Id("ABILITY_SPEED_BOOST"), other = Id("ABILITY_BLAZE");
        GameBehaviours.Ability(TestMods.A, ContentRef.Base("ABILITY_SPEED_BOOST"), new AbilityCalls(e =>
        {
            _log.Add($"{e.Case} battler={e.Battler} move={e.Move} trigger={e.ShouldTrigger}");
            return e.Case == "ABILITYEFFECT_ON_SWITCHIN" ? 7u : null;
        }));
        var router = Prepare();

        uint switchIn = Run(router.OnAbility, [Case("ABILITYEFFECT_ON_SWITCHIN"), 1, overclock, 33], stackArgs: [1], game: 99);
        uint endTurn = Run(router.OnAbility, [Case("ABILITYEFFECT_ENDTURN"), 1, overclock, 0], stackArgs: [0], game: 99);
        uint unclaimed = Run(router.OnAbility, [Case("ABILITYEFFECT_ON_SWITCHIN"), 0, other, 0], stackArgs: [1], game: 5);

        Assert.Equal((7u, 99u, 5u), (switchIn, endTurn, unclaimed));
        Assert.Equal(["ABILITYEFFECT_ON_SWITCHIN battler=1 move=33 trigger=True", "ABILITYEFFECT_ENDTURN battler=1 move=0 trigger=False"], _log);
    }

    [Fact]
    public void AnAbilityProviderThatThrowsIsUndoneAndTheGameHandlesTheEvent()
    {
        uint ability = Id("ABILITY_INTIMIDATE");
        var battler = Battler(2);
        Memory.Poke<ushort>(Field("hp").AddressIn(battler)) = 40;
        GameBehaviours.Ability(TestMods.B, ContentRef.Base("ABILITY_INTIMIDATE"), new AbilityCalls(_ =>
        {
            Memory.Poke<ushort>(Field("hp").AddressIn(battler)) = 1;
            throw new InvalidOperationException("half done");
        }));
        var router = Prepare();
        int faults = ModManager.Faults.Count;

        uint result = Run(router.OnAbility, [Case("ABILITYEFFECT_ON_SWITCHIN"), 2, ability, 0], stackArgs: [1], game: 3);

        Assert.Equal(3u, result);
        Assert.Equal(40u, Field("hp").ReadUInt(battler));
        var fault = Assert.Single(ModManager.Faults.Skip(faults));
        Assert.Equal((ModFaultKind.RetiredProvider, "IAbilityBehaviour game:abilities/ABILITY_INTIMIDATE"), (fault.Kind, fault.Where));
    }

    [Fact]
    public void AHeldItemIsChosenByItsItemIdNotItsHoldEffect()
    {
        uint leftovers = Id("ITEM_LEFTOVERS");
        Memory.Poke<uint>(Field("item").AddressIn(Battler(0))) = leftovers;
        GameBehaviours.HeldItem(TestMods.A, ContentRef.Base("ITEM_LEFTOVERS"), new ItemCalls(e =>
        {
            _log.Add($"{e.Timing} holder={e.ItemBattler} item={e.Item} effect={e.HoldEffect}");
            return 4;
        }));
        var router = Prepare();
        FakeGame.Game.Binding.TryGetFunctionAddress("Probe", out uint timing);

        uint handled = Run(router.OnItem, [0, 1, 200, timing | 1], game: 0);
        Memory.Poke<uint>(Field("item").AddressIn(Battler(0))) = Id("ITEM_POTION");
        uint other = Run(router.OnItem, [0, 1, 200, timing | 1], game: 9);

        Assert.Equal((4u, 9u), (handled, other));
        Assert.Equal([$"Probe holder=0 item={leftovers} effect=200"], _log);
    }

    [Fact]
    public void DamageModifiersApplyForTheMoveAndEachSidesAbilityAndItemInOrder()
    {
        uint move = Id("MOVE_EMBER"), attackerItem = Id("ITEM_CHARCOAL"), defenderAbility = Id("ABILITY_THICK_FAT");
        Memory.Poke<uint>(Field("item").AddressIn(Battler(0))) = attackerItem;
        Memory.Poke<uint>(Field("ability").AddressIn(Battler(1))) = defenderAbility;
        GameBehaviours.Modifier(TestMods.A, BehaviourTarget.Move(ContentRef.Base("MOVE_EMBER")), new Modifier(damage: (q, d) => { _log.Add($"move ai={q.ForAi}"); return d * 2; }));
        GameBehaviours.Modifier(TestMods.A, BehaviourTarget.Item(ContentRef.Base("ITEM_CHARCOAL")), new Modifier(damage: (_, d) => { _log.Add("attacker item"); return d + 1; }));
        GameBehaviours.Modifier(TestMods.B, BehaviourTarget.Ability(ContentRef.Base("ABILITY_THICK_FAT")), new Modifier(damage: (_, d) => { _log.Add("defender ability"); return d / 3; },
            type: (_, m) => m / 2));
        var router = Prepare();
        WriteContext(attacker: 0, defender: 1, move);

        uint hit = Run((c, next) => router.OnDamage(c, next, forAi: false), [Context], game: 100);
        uint estimate = Run((c, next) => router.OnDamage(c, next, forAi: true), [Context], game: 10);
        uint effectiveness = Run(router.OnTypeEffectiveness, [Context], game: 4096);

        Assert.Equal((67u, 7u, 2048u), (hit, estimate, effectiveness));
        Assert.Equal(["move ai=False", "attacker item", "defender ability", "move ai=True", "attacker item", "defender ability"], _log);
    }

    [Fact]
    public void AccuracyModifiersReadTheGamesCalcValues()
    {
        uint move = Id("MOVE_HYPNOSIS");
        GameBehaviours.Modifier(TestMods.A, BehaviourTarget.Move(ContentRef.Base("MOVE_HYPNOSIS")), new Modifier(accuracy: (q, a) =>
        {
            _log.Add($"attacker={q.Attacker} defender={q.Defender}");
            return 100;
        }));
        var router = Prepare();
        Guest.Clear(CalcValues, _descriptor.Struct("BattleCalcValues").Size);
        SetBits("BattleCalcValues", "battlerAtk", CalcValues, 1);
        SetBits("BattleCalcValues", "battlerDef", CalcValues, 0);
        Guest.U32(_descriptor.Access("BattleCalcValues", "move").AddressIn(CalcValues), move);

        Assert.Equal(100u, Run(router.OnAccuracy, [CalcValues, 0], game: 60));
        Assert.Equal(["attacker=1 defender=0"], _log);
    }

    [Fact]
    public void AiScorersAdjustTheScoresOfTheMovesTheyClaim()
    {
        uint howl = Id("MOVE_HOWL"), tackle = Id("MOVE_TACKLE");
        var poochyena = Battler(1);
        Guest.U32(Field("moves").ElementAddress(poochyena, 0), tackle);
        Guest.U32(Field("moves").ElementAddress(poochyena, 1), howl);
        var score = _descriptor.Access("AiThinkingStruct", "score");
        GameBehaviours.AiScorer(TestMods.A, BehaviourTarget.Move(ContentRef.Base("MOVE_HOWL")), new Scorer((q, s) => s + 100));
        var router = Prepare();

        Run(router.OnAiScores, [1, 0], game: 0, body: () =>
        {
            Memory.Poke<int>(score.ElementAddress(AiStruct, 0)) = 100;
            Memory.Poke<int>(score.ElementAddress(AiStruct, 1)) = 98;
        });

        Assert.Equal((100, 198), (Memory.Peek<int>(score.ElementAddress(AiStruct, 0)), Memory.Peek<int>(score.ElementAddress(AiStruct, 1))));
    }

    [Fact]
    public void AModEvolutionMethodIsCheckedWhenTheGamesMethodsFindNone()
    {
        var state = SdkLayout.From(_descriptor).StateLayout!;
        uint torchic = Id("SPECIES_TORCHIC"), combusken = Id("SPECIES_COMBUSKEN"), charm = Id("ITEM_NUGGET");
        ushort method = GameBehaviours.EvolutionMethod(TestMods.A, ModKey.Parse("sdk-test-a:evolution/holding-nugget"), new Evolves(q =>
        {
            _log.Add($"{q.Mode} species={q.Species} level={q.Level} item={q.HeldItem} evolving={q.Evolving}");
            return q.HeldItem == charm;
        }));
        var router = Prepare();
        int rowBytes = _descriptor.Struct("SpeciesInfo").Size;
        Guest.U32(_descriptor.Access("SpeciesInfo", "evolutions").AddressIn(SpeciesTable + (torchic * (uint)rowBytes)), Evolutions);
        Guest.Clear(Evolutions, 32);
        Guest.U16(Evolutions, method);
        Guest.U32(_descriptor.Access("Evolution", "targetSpecies").AddressIn(Evolutions), combusken);
        Guest.U16(Evolutions + 16, 0xFFFF);
        // A record made with the game-state codec itself (build 46's records are not the uniform shape SyntheticPokemon writes)
        var mon = PokemonRecord.Decode(state, new byte[state["pokemon"]]);
        typeof(PokemonRecord).GetMethod("SetSubField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(mon, [0, "bf0_species", torchic]);
        mon.HeldItem = (int)charm;
        byte[] record = mon.Encode();
        record[state["mon_level"]] = 16;
        Guest.Bytes(Mon, record);

        uint evolves = Run(router.OnEvolution, [Mon, 0, 0, 0], stackArgs: [0, 1], game: 0);
        uint gameFound = Run(router.OnEvolution, [Mon, 0, 0, 0], stackArgs: [0, 1], game: 255);

        Assert.Equal((combusken, 255u), (evolves, gameFound));
        Assert.Equal([$"EVO_MODE_NORMAL species={torchic} level=16 item={charm} evolving=True"], _log);
    }

    [Fact]
    public void EveryNameOfAnIdClaimsOneKeySoThePlayersOrderDecidesBetweenThem()
    {
        // Item 440 has two names in the build's table; the first is ITEM_BLACK_GLASSES
        uint glasses = Id("ITEM_BLACKGLASSES");
        Assert.Equal(glasses, Id("ITEM_BLACK_GLASSES"));
        var first = GameBehaviours.Key(TestMods.A, GameBehaviours.Items, ContentRef.Base("ITEM_BLACK_GLASSES"));
        Assert.Equal(first, GameBehaviours.Key(TestMods.A, GameBehaviours.Items, ContentRef.Base("ITEM_BLACKGLASSES")));
        Assert.Equal(first, GameBehaviours.Key(TestMods.A, GameBehaviours.Items, ContentRef.Of(glasses)));

        // The claim of the mod higher in the list wins whichever name each mod used (before, the name that sorted last won)
        TestMods.InTheList();
        Memory.Poke<uint>(Field("item").AddressIn(Battler(0))) = glasses;
        GameBehaviours.Modifier(TestMods.A, BehaviourTarget.Item(ContentRef.Base("ITEM_BLACKGLASSES")), new Modifier(damage: (_, d) => { _log.Add("a"); return d + 10; }));
        GameBehaviours.Modifier(TestMods.B, BehaviourTarget.Item(ContentRef.Base("ITEM_BLACK_GLASSES")), new Modifier(damage: (_, d) => { _log.Add("b"); return d + 1; }));
        var router = Prepare();
        WriteContext(attacker: 0, defender: 1, Id("MOVE_SPLASH"));

        // sdk-test-a is above sdk-test-b
        Assert.Equal(110u, Run((c, next) => router.OnDamage(c, next, forAi: false), [Context], game: 100));
        Assert.Equal(["a"], _log);

        // The player moves sdk-test-b to the top: its claim wins, with the same router
        _log.Clear();
        ModManager.SetIndex("sdk-test-b", 0);
        try
        {
            Assert.Equal(101u, Run((c, next) => router.OnDamage(c, next, forAi: false), [Context], game: 100));
            Assert.Equal(["b"], _log);
        }
        finally
        {
            ModManager.SetIndex("sdk-test-a", 0);
        }
    }

    [Fact]
    public void AModifierForAnAbilityBothSidesHaveRunsOncePerCalculation()
    {
        uint veil = Id("ABILITY_SAND_VEIL");
        Memory.Poke<uint>(Field("ability").AddressIn(Battler(2))) = veil;
        Memory.Poke<uint>(Field("ability").AddressIn(Battler(3))) = veil;
        GameBehaviours.Modifier(TestMods.A, BehaviourTarget.Ability(ContentRef.Base("ABILITY_SAND_VEIL")), new Modifier(
            damage: (_, d) => { _log.Add("damage"); return d * 2; }, type: (_, m) => m / 2, accuracy: (_, a) => a - 10));
        var router = Prepare();
        WriteContext(attacker: 2, defender: 3, Id("MOVE_POUND"));
        Guest.Clear(CalcValues, _descriptor.Struct("BattleCalcValues").Size);
        SetBits("BattleCalcValues", "battlerAtk", CalcValues, 2);
        SetBits("BattleCalcValues", "battlerDef", CalcValues, 3);

        uint hit = Run((c, next) => router.OnDamage(c, next, forAi: false), [Context], game: 50);
        uint effectiveness = Run(router.OnTypeEffectiveness, [Context], game: 4096);
        uint accuracy = Run(router.OnAccuracy, [CalcValues, 0], game: 90);

        Assert.Equal((100u, 2048u, 80u), (hit, effectiveness, accuracy));
        Assert.Equal(["damage"], _log);
    }

    [Fact]
    public void AnEvolutionQueryReportsAnItemOnlyInTheItemModesAndWhatEachModePasses()
    {
        uint stone = Id("ITEM_FIRE_STONE");
        var seen = new List<(string Mode, uint Item, uint Argument)>();
        ushort method = GameBehaviours.EvolutionMethod(TestMods.A, ModKey.Parse("sdk-test-a:evolution/mode-argument"), new Evolves(q =>
        {
            seen.Add((q.Mode, q.EvolutionItem, q.ModeArgument));
            return false;
        }));
        var router = Prepare();
        WriteEvolvingMon(method, heldItem: 0);

        // TryEvolvePokemon: the party index in EVO_MODE_BATTLE_SPECIAL, gLeveledUpInBattle in EVO_MODE_BATTLE_ONLY
        Run(router.OnEvolution, [Mon, Mode("EVO_MODE_BATTLE_SPECIAL"), 3, 0], stackArgs: [0, 0], game: 0);
        Run(router.OnEvolution, [Mon, Mode("EVO_MODE_BATTLE_ONLY"), 0b10_0101, 0], stackArgs: [0, 0], game: 0);
        Run(router.OnEvolution, [Mon, Mode("EVO_MODE_ITEM_USE"), stone, 0], stackArgs: [0, 0], game: 0);
        Run(router.OnEvolution, [Mon, Mode("EVO_MODE_ITEM_CHECK"), stone, 0], stackArgs: [0, 0], game: 0);
        Run(router.OnEvolution, [Mon, Mode("EVO_MODE_SCRIPT_TRIGGER"), 2, 0], stackArgs: [0, 0], game: 0);

        Assert.Equal([
            ("EVO_MODE_BATTLE_SPECIAL", 0u, 3u), ("EVO_MODE_BATTLE_ONLY", 0u, 0b10_0101u), ("EVO_MODE_ITEM_USE", stone, stone),
            ("EVO_MODE_ITEM_CHECK", stone, stone), ("EVO_MODE_SCRIPT_TRIGGER", 0u, 2u)], seen);
    }

    private uint Mode(string name) => Id(name);

    // Torchic, level 16, holding heldItem, whose one evolution row is a mod's method leading to Combusken
    private void WriteEvolvingMon(ushort method, uint heldItem)
    {
        var state = SdkLayout.From(_descriptor).StateLayout!;
        uint torchic = Id("SPECIES_TORCHIC"), combusken = Id("SPECIES_COMBUSKEN");
        int rowBytes = _descriptor.Struct("SpeciesInfo").Size;
        Guest.U32(_descriptor.Access("SpeciesInfo", "evolutions").AddressIn(SpeciesTable + (torchic * (uint)rowBytes)), Evolutions);
        Guest.Clear(Evolutions, 32);
        Guest.U16(Evolutions, method);
        Guest.U32(_descriptor.Access("Evolution", "targetSpecies").AddressIn(Evolutions), combusken);
        Guest.U16(Evolutions + 16, 0xFFFF);
        var mon = PokemonRecord.Decode(state, new byte[state["pokemon"]]);
        typeof(PokemonRecord).GetMethod("SetSubField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(mon, [0, "bf0_species", torchic]);
        mon.HeldItem = (int)heldItem;
        byte[] record = mon.Encode();
        record[state["mon_level"]] = 16;
        Guest.Bytes(Mon, record);
    }

    private BehaviourDispatch.Router Prepare() => BehaviourDispatch.Router.Prepare(_descriptor, SdkTestHost.View(new PlacedSurface(Symbols)), _log.Add, _log.Add) switch
    {
        var router => Clear(router),
    };

    private BehaviourDispatch.Router Clear(BehaviourDispatch.Router router)
    {
        _log.Clear();
        return router;
    }

    // Calls a handler the way the wrapped function's chain does: registers in, the game's own behaviour as next
    private static uint Run(Action<GuestContext, Action> handler, uint[] arguments, uint game, uint[]? stackArgs = null, Action? body = null)
    {
        var registers = new RecompContext { R13 = Stack };
        for (int i = 0; i < arguments.Length; i++)
        {
            switch (i)
            {
                case 0: registers.R0 = arguments[i]; break;
                case 1: registers.R1 = arguments[i]; break;
                case 2: registers.R2 = arguments[i]; break;
                default: registers.R3 = arguments[i]; break;
            }
        }

        for (int i = 0; i < (stackArgs?.Length ?? 0); i++)
        {
            Guest.U32(Stack + (uint)(4 * i), stackArgs![i]);
        }

        GuestContext.Run(registers, c => handler(c, () =>
        {
            body?.Invoke();
            c.Result = game;
        }));
        return registers.R0;
    }

    private uint Id(string name) => _descriptor.TryGetNamedValue(name, out long value) ? (uint)value : throw new KeyNotFoundException(name);

    private uint Case(string name) => Id(name);

    private uint Battler(int index) => BattleMons + (uint)(index * _descriptor.Struct("BattlePokemon").Size);

    private FieldAccess Field(string name) => _descriptor.Access("BattlePokemon", name);

    private void WriteContext(int attacker, int defender, uint move)
    {
        Guest.Clear(Context, _descriptor.Struct("DamageContext").Size);
        SetBits("DamageContext", "battlerAtk", Context, (uint)attacker);
        SetBits("DamageContext", "battlerDef", Context, (uint)defender);
        Guest.U32(_descriptor.Access("DamageContext", "move").AddressIn(Context), move);
    }

    private void SetBits(string structName, string field, uint address, uint value)
    {
        var layout = _descriptor.Struct(structName)[field];
        uint at = address + (uint)layout.Offset;
        uint word = Memory.Peek<byte>(at);
        uint mask = ((1u << layout.BitCount) - 1) << layout.BitShift;
        Memory.Poke<byte>(at) = (byte)((word & ~mask) | ((value << layout.BitShift) & mask));
    }

    private sealed class AbilityCalls(Func<AbilityEvent, uint?> onEvent) : IAbilityBehaviour
    {
        public uint? OnEvent(AbilityEvent e) => onEvent(e);
    }

    private sealed class ItemCalls(Func<ItemEvent, int?> onEvent) : IHeldItemBehaviour
    {
        public int? OnEvent(ItemEvent e) => onEvent(e);
    }

    private sealed class Evolves(Func<EvolutionQuery, bool> matches) : IEvolutionMethod
    {
        public bool Matches(EvolutionQuery query) => matches(query);
    }

    private sealed class Scorer(Func<AiScoreQuery, int, int> adjust) : IAiScorer
    {
        public int AdjustScore(AiScoreQuery query, int score) => adjust(query, score);
    }

    private sealed class Modifier(Func<DamageQuery, int, int>? damage = null, Func<DamageQuery, uint, uint>? type = null, Func<AccuracyQuery, uint, uint>? accuracy = null) : IBattleModifier
    {
        public int ModifyDamage(DamageQuery query, int value) => damage is null ? value : damage(query, value);

        public uint ModifyTypeEffectiveness(DamageQuery query, uint multiplier) => type is null ? multiplier : type(query, multiplier);

        public uint ModifyAccuracy(AccuracyQuery query, uint value) => accuracy is null ? value : accuracy(query, value);
    }
}
