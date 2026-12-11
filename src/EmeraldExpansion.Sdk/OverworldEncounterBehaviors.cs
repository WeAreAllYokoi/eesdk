
namespace EmeraldExpansion.Sdk;

/// <summary>An overworld encounter's walking speed (enum SpeedOWE): OWE_SPEED_FASTER is noted visually buggy upstream.</summary>
public enum OverworldEncounterSpeed
{
    /// <summary>Normal walking steps (<c>OWE_SPEED_NORMAL</c>).</summary>
    Normal,

    /// <summary>Slow walking steps (<c>OWE_SPEED_SLOW</c>).</summary>
    Slow,

    /// <summary>Fast walking steps (<c>OWE_SPEED_FAST</c>).</summary>
    Fast,

    /// <summary>Faster walking steps (<c>OWE_SPEED_FASTER</c>), which upstream notes can look glitchy.</summary>
    Faster
}

/// <summary>When a reacting encounter goes back to idling (enum ReturnToIdleOWE).</summary>
public enum OverworldEncounterReturn
{
    /// <summary>It never goes back to idling once it has noticed the player (<c>NEVER_RETURN</c>).</summary>
    Never,

    /// <summary>
    /// It goes back once the player is outside its active distance (<c>PLAYER_OUTSIDE_ACTIVE_RANGE</c>). The game also
    /// uses this rule for any value it doesn't recognise.
    /// </summary>
    PlayerOutsideActiveRange,

    /// <summary>It goes back once it can no longer see the player (<c>PLAYER_CANT_BE_SEEN</c>).</summary>
    PlayerCantBeSeen
}

/// <summary>
/// One overworld-encounter behaviour (struct BehaviorOWE, src/data/pokemon/wild_encounter_ow_behavior.h): the movement type it
/// spawns with (one of the MOVEMENT_TYPE_*_OWE), how far ahead (ViewDistance tiles) and how wide (ViewWidth tiles, odd widths centre on
/// it) it sees, the range within which a running or cycling player is always noticed and outside which it stops reacting
/// (ActiveDistance), its idle and active speeds and its return rule. The three distances are 4-bit fields: 1-15.
/// </summary>
public sealed record OverworldEncounterBehavior(string MovementType, int ViewDistance, int ViewWidth, int ActiveDistance,
    OverworldEncounterSpeed IdleSpeed, OverworldEncounterSpeed ActiveSpeed, OverworldEncounterReturn ReturnToIdle);

/// <summary>The three movement limits (dynamic WE_OWE_* settings) as typed switches.</summary>
public enum OverworldEncounterRestriction
{
    /// <summary>
    /// Keeps encounters on tiles with the same encounter metatile behaviour as the one they stand on, if any
    /// (<c>WE_OWE_RESTRICT_METATILE</c>, on by default).
    /// </summary>
    RestrictMetatile,

    /// <summary>Keeps encounters within their current map's bounds (<c>WE_OWE_RESTRICT_MAP</c>, on by default).</summary>
    RestrictMap,

    /// <summary>
    /// Lets encounters that react to the player ignore every movement restriction while they can see the player
    /// (<c>WE_OWE_UNRESTRICT_SIGHT</c>, off by default).
    /// </summary>
    UnrestrictSight
}

public sealed partial class GameOverworldEncounters
{
    private static readonly string[] MovementTypes = ["MOVEMENT_TYPE_WANDER_AROUND_OWE", "MOVEMENT_TYPE_CHASE_PLAYER_OWE", "MOVEMENT_TYPE_FLEE_PLAYER_OWE",
        "MOVEMENT_TYPE_WATCH_PLAYER_OWE", "MOVEMENT_TYPE_APPROACH_PLAYER_OWE", "MOVEMENT_TYPE_DESPAWN_OWE"];
    /// <summary>The behaviour provider and the row it returns.</summary>
    public static Requirements BehaviorRequirements { get; } = Requirements.Create(
        functions: ["ADMG_GetOWEBehaviorForSpecies(u32,u32)->ptr"],
        fields: ["BehaviorOWE.movementType", "BehaviorOWE.viewDistance", "BehaviorOWE.viewWidth", "BehaviorOWE.activeDistance", "BehaviorOWE.idleSpeed",
            "BehaviorOWE.activeSpeed", "BehaviorOWE.returnToIdle"],
        constants: ["OWE_SPECIES_BEHAVIOR_COUNT", "OWE_SPEED_NORMAL", "OWE_SPEED_SLOW", "OWE_SPEED_FAST", "OWE_SPEED_FASTER",
            "NEVER_RETURN", "PLAYER_OUTSIDE_ACTIVE_RANGE", "PLAYER_CANT_BE_SEEN"]);

