using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// When a trainer slides in to speak during a battle (<c>enum TrainerSlideType</c>, include/constants/trainer_slide.h). "Attacker"
/// kinds speak for the trainer whose Pokémon did it, "defender"/"self" kinds for the trainer whose Pokémon it happened to,
/// "opponent" kinds for the foe of the Pokémon that did it.
/// </summary>
public enum TrainerSlideKind
{
    /// <summary><c>TRAINER_SLIDE_BEFORE_FIRST_TURN</c>: the battle's opening message.</summary>
    BeforeFirstTurn,
    /// <summary><c>TRAINER_SLIDE_DEFENDER_TAKES_FIRST_CRITICAL_HIT</c>.</summary>
    DefenderTakesFirstCriticalHit,
    /// <summary><c>TRAINER_SLIDE_ATTACKER_LANDS_FIRST_CRITICAL_HIT</c>.</summary>
    AttackerLandsFirstCriticalHit,
    /// <summary><c>TRAINER_SLIDE_DEFENDER_TAKES_FIRST_SUPER_EFFECTIVE_HIT</c>.</summary>
    DefenderTakesFirstSuperEffectiveHit,
    /// <summary><c>TRAINER_SLIDE_DEFENDER_TAKES_FIRST_STAB_MOVE</c>.</summary>
    DefenderTakesFirstStabMove,
    /// <summary><c>TRAINER_SLIDE_DEFENDER_LOSES_FIRST_MON</c>.</summary>
    DefenderLosesFirstMon,
    /// <summary><c>TRAINER_SLIDE_DEFENDER_TAKES_FIRST_INEFFECTIVE</c>.</summary>
    DefenderTakesFirstIneffective,
    /// <summary><c>TRAINER_SLIDE_SELF_LAST_SWITCHIN</c>.</summary>
    SelfLastSwitchIn,
    /// <summary><c>TRAINER_SLIDE_SELF_LAST_HALF_HP</c>.</summary>
    SelfLastHalfHp,
    /// <summary><c>TRAINER_SLIDE_SELF_LAST_LOW_HP</c>.</summary>
    SelfLastLowHp,
    /// <summary><c>TRAINER_SLIDE_SELF_MEGA_EVOLUTION</c>: before the trainer's Pokémon Mega Evolves (or Ultra Bursts).</summary>
    SelfMegaEvolution,
    /// <summary><c>TRAINER_SLIDE_SELF_Z_MOVE</c>.</summary>
    SelfZMove,
    /// <summary><c>TRAINER_SLIDE_SELF_DYNAMAX</c>.</summary>
    SelfDynamax,
    /// <summary><c>TRAINER_SLIDE_SELF_TERA</c>.</summary>
    SelfTera,
    /// <summary><c>TRAINER_SLIDE_ATTACKER_LANDS_FIRST_SUPER_EFFECTIVE_HIT</c>.</summary>
    AttackerLandsFirstSuperEffectiveHit,
    /// <summary><c>TRAINER_SLIDE_ATTACKER_LANDS_FIRST_STAB_MOVE</c>.</summary>
    AttackerLandsFirstStabMove,
    /// <summary><c>TRAINER_SLIDE_ATTACKER_FAINTS_FIRST_MON</c>.</summary>
    AttackerFaintsFirstMon,
    /// <summary><c>TRAINER_SLIDE_ATTACKER_LANDS_FIRST_INEFFECTIVE</c>.</summary>
    AttackerLandsFirstIneffective,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_LAST_SWITCHIN</c>.</summary>
    OpponentLastSwitchIn,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_LAST_HALF_HP</c>.</summary>
    OpponentLastHalfHp,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_LAST_LOW_HP</c>.</summary>
    OpponentLastLowHp,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_MEGA_EVOLUTION</c>: before the foe's Pokémon Mega Evolves.</summary>
    OpponentMegaEvolution,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_Z_MOVE</c>.</summary>
    OpponentZMove,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_DYNAMAX</c>.</summary>
    OpponentDynamax,
    /// <summary><c>TRAINER_SLIDE_OPPONENT_TERA</c>.</summary>
    OpponentTera,
}

