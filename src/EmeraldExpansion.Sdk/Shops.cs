using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Whether an item is stocked now, asked by the game's normal marts each time their Buy menu opens
/// (<c>TryBuildDynamicShopItemList</c>, through <c>ItemInfo.shopCriteriaFunc</c>). It runs on the game thread inside the native
/// call: read live state through <paramref name="context"/>.
/// </summary>
/// <param name="context">The game's call, for flag, var and other native reads.</param>
/// <param name="item">The item being stocked (full-width ID).</param>
public delegate bool ShopCriterion(GuestContext context, uint item);

/// <summary>
/// Shop criteria for items. A criterion belongs to the item: every normal mart that lists it asks the same rule, as the
/// game's own <c>shopCriteriaFunc</c> does. Set it while composing content, on the item's row.
/// </summary>
/// <example>
/// <code>
/// game.Content.Patch(ExpansionContent.Items, "ITEM_ULTRA_BALL", row => row.SetShopCriterion(ShopProgress.Badges(game, 4)));
/// </code>
/// </example>
public static class ShopCriteria
{
    /// <summary>The prototype of <c>ItemInfo.shopCriteriaFunc</c>: <c>bool32 (*)(enum Item)</c>.</summary>
    public const string Signature = "u32(u32)";

    /// <summary>
    /// Sets the item's <c>shopCriteriaFunc</c> through the content registry's typed callbacks: the game calls
    /// <paramref name="criterion"/> when a normal mart builds its stock. An item without a criterion is always stocked.
    /// </summary>
    /// <exception cref="ArgumentException">The build's measured prototype is not <see cref="Signature"/>.</exception>
    public static IRowWriter SetShopCriterion(this IRowWriter row, ShopCriterion criterion)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(criterion);
        return row.SetFunction("shopCriteriaFunc", Signature, call => criterion(call.Context, call[0]) ? 1u : 0u);
    }
}

/// <summary>Criteria from the player's progress, read live through the game's <c>FlagGet</c> and <c>VarGet</c> when the shop stocks.</summary>
public static class ShopProgress
{
    /// <summary>Stocked once the player has at least <paramref name="count"/> badges (<c>FLAG_BADGE01_GET</c> onwards, <c>NUM_BADGES</c> of them).</summary>
    public static ShopCriterion Badges(ExpansionGame game, int count)
    {
        ArgumentNullException.ThrowIfNull(game);
        int badges = checked((int)game.Layout.Constant("NUM_BADGES"));
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, badges);
        uint first = game.Flags.IdOf("FLAG_BADGE01_GET");
        return (context, _) =>
        {
            int owned = 0;
            for (int i = 0; i < badges && owned < count; i++)
                if (game.Flags.Get(context, first + (uint)i)) owned++;
            return owned >= count;
        };
    }

    /// <summary>Stocked while the flag is set.</summary>
    public static ShopCriterion Flag(ExpansionGame game, string flag)
    {
        ArgumentNullException.ThrowIfNull(game);
        uint id = game.Flags.IdOf(flag);
        return (context, _) => game.Flags.Get(context, id);
    }

    /// <summary>Stocked while the var holds at least <paramref name="atLeast"/>.</summary>
    public static ShopCriterion Var(ExpansionGame game, string var, uint atLeast)
    {
        ArgumentNullException.ThrowIfNull(game);
        uint id = game.Vars.IdOf(var);
        return (context, _) => game.Vars.Get(context, id) >= atLeast;
    }

    /// <summary>Stocked when every criterion holds (checked in order; later ones are not asked once one fails).</summary>
    public static ShopCriterion All(params ShopCriterion[] criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ShopCriterion[] all = [.. criteria];
        if (all.Length == 0 || all.Any(c => c is null)) throw new ArgumentException("Give at least one criterion, none null.", nameof(criteria));
        return (context, item) => all.All(c => c(context, item));
    }
}

