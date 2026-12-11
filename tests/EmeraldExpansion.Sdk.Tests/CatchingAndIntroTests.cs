namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Pure state-machine and matching tests for <see cref="GameCatching"/>, <see cref="YesNoPrompt"/> and <see cref="IntroQuestionFlow"/>.</summary>
public sealed class CatchingAndIntroTests
{
    private static NewGameIntro.EncodedIntroQuestion MakeQuestion(
        int id,
        int pageCount = 0,
        bool confirm = false,
        bool yesReply = false,
        bool noReply = false,
        bool defaultYes = false)
    {
        var pages = Enumerable.Range(0, pageCount).Select(p => new byte[] { (byte)(id * 10 + p), 0xFF }).ToArray();
        return new NewGameIntro.EncodedIntroQuestion(
            pages,
            [(byte)(id * 10 + 9), 0xFF],
            confirm ? [(byte)(id * 10 + 8), 0xFF] : null,
            yesReply ? [(byte)(id * 10 + 7), 0xFF] : null,
            noReply ? [(byte)(id * 10 + 6), 0xFF] : null,
            defaultYes,
            (_, _) => { });
    }

    [Fact]
    public void YesNoInterpretChoiceMapsNativeCodes()
    {
        Assert.Equal(YesNoChoice.Yes, YesNoPrompt.InterpretChoice(0));
        Assert.Equal(YesNoChoice.No, YesNoPrompt.InterpretChoice(1));
        Assert.Equal(YesNoChoice.No, YesNoPrompt.InterpretChoice(-1));
        Assert.Equal(YesNoChoice.Pending, YesNoPrompt.InterpretChoice(-2));
    }

    [Fact]
    public void YesNoEnsureParagraphEndAppendsOnlyWhenMissing()
    {
        Assert.Equal(@"Hello\p", YesNoPrompt.EnsureParagraphEnd("Hello"));
        Assert.Equal(@"Hello\p", YesNoPrompt.EnsureParagraphEnd(@"Hello\p"));
        Assert.Equal(@"Line 1\nLine 2\p", YesNoPrompt.EnsureParagraphEnd(@"Line 1\nLine 2"));
    }

    [Fact]
    public void CatchingMatchesEncodedTextChecksExactPrefix()
    {
        byte[] expected = [0x10, 0x20, 0xFF];
        Assert.True(GameCatching.MatchesEncodedText([0x10, 0x20, 0xFF], expected));
        Assert.True(GameCatching.MatchesEncodedText([0x10, 0x20, 0xFF, 0x00], expected));
        Assert.False(GameCatching.MatchesEncodedText([0x10, 0x21, 0xFF], expected));
        Assert.False(GameCatching.MatchesEncodedText([0x10, 0x20], expected));
    }

    [Fact]
    public void IntroFlowPassesThroughImmediatelyWhenNoQuestionsRegistered()
    {
        var flow = new IntroQuestionFlow();
        var step = flow.Advance([], printerActive: false, choice: null);

        Assert.True(step.PassThrough);
        Assert.Null(step.TextToShow);
        Assert.Null(step.OpenYesNoDefault);
        Assert.Null(step.Answered);
        Assert.Equal(IntroStep.Done, flow.Step);
    }

    [Fact]
    public void IntroFlowPrintsPagesQuestionOpensYesNoAndInvokesCallback()
    {
        var q = MakeQuestion(1, pageCount: 2, defaultYes: false);
        var flow = new IntroQuestionFlow();

        // Still printing Birch's line -> wait
        var waitBirch = flow.Advance([q], printerActive: true, choice: null);
        Assert.False(waitBirch.PassThrough);
        Assert.Null(waitBirch.TextToShow);
        Assert.Equal(IntroStep.Idle, flow.Step);

        // Birch finishes -> print page 0
        var page0 = flow.Advance([q], printerActive: false, choice: null);
        Assert.Equal(q.Pages[0], page0.TextToShow);
        Assert.Equal(IntroStep.WaitingText, flow.Step);

        // Still printing page 0 -> wait
        Assert.Null(flow.Advance([q], printerActive: true, choice: null).TextToShow);

        // Page 0 done -> print page 1
        var page1 = flow.Advance([q], printerActive: false, choice: null);
        Assert.Equal(q.Pages[1], page1.TextToShow);

        // Page 1 done -> print question
        var questionStep = flow.Advance([q], printerActive: false, choice: null);
        Assert.Equal(q.Question, questionStep.TextToShow);

        // Question done -> open YES/NO with cursor on NO
        var yesNo = flow.Advance([q], printerActive: false, choice: null);
        Assert.False(yesNo.OpenYesNoDefault);
        Assert.Equal(IntroStep.WaitingYesNo, flow.Step);

        // Pending input -> wait
        Assert.Null(flow.Advance([q], printerActive: false, choice: YesNoChoice.Pending).Answered);

        // Choose YES -> answered(0, true) and pass through
        var done = flow.Advance([q], printerActive: false, choice: YesNoChoice.Yes);
        Assert.Equal((0, true), done.Answered);
        Assert.True(done.PassThrough);
        Assert.Equal(IntroStep.Done, flow.Step);
    }