/// <summary>The battle state a slide's condition sees. Valid only while it runs; read state, change nothing.</summary>
public sealed class TrainerSlideContext
{
    private readonly ExpansionGame _game;

    internal TrainerSlideContext(ExpansionGame game, GuestContext guest, int battler, uint trainer, TrainerSlideKind? kind)
    {
        _game = game;
        Guest = guest;
        Battler = battler;
        Trainer = trainer;
        Kind = kind;
    }

    /// <summary>The game thread's context.</summary>
    public GuestContext Guest { get; }

    /// <summary>The battler whose trainer would speak.</summary>
    public int Battler { get; }

    /// <summary>The trainer's ID.</summary>
    public uint Trainer { get; }

    /// <summary>The built-in kind being checked, or null for a custom condition.</summary>
    public TrainerSlideKind? Kind { get; }

    /// <summary>The battler's current HP.</summary>
    public uint Hp => _game.Layout.Access("BattlePokemon", "hp").ReadUInt(BattleMon);

    /// <summary>The battler's maximum HP.</summary>
    public uint MaxHp => _game.Layout.Access("BattlePokemon", "maxHP").ReadUInt(BattleMon);

    /// <summary>The move being used (<c>gCurrentMove</c>).</summary>
    public uint CurrentMove => ADMG101.ModApi.Guest.Guest.Memory.Read16(_game.Symbols.Address("gCurrentMove"));

    /// <summary>The attacking battler (<c>gBattlerAttacker</c>).</summary>
    public int Attacker => ADMG101.ModApi.Guest.Guest.Memory.Read8(_game.Symbols.Address("gBattlerAttacker"));

    private uint BattleMon => _game.Symbols.Address("gBattleMons") + (uint)(Battler * _game.Layout.Struct("BattlePokemon").Size);
}

