using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk.Travel;

/// <summary>Opens the game's dynamic multichoice menu from a script native; the script waits with <c>waitstate</c> only when it opened.</summary>
internal static class DynamicMenu
{
    /// <summary>
    /// Pushes each option's label and result ID onto the game's dynamic multichoice stack and shows the menu at the right of
    /// the screen, its frame resting on the message box, as the game places its own YES/NO menu. On success, the game sets
    /// <c>VAR_RESULT</c> to <c>0xFF</c> and later writes the chosen option's ID (or <c>MULTI_B_PRESSED</c>, 127, when the
    /// player presses B). If the game refuses to open the menu (e.g. a multichoice task is already active), sets
    /// <c>VAR_RESULT</c> to <paramref name="cancelId"/> and returns <see langword="false"/> so the script can skip
    /// <c>waitstate</c>.
    /// </summary>
    public static bool Show(ExpansionGame game, ScriptCall call, IReadOnlyList<(string Label, uint Id)> options, uint cancelId = 127)
    {
        var context = call.Context;
        byte[][] texts = [.. options.Select(o => game.Scripts.Encoding.EncodeText(o.Label))];
        uint buffer = context.Reserve(texts.Max(text => text.Length));
        for (int i = 0; i < texts.Length; i++)
        {
            byte[] bytes = texts[i];
            for (int j = 0; j < bytes.Length; j++)
                Guest.Memory.Write8(buffer + (uint)j, bytes[j]);
            game.Functions.Call(context, "ADMG_DynamicMultichoice_Push", buffer, options[i].Id);
        }

        // The frame's corner is (left, top): the game moves a left past the screen back until the menu fits, so 29 puts it at
        // the right edge. Each row is 2 tiles, and the frame's bottom (row top + rows + 1) sits on row 13, just above the
        // message box's frame on row 14. Six rows fill that space; with more, the menu scrolls.
        // ignoreBPress = 0 means pressing B is accepted (returns MULTI_B_PRESSED).
        const uint left = 29, ignoreBPress = 0, unsorted = 0, first = 0, shown = 6;
        uint rows = (uint)Math.Min(texts.Length, (int)shown);
        uint top = 12 - (2 * rows);
        uint plain = (uint)game.Layout.Constant("DYN_MULTICHOICE_CB_NONE");
        uint opened = game.Functions.Call(context, "ADMG_DynamicMultichoice_ShowStack", left, top, ignoreBPress, shown, unsorted, first, plain);
        if (opened == 0)
        {
            call.Result = cancelId;
            return false;
        }

        return true;
    }
}
