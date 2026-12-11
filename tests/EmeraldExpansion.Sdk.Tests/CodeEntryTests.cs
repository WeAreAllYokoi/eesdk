using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// Code entry's managed half (codes/open-a-code-entry-screen, validate-an-entered-code, dispatch-a-reward-or-event):
/// the codes a mod may register, the byte comparison with what the code screen leaves in <c>gStringVar2</c>, redemption and
/// its one-time record, and the script it writes (the upstream special, then the check). The code screen itself, its keyboard
/// and the script resuming are exercised by the native selector (codes/code-entry).
/// </summary>
[Collection(nameof(CodeEntryTests))] // the registered codes are shared by every mod, so these tests run one at a time
public sealed class CodeEntryTests : IDisposable
{
    private const string GameId = Target.GameId;
    private static readonly Lazy<ScriptEncoding> Build46 = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));
    private readonly ScriptEncoding _encoding = Build46.Value;
    private readonly string _save = Path.Combine(Path.GetTempPath(), "admg101-code-entry-" + Guid.NewGuid().ToString("N"));

    public CodeEntryTests() => GameCodes.Reset();

    public void Dispose()
    {
        GameCodes.Reset();
        NativeSaveStore.Current = null;
        if (Directory.Exists(_save)) Directory.Delete(_save, recursive: true);
    }

    [Fact]
    public void OnlyCodesTheCodeScreenCanProduceAreAccepted()
    {
        byte[] sample = new CodeDefinition("SampleCode").Encode(_encoding);
        Assert.Equal(_encoding.EncodeText("SampleCode")[..^1], sample);   // what GetCodeFeedback's _("SampleCode") holds
        Assert.Equal(11, new CodeDefinition("AB-12 .?!'x").Encode(_encoding).Length);

        void Refused(string code) => Assert.Throws<ArgumentException>(() => new CodeDefinition(code).Encode(_encoding));
        Refused("");
        Refused("TWELVECHARSX");   // CODE_NAME_LENGTH is 11
        Refused(" LEAD");
        Refused("TRAIL ");
        Refused("{PLAYER}");       // control codes are not keys
        Refused("CAFÉ");           // not on the keyboard
        Refused("A\\nB");
    }

    [Fact]
    public void AnEntryMatchesByteForByteOrWithCaseFoldedWhereTheCodeAllowsIt()
    {
        Register("a", "exact", new CodeDefinition("SampleCode"));
        Register("b", "loose", new CodeDefinition("Rare-1") { CaseSensitive = false });

        Assert.Equal("a:exact", GameCodes.Match(Entry("SampleCode"), _encoding)?.Key.ToString());
        Assert.Null(GameCodes.Match(Entry("SAMPLECODE"), _encoding));
        Assert.Null(GameCodes.Match(Entry("SampleCod"), _encoding));
        Assert.Equal("b:loose", GameCodes.Match(Entry("rARE-1"), _encoding)?.Key.ToString());
        Assert.Null(GameCodes.Match(Entry("RARE-2"), _encoding));
        Assert.Null(GameCodes.Match([], _encoding));   // nothing entered: gStringVar2 stays empty
    }

    [Fact]
    public void TwoCodesAPlayerCouldNotTellApartFailTheSecondRegistration()
    {
        Register("a", "one", new CodeDefinition("HELLO"));
        Assert.Contains("entered the same way", Assert.Throws<InvalidOperationException>(() => Register("b", "two", new CodeDefinition("hello") { CaseSensitive = false })).Message);
        Assert.Contains("registered twice", Assert.Throws<InvalidOperationException>(() => Register("a", "one", new CodeDefinition("OTHER"))).Message);
        Register("b", "three", new CodeDefinition("hello"));   // both exact, and different bytes
        GameCodes.Remove(new ContentKey("a", "one"));
        Register("b", "four", new CodeDefinition("HELLO"));   // a:one's code is free once a:one is gone
    }

    [Fact]
    public void ARedemptionRunsItsOwnersHandlerAndAOneTimeCodeIsRememberedPerSave()
    {
        NativeSaveStore.Current = new NativeSaveStore(Path.Combine(Directory.CreateDirectory(_save).FullName, NativeSaveContainer.FileName), ComposedContent.GameId, "ab", "cd");
        var given = new List<string>();
        Register("a", "candy", new CodeDefinition("RARECANDY") { OneTime = true }, r => given.Add(r.Code.ToString()), "a");
        Register("b", "again", new CodeDefinition("AGAIN"), r => given.Add(r.Code.ToString()), "b");

        Assert.Equal((CodeResult.Matched, (ContentKey?)new ContentKey("a", "candy")), GameCodes.Redeem(null!, Entry("RARECANDY"), _encoding));
        Assert.Equal(CodeResult.AlreadyRedeemed, GameCodes.Redeem(null!, Entry("RARECANDY"), _encoding).Result);
        Assert.Equal(CodeResult.Matched, GameCodes.Redeem(null!, Entry("AGAIN"), _encoding).Result);
        Assert.Equal(CodeResult.Matched, GameCodes.Redeem(null!, Entry("AGAIN"), _encoding).Result);   // not one-time
        Assert.Equal(CodeResult.NoMatch, GameCodes.Redeem(null!, Entry("NOPE"), _encoding).Result);
        Assert.Equal(["a:candy", "b:again", "b:again"], given);
        Assert.NotNull(NativeSaveStore.Current.ForMod("a").Get("code-redeemed:candy"));   // in the owner's save data, not b's
        Assert.Null(NativeSaveStore.Current.ForMod("b").Get("code-redeemed:candy"));

        // A new save redeems it again
        NativeSaveStore.Current = new NativeSaveStore(Path.Combine(_save, "new-" + NativeSaveContainer.FileName), ComposedContent.GameId, "ab", "cd");
        Assert.Equal(CodeResult.Matched, GameCodes.Redeem(null!, Entry("RARECANDY"), _encoding).Result);

        // A handler that throws is not recorded as redeemed
        Register("a", "broken", new CodeDefinition("BROKEN") { OneTime = true }, _ => throw new InvalidOperationException("no room"), "a");
        Assert.Throws<InvalidOperationException>(() => GameCodes.Redeem(null!, Entry("BROKEN"), _encoding));
        Assert.Null(NativeSaveStore.Current.ForMod("a").Get("code-redeemed:broken"));
    }

    [Fact]
    public void ASoftResetKeepsRegisteredCodesAndCancelsAnEntryThatHasNotFinished()
    {
        LibRecomp.Relocations.Reset();
        const string fixture = "code-entry-reset";
        string[] functions = ["EnterCode", "ScrCmd_special", "CB2_Overworld", "Overworld_SendKeysToLinkIsRunning", "ScriptContext_IsEnabled", "ArePlayerFieldControlsLocked"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root => FixtureFunctionAliases.Add(root, fixture, functions)));
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source(
            [("gMain", 0x03001000u), ("gStringVar2", 0x02021000u), ("gSpecials", 0x08190000u), ("gSpecialsEnd", 0x08190400u)],
            functions.Select((name, i) => (FixtureFunctionAliases.Prefix(fixture) + name, 0x08197000u + (uint)(16 * i), "ctx.R0 = 0;"))));
        ExpansionGame? game = null;
        using var session = ModSession.Load(LibRecomp.Mods.ModLoadFailurePolicy.StopGame,
            mod => game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false));
        Assert.Empty(session.Errors);
        // Register and Prepare need a build with mod scripts: the code goes in as the other tests add it, the runner by name,
        // and the queued entry never runs here
        Register(game!.Mod.Manifest.Id, "kept", new CodeDefinition("KEPT"));
        typeof(GameCodes).GetField("_runner", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(game!.Codes, "admg-code-entry");
        var request = game.Codes.RequestEntry();
        Assert.Equal(CodeEntryState.Queued, request.State);

        typeof(LibRecomp.Mods.Mod).GetMethod("OnResetting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(ModApiMod.RuntimeOf(game.Mod), null);

        // Mods don't load again after a reset: the code still matches, and the entry that never opened ends
        Assert.Equal(CodeEntryState.Cancelled, request.State);
        Assert.Equal($"{game.Mod.Manifest.Id}:kept", GameCodes.Match(Entry("KEPT"), _encoding)?.Key.ToString());

        // While one entry is open, another that reaches an idle field ends Busy instead of stopping the game
        // The open entry is the running game's, kept in its in-flight state
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object inFlight = typeof(GameCodes).GetField("_inFlight", Private)!.GetValue(game.Codes)!;
        object state = inFlight.GetType().GetProperty("Current")!.GetValue(inFlight)!;
        state.GetType().GetField("Current", Private)!.SetValue(state, request);
        var second = game.Codes.RequestEntry();
        for (uint i = 0; i < layout.Struct("Main").Size; i++) AGBModern.Memory.Write8(0x03001000 + i, 0);
        AGBModern.Memory.Write32(layout.Access("Main", "callback2").AddressIn(0x03001000), 0x08197021);   // CB2_Overworld, the field
        Threads.InContext(new LibRecomp.RecompContext { R13 = 0x03007E00 }, context =>
            game.Functions.Call(context, "Overworld_SendKeysToLinkIsRunning"));
        Assert.Equal(CodeEntryState.Busy, second.State);
    }

    [Fact]
    public void EntryWritesTheUpstreamSpecialAWaitAndTheCheck()
    {
        var check = new ScriptNative("m", "code-check", 0x90000011);
        var functions = ScriptGameFunctionTests.FixtureFunctions();
        byte[] bytes = GameCodes.Entry(new ScriptBuilder(_encoding, "m"), check).End().Build().Link(0x02000000, _ => 0, functions: functions);
        byte[] expected = [_encoding.Opcode("SPECIAL"), .. BitConverter.GetBytes(functions.Special("EnterCode")), _encoding.Opcode("WAITSTATE"),
            _encoding.Opcode("CALLNATIVE"), .. BitConverter.GetBytes(check.Address), _encoding.Opcode("END")];
        Assert.Equal(Convert.ToHexString(expected), Convert.ToHexString(bytes));
        Assert.Equal((CodeResult)1, CodeResult.Matched);   // the script compares VAR_RESULT with these values
        Assert.Equal((CodeResult)2, CodeResult.AlreadyRedeemed);
    }

    private byte[] Entry(string text) => _encoding.EncodeText(text)[..^1];

    private void Register(string mod, string name, CodeDefinition definition, Action<CodeRedemption>? redeemed = null, string? saveOwner = null) =>
        GameCodes.Add(new GameCodes.Registration(new ContentKey(mod, name), definition, definition.Encode(_encoding), redeemed,
            () => NativeSaveStore.Current!.ForMod(saveOwner ?? mod)), _encoding);
}
