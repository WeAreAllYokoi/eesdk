namespace EmeraldExpansion.Sdk;

/// <summary>
/// The game's own save on the host's request (<see cref="IGameSaveRequests"/>): what the start menu's SAVE writes, with
/// nothing on screen and without counting toward the player's "saved the game" stat. It waits for the field boundary
/// (<see cref="ExpansionGame.RunAtFieldBoundary"/>) at a place where the start menu offers SAVE. The game builds a menu
/// without it during link play, in the Union Room, the Safari Zone, the Battle Pike and the multi-partner room, and the
/// Battle Pyramid has its own Rest (src/start_menu.c, BuildStartMenuActions). Nor does it save where the menu would ask
/// whether to overwrite a different save file: after a new game, with another save already on disk, the menu asks that,
/// defaulting to No (SaveConfirmInputCallback, SaveFileExistsCallback), so that save waits until the player has saved in
/// the game, even on a build that skips the menu's save confirmations. With no save on disk, or a corrupt one, the menu
/// saves a new game without asking about another file, and so does this. Then it saves as the
/// menu does (<c>InitSave</c>, then <c>SaveDoSaveCallback</c>): <c>SaveMapView</c>, then the save itself, overwriting
/// the different save file once when <c>gDifferentSaveFile</c> says so, which it then clears. The menu saves with
/// <c>TrySavingData</c>, which is <c>HandleSavingData</c> followed by the save-failed screen on failure; this calls
/// <c>HandleSavingData</c> directly and reads the outcome from <c>gDamagedSaveSectors</c> (src/save.c).
/// </summary>
internal sealed class GameSaves : IGameSaveRequests
{
    // include/save.h:54-61
    private const uint SaveNormal = 0;
    private const uint SaveOverwriteDifferentFile = 4;

    // include/constants/battle_pyramid.h:65
    private const uint PyramidLocationNone = 0;

    // include/save.h:34-36
    private const uint SaveStatusEmpty = 0;
    private const uint SaveStatusCorrupt = 2;

    private readonly ExpansionGame _game;
    private readonly uint _differentSaveFile;
    private readonly uint _damagedSaveSectors;
    private readonly uint _saveFileStatus;

    // The request each game has waiting, and whether a try at the field boundary is queued for it
    private readonly PerMachine<Waiting> _waiting = new();

    private sealed class Waiting
    {
        internal Action<GameSaveOutcome>? Done;
        internal bool Queued;
    }

    /// <summary>
    /// The game's save on request, which fast travel asks before a trip to another server whose save could never come.
    /// </summary>
    internal static GameSaves? Instance { get; private set; }

    /// <exception cref="InvalidOperationException">The build lacks something the save needs (<see cref="Capabilities.GameSave"/>).</exception>
    /// <exception cref="NotSupportedException">The build has no API descriptor.</exception>
    public GameSaves(ExpansionGame game)
    {
        game.RequireCapability(Capabilities.GameSave);
        _game = game;
        _differentSaveFile = game.Symbols.Address("gDifferentSaveFile");
        _damagedSaveSectors = game.Symbols.Address("gDamagedSaveSectors");
        _saveFileStatus = game.Symbols.Address("gSaveFileStatus");
        game.Mod.Resetting += Drop;
        Instance = this;
    }

    /// <inheritdoc/>
    public void RequestSave(Action<GameSaveOutcome> done)
    {
        ArgumentNullException.ThrowIfNull(done);
        var waiting = _waiting.Current;
        var replaced = waiting.Done;
        waiting.Done = done;
        if (!waiting.Queued)
        {
            waiting.Queued = true;
            _game.RunAtFieldBoundary(TrySave);
        }

        replaced?.Invoke(GameSaveOutcome.Replaced);
    }

    // At an idle field boundary: saves where the start menu would offer it, else tries again at the next boundary
    private void TrySave(GuestContext context)
    {
        var waiting = _waiting.Current;
        if (waiting.Done is not { } done)
        {
            waiting.Queued = false;
            return;
        }

        if (!IsSaveOffered(context))
        {
            _game.RunAtFieldBoundary(TrySave);
            return;
        }

        (waiting.Done, waiting.Queued) = (null, false);
        _game.Functions.Call(context, "SaveMapView");
        bool differentFile = IsDifferentFile();
        _game.Functions.Call(context, "HandleSavingData", differentFile ? SaveOverwriteDifferentFile : SaveNormal);
        if (differentFile)
        {
            Guest.Memory.Write8(_differentSaveFile, 0);
        }

        done(Guest.Memory.Peek<uint>(_damagedSaveSectors) == 0 ? GameSaveOutcome.Saved : GameSaveOutcome.Failed);
    }

    // Whether a new game's first save would overwrite a different save on disk
    private bool IsDifferentFile() => Guest.Memory.Peek<byte>(_differentSaveFile) != 0;

    // Whether the start menu would ask whether to overwrite a different save file (SaveConfirmInputCallback): a new game,
    // with another save on disk
    private bool WouldAskToOverwrite()
    {
        uint status = Guest.Memory.Peek<ushort>(_saveFileStatus);
        return IsDifferentFile() && status != SaveStatusEmpty && status != SaveStatusCorrupt;
    }

    // Whether the start menu shows SAVE here (src/start_menu.c, BuildStartMenuActions builds the normal menu only then), and
    // wouldn't first ask whether to overwrite a different save file
    internal bool IsSaveOffered(GuestContext context) =>
        !WouldAskToOverwrite()
        && _game.Functions.Call(context, "IsOverworldLinkActive").Value == 0
        && _game.Functions.Call(context, "InUnionRoom").Value == 0
        && _game.Functions.Call(context, "GetSafariZoneFlag").Value == 0
        && (_game.Functions.Call(context, "InBattlePike").Value & 0xFF) == 0
        && (_game.Functions.Call(context, "CurrentBattlePyramidLocation").Value & 0xFF) == PyramidLocationNone
        && (_game.Functions.Call(context, "InMultiPartnerRoom").Value & 0xFF) == 0;

    // A reset drops the field boundary's work: the request waiting is told so
    private void Drop()
    {
        var waiting = _waiting.Current;
        var done = waiting.Done;
        (waiting.Done, waiting.Queued) = (null, false);
        done?.Invoke(GameSaveOutcome.Dropped);
    }
}
