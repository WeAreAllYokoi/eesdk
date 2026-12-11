
namespace EmeraldExpansion.Sdk;

/// <summary>A spot's square size (enum SpotScale): 8, 16 or 32 pixels.</summary>
public enum SpotScale
{
    /// <summary>8-pixel spots (<c>SCALE_1</c>).</summary>
    Eight = 1,

    /// <summary>16-pixel spots (<c>SCALE_2</c>), the size of Spinda's.</summary>
    Sixteen = 2,

    /// <summary>32-pixel spots (<c>SCALE_4</c>).</summary>
    ThirtyTwo = 4
}

/// <summary>
/// One spot: its base position on the 64x64 front pic and its 1bpp shape, one row per pixel line (8, 16 or 32 rows for the scale),
/// bit j of a row being pixel column j from the left (the gbagfx <c>-plain</c> packing the game reads).
/// </summary>
public sealed record SpotShape(byte X, byte Y, IReadOnlyList<uint> Rows);

/// <summary>
/// A personality-dependent spot pattern (struct MonSpotTemplate, src/pokemon_spots.c): one to four spots, each moved by one
/// personality byte (low nibble across, high nibble down, the last spot taking the lowest byte), drawn on both frames (the second
/// shifted by the frame offsets) by adding <see cref="ColorAdjust"/> to the pixels whose palette index is FirstColor..LastColor.
/// Spinda's is four 16-pixel spots, colours 1-3, +4.
/// </summary>
public sealed record SpotPattern(SpotScale Scale, IReadOnlyList<SpotShape> Spots, sbyte Frame2OffsetX, sbyte Frame2OffsetY,
    byte FirstColor, byte LastColor, byte ColorAdjust);

