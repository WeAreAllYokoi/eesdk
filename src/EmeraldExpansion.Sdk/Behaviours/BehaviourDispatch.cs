using System.Text.Json;
using ADMG101.GameState;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Behaviours;

/// <summary>
/// Calls the behaviour providers from the game's own dispatch points in a registry-capable build:
/// <list type="table">
/// <item><term><c>AbilityBattleEffects</c></term><description>ability events, by the ability passed</description></item>
/// <item><term><c>ItemBattleEffects</c></term><description>held item events, by the item battler's item ID (or the last used item for berry and fling timings, as the game reads it)</description></item>
/// <item><term><c>GetEvolutionTargetSpecies</c></term><description>evolution rows with a mod's method number, when the game's own methods found none</description></item>
/// <item><term><c>CalculateMoveDamage</c>, <c>CalculateMoveDamageVars</c></term><description>damage, after the game computed it</description></item>
/// <item><term><c>CalcTypeEffectivenessMultiplier</c></term><description>type effectiveness</description></item>
/// <item><term><c>GetTotalAccuracy</c></term><description>accuracy</description></item>
/// <item><term><c>DoAIScoreProcessing</c></term><description>the AI's move scores, after every AI flag scored them</description></item>
/// </list>
/// A function is hooked only when some mod claims a behaviour it dispatches; content nobody claims takes the game's own path.
/// Reads of game memory use <see cref="IGuestMemory.Peek{T}"/> and cost no cycles; the only writes are a provider's result, put
/// where the game reads it.
/// </summary>
public static class BehaviourDispatch
{
    // Modifiers apply in this order, each the winning claim of its key: the move, then the attacker's ability and item, then the defender's
    private static readonly string[] SideKinds = [GameBehaviours.Abilities, GameBehaviours.Items];

    private static GameApiDescriptor? s_descriptor;
    private static readonly Dictionary<string, Dictionary<uint, string>> Names = [];
    private static readonly Dictionary<string, Dictionary<string, uint>> Ids = [];
    private static Router? s_router;

    /// <summary>The dispatch installed for this run, for diagnostics; null before the game starts or when nothing is claimed.</summary>
    internal static Router? Current => s_router;

    /// <summary>
    /// Makes behaviour claims possible for <paramref name="descriptor"/>'s build and dispatches them once the game starts. The
    /// SDK's plugin calls it before mods load (claims name content through the build's name tables); the hooks go in as the game starts
    /// (<see cref="IRelocations.Freezing"/>, after the content registry composed every mod's rows), and only for claimed kinds.
    /// </summary>
    public static void Install(GameApiDescriptor descriptor, IGameSurface surface, Action<string> info, Action<string> warn)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(surface);
        info ??= _ => { };
        warn ??= _ => { };
        s_descriptor = descriptor;
        lock (Names)
        {
            Names.Clear();
            Ids.Clear();
        }

        // Battlers are readable (Battle.Battler) whether or not a mod claims a behaviour: battle script functions use them too
        BattleLayout.Bind(descriptor, SdkHost.Context.CreateSymbols().Address("gBattleMons"));

        Guest.Machine.Relocations.Freezing += () =>
        {
            // A failure here would stop the game from starting: the game runs its own behaviour instead
            try
            {
                s_router = Router.Start(descriptor, surface, info, warn);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
            {
                s_router = null;
                warn($"Behaviours: no behaviour provider is dispatched: {e.Message}");
            }
        };
    }

    /// <summary>The build's name for an ID of a kind (the first name its name table gives that value), or null.</summary>
    internal static string? NameOf(string kind, uint id)
    {
        lock (Names)
        {
            return Load(kind) ? Names[kind].GetValueOrDefault(id) : null;
        }
    }

    /// <summary>The ID the build's name table of a kind gives a name (any of an ID's names), or null.</summary>
    internal static uint? IdOf(string kind, string name)
    {
        lock (Names)
        {
            return Load(kind) && Ids[kind].TryGetValue(name, out uint id) ? id : null;
        }
    }

