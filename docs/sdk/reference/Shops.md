# Shops.cs

Source: `src/EmeraldExpansion.Sdk/Shops.cs`. Namespace: `EmeraldExpansion.Sdk`.

Shops of your mod, opened through the game's own mart, and rules for when the game's marts stock an item. Get the shops
from [`ExpansionGame.Shops`](#expansiongameshops). The stock rules are [`ShopCriteria`](#shopcriteria) and
[`ShopProgress`](#shopprogress), which need no service.

### `ExpansionGame.Shops`

```csharp
public GameShops Shops { get; }
```

Your mod's shops. See [`GameShops`](#gameshops).

Read-only.

**Warnings.** Getting it checks [`GameShops.Requirements`](#gameshopsrequirements) and the field boundary, until a
check passes. It throws `InvalidOperationException` naming whatever the build lacks, and `NotSupportedException` if the
field boundary needs the build's API descriptor and there's none.

## `GameShops`

```csharp
public sealed class GameShops
```

Shops of your mod. Each shop is a script of your mod that locks the field, runs `pokemart` with the shop's list, tells
the SDK the shop has closed, and releases the field. The game's mart does the rest: Buy and Sell, the stock rules, the
money and bag checks, the purchase, and the Quit that ends the shop.

They're normal marts only. Decoration shops (`pokemartdecoration`) don't use stock rules and aren't offered.

**Example:**

```csharp
// While the mod loads
var shop = game.Shops.Define("ball-stand", new ShopDefinition
{
    Items = ShopList.Custom("ITEM_POKE_BALL", "ITEM_GREAT_BALL", "ITEM_ULTRA_BALL"),
    BuyPrices = new Dictionary<ContentRef, uint> { ["ITEM_ULTRA_BALL"] = 800 },
});

// Later, from any thread
var request = game.Shops.Request(shop);
```

### `GameShops.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What shops need from the build: `ScrCmd_pokemart`, `CreatePokemartMenu`, `TryBuildDynamicShopItemList`,
`GetItemPrice`, `CB2_InitBuyMenu`, `CB2_BuyMenu` and `ScriptContext_SetupScript`; the symbols `gMain` and
`Pokemart_DefaultItemList`; and the field `ItemInfo.price`. They're checked when you get
[`ExpansionGame.Shops`](#expansiongameshops).

Read-only.

### `GameShops.Define(string, ShopDefinition)`

```csharp
public ContentKey Define(string name, ShopDefinition definition)
```

Defines a shop of your mod and the script that opens it, keyed `your-mod-id:name`. Define it while your mod loads: the
script and a custom list are placed as the game starts, and stay until the game closes. The script is defined through
[`GameScripts.Define`](Scripts/GameScripts.md#gamescriptsdefinestring-actionscriptbuilder), with its rules for names.

| Parameter | Type | Meaning |
|---|---|---|
| `name` | `string` | The shop's name. |
| `definition` | `ShopDefinition` | What it sells and its prices. See [`ShopDefinition`](#shopdefinition). |

**Returns:** the shop's key, for [`Request`](#gameshopsrequestcontentkey).

**Warnings.**

- Throws `ArgumentNullException` if `definition`, its `Items` or its `BuyPrices` is null, and
  `ArgumentOutOfRangeException` if a buy price is 0.
- Throws `InvalidOperationException` once the game has started, or if your mod already defines this name.
- Throws `ArgumentException` for a native list whose symbol the build doesn't have, or has more than once.

### `GameShops.Request(ContentKey)`

```csharp
public ShopRequest Request(ContentKey shop)
```

Opens a shop of your mod at the next idle field boundary, by starting its script. You can call this from any thread.

The shop's buy prices apply only to a shop opened this way. The shop's script can also be given to an object or called
from another script, and then the mart opens with the shop's list, but at the items' usual prices.

| Parameter | Type | Meaning |
|---|---|---|
| `shop` | `ContentKey` | The shop, from [`Define`](#gameshopsdefinestring-shopdefinition). |

**Returns:** the request, `Queued`. See [`ShopRequest`](#shoprequest).

**Warnings.** Throws `KeyNotFoundException` if your mod defines no such shop. Inside the field boundary work, which is
blamed on your mod, the request is marked `Faulted` and the error thrown again when:

- your mod's previous shop hasn't told the SDK it closed;
- a buy price names an item that can't be resolved: a name or key the content registry doesn't know, a name the build
  lacks, or an added item on a build that composes no content (`KeyNotFoundException`);
- or the script can't start.

## `ShopCriteria`

```csharp
public static class ShopCriteria
```

Stock rules for items. A rule belongs to the item, as the game's own `ItemInfo.shopCriteriaFunc` does, so every normal
mart that lists the item asks the same rule. Set it while composing content, on the item's row. See
[ExpansionContent](Content/ExpansionContent.md).

The game asks the rule each time a normal mart's Buy menu opens, for each item in its list. An item without a rule is
always stocked.

**Example:**

```csharp
game.Content.Patch(ExpansionContent.Items, "ITEM_ULTRA_BALL", row => row.SetShopCriterion(ShopProgress.Badges(game, 4)));
```

### `ShopCriteria.Signature`

```csharp
public const string Signature = "u32(u32)"
```

The prototype of `ItemInfo.shopCriteriaFunc`: `bool32 (*)(enum Item)`.

### `ShopCriteria.SetShopCriterion(IRowWriter, ShopCriterion)`

```csharp
public static IRowWriter SetShopCriterion(this IRowWriter row, ShopCriterion criterion)
```

Sets an item row's stock rule.

| Parameter | Type | Meaning |
|---|---|---|
| `row` | `IRowWriter` | The item's row. |
| `criterion` | `ShopCriterion` | The rule. See [`ShopCriterion`](#shopcriterion). |

**Returns:** `row`, for more changes.

**Warnings.** Throws `ArgumentNullException` if `row` or `criterion` is null, `NotSupportedException` if the build's
descriptor doesn't measure the member's prototype, and `ArgumentException` if the prototype isn't
[`Signature`](#shopcriteriasignature).

## `ShopCriterion`

```csharp
public delegate bool ShopCriterion(GuestContext context, uint item)
```

A stock rule: whether an item is stocked now. The game calls it on the game thread when a normal mart's Buy menu
opens, so read live state through `context`. If it throws, the game stops, and the mod that set the rule is named.

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game's call, for reading flags, vars and other state. |
| `item` | `uint` | The item being stocked. |

**Returns:** `true` to stock it.

## `ShopDefinition`

```csharp
public sealed record ShopDefinition
```

A shop of your mod: what it sells, and prices that apply only in it.

### `ShopDefinition.Items`

```csharp
public required ShopList Items { get; init; }
```

What it sells. See [`ShopList`](#shoplist). Items with a [stock rule](#shopcriteria) are listed only while the rule
holds.

Set when the object is created (`init`), read-only after that. Required.

### `ShopDefinition.BuyPrices`

```csharp
public IReadOnlyDictionary<ContentRef, uint> BuyPrices { get; init; }
```

Buy prices in this shop only, by item, each at least 1. They apply while the shop's Buy menu runs: the price in the
list, the total for a quantity, and the money taken. The game's PokéNews discount applies after them, as to any price.

Selling, other shops and `ItemInfo.price` don't change. To price an item everywhere, change `ItemInfo.price` while
composing content; the sell price is half of it.

Set when the object is created (`init`), read-only after that.

**Default:** empty.

## `ShopList`

```csharp
public abstract record ShopList
```

What a shop sells: a list the game has, or a list of your own. Make one with [`Default`](#shoplistdefault),
[`Native`](#shoplistnativestring) or [`Custom`](#shoplistcustomcontentref).

### `ShopList.Default`

```csharp
public static ShopList Default { get; }
```

The game's general mart list, `Pokemart_DefaultItemList`.

Read-only.

### `ShopList.Native(string)`

```csharp
public static ShopList Native(string symbol)
```

A mart list the game has, by its symbol: one of the build's item lists, each a 4-byte item ID, ending in `ITEM_NONE`.
The symbol is looked up when you define the shop.

| Parameter | Type | Meaning |
|---|---|---|
| `symbol` | `string` | The list's symbol. |

**Returns:** the list.

**Warnings.** Throws `ArgumentNullException` if `symbol` is null, and `ArgumentException` if it's empty or white space.

### `ShopList.Custom(ContentRef[])`

```csharp
public static ShopList Custom(params ContentRef[] items)
```

A list of your own, in this order: the build's items by name, such as `ITEM_POTION`, or by number, and added items by
key. Added items get their IDs when the scripts are placed.

| Parameter | Type | Meaning |
|---|---|---|
| `items` | `ContentRef[]` | The items. |

**Returns:** the list.

**Warnings.** Throws `ArgumentNullException` if `items` is null, and `ArgumentException` if it's empty.

## `ShopProgress`

```csharp
public static class ShopProgress
```

Ready-made stock rules from the player's progress, read live when the mart stocks. The flag and var names are looked
up when you make the rule. See [`FlagVarStore.IdOf`](Flags/FlagsAndVars.md#flagvarstoreidofstring) for what that
throws.

### `ShopProgress.Badges(ExpansionGame, int)`

```csharp
public static ShopCriterion Badges(ExpansionGame game, int count)
```

Stocked once the player has at least `count` badges, counted from `FLAG_BADGE01_GET` over the build's `NUM_BADGES`
flags. A count of 0 is always stocked.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | Your mod's game. |
| `count` | `int` | The badges needed, from 0 to `NUM_BADGES`. |

**Returns:** the rule.

**Warnings.** Throws `ArgumentNullException` if `game` is null, and `ArgumentOutOfRangeException` for a count outside
that range.

### `ShopProgress.Flag(ExpansionGame, string)`

```csharp
public static ShopCriterion Flag(ExpansionGame game, string flag)
```

Stocked while a flag is set.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | Your mod's game. |
| `flag` | `string` | The flag's name, such as `FLAG_RECEIVED_POKENAV`. |

**Returns:** the rule.

**Warnings.** Throws `ArgumentNullException` if `game` is null.

### `ShopProgress.Var(ExpansionGame, string, uint)`

```csharp
public static ShopCriterion Var(ExpansionGame game, string var, uint atLeast)
```

Stocked while a var holds at least a value.

| Parameter | Type | Meaning |
|---|---|---|
| `game` | `ExpansionGame` | Your mod's game. |
| `var` | `string` | The var's name. |
| `atLeast` | `uint` | The lowest value that stocks the item. |

**Returns:** the rule.

**Warnings.** Throws `ArgumentNullException` if `game` is null.

### `ShopProgress.All(ShopCriterion[])`

```csharp
public static ShopCriterion All(params ShopCriterion[] criteria)
```

Stocked when every rule holds. They're asked in order, and the rest aren't asked once one fails.

| Parameter | Type | Meaning |
|---|---|---|
| `criteria` | `ShopCriterion[]` | The rules. |

**Returns:** the rule.

**Warnings.** Throws `ArgumentNullException` if `criteria` is null, and `ArgumentException` if it's empty or holds a
null.

## `ShopRequest`

```csharp
public sealed class ShopRequest
```

A request to open a shop, as [`GameShops.Request`](#gameshopsrequestcontentkey) returns it. Every property reads its
current state, from any thread.

### `ShopRequest.Shop`

```csharp
public ContentKey Shop { get; }
```

The shop.

Read-only.

### `ShopRequest.State`

```csharp
public ShopRequestState State { get; }
```

Where the request is. See [`ShopRequestState`](#shoprequeststate-1).

Read-only.

### `ShopRequest.Failure`

```csharp
public Exception? Failure { get; }
```

For a `Faulted` request, what was thrown; otherwise `null`.

Read-only.

### `ShopRequest.Cancel()`

```csharp
public bool Cancel()
```

Withdraws the request while it's still waiting. An open shop closes only through the player's Quit, or B, as the
game's shops do.

**Returns:** `true` if it was `Queued` and is now `Cancelled`.

## `ShopRequestState`

```csharp
public enum ShopRequestState
```

Where a shop request is.

| Value | Number | Meaning |
|---|---|---|
| `Queued` | 0 | Waiting for an idle field boundary. |
| `Active` | 1 | The shop's script is running: the shop is open, Buy and Sell menus included, until the player quits it. |
| `Completed` | 2 | The player quit the shop, and the script went on after `pokemart`. |
| `Cancelled` | 3 | Withdrawn while waiting, or dropped by a game reset. |
| `Faulted` | 4 | It couldn't start. See [`Failure`](#shoprequestfailure). |
