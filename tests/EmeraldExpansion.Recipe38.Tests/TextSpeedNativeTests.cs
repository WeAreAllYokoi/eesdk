using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // text-speed: TextSpeed.Force on the field message box. Build 46 reads the speed only through GetPlayerTextSpeed.part.0: the delay,
    // modifier and scroll-speed getters and IsPlayerTextSpeedInstant call it, and RenderText and RunTextPrinters inline the last two.
    // Each getter must give the forced speed's own table value, a printed message must
    // take the forced speed's time, the player's saved option must stay, and messageautoscroll's forced mid speed must still win.
    private static void VerifyTextSpeedForce(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        uint slow = scene.Named("OPTIONS_TEXT_SPEED_SLOW"), mid = slow + 1, fast = slow + 2, instant = scene.Named("OPTIONS_TEXT_SPEED_INSTANT");
        Assert.Equal(slow + 3, instant); // consecutive in include/constants/global.h
        var speedField = game.Layout.Struct("SaveBlock2")["optionsTextSpeed"];
        uint speedMask = ((1u << speedField.BitCount) - 1) << speedField.BitShift;
        uint SpeedAt() => scene.SaveBlock2 + (uint)speedField.Offset; // the save blocks move (re-read the pointer)
        uint Saved() => (Memory.Read16(SpeedAt()) & speedMask) >> speedField.BitShift;
        void Save(uint speed) => Memory.Write16(SpeedAt(), (ushort)((Memory.Read16(SpeedAt()) & ~speedMask) | (speed << speedField.BitShift)));
        string[] getters = ["GetPlayerTextSpeedDelay", "GetPlayerTextSpeedModifier", "GetPlayerTextScrollSpeed", "IsPlayerTextSpeedInstant"];
        uint[] Getters() => [.. getters.Select(g => scene.Call(g))];

        int? forced = null;
        int asked = 0;
        TextSpeed.Force(game, _ => { asked++; return forced; });

        // The game's own answers for each saved speed, with nothing forced
        var table = new Dictionary<uint, uint[]>();
        foreach (uint speed in (uint[])[slow, mid, fast, instant])
        {
            Save(speed);
            table[speed] = Getters();
        }
        Assert.NotEqual(table[slow], table[fast]);

        // Saved SLOW, each speed forced: every getter answers from the forced speed's tables
        Save(slow);
        var getterCases = new List<object>();
        foreach (uint speed in (uint[])[slow, mid, fast, instant])
        {
            forced = (int)speed;
            uint[] got = Getters();
            Assert.True(table[speed].SequenceEqual(got), $"forced {speed}: {string.Join(", ", getters.Zip(got, (g, v) => $"{g} {v}"))}; expected {string.Join(", ", table[speed])}");
            getterCases.Add(new { forced = speed, savedSpeed = slow, values = getters.Zip(got).ToDictionary(p => p.First, p => p.Second) });
        }

        forced = null;
        Assert.True(table[slow].SequenceEqual(Getters()), "with nothing forced the getters give the saved speed's values");

        // The printer each message adds (the field message box prints gStringVar4, where ShowFieldMessage expands the message, on
        // window 0), the frame it was added on and its speed argument; other window-0 printers (TEXT_SKIP_DRAW ones) are not it
        long added = -1;
        uint addedDelay = 0, messageText = scene.Address("gStringVar4");
        var otherPrinters = new List<uint>();
        game.Functions.Wrap("AddTextPrinter", (c, next) =>
        {
            // TextPrinterTemplate (include/text.h): currentChar, then the u8-sized type (WINDOW_TEXT_PRINTER 0) and windowId
            if (Memory.Read8(c.Argument(0) + 4) == 0 && Memory.Read8(c.Argument(0) + 5) == 0)
            {
                if (Memory.Read32(c.Argument(0)) == messageText) (added, addedDelay) = (scene.Frames, c.Argument(1) & 0xFF);
                else otherPrinters.Add(c.Argument(1) & 0xFF);
            }
            next();
        });
        bool Printing() => scene.Call("IsTextPrinterActiveOnWindow", 0) != 0;
        scene.Warp("MAP_ROUTE101", 10, 10);
        void StartMessage(string text, bool autoScroll = false)
        {
            added = -1;
            var script = scene.NewScript().Op("LOCKALL").Op(autoScroll ? "MESSAGEAUTOSCROLL" : "MESSAGE").Word(scene.Text(text))
                .Op("WAITMESSAGE").Op("WAITBUTTONPRESS").Op("CLOSEMESSAGE").Op("RELEASEALL").Op("END");
            scene.RunScript(script, "message");
            scene.Until(() => added >= 0, "the message printer", 120);
        }
        // Frames from the printer's start until it stops printing, or -1 if still active after limit frames
        int PrintFrames(int limit = 600)
        {
            for (int i = 0; Printing(); i++)
            {
                if (i >= limit) return -1;
                scene.Frame();
            }
            return (int)(scene.Frames - added);
        }
        const string Line = "ABCDEFGHIJKLMNOPQRST";
        const int DrawBox = 2; // Task_DrawFieldMessage loads and draws the box (states 0 and 1) before its printer runs
        (int Frames, uint Delay) Print(int? speed, string what)
        {
            forced = speed;
            StartMessage(Line);
            int frames = PrintFrames();
            uint delay = addedDelay;
            scene.PlayUntilIdle(what, 1200);
            return (frames, delay);
        }

        // Saved SLOW: the message prints slowly; forced INSTANT it prints in its first frame; forced FAST faster than slow
        var playerSlow = Print(null, "the slow message");
        var forcedInstant = Print((int)instant, "the forced instant message");
        var forcedFast = Print((int)fast, "the forced fast message");
        var released = Print(null, "the message after the force ends");
        // Saved FAST, forced SLOW: the force slows text down as well
        Save(fast);
        var playerFast = Print(null, "the fast message");
        var forcedSlow = Print((int)slow, "the forced slow message");
        forced = null;
        uint savedAfter = Saved();

        Assert.True(playerSlow.Frames >= Line.Length && released.Frames >= Line.Length, $"slow printing took {playerSlow.Frames} / {released.Frames} frames");
        Assert.True(forcedInstant.Frames is >= 0 and <= DrawBox + 1, $"forced instant printing took {forcedInstant.Frames} frames");
        Assert.True(forcedFast.Frames > 0 && forcedFast.Frames < playerSlow.Frames, $"forced fast {forcedFast.Frames} frames, saved slow {playerSlow.Frames}");
        Assert.True(forcedSlow.Frames >= Line.Length && forcedSlow.Frames > playerFast.Frames, $"forced slow {forcedSlow.Frames} frames, saved fast {playerFast.Frames}");
        Assert.Equal((table[slow][0], table[instant][0], table[fast][0], table[slow][0]), (playerSlow.Delay, forcedInstant.Delay, forcedFast.Delay, forcedSlow.Delay));
        Assert.Equal(fast, savedAfter);
        cases.Add(new { feature = "text-speed/force", getters = getterCases, gameTables = table.ToDictionary(t => t.Key.ToString(), t => t.Value),
            frames = new { savedSlow = playerSlow.Frames, forcedInstant = forcedInstant.Frames, forcedFast = forcedFast.Frames, afterTheForceEnds = released.Frames,
                savedFast = playerFast.Frames, forcedSlowOverSavedFast = forcedSlow.Frames },
            printerDelays = new { savedSlow = playerSlow.Delay, forcedInstant = forcedInstant.Delay, forcedFast = forcedFast.Delay, forcedSlow = forcedSlow.Delay },
            framesIncludeTheTwoBoxDrawingFrames = true, savedOptionAfter = savedAfter, speedAsked = asked, otherWindow0PrinterSpeeds = otherPrinters });

        // messageautoscroll forces the mid speed (gTextFlags.forceMidTextSpeed, tested before GetPlayerTextSpeed.part.0 runs): it wins over
        // a forced INSTANT, which applies again once InitFieldMessageBox clears the game's force
        forced = (int)instant;
        StartMessage(Line + "|" + Line, autoScroll: true);
        uint autoScrollSpeed = scene.Call("GetPlayerTextSpeed");
        int autoScrollFrames = PrintFrames(limit: 1200);
        scene.PlayUntilIdle("the auto-scroll message", 1200);
        scene.Call("InitFieldMessageBox");
        uint afterInit = scene.Call("GetPlayerTextSpeed");
        forced = null;
        Assert.Equal(mid, autoScrollSpeed);
        Assert.True(autoScrollFrames > DrawBox + 1, $"the auto-scroll message printed in {autoScrollFrames} frames");
        Assert.Equal(instant, afterInit);
        cases.Add(new { feature = "text-speed/game-forced-mid-speed-wins", forced = instant, speedDuringAutoScroll = autoScrollSpeed, autoScrollFrames, speedAfterInitFieldMessageBox = afterInit });
    }
}