    [Fact]
    public void IntroFlowConfirmationAskedOnlyOnYesAndRepliesPrintBeforeNextQuestion()
    {
        var q0 = MakeQuestion(1, confirm: true, yesReply: true, noReply: true);
        var q1 = MakeQuestion(2);
        NewGameIntro.EncodedIntroQuestion[] questions = [q0, q1];

        // Path A: YES -> confirm NO -> noReply -> q1
        var flow = new IntroQuestionFlow();
        Assert.Equal(q0.Question, flow.Advance(questions, false, null).TextToShow);
        Assert.False(flow.Advance(questions, false, null).OpenYesNoDefault);
        var confirmStep = flow.Advance(questions, false, YesNoChoice.Yes);
        Assert.Equal(q0.ConfirmQuestion, confirmStep.TextToShow);
        Assert.Null(confirmStep.Answered);
        Assert.False(flow.Advance(questions, false, null).OpenYesNoDefault);

        var declinedConfirm = flow.Advance(questions, false, YesNoChoice.No);
        Assert.Equal((0, false), declinedConfirm.Answered);
        Assert.Equal(q0.NoReply, declinedConfirm.TextToShow);
        Assert.False(declinedConfirm.PassThrough);

        // Reply done -> starts q1 in registration order
        var startQ1 = flow.Advance(questions, false, null);
        Assert.Equal(q1.Question, startQ1.TextToShow);
        Assert.False(startQ1.PassThrough);

        // Path B: initial NO skips confirm and prints noReply
        flow.Reset();
        Assert.Equal(q0.Question, flow.Advance(questions, false, null).TextToShow);
        Assert.False(flow.Advance(questions, false, null).OpenYesNoDefault);
        var initialNo = flow.Advance(questions, false, YesNoChoice.No);
        Assert.Equal((0, false), initialNo.Answered);
        Assert.Equal(q0.NoReply, initialNo.TextToShow);

        // Path C: YES -> confirm YES -> yesReply
        flow.Reset();
        Assert.Equal(q0.Question, flow.Advance(questions, false, null).TextToShow);
        Assert.False(flow.Advance(questions, false, null).OpenYesNoDefault);
        Assert.Equal(q0.ConfirmQuestion, flow.Advance(questions, false, YesNoChoice.Yes).TextToShow);
        Assert.False(flow.Advance(questions, false, null).OpenYesNoDefault);
        var confirmed = flow.Advance(questions, false, YesNoChoice.Yes);
        Assert.Equal((0, true), confirmed.Answered);
        Assert.Equal(q0.YesReply, confirmed.TextToShow);
    }

    [Fact]
    public void IntroFlowResetMidQuestionDropsProgressWithoutCallback()
    {
        var q = MakeQuestion(1, pageCount: 1);
        var flow = new IntroQuestionFlow();

        _ = flow.Advance([q], false, null); // page 0
        _ = flow.Advance([q], false, null); // question
        _ = flow.Advance([q], false, null); // WaitingYesNo
        Assert.Equal(IntroStep.WaitingYesNo, flow.Step);

        flow.Reset();
        Assert.Equal(IntroStep.Idle, flow.Step);
        Assert.Equal(0, flow.QuestionIndex);
        Assert.Equal(0, flow.PageIndex);
    }
}
