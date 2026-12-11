using ADMG101.ModApi;
using ADMG101.ModApi.Content;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Maps;
using EmeraldExpansion.Sdk.Scripts;
using EmeraldExpansion.Sdk.Travel;
using LibRecomp;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Fast travel without a running game: Captain and destination validation, per-map local ID assignment, gate evaluation
/// against Hoenn and Kanto flags, default lines and currency encoding, and the Captain's generated script and map patch.
/// </summary>
public sealed class FastTravelTests
{
    private static readonly Lazy<ScriptEncoding> Build46 = new(() => ScriptEncoding.For(FakeGame.Layout));
    private static readonly TravelSpot Lilycove = new(ContentRef.Base("MAP_LILYCOVE_CITY"), 20, 12);
    private static readonly TravelSpot Vermilion = new(ContentRef.Base("MAP_VERMILION_CITY"), 18, 22);
    private static readonly TravelSpot Slateport = new(ContentRef.Base("MAP_SLATEPORT_CITY"), 15, 10);

    private static ExpansionGame FreshGame()
    {
        ExpansionSdk.ResetForTests();
        return SdkTestHost.Game(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);
    }

    private static void WithRegistries(Action<ExpansionGame> test)
    {
        ExpansionSdk.ResetForTests();
        ScriptRegistry.Reset();
        MapComposer.Reset();
        ContentRegistry.Reset();
        try
        {
            var game = SdkTestHost.Game(TestMods.A, FakeGame.Layout, FakeGame.Game.Binding, isValidatedBuild: false);
            var text = FakeGame.Layout.StateLayout!.Text!;
            ExpansionContent.Install(FakeGame.Layout.Descriptor, null, value => text.Encode(value, value.Length + 1, value.Length));
            ScriptRegistry.Install(Build46.Value, _ => { }, _ => { });
            test(game);
        }
        finally
        {
            ExpansionSdk.ResetForTests();
            ScriptRegistry.Reset();
            MapComposer.Reset();
            ContentRegistry.Reset();
        }
    }

    private static TravelDestination Destination(string name = "vermilion", string menuName = "VERMILION CITY", TravelSpot? landsAt = null) => new()
    {
        Name = name,
        MenuName = menuName,
        LandsAt = landsAt ?? Vermilion,
    };

    private static TravelCaptain Captain(string name = "lilycove", TravelSpot? spot = null, IReadOnlyList<TravelDestination>? destinations = null) => new()
    {
        Name = name,
        Spot = spot ?? Lilycove,
        Destinations = destinations ?? [Destination()],
    };

