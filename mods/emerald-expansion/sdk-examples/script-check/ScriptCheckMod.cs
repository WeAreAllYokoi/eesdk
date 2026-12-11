using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.SdkExamples.ScriptCheck;

/// <summary>
/// Verification: <c>script-check:greeting</c>, run once at the field boundary when the player first enters Route 101. It
/// loads a word into the script context, calls two script functions (the first sets the result, the comparison and the context's
/// data, and makes the script wait a frame; the second checks what the first left), branches on what they set, shows a message,
/// calls <c>script-check-lib:shared</c> by key and sets <c>FLAG_TEMP_1</c> and <c>VAR_TEMP_1</c>. <c>script-check:orphan</c>
/// calls a script no mod defines: it is not placed, and asking for it is refused with the reason.
/// </summary>
public sealed class ScriptCheckMod : IMod
{
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private ExpansionGame? _game;
    private ExpansionGame Game => _game ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private bool _ran;
    private uint _firstFrame;

    public void Load(Mod mod)
    {
        _log = mod.Log;
        _game = ExpansionSdk.Attach(mod);
        var scripts = Game.Scripts;

        var first = scripts.Native("first", call =>
        {
            _firstFrame = Frame;
            call.SetData(1, call.Data(0) + 1);
            // aislop-ignore-next-line ai-slop/csharp-sync-over-async -- ScriptCall.Result is the script's VAR_RESULT, not a Task
            call.Result = 7;
            call.SetCondition(true);
            call.WaitForNextFrame();
            Log.Info($"First script={call.Script} data0=0x{call.Data(0):X8} frame={_firstFrame}");
        });
        var second = scripts.Native("second", call =>
            // aislop-ignore-next-line ai-slop/csharp-sync-over-async -- ScriptCall.Result is the script's VAR_RESULT, not a Task
            Log.Info($"Second script={call.Script} data1=0x{call.Data(1):X8} result={call.Result} frame={Frame} after={Frame > _firstFrame}"));

        scripts.Define("greeting", s => s
            .LockAll()
            .LoadWord(0, 0x1234ABCD)
            .CallNative(first)
            .CallNative(second)
            .GotoIf(Comparison.Equal, s.Label("condition-set"))
            .SetVar("VAR_TEMP_3", 99)
            .Mark(s.Label("condition-set"))
            .CompareVar("VAR_RESULT", 7)
            .GotoIf(Comparison.NotEqual, s.Label("end"))
            .MsgBox("Hello, {PLAYER}! This is\\nscript-check's script.", MessageBox.Default)
            .Call("script-check-lib:shared")
            .SetFlag("FLAG_TEMP_1")
            .SetVar("VAR_TEMP_1", 1)
            .Mark(s.Label("end"))
            .ReleaseAll()
            .End());
        scripts.Define("orphan", s => s.Call("script-check-absent:missing").End());

        Game.Events.MapEntered += e =>
        {
            if (_ran || e.MapName != "MAP_ROUTE101")
            {
                return;
            }

            _ran = true;
            Log.Info($"Composed greeting=0x{scripts.AddressOf("greeting"):X8} shared=0x{scripts.AddressOf("script-check-lib:shared"):X8}");
            try
            {
                scripts.RunAtFieldBoundary("orphan");
                Log.Error("Orphan ran, though it refers to a script no mod defines.");
            }
            catch (InvalidOperationException error)
            {
                Log.Info($"Orphan refused: {error.Message}");
            }

            scripts.RunAtFieldBoundary("greeting");
        };
    }

    // gMain.vblankCounter1: the game's frame count
    private uint Frame => Guest.Memory.Peek<uint>(Game.Layout.Access("Main", "vblankCounter1").AddressIn(Game.Symbols.Address("gMain")));
}
