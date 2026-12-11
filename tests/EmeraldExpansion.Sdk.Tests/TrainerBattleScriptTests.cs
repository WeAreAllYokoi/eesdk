using System.Buffers.Binary;
using ADMG101.Modding.Descriptors;
using ADMG101.Modding.Registry;
using EmeraldExpansion.Sdk.Layout;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// The battle scripting commands of the script builder: <c>trainerbattle</c> as asm/macros/event.inc:779-804 writes it (flags
/// byte, local id, then words, packed: <c>struct _TrainerBattleParameter</c>, 44 bytes), <c>pokenavcall</c>, calls of the
/// game's own scripts by label. Build 46's descriptor has these opcodes; the multi battle start is checked by the native tests.
/// </summary>
public sealed class TrainerBattleScriptTests
{
    private const string GameId = Target.GameId;
    private static readonly Lazy<ScriptEncoding> Build46 = new(() => ScriptEncoding.For(SdkLayout.From(ApiDescriptors.Load(GameId))));
    private const uint Base = 0x02100000, Snippet = 0x08350000, Other = 0x02200000;
    private static readonly ScriptGameFunctions Labels = new(name => name == "EventSnippet_RevealTrainer" ? Snippet : null, _ => 0);

    private static uint Word(byte[] bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));

    [Fact]
    public void TrainerBattleWritesTheMacrosOperandBytes()
    {
        var encoding = Build46.Value;
        var s = new ScriptBuilder(encoding, "m");
        s.TrainerBattle(new TrainerBattle(ContentRef.Of(300))
        {
            LocalIdA = 2, IntroTextA = "HI", DefeatTextA = "BYE", AfterWinScriptA = "after", TrainerB = ContentRef.Of(301), LocalIdB = 3,
            CannotBattleText = "NO", Double = true, Rematch = true, PlayMusicA = true, PlayMusicB = true, ContinueScript = true, FacePlayer = false,
            SkipDefeatedCheck = true,
        }).Nop();
        var program = s.Build();
        Assert.Equal([ContentRef.Of(300), ContentRef.Of(301)], program.Trainers);
        byte[] b = program.Link(Base, key => key == ContentKey.Parse("m:after") ? Other : throw new KeyNotFoundException(key.ToString()),
            resolveTrainer: t => t.Id!.Value);

        Assert.Equal(encoding.Opcode("TRAINERBATTLE"), b[0]);
        // isDoubleBattle 1, isRematch 2, playMusicA 4, playMusicB 8, continueScript 16, facePlayer 32 (off), earlyRival 64, skipFlagCheck 128
        Assert.Equal(1 | 2 | 4 | 8 | 16 | 128, b[1]);
        Assert.Equal(2, b[2]);                       // objEventLocalIdA
        Assert.Equal(300u, Word(b, 3));              // opponentA
        uint intro = Word(b, 7), defeat = Word(b, 11);
        Assert.Equal(Other, Word(b, 15));            // battleScriptRetAddrA
        Assert.Equal(3, b[19]);                      // objEventLocalIdB
        Assert.Equal(301u, Word(b, 20));             // opponentB
        Assert.Equal([0u, 0u, 0u, 0u], new[] { Word(b, 24), Word(b, 28), Word(b, 32), Word(b, 36) }); // introB, defeatB, retB, victory
        uint cannot = Word(b, 40);
        Assert.Equal(0, b[44]);                      // rivalBattleFlags
        Assert.Equal(encoding.Opcode("NOP"), b[45]); // the continuation follows the 44 operand bytes
        Assert.Equal(46, program.CodeLength);
        Assert.Equal(encoding.EncodeText("HI"), b[(int)(intro - Base)..((int)(intro - Base) + 3)]);
        Assert.Equal(encoding.EncodeText("BYE"), b[(int)(defeat - Base)..((int)(defeat - Base) + 4)]);
        Assert.Equal(encoding.EncodeText("NO"), b[(int)(cannot - Base)..((int)(cannot - Base) + 3)]);
    }

    [Fact]
    public void TrainerBattleDefaultsAreTheSingleTalkBattle()
    {
        var s = new ScriptBuilder(Build46.Value, "m");
        byte[] b = s.TrainerBattle(new TrainerBattle(ContentRef.Of(5))).Build().Link(Base, _ => 0, resolveTrainer: t => t.Id!.Value);
        Assert.Equal(4 | 32, b[1]);                  // playMusicA and facePlayer, as trainerbattle_single
        Assert.Equal(45, b.Length);
        Assert.Equal(5u, Word(b, 3));
        Assert.All(b[7..45], x => Assert.Equal(0, x)); // no texts, scripts, trainer B or rival flags
    }

    [Fact]
    public void GameScriptsAreCalledByLabelAndPlacedOnlyWhereTheyExist()
    {
        var encoding = Build46.Value;
        var s = new ScriptBuilder(encoding, "m");
        var program = s.CallGameScript("EventSnippet_RevealTrainer").Call(TrainerSnippet.RevealTrainer).Return().Build();
        Assert.Equal(["EventSnippet_RevealTrainer"], program.GameScripts);
        byte[] b = program.Link(Base, _ => 0, functions: Labels);
        Assert.Equal(encoding.Opcode("CALL"), b[0]);
        Assert.Equal(Snippet, Word(b, 1));            // script data: no Thumb bit
        Assert.Equal(Snippet, Word(b, 6));
        Assert.Throws<InvalidOperationException>(() => program.Link(Base, _ => 0));
        var missing = new ScriptBuilder(encoding, "m").GotoGameScript("NoSuchLabel").Build();
        Assert.Throws<KeyNotFoundException>(() => missing.Link(Base, _ => 0, functions: Labels));
        Assert.Equal("EventSnippet_ADMG_RefusedTrainerBattle", TrainerSnippets.Label(TrainerSnippet.Refused));
    }

    [Fact]
    public void PokenavCallsPlaceTheirText()
    {
        var encoding = Build46.Value;
        byte[] b = new ScriptBuilder(encoding, "m").PokenavCall("HI").Build().Link(Base, _ => 0);
        Assert.Equal(encoding.Opcode("POKENAVCALL"), b[0]);
        uint text = Word(b, 1);
        Assert.Equal(Base + 5, text);                 // after the code: opcode and the text pointer
        Assert.Equal(encoding.EncodeText("HI"), b[5..]);
    }
}
