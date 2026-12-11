A mod can open shops of its own, with their own stock and prices, through the game's own mart: Buy and Sell, the money
and bag checks and the purchase all work as in any Poké Mart. It can also set rules for when the game's marts stock an
item, such as only after the fourth badge. Shops are [`game.Shops`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md#gameshops); stock rules are
[`ShopCriteria`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md#shopcriteria) and [`ShopProgress`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md#shopprogress).

## Define a shop

While your mod loads, give the shop a list and, if you like, prices of its own:

```csharp
var shop = game.Shops.Define("ball-stand", new ShopDefinition
{
    Items = ShopList.Custom("ITEM_POKE_BALL", "ITEM_GREAT_BALL", "ITEM_ULTRA_BALL"),
    BuyPrices = new Dictionary<ContentRef, uint> { ["ITEM_ULTRA_BALL"] = 800 },
});
```

The [list](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md#shoplist) is one of your own, made with `Custom`, which can include items mods add;
the game's general mart list, `Default`; or another of the game's lists by symbol, `Native`. Items without a price of
yours sell at their usual price.

Only normal marts are offered, not the decoration shops.

## Open it

[`Request`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md#gameshopsrequestcontentkey) opens the shop at the next idle moment, from any thread:

```csharp
var request = game.Shops.Request(shop);
```

To open it when the player talks to someone, call `Request` from a script function on that person's script; see
[event scripts](Event-scripts#call-c-from-a-script). Your buy prices apply only to a shop opened through `Request`.

## Decide when the game's marts stock an item

A stock rule belongs to the item, so every normal mart that lists it asks the same rule each time its Buy menu opens.
Set it on the item's row as [content](Content):

```csharp
game.Content.Patch(ExpansionContent.Items, "ITEM_ULTRA_BALL", row => row.SetShopCriterion(ShopProgress.Badges(game, 4)));
```

[`ShopProgress`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md#shopprogress) has ready-made rules from the player's progress: badges, a flag, a
var, and `All` to combine them. An item without a rule is always stocked.
