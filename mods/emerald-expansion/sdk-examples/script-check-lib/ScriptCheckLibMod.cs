using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.SdkExamples.ScriptCheckLib;

/// <summary>
/// Verification: a script another mod's script calls by key, <c>script-check-lib:shared</c>. It calls a script function of
/// its own that sets <c>VAR_TEMP_2</c> to 42, shows a message and returns to its caller.
/// </summary>
public sealed class ScriptCheckLibMod : IMod
{
    public void Load(Mod mod)
    {
        var scripts = ExpansionSdk.Attach(mod).Scripts;
        var stamp = scripts.Native("stamp", call =>
        {
            call.SetVar("VAR_TEMP_2", 42);
            mod.Log.Info($"Lib script={call.Script} temp2={call.GetVar("VAR_TEMP_2")}");
        });

        scripts.Define("shared", s => s
            .CallNative(stamp)
            .MsgBox("This text is from\\nscript-check-lib.", MessageBox.Default)
            .Return());
    }
}