    [Fact]
    public void RejectsInvalidCaptainsAndDestinations()
    {
        WithRegistries(game =>
        {
            var travel = game.FastTravel;

            Assert.Throws<ArgumentNullException>(() => travel.AddCaptain(null!));

            // Invalid Captain names (only [a-z0-9-])
            foreach (string badName in (string[])["", "Lilycove", "a_b", "a b", "a:b"])
            {
                var err = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain(badName)));
                Assert.Contains("Name", err.Message);
            }

            // Invalid destination names and duplicate destination names within a Captain
            foreach (string badName in (string[])["", "Vermilion", "a_b", "a b", "a:b"])
            {
                var err = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain(destinations: [Destination(badName)])));
                Assert.Contains("Name", err.Message);
            }

            var dupDestErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain(destinations: [Destination("vermilion"), Destination("vermilion", "VERMILION 2")])));
            Assert.Contains("Name", dupDestErr.Message);

            // Destination count: 0 or > 8
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain(destinations: [])));
            var nine = Enumerable.Range(1, 9).Select(i => Destination($"dest-{i}", $"DEST {i}")).ToArray();
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain(destinations: nine)));

            // MenuName: empty or over 16 characters
            var emptyMenuErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain(destinations: [Destination("empty", "")])));
            Assert.Contains("MenuName", emptyMenuErr.Message);
            var longMenuErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain(destinations: [Destination("long", "12345678901234567")])));
            Assert.Contains("MenuName", longMenuErr.Message);

            // Price > 0 without Ticket
            var noTicketErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain() with { Price = 500, Ticket = null }));
            Assert.Contains("Ticket", noTicketErr.Message);

            // Badges outside 1-8, blank Flag, null When, unknown flag
            Assert.Throws<ArgumentOutOfRangeException>(() => TravelGate.Badges(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => TravelGate.Badges(9));
            Assert.Throws<ArgumentNullException>(() => TravelGate.Flag(null!));
            Assert.Throws<ArgumentException>(() => TravelGate.Flag(" "));
            Assert.Throws<ArgumentNullException>(() => TravelGate.When(null!));
            Assert.Throws<KeyNotFoundException>(() => travel.AddCaptain(Captain(destinations: [Destination() with { Opens = TravelGate.Flag("FLAG_NO_SUCH_FLAG") }])));

            // LocalId out of range (0 is auto, 1-239 explicit, excluding 127 / LOCALID_CAMERA)
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain() with { LocalId = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain() with { LocalId = 127 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain() with { LocalId = 240 }));

            // Negative coordinates
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain(spot: new TravelSpot(Lilycove.Map, -1, 0))));
            Assert.Throws<ArgumentOutOfRangeException>(() => travel.AddCaptain(Captain(destinations: [Destination(landsAt: new TravelSpot(Vermilion.Map, 0, -1))])));

            // Valid baseline Captain (16-char MenuName, priced with Ticket, explicit LocalId)
            var ticket = ContentRef.Base("ITEM_SS_TICKET");
            travel.AddCaptain(new TravelCaptain
            {
                Name = "lilycove",
                Spot = Lilycove,
                LocalId = 200,
                Price = 500,
                Ticket = ticket,
                Destinations = [Destination("vermilion", "1234567890123456")],
            });

            // Duplicate Captain name
            var dupCaptainErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain("lilycove", spot: new TravelSpot(Lilycove.Map, 10, 10))));
            Assert.Contains("Name", dupCaptainErr.Message);

            // Two Captains on the same map tile
            var sameSpotErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain("lilycove-2", spot: Lilycove)));
            Assert.Contains("Spot", sameSpotErr.Message);

            // Two Captains on the same map with the same LocalId
            var sameLocalIdErr = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain("other-spot", spot: new TravelSpot(Lilycove.Map, 10, 10)) with { LocalId = 200 }));
            Assert.Contains("LocalId", sameLocalIdErr.Message);

            // Same LocalId on a different map is allowed
            travel.AddCaptain(Captain("vermilion-captain", spot: Vermilion, destinations: [Destination("lilycove", "LILYCOVE", Lilycove)]) with { LocalId = 200 });
        });
    }

    [Fact]
    public void AutoPicksLocalIdsFrom220DownPerMap()
    {
        WithRegistries(game =>
        {
            var travel = game.FastTravel;

            travel.AddCaptain(Captain("lily-a", spot: Lilycove));
            travel.AddCaptain(Captain("lily-explicit", spot: new TravelSpot(Lilycove.Map, 5, 5)) with { LocalId = 219 });
            travel.AddCaptain(Captain("lily-b", spot: new TravelSpot(Lilycove.Map, 6, 5)));
            travel.AddCaptain(Captain("vermilion-a", spot: Vermilion, destinations: [Destination("lilycove", "LILYCOVE", Lilycove)]));

            var patches = MapComposer.Current!.Patches;
            Assert.Equal(4, patches.Count);
            Assert.Equal(220, patches[0].Patch.AddedObjects[0].LocalId);
            Assert.Equal(219, patches[1].Patch.AddedObjects[0].LocalId);
            Assert.Equal(218, patches[2].Patch.AddedObjects[0].LocalId);
            Assert.Equal(220, patches[3].Patch.AddedObjects[0].LocalId);
        });
    }

    [Fact]
    public void GatesEvaluateAlwaysNeverChampionBadgesFlagAndWhen()
    {
        FakeAccessors.Reset(layout: FakeGame.Layout);
        var game = FreshGame();
        var contextLayout = new ScriptContextLayout(Build46.Value);
        uint hoennClear = game.Flags.IdOf("FLAG_SYS_GAME_CLEAR");
        uint kantoClear = (uint)game.Ids.Tables["regionalFlags"]["ADMG_KANTO_FLAG_SYS_GAME_CLEAR"];
        uint hoennBadge1 = game.Flags.IdOf("FLAG_BADGE01_GET");
        uint kantoBadge1 = (uint)game.Ids.Tables["regionalFlags"]["ADMG_KANTO_FLAG_BADGE01_GET"];
        uint customFlag = game.Flags.IdOf("FLAG_UNUSED_0x020");

        Threads.InContext(new RecompContext { R13 = 0x03007E00 }, ctx =>
        {
            var call = new ScriptCall(game, contextLayout, ctx, 0x02036000, "test:script");

            Assert.True(TravelGate.Always.Evaluate(game, call));
            Assert.False(TravelGate.Never.Evaluate(game, call));

            // Champion: neither set -> false; Hoenn set -> true; Kanto alone -> true
            Assert.False(TravelGate.Champion.Evaluate(game, call));
            game.Flags.Set(ctx, hoennClear);
            Assert.True(TravelGate.Champion.Evaluate(game, call));
            game.Flags.Clear(ctx, hoennClear);
            game.Flags.Set(ctx, kantoClear);
            Assert.True(TravelGate.Champion.Evaluate(game, call));
            game.Flags.Clear(ctx, kantoClear);
            Assert.False(TravelGate.Champion.Evaluate(game, call));

            // Badges(3): 2 Hoenn + 2 Kanto is still false (per region); 3 in either passes
            var threeBadges = TravelGate.Badges(3);
            game.Flags.Set(ctx, hoennBadge1);
            game.Flags.Set(ctx, hoennBadge1 + 1);
            game.Flags.Set(ctx, kantoBadge1);
            game.Flags.Set(ctx, kantoBadge1 + 1);
            Assert.False(threeBadges.Evaluate(game, call));

            game.Flags.Set(ctx, hoennBadge1 + 2);
            Assert.True(threeBadges.Evaluate(game, call));
            game.Flags.Clear(ctx, hoennBadge1 + 2);
            Assert.False(threeBadges.Evaluate(game, call));

            game.Flags.Set(ctx, kantoBadge1 + 2);
            Assert.True(threeBadges.Evaluate(game, call));

            // Flag (Hoenn and Kanto)
            var hoennFlagGate = TravelGate.Flag("FLAG_UNUSED_0x020");
            Assert.False(hoennFlagGate.Evaluate(game, call));
            game.Flags.Set(ctx, customFlag);
            Assert.True(hoennFlagGate.Evaluate(game, call));

            var kantoFlagGate = TravelGate.Flag("ADMG_KANTO_FLAG_SYS_GAME_CLEAR");
            Assert.False(kantoFlagGate.Evaluate(game, call));
            game.Flags.Set(ctx, kantoClear);
            Assert.True(kantoFlagGate.Evaluate(game, call));

            // When
            ScriptCall? seen = null;
            Assert.True(TravelGate.When(c => { seen = c; return true; }).Evaluate(game, call));
            Assert.Same(call, seen);
            Assert.False(TravelGate.When(_ => false).Evaluate(game, call));
        });
    }

    [Fact]
    public void DefaultLinesMatchDesignAndEncodeWithCurrencySign()
    {
        var lines = TravelLines.Default;
        Assert.Equal("Ahoy! My balloons fly to faraway lands!\\pBut only a Pokémon League Champion may ride.\\pCome back when you've proven yourself!", lines.Locked);
        Assert.Equal("Ahoy, Champion! A {TICKET} costs just {PRICE}. Would you like one?", lines.Sell);
        Assert.Equal("Here's your {TICKET}!", lines.Bought);
        Assert.Equal("Show it to me whenever you're ready to fly.", lines.Remind);
        Assert.Equal("Oh! You don't have enough money.", lines.NoMoney);
        Assert.Equal("Come back anytime!", lines.Declined);
        Assert.Equal("Ready to fly? Where would you like to go?", lines.Board);
        Assert.Equal("Hold on tight! Up, up and away!", lines.Go);

        // Placeholder substitution preserves ticket case and writes the game's currency sign (0xB7)
        string formattedSell = TravelLines.Format(lines.Sell, "Balloon Pass", 500);
        Assert.Equal("Ahoy, Champion! A Balloon Pass costs just ¥500. Would you like one?", formattedSell);

        var encoding = Build46.Value;
        byte[] sellBytes = encoding.EncodeText(formattedSell);
        Assert.Contains((byte)0xB7, sellBytes);

        // Every default line encodes cleanly for build 46
        foreach (string line in (string[])[lines.Locked, lines.Sell, lines.Bought, lines.Remind, lines.NoMoney, lines.Declined, lines.Board, lines.Go])
            Assert.NotEmpty(encoding.EncodeText(TravelLines.Format(line, "BALLOON TICKET", 500)));
    }

    [Fact]
    public void FormatNormalizesManualLineBreaksAndSpacesWhileKeepingPages()
    {
        Assert.Equal("Line one Line two Line three", TravelLines.Format("Line one\\nLine two\\lLine three", null, 0));
        Assert.Equal("Two spaces here", TravelLines.Format("Two  spaces   here", null, 0));
        Assert.Equal("Mixed breaks", TravelLines.Format("Mixed \\n  \\l   breaks", null, 0));
        Assert.Equal("Page one\\pPage two", TravelLines.Format("Page one\\pPage two", null, 0));
        Assert.Equal("Page one more\\pPage two more", TravelLines.Format("Page one\\nmore\\pPage two\\lmore", null, 0));
        Assert.Equal("A costs ¥500.", TravelLines.Format("A {TICKET} costs  {PRICE}.", "", 500));
    }

    [Fact]
    public void RejectsLinesOver900EncodedBytes()
    {
        WithRegistries(game =>
        {
            var travel = game.FastTravel;

            // 899 ASCII characters + 1 EOS byte (0xFF) = 900 encoded bytes: allowed
            string maxLine = new('A', 899);
            travel.AddCaptain(Captain("max-ok", spot: Lilycove) with { Lines = TravelLines.Default with { Board = maxLine } });

            // 900 ASCII characters + 1 EOS byte (0xFF) = 901 encoded bytes: rejected, naming the line
            string tooLong = new('A', 900);
            var boardErr = Assert.Throws<ArgumentException>(() =>
                travel.AddCaptain(Captain("too-long", spot: Slateport) with { Lines = TravelLines.Default with { Board = tooLong } }));
            Assert.Contains("Lines.Board", boardErr.Message);

            // Placeholder expansion pushing a line over 900 bytes is also rejected, naming the line
            var ticket = travel.AddTicket("long-ticket", "BALLOON TICKET", "Long ticket.");
            var sellErr = Assert.Throws<ArgumentException>(() =>
                travel.AddCaptain(Captain("too-long-sell", spot: Vermilion) with
                {
                    Price = 500,
                    Ticket = ticket,
                    Lines = TravelLines.Default with { Sell = new string('A', 890) + "{TICKET}" },
                }));
            Assert.Contains("Lines.Sell", sellErr.Message);
        });
    }

    [Fact]
    public void GeneratedScriptsMatchFreeAndPaidShapes()
    {
        var encoding = Build46.Value;
        var checkOpen = new ScriptNative("m", "open", 0x90000011);
        var showMenu = new ScriptNative("m", "menu", 0x90000021);
        var wrapText = new ScriptNative("m", "wrap", 0x90000031);
        var functions = new ScriptGameFunctions(name => name switch
        {
            "ScrCmd_setvarword" => 0x08001000u,
            "Common_EventScript_BagIsFull" => 0x08002000u,
            _ => null,
        }, _ => 0);

        byte callNativeOp = encoding.Opcode("CALLNATIVE");
        byte callStdOp = encoding.Opcode("CALL_STD");
        byte messageOp = encoding.Opcode("MESSAGE");
        byte compareVarOp = encoding.Opcode("COMPARE_VAR_TO_VALUE");
        byte gotoIfOp = encoding.Opcode("GOTO_IF");
        byte waitStateOp = encoding.Opcode("WAITSTATE");
        byte[] showMenuCall = [callNativeOp, 0x21, 0x00, 0x00, 0x90];
        byte[] wrapCall = [callNativeOp, 0x31, 0x00, 0x00, 0x90];
        byte[] wrapThenMsgBoxDefault = [.. wrapCall, callStdOp, (byte)MessageBox.Default];
        byte[] wrapThenMsgBoxYesNo = [.. wrapCall, callStdOp, (byte)MessageBox.YesNo];
        byte[] wrapThenMessageNull = [.. wrapCall, messageOp, 0x00, 0x00, 0x00, 0x00];

        // Free single-destination script: wraps every line (Board via message NULL, Go and Locked via callstd), no money/items
        var freeBuilder = new ScriptBuilder(encoding, "m");
        FastTravel.BuildCaptainScript(freeBuilder, [Destination("vermilion")], TravelLines.Default, 0, null, null, checkOpen, showMenu, wrapText);
        var freeProgram = freeBuilder.Build();
        byte[] freeBytes = freeProgram.Link(0x02000000, _ => 0, resolveMap: _ => 0x0102u);
        byte[] freeCode = freeBytes[..freeProgram.CodeLength];

        Assert.Equal(encoding.Opcode("LOCK"), freeCode[0]);
        Assert.Equal(encoding.Opcode("FACEPLAYER"), freeCode[1]);
        Assert.Equal(callNativeOp, freeCode[2]);
        Assert.Contains(encoding.Opcode("LOAD_WORD"), freeCode);
        Assert.True(freeCode.AsSpan().IndexOf(wrapThenMessageNull) >= 0);
        Assert.True(freeCode.AsSpan().IndexOf(wrapThenMsgBoxDefault) >= 0);
        Assert.Empty(freeProgram.Items);
        Assert.Empty(freeProgram.GameScripts);
        Assert.Equal([Vermilion.Map], freeProgram.Maps);
        Assert.DoesNotContain(encoding.Opcode("SHOWMONEYBOX"), freeCode);
        Assert.DoesNotContain(encoding.Opcode("CHECKITEMSPACE"), freeCode);

        // Menu open failure skips waitstate: showMenu -> compare VAR_RESULT, 127 -> goto_if == cancel -> waitstate -> compare -> goto_if == cancel
        int menuIdx = freeCode.AsSpan().IndexOf(showMenuCall);
        Assert.True(menuIdx >= 0);
        Assert.Equal(compareVarOp, freeCode[menuIdx + 5]);
        Assert.Equal(gotoIfOp, freeCode[menuIdx + 10]);
        Assert.Equal(waitStateOp, freeCode[menuIdx + 16]);
        Assert.Equal(compareVarOp, freeCode[menuIdx + 17]);
        Assert.Equal(gotoIfOp, freeCode[menuIdx + 22]);
        Assert.Equal(freeCode[(menuIdx + 12)..(menuIdx + 16)], freeCode[(menuIdx + 24)..(menuIdx + 28)]);

        // Paid two-destination script: wraps YesNo and Default msgboxes + Board message, checks space before charging, gives/removes ticket
        var ticket = ContentRef.Added(ContentKey.Parse("m:balloon-ticket"));
        var secondDest = Destination("slateport", "SLATEPORT CITY", Slateport);
        var paidBuilder = new ScriptBuilder(encoding, "m");
        FastTravel.BuildCaptainScript(paidBuilder, [Destination("vermilion"), secondDest],
            TravelLines.Default, 500, ticket, "BALLOON TICKET", checkOpen, showMenu, wrapText);
        var paidProgram = paidBuilder.Build();
        byte[] paidBytes = paidProgram.Link(0x02000000, _ => 0, resolveItem: _ => 0x10001u, functions: functions, resolveMap: _ => 0x0102u);
        byte[] paidCode = paidBytes[..paidProgram.CodeLength];

        Assert.Equal(encoding.Opcode("LOCK"), paidCode[0]);
        Assert.Equal(encoding.Opcode("FACEPLAYER"), paidCode[1]);
        Assert.True(paidCode.AsSpan().IndexOf(wrapThenMsgBoxYesNo) >= 0);
        Assert.True(paidCode.AsSpan().IndexOf(wrapThenMsgBoxDefault) >= 0);
        Assert.True(paidCode.AsSpan().IndexOf(wrapThenMessageNull) >= 0);
        Assert.Contains(encoding.Opcode("CHECKITEM"), paidCode);
        Assert.Contains(encoding.Opcode("SHOWMONEYBOX"), paidCode);
        Assert.Contains(encoding.Opcode("CHECKMONEY"), paidCode);
        int checkSpaceIdx = Array.IndexOf(paidCode, encoding.Opcode("CHECKITEMSPACE"));
        int removeMoneyIdx = Array.IndexOf(paidCode, encoding.Opcode("REMOVEMONEY"));
        Assert.True(checkSpaceIdx >= 0 && removeMoneyIdx > checkSpaceIdx);
        Assert.Contains(encoding.Opcode("UPDATEMONEYBOX"), paidCode);
        Assert.Contains(encoding.Opcode("HIDEMONEYBOX"), paidCode);
        Assert.Contains(encoding.Opcode("COPYVAR"), paidCode);
        Assert.Contains(encoding.Opcode("REMOVEITEM"), paidCode);
        Assert.Equal([ticket, ticket, ticket, ticket], paidProgram.Items); // CheckItem, CheckItemSpace, GiveItem, RemoveItem
        Assert.Equal(["Common_EventScript_BagIsFull"], paidProgram.GameScripts);
        Assert.Equal([Slateport.Map, Vermilion.Map], paidProgram.Maps);
    }

    [Fact]
    public void AddCaptainDefinesScriptAndPatchesCaptainObjectOntoTheMap()
    {
        WithRegistries(game =>
        {
            var ticket = game.FastTravel.AddTicket("balloon-ticket", "BALLOON TICKET", "A ticket for a hot-air balloon ride.");
            game.FastTravel.AddCaptain(new TravelCaptain
            {
                Name = "lilycove",
                Spot = Lilycove,
                Facing = TravelFacing.Left,
                Price = 500,
                Ticket = ticket,
                Destinations =
                [
                    Destination("vermilion", "VERMILION CITY", Vermilion),
                    Destination("slateport", "SLATEPORT CITY", Slateport),
                ],
            });

            // One MapPatch for Lilycove with one Captain object at (20, 12)
            var composer = MapComposer.Current;
            Assert.NotNull(composer);
            var (mod, patch) = Assert.Single(composer!.Patches);
            Assert.Equal(TestMods.A.Manifest.Id, mod);
            Assert.Equal(Lilycove.Map, patch.Map);

            var npc = Assert.Single(patch.AddedObjects);
            Assert.Equal(220, npc.LocalId);
            Assert.Equal(ContentRef.Base("OBJ_EVENT_GFX_CAPTAIN"), npc.Graphics);
            Assert.Equal(20, npc.X);
            Assert.Equal(12, npc.Y);
            Assert.Equal("MOVEMENT_TYPE_FACE_LEFT", npc.MovementType);
            Assert.Equal($"{TestMods.A.Manifest.Id}:fast-travel-lilycove", npc.Script?.Name);
        });
    }

    [Fact]
    public void GeneratedScriptWithJourneyEmitsWaitForNextFrameLoopBeforeWarp()
    {
        var encoding = Build46.Value;
        var checkOpen = new ScriptNative("m", "open", 0x90000011);
        var showMenu = new ScriptNative("m", "menu", 0x90000021);
        var wrapText = new ScriptNative("m", "wrap", 0x90000031);
        var startJourney = new ScriptNative("m", "journey-start", 0x90000041);
        var stepJourney = new ScriptNative("m", "journey-step", 0x90000051);

        var builder = new ScriptBuilder(encoding, "m");
        FastTravel.BuildCaptainScript(builder, [Destination("vermilion")], TravelLines.Default, 0, null, null,
            checkOpen, showMenu, wrapText, 127, startJourney, stepJourney);
        var program = builder.Build();
        byte[] bytes = program.Link(0x02000000, _ => 0, resolveMap: _ => 0x0102u);
        byte[] code = bytes[..program.CodeLength];

        byte callNativeOp = encoding.Opcode("CALLNATIVE");
        byte compareVarOp = encoding.Opcode("COMPARE_VAR_TO_VALUE");
        byte gotoIfOp = encoding.Opcode("GOTO_IF");
        byte warpOp = encoding.Opcode("WARP");

        byte[] startCall = [callNativeOp, 0x41, 0x00, 0x00, 0x90];
        byte[] stepCall = [callNativeOp, 0x51, 0x00, 0x00, 0x90];

        int startIdx = code.AsSpan().IndexOf(startCall);
        int stepIdx = code.AsSpan().IndexOf(stepCall);
        int warpIdx = Array.IndexOf(code, warpOp);

        Assert.True(startIdx > 0, "Expected callnative startJourney.");
        Assert.True(stepIdx > startIdx, "Expected callnative stepJourney after startJourney.");
        Assert.True(warpIdx > stepIdx, "Expected warp after journey loop.");

        // startJourney -> compare VAR_RESULT, 0 -> goto_if == journey-done -> (journey-tick:) stepJourney -> compare VAR_RESULT, 0 -> goto_if != journey-tick
        Assert.Equal(compareVarOp, code[startIdx + 5]);
        Assert.Equal(gotoIfOp, code[startIdx + 10]);
        Assert.Equal(startIdx + 16, stepIdx);
        Assert.Equal(compareVarOp, code[stepIdx + 5]);
        Assert.Equal(gotoIfOp, code[stepIdx + 10]);

        // The backward branch target of stepJourney's goto_if points back to stepIdx (journey-tick)
        uint loopTarget = BitConverter.ToUInt32(code, stepIdx + 12);
        Assert.Equal(0x02000000u + (uint)stepIdx, loopTarget);

        // The skip branch target of startJourney's goto_if points right after the loop (journey-done)
        uint doneTarget = BitConverter.ToUInt32(code, startIdx + 12);
        Assert.Equal(0x02000000u + (uint)(stepIdx + 16), doneTarget);
    }

    [Fact]
    public void RejectsInvalidBalloonArtAndJourneyArguments()
    {
        var validKey = ModKey.Of("balloon-mod", "balloon-1");
        var frontKey = ModKey.Of("balloon-mod", "balloon-1-front");

        Assert.Throws<ArgumentNullException>(() => new BalloonJourney((BalloonArt)null!));
        Assert.Throws<ArgumentNullException>(() => new BalloonJourney((Func<BalloonArt>)null!));

        // Empty Frames or Front key
        Assert.Throws<ArgumentException>(() => new BalloonJourney(new BalloonArt(default, frontKey)));
        Assert.Throws<ArgumentException>(() => new BalloonJourney(new BalloonArt(validKey, default)));

        // FrameCount < 1
        Assert.Throws<ArgumentOutOfRangeException>(() => new BalloonJourney(new BalloonArt(validKey, frontKey, FrameCount: 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BalloonJourney(new BalloonArt(validKey, frontKey, FrameCount: -3)));

        // RiderOffsetX outside [-16, 16]
        Assert.Throws<ArgumentOutOfRangeException>(() => new BalloonJourney(new BalloonArt(validKey, frontKey, RiderOffsetX: -17)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BalloonJourney(new BalloonArt(validKey, frontKey, RiderOffsetX: 17)));

        // Empty CloudEdge key
        Assert.Throws<ArgumentException>(() => new BalloonJourney(new BalloonArt(validKey, frontKey, CloudEdge: default(ModKey))));

        // Valid boundary values (RiderOffsetX -16 and 16, FrameCount 1 and 17)
        var jLeft = new BalloonJourney(new BalloonArt(validKey, frontKey, FrameCount: 1, RiderOffsetX: -16));
        var jRight = new BalloonJourney(new BalloonArt(validKey, frontKey, FrameCount: 17, RiderOffsetX: 16), basketOffsetTilesX: 3, basketOffsetTilesY: -1);
        Assert.Equal(2, jLeft.BasketOffsetTilesX);
        Assert.Equal(0, jLeft.BasketOffsetTilesY);
        Assert.Equal(3, jRight.BasketOffsetTilesX);
        Assert.Equal(-1, jRight.BasketOffsetTilesY);
    }

    [Fact]
    public void ArrivalTextNamesTheModCaptainAndDestination()
    {
        var captain = Captain();
        var destination = Destination();
        string arrival = FastTravel.ArrivalFor("balloon-mod", captain, destination);
        Assert.Equal("fast-travel:balloon-mod:lilycove:vermilion", arrival);
        Assert.Equal(("balloon-mod", "lilycove", "vermilion"), FastTravel.ParseArrival(arrival));

        Assert.Null(FastTravel.ParseArrival(null));
        Assert.Null(FastTravel.ParseArrival("world:Kanto"));
        Assert.Null(FastTravel.ParseArrival("fast-travel:balloon-mod:lilycove"));
        Assert.Null(FastTravel.ParseArrival("fast-travel:balloon-mod::vermilion"));
    }

    [Fact]
    public void RejectsBlankServers()
    {
        WithRegistries(game =>
        {
            var travel = game.FastTravel;
            var blank = Assert.Throws<ArgumentException>(() => travel.AddCaptain(Captain(destinations: [Destination() with { Server = " " }])));
            Assert.Contains("Server", blank.Message);
        });
    }

    [Fact]
    public void GeneratedScriptWithServerTripEndsBeforeTheWarpWhenTheTripStarts()
    {
        var encoding = Build46.Value;
        var checkOpen = new ScriptNative("m", "open", 0x90000011);
        var showMenu = new ScriptNative("m", "menu", 0x90000021);
        var wrapText = new ScriptNative("m", "wrap", 0x90000031);
        var depart = new ScriptNative("m", "depart", 0x90000061);

        var builder = new ScriptBuilder(encoding, "m");
        FastTravel.BuildCaptainScript(builder, [Destination() with { Server = "kanto-1" }], TravelLines.Default, 0, null, null,
            checkOpen, showMenu, wrapText, 127, null, null, depart);
        var program = builder.Build();
        byte[] code = program.Link(0x02000000, _ => 0, resolveMap: _ => 0x0102u)[..program.CodeLength];

        byte[] departCall = [encoding.Opcode("CALLNATIVE"), 0x61, 0x00, 0x00, 0x90];
        int departIdx = code.AsSpan().IndexOf(departCall);
        int warpIdx = Array.IndexOf(code, encoding.Opcode("WARP"));
        Assert.True(departIdx > 0, "Expected callnative depart.");
        Assert.True(warpIdx > departIdx, "Expected the warp after depart.");

        // depart -> compare VAR_RESULT, 0 -> goto_if == warp-here -> release -> end -> (warp-here:) warp
        Assert.Equal(encoding.Opcode("COMPARE_VAR_TO_VALUE"), code[departIdx + 5]);
        Assert.Equal(encoding.Opcode("GOTO_IF"), code[departIdx + 10]);
        Assert.Equal(encoding.Opcode("RELEASE"), code[departIdx + 16]);
        Assert.Equal(encoding.Opcode("END"), code[departIdx + 17]);
        Assert.Equal(0x02000000u + (uint)(departIdx + 18), BitConverter.ToUInt32(code, departIdx + 12));
        Assert.Equal(departIdx + 18, warpIdx);
    }

    [Fact]
    public void UnavailableScriptGivesThePaidTicketBack()
    {
        var encoding = Build46.Value;
        var wrapText = new ScriptNative("m", "wrap", 0x90000031);
        var ticket = ContentRef.Added(new ContentKey("m", "balloon-ticket"));

        var paid = new ScriptBuilder(encoding, "m");
        FastTravel.BuildUnavailableScript(paid, TravelLines.Default, 1, ticket, "BALLOON TICKET", wrapText);
        var free = new ScriptBuilder(encoding, "m");
        FastTravel.BuildUnavailableScript(free, TravelLines.Default, 0, null, null, wrapText);

        byte addItem = encoding.Opcode("ADDITEM");
        var paidProgram = paid.Build();
        var freeProgram = free.Build();
        byte[] paidCode = paidProgram.Link(0x02000000, _ => 0, resolveItem: _ => 0x10001u,
            functions: new ScriptGameFunctions(name => name == "ScrCmd_setvarword" ? 0x08001000u : null, _ => 0))[..paidProgram.CodeLength];
        byte[] freeCode = freeProgram.Link(0x02000000, _ => 0)[..freeProgram.CodeLength];
        Assert.True(Array.IndexOf(paidCode, addItem) >= 0, "Expected additem in the paid Captain's script.");
        Assert.True(Array.IndexOf(freeCode, addItem) < 0, "Expected no additem in the free Captain's script.");
    }
}
