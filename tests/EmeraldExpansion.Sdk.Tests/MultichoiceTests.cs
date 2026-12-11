using ADMG101.Modding.Descriptors;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The dynamic multichoice API's managed half: the native limits a menu definition is checked against and the runner script's
/// bytes. The native menu itself, its input and teardown are exercised by the native selector (menus/dynamic-multichoice).
/// </summary>
public sealed class MultichoiceTests
{
    private const string GameId = Target.GameId;
    private static readonly Lazy<ScriptEncoding> Build46 = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));

    private static MultichoiceMenu Menu(params (string Label, int Id)[] options) => new(options.Select(o => new MultichoiceOption(o.Label, o.Id)).ToArray());

    [Fact]
    public void AcceptsTheMacroDefaultsAndFullWidthIds()
    {
        var menu = Menu(("Potion", 0), ("Poké Ball", 1), ("Big ID", int.MaxValue), ("Same as B", 127));
        Assert.True(menu.AllowCancel);
        Assert.Equal(6, menu.MaxVisible);
        Assert.False(menu.SortById);
        Assert.Equal(MultichoicePreview.None, menu.Preview);
        menu.Validate(Build46.Value);
    }

    [Fact]
    public void RefusesWhatTheNativeMenuCannotHold()
    {
        void Refused(MultichoiceMenu menu) => Assert.ThrowsAny<ArgumentException>(() => menu.Validate(Build46.Value));
        Refused(Menu());
        Refused(new MultichoiceMenu(Enumerable.Range(0, MultichoiceMenu.MaxOptions + 1).Select(i => new MultichoiceOption("A", i)).ToArray()));
        Refused(Menu(("A", -1)));                       // LIST_NOTHING_CHOSEN
        Refused(Menu(("A", 1), ("B", 1)));              // one result ID per option
        Refused(Menu(("A", 0x10000)) with { Preview = MultichoicePreview.Item });   // the preview callbacks take a u16
        Refused(Menu(("{PLAYER}", 1)));                 // the native buffer is not sized for expansions
        Refused(Menu(("Two\nlines", 1)));
        Refused(Menu((new string('A', MultichoiceMenu.MaxLabelBytes), 1)));
        Refused(Menu(("A", 1)) with { Left = 27 });
        Refused(Menu(("A", 1)) with { Top = 20 });
        Refused(Menu(("A", 1)) with { MaxVisible = 0 });
        Refused(Menu(("A", 1)) with { MaxVisible = 0xFF }); // 0xFF is the native "default" marker
        Refused(Menu(("A", 1)) with { InitialId = 2 });
        Refused(new MultichoiceMenu([MultichoiceOption.FromGameText(0, 1)]));     // a game string needs an address
        new MultichoiceMenu([MultichoiceOption.FromGameText(0x08DF7388, 1), new MultichoiceOption("No", 2)]).Validate(Build46.Value);
        Menu((new string('A', MultichoiceMenu.MaxLabelBytes - 1), 1)).Validate(Build46.Value);
        Menu(("A", 0xFFFF)).Validate(Build46.Value);
        (Menu(("A", 0xFFFF)) with { Preview = MultichoicePreview.Pokemon }).Validate(Build46.Value);
    }

    [Fact]
    public void StartsOnTheAskedOptionOrTheFirstRowShown()
    {
        var menu = Menu(("C", 30), ("A", 10), ("B", 20));
        Assert.Equal(30, menu.StartId);
        Assert.Equal(10, (menu with { SortById = true }).StartId); // the native sort is ascending by ID
        Assert.Equal(20, (menu with { SortById = true, InitialId = 20 }).StartId);
    }

    [Fact]
    public void RunnerWaitsOnlyForAMenuTheGameOpened()
    {
        var encoding = Build46.Value;
        var open = new ScriptNative("m", "open", 0x90000011);
        var finish = new ScriptNative("m", "finish", 0x90000021);
        var builder = new ScriptBuilder(encoding, "m");
        GameMultichoice.BuildRunner(builder, open, finish);
        const uint at = 0x02030000;
        byte[] bytes = builder.Build().Link(at, _ => 0);
        static byte[] Word(uint value) => BitConverter.GetBytes(value);
        byte[] main = [encoding.Opcode("LOCKALL"), encoding.Opcode("CALLNATIVE"), .. Word(open.Address), encoding.Opcode("GOTO_IF"),
            encoding.ComparisonValue(Comparison.NotEqual), .. Word(0), encoding.Opcode("WAITSTATE"), encoding.Opcode("RELEASEALL"),
            encoding.Opcode("CALLNATIVE"), .. Word(finish.Address), encoding.Opcode("END")];
        byte[] refused = [encoding.Opcode("RELEASEALL"), encoding.Opcode("CALLNATIVE"), .. Word(finish.Address), encoding.Opcode("END")];
        Word(at + (uint)main.Length).CopyTo(main, 8); // goto_if's target: the refused branch, which never waits
        Assert.Equal(Convert.ToHexString([.. main, .. refused]), Convert.ToHexString(bytes));
    }
}
