using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// A question asked during Professor Birch's new-game intro, after "I get it now!" and before "All right, are you ready?",
/// while Birch and Lotad are on screen.
/// </summary>
public sealed record IntroQuestion
{
    /// <summary>Creates a question to ask in the new-game intro.</summary>
    /// <param name="question">The question text printed in the intro's window before the YES/NO menu opens.</param>
    /// <param name="answered">
    /// Callback invoked on the game thread once the player chooses YES or NO (after any <see cref="ConfirmQuestion"/>).
    /// Runs before the new game is set up (<c>NewGameInitData</c> clears every flag and var afterwards, and the player can
    /// still soft-reset and choose Continue), so a mod should keep the answer itself and apply it at
    /// <see cref="GameEvents.NewGame"/> or record it outside the game.
    /// </param>
    public IntroQuestion(string question, Action<GuestContext, bool> answered)
    {
        ArgumentException.ThrowIfNullOrEmpty(question);
        ArgumentNullException.ThrowIfNull(answered);
        Question = question;
        Answered = answered;
    }

    /// <summary>
    /// Optional message pages printed in order before <see cref="Question"/> (each one or two lines; ends with <c>\p</c> if
    /// omitted so each page waits for A or B with the game's arrow, like Birch's lines).
    /// </summary>
    public IReadOnlyList<string> Pages { get; init; } = [];

    /// <summary>The question text printed before the YES/NO menu opens.</summary>
    public string Question { get; }

    /// <summary>
    /// Callback invoked on the game thread once the player answers (after any <see cref="ConfirmQuestion"/>). Runs before the
    /// new game is set up (<c>NewGameInitData</c> clears every flag and var afterwards, and the player can still soft-reset and
    /// choose Continue), so a mod should keep the answer itself and apply it at <see cref="GameEvents.NewGame"/> or record it
    /// outside the game.
    /// </summary>
    public Action<GuestContext, bool> Answered { get; }

    /// <summary>Optional confirmation question asked only when the player answers YES to <see cref="Question"/>.</summary>
    public string? ConfirmQuestion { get; init; }

    /// <summary>Optional reply page printed after a final YES answer (ends with <c>\p</c> if omitted so it waits for A or B).</summary>
    public string? YesReply { get; init; }

    /// <summary>Optional reply page printed after a final NO answer (ends with <c>\p</c> if omitted so it waits for A or B).</summary>
    public string? NoReply { get; init; }

    /// <summary>Whether the YES/NO cursor starts on YES instead of NO. Default is <c>false</c> (cursor starts on NO).</summary>
    public bool DefaultYes { get; init; }
}

/// <summary>
/// Questions asked during the new-game intro (<c>Task_NewGameBirchSpeech_WaitForSpriteFadeInAndTextPrinter</c>), after
/// <c>gText_Birch_YourePlayer</c> ("I get it now!") and before <c>Task_NewGameBirchSpeech_AreYouReady</c>.
/// <para>
/// When no questions are registered, the wrapper passes straight through so the intro behaves identically to the base game.
/// When several mods register questions, each mod's wrapper runs its questions in registration order before passing through to
/// the next. If the player resets during the intro, the state resets when the intro fades in again without invoking
/// <see cref="IntroQuestion.Answered"/>.
/// </para>
/// <para>
/// <see cref="IntroQuestion.Answered"/> runs during the intro before <c>CB2_NewGame</c> calls <c>NewGameInitData</c>. That
/// function clears every flag and var afterwards, and the player can still soft-reset and choose Continue instead of starting
/// a new game. Keep the answer in the mod and apply it in <see cref="GameEvents.NewGame"/>, or record it outside the game.
/// </para>
/// </summary>
public sealed class NewGameIntro
{
    private const string AnchorFunction = "Task_NewGameBirchSpeech_WaitForSpriteFadeInAndTextPrinter";
    private const int FadeDoneDataIndex = 5; // tIsDoneFadingSprites in src/main_menu.c

    private readonly ExpansionGame _game;
    private readonly uint _tasks;
    private readonly uint _taskSize;
    private readonly uint _taskData;
    private readonly uint _stringVar4;
    private readonly ScriptEncoding _encoding;
    private readonly List<EncodedIntroQuestion> _questions = [];
    private readonly PerMachine<IntroQuestionFlow> _flows = new();
    private bool _hooked;

    internal sealed record EncodedIntroQuestion(
        IReadOnlyList<byte[]> Pages,
        byte[] Question,
        byte[]? ConfirmQuestion,
        byte[]? YesReply,
        byte[]? NoReply,
        bool DefaultYes,
        Action<GuestContext, bool> Answered);

