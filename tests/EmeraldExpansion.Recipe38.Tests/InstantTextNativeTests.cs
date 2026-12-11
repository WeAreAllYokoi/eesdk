using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // instant-text variants: "flag" binds FLAG_TEXT_SPEED_INSTANT (toggled while the game runs); "option" selects TEXT_SPEED_INSTANT;
    // "autoscroll" selects AUTO_SCROLL_TEXT with a 5-frame NUM_FRAMES_AUTO_SCROLL_DELAY; "autoscroll-slow" the same with 255
    private static void ConfigureInstantText(GameConfig config, string variant)
    {
        switch (variant)
        {
            case "flag": config.Configure("FLAG_TEXT_SPEED_INSTANT", 1); break;
            case "option": config.ConfigureNamed("TEXT_SPEED_INSTANT", "TRUE"); break;
            case "autoscroll" or "autoscroll-slow":
                config.Configure("AUTO_SCROLL_TEXT", 1);
                config.Configure("NUM_FRAMES_AUTO_SCROLL_DELAY", variant == "autoscroll" ? 5u : 255u);
                break;
            default: throw new ArgumentException("instant-text variant " + variant);
        }
    }

    // instant-text: the field message box (text.c GetPlayerTextSpeed / RunTextPrinters / RenderText) under the instant routes, the
    // forced mid speed of messageautoscroll, prompts with and without AUTO_SCROLL_TEXT, and the player's saved option
    private static void VerifyInstantText(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        var config = game.Config;
        uint slow = scene.Named("OPTIONS_TEXT_SPEED_SLOW"), mid = slow + 1, fast = slow + 2, instant = scene.Named("OPTIONS_TEXT_SPEED_INSTANT");
        Assert.Equal(slow + 3, instant); // consecutive in include/constants/global.h
        var speedField = game.Layout.Struct("SaveBlock2")["optionsTextSpeed"];
        uint speedMask = ((1u << speedField.BitCount) - 1) << speedField.BitShift;
        uint SpeedAt() => scene.SaveBlock2 + (uint)speedField.Offset; // the save blocks move (re-read the pointer)
        uint Saved() => (Memory.Read16(SpeedAt()) & speedMask) >> speedField.BitShift;
        void Save(uint speed) => Memory.Write16(SpeedAt(), (ushort)((Memory.Read16(SpeedAt()) & ~speedMask) | (speed << speedField.BitShift)));
        uint Speed() => scene.Call("GetPlayerTextSpeed");

        // The window-0 printer each message adds (the field message box), and the frame it was added on
        long added = -1;
        game.Functions.Wrap("AddTextPrinter", (c, next) =>
        {
            // TextPrinterTemplate (include/text.h): currentChar, then the u8-sized type (WINDOW_TEXT_PRINTER 0) and windowId
            if (Memory.Read8(c.Argument(0) + 4) == 0 && Memory.Read8(c.Argument(0) + 5) == 0) added = scene.Frames;
            next();
        });
        int downArrows = 0;
        game.Functions.Wrap("TextPrinterDrawDownArrow", (_, next) => { downArrows++; next(); });
        bool Printing() => scene.Call("IsTextPrinterActiveOnWindow", 0) != 0;

        scene.Warp("MAP_ROUTE101", 10, 10);
        // A message on the field box: lockall, message, waitmessage, waitbuttonpress, closemessage, releaseall, end
        void StartMessage(string text, bool autoScroll = false)
        {
            added = -1;
            var script = scene.NewScript().Op("LOCKALL").Op(autoScroll ? "MESSAGEAUTOSCROLL" : "MESSAGE").Word(scene.Text(text))
                .Op("WAITMESSAGE").Op("WAITBUTTONPRESS").Op("CLOSEMESSAGE").Op("RELEASEALL").Op("END");
            scene.RunScript(script, "message");
            scene.Until(() => added >= 0, "the message printer", 120);
        }
        // Frames from the printer's start (or from now) until it stops printing (finished), or -1 if still active after limit frames
        int PrintFrames(int limit = 600, bool fromNow = false, ushort key = 0)
        {
            long start = fromNow ? scene.Frames : added;
            for (int i = 0; Printing(); i++)
            {
                if (i >= limit) return -1;
                scene.Frame(key);
            }
            return (int)(scene.Frames - start);
        }
        void Finish(string what) => scene.PlayUntilIdle(what, 1200);
        const string Line = "ABCDEFGHIJKLMNOPQRST";
        const int DrawBox = 2; // Task_DrawFieldMessage loads and draws the box (states 0 and 1) before its printer runs

        switch (variant)
        {
            case "flag":
            {
                ushort slot = config.SlotOf("FLAG_TEXT_SPEED_INSTANT");
                // instant-dialogue: a zeroed save holds the slow option; the bound flag prints the page in the frame it starts
                Save(slow);
                Assert.Equal(slow, Speed());
                StartMessage(Line);
                int slowFrames = PrintFrames();
                Finish("the slow message");
                game.Flags.Set(scene.Context, slot);
                Assert.Equal(instant, Speed());
                Assert.Equal(1u, scene.Call("IsPlayerTextSpeedInstant"));
                StartMessage(Line);
                int flagFrames = PrintFrames();
                Finish("the instant message");
                game.Flags.Clear(scene.Context, slot);
                Assert.Equal(slow, Speed());
                StartMessage(Line);
                int clearedFrames = PrintFrames();
                Finish("the message after clearing the flag");
                // Set while a slow message prints: the rest of the page appears on the next frame (RenderText re-reads the speed)
                StartMessage(Line);
                scene.Wait(3);
                Assert.True(Printing());
                game.Flags.Set(scene.Context, slot);
                long toggledAt = scene.Frames;
                PrintFrames();
                int toggledFrames = (int)(scene.Frames - toggledAt);
                Finish("the message toggled mid-print");
                // A prompt still waits for the player: the first page prints at once, then nothing moves until A
                StartMessage("ABC|DEF");
                int heldAtPrompt = PrintFrames(limit: 90);
                scene.Press(FieldScene.A, 0);
                int afterPrompt = PrintFrames(fromNow: true) + 1;
                Finish("the prompted message");
                Assert.True(slowFrames >= Line.Length && clearedFrames >= Line.Length, $"slow printing took {slowFrames} / {clearedFrames} frames");
                Assert.True(flagFrames <= DrawBox + 1 && afterPrompt <= 4, // after A the page scrolls up 16 px at 6 px a frame (sTextScrollSpeeds), then prints at once
                    $"instant printing took {flagFrames} frames, {afterPrompt} after the prompt");
                Assert.Equal(-1, heldAtPrompt);
                Assert.True(toggledFrames <= 1, $"after the mid-print toggle the page took {toggledFrames} more frames");
                cases.Add(new { feature = "instant-text/instant-dialogue", route = "FLAG_TEXT_SPEED_INSTANT binding", savedSpeed = "SLOW", slowFrames, flagFrames, clearedFrames,
                    framesAfterMidPrintToggle = toggledFrames, framesIncludeTheTwoBoxDrawingFrames = true, heldAtPromptFor90Frames = true, framesAfterPromptA = afterPrompt });

                // forced-speed-dialogue-rules: messageautoscroll (cable club, contest and tower lobbies) forces the mid speed over
                // instant text and advances without input; the force stays until the next InitFieldMessageBox
                StartMessage(Line + "|" + Line, autoScroll: true);
                uint forcedSpeed = Speed();
                int forcedFrames = PrintFrames(limit: 1200);
                Finish("the auto-scroll message");
                uint afterScene = Speed();
                scene.Call("InitFieldMessageBox");
                uint afterInit = Speed();
                Assert.Equal(mid, forcedSpeed);
                Assert.True(forcedFrames > 2, $"the forced message printed in {forcedFrames} frames");
                Assert.Equal(instant, afterInit);
                cases.Add(new { feature = "instant-text/forced-speed-dialogue-rules", instantFlagSet = true, speedDuringAutoScroll = forcedSpeed, forcedFrames,
                    advancedPastPromptWithoutKeys = forcedFrames > 0, speedAfterTheScript = afterScene, speedAfterInitFieldMessageBox = afterInit });

                // automatic-scrolling-and-prompts (AUTO_SCROLL_TEXT at its compiled FALSE): a prompt waits with the down arrow until A
                game.Flags.Clear(scene.Context, slot);
                Save(fast);
                int arrowsBefore = downArrows;
                StartMessage("AB|CD");
                int manualHeld = PrintFrames(limit: 300);
                int arrows = downArrows - arrowsBefore;
                scene.Press(FieldScene.A, 0);
                int manualFrames = PrintFrames(limit: 120, fromNow: true) + 1;
                Finish("the manual message");
                Assert.Equal(-1, manualHeld);
                Assert.True(arrows > 0 && manualFrames is > 0 and < 120, $"down arrows {arrows}, frames after A {manualFrames}");
                cases.Add(new { feature = "instant-text/automatic-scrolling-and-prompts", autoScrollText = false, heldFor300FramesWithoutKeys = true, downArrowDraws = arrows, framesAfterA = manualFrames });

                // restore-the-saved-text-speed: the flag never writes the player's option; clearing it gives the option back
                game.Flags.Set(scene.Context, slot);
                StartMessage(Line);
                PrintFrames();
                Finish("the instant message over a fast save");
                uint savedUnderFlag = Saved();
                game.Flags.Clear(scene.Context, slot);
                uint restored = Speed();
                // A saved value above INSTANT is rewritten to FAST by GetPlayerTextSpeed itself (text.c)
                Save(5);
                uint clampedSpeed = Speed(), clampedSave = Saved();
                Assert.True(savedUnderFlag == fast && restored == fast && clampedSpeed == fast && clampedSave == fast, $"{savedUnderFlag} {restored} {clampedSpeed} {clampedSave}");

                // The option menu with INSTANT (3) saved, which only a mod can write: TextSpeed_DrawChoices has u8 styles[3] and writes
                // styles[selection] (option_menu.c), so no speed is drawn selected and the write lands past the array
                var drawn = new List<(uint Text, uint Style)>();
                uint slowText = scene.Address("gText_TextSpeedSlow"), midText = scene.Address("gText_TextSpeedMid"), fastText = scene.Address("gText_TextSpeedFast");
                game.Functions.Wrap("DrawOptionMenuChoice", (c, next) =>
                {
                    if (c.Argument(0) == slowText || c.Argument(0) == midText || c.Argument(0) == fastText) drawn.Add((c.Argument(0), c.Argument(3) & 0xFF));
                    next();
                });
                var selections = new List<uint>();
                game.Functions.Wrap("TextSpeed_DrawChoices", (c, next) => { selections.Add(c.Argument(0) & 0xFF); next(); });
                uint StyleOf(uint text, int from) => drawn.Skip(from).Last(d => d.Text == text).Style;
                Save(instant);
                Memory.Write32(scene.Address("gMain") + scene.Offset("Main", "savedCallback"), scene.Address("CB2_ReturnToField") | 1u);
                scene.Call("SetMainCallback2", scene.Address("CB2_InitOptionMenu") | 1u);
                scene.Until(() => scene.TaskActive("Task_OptionMenuProcessInput"), "the option menu", 300);
                uint[] opened = [StyleOf(slowText, 0), StyleOf(midText, 0), StyleOf(fastText, 0)];
                int beforeRight = drawn.Count;
                scene.Press(FieldScene.Right, 4);
                uint[] afterRight = [StyleOf(slowText, beforeRight), StyleOf(midText, beforeRight), StyleOf(fastText, beforeRight)];
                scene.Press(FieldScene.B, 0);
                scene.Until(scene.Idle, "the field after the option menu", 600);
                Assert.Equal(instant, selections[0]);
                Assert.Equal([0u, 0, 0], opened); // nothing highlighted: the selection went to styles[3]
                Assert.Equal([1u, 0, 0], afterRight); // Right from 3 wraps to SLOW (TextSpeed_ProcessInput: selection <= 1, else 0)
                cases.Add(new { feature = "instant-text/restore-the-saved-text-speed", route = "FLAG_TEXT_SPEED_INSTANT binding", savedFastKeptUnderFlag = savedUnderFlag,
                    speedAfterClearing = restored, savedFiveReadAs = clampedSpeed, savedFiveRewrittenTo = clampedSave,
                    optionMenuWithSavedInstant = new { firstDrawSelection = selections[0], styles = opened, stylesAfterRight = afterRight, savedAfterExit = Saved() },
                    upstreamDefect = "option_menu.c TextSpeed_DrawChoices writes styles[3] (u8 styles[3]) when OPTIONS_TEXT_SPEED_INSTANT is saved; the menu shows no speed selected" });
                break;
            }
            case "option":
            {
                // instant-dialogue and restore-the-saved-text-speed through the load-time option, over a FAST save
                Save(fast);
                Assert.Equal(instant, Speed());
                StartMessage(Line);
                int optionFrames = PrintFrames();
                Finish("the instant-option message");
                Assert.True(optionFrames <= DrawBox + 1, $"instant printing took {optionFrames} frames");
                Assert.Equal(fast, Saved());
                cases.Add(new { feature = "instant-text/instant-dialogue", route = "TEXT_SPEED_INSTANT option", optionFrames });
                cases.Add(new { feature = "instant-text/restore-the-saved-text-speed", route = "TEXT_SPEED_INSTANT option", savedFastKept = Saved() });
                break;
            }
            case "autoscroll":
            {
                // automatic-scrolling-and-prompts: past the prompt with no keys at all (TextPrinterWaitAutoMode counts render
                // calls, several per frame at the speed modifier, so the delay is not a frame count)
                Save(fast);
                StartMessage("AB|CD");
                int autoFrames = PrintFrames(limit: 600);
                Finish("the auto-scrolled message");
                Assert.True(autoFrames > 0, "the auto-scroll message did not finish without keys in 600 frames");
                cases.Add(new { feature = "instant-text/automatic-scrolling-and-prompts", autoScrollText = true, delay = 5, framesToFinishWithoutKeys = autoFrames });
                break;
            }
            case "autoscroll-slow":
            {
                // With a 255 delay the prompt still auto-advances, and A (SetResultWithButtonPress) advances it sooner
                Save(fast);
                StartMessage("AB|CD");
                int withoutKeys = PrintFrames(limit: 3000);
                Finish("the slow auto-scroll message");
                StartMessage("AB|CD");
                int withA = PrintFrames(limit: 3000, key: FieldScene.A);
                Finish("the message advanced with A");
                Assert.True(withoutKeys > 0 && withA > 0 && withA < withoutKeys, $"without keys {withoutKeys} frames, holding A {withA}");
                cases.Add(new { feature = "instant-text/automatic-scrolling-and-prompts", autoScrollText = true, delay = 255, framesWithoutKeys = withoutKeys, framesPressingA = withA });
                break;
            }
        }
    }
}
