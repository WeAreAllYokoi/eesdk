using System.Globalization;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.SdkExamples.FlagMilestones;

/// <summary>
/// Marks a milestone in your save with a flag of its own. At load it reserves one of the saved flags no part of the build
/// uses, so no other mod that reserves flags can take it. The first time you enter a map in a session it sets the flag, at the
/// next moment the field is idle, through the game's own <c>FlagSet</c>, and logs the change the game reports. When you
/// continue a save it logs whether the flag is already set, which shows that it was saved.
/// <para>
/// The flag is in the GBA save, where ADMG sets aside no space for mods: reserving it keeps other mods that reserve
/// off it, but a future build may give it a use. See the SDK's <c>FlagVarRules.FreeCaution</c>. A mod that only needs
/// data of its own can keep it in <c>Game.SaveData</c> instead, on a build whose game has a native save (elsewhere it
/// throws <c>NotSupportedException</c>): named blocks, private to the mod, that commit with the game's next save.
/// </para>
/// <para>
/// Every line starts with what happened, followed by <c>key=value</c> pairs. The SDK verification reads them from the mod log,
/// so keep that shape if you change a line.
/// </para>
/// </summary>
public sealed class FlagMilestonesMod : IMod
{
    /// <summary>The flag the mod reserves: one of the build's free saved flags.</summary>
    public const string FlagName = "FLAG_UNUSED_0x91F";

    private ExpansionGame? _game;
    private ExpansionGame Game => _game ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private ModLog? _log;
    private ModLog Log => _log ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private uint _flag;
    private bool _queued;

    public void Load(Mod mod)
    {
        _game = ExpansionSdk.Attach(mod);
        _log = mod.Log;

        // Reserving in Load means a second mod reserving the same flag fails its own load, naming this one
        _flag = Game.Flags.Reserve(FlagName);
        Log.Info(string.Create(CultureInfo.InvariantCulture, $"Reserved flag={FlagName} id=0x{_flag:X3} kind={Game.Flags.Kind(_flag)}"));

        Game.Events.ContinueGame += _ =>
        {
            bool alreadySet = Game.Flags.TryReadSaved(_flag, out bool value) && value;
            Log.Info($"ContinueGame flag={FlagName} alreadySet={alreadySet}");
        };
        Game.Events.MapEntered += OnMapEntered;
        Game.Events.FlagChanged += e =>
        {
            if (e.Id == _flag)
            {
                Log.Info(string.Create(CultureInfo.InvariantCulture,
                    $"FlagChanged flag={FlagName} id=0x{e.Id:X3} function={e.Function} old={e.OldValue} new={e.NewValue}"));
            }
        };
    }

    // Only the first map of the session; the flag is set where gameplay state may change, not inside the map load
    private void OnMapEntered(MapEnteredContext e)
    {
        if (_queued)
        {
            return;
        }

        _queued = true;
        Log.Info(string.Create(CultureInfo.InvariantCulture, $"MapEntered group={e.Map.Group} num={e.Map.Num} map={e.MapName ?? "unnamed"} queued=true"));
        Game.RunAtFieldBoundary(context =>
        {
            if (Game.Flags.Get(context, _flag))
            {
                Log.Info($"FieldBoundary flag={FlagName} alreadySet=True");
                return;
            }

            Game.Flags.Set(context, _flag);
            Log.Info($"FieldBoundary flag={FlagName} alreadySet=False nowSet={Game.Flags.Get(context, _flag)}");
        });
    }
}
