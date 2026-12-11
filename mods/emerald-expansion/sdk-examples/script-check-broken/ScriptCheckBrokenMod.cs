using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.SdkExamples.ScriptCheckBroken;

/// <summary>
/// Verification of a failing script function: <c>script-check-broken:boom</c>, run when the player first enters Route 101,
/// sets <c>VAR_TEMP_4</c> to 1 and calls <c>explode</c>, which sets it to 5 through the game's <c>VarSet</c> and throws. The
/// game must stop naming this mod and the script, rather than go on to the script's next command (which would set it to 2) from
/// a half-done call.
/// </summary>
public sealed class ScriptCheckBrokenMod : IMod
{
    private bool _ran;

    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        var scripts = game.Scripts;
        var explode = scripts.Native("explode", call =>
        {
            call.SetVar("VAR_TEMP_4", 5);
            throw new InvalidOperationException("script-check-broken fails on purpose after changing VAR_TEMP_4");
        });

        scripts.Define("boom", s => s
            .LockAll()
            .SetVar("VAR_TEMP_4", 1)
            .CallNative(explode)
            .SetVar("VAR_TEMP_4", 2)
            .ReleaseAll()
            .End());

        game.Events.MapEntered += e =>
        {
            if (!_ran && e.MapName == "MAP_ROUTE101")
            {
                _ran = true;
                mod.Log.Info("Boom queued");
                scripts.RunAtFieldBoundary("boom");
            }
        };
    }
}
