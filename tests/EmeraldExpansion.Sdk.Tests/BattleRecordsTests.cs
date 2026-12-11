using System.Text;
using System.Text.Json;
using AGBModern;
using ADMG101.ModApi.Servers;
using EmeraldExpansion.Sdk.Battles;
using LibRecomp;
using LibRecomp.Mods;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Battle records: the Showdown text, the JSON, and that a battle is only recorded when a server asked for it.</summary>
public sealed class BattleRecordsTests
{
    [Fact]
    public void ShowdownLogFollowsTheProtocol()
    {
        var document = Document(
            outcome: "p1",
            turns:
            [
                Turn(1,
                    [Battler(0, 0, "Mudkip", 100, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Choice(0, "Water Gun", 1), Choice(1, "Tackle", 0)],
                    [0, 1],
                    p1: [100], p2: [50]),
                Turn(2,
                    [Battler(0, 0, "Mudkip", 90, 100), Battler(1, 1, "Poochyena", 20, 50)],
                    [Choice(0, "Water Gun", 1)],
                    [0],
                    p1: [90], p2: [20]),
            ],
            final:
            [
                Battler(0, 0, "Mudkip", 90, 100),
                Battler(1, 1, "Poochyena", 0, 50),
            ],
            finalHp: PartyHp(("player", [90]), ("opponentA", [0])),
            finalActive: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 0)]);

        string log = ShowdownLog.Build(document);