    // Reads a kind's name table once per descriptor, both ways; the caller holds the lock
    private static bool Load(string kind)
    {
        if (s_descriptor is null)
        {
            return false;
        }

        if (!Names.ContainsKey(kind))
        {
            var names = new Dictionary<uint, string>();
            var ids = new Dictionary<string, uint>(StringComparer.Ordinal);
            if (s_descriptor.TryGetSection("ids", out var section) && section.TryGetProperty(kind, out var entry) && entry.TryGetProperty("names", out var table))
            {
                foreach (var property in table.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetUInt32(out uint value))
                    {
                        names.TryAdd(value, property.Name);
                        ids.TryAdd(property.Name, value);
                    }
                }
            }

            Names[kind] = names;
            Ids[kind] = ids;
        }

        return true;
    }

    internal sealed class Router
    {
        private readonly GameApiDescriptor _descriptor;
        private readonly IGameSurface _surface;
        private readonly uint _battleMons;
        private readonly int _battlerBytes;
        private readonly uint _aiThinking;
        private readonly uint _lastUsedItem;
        private readonly Dictionary<uint, ModKey> _abilities = [];
        private readonly Dictionary<uint, ModKey> _items = [];
        private readonly Dictionary<(string Kind, uint Id), ModKey> _modifiers = [];
        private readonly Dictionary<(string Kind, uint Id), ModKey> _scorers = [];
        private readonly Dictionary<ushort, ModKey> _methods = [];
        private readonly Dictionary<int, string> _abilityCases;
        private readonly Dictionary<int, string> _evolutionModes;
        private readonly StateLayout? _state;
        private readonly SpeciesEvolutions? _evolutions;
        private IGameFunctions? _functions;
        private readonly uint _partySize;

        private Router(GameApiDescriptor descriptor, IGameSurface surface)
        {
            _descriptor = descriptor;
            _surface = surface;
            var symbols = SdkHost.Context.CreateSymbols();
            _battleMons = symbols.Address("gBattleMons");
            _battlerBytes = descriptor.Struct("BattlePokemon").Size;
            BattleLayout.Bind(descriptor, _battleMons);
            _aiThinking = symbols.TryGetAddress("gAiThinkingStruct", out uint ai) ? ai : 0;
            _lastUsedItem = symbols.TryGetAddress("gLastUsedItem", out uint used) ? used : 0;
            _abilityCases = Enumerators(descriptor, "abilityEffects");
            _evolutionModes = Enumerators(descriptor, "evolutionModes");
            _state = SdkLayout.From(descriptor).StateLayout;
            _evolutions = SpeciesEvolutions.TryCreate(descriptor, symbols);
            _partySize = descriptor.TryGetNamedValue("PARTY_SIZE", out long partySize) ? (uint)partySize : 6;
        }

        /// <summary>What is dispatched, for diagnostics: kind and ID to key.</summary>
        public IReadOnlyDictionary<uint, ModKey> AbilityClaims => _abilities;

        public static Router? Start(GameApiDescriptor descriptor, IGameSurface surface, Action<string> info, Action<string> warn)
        {
            var abilityKeys = SdkHost.Mod.Providers.KeyedKeys<IAbilityBehaviour>();
            var itemKeys = SdkHost.Mod.Providers.KeyedKeys<IHeldItemBehaviour>();
            var modifierKeys = SdkHost.Mod.Providers.KeyedKeys<IBattleModifier>();
            var scorerKeys = SdkHost.Mod.Providers.KeyedKeys<IAiScorer>();
            var methodKeys = SdkHost.Mod.Providers.KeyedKeys<IEvolutionMethod>();
            if (abilityKeys.Count + itemKeys.Count + modifierKeys.Count + scorerKeys.Count + methodKeys.Count == 0)
            {
                info("Behaviours: no mod claims a behaviour, so no game function is hooked for them.");
                return null;
            }

            var sdk = SdkHost.Mod.LoadedMods.FirstOrDefault(mod => mod.Manifest.Id == ExpansionSdk.ModId);
            if (sdk is null)
            {
                warn("Behaviours: behaviours are claimed, but the SDK's built-in mod is not loaded, so none is dispatched.");
                return null;
            }

            var router = Prepare(descriptor, surface, info, warn);

            // With the build's descriptor: the dispatch calls game functions by prototype (DoesMonMeetAdditionalConditions)
            var functions = SdkHost.Context.CreateFunctions(sdk, descriptor);
            router._functions = functions;
            // Every hook is checked before any goes in, so a build that lacks one is left with none (the game runs its own behaviour)
            var planned = new List<(string Name, GuestWrapper Wrapper)>();
            void Wrap(string name, GuestWrapper wrapper)
            {
                if (!functions.Exists(name))
                {
                    throw new NotSupportedException($"this build has no hookable {name}");
                }

                planned.Add((name, wrapper));
            }

            if (router._abilities.Count > 0)
            {
                Wrap("AbilityBattleEffects", (c, next) => router.OnAbility(c, next));
            }

            if (router._items.Count > 0)
            {
                Wrap("ItemBattleEffects", (c, next) => router.OnItem(c, next));
            }

            if (router._methods.Count > 0)
            {
                if (router._state is null || router._evolutions is null)
                {
                    throw new NotSupportedException("the SDK has no Pokémon codec or species table for this build, so evolution methods cannot be checked");
                }

                Wrap("GetEvolutionTargetSpecies", (c, next) => router.OnEvolution(c, next));
            }

            if (router._modifiers.Count > 0)
            {
                Wrap("CalculateMoveDamage", (c, next) => router.OnDamage(c, next, forAi: false));
                Wrap("CalculateMoveDamageVars", (c, next) => router.OnDamage(c, next, forAi: true));
                Wrap("CalcTypeEffectivenessMultiplier", (c, next) => router.OnTypeEffectiveness(c, next));
                Wrap("GetTotalAccuracy", (c, next) => router.OnAccuracy(c, next));
            }

            if (router._scorers.Count > 0)
            {
                if (router._aiThinking == 0)
                {
                    throw new NotSupportedException("this build has no gAiThinkingStruct, so AI scores cannot be adjusted");
                }

                Wrap("DoAIScoreProcessing", (c, next) => router.OnAiScores(c, next));
            }

            foreach (var (name, wrapper) in planned)
            {
                functions.Wrap(name, wrapper);
            }

            var hooked = planned.Select(p => p.Name).ToList();
            info($"Behaviours: {router._abilities.Count} ability, {router._items.Count} held item, {router._modifiers.Count} modifier, {router._scorers.Count} AI scorer and {router._methods.Count} evolution method claim(s) dispatched at {string.Join(", ", hooked)}.");
            return router;
        }

        /// <summary>A router with every current claim resolved to its content's ID, and nothing hooked (tests drive its handlers).</summary>
        internal static Router Prepare(GameApiDescriptor descriptor, IGameSurface surface, Action<string> info, Action<string> warn)
        {
            var router = new Router(descriptor, surface);
            router.Resolve(SdkHost.Mod.Providers.KeyedKeys<IAbilityBehaviour>(), (_, id, key) => router._abilities[id] = key, SdkHost.Mod.Providers.KeyedClaims<IAbilityBehaviour>, "ability behaviour", info, warn);
            router.Resolve(SdkHost.Mod.Providers.KeyedKeys<IHeldItemBehaviour>(), (_, id, key) => router._items[id] = key, SdkHost.Mod.Providers.KeyedClaims<IHeldItemBehaviour>, "held item behaviour", info, warn);
            router.Resolve(SdkHost.Mod.Providers.KeyedKeys<IBattleModifier>(), (kind, id, key) => router._modifiers[(kind, id)] = key, SdkHost.Mod.Providers.KeyedClaims<IBattleModifier>, "battle modifier", info, warn);
            router.Resolve(SdkHost.Mod.Providers.KeyedKeys<IAiScorer>(), (kind, id, key) => router._scorers[(kind, id)] = key, SdkHost.Mod.Providers.KeyedClaims<IAiScorer>, "AI scorer", info, warn);
            var methodKeys = SdkHost.Mod.Providers.KeyedKeys<IEvolutionMethod>();
            foreach (var (key, number) in GameBehaviours.EvolutionMethods)
            {
                if (methodKeys.Contains(key) && SdkHost.Mod.Providers.KeyedClaims<IEvolutionMethod>(key) is [var winner, ..])
                {
                    router._methods[number] = key;
                    info($"Behaviours: evolution method {key} is number 0x{number:X4}, by {winner}.");
                }
            }

            ReportConflicts<IAbilityBehaviour>(warn);
            ReportConflicts<IHeldItemBehaviour>(warn);
            ReportConflicts<IBattleModifier>(warn);
            ReportConflicts<IAiScorer>(warn);
            ReportConflicts<IEvolutionMethod>(warn);
            return router;
        }

        // Ability events: the ability passed in r2 is the battler's effective ability, as the game resolved it
        internal void OnAbility(GuestContext c, Action next)
        {
            uint ability = c.Argument(2);
            if (!_abilities.TryGetValue(ability, out var key))
            {
                next();
                return;
            }

            int caseId = (int)c.Argument(0);
            var e = new AbilityEvent(_abilityCases.GetValueOrDefault(caseId, $"case-{caseId}"), caseId, (int)c.Argument(1), ability, c.Argument(3), StackArgument(c, 4) != 0);
            if (SdkHost.Mod.Providers.TryInvokeKeyed<IAbilityBehaviour, uint?>(key, p => p.OnEvent(e), out uint? result) == KeyedOutcome.Succeeded && result is { } handled)
            {
                c.Result = handled;
                return;
            }

            next();
        }

        // Held item events, by item ID; the game reads the last used item for berry and fling timings, and so does this
        internal void OnItem(GuestContext c, Action next)
        {
            int itemBattler = (int)c.Argument(0);
            string timing = _surface.FunctionAt(c.Argument(3) & ~1u) ?? $"0x{c.Argument(3):X8}";
            uint item = timing is "IsOnBerryActivation" or "IsOnFlingActivation" && _lastUsedItem != 0
                ? Guest.Memory.Peek<uint>(_lastUsedItem) : Battler(itemBattler).Item;
            if (!_items.TryGetValue(item, out var key))
            {
                next();
                return;
            }

            var e = new ItemEvent(timing, itemBattler, (int)c.Argument(1), item, c.Argument(2));
            if (SdkHost.Mod.Providers.TryInvokeKeyed<IHeldItemBehaviour, int?>(key, p => p.OnEvent(e), out int? result) == KeyedOutcome.Succeeded && result is { } handled)
            {
                c.Result = (uint)handled;
                return;
            }

            next();
        }

        // Evolution rows with a mod's method, checked only when the game's own methods found nothing.
        // GetEvolutionTargetSpecies(mon, mode, evolutionItem, tradePartner, canStopEvo, evoState): the third argument is an item only
        // in the item modes. TryEvolvePokemon passes the party index in EVO_MODE_BATTLE_SPECIAL and gLeveledUpInBattle in
        // EVO_MODE_BATTLE_ONLY; script triggers pass VAR_0x8005.
        internal void OnEvolution(GuestContext c, Action next)
        {
            // Start wraps GetEvolutionTargetSpecies only when both exist
            var state = _state ?? throw new InvalidOperationException("Evolution methods need the build's Pokémon codec.");
            var evolutions = _evolutions ?? throw new InvalidOperationException("Evolution methods need the build's species evolution table.");
            uint mon = c.Argument(0), mode = c.Argument(1), argument = c.Argument(2);
            string modeName = _evolutionModes.GetValueOrDefault((int)mode, $"mode-{mode}");
            uint item = modeName is "EVO_MODE_ITEM_USE" or "EVO_MODE_ITEM_CHECK" ? argument : 0;
            // DoesMonMeetAdditionalConditions gets the party index in EVO_MODE_BATTLE_SPECIAL (IF_CRITICAL_HITS reads it), else PARTY_SIZE
            uint partyId = modeName == "EVO_MODE_BATTLE_SPECIAL" ? argument : _partySize;
            // The rest of the arguments too, before the game's function runs: it reuses r3 (and may reuse its stack arguments)
            uint tradePartner = c.Argument(3), canStopEvo = StackArgument(c, 4), evoState = StackArgument(c, 5);
            bool evolving = evoState != 0;
            next();
            if (c.Result != 0 || !Guest.Memory.TryGetSpan(mon, state["pokemon"], out var stored))
            {
                return;
            }

            var record = PokemonRecord.Decode(state, stored);
            uint species = (uint)record.Species;
            foreach (var row in evolutions.Rows(species))
            {
                if (!_methods.TryGetValue(row.Method, out var key))
                {
                    continue;
                }

                var query = new EvolutionQuery(mon, modeName, species, record.IsParty ? record.Level : 0,
                    (uint)record.HeldItem, item, row.Parameter, row.Target, evolving, argument);
                if (SdkHost.Mod.Providers.TryInvokeKeyed<IEvolutionMethod, bool>(key, p => p.Matches(query), out bool matches) == KeyedOutcome.Succeeded && matches)
                {
                    // The row's additional conditions (IF_HOLD_ITEM, IF_BAG_ITEM_COUNT...), as the game checks its own methods' rows:
                    // DoesMonMeetAdditionalConditions with the same partner, stop flag and state, which also uses up what they consume
                    if (row.Conditions != 0 && _functions is { } functions && functions.Call(c, "DoesMonMeetAdditionalConditions",
                        mon, row.Conditions, tradePartner, partyId, canStopEvo, evoState).Value == 0)
                    {
                        continue;
                    }

                    c.Result = row.Target;
                    return;
                }
            }
        }

        internal void OnDamage(GuestContext c, Action next, bool forAi)
        {
            uint context = c.Argument(0);
            next();
            var query = BattleLayout.Current.DamageQueryAt(context, forAi);
            int damage = (int)c.Result;
            foreach (var key in Participants(_modifiers, query.Attacker, query.Defender, query.Move))
            {
                if (SdkHost.Mod.Providers.TryInvokeKeyed<IBattleModifier, int>(key, m => m.ModifyDamage(query, damage), out int changed) == KeyedOutcome.Succeeded)
                {
                    damage = changed;
                }
            }

            c.Result = (uint)damage;
        }

        internal void OnTypeEffectiveness(GuestContext c, Action next)
        {
            uint context = c.Argument(0);
            next();
            var query = BattleLayout.Current.DamageQueryAt(context, forAi: false);
            uint multiplier = c.Result;
            foreach (var key in Participants(_modifiers, query.Attacker, query.Defender, query.Move))
            {
                if (SdkHost.Mod.Providers.TryInvokeKeyed<IBattleModifier, uint>(key, m => m.ModifyTypeEffectiveness(query, multiplier), out uint changed) == KeyedOutcome.Succeeded)
                {
                    multiplier = changed;
                }
            }

            c.Result = multiplier;
        }

        internal void OnAccuracy(GuestContext c, Action next)
        {
            uint values = c.Argument(0);
            next();
            var layout = BattleLayout.Current;
            var query = new AccuracyQuery((int)layout.CalcAttacker.ReadUInt(values), (int)layout.CalcDefender.ReadUInt(values), layout.CalcMove.ReadUInt(values));
            uint accuracy = c.Result;
            foreach (var key in Participants(_modifiers, query.Attacker, query.Defender, query.Move))
            {
                if (SdkHost.Mod.Providers.TryInvokeKeyed<IBattleModifier, uint>(key, m => m.ModifyAccuracy(query, accuracy), out uint changed) == KeyedOutcome.Succeeded)
                {
                    accuracy = changed;
                }
            }

            c.Result = accuracy;
        }

        // After every AI flag scored the battler's moves against this target, the claimed move, ability and item scorers adjust them
        internal void OnAiScores(GuestContext c, Action next)
        {
            int attacker = (int)c.Argument(0), defender = (int)c.Argument(1);
            next();
            uint thinking = Guest.Memory.Peek<uint>(_aiThinking);
            if (thinking == 0)
            {
                return;
            }

            var battler = Battler(attacker);
            for (int index = 0; index < 4; index++)
            {
                uint move = battler.Move(index);
                if (move == 0)
                {
                    continue;
                }

                uint scoreAddress = BattleLayout.Current.AiScore.ElementAddress(thinking, index);
                int score = Guest.Memory.Peek<int>(scoreAddress);
                var query = new AiScoreQuery(attacker, defender, move, index);
                int adjusted = score;
                foreach (var key in Keys(_scorers, (GameBehaviours.Moves, move), (GameBehaviours.Abilities, battler.Ability), (GameBehaviours.Items, battler.Item)))
                {
                    int current = adjusted;
                    if (SdkHost.Mod.Providers.TryInvokeKeyed<IAiScorer, int>(key, s => s.AdjustScore(query, current), out int changed) == KeyedOutcome.Succeeded)
                    {
                        adjusted = changed;
                    }
                }

                if (adjusted != score)
                {
                    Guest.Memory.Poke<int>(scoreAddress) = adjusted;
                }
            }
        }

        // Each claimed modifier runs once per calculation, at its first participant: an ability or item the attacker and the
        // defender share does not apply it twice (the query cannot tell the two calls apart; a modifier checks the side itself)
        private IEnumerable<ModKey> Participants(Dictionary<(string Kind, uint Id), ModKey> claims, int attacker, int defender, uint move)
        {
            var atk = Battler(attacker);
            var def = Battler(defender);
            return Keys(claims, (GameBehaviours.Moves, move), (GameBehaviours.Abilities, atk.Ability), (GameBehaviours.Items, atk.Item),
                (GameBehaviours.Abilities, def.Ability), (GameBehaviours.Items, def.Item)).Distinct();
        }

        private static IEnumerable<ModKey> Keys(Dictionary<(string Kind, uint Id), ModKey> claims, params (string Kind, uint Id)[] parts)
        {
            foreach (var part in parts)
            {
                if (part.Id != 0 && claims.TryGetValue(part, out var key))
                {
                    yield return key;
                }
            }
        }

        private BattlerState Battler(int index) => new(_battleMons + (uint)((index & 3) * _battlerBytes));

        // An argument after r0-r3, read from the caller's stack at entry without costing the game cycles (GuestContext.Argument
        // reads it the way the game does, which advances the cycle count)
        private static uint StackArgument(GuestContext c, int index) => Guest.Memory.Peek<uint>(c.Registers.R13 + (uint)(4 * (index - 4)));

        private void Resolve(IReadOnlyList<ModKey> keys, Action<string, uint, ModKey> add, Func<ModKey, IReadOnlyList<string>> claims,
            string what, Action<string> info, Action<string> warn)
        {
            foreach (var key in keys.OrderBy(k => k.ToString(), StringComparer.Ordinal))
            {
                var owners = claims(key);
                if (owners.Count == 0)
                {
                    continue;
                }

                if (!GameBehaviours.TryGetTarget(key, out string kind, out var content) || TryResolve(kind, content) is not { } id)
                {
                    warn($"Behaviours: {string.Join(", ", owners)} claim a {what} for {key}, which this game has no content for; it never applies.");
                    continue;
                }

                add(kind, id, key);
                info($"Behaviours: {what} for {key} (ID {id}) by {owners[0]}.");
            }
        }

        private uint? TryResolve(string kind, ContentRef content)
        {
            if (content.Id is { } id)
            {
                return id;
            }

            if (content.BaseName is { } name)
            {
                return _descriptor.TryGetNamedValue(name, out long value) && value is >= 0 and <= uint.MaxValue ? (uint)value : null;
            }

            return content.Key is { } added && SdkHost.Registry?.Report is { } report && report.Added.TryGetValue(kind, out var ids)
                && ids.TryGetValue(added, out uint addedId) ? addedId : null;
        }

        private static void ReportConflicts<T>(Action<string> warn)
            where T : class
        {
            foreach (var conflict in SdkHost.Mod.Providers.KeyedConflicts<T>())
            {
                warn($"Behaviours: {string.Join(" and ", conflict.Others.Prepend(conflict.Winner))} all claim {conflict.Key}. {conflict.Winner} wins because it is higher in the load order.");
            }
        }

        private static Dictionary<int, string> Enumerators(GameApiDescriptor descriptor, string table)
        {
            var names = new Dictionary<int, string>();
            if (descriptor.TryGetSection("ids", out var ids) && ids.TryGetProperty(table, out var entry) && entry.TryGetProperty("names", out var values))
            {
                foreach (var property in values.EnumerateObject())
                {
                    if (property.Value.TryGetInt32(out int value))
                    {
                        names.TryAdd(value, property.Name);
                    }
                }
            }

            return names;
        }
    }
}
