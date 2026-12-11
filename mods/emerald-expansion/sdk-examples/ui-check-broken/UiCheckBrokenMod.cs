using ADMG101.ModApi.UI;
using ADMG101.ModApi.Input;

namespace EmeraldExpansion.SdkExamples.UiCheckBroken;

/// <summary>
/// Fault injection: exclusive focus at load, and a layer that fills the window red and then throws. This mod asks to load
/// above ui-check (<c>load_above</c>), so its layer would be on top of ui-check's.
/// </summary>
public sealed class UiCheckBrokenMod : IMod
{
    public void Load(Mod mod)
    {
        mod.Input.Declare(mod, new InputAction(ModKey.Parse("ui-check-broken:confirm"), "Confirm", [new InputControl("key:Return")]));
        mod.Provide<IUiLayer>(new Broken());
        mod.Input.RequestFocus(mod, exclusive: true);
    }

    private sealed class Broken : IUiLayer
    {
        public UiSpace Space => UiSpace.Window;

        public bool IsVisible => true;

        public void Draw(UiCanvas canvas)
        {
            canvas.Fill(new UiRect(0, 0, canvas.Width, canvas.Height), new UiColor(255, 0, 0));
            throw new InvalidOperationException("ui-check-broken fails on purpose while drawing.");
        }

        public void Input(IReadOnlySet<ModKey> actions)
        {
        }
    }
}