    private bool _behaviorsWrapped;

    /// <summary>
    /// Gives one species its own behaviour (sight, reach, speeds, return rule, spawn movement), whatever behaviour row its species data
    /// names. Made while mods load; the game reads it on every sight, range and step decision.
    /// </summary>
    public void SetSpeciesBehavior(uint species, OverworldEncounterBehavior behavior) =>
        Provide(ModKey.Parse($"game:owe-behavior/species-{species}"), behavior);

    /// <summary>Replaces the values of one of the game's behaviour rows (0 to OWE_SPECIES_BEHAVIOR_COUNT - 1) for every species using it.</summary>
    public void SetBehaviorRow(uint row, OverworldEncounterBehavior behavior)
    {
        if (row >= Named("OWE_SPECIES_BEHAVIOR_COUNT")) throw new ArgumentOutOfRangeException(nameof(row));
        Provide(ModKey.Parse($"game:owe-behavior/row-{row}"), behavior);
    }

    /// <summary>The behaviour the game uses for this species now (its own row, or what a mod gave it).</summary>
    public OverworldEncounterBehavior BehaviorOf(GuestContext context, uint species, uint row)
    {
        _game.Validator.Require(BehaviorRequirements, "overworld encounter behaviours");
        uint at = _game.Functions.Call(context, "ADMG_GetOWEBehaviorForSpecies", species, row).Value;
        var layout = _game.Layout.Descriptor.Struct("BehaviorOWE");
        uint Read(string field) => layout.Access(field).ReadUInt(at);
        uint movement = Read("movementType");
        string type = MovementTypes.FirstOrDefault(name => Named(name) == movement) ?? movement.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new(type, (int)Read("viewDistance"), (int)Read("viewWidth"), (int)Read("activeDistance"),
            Speed(Read("idleSpeed")), Speed(Read("activeSpeed")), Return(Read("returnToIdle")));
    }

    /// <summary>Selects one of the three movement limits while mods load (the WE_OWE_* setting of the same meaning).</summary>
    public void Configure(OverworldEncounterRestriction restriction, bool enabled)
    {
        string option = restriction switch
        {
            OverworldEncounterRestriction.RestrictMetatile => "WE_OWE_RESTRICT_METATILE",
            OverworldEncounterRestriction.RestrictMap => "WE_OWE_RESTRICT_MAP",
            OverworldEncounterRestriction.UnrestrictSight => "WE_OWE_UNRESTRICT_SIGHT",
            _ => throw new ArgumentOutOfRangeException(nameof(restriction)),
        };
        _game.Config.ConfigureNamed(option, enabled ? "TRUE" : "FALSE");
    }

