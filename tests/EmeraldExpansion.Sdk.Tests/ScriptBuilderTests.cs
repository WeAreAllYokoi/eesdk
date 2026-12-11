using System.Text.Json;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The script builder against the build's own assembler: Fixtures/script-fixture-r46.json is
/// tools/sdk-scripts/script-fixture.s assembled by build 46's data pipeline (make_script_fixture.sh), and the builder must
/// write the same bytes for the same scripts.
/// </summary>
public sealed class ScriptBuilderTests
{
    private const string GameId = Target.GameId;
    private static readonly ScriptNative FixtureNative = new("fixture-a", "native", 0x90000011);
    private static readonly Lazy<ScriptEncoding> R46 = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));

    private readonly ScriptEncoding _encoding = R46.Value;

    [Fact]
    public void BuildsTheSameBytesAsTheGamesAssembler()
    {
        var fixture = Fixture.Load("script-fixture-r46.json");
        Assert.Equal(GameId, fixture.GameId);

        var a = FixtureA();
        var b = FixtureB();
        uint baseAddress = fixture.Base, bAddress = baseAddress + (uint)a.Length;
        Assert.Equal(fixture.Scripts["fixture-b:lib"], bAddress);

        var addresses = new Dictionary<ContentKey, uint>
        {
            [ContentKey.Parse("fixture-a:main")] = baseAddress,
            [ContentKey.Parse("fixture-b:lib")] = bAddress,
        };
        byte[] built = [.. a.Link(baseAddress, k => addresses[k]), .. b.Link(bAddress, k => addresses[k])];

        Assert.Equal(Convert.ToHexString(fixture.Bytes), Convert.ToHexString(built));
        Assert.Equal([ContentKey.Parse("fixture-b:lib")], a.References);
        Assert.Equal([ContentKey.Parse("fixture-a:main")], b.References);
    }

    [Fact]
    public void NamesResolveToTheBuildsIds()
    {
        var layout = _encoding.Layout;
        Assert.Equal(layout.Ids.Flags["FLAG_TEMP_1"], _encoding.Flag("FLAG_TEMP_1"));
        Assert.Equal(layout.Ids.Vars["VAR_RESULT"], _encoding.Var("VAR_RESULT"));
        Assert.Equal(0x4001, _encoding.Var("0x4001"));
        Assert.Equal(layout.Ids.Tables["scriptCommands"]["SCR_OP_CALLNATIVE"], _encoding.Opcode("CALLNATIVE"));
        Assert.Equal(1, _encoding.ComparisonValue(Comparison.Equal));
        Assert.Equal(5, _encoding.ComparisonValue(Comparison.NotEqual));

        // By name and by number give the same script
        var byName = new ScriptBuilder(_encoding, "m").SetFlag("FLAG_TEMP_1").SetVar("VAR_TEMP_1", 3).End().Build();
        var byNumber = new ScriptBuilder(_encoding, "m").SetFlag("1").SetVar("0x4001", 3).End().Build();
        Assert.Equal(byName.Link(0x02000000, _ => 0), byNumber.Link(0x02000000, _ => 0));
    }

    [Fact]
    public void RefusesWhatTheGameWouldRejectOrCannotHold()
    {
        var s = new ScriptBuilder(_encoding, "m");

        // Not an id the game's accessors accept, or too wide for the 2-byte operand: refused, never cut to fit
        var refused = _encoding.Layout.Vars.Rejected.FirstOrDefault();
        if (refused != 0)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => s.SetVar($"{refused}", 1));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetFlag("0x10000"));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetVar("0x3FFF", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetVar("VAR_TEMP_1", 70_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetVar("VAR_TEMP_1", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.LoadWord(4, 0));
        Assert.Throws<KeyNotFoundException>(() => s.SetFlag("FLAG_NO_SUCH_FLAG"));

        // Text the game cannot show, or a '$' that would end it early
        Assert.Throws<ArgumentException>(() => s.Message("caf一"));
        Assert.Throws<ArgumentException>(() => s.Message("50$"));
        Assert.Throws<ArgumentException>(() => s.Message("{NOT_A_CODE}"));
        Assert.Throws<ArgumentException>(() => s.Message("tab\\t"));

        // Labels: used and never placed, placed twice, or from another builder
        var dangling = new ScriptBuilder(_encoding, "m");
        dangling.Goto(dangling.Label("nowhere")).End();
        Assert.Contains("nowhere", Assert.Throws<InvalidOperationException>(() => dangling.Build()).Message);
        var twice = new ScriptBuilder(_encoding, "m");
        var here = twice.DefineLabel();
        twice.Mark(here);
        Assert.Throws<InvalidOperationException>(() => twice.Mark(here));
        Assert.Throws<ArgumentException>(() => new ScriptBuilder(_encoding, "m").Goto(new ScriptBuilder(_encoding, "m").DefineLabel()));

        // Script keys: a bare name needs the owner, and both parts are checked
        Assert.Throws<InvalidOperationException>(() => new ScriptBuilder(_encoding).Call("lib"));
        Assert.Throws<FormatException>(() => s.Call("other mod:lib"));
    }

    [Fact]
    public void TextIsPlacedOnceAfterTheCode()
    {
        var program = new ScriptBuilder(_encoding, "m").Message("Hi").Message("Hi").Message("Yo").End().Build();
        byte[] bytes = program.Link(0x02100000, _ => 0);

        Assert.Equal(3 * 5 + 1, program.CodeLength);
        Assert.Equal(program.CodeLength + 3 + 3, program.Length);
        Assert.Equal(0x02100000u + (uint)program.CodeLength, BitConverter.ToUInt32(bytes, 1));
        Assert.Equal(BitConverter.ToUInt32(bytes, 1), BitConverter.ToUInt32(bytes, 6));
        Assert.Equal(0x02100000u + (uint)program.CodeLength + 3, BitConverter.ToUInt32(bytes, 11));
    }

    [Fact]
    public void GiveItemWritesTheMacrosCommands()
    {
        byte setOrCopyVar = _encoding.Opcode("SETORCOPYVAR"), callStd = _encoding.Opcode("CALL_STD");
        var program = new ScriptBuilder(_encoding, "m").GiveItem(13, 2).End().Build();

        // setorcopyvar VAR_0x8000, 13; setorcopyvar VAR_0x8001, 2; callstd STD_OBTAIN_ITEM (0); end
        byte[] expected = [setOrCopyVar, 0x00, 0x80, 13, 0, setOrCopyVar, 0x01, 0x80, 2, 0, callStd, 0, _encoding.Opcode("END")];
        Assert.Equal(expected, program.Link(0x02000000, _ => 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").GiveItem(0x4000));   // read as a var
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").GiveItem(13, -1));
    }

    [Fact]
    public void MoneyCommandsWriteLittleEndianAmountsAndBoxCoordinates()
    {
        byte checkMoney = _encoding.Opcode("CHECKMONEY"), removeMoney = _encoding.Opcode("REMOVEMONEY"), addMoney = _encoding.Opcode("ADDMONEY");
        byte showBox = _encoding.Opcode("SHOWMONEYBOX"), updateBox = _encoding.Opcode("UPDATEMONEYBOX"), hideBox = _encoding.Opcode("HIDEMONEYBOX");
        byte end = _encoding.Opcode("END");

        var program = new ScriptBuilder(_encoding, "m")
            .CheckMoney(0x12345678)
            .RemoveMoney(500)
            .AddMoney(1000)
            .ShowMoneyBox()
            .ShowMoneyBox(2, 3)
            .UpdateMoneyBox()
            .HideMoneyBox()
            .End()
            .Build();

        byte[] expected =
        [
            checkMoney, 0x78, 0x56, 0x34, 0x12,
            removeMoney, 0xF4, 0x01, 0x00, 0x00,
            addMoney, 0xE8, 0x03, 0x00, 0x00,
            showBox, 0, 0,
            showBox, 2, 3,
            updateBox,
            hideBox,
            end,
        ];
        Assert.Equal(expected, program.Link(0x02000000, _ => 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").ShowMoneyBox(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").ShowMoneyBox(0, 256));
    }

    [Fact]
    public void ItemCommandsWriteBaseAndAddedItems()
    {
        byte checkItem = _encoding.Opcode("CHECKITEM"), addItem = _encoding.Opcode("ADDITEM");
        byte removeItem = _encoding.Opcode("REMOVEITEM"), checkItemSpace = _encoding.Opcode("CHECKITEMSPACE");
        byte callNative = _encoding.Opcode("CALLNATIVE"), setOrCopyVar = _encoding.Opcode("SETORCOPYVAR"), callStd = _encoding.Opcode("CALL_STD");
        byte end = _encoding.Opcode("END");

        var baseItems = new ScriptBuilder(_encoding, "m")
            .CheckItem(12, 1)
            .AddItem(13, 2)
            .RemoveItem(14, 3)
            .CheckItemSpace(15, 4)
            .End()
            .Build();
        byte[] expectedBase =
        [
            checkItem, 12, 0, 1, 0,
            addItem, 13, 0, 2, 0,
            removeItem, 14, 0, 3, 0,
            checkItemSpace, 15, 0, 4, 0,
            end,
        ];
        Assert.Equal(expectedBase, baseItems.Link(0x02000000, _ => 0));

        var ticket = ContentRef.Added(ContentKey.Parse("m:ticket"));
        var functions = new ScriptGameFunctions(name => name == "ScrCmd_setvarword" ? 0x08001000u : null, _ => 0);

        var addedItems = new ScriptBuilder(_encoding, "m")
            .CheckItem(ticket, 2)
            .AddItem(ticket, 3)
            .RemoveItem(ticket, 4)
            .CheckItemSpace(ticket, 5)
            .End()
            .Build();
        byte[] expectedAdded =
        [
            callNative, 0x01, 0x10, 0x00, 0x0A, 0x05, 0x80, 0x05, 0x00, 0x01, 0x00,
            checkItem, 0x05, 0x80, 0x02, 0x00,
            callNative, 0x01, 0x10, 0x00, 0x0A, 0x05, 0x80, 0x05, 0x00, 0x01, 0x00,
            addItem, 0x05, 0x80, 0x03, 0x00,
            callNative, 0x01, 0x10, 0x00, 0x0A, 0x05, 0x80, 0x05, 0x00, 0x01, 0x00,
            removeItem, 0x05, 0x80, 0x04, 0x00,
            callNative, 0x01, 0x10, 0x00, 0x0A, 0x05, 0x80, 0x05, 0x00, 0x01, 0x00,
            checkItemSpace, 0x05, 0x80, 0x05, 0x00,
            end,
        ];
        Assert.Equal(expectedAdded, addedItems.Link(0x02000000, _ => 0, item => item == ticket ? 0x10005u : 1u, functions));

        var addedGive = new ScriptBuilder(_encoding, "m").GiveItem(ticket, 3).End().Build();
        byte[] expectedGive =
        [
            callNative, 0x01, 0x10, 0x00, 0x0A, 0x00, 0x80, 0x05, 0x00, 0x01, 0x00,
            setOrCopyVar, 0x01, 0x80, 0x03, 0x00,
            callStd, 0,
            end,
        ];
        Assert.Equal(expectedGive, addedGive.Link(0x02000000, _ => 0, item => item == ticket ? 0x10005u : 1u, functions));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").AddItem(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").AddItem(0x4000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").CheckItem(13, 0x4000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").RemoveItem(13, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").CheckItemSpace(13, 0x4000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").CheckItem(ticket, 0x4000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").GiveItem(ticket, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").GiveItem(ticket, 0x4000));
    }

    [Fact]
    public void FadeScreenWritesModeAndSpeed()
    {
        byte fade = _encoding.Opcode("FADESCREEN"), fadeSpeed = _encoding.Opcode("FADESCREENSPEED"), end = _encoding.Opcode("END");

        var program = new ScriptBuilder(_encoding, "m")
            .FadeScreen(ScreenFade.ToBlack)
            .FadeScreen(ScreenFade.FromWhite, 4)
            .End()
            .Build();

        Assert.Equal([fade, 1, fadeSpeed, 2, 4, end], program.Link(0x02000000, _ => 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").FadeScreen((ScreenFade)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").FadeScreen((ScreenFade)99, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").FadeScreen(ScreenFade.ToWhite, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScriptBuilder(_encoding, "m").FadeScreen(ScreenFade.ToWhite, 128));
    }

    [Fact]
    public void TextControlCodesAreWrittenAsTheCharmapGivesThem()
    {
        byte[] text = _encoding.EncodeText("{COLOR RED}{HIGHLIGHT 2}{SHADOW LIGHT_GRAY}{PAUSE 30}{FONT_NARROW}A");
        Assert.Equal([0xFC, 0x01, 0x04, 0xFC, 0x02, 0x02, 0xFC, 0x03, 0x03, 0xFC, 0x08, 30, 0xFC, 0x06, 0x07, _encoding.EncodeText("A")[0], 0xFF], text);

        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{COLOR PURPLE}"));
        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{COLOR 16}"));
        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{PAUSE 256}"));
        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{FONT_HUGE}"));
    }

    [Fact]
    public void SpeakerCodesAreWrittenAsTheCharmapGivesThem()
    {
        // charmap.txt: SPEAKER = FC 19 (EXT_CTRL_CODE_SPEAKER), then the speaker ID byte, which field_name_box.c reads
        byte a = _encoding.EncodeText("A")[0];
        Assert.Equal([0xFC, 0x19, 0x00, a, 0xFF], _encoding.EncodeText("{SPEAKER 0}A"));
        Assert.Equal([0xFC, 0x19, 0x07, a, 0xFC, 0x19, 0xFF, a, 0xFF], _encoding.EncodeText("{SPEAKER 7}A{SPEAKER 255}A"));

        Assert.Contains("a speaker ID 0-255", Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{SPEAKER 256}")).Message);
        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{SPEAKER -1}"));
        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{SPEAKER}"));
        Assert.Throws<ArgumentException>(() => _encoding.EncodeText("{SPEAKER 1 2}"));
    }

    // tools/sdk-scripts/script-fixture.s, command for command
    private ScriptProgram FixtureA()
    {
        var s = new ScriptBuilder(_encoding, "fixture-a");
        ScriptLabel equal = s.Label("equal"), seen = s.Label("seen"), end = s.Label("end"), sub = s.Label("sub");
        const string Hello = "Hello, {PLAYER}!\\pWelcome to {RIVAL}'s\\lworld.";
        const string Second = "Got {STR_VAR_1}, {STR_VAR_2} and {STR_VAR_3}.\\nOK?";
        return s.Lock()
            .LockAll()
            .Nop()
            .GotoIfSet("0x1", seen)
            .MsgBox(Hello, MessageBox.Default)
            .SetFlag("0x1")
            .ClearFlag("0x2")
            .CheckFlag("0x1F")
            .SetVar("0x4001", 300)
            .AddVar("0x4001", 2)
            .SubVar("0x4001", 1)
            .CopyVar("0x8004", "0x4001")
            .CompareVar("0x4001", 301)
            .GotoIf(Comparison.Equal, equal)
            .CallIf(Comparison.NotEqual, sub)
            .CompareVars("0x4001", "0x8004")
            .GotoIf(Comparison.LessThan, sub)
            .CallIf(Comparison.GreaterThan, sub)
            .GotoIf(Comparison.LessThanOrEqual, sub)
            .GotoIf(Comparison.GreaterThanOrEqual, sub)
            .Call("fixture-b:lib")
            .GotoIf(Comparison.GreaterThan, "fixture-b:lib")
            .CallIf(Comparison.Equal, "fixture-b:lib")
            .CallNative(FixtureNative)
            .LoadWord(1, 0x12345678)
            .Message(Second)
            .WaitMessage()
            .WaitButtonPress()
            .CloseMessage()
            .Delay(30)
            .PlaySe(5)
            .WaitSe()
            .Mark(equal)
            .MsgBox(Hello, MessageBox.YesNo)
            .Mark(seen)
            .GotoIfUnset("0x2", end)
            .MsgBox(Second, MessageBox.AutoClose)
            .CallStd((byte)MessageBox.Npc)
            .Mark(end)
            .Release()
            .ReleaseAll()
            .End()
            .Mark(sub)
            .Return()
            .Build();
    }

    private ScriptProgram FixtureB() => new ScriptBuilder(_encoding, "fixture-b")
        .SetVar("0x800D", 1)
        .MsgBox("{SPEAKER 7}Lib text: 0123-9.{SPEAKER 255}", MessageBox.Sign)
        .Goto("fixture-a:main")
        .Return()
        .Build();

    private sealed record Fixture(string GameId, uint Base, Dictionary<string, uint> Scripts, byte[] Bytes)
    {
        public static Fixture Load(string name)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)));
            var root = json.RootElement;
            Assert.Equal("admg101-sdk-script-fixture", root.GetProperty("format").GetString());
            return new Fixture(
                root.GetProperty("gameId").GetString()!,
                root.GetProperty("base").GetUInt32(),
                root.GetProperty("scripts").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetUInt32()),
                Convert.FromHexString(root.GetProperty("bytes").GetString()!));
        }
    }
}