        Assert.StartsWith("|player|p1|p1\n|player|p2|p2\n|teamsize|p1|1\n|teamsize|p2|1\n|gen|9\n|gametype|singles\n", log);
        // No team preview: the JSON holds the teams, and |poke| lines would describe them twice
        Assert.DoesNotContain("|poke|", log);
        // The opening switch-ins belong to |start|, before the first turn
        Assert.Contains("|start|\n|switch|p1a: Mudkip|Mudkip, L50|100/100\n|switch|p2a: Poochyena|Poochyena, L50|50/50\n|turn|1\n", log);
        Assert.Contains("|move|p1a: Mudkip|Water Gun|p2a: Poochyena\n", log);
        Assert.Contains("|move|p2a: Poochyena|Tackle|p1a: Mudkip\n", log);
        // A turn's damage follows its moves, before the next turn; the HP is against the party record's max HP
        Assert.Contains("|-damage|p1a: Mudkip|90/100\n|-damage|p2a: Poochyena|20/100\n|turn|2\n", log);
        Assert.Contains("|-damage|p2a: Poochyena|0 fnt\n|faint|p2a: Poochyena\n|win|p1\n", log);
        Assert.EndsWith("|win|p1\n", log);
        Assert.DoesNotContain(", M|", log);
    }

    [Fact]
    public void AFaintedMonIsReplacedAfterItsDamageAndFaint()
    {
        var document = Document(
            outcome: "p1",
            turns:
            [
                Turn(1,
                    [Battler(0, 0, "Mewtwo", 353, 353, 100), Battler(1, 1, "Blissey", 330, 330)],
                    [Choice(0, "Dragon Claw", 1), Choice(1, "Pound", 0)],
                    [0, 1],
                    p1: [353], p2: [330, 16],
                    active: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 0)]),
                Turn(2,
                    [Battler(0, 0, "Mewtwo", 353, 353, 100), Battler(1, 1, "Wurmple", 16, 16, 3)],
                    [Choice(0, "Dragon Claw", 1)],
                    [0],
                    p1: [353], p2: [0, 16],
                    active: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 1)]),
            ],
            final:
            [
                Battler(0, 0, "Mewtwo", 353, 353, 100),
                Battler(1, 1, "Wurmple", 0, 16, 3),
            ],
            p1: [Mon("Mewtwo", 100, 353)],
            p2: [Mon("Blissey", 50, 330, "opponentA", 0), Mon("Wurmple", 3, 16, "opponentA", 1)],
            finalHp: PartyHp(("player", [353]), ("opponentA", [0, 0])),
            finalActive: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 1)]);

        string log = ShowdownLog.Build(document);

        // Blissey's damage and faint come before the replacement switch-in, which is before the next |turn|
        Assert.Contains(
            "|-damage|p2a: Blissey|0 fnt\n|faint|p2a: Blissey\n|switch|p2a: Wurmple|Wurmple, L3|16/16\n|turn|2\n",
            log);
        // Mewtwo moved first and knocked Blissey out, so the move it chose at the boundary never ran
        Assert.DoesNotContain("|move|p2a: Blissey|Pound|", log);
        Assert.DoesNotContain(", M|", log);
        int opening = log.IndexOf("|switch|p2a: Blissey", StringComparison.Ordinal);
        int firstTurn = log.IndexOf("|turn|1\n", StringComparison.Ordinal);
        Assert.True(opening >= 0 && firstTurn > opening, log);
        int faint = log.IndexOf("|faint|p2a: Wurmple", StringComparison.Ordinal);
        int win = log.IndexOf("|win|p1\n", StringComparison.Ordinal);
        Assert.True(faint >= 0 && win > faint, log);
    }

    [Fact]
    public void AChosenSwitchIsWrittenInTheTurnsOrder()
    {
        var document = Document(
            outcome: "p1",
            turns:
            [
                Turn(1,
                    [Battler(0, 0, "Mudkip", 100, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Switch(0, 1), Choice(1, "Tackle", 0)],
                    [0, 1],
                    p1: [100, 100], p2: [50],
                    active: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 0)]),
                Turn(2,
                    [Battler(0, 0, "Marshtomp", 100, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Choice(0, "Water Gun", 1)],
                    [0],
                    p1: [100, 100], p2: [50],
                    active: [new BattleRecordActive(0, "player", 1), new BattleRecordActive(1, "opponentA", 0)]),
            ],
            final:
            [
                Battler(0, 0, "Marshtomp", 100, 100),
                Battler(1, 1, "Poochyena", 50, 50),
            ],
            p1: [Mon("Mudkip", 50, 100, "player", 0), Mon("Marshtomp", 50, 100, "player", 1)],
            p2: [Mon("Poochyena", 50, 100, "opponentA", 0)],
            finalHp: PartyHp(("player", [100, 100]), ("opponentA", [50])),
            finalActive: [new BattleRecordActive(0, "player", 1), new BattleRecordActive(1, "opponentA", 0)]);

        string log = ShowdownLog.Build(document);

        // The chosen switch runs in turn 1's order, in place of the switch action, and is not repeated after the turn
        Assert.Contains(
            "|turn|1\n|switch|p1a: Marshtomp|Marshtomp, L50|100/100\n|move|p2a: Poochyena|Tackle|p1a: Mudkip\n|turn|2\n",
            log);
        Assert.Equal(2, Occurrences(log, "|switch|p1a:"));
        Assert.Equal(1, Occurrences(log, "|switch|p1a: Marshtomp"));
    }

    [Fact]
    public void AChosenSwitchShowsItsHpBeforeTheTurnsDamage()
    {
        var document = Document(
            outcome: "p1",
            turns:
            [
                Turn(1,
                    [Battler(0, 0, "Mudkip", 100, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Switch(0, 1), Choice(1, "Tackle", 0)],
                    [0, 1],
                    p1: [100, 100], p2: [50],
                    active: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 0)]),
                Turn(2,
                    [Battler(0, 0, "Marshtomp", 60, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Choice(0, "Water Gun", 1)],
                    [0],
                    p1: [100, 60], p2: [50],
                    active: [new BattleRecordActive(0, "player", 1), new BattleRecordActive(1, "opponentA", 0)]),
            ],
            final:
            [
                Battler(0, 0, "Marshtomp", 60, 100),
                Battler(1, 1, "Poochyena", 50, 50),
            ],
            p1: [Mon("Mudkip", 50, 100, "player", 0), Mon("Marshtomp", 50, 100, "player", 1)],
            p2: [Mon("Poochyena", 50, 100, "opponentA", 0)],
            finalHp: PartyHp(("player", [100, 60]), ("opponentA", [50])),
            finalActive: [new BattleRecordActive(0, "player", 1), new BattleRecordActive(1, "opponentA", 0)]);

        string log = ShowdownLog.Build(document);

        // Marshtomp came in at full HP and was hit later in the turn: the switch shows 100/100, then the damage line
        Assert.Contains(
            "|turn|1\n|switch|p1a: Marshtomp|Marshtomp, L50|100/100\n|move|p2a: Poochyena|Tackle|p1a: Mudkip\n|-damage|p1a: Marshtomp|60/100\n|turn|2\n",
            log);
    }

    [Fact]
    public void ATrainerBattleNamesThePartnerAndSkipsTheNoOpponentMarker()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("trainer");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        uint trainer = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_TRAINER");
        uint doubles = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_DOUBLE");
        uint partner = (uint)FakeGame.Layout.Constant("BATTLE_TYPE_INGAME_PARTNER");
        StartBattle(trainer | doubles | partner);
        Memory.Poke<byte>(Address("gBattlersCount")) = 3;
        uint parameters = Address("gTrainerBattleParameter");
        Memory.Poke<uint>(
            FakeGame.Layout.Access("_TrainerBattleParameter", "opponentA").AddressIn(parameters)) =
            Named("TRAINER_CALVIN_1");
        // Build 46 writes 0xFFFF in the second-opponent field when a double battle has one opponent
        Memory.Poke<uint>(
            FakeGame.Layout.Access("_TrainerBattleParameter", "opponentB").AddressIn(parameters)) = 0xFFFF;
        Memory.Poke<uint>(Address("gPartnerTrainerId")) = (uint)FakeGame.Layout.Constant("TRAINER_PARTNER_STEVEN");

        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        using var parsed = JsonDocument.Parse(save.Json);
        var trainers = parsed.RootElement.GetProperty("trainers").EnumerateArray().Select(t => t.GetString()).ToList();
        // The partner comes first, named by its layout constant as the trainer table has no entry for MAX_TRAINERS_COUNT +
        // partner; then the one real opponent, as 0xFFFF names no second trainer
        Assert.Equal(new[] { "TRAINER_PARTNER_STEVEN", "TRAINER_CALVIN_1" }, trainers);
    }

    [Fact]
    public void ATransformationIsNotASwitch()
    {
        var document = Document(
            outcome: "p1",
            turns:
            [
                Turn(1,
                    [Battler(0, 0, "Mudkip", 100, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Choice(0, "Water Gun", 1)],
                    [0],
                    p1: [100], p2: [50]),
                Turn(2,
                    [Battler(0, 0, "Marshtomp", 100, 100), Battler(1, 1, "Poochyena", 50, 50)],
                    [Choice(0, "Water Gun", 1)],
                    [0],
                    p1: [100], p2: [50]),
            ],
            final:
            [
                Battler(0, 0, "Marshtomp", 100, 100),
                Battler(1, 1, "Poochyena", 50, 50),
            ],
            finalHp: PartyHp(("player", [100]), ("opponentA", [50])),
            finalActive: [new BattleRecordActive(0, "player", 0), new BattleRecordActive(1, "opponentA", 0)]);

        string log = ShowdownLog.Build(document);

        // The party slot and trainer are the same, so the changed species name is not a switch
        Assert.Equal(1, Occurrences(log, "|switch|p1a:"));
        Assert.DoesNotContain("|switch|p1a: Marshtomp", log);
    }

    [Fact]
    public void JsonCarriesNoPlayerOrCharacterNames()
    {
        var document = Document(
            outcome: "p2",
            trainers: ["TRAINER_ROXANNE_1"],
            mapSection: "MAPSEC_RUSTBORO_CITY");

        string json = Encoding.UTF8.GetString(BattleRecordsJson.Serialize(document));
        using var parsed = JsonDocument.Parse(json);
        var names = new HashSet<string>();
        Collect(parsed.RootElement, names);

        Assert.DoesNotContain("nickname", names);
        Assert.DoesNotContain("otName", names);
        Assert.DoesNotContain("playerName", names);
        Assert.DoesNotContain("trainerName", names);
        Assert.DoesNotContain("characterName", names);
        Assert.Contains("trainers", names);
        Assert.Contains("mapSection", names);
        Assert.Contains("TRAINER_ROXANNE_1", json);
        Assert.Contains("MAPSEC_RUSTBORO_CITY", json);
    }

    [Fact]
    public void ARememberedNicknameAndOtNameAreNotInTheRecord()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("wild");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        Memory.Poke<byte>(Address("gBattlersCount")) = 1;
        var state = FakeGame.Layout.StateLayout!;
        Guest.Bytes(Address("gParties"), SyntheticPokemon.Party(state, 24, 0x5DD8, mon =>
        {
            mon.Sub(0, "bf0_species", 1);
            mon.PartyU8("mon_level", 5);
            mon.PartyU16("mon_hp", 19);
            mon.PartyU16("mon_maxHP", 21);
            mon.Nickname("ZIGGY");
            mon.OtName("MAY");
        }));
        Guest.U8(Address("gPartiesCount"), 0);

        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        Assert.DoesNotContain("ZIGGY", Encoding.UTF8.GetString(save.Json));
        Assert.DoesNotContain("MAY", save.ShowdownLog);
    }

    [Fact]
    public void JsonCarriesEachChoiceMoveSlot()
    {
        var document = Document(
            outcome: "p1",
            turns:
            [
                Turn(1,
                    [Battler(0, 0, "Mudkip", 100, 100)],
                    [Choice(0, "Water Gun", 1, moveSlot: 2)],
                    [0]),
            ]);

        string json = Encoding.UTF8.GetString(BattleRecordsJson.Serialize(document));
        using var parsed = JsonDocument.Parse(json);
        var choice = parsed.RootElement.GetProperty("turns").EnumerateArray().First()
            .GetProperty("choices").EnumerateArray().First();
        Assert.Equal(2, choice.GetProperty("moveSlot").GetInt32());
    }

    [Fact]
    public void NothingIsSavedWhenNoServerAttachedTheService()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        var server = new FakeServer();
        // Attaching after the battle started cannot record a battle that had no service at its start
        BattleRecordsHub.Instance.Attach(server);
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        Assert.Empty(server.Saves);
    }

    [Fact]
    public void AServerKindRecordsOneBattleAndNothingWhileItRuns()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("wild");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Assert.Empty(server.Saves);

        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        Assert.Equal("wild", save.Kind);
        Assert.EndsWith("|win|p1\n", save.ShowdownLog);
        using var parsed = JsonDocument.Parse(save.Json);
        var root = parsed.RootElement;
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal("wild", root.GetProperty("kind").GetString());
        Assert.Equal("setting", root.GetProperty("reason").GetString());
        Assert.Equal("p1", root.GetProperty("outcome").GetString());
        Assert.Equal(1, root.GetProperty("turns").GetArrayLength());
        Assert.Equal("singles", root.GetProperty("type").GetString());
    }

    [Fact]
    public void ARequestRecordsABattleTheServerDoesNotAndSaysWhy()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        BattleRecordsHub.Instance.Attach(server);
        string? modId = null;
        using var session = RecordingSession(game =>
        {
            modId = game.Mod.Manifest.Id;
            game.BattleRecords.Request(info => info.Kind == BattleKind.Wild);
        });

        StartBattle();
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        using var parsed = JsonDocument.Parse(save.Json);
        Assert.Equal($"mod:{modId}", parsed.RootElement.GetProperty("reason").GetString());
    }

    [Fact]
    public void APartyWhoseCountIsZeroIsRecordedFromItsSlots()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("wild");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        Memory.Poke<byte>(Address("gBattlersCount")) = 1;
        // A link battle never works out the opponent's party count: gPartiesCount stays 0 while the party's slots hold Pokémon.
        // The player's party is given that same state here, so the recorder must follow the slots, not the count
        var state = FakeGame.Layout.StateLayout!;
        Guest.Bytes(Address("gParties"), SyntheticPokemon.Party(state, 24, 0x5DD8, mon =>
        {
            mon.Sub(0, "bf0_species", 1);
            mon.PartyU8("mon_level", 5);
            mon.PartyU16("mon_hp", 19);
            mon.PartyU16("mon_maxHP", 21);
        }));
        Guest.U8(Address("gPartiesCount"), 0);

        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        using var parsed = JsonDocument.Parse(save.Json);
        var root = parsed.RootElement;
        var recorded = Assert.Single(root.GetProperty("sides").GetProperty("p1").GetProperty("party").EnumerateArray());
        Assert.Equal(1, recorded.GetProperty("species").GetInt32());
        Assert.Equal("player", recorded.GetProperty("trainer").GetString());
        var turn = root.GetProperty("turns").EnumerateArray().First();
        Assert.Equal(19, Assert.Single(turn.GetProperty("partyHp").GetProperty("player").EnumerateArray()).GetInt32());
        Assert.Contains("|teamsize|p1|1\n", save.ShowdownLog);
    }

    [Fact]
    public void AChosenMoveIsReadForEveryBattler()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("wild");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        Memory.Poke<byte>(Address("gBattlersCount")) = 3;
        Guest.Clear(Address("gChosenActionByBattler"), 3);
        // Each enum Move is four bytes: battler 1 chose 33, battler 2 chose 45
        Guest.U32(Address("gChosenMoveByBattler") + 0, 0);
        Guest.U32(Address("gChosenMoveByBattler") + 4, 33);
        Guest.U32(Address("gChosenMoveByBattler") + 8, 45);

        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        using var parsed = JsonDocument.Parse(save.Json);
        var choices = parsed.RootElement.GetProperty("turns").EnumerateArray().First()
            .GetProperty("choices").EnumerateArray().ToList();
        Assert.Equal(3, choices.Count);
        Assert.Equal(0, choices[0].GetProperty("move").GetInt32());
        Assert.Equal(33, choices[1].GetProperty("move").GetInt32());
        Assert.Equal(45, choices[2].GetProperty("move").GetInt32());
    }

    [Fact]
    public void ATurnBoundaryCallsTheGameWithTheBoundarysOwnContext()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("wild");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        Memory.Poke<byte>(Address("gBattlersCount")) = 2;
        var state = FakeGame.Layout.StateLayout!;
        Guest.Bytes(Address("gParties"), SyntheticPokemon.Party(state, 24, 0x5DD8, mon =>
        {
            mon.Sub(0, "bf0_species", 1);
            mon.PartyU8("mon_level", 5);
            mon.PartyU16("mon_hp", 19);
            mon.PartyU16("mon_maxHP", 21);
        }));
        Guest.Clear(Address("gPartiesCount"), 4);

        // StartBattle and the boundary run in different callbacks. The capture used to keep BattleStarted's GuestContext and
        // ask GetBattlerTrainer with it here; a returned context throws when used, so this boundary recorded no turn and no
        // parties (the fake's contexts, like the host's, refuse use after their callback returns)
        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        using var parsed = JsonDocument.Parse(save.Json);
        var root = parsed.RootElement;
        var turn = Assert.Single(root.GetProperty("turns").EnumerateArray());
        Assert.Equal(2, turn.GetProperty("choices").GetArrayLength());
        Assert.Equal(19, Assert.Single(turn.GetProperty("partyHp").GetProperty("player").EnumerateArray()).GetInt32());
        var active = turn.GetProperty("active").EnumerateArray().ToList();
        Assert.Equal("player", active[0].GetProperty("trainer").GetString());
        Assert.Equal("opponentA", active[1].GetProperty("trainer").GetString());
        var p1 = root.GetProperty("sides").GetProperty("p1").GetProperty("party").EnumerateArray().ToList();
        Assert.Equal("player", Assert.Single(p1).GetProperty("trainer").GetString());
    }

    [Fact]
    public void ASecondBattleReplacesAnUnfinishedCapture()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("wild");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle();
        Memory.Poke<ushort>(Address("gBattleWeather")) = 0x08;
        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");

        // The earlier battle ended without its record (a reset or an error the SDK saw no end for): the game is out of
        // battle, but no BattleEnded was raised. BattleStarted is raised only on the transition into battle (GameEvents
        // reads gMain.inBattle before and after CB2_InitBattleInternal), so clear the flag or the second start never
        // reaches the recorder
        Memory.Poke<byte>(FakeAccessors.InBattleByte) = 0;

        // A new battle starts on the same machine; only its turns are kept
        StartBattle();
        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("ReturnFromBattleToOverworld");

        var save = Assert.Single(server.Saves);
        using var parsed = JsonDocument.Parse(save.Json);
        var turns = parsed.RootElement.GetProperty("turns").EnumerateArray().ToList();
        Assert.Single(turns);
        Assert.Equal("none", turns[0].GetProperty("weather").GetString());
    }

    [Fact]
    public void ALinkBattlesChildSavesNothing()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("link");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        StartBattle((uint)FakeGame.Layout.Constant("BATTLE_TYPE_LINK"));
        // IsLinkMaster stays 0 in the fake game: this machine is the child, so the first boundary drops the capture
        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("CB2_ReturnFromCableClubBattle");

        Assert.Empty(server.Saves);
    }

    [Fact]
    public void ALinkErrorDropsTheCapture()
    {
        FakeAccessors.Reset();
        BattleRecordsHub.ResetForTests();
        var server = new FakeServer();
        server.Record("link");
        BattleRecordsHub.Instance.Attach(server);
        using var session = RecordingSession(game => _ = game.BattleRecords);

        Memory.Poke<byte>(FakeGame.LinkMaster) = 1;
        StartBattle((uint)FakeGame.Layout.Constant("BATTLE_TYPE_LINK"));
        FakeAccessors.Run("SetActionsAndBattlersTurnOrder");
        // CB2_LinkError ends the battle instead of Link.BattleEnded; half a match has no result to record
        FakeAccessors.Run("CB2_LinkError");
        Memory.Poke<byte>(Address("gBattleOutcome")) = 1;
        FakeAccessors.Run("CB2_ReturnFromCableClubBattle");

        Assert.Empty(server.Saves);
    }

    /// <summary>
    /// A session over the fake game with the recorder installed and build 46's descriptor registered. The generated views
    /// take their offsets from the registered build's descriptor, so every test that runs the recorder binds it here
    /// instead of depending on an earlier test in the run having done so.
    /// </summary>
    private static ModSession RecordingSession(Action<ExpansionGame>? configure = null) =>
        ModSession.Load(ModLoadFailurePolicy.StopGame, mod =>
        {
            var game = ModSession.Attach(mod);
            ExpansionSdk.RegisterTarget(Target.RomSha1);
            configure?.Invoke(game);
        });

    private static void StartBattle(uint typeFlags = 0)
    {
        // A test's battle state starts from nothing: the battlers' slots, the choice arrays and the globals set below
        Guest.Clear(Address("gBattleMons"), 4 * FakeGame.Layout.Struct("BattlePokemon").Size);
        Guest.Clear(Address("gChosenActionByBattler"), 4);
        Guest.Clear(Address("gChosenMoveByBattler"), 16);
        Guest.Clear(Address("gBattlerByTurnOrder"), 4);
        Guest.Clear(Address("gBattlerPartyIndexes"), 4);
        Memory.Poke<ushort>(Address("gBattleWeather")) = 0;
        Memory.Poke<byte>(Address("gBattleOutcome")) = 0;
        Memory.Poke<uint>(Address("gBattleTypeFlags")) = typeFlags;
        Memory.Poke<byte>(Address("gBattlersCount")) = 0;
        Memory.Poke<uint>(Address("gBattleStruct")) = 0;
        Memory.Poke<uint>(Address("gPartnerTrainerId")) = 0;
        FakeAccessors.BattleInitCommits = true;
        FakeAccessors.Run("CB2_InitBattleInternal");
    }

    private static uint Named(string name) =>
        FakeGame.Layout.Descriptor.TryGetNamedValue(name, out long value)
            ? checked((uint)value)
            : throw new InvalidOperationException($"The fake game has no named value {name}.");

    private static uint Address(string name) =>
        FakeGame.Game.Binding.FindData(name, out uint address) == SymbolLookup.Found
            ? address
            : throw new InvalidOperationException($"The fake game has no data symbol {name}.");

    private static BattleRecordDocument Document(
        string outcome,
        IReadOnlyList<BattleRecordTurn>? turns = null,
        IReadOnlyList<BattleRecordBattler>? final = null,
        IReadOnlyList<string>? trainers = null,
        string mapSection = "MAPSEC_LITTLEROOT_TOWN",
        IReadOnlyList<BattleRecordMon>? p1 = null,
        IReadOnlyList<BattleRecordMon>? p2 = null,
        IReadOnlyDictionary<string, IReadOnlyList<int>>? finalHp = null,
        IReadOnlyList<BattleRecordActive>? finalActive = null)
    {
        var party = new BattleRecordSide(p1 ?? [Mon("Mudkip")]);
        var enemy = new BattleRecordSide(p2 ?? [Mon("Poochyena", trainer: "opponentA")]);
        return new BattleRecordDocument(
            1,
            "5a45e68530ff1854b3ee51fd9133c3cec5d0cc6f",
            "2026-01-01T00:00:00.0000000Z",
            "wild",
            "setting",
            trainers ?? [],
            mapSection,
            "singles",
            new BattleRecordSides(party, enemy),
            turns ?? [],
            outcome,
            new BattleRecordFinalState(final ?? [], finalHp ?? PartyHp(), finalActive ?? []));
    }

    private static BattleRecordMon Mon(
        string name, int level = 50, int maxHp = 100, string trainer = "player", int slot = 0, bool egg = false) => new(
        trainer, slot, 1, name, egg, level, [33, 45, 0, 0], ["Water Gun", "Growl", "", ""], 0, "", 0, "", 0, "", maxHp, maxHp,
        [31, 31, 31, 31, 31, 31], [0, 0, 0, 0, 0, 0], [100, 50, 50, 50, 60, 60]);

    private static BattleRecordTurn Turn(
        int turn,
        IReadOnlyList<BattleRecordBattler> battlers,
        IReadOnlyList<BattleRecordChoice> choices,
        IReadOnlyList<int> order,
        IReadOnlyList<int>? p1 = null,
        IReadOnlyList<int>? p2 = null,
        IReadOnlyList<BattleRecordActive>? active = null) =>
        new(
            turn,
            "none",
            battlers,
            choices,
            order,
            PartyHp(
                ("player", (p1 ?? [.. battlers.Where(b => b.Side == 0).Select(b => b.Hp)]).ToArray()),
                ("opponentA", (p2 ?? [.. battlers.Where(b => b.Side == 1).Select(b => b.Hp)]).ToArray())),
            active ?? [.. battlers.Select(b => new BattleRecordActive(b.Battler, b.Side == 0 ? "player" : "opponentA", 0))]);

    private static BattleRecordBattler Battler(int battler, int side, string name, int hp, int maxHp, int level = 50) =>
        new(battler, side, 1, name, level, hp, maxHp, 0, 0, "", [0, 0, 0, 0, 0, 0, 0, 0]);

    private static BattleRecordChoice Choice(int battler, string move, int target, int moveSlot = 0) =>
        new(battler, 0, 33, move, moveSlot, target, 0xFF, true);

    private static BattleRecordChoice Switch(int battler, int slot) =>
        new(battler, 1, 0, "", -1, 0, slot, false);

    private static IReadOnlyDictionary<string, IReadOnlyList<int>> PartyHp(params (string Trainer, int[] Hp)[] parties) =>
        parties.ToDictionary(party => party.Trainer, party => (IReadOnlyList<int>)party.Hp);

    private static int Occurrences(string text, string value)
    {
        int count = 0;
        for (int index = text.IndexOf(value, StringComparison.Ordinal); index >= 0;
            index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static void Collect(JsonElement element, HashSet<string> names)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                names.Add(property.Name);
                Collect(property.Value, names);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Collect(item, names);
            }
        }
    }

    private sealed class FakeServer : IServerBattleRecords
    {
        private readonly HashSet<string> _kinds = new(StringComparer.Ordinal);

        public IReadOnlySet<string> RecordedKinds => _kinds;

        public List<SavedRecord> Saves { get; } = [];

        public void Record(string kind) => _kinds.Add(kind);

        public void Save(string kind, ReadOnlyMemory<byte> json, string showdownLog) =>
            Saves.Add(new SavedRecord(kind, json.ToArray(), showdownLog));

        public sealed record SavedRecord(string Kind, byte[] Json, string ShowdownLog);
    }
}
