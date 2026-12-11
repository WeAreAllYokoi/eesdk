using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Behaviours;

/// <summary>
/// An ability's behaviour, called by the game's ability dispatch (<c>AbilityBattleEffects</c>) whenever a battler with
/// that ability reaches one of its events: switching in, the end of a turn, the end of a move, an immunity check and the rest
/// (<see cref="AbilityEvent.Case"/>).
/// </summary>
public interface IAbilityBehaviour
{
    /// <summary>
    /// Handles the event and returns what <c>AbilityBattleEffects</c> returns (non-zero when the ability activated: return
    /// non-zero only when you started a battle script, as the game's own abilities do), or null to let the game handle the
    /// event as it would without you (for an added ability, that does nothing).
    /// </summary>
    uint? OnEvent(AbilityEvent e);
}

/// <summary>A held item's behaviour, called by the game's item dispatch (<c>ItemBattleEffects</c>) for the item's battler.</summary>
public interface IHeldItemBehaviour
{
    /// <summary>
    /// Handles the event and returns what <c>ItemBattleEffects</c> returns (an <c>enum ItemEffect</c>; 0 is no effect), or null to
    /// let the game handle it as it would without you.
    /// </summary>
    int? OnEvent(ItemEvent e);
}

/// <summary>An evolution method of a mod's own, for evolution rows whose method number <see cref="GameBehaviours.EvolutionMethod"/> gave.</summary>
public interface IEvolutionMethod
{
    /// <summary>Whether the Pokémon evolves through this row now. Called only when the game's own methods found no evolution.</summary>
    bool Matches(EvolutionQuery query);
}

/// <summary>
/// Changes to battle calculations, claimed for an ability, a held item or a move (<see cref="BehaviourTarget"/>). Each
/// applies only while its target takes part: the attacker's or defender's ability or item, or the move used. Override what
/// you change; each method returns its input unchanged by default.
/// </summary>
public interface IBattleModifier
{
    /// <summary>The damage of a hit after the game computed it (<c>CalculateMoveDamage</c>), and the AI's estimates of it.</summary>
    int ModifyDamage(DamageQuery query, int damage) => damage;

    /// <summary>The type effectiveness multiplier (<c>CalcTypeEffectivenessMultiplier</c>, 4096 = 1x).</summary>
    uint ModifyTypeEffectiveness(DamageQuery query, uint multiplier) => multiplier;

    /// <summary>A move's final accuracy, in percent (<c>GetTotalAccuracy</c>).</summary>
    uint ModifyAccuracy(AccuracyQuery query, uint accuracy) => accuracy;
}

/// <summary>Changes to the AI's move scores, claimed for a move, or the AI battler's ability or held item.</summary>
public interface IAiScorer
{
    /// <summary>The move's score after the game's AI scored it for this target; the AI picks the highest.</summary>
    int AdjustScore(AiScoreQuery query, int score);
}

/// <summary>An ability event.</summary>
/// <param name="Case">The game's <c>enum AbilityEffect</c> name, like <c>ABILITYEFFECT_ON_SWITCHIN</c>.</param>
/// <param name="CaseId">Its value.</param>
/// <param name="Battler">The battler whose ability it is (0-3).</param>
/// <param name="Ability">The ability's ID.</param>
/// <param name="Move">The move involved, or 0.</param>
/// <param name="ShouldTrigger">The game's <c>shouldAbilityTrigger</c> argument.</param>
public sealed record AbilityEvent(string Case, int CaseId, int Battler, uint Ability, uint Move, bool ShouldTrigger);

/// <summary>A held item event.</summary>
/// <param name="Timing">The game's activation timing, by its function's name, like <c>IsOnSwitchInActivation</c> or <c>IsLeftoversActivation</c>.</param>
/// <param name="ItemBattler">The battler holding the item.</param>
/// <param name="Battler">The other battler the game passed (the attacker or target, depending on the timing).</param>
/// <param name="Item">The item's ID.</param>
/// <param name="HoldEffect">The game's hold effect number for it (1 byte in this build; behaviour is chosen by item ID, never by this).</param>
public sealed record ItemEvent(string Timing, int ItemBattler, int Battler, uint Item, uint HoldEffect);

