using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Controls the retained in-game clock. Rate selection uses normal mod ownership and priorities before game startup.
/// Explicit time changes run synchronously in a real guest context and require an active host-backed clock.
/// </summary>
public sealed class GameClock
{
    private const string RateGetter = "FakeRtc_GetSecondsRatio";
    private const string DispatchVersion = "ADMG_CLOCK_RATE_DISPATCH_VERSION";
    private static readonly ModKey RateKey = ModKey.Parse("game:clock/seconds-per-tick");
    private readonly ExpansionGame _game;
    private bool _installed;
    private sealed record Rate(uint Seconds);

    /// <summary>Seconds per native clock tick may range from one second through one game day.</summary>
    public const uint MaximumSecondsPerTick = 86400;

    /// <summary>Requires a target that retains actual rate dispatch, not just a replaceable but unused getter.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["FakeRtc_GetSecondsRatio()->u32", "FakeRtc_IsActive()->u32",
                    "FakeRtc_TryManuallySetTime(u32,u32,u32,u32)->u32", "FakeRtc_TryAdvanceTimeBy(u32,u32,u32,u32)->u32",
                    "FakeRtc_TryForwardTimeTo(u32,u32,u32)->u32"], constants: [DispatchVersion]);

    /// <summary>Requirements for reading the calendar; checked independently from rate selection.</summary>
    public static Requirements ReadRequirements { get; } = Requirements.Create(
        functions: ["FakeRtc_GetCurrentTime()->ptr"],
        fields: ["SiiRtcInfo.year:u8", "SiiRtcInfo.month:u8", "SiiRtcInfo.day:u8",
                 "SiiRtcInfo.hour:u8", "SiiRtcInfo.minute:u8", "SiiRtcInfo.second:u8"]);

    internal GameClock(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "in-game clock controls");
        if (!game.Layout.Descriptor.TryGetNamedValue(DispatchVersion, out long version) || version != 1)
            throw new NotSupportedException("This target has no verified version 1 native clock rate dispatch.");
    }

    /// <summary>Select game seconds per native tick while mods load. Selecting a rate does not enable the clock.</summary>
    public void ConfigureRate(uint secondsPerTick)
    {
        ValidateRate(secondsPerTick);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Configure clock rate while mods load, before game initialization.");
        _game.Mod.Provide(RateKey, new Rate(secondsPerTick));
        if (_installed) return;
        _game.Functions.Wrap(RateGetter, (context, next) =>
        {
            if (SdkHost.Mod.Providers.TryGetKeyed<Rate>(RateKey, out var selected, out _)) context.Result = selected.Seconds;
            else next();
        });
        _installed = true;
    }

    /// <summary>Effective native tick rate, with installed selection claims applied.</summary>
    public uint SecondsPerTick(GuestContext context)
    {
        uint rate = _game.Functions.Call(context, RateGetter).Value;
        ValidateRate(rate);
        return rate;
    }

    /// <summary>Whether both the fake-clock policy and host-backed native state are available.</summary>
    public bool IsActive(GuestContext context) => _game.Functions.Call(context, "FakeRtc_IsActive").Value != 0;

    /// <summary>Read the active game calendar without advancing it. The result has no computer time-zone conversion.</summary>
    public DateTime GetTime(GuestContext context)
    {
        _game.Validator.Require(ReadRequirements, "read the in-game calendar");
        RequireActive(context);
        uint address = _game.Functions.Call(context, "FakeRtc_GetCurrentTime").Value;
        if (address == 0) throw new InvalidOperationException("The native calendar state is unavailable.");
        var layout = _game.Layout.Struct("SiiRtcInfo");
        if (!Guest.Memory.TryGetSpan(address, layout.Size, out _))
            throw new InvalidDataException("The native calendar pointer does not name a complete readable record.");
        int Read(string name)
        {
            var field = layout[name];
            if (field.Kind != FieldKind.UInt || field.Size != 1 || field.IsBitField)
                throw new InvalidDataException($"Native calendar field {name} is not a measured unsigned byte.");
            return Guest.Memory.Read8(checked(address + (uint)field.Offset));
        }
        try { return new DateTime(2000 + Read("year"), Read("month"), Read("day"), Read("hour"), Read("minute"), Read("second")); }
        catch (ArgumentOutOfRangeException error) { throw new InvalidDataException("The native calendar contains an invalid date or time.", error); }
    }

    /// <summary>Set the calendar between January 1, 2000 and December 31, 2255, the native byte-sized year offset range.</summary>
    public void SetTime(GuestContext context, DateTime value)
    {
        if (value.Year < 2000 || value.Year > 2255) throw new ArgumentOutOfRangeException(nameof(value));
        RequireActive(context);
        uint days = checked((uint)(value.Date - new DateTime(2000, 1, 1)).Days);
        RequireCompleted(_game.Functions.Call(context, "FakeRtc_TryManuallySetTime", days, (uint)value.Hour, (uint)value.Minute, (uint)value.Second).Value);
    }

    /// <summary>Advance by up to one game day without changing the bound pause flag. Reject a result beyond 2255 without mutation.</summary>
    public void AdvanceSeconds(GuestContext context, uint seconds)
    {
        if (seconds > MaximumSecondsPerTick) throw new ArgumentOutOfRangeException(nameof(seconds));
        RequireActive(context);
        RequireCompleted(_game.Functions.Call(context, "FakeRtc_TryAdvanceTimeBy", 0, 0, 0, seconds).Value);
    }

    /// <summary>Advance to the next matching time, or remain at the same time if it already matches; preserve pause.</summary>
    public void ForwardTo(GuestContext context, uint hour, uint minute, uint second)
    {
        if (hour >= 24) throw new ArgumentOutOfRangeException(nameof(hour));
        if (minute >= 60) throw new ArgumentOutOfRangeException(nameof(minute));
        if (second >= 60) throw new ArgumentOutOfRangeException(nameof(second));
        RequireActive(context);
        RequireCompleted(_game.Functions.Call(context, "FakeRtc_TryForwardTimeTo", hour, minute, second).Value);
    }

    /// <summary>Conflicting rate claims reported by the existing platform ownership rules.</summary>
    public static IReadOnlyList<ModKeyConflict> Conflicts => SdkHost.Mod.Providers.KeyedConflicts<Rate>();

    private static void RequireCompleted(uint result)
    {
        if (result != 1) throw new InvalidOperationException("The native clock rejected the change: calendar state must be valid and the resulting time must remain within 2000–2255. Time was not changed.");
    }

    private void RequireActive(GuestContext context)
    {
        if (!IsActive(context)) throw new InvalidOperationException("The in-game clock policy and native state provider must be active before changing time.");
    }

    private static void ValidateRate(uint rate)
    {
        if (rate is 0 or > MaximumSecondsPerTick) throw new ArgumentOutOfRangeException(nameof(rate), rate, "Clock rate must be between 1 and 86400 game seconds per native tick.");
    }
}

public sealed partial class ExpansionGame
{
    private GameClock? _clock;
    /// <summary>Native in-game clock rate and synchronous calendar controls, when supported by this target.</summary>
    public GameClock Clock => CreateOnce(ref _clock, () => new GameClock(this));
}
