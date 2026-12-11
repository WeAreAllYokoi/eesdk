using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Map music at night. The game already plays a map header's <c>nightMusic</c> at <c>TIME_NIGHT</c> (<c>GetLocationMusic</c>, which
/// both <c>GetCurrLocationDefaultMusic</c> and <c>GetWarpDestinationMusic</c> ask); map headers are not content a mod declares, so
/// this sets night songs for maps from C# instead.
/// </summary>
public sealed class NightMusic
{
    private readonly ExpansionGame _game;
    private readonly Dictionary<MapId, int> _songs = [];
    private readonly MapField _warpMap;
    private readonly Func<GuestContext, bool> _isNight;

    private NightMusic(ExpansionGame game, Func<GuestContext, bool>? isNight)
    {
        _game = game;
        _warpMap = new MapField(game.Layout, "WarpData");
        _isNight = isNight ?? IsGameNight;
        game.Functions.Wrap("GetLocationMusic", OnGetLocationMusic);
    }

    /// <summary>
    /// Starts choosing night songs: wraps <c>GetLocationMusic(warp)</c>, so a map given a song with <see cref="Set"/> plays it while
    /// <paramref name="isNight"/> says it is night (by default, while the game's <c>GetTimeOfDay</c> is <c>TIME_NIGHT</c>).
    /// </summary>
    public static NightMusic Use(ExpansionGame game, Func<GuestContext, bool>? isNight = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        return new NightMusic(game, isNight);
    }

    /// <summary>The song (<c>MUS_</c> id) <paramref name="map"/> plays at night; 0 (<c>MUS_NONE</c>) goes back to the map's own.</summary>
    public NightMusic Set(MapId map, int song)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(song);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(song, ushort.MaxValue);
        lock (_songs)
        {
            if (song == 0)
            {
                _songs.Remove(map);
            }
            else
            {
                _songs[map] = song;
            }
        }

        return this;
    }

    // TIME_NIGHT in enum TimeOfDay (include/constants/rtc.h): TIME_MORNING, TIME_DAY, TIME_EVENING, TIME_NIGHT
    private const uint TimeNight = 3;

    private bool IsGameNight(GuestContext ctx) => _game.Functions.Call(ctx, "GetTimeOfDay").AsUInt32() == TimeNight;

    private void OnGetLocationMusic(GuestContext ctx, Action next)
    {
        var map = _warpMap.Read(ctx.Argument(0));
        int song;
        lock (_songs)
        {
            if (!_songs.TryGetValue(map, out song))
            {
                song = 0;
            }
        }

        if (song != 0 && _isNight(ctx))
        {
            ctx.Result = (uint)song;
            return;
        }

        next();
    }
}