/// <summary>An evolution check.</summary>
/// <param name="Pokemon">The <c>struct Pokemon</c>'s address.</param>
/// <param name="Mode">The game's <c>enum EvolutionMode</c> name. A level-up check comes as <c>EVO_MODE_NORMAL</c> in the overworld (the
/// party menu, a Rare Candy). After a battle the game checks every party Pokémon in <c>EVO_MODE_BATTLE_SPECIAL</c>, whether or not it
/// levelled up, and then, only for one that levelled up and had no evolution, in <c>EVO_MODE_BATTLE_ONLY</c>; item use is
/// <c>EVO_MODE_ITEM_USE</c>, trade <c>EVO_MODE_TRADE</c>.</param>
/// <param name="Species">Its species.</param>
/// <param name="Level">Its level.</param>
/// <param name="HeldItem">Its held item.</param>
/// <param name="EvolutionItem">The item being used in <c>EVO_MODE_ITEM_USE</c> and <c>EVO_MODE_ITEM_CHECK</c>; 0 in every other mode.</param>
/// <param name="Parameter">The evolution row's <c>param</c>.</param>
/// <param name="TargetSpecies">The row's target species.</param>
/// <param name="Evolving">True when the game is evolving it now (<c>DO_EVO</c>), false when it only checks (<c>CHECK_EVO</c>).</param>
/// <param name="ModeArgument">What the mode passes in <c>GetEvolutionTargetSpecies</c>'s <c>evolutionItem</c> argument: the item in the
/// item modes; the Pokémon's party index (0-5) in <c>EVO_MODE_BATTLE_SPECIAL</c>; <c>gLeveledUpInBattle</c>, the party bits of the
/// Pokémon that levelled up in the battle, with this one's bit already cleared, in <c>EVO_MODE_BATTLE_ONLY</c>; the script's trigger
/// (<c>VAR_0x8005</c>) in <c>EVO_MODE_SCRIPT_TRIGGER</c>; 0 otherwise.</param>
public sealed record EvolutionQuery(uint Pokemon, string Mode, uint Species, int Level, uint HeldItem, uint EvolutionItem, uint Parameter, uint TargetSpecies,
    bool Evolving, uint ModeArgument);

/// <summary>A damage or type effectiveness calculation.</summary>
/// <param name="Attacker">The attacking battler.</param>
/// <param name="Defender">The defending battler.</param>
/// <param name="Move">The move.</param>
/// <param name="MoveType">Its type in this use.</param>
/// <param name="IsCritical">Whether the hit is critical.</param>
/// <param name="ForAi">True for the AI's estimate (<c>CalculateMoveDamageVars</c>, or the context's AI flag); false for a real hit.</param>
public sealed record DamageQuery(int Attacker, int Defender, uint Move, uint MoveType, bool IsCritical, bool ForAi);

/// <summary>The inputs to an accuracy check: the attacker, the defender and the move.</summary>
public sealed record AccuracyQuery(int Attacker, int Defender, uint Move);

/// <summary>One of the AI's move scores.</summary>
/// <param name="Attacker">The AI battler.</param>
/// <param name="Defender">The target it scored the move against.</param>
/// <param name="Move">The move.</param>
/// <param name="MoveIndex">Its slot (0-3).</param>
public sealed record AiScoreQuery(int Attacker, int Defender, uint Move, int MoveIndex);

/// <summary>What a modifier or AI scorer is claimed for: an ability, a held item or a move, by registry identity.</summary>
public readonly record struct BehaviourTarget(string Kind, ContentRef Content)
{
    /// <summary>An ability (base name like <c>ABILITY_LEVITATE</c>, an added key, or an ID).</summary>
    public static BehaviourTarget Ability(ContentRef ability) => new(GameBehaviours.Abilities, ability);

    /// <summary>A held item (base name like <c>ITEM_LEFTOVERS</c>, an added key, or an ID).</summary>
    public static BehaviourTarget Item(ContentRef item) => new(GameBehaviours.Items, item);

    /// <summary>A move (base name like <c>MOVE_TACKLE</c>, an added key, or an ID).</summary>
    public static BehaviourTarget Move(ContentRef move) => new(GameBehaviours.Moves, move);
}

/// <summary>
/// Gameplay behaviour providers: an ability's events, a held item's events, evolution methods of a mod's own, damage,
/// type effectiveness and accuracy modifiers, and AI move scoring, each claimed for one piece of content by its registry
/// identity: a base-game name, a key a mod added, or an ID, never the game's narrow effect numbers (a held item is chosen by
/// its item ID, not its 1-byte hold effect).
/// <list type="bullet">
/// <item><b>Claims.</b> Register in your mod's <c>Load</c>. The claim of the mod highest in the player's list wins; every clash is
/// logged by the host. Keyed claims are the runtime's (<see cref="Mod.Provide{T}(ModKey, T)"/>).</item>
/// <item><b>Untouched otherwise.</b> The game's functions are hooked only for kinds some mod claims, and a battler, item or
/// move nobody claims runs exactly as the game's own code: the hooks read game memory without costing cycles and change
/// nothing for it.</item>
/// <item><b>Failures.</b> A provider that throws is undone when that is exact: its RAM and native-memory changes are put back,
/// it is retired with the fault recorded, and the game's own behaviour runs. If it ran game code, touched hardware or
/// allocated native memory first, that cannot be undone, and the game stops naming the mod
/// (<see cref="IModProviders.TryInvokeKeyed{T, TResult}"/>).</item>
/// <item><b>Reproducible.</b> Read game state and draw random numbers from the game (its <c>Random</c>) when the behaviour
/// must replay identically, as tests and multiplayer need. Nothing here forbids other sources for offline mods.</item>
/// </list>
/// </summary>
public static class GameBehaviours
{
    /// <summary>The ability registry kind.</summary>
    public const string Abilities = "abilities";

