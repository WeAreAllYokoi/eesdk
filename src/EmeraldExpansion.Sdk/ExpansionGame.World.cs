using ADMG101.GameState;
using EmeraldExpansion.Sdk.Battles;
using EmeraldExpansion.Sdk.World;

namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    // gParties indices, enum BattleTrainer (include/constants/battle.h), read from the build's descriptor (sdk.party requires them)
    private const string PlayerTrainer = "B_TRAINER_PLAYER";
    private const string OpponentTrainer = "B_TRAINER_OPPONENT_A";

    private SaveBlocks? _saveBlocks;
    private GameMain? _main;
    private ObjectEventTable? _objectEvents;
    private MapHeaderInfo? _mapHeader;
    private Party? _party;
    private Party? _enemyParty;

    // The live state below reads game memory without calling the game, so it works from any thread. Read it on the game thread
    // (in a hook or RunAtFieldBoundary work) for values from one moment; elsewhere the game may change them between two reads.

    /// <summary>Where the game keeps its save blocks right now; every read follows the game's pointers again.</summary>
    public SaveBlocks SaveBlocks => CreateOnce(ref _saveBlocks, () => World(() => new SaveBlocks(Symbols)));

    /// <summary>
    /// Where the player is now: the loaded map and the position on it, from SaveBlock1. Each read is a new snapshot.
    /// </summary>
    /// <exception cref="InvalidOperationException">The game has not set up its save blocks yet.</exception>
    public PlayerLocation Location => World(() => PlayerLocation.Read(this));

    /// <summary><c>gMain</c>: the frame's callbacks, by address and name, and whether a battle is on.</summary>
    public GameMain Main => CreateOnce(ref _main, () => World(() => new GameMain(Symbols)));

    /// <summary><c>gObjectEvents</c>: the player, NPCs and followers on the loaded maps.</summary>
    public ObjectEventTable ObjectEvents => CreateOnce(ref _objectEvents, () => World(() => new ObjectEventTable(this)));

    /// <summary><c>gMapHeader</c>: the loaded map's type, music, weather and rules.</summary>
    public MapHeaderInfo MapHeader => CreateOnce(ref _mapHeader, () => World(() => new MapHeaderInfo(this)));

    /// <summary>
    /// The player's live party, <c>gParties[B_TRAINER_PLAYER]</c>. SaveBlock1 holds only the copy the game last saved
    /// (<c>CopyPartyAndObjectsToSave</c>); this is the one the game plays with.
    /// </summary>
    public Party Party => CreateOnce(ref _party, () => Parties(() => new Party(this, (int)Layout.Constant(PlayerTrainer), "gParties[B_TRAINER_PLAYER]")));

    /// <summary>
    /// The opponent's party, <c>gParties[B_TRAINER_OPPONENT_A]</c>: the trainer's Pokémon in a trainer battle, the wild Pokémon in
    /// a wild one.
    /// </summary>
    public Party EnemyParty => CreateOnce(ref _enemyParty, () => Parties(() => new Party(this, (int)Layout.Constant(OpponentTrainer), "gParties[B_TRAINER_OPPONENT_A]")));

    /// <summary>
    /// The ADMG101.GameState view of the running game, over the save blocks where they are now and the live party: money, the
    /// bag, the player's name and id, saved flags and vars, PC boxes. Each read makes a new view, because the game moves its save
    /// blocks; use one only for reads close together, on the game thread. It is read-only: its setters throw
    /// <see cref="NotSupportedException"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The game has not set up its save blocks yet.</exception>
    /// <exception cref="NotSupportedException">The SDK carries no state layout for the build.</exception>
    /// <example>
    /// <code>
    /// var state = game.State;
    /// mod.Log.Info($"{state.PlayerName} has {state.Money} money and {state.ItemCount(game.Ids.Items["ITEM_POTION"])} Potions.");
    /// </code>
    /// </example>
    public GameStateView State
    {
        get
        {
            RequireCapability(Capabilities.World);
            RequireCapability(Capabilities.Party);
            var layout = Layout.StateLayout
                ?? throw new NotSupportedException($"The SDK carries no state layout for {Layout.Identity.GameId}, so it has no game state view.");
            var blocks = SaveBlocks;
            uint saveBlock1 = blocks.RequireSaveBlock1("The game state");
            uint saveBlock2 = blocks.SaveBlock2;
            if (saveBlock2 == 0)
            {
                throw new InvalidOperationException("The game state cannot be read: the game has not set up its save blocks yet (gSaveBlock2Ptr is NULL).");
            }

            uint storage = blocks.PokemonStorage;
            var party = Party;
            return new GameStateView(layout, new LiveMemory(saveBlock1), new LiveMemory(saveBlock2),
                new PartyRegion(new LiveMemory(0), checked((int)party.Address), checked((int)party.CountAddress)),
                storage == 0 ? null : new LiveMemory(storage))
            {
                // Species mods added are valid too, once the content is composed
                AddedSpecies = SdkHost.Registry?.Report?.Added.GetValueOrDefault(EmeraldExpansion.Sdk.Content.ExpansionContent.Species) is { } added
                    ? added.Values.Select(id => (int)id).ToHashSet() : new HashSet<int>(),
            };
        }
    }

    // Every live-state accessor checks the world capability (symbols and the members it reads, with their API types) first
    private GamePokemonFollowers? _followers;

    /// <summary>
    /// The game's own following Pokémon, off by default: <see cref="GamePokemonFollowers.Enable"/> turns them on, and
    /// the compiled-in follow, Poké Ball, talk, surf and warp code then runs natively.
    /// </summary>
    public GamePokemonFollowers Followers => CreateOnce(ref _followers, () => new GamePokemonFollowers(this));

    private GameArrivals? _arrivals;

    /// <summary>
    /// First arrivals in each map section, raised once per save when the field is idle and no arrival scene is left to
    /// run. Getting it checks nothing; subscribing to <see cref="GameArrivals.FirstArrival"/> checks what it needs.
    /// </summary>
    public GameArrivals Arrivals => CreateOnce(ref _arrivals, () => new GameArrivals(this));

    private GameBattleRecords? _battleRecords;

    /// <summary>
    /// Battle records for a game server: the server's own kinds, or any battle <see cref="GameBattleRecords.Request"/>
    /// accepts. Getting it checks what it needs; nothing is recorded when no server attached the service, as a
    /// single-player host never does.
    /// </summary>
    public GameBattleRecords BattleRecords => CreateOnce(ref _battleRecords, () => new GameBattleRecords(this));

    private T World<T>(Func<T> create)
    {
        RequireCapability(Capabilities.World);
        return create();
    }

    // The parties need the party capability: the symbols, struct Pokemon's members and a state layout that agrees with them
    private T Parties<T>(Func<T> create)
    {
        RequireCapability(Capabilities.Party);
        return create();
    }
}