    internal NewGameIntro(ExpansionGame game)
    {
        _game = game;
        _tasks = game.Symbols.Address("gTasks");
        var task = game.Layout.Struct("Task");
        (_taskSize, _taskData) = ((uint)task.Size, (uint)task["data"].Offset);
        _stringVar4 = game.Symbols.Address("gStringVar4");
        _encoding = ScriptEncoding.For(game.Layout);
    }

    /// <summary>
    /// Registers a question to ask during the new-game intro. Questions registered by the same mod run in registration order.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="question"/> is null, or <see cref="IntroQuestion.Pages"/> contains a null element.</exception>
    /// <exception cref="ArgumentException">Any text string is empty or contains characters or control codes the game cannot encode.</exception>
    public void Ask(IntroQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(question.Pages);

        var encodedPages = new List<byte[]>(question.Pages.Count);
        foreach (string page in question.Pages)
        {
            ArgumentException.ThrowIfNullOrEmpty(page);
            encodedPages.Add(_encoding.EncodeText(YesNoPrompt.EnsureParagraphEnd(page)));
        }

        byte[] encodedQuestion = _encoding.EncodeText(question.Question);
        byte[]? encodedConfirm = EncodeOptional(question.ConfirmQuestion, nameof(question.ConfirmQuestion), ensureParagraphEnd: false);
        byte[]? encodedYesReply = EncodeOptional(question.YesReply, nameof(question.YesReply), ensureParagraphEnd: true);
        byte[]? encodedNoReply = EncodeOptional(question.NoReply, nameof(question.NoReply), ensureParagraphEnd: true);

        lock (_questions)
        {
            _questions.Add(new EncodedIntroQuestion(
                encodedPages,
                encodedQuestion,
                encodedConfirm,
                encodedYesReply,
                encodedNoReply,
                question.DefaultYes,
                question.Answered));

            if (!_hooked)
            {
                _game.Functions.Wrap(AnchorFunction, OnWaitForSpriteFadeInAndTextPrinter);
                _hooked = true;
            }
        }
    }

    private byte[]? EncodeOptional(string? text, string paramName, bool ensureParagraphEnd)
    {
        if (text is null)
        {
            return null;
        }

        if (text.Length == 0)
        {
            throw new ArgumentException($"{paramName} cannot be empty; pass null to omit it.", paramName);
        }

        return _encoding.EncodeText(ensureParagraphEnd ? YesNoPrompt.EnsureParagraphEnd(text) : text);
    }

    private void OnWaitForSpriteFadeInAndTextPrinter(GuestContext context, Action next)
    {
        EncodedIntroQuestion[] snapshot;
        lock (_questions)
        {
            if (_questions.Count == 0)
            {
                next();
                return;
            }

            snapshot = [.. _questions];
        }

        var flow = _flows.Current;
        uint task = context.Argument(0) & 0xFFu;
        short fading = (short)context.Read16(_tasks + (task * _taskSize) + _taskData + (FadeDoneDataIndex * 2));
        if (fading == 0)
        {
            flow.Reset();
            next();
            return;
        }

        if (flow.Step == IntroStep.Done)
        {
            next();
            return;
        }

        bool printerActive = flow.NeedsPrinterCheck && YesNoPrompt.IsMessageActive(_game, context);
        YesNoChoice? choice = flow.NeedsYesNoPoll ? YesNoPrompt.PollYesNo(_game, context) : null;

        var step = flow.Advance(snapshot, printerActive, choice);
        if (step.Answered is { } answered)
        {
            var question = snapshot[answered.QuestionIndex];
            context.RunNested(c => question.Answered(c, answered.Answer));
        }

        if (step.TextToShow is { } text)
        {
            YesNoPrompt.ShowMessage(_game, context, _stringVar4, text);
        }

        if (step.OpenYesNoDefault is { } defaultYes)
        {
            YesNoPrompt.OpenYesNo(_game, context, defaultYes);
        }

        if (step.PassThrough)
        {
            next();
        }
    }
}

internal enum IntroStep
{
    Idle,
    WaitingText,
    WaitingYesNo,
    WaitingConfirmText,
    WaitingConfirmYesNo,
    WaitingReplyText,
    Done,
}

internal readonly record struct IntroStepResult(
    bool PassThrough,
    byte[]? TextToShow,
    bool? OpenYesNoDefault,
    (int QuestionIndex, bool Answer)? Answered);

/// <summary>Pure state machine driving <see cref="NewGameIntro"/> questions, factored for unit testing.</summary>
internal sealed class IntroQuestionFlow
{
    public IntroStep Step { get; private set; } = IntroStep.Idle;
    public int QuestionIndex { get; private set; }
    public int PageIndex { get; private set; }