/// <summary>
/// Trainer slides (<c>src/trainer_slide.c</c>): a trainer's portrait slides in with a message at a battle event. The build's own
/// slide text tables are empty, so nothing slides until a mod registers text: for a built-in event (<see cref="Register"/>, base and
/// added trainers alike) or for a condition of its own checked at the end of every turn (<see cref="RegisterCondition"/>). The
/// game decides eligibility as it does for its own slides (trainer battles only, not link battles, opponents and partners only) and
/// plays each built-in kind once per battler per battle; a custom condition plays once per battle. Text is encoded and placed in
/// native memory when it is registered, for the whole session. Register while your mod loads.
/// </summary>
public sealed class GameTrainerSlides
{
    /// <summary>What the API needs from the build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_GetRegisteredTrainerSlide(u32,u32,u32,u32)->ptr", "FreeBattleResources"],
        symbols: ["gBattleMons", "gCurrentMove", "gBattlerAttacker"],
        fields: ["BattlePokemon.hp:u16", "BattlePokemon.maxHP:u16"],
        constants: ["TRAINER_SLIDE_ADMG_CUSTOM", "TRAINER_SLIDE_BEFORE_FIRST_TURN"]);

    // Every mod's slides and conditions, decided together in the player's order: the mod highest in the list wins (within one
    // mod, the one registered first). Each mod wraps the lookup; the outermost decides, the rest pass it on.
    private static readonly Lock s_sync = new();
    private static readonly List<Registration> s_slides = [];
    private static readonly List<Condition> s_conditions = [];
    private static HashSet<(Mod Mod, string Key)> s_played => s_battles.Current.Played;
    private static Dictionary<int, uint> s_selected => s_battles.Current.Selected;

    // Which slides each game's battle played and chose belongs to that game
    private static readonly PerMachine<Battle> s_battles = new();

    private sealed class Battle
    {
        internal readonly HashSet<(Mod Mod, string Key)> Played = [];
        internal readonly Dictionary<int, uint> Selected = [];
    }

    [ThreadStatic] private static bool t_deciding;

    private readonly ExpansionGame _game;
    private readonly ScriptEncoding _encoding;
    private readonly uint _custom;
    private bool _installed;

    private sealed record Registration(Mod Mod, ExpansionGame Game, ContentRef Trainer, uint Kind, TrainerSlideKind Name, uint Text, int? Difficulty,
        Func<TrainerSlideContext, bool>? When);

    private sealed record Condition(Mod Mod, ExpansionGame Game, string Key, ContentRef Trainer, Func<TrainerSlideContext, bool> When, uint Text);

    internal GameTrainerSlides(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "trainer slides");
        _encoding = ScriptEncoding.For(game.Layout);
        // An enumerator of enum TrainerSlideType: the descriptor's trainerSlides id table, not its constants
        _custom = game.Layout.Descriptor.TryGetNamedValue("TRAINER_SLIDE_ADMG_CUSTOM", out long custom) ? checked((uint)custom)
            : throw new KeyNotFoundException("The build has no TRAINER_SLIDE_ADMG_CUSTOM.");
    }

    /// <summary>Your mod's custom conditions that played this battle, by key.</summary>
    public IReadOnlyCollection<string> PlayedThisBattle
    {
        get { lock (s_sync) return [.. s_played.Where(p => p.Mod == _game.Mod).Select(p => p.Key)]; }
    }

    /// <summary>
    /// Gives <paramref name="trainer"/> a message for a built-in slide event. With <paramref name="difficulty"/> it applies at that
    /// difficulty only (<c>DIFFICULTY_*</c>); <paramref name="when"/> narrows the game's own condition (false: no slide, and the slide
    /// stays unplayed). Of several registrations, from any mod, one for the difficulty comes before one for any difficulty, then
    /// the mod highest in the player's list wins (within one mod, the one registered first).
    /// </summary>
    /// <exception cref="ArgumentException">The text cannot be written in the game's text.</exception>
    public void Register(ContentRef trainer, TrainerSlideKind kind, string text, int? difficulty = null, Func<TrainerSlideContext, bool>? when = null)
    {
        uint value = KindValue(kind);
        var registration = new Registration(_game.Mod, _game, trainer, value, kind, Place(text), difficulty, when);
        lock (s_sync) s_slides.Add(registration);
        Install();
    }

    /// <summary>
    /// A slide of your own: at the end of every turn (after the built-in ones), <paramref name="when"/> is asked for each of
    /// <paramref name="trainer"/>'s battlers, and the first condition that holds, from any mod, slides the trainer in with
    /// <paramref name="text"/>: in the player's order, the mod highest in the list first. Each key plays once per battle.
    /// </summary>
    public void RegisterCondition(string key, ContentRef trainer, Func<TrainerSlideContext, bool> when, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(when);
        var condition = new Condition(_game.Mod, _game, key, trainer, when, Place(text));
        lock (s_sync)
        {
            if (s_conditions.Any(c => c.Mod == _game.Mod && c.Key == key)) throw new InvalidOperationException($"A slide condition named {key} is registered already.");
            s_conditions.Add(condition);
        }
        Install();
    }

    /// <summary>The game's constant for a kind, such as <c>TRAINER_SLIDE_SELF_LAST_SWITCHIN</c>.</summary>
    internal static string ConstantName(TrainerSlideKind kind) =>
        ("TRAINER_SLIDE_" + string.Concat(kind.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + c : c.ToString())).ToUpperInvariant())
            .Replace("SWITCH_IN", "SWITCHIN", StringComparison.Ordinal);

    private uint KindValue(TrainerSlideKind kind)
    {
        string name = ConstantName(kind);
        return _game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value)
            : throw new NotSupportedException($"{_game.Identity.GameId} has no {name}.");
    }

    private uint Place(string text)
    {
        byte[] bytes = _encoding.EncodeText(text);
        uint address = ADMG101.ModApi.Guest.Guest.Machine.NativeMemory.Allocate(bytes.Length, $"mod:{_game.Mod.Manifest.Id}", 4);
        if (!ADMG101.ModApi.Guest.Guest.Machine.NativeMemory.TryGetSpan(address, bytes.Length, out var span)) throw new InvalidOperationException("Slide text could not be placed.");
        bytes.CopyTo(span);
        return address;
    }

    private uint TrainerId(ContentRef trainer) => SdkHost.Registry is { } registry ? registry.Resolve(ExpansionContent.Trainers, trainer)
        : trainer.Id ?? (_game.Layout.Descriptor.TryGetNamedValue(trainer.BaseName ?? "", out long value) ? (uint)value
            : throw new KeyNotFoundException($"No trainer {trainer}."));

    private void Install()
    {
        if (_installed) return;
        _installed = true;
        _game.Functions.Wrap("ADMG_GetRegisteredTrainerSlide", (context, next) =>
        {
            // Another mod's wrapper outside this one decided already, from the same list
            if (t_deciding) { next(); return; }
            uint difficulty = context.Argument(0), trainer = context.Argument(1), kind = context.Argument(2), battler = context.Argument(3);
            t_deciding = true;
            try
            {
                uint? text = kind == _custom ? Custom(context, (int)battler, trainer) : BuiltIn(context, (int)battler, trainer, kind, difficulty);
                if (text is { } address) context.Result = address;
                else next();   // no mod's slide: the inner wrappers pass it on to the game's own
            }
            finally { t_deciding = false; }
        });
        _game.Functions.Wrap("FreeBattleResources", (context, next) =>
        {
            lock (s_sync) { s_played.Clear(); s_selected.Clear(); }
            next();
        });
    }

    // Loaded mods' entries, best first: the player's order (not the order mods loaded in), then the one registered first
    private static IEnumerable<T> Ranked<T>(IEnumerable<T> entries, Func<T, Mod> mod)
    {
        var loaded = SdkHost.Mod.LoadedMods;
        return entries.Select((entry, order) => (entry, order))
            .Where(e => loaded.Contains(mod(e.entry)))
            .OrderBy(e => SdkHost.Mod.RankOf(mod(e.entry))).ThenBy(e => e.order)
            .Select(e => e.entry);
    }

    private static uint? BuiltIn(GuestContext guest, int battler, uint trainer, uint kind, uint difficulty)
    {
        Registration[] slides;
        lock (s_sync) slides = [.. s_slides.Where(s => s.Kind == kind && (s.Difficulty is null || s.Difficulty == difficulty))];
        var ranked = Ranked(slides, s => s.Mod).OrderByDescending(s => s.Difficulty is not null);
        foreach (var slide in ranked)
        {
            if (slide.Game.TrainerSlides.TrainerId(slide.Trainer) != trainer) continue;
            if (slide.When is { } when && !when(new TrainerSlideContext(slide.Game, guest, battler, trainer, slide.Name))) return null;
            return slide.Text;
        }

        return null;
    }

    // The game asks twice for a custom slide: whether there is one (DoesTrainerHaveSlideMessage), then for its text
    // (SetTrainerSlideMessage). The first chooses a condition and marks it played; the second gets the same text.
    private static uint? Custom(GuestContext guest, int battler, uint trainer)
    {
        Condition[] conditions;
        lock (s_sync)
        {
            if (s_selected.Remove(battler, out uint chosen)) return chosen;
            conditions = [.. s_conditions.Where(c => !s_played.Contains((c.Mod, c.Key)))];
        }

        foreach (var condition in Ranked(conditions, c => c.Mod))
        {
            if (condition.Game.TrainerSlides.TrainerId(condition.Trainer) != trainer) continue;
            if (!condition.When(new TrainerSlideContext(condition.Game, guest, battler, trainer, null))) continue;
            lock (s_sync)
            {
                s_played.Add((condition.Mod, condition.Key));
                s_selected[battler] = condition.Text;
            }
            return condition.Text;
        }

        return null;
    }
}
