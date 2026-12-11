using ADMG101.ModApi.UI;
using ADMG101.ModApi.Input;

namespace EmeraldExpansion.SdkExamples.UiCheck;

/// <summary>
/// Verification: a panel and an overlapping corner in window space, a marker in game-screen space, a global F6 action
/// that toggles the panel's focus, and an X action the panel receives while it has focus.
/// </summary>
public sealed class UiCheckMod : IMod
{
    public static readonly ModKey Toggle = ModKey.Parse("ui-check:toggle");
    public static readonly ModKey Select = ModKey.Parse("ui-check:select");
    private static readonly ModKey Pixel = ModKey.Parse("ui-check:fonts/pixel");
    private long _toggles;

    public void Load(Mod mod)
    {
        mod.Input.Declare(mod, new InputAction(Toggle, "Toggle the panel focus", [new InputControl("key:F6")], Global: true));
        mod.Input.Declare(mod, new InputAction(Select, "Select in the panel", [new InputControl("key:X")]));
        mod.Resources.Add(mod, Pixel, "ttf", () => mod.ReadFile("assets/pixel-test.ttf"));
        // One mod's layers come in the order they are provided, the first on top: the corner over the panel
        mod.Provide<IUiLayer>(new Corner());
        mod.Provide<IUiLayer>(new Panel(mod));
        mod.Provide<IUiLayer>(new Marker());

        // The global action, counted on the game thread: the press count misses no press however the polls and frames interleave
        mod.FrameFinished += () =>
        {
            long toggles = mod.Input.PressCount(Toggle);
            for (; _toggles < toggles; _toggles++)
            {
                if (mod.Input.HasFocus(mod))
                {
                    mod.Input.ReleaseFocus(mod);
                    mod.Log.Info("Panel focus released.");
                }
                else
                {
                    mod.Input.RequestFocus(mod, exclusive: false);
                    mod.Log.Info("Panel has focus.");
                }
            }
        };
    }

    /// <summary>A translucent panel with built-in and TrueType text, showing focus and select presses.</summary>
    private sealed class Panel(Mod mod) : IUiLayer
    {
        private int _selects;

        public UiSpace Space => UiSpace.Window;

        public bool IsVisible => true;

        public void Draw(UiCanvas canvas)
        {
            bool focused = mod.Input.HasFocus(mod);
            canvas.Fill(new UiRect(16, 16, 300, 70), focused ? new UiColor(0, 96, 0, 200) : new UiColor(0, 0, 96, 200));
            canvas.PushClip(new UiRect(16, 16, 300, 70));
            canvas.Text(UiCanvas.DefaultFont, 18, "UI CHECK", 24, 24, new UiColor(255, 255, 255));
            canvas.Text(Pixel, 20, $"FOCUS {(focused ? "ON" : "OFF")} SELECT {_selects}", 24, 50, new UiColor(255, 255, 0));
            canvas.PopClip();
        }

        public void Input(IReadOnlySet<ModKey> actions)
        {
            if (actions.Contains(Select))
            {
                _selects++;
                mod.Log.Info($"Panel select {_selects}.");
            }
        }
    }

    /// <summary>A translucent square over the window corner: above the panel (provided first) and above Overlay passes.</summary>
    private sealed class Corner : IUiLayer
    {
        public UiSpace Space => UiSpace.Window;

        public bool IsVisible => true;

        public void Draw(UiCanvas canvas) => canvas.Fill(new UiRect(0, 0, 48, 48), new UiColor(255, 0, 255, 160));

        public void Input(IReadOnlySet<ModKey> actions)
        {
        }
    }

    /// <summary>A marker in game-screen space, scaled with the picture (under Overlay passes, over PostProcess ones).</summary>
    private sealed class Marker : IUiLayer
    {
        public UiSpace Space => UiSpace.GameScreen;

        public bool IsVisible => true;

        public void Draw(UiCanvas canvas)
        {
            canvas.Fill(new UiRect(8, 8, 16, 16), new UiColor(255, 255, 0, 255));
            canvas.Text(UiCanvas.DefaultFont, 9, "GS", 8, 26, new UiColor(255, 255, 255));
        }

        public void Input(IReadOnlySet<ModKey> actions)
        {
        }
    }
}
