using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Start menu options (game.StartMenu), EE_R38_VERIFY_FEATURE=c-tests/start-menu/added-options: two mods add one each, and the
    // game's own menu shows, scrolls and runs them, driven by its own keys in the field.
    private static object VerifyStartMenuOptions(ExpansionGame game, ExpansionGame other, FrameHarness h)
    {
        int firstChosen = 0, secondChosen = 0;
        var first = game.StartMenu.Add("FIRST", _ => firstChosen++);
        var second = other.StartMenu.Add("SECOND", _ => secondChosen++);
        uint Cursor() => Memory.Read8(h.Address("sStartMenuCursorPos"));
        uint Rows() => Memory.Read8(h.Address("sNumStartMenuActions"));
        byte Row(uint row) => Memory.Read8(h.Address("sCurrentStartMenuActions") + row);
        void Open()
        {
            FieldKeys(h, FrameHarness.Start);
            h.Until(() => h.Call("GetStartMenuWindowId") != 0xFF, "the Start menu", 30);
            for (int i = 0; i < 12; i++) h.Frame();
        }

        FieldStart(h);
        foreach (string flag in new[] { "FLAG_SYS_POKEMON_GET", "FLAG_SYS_POKENAV_GET" }) h.Call("FlagSet", h.Named(flag));

        // The game's eight options and the mods' two: nine rows, with the tenth past the end
        Open();
        Assert.Equal(9u, Rows());
        byte pokedex = Row(0);
        for (int i = 0; i < 8; i++) Press(h, FrameHarness.Down);
        Assert.Equal(8u, Cursor());
        Press(h, FrameHarness.Down);                     // EXIT comes up from below, under the cursor
        Assert.Equal(8u, Cursor());
        Assert.NotEqual(pokedex, Row(0));
        Press(h, FrameHarness.Down);                     // past the last option, the menu starts over
        Assert.Equal((0u, pokedex), (Cursor(), Row(0)));
        Press(h, FrameHarness.Up);                       // and back to the last one
        Assert.Equal(8u, Cursor());
        Assert.NotEqual(pokedex, Row(0));

        // From EXIT: OPTION, SAVE, SECOND. Its mod's work runs once the field is idle again
        for (int i = 0; i < 3; i++) Press(h, FrameHarness.Up);
        Press(h, FrameHarness.A);
        h.Until(() => secondChosen == 1, "the second mod's option", 120);
        Assert.Equal(0, firstChosen);
        h.Until(h.Idle, "an idle field after the option", 120);

        // A menu left for a full screen that goes back to the field, as using a rod from the bag does: its arrows are gone, and a
        // script that saves then closes a menu that isn't open
        int removed = 0;
        game.Functions.Hook("RemoveScrollIndicatorArrowPair", _ => removed++);
        Open();
        Press(h, FrameHarness.B);
        h.Until(h.Idle, "the closed menu", 120);
        Assert.Equal(1, removed);
        Open();
        h.Call("SetMainCallback2", h.Address("CB2_ReturnToField") | 1u);
        h.Until(h.Idle, "the field again", 600);
        h.Call("RemoveStartMenuWindow");
        Assert.Equal(1, removed);

        // Hidden options leave the menu as the game has it
        (first.IsVisible, second.IsVisible) = (false, false);
        Open();
        Assert.Equal(8u, Rows());
        Press(h, FrameHarness.B);
        h.Until(h.Idle, "the closed Start menu", 120);

        return new { options = new[] { first.Label, second.Label }, chosen = second.Label };
    }
}