/// <summary>What a shop sells: a list the game has, or a list of your own.</summary>
public abstract record ShopList
{
    private ShopList()
    {
    }

    /// <summary>The game's general mart list, <c>Pokemart_DefaultItemList</c> (what <c>pokemart</c> with no list opens).</summary>
    public static ShopList Default { get; } = new NativeList("Pokemart_DefaultItemList");

    /// <summary>A mart list the game has, by its symbol (one of the build's <c>.4byte</c> item lists ending in <c>ITEM_NONE</c>).</summary>
    public static ShopList Native(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        return new NativeList(symbol);
    }

    /// <summary>Your own list, in this order: base items by name (<c>ITEM_POTION</c>) or number, added items by key.</summary>
    public static ShopList Custom(params ContentRef[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length == 0) throw new ArgumentException("A shop needs at least one item.", nameof(items));
        return new CustomList([.. items]);
    }

    internal sealed record NativeList(string Symbol) : ShopList;

    internal sealed record CustomList(IReadOnlyList<ContentRef> Items) : ShopList;
}

/// <summary>A shop of your mod: its list, and purchase prices that apply only in it.</summary>
public sealed record ShopDefinition
{
    /// <summary>What it sells. Items with a <see cref="ShopCriterion"/> are stocked only while it holds.</summary>
    public required ShopList Items { get; init; }

    /// <summary>
    /// Purchase prices in this shop only, by item. They apply while this shop's Buy menu runs: the price in the list, the
    /// quantity total and the money taken all use them, after the game's PokéNews discount as for any price. Selling, other
    /// shops and <c>ItemInfo.price</c> are unchanged; change <c>ItemInfo.price</c> through the content registry to price an item
    /// everywhere (every shop, and its sell price, which is half of it).
    /// </summary>
    public IReadOnlyDictionary<ContentRef, uint> BuyPrices { get; init; } = new Dictionary<ContentRef, uint>();
}

/// <summary>Where a shop request is.</summary>
public enum ShopRequestState
{
    /// <summary>Waiting for an idle overworld moment.</summary>
    Queued,

    /// <summary>The shop's script runs: the shop is open (its Buy and Sell menus included) until the player quits it.</summary>
    Active,

    /// <summary>The player quit the shop and the game resumed the script after <c>pokemart</c>.</summary>
    Completed,

    /// <summary>Cancelled before it opened, or dropped when the game or the mods were reset.</summary>
    Cancelled,

    /// <summary>It could not start; see <see cref="ShopRequest.Failure"/>.</summary>
    Faulted,
}

/// <summary>One request to open a shop (<see cref="GameShops.Request"/>). Queued is not completed.</summary>
public sealed class ShopRequest
{
    private readonly Lock _sync = new();
    private ShopRequestState _state = ShopRequestState.Queued;
    private Exception? _failure;

    internal ShopRequest(ContentKey shop) => Shop = shop;

    /// <summary>The content key of the mod's shop the request opens.</summary>
    public ContentKey Shop { get; }

    /// <summary>Where it is.</summary>
    public ShopRequestState State { get { lock (_sync) return _state; } }

    /// <summary>Why it faulted.</summary>
    public Exception? Failure { get { lock (_sync) return _failure; } }

    /// <summary>Cancels a queued request. An open shop closes only through its own Quit (or B), as the game's shops do.</summary>
    public bool Cancel()
    {
        lock (_sync)
        {
            if (_state != ShopRequestState.Queued) return false;
            _state = ShopRequestState.Cancelled;
            return true;
        }
    }

    internal bool Start()
    {
        lock (_sync)
        {
            if (_state != ShopRequestState.Queued) return false;
            _state = ShopRequestState.Active;
            return true;
        }
    }

    internal void Finish(ShopRequestState state, Exception? failure = null)
    {
        lock (_sync) { _state = state; _failure = failure; }
    }
}