/// <summary>
/// Spot patterns for mods: give any species (Spinda, another one, a form or an added species) its own pattern, or
/// none. Made while mods load; every front pic the game draws (battle, summary, Pokédex, storage) uses it. The colour band is the
/// species palette's business: pick indices whose adjusted colours exist in it.
/// </summary>
public sealed class GameSpotPatterns
{
    /// <summary>
    /// The native functions, fields and constants spot patterns use. They are checked the first time
    /// <see cref="ExpansionGame.SpotPatterns"/> is read, which throws if the build lacks any of them.
    /// </summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetSpeciesSpots(u32,ptr)->ptr", "ShouldDrawSpotsOnSpecies(u32)->u32"],
        fields: ["MonSpotTemplate.spots:ptr", "MonSpotTemplate.count:u8", "MonSpotTemplate.scale", "MonSpotTemplate.xOffsetFrame2", "MonSpotTemplate.yOffsetFrame2",
            "MonSpotTemplate.firstColor:u8", "MonSpotTemplate.lastColor:u8", "MonSpotTemplate.colorAdjust:u8", "MonSpot.x:u8", "MonSpot.y:u8", "MonSpot.image:ptr"],
        constants: ["SCALE_1", "SCALE_2", "SCALE_4"]);

    private readonly ExpansionGame _game;
    private bool _wrapped;

    // A pattern's native template stays for the session: a reset keeps the registrations (mods don't load again)
    internal GameSpotPatterns(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "spot patterns");
    }

    /// <summary>Gives the species this pattern (the mod highest in the player's list wins over another mod's).</summary>
    public void Register(uint species, SpotPattern pattern) => Provide(species, new Registration(Validate(pattern)));

    /// <summary>Draws no spots on the species (Spinda without its spots, for one).</summary>
    public void Remove(uint species) => Provide(species, new Registration(null));

    /// <summary>Whether the game draws spots on the species now.</summary>
    public bool HasSpots(GuestContext context, uint species) => _game.Functions.Call(context, "ShouldDrawSpotsOnSpecies", species).Value != 0;

    private void Provide(uint species, Registration registration)
    {
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Register spot patterns while mods load.");
        _game.Mod.Provide(Key(species), registration);
        if (_wrapped) return;
        _game.Functions.Wrap("ADMG_GetSpeciesSpots", (context, next) =>
        {
            if (SdkHost.Mod.Providers.TryGetKeyed<Registration>(Key(context.Argument(0)), out var chosen, out _)) context.Result = chosen.Address(this);
            else next();
        });
        _wrapped = true;
    }

    private static ModKey Key(uint species) => ModKey.Parse($"game:spot-pattern/{species}");

    private static SpotPattern Validate(SpotPattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(pattern.Spots);
        if (pattern.Scale is not (SpotScale.Eight or SpotScale.Sixteen or SpotScale.ThirtyTwo)) throw new ArgumentOutOfRangeException(nameof(pattern), "Scale is 8, 16 or 32 pixels.");
        if (pattern.Spots.Count is < 1 or > 4) throw new ArgumentException("A pattern has 1-4 spots (one personality byte each).", nameof(pattern));
        if (pattern.FirstColor > pattern.LastColor || pattern.LastColor > 15 || pattern.LastColor + pattern.ColorAdjust > 15)
            throw new ArgumentOutOfRangeException(nameof(pattern), "Colours are palette indices 0-15, FirstColor..LastColor, and LastColor + ColorAdjust stays within 15.");
        int size = 8 * (int)pattern.Scale;
        foreach (var spot in pattern.Spots)
        {
            ArgumentNullException.ThrowIfNull(spot?.Rows, nameof(pattern));
            if (spot.Rows.Count != size) throw new ArgumentException($"A {size}-pixel spot has {size} rows.", nameof(pattern));
            if (size < 32 && spot.Rows.Any(row => row >= 1u << size)) throw new ArgumentException($"A {size}-pixel row has {size} bits.", nameof(pattern));
        }
        return pattern with { Spots = [.. pattern.Spots.Select(s => s with { Rows = [.. s.Rows] })] };
    }

    // The template and its images in native memory, in the layout the game reads, placed at first use
    private sealed class Registration(SpotPattern? pattern)
    {
        private ref uint _address => ref _placed.Current.Address;

        // Guest memory placed while a game ran is at an address only that game's machine has, so each game keeps its own
        private readonly PerMachine<Placed> _placed = new();

        private sealed class Placed
        {
            internal uint Address;
        }

        public uint Address(GameSpotPatterns owner)
        {
            if (pattern is null || _address != 0) return _address;
            var game = owner._game;
            var template = game.Layout.Descriptor.Struct("MonSpotTemplate");
            var spot = game.Layout.Descriptor.Struct("MonSpot");
            int size = 8 * (int)pattern.Scale;
            uint spots = owner.Allocate(spot.Size * pattern.Spots.Count);
            for (int i = 0; i < pattern.Spots.Count; i++)
            {
                var shape = pattern.Spots[i];
                // Rows packed as GetSpotRow reads them: 4, 2 or 1 rows a word, the first row in the low bits
                int perWord = 32 / size;
                uint image = owner.Allocate(4 * (size / perWord));
                for (int row = 0; row < size; row++)
                {
                    uint word = image + (uint)(row / perWord * 4);
                    Guest.Memory.Write32(word, Guest.Memory.Read32(word) | (shape.Rows[row] << (row % perWord * size)));
                }
                uint at = spots + (uint)(i * spot.Size);
                Guest.Memory.Write8(at + (uint)spot["x"].Offset, shape.X);
                Guest.Memory.Write8(at + (uint)spot["y"].Offset, shape.Y);
                Guest.Memory.Write32(at + (uint)spot["image"].Offset, image);
            }
            uint address = owner.Allocate(template.Size);
            void Write(string field, uint value)
            {
                var member = template[field];
                uint target = address + (uint)member.Offset;
                switch (member.Size) { case 1: Guest.Memory.Write8(target, (byte)value); break; case 2: Guest.Memory.Write16(target, (ushort)value); break; default: Guest.Memory.Write32(target, value); break; }
            }
            Write("spots", spots);
            Write("count", (uint)pattern.Spots.Count);
            Write("scale", owner.Named(pattern.Scale switch { SpotScale.Eight => "SCALE_1", SpotScale.Sixteen => "SCALE_2", _ => "SCALE_4" }));
            Write("xOffsetFrame2", (byte)pattern.Frame2OffsetX);
            Write("yOffsetFrame2", (byte)pattern.Frame2OffsetY);
            Write("firstColor", pattern.FirstColor);
            Write("lastColor", pattern.LastColor);
            Write("colorAdjust", pattern.ColorAdjust);
            return _address = address;
        }
    }

    private uint Allocate(int size)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(size, $"mod:{_game.Mod.Manifest.Id}", 4);
        for (int i = 0; i < size; i++) Guest.Memory.Write8(address + (uint)i, 0);
        return address;
    }

    private uint Named(string name) => _game.Layout.Descriptor.TryGetNamedValue(name, out long value) && value >= 0 && value <= uint.MaxValue
        ? (uint)value : throw new NotSupportedException($"The target has no spot identity {name}.");
}

public sealed partial class ExpansionGame
{
    private GameSpotPatterns? _spotPatterns;
    /// <summary>Personality-dependent spot patterns (<see cref="GameSpotPatterns"/>).</summary>
    public GameSpotPatterns SpotPatterns => CreateOnce(ref _spotPatterns, () => new GameSpotPatterns(this));
}
