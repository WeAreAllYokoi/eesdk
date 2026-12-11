namespace EmeraldExpansion.Sdk;

internal enum YesNoChoice
{
    Pending,
    Yes,
    No,
}

/// <summary>
/// Prints message pages in window 0 using the game's text printer and opens/polls the standard parameterized YES/NO menu.
/// </summary>
internal static class YesNoPrompt
{
    private const sbyte MenuYes = 0;
    private const sbyte MenuNo = 1;
    private const sbyte MenuBPressed = -1;

    public static void ShowMessage(ExpansionGame game, GuestContext context, uint stringVar4, byte[] encodedText)
    {
        uint buffer = context.Reserve(encodedText.Length);
        context.WriteBytes(buffer, encodedText);
        game.Functions.Call(context, "FillWindowPixelBuffer", 0u, 0x11u);
        game.Functions.Call(context, "StringExpandPlaceholders", stringVar4, buffer);
        game.Functions.Call(context, "AddTextPrinterForMessage", 1u);
    }

    public static bool IsMessageActive(ExpansionGame game, GuestContext context) =>
        game.Functions.Call(context, "RunTextPrintersAndIsPrinter0Active").Value != 0;

    public static void OpenYesNo(
        ExpansionGame game,
        GuestContext context,
        bool defaultYes = false,
        uint x = 2u,
        uint y = 1u,
        uint baseTileNum = 0xF3u,
        uint baseBlock = 0xDFu,
        uint yesNoPalNum = 2u,
        uint winPalNum = 15u)
    {
        game.Functions.Call(context, "CreateYesNoMenuParameterized", x, y, baseTileNum, baseBlock, yesNoPalNum, winPalNum);
        if (!defaultYes)
        {
            game.Functions.Call(context, "Menu_MoveCursorNoWrapAround", 1u);
        }
    }

    public static YesNoChoice PollYesNo(ExpansionGame game, GuestContext context) =>
        InterpretChoice(game.Functions.Call(context, "Menu_ProcessInputNoWrapClearOnChoose").AsSByte());

    /// <summary>Appends <c>\p</c> so the game's text printer shows the down arrow and waits for A or B before finishing.</summary>
    internal static string EnsureParagraphEnd(string text) =>
        text.EndsWith(@"\p", StringComparison.Ordinal) ? text : text + @"\p";

    /// <summary>Maps the raw return value of <c>Menu_ProcessInputNoWrapClearOnChoose</c> to a <see cref="YesNoChoice"/>.</summary>
    internal static YesNoChoice InterpretChoice(sbyte raw) => raw switch
    {
        MenuYes => YesNoChoice.Yes,
        MenuNo or MenuBPressed => YesNoChoice.No,
        _ => YesNoChoice.Pending,
    };
}