/// <summary>
/// Shops of your mod, opened through the game's own script and shop: each shop is a script defined while your mod
/// loads (<c>lockall</c>, <c>pokemart</c> with its list, a native completion call, <c>releaseall</c>, <c>end</c>), started at an
/// idle overworld moment. The game's mart does the rest: Buy and Sell, the dynamic stock filter (<see cref="ShopCriteria"/>), the
/// money and bag checks, the purchase and the Quit that resumes the script. Normal marts only; decoration shops
/// (<c>pokemartdecoration</c>) have no criteria and are not offered here.
/// </summary>
public sealed class GameShops
{
    private const string ClosedNative = "shops:closed";

    private readonly ExpansionGame _game;
    private readonly Lock _sync = new();
    private readonly Dictionary<ContentKey, ShopDefinition> _shops = [];
    private HashSet<ShopRequest> _requests => _inFlight.Current.Requests;
    private readonly Dictionary<ContentKey, IReadOnlyDictionary<uint, uint>> _prices = [];
    private Scripts.ScriptNative? _closed;
    private bool _priceHook;
    private ref ShopRequest? _active => ref _inFlight.Current.Active;

    // What the feature has in flight belongs to the game that asked: each game's requests run on its thread and end with
    // its reset
    private readonly PerMachine<InFlight> _inFlight = new();

    private sealed class InFlight
    {
        internal readonly HashSet<ShopRequest> Requests = [];
        internal ShopRequest? Active;
    }

    private uint _initBuyMenu, _buyMenu, _callback2;