    public bool NeedsPrinterCheck => Step is IntroStep.Idle or IntroStep.WaitingText or IntroStep.WaitingConfirmText or IntroStep.WaitingReplyText;
    public bool NeedsYesNoPoll => Step is IntroStep.WaitingYesNo or IntroStep.WaitingConfirmYesNo;

    public void Reset()
    {
        Step = IntroStep.Idle;
        QuestionIndex = 0;
        PageIndex = 0;
    }

    public IntroStepResult Advance(IReadOnlyList<NewGameIntro.EncodedIntroQuestion> questions, bool printerActive, YesNoChoice? choice)
    {
        if (questions.Count == 0)
        {
            Step = IntroStep.Done;
            return new IntroStepResult(PassThrough: true, null, null, null);
        }

        switch (Step)
        {
            case IntroStep.Idle:
                if (printerActive)
                {
                    return default;
                }

                QuestionIndex = 0;
                PageIndex = 0;
                return StartCurrentQuestion(questions, null);

            case IntroStep.WaitingText:
                if (printerActive)
                {
                    return default;
                }

                var current = questions[QuestionIndex];
                if (PageIndex < current.Pages.Count)
                {
                    PageIndex++;
                    if (PageIndex < current.Pages.Count)
                    {
                        return new IntroStepResult(false, current.Pages[PageIndex], null, null);
                    }

                    return new IntroStepResult(false, current.Question, null, null);
                }

                Step = IntroStep.WaitingYesNo;
                return new IntroStepResult(false, null, current.DefaultYes, null);

            case IntroStep.WaitingYesNo:
                if (choice is not (YesNoChoice.Yes or YesNoChoice.No))
                {
                    return default;
                }

                var q = questions[QuestionIndex];
                if (choice == YesNoChoice.Yes && q.ConfirmQuestion is { } confirm)
                {
                    Step = IntroStep.WaitingConfirmText;
                    return new IntroStepResult(false, confirm, null, null);
                }

                return FinishQuestion(questions, choice == YesNoChoice.Yes);

            case IntroStep.WaitingConfirmText:
                if (printerActive)
                {
                    return default;
                }

                Step = IntroStep.WaitingConfirmYesNo;
                return new IntroStepResult(false, null, questions[QuestionIndex].DefaultYes, null);

            case IntroStep.WaitingConfirmYesNo:
                if (choice is not (YesNoChoice.Yes or YesNoChoice.No))
                {
                    return default;
                }

                return FinishQuestion(questions, choice == YesNoChoice.Yes);

            case IntroStep.WaitingReplyText:
                if (printerActive)
                {
                    return default;
                }

                return AdvanceToNextQuestion(questions, null);

            case IntroStep.Done:
            default:
                return new IntroStepResult(PassThrough: true, null, null, null);
        }
    }

    private IntroStepResult StartCurrentQuestion(IReadOnlyList<NewGameIntro.EncodedIntroQuestion> questions, (int QuestionIndex, bool Answer)? answered)
    {
        var q = questions[QuestionIndex];
        Step = IntroStep.WaitingText;
        byte[] text = PageIndex < q.Pages.Count ? q.Pages[PageIndex] : q.Question;
        return new IntroStepResult(false, text, null, answered);
    }

    private IntroStepResult FinishQuestion(IReadOnlyList<NewGameIntro.EncodedIntroQuestion> questions, bool answer)
    {
        var answered = (QuestionIndex, answer);
        var q = questions[QuestionIndex];
        byte[]? reply = answer ? q.YesReply : q.NoReply;
        if (reply is not null)
        {
            Step = IntroStep.WaitingReplyText;
            return new IntroStepResult(false, reply, null, answered);
        }

        return AdvanceToNextQuestion(questions, answered);
    }

    private IntroStepResult AdvanceToNextQuestion(IReadOnlyList<NewGameIntro.EncodedIntroQuestion> questions, (int QuestionIndex, bool Answer)? answered)
    {
        QuestionIndex++;
        PageIndex = 0;
        if (QuestionIndex < questions.Count)
        {
            return StartCurrentQuestion(questions, answered);
        }

        Step = IntroStep.Done;
        return new IntroStepResult(PassThrough: true, null, null, answered);
    }
}

public sealed partial class ExpansionGame
{
    private NewGameIntro? _newGameIntro;

    /// <summary>
    /// Asking questions during Professor Birch's new-game intro (<see cref="Sdk.NewGameIntro"/>).
    /// </summary>
    public NewGameIntro NewGameIntro => CreateOnce(ref _newGameIntro, () =>
    {
        RequireCapability(Capabilities.NewGameIntro);
        return new NewGameIntro(this);
    });
}