    private void Provide(ModKey key, OverworldEncounterBehavior behavior)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Set overworld encounter behaviours while mods load.");
        _game.Validator.Require(BehaviorRequirements, "overworld encounter behaviours");
        var row = new BehaviorRow(Encode(behavior));
        _game.Mod.Provide(key, row);
        if (_behaviorsWrapped) return;
        _game.Functions.Wrap("ADMG_GetOWEBehaviorForSpecies", (context, next) =>
        {
            if (SdkHost.Mod.Providers.TryGetKeyed<BehaviorRow>(ModKey.Parse($"game:owe-behavior/species-{context.Argument(0)}"), out var species, out _))
                context.Result = species.Address(this);
            else if (SdkHost.Mod.Providers.TryGetKeyed<BehaviorRow>(ModKey.Parse($"game:owe-behavior/row-{context.Argument(1)}"), out var shared, out _))
                context.Result = shared.Address(this);
            else next();
        });
        _behaviorsWrapped = true;
    }

    private byte[] Encode(OverworldEncounterBehavior behavior)
    {
        if (!MovementTypes.Contains(behavior.MovementType, StringComparer.Ordinal))
            throw new ArgumentException($"The movement type is one of {string.Join(", ", MovementTypes)}.", nameof(behavior));
        foreach (int distance in new[] { behavior.ViewDistance, behavior.ViewWidth, behavior.ActiveDistance })
            if (distance is < 1 or > 15) throw new ArgumentOutOfRangeException(nameof(behavior), "Distances and widths are 1-15 tiles.");
        var layout = _game.Layout.Descriptor.Struct("BehaviorOWE");
        var bytes = new byte[layout.Size];
        RecordWords.Set(layout, bytes, "movementType", Named(behavior.MovementType));
        RecordWords.Set(layout, bytes, "viewDistance", (uint)behavior.ViewDistance);
        RecordWords.Set(layout, bytes, "viewWidth", (uint)behavior.ViewWidth);
        RecordWords.Set(layout, bytes, "activeDistance", (uint)behavior.ActiveDistance);
        RecordWords.Set(layout, bytes, "idleSpeed", Named(SpeedName(behavior.IdleSpeed)));
        RecordWords.Set(layout, bytes, "activeSpeed", Named(SpeedName(behavior.ActiveSpeed)));
        RecordWords.Set(layout, bytes, "returnToIdle", Named(behavior.ReturnToIdle switch
        {
            OverworldEncounterReturn.Never => "NEVER_RETURN",
            OverworldEncounterReturn.PlayerOutsideActiveRange => "PLAYER_OUTSIDE_ACTIVE_RANGE",
            OverworldEncounterReturn.PlayerCantBeSeen => "PLAYER_CANT_BE_SEEN",
            _ => throw new ArgumentOutOfRangeException(nameof(behavior)),
        }));
        return bytes;
    }

    private static string SpeedName(OverworldEncounterSpeed speed) => speed switch
    {
        OverworldEncounterSpeed.Normal => "OWE_SPEED_NORMAL",
        OverworldEncounterSpeed.Slow => "OWE_SPEED_SLOW",
        OverworldEncounterSpeed.Fast => "OWE_SPEED_FAST",
        OverworldEncounterSpeed.Faster => "OWE_SPEED_FASTER",
        _ => throw new ArgumentOutOfRangeException(nameof(speed)),
    };

    private OverworldEncounterSpeed Speed(uint value) =>
        Enum.GetValues<OverworldEncounterSpeed>().First(speed => Named(SpeedName(speed)) == value);

    private OverworldEncounterReturn Return(uint value) =>
        value == Named("NEVER_RETURN") ? OverworldEncounterReturn.Never
        : value == Named("PLAYER_OUTSIDE_ACTIVE_RANGE") ? OverworldEncounterReturn.PlayerOutsideActiveRange
        : value == Named("PLAYER_CANT_BE_SEEN") ? OverworldEncounterReturn.PlayerCantBeSeen
        : throw new InvalidOperationException($"The overworld encounter row has return rule {value}, which the build doesn't name.");

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no overworld encounter identity {name}.");

    private sealed class BehaviorRow(byte[] bytes)
    {
        // Placed once for each game, for its session: a reset keeps the declarations and this row (mods don't load again)
        private ref uint _address => ref _placed.Current.Address;

        // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
        private readonly PerMachine<Placed> _placed = new();

        private sealed class Placed
        {
            internal uint Address;
        }

        public uint Address(GameOverworldEncounters owner)
        {
            if (_address != 0) return _address;
            uint address = Guest.Machine.NativeMemory.Allocate(bytes.Length, $"mod:{owner._game.Mod.Manifest.Id}", 4);
            for (int i = 0; i < bytes.Length; i++) Guest.Memory.Write8(address + (uint)i, bytes[i]);
            return _address = address;
        }
    }
}
