using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>
/// Your mod's event scripts: scripts you define with the <see cref="ScriptBuilder"/>, keyed <c>mod-id:name</c> and placed in
/// native memory as the game starts, C# functions they call with <c>callnative</c>, and running a script from C#. Other mods'
/// scripts can call yours by key and yours can call theirs. A script that cannot be linked as the game starts (it refers to a script
/// no loaded mod defines, or names a game function, item, map or trainer the running game does not have) is not placed, nor is any
/// script that refers to it; each is reported, the other scripts are placed, and <see cref="AddressOf"/> and <see cref="Run"/> say why
/// (declare the mod you call into as a dependency).
/// </summary>
/// <example>
/// <code>
/// var scripts = game.Scripts;
/// var count = scripts.Native("count", call => call.Result = call.GetVar("VAR_TEMP_1") + 1);
/// scripts.Define("hello", s => s
///     .Lock()
///     .CallNative(count)
///     .MsgBox("Hello!", MessageBox.Default)
///     .Call("other-mod:shared")
///     .Release()
///     .End());
/// game.Events.MapEntered += _ => scripts.RunAtFieldBoundary("hello");
/// </code>
/// </example>
public sealed class GameScripts
{
    private readonly ExpansionGame _game;
    private readonly ScriptRegistry _registry;

    internal GameScripts(ExpansionGame game, ScriptRegistry registry)
    {
        _game = game;
        _registry = registry;
    }

    /// <summary>The build's script facts: opcodes, ids, text.</summary>
    public ScriptEncoding Encoding => _registry.Encoding;

    /// <summary>A builder for one script of your mod (a key without <c>mod-id:</c> names one of your scripts).</summary>
    public ScriptBuilder Builder() => new(_registry.Encoding, _game.Mod.Manifest.Id);

    /// <summary>
    /// Defines a script of your mod, <c>your-mod-id:name</c>, built now so a mistake fails your load. It is placed as the game
    /// starts; define it while your mod loads.
    /// </summary>
    /// <returns>Its key.</returns>
    /// <exception cref="ArgumentException">The script is empty (<paramref name="build"/> added no command).</exception>
    /// <exception cref="InvalidOperationException">The game has started, or your mod defines this name already.</exception>
    /// <exception cref="FormatException">The name is not a valid key part (letters, digits, '-', '_', '.').</exception>
    public ContentKey Define(string name, Action<ScriptBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var key = new ContentKey(_game.Mod.Manifest.Id, name);
        key.Validate();
        var builder = Builder();
        build(builder);
        _registry.Define(key, builder.Build());
        return key;
    }

    /// <summary>
    /// A C# function scripts call with <c>callnative</c>. It runs inside the script command, on the game thread; read and change
    /// the script's state through the <see cref="ScriptCall"/>. If it throws, the game stops and your mod is named with the script
    /// that called it: the script would otherwise go on as if the call had done its work.
    /// <para>
    /// The game analyses some scripts for their effects without running them (<c>RunScriptImmediatelyUntilEffect</c>); such an
    /// analysis stops at a <c>callnative</c> of a mod function without calling it.
    /// </para>
    /// </summary>
    public ScriptNative Native(string name, Action<ScriptCall> body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(body);
        var layout = _registry.ContextLayout;
        string owner = _game.Mod.Manifest.Id;
        uint address = _game.Mod.RegisterNativeFunction($"script:{name}", "void(ptr)", call =>
        {
            uint context = call[0];
            string? script = _registry.ScriptAt(layout.ScriptPointer.ReadUInt(context))?.ToString();
            try
            {
                body(new ScriptCall(_game, layout, call.Context, context, script));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                throw new InvalidOperationException(
                    $"{owner}'s script function {name}{(script is null ? "" : $", called from script {script},")} failed, so the script cannot go on: {e.Message}", e);
            }

            return 0;
        });
        return new ScriptNative(owner, name, address);
    }

    /// <summary>The address of a placed script (<c>name</c> of your mod or <c>mod-id:name</c>).</summary>
    /// <exception cref="InvalidOperationException">The game has not started, or the script was not placed (the message says why).</exception>
    /// <exception cref="KeyNotFoundException">No loaded mod defines it.</exception>
    public uint AddressOf(string script) => _registry.AddressOf(KeyOf(script));

    /// <summary>
    /// Starts a script as the game's own scripts start (<c>ScriptContext_SetupScript</c>): it runs from the next script step, in
    /// the frame's normal order. Call it from <see cref="ExpansionGame.RunAtFieldBoundary"/> work, where the field is idle and no
    /// script runs; <see cref="RunAtFieldBoundary"/> does that for you.
    /// </summary>
    /// <exception cref="InvalidOperationException">A script is running or the field is not idle, or the script was not placed.</exception>
    /// <exception cref="KeyNotFoundException">No loaded mod defines it.</exception>
    public void Run(GuestContext context, string script)
    {
        ArgumentNullException.ThrowIfNull(context);
        uint address = AddressOf(script);
        if (!_game.IsFieldIdle(context))
        {
            throw new InvalidOperationException($"Script {KeyOf(script)} cannot start now: the field is not idle or another script runs. Start it with RunAtFieldBoundary.");
        }

        _game.Functions.Call(context, "ScriptContext_SetupScript", address);
    }

    /// <summary>
    /// Starts a script at the next gameplay-safe moment in the overworld (<see cref="ExpansionGame.RunAtFieldBoundary"/>). The key is
    /// checked now when the game has started, and again when it runs.
    /// </summary>
    public void RunAtFieldBoundary(string script)
    {
        var key = KeyOf(script);
        if (_registry.Composition is not null)
        {
            _registry.AddressOf(key);
        }

        _game.RunAtFieldBoundary(context => Run(context, key.ToString()));
    }

    private ContentKey KeyOf(string script)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(script);
        if (script.Contains(':', StringComparison.Ordinal))
        {
            return ContentKey.Parse(script);
        }

        var key = new ContentKey(_game.Mod.Manifest.Id, script);
        key.Validate();
        return key;
    }
}