    /// <summary>The script commands, shop functions and globals shops use.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ScrCmd_pokemart", "CreatePokemartMenu(ptr)->void", "TryBuildDynamicShopItemList", "GetItemPrice(u32)->u32",
            "CB2_InitBuyMenu", "CB2_BuyMenu", "ScriptContext_SetupScript"],
        symbols: ["gMain", "Pokemart_DefaultItemList"],
        fields: ["ItemInfo.price:u32"]);

    internal GameShops(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "shops");
        game.RequireCapability(Capabilities.FieldBoundary);
        game.Mod.Resetting += Reset;
    }

    /// <summary>
    /// Defines a shop of your mod, <c>your-mod-id:name</c>, and the script that opens it. Define it while your mod loads: the
    /// script and a custom list are placed as the game starts and stay for the session.
    /// </summary>
    /// <returns>Its key, for <see cref="Request"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A buy price is 0.</exception>
    /// <exception cref="InvalidOperationException">The game has started, or your mod defines this name already.</exception>
    public ContentKey Define(string name, ShopDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Items);
        ArgumentNullException.ThrowIfNull(definition.BuyPrices);
        foreach (var (item, price) in definition.BuyPrices)
            if (price == 0) throw new ArgumentOutOfRangeException(nameof(definition), $"The buy price of {item} is 0; a shop price is at least 1.");

        Scripts.ScriptNative closed;
        lock (_sync)
        {
            closed = _closed ??= _game.Scripts.Native(ClosedNative, call => Closed());
            if (definition.BuyPrices.Count > 0 && !_priceHook)
            {
                _initBuyMenu = _game.Symbols.Address("CB2_InitBuyMenu");
                _buyMenu = _game.Symbols.Address("CB2_BuyMenu");
                _callback2 = _game.Symbols.Address("gMain") + (uint)_game.Layout.Struct("Main")["callback2"].Offset;
                _game.Functions.Wrap("GetItemPrice", OnGetItemPrice);
                _priceHook = true;
            }
        }

        var key = _game.Scripts.Define(name, script =>
        {
            script.LockAll();
            switch (definition.Items)
            {
                case ShopList.NativeList native: script.Pokemart(_game.Symbols.Address(native.Symbol)); break;
                case ShopList.CustomList custom: script.Pokemart(custom.Items); break;
                default: throw new ArgumentException("Unknown shop list.", nameof(definition));
            }

            script.CallNative(closed).ReleaseAll().End();
        });
        lock (_sync) _shops[key] = definition;
        return key;
    }

    /// <summary>
    /// Opens a shop of your mod at the next idle overworld moment (no script, menu or battle running, field controls free).
    /// Read <see cref="ShopRequest.State"/>: it is <see cref="ShopRequestState.Completed"/> once the player has quit the shop.
    /// </summary>
    /// <exception cref="KeyNotFoundException">Your mod defines no such shop.</exception>
    public ShopRequest Request(ContentKey shop)
    {
        lock (_sync)
        {
            if (!_shops.ContainsKey(shop)) throw new KeyNotFoundException($"{_game.Mod.Manifest.Id} defines no shop {shop}.");
        }

        var request = new ShopRequest(shop);
        lock (_sync) _requests.Add(request);
        try
        {
            _game.RunAtFieldBoundary(context => Open(context, request));
        }
        catch (Exception error)
        {
            request.Finish(ShopRequestState.Faulted, error);
            lock (_sync) _requests.Remove(request);
        }

        return request;
    }

    private void Open(GuestContext context, ShopRequest request)
    {
        if (!request.Start())
        {
            lock (_sync) _requests.Remove(request);
            return;
        }

        try
        {
            lock (_sync)
            {
                if (_active is not null) throw new InvalidOperationException("This mod already has a shop open.");
                _active = request;
                if (_priceHook && !_prices.ContainsKey(request.Shop)) _prices[request.Shop] = ResolvePrices(_shops[request.Shop]);
            }

            _game.Scripts.Run(context, request.Shop.ToString());
        }
        catch (Exception error)
        {
            request.Finish(ShopRequestState.Faulted, error);
            lock (_sync) { if (_active == request) _active = null; _requests.Remove(request); }
            throw; // A native fault keeps the runtime's containment; the shop is not half opened
        }
    }

    // callnative after pokemart: the game ran the shop's Quit (ScriptContext_Enable), which resumed this script
    private void Closed()
    {
        ShopRequest? request;
        lock (_sync) { request = _active; _active = null; }
        if (request is null) return;
        request.Finish(ShopRequestState.Completed);
        lock (_sync) _requests.Remove(request);
    }

    // GetItemPrice(item): the shop's list price, quantity total and charge all come from it while the Buy menu runs
    private void OnGetItemPrice(GuestContext context, Action next)
    {
        uint item = context.Argument(0);
        next();
        IReadOnlyDictionary<uint, uint>? prices;
        lock (_sync) prices = _active is { } active && _prices.TryGetValue(active.Shop, out var p) ? p : null;
        if (prices is null || !prices.TryGetValue(item, out uint price)) return;
        uint callback = Guest.Memory.Read32(_callback2) & ~1u;
        if (callback == (_initBuyMenu & ~1u) || callback == (_buyMenu & ~1u)) context.Result = price;
    }

    private IReadOnlyDictionary<uint, uint> ResolvePrices(ShopDefinition definition)
    {
        var registry = SdkHost.Registry;
        var prices = new Dictionary<uint, uint>();
        foreach (var (item, price) in definition.BuyPrices)
        {
            uint id = registry is not null ? registry.Resolve(ExpansionContent.Items, item)
                : item.Id ?? (item.BaseName is { } name ? (uint)_game.Ids.Items[name] : throw new KeyNotFoundException($"Shop item {item} is an added item, and this build composes no content."));
            prices[id] = price;
        }

        return prices;
    }

    private void Reset()
    {
        lock (_sync)
        {
            foreach (var request in _requests) request.Finish(ShopRequestState.Cancelled);
            _requests.Clear();
            _active = null;
        }
    }
}

public sealed partial class ExpansionGame
{
    private GameShops? _shops;

    /// <summary>Shops of your mod, opened through the game's own <c>pokemart</c> script command and mart.</summary>
    public GameShops Shops => CreateOnce(ref _shops, () => new GameShops(this));
}