    /// <summary>The item registry kind.</summary>
    public const string Items = "items";

    /// <summary>The move registry kind.</summary>
    public const string Moves = "moves";

    /// <summary>The first evolution method number mods get; the game's own are far below it, and 0xFFFF ends a row list.</summary>
    public const ushort FirstModEvolutionMethod = 0x8000;

    private static readonly Dictionary<ModKey, ushort> Methods = [];
    private static readonly Dictionary<ModKey, (string Kind, ContentRef Content)> Targets = [];

    /// <summary>Claims an ability's events.</summary>
    public static void Ability(Mod mod, ContentRef ability, IAbilityBehaviour behaviour) =>
        mod.Provide(Key(mod, Abilities, ability), behaviour);

    /// <summary>Claims a held item's events.</summary>
    public static void HeldItem(Mod mod, ContentRef item, IHeldItemBehaviour behaviour) =>
        mod.Provide(Key(mod, Items, item), behaviour);

    /// <summary>Claims battle calculation changes for an ability, a held item or a move.</summary>
    public static void Modifier(Mod mod, BehaviourTarget target, IBattleModifier modifier) =>
        mod.Provide(Key(mod, target.Kind, target.Content), modifier);

    /// <summary>Claims AI score changes for a move, or the AI battler's ability or held item.</summary>
    public static void AiScorer(Mod mod, BehaviourTarget target, IAiScorer scorer) =>
        mod.Provide(Key(mod, target.Kind, target.Content), scorer);

    /// <summary>
    /// Claims an evolution method under <paramref name="key"/> (<c>mod-id:evolution/name</c>; another mod can claim the same key to
    /// override it) and returns its method number, to put in the <c>method</c> of an evolution row. Numbers count up from
    /// <see cref="FirstModEvolutionMethod"/> in the order keys are first claimed; the game saves none of them, and rows are
    /// composed again each session.
    /// </summary>
    /// <param name="mod">The claiming mod.</param>
    /// <param name="key">The method's key: <c>mod-id:evolution/name</c>.</param>
    /// <param name="method">Its behaviour.</param>
    /// <exception cref="InvalidOperationException">All 32767 mod method numbers are taken.</exception>
    public static ushort EvolutionMethod(Mod mod, ModKey key, IEvolutionMethod method)
    {
        ArgumentNullException.ThrowIfNull(mod);
        lock (Methods)
        {
            if (!Methods.TryGetValue(key, out ushort number))
            {
                if (Methods.Count >= 0xFFFF - FirstModEvolutionMethod)
                {
                    throw new InvalidOperationException("Every evolution method number mods can use is taken.");
                }

                number = (ushort)(FirstModEvolutionMethod + Methods.Count);
                Methods[key] = number;
            }

            mod.Provide(key, method);
            return number;
        }
    }

    internal static IReadOnlyDictionary<ModKey, ushort> EvolutionMethods
    {
        get
        {
            lock (Methods)
            {
                return new Dictionary<ModKey, ushort>(Methods);
            }
        }
    }

    internal static bool TryGetTarget(ModKey key, out string kind, out ContentRef content)
    {
        lock (Targets)
        {
            bool found = Targets.TryGetValue(key, out var target);
            (kind, content) = target;
            return found;
        }
    }

    /// <summary>
    /// The key a claim is made under: <c>game:kind/NAME</c> for base content named in the build, <c>game:kind/id-N</c> for an
    /// unnamed ID, and <c>mod-id:kind/name</c> for content a mod adds. NAME is the first name the build's name table gives the
    /// content's ID, so an ID and each of its names (item 440 is <c>ITEM_BLACKGLASSES</c> and <c>ITEM_BLACK_GLASSES</c>) claim the
    /// same key, and the player's order decides between them.
    /// </summary>
    internal static ModKey Key(Mod mod, string kind, ContentRef content)
    {
        ArgumentNullException.ThrowIfNull(mod);
        ModKey key;
        if (content.Key is { } added)
        {
            key = ModKey.Of(added.ModId, $"{kind}/{added.Name}");
        }
        else if (content.BaseName is { } name)
        {
            string first = BehaviourDispatch.IdOf(kind, name) is { } named && BehaviourDispatch.NameOf(kind, named) is { } canonical ? canonical : name;
            key = ModKey.Of(ModKey.Game, $"{kind}/{first}");
        }
        else if (content.Id is { } id && BehaviourDispatch.NameOf(kind, id) is { } named)
        {
            key = ModKey.Of(ModKey.Game, $"{kind}/{named}");
        }
        else
        {
            key = ModKey.Of(ModKey.Game, $"{kind}/id-{content.Id}");
        }

        lock (Targets)
        {
            Targets[key] = (kind, content);
        }

        return key;
    }
}
