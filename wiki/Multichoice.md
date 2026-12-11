A multichoice menu is the game's list of choices in a box, such as "Yes / No" or a list of places to go. Emerald
Expansion has a dynamic one, whose options are built as the game runs, shown by the `dynmultipush` and `dynmultistack`
script commands. A mod opens one from C#, with options of its own, through
[`game.Multichoice`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#gamemultichoice).

## Open a menu

Prepare once while your mod loads, then open menus whenever you need them:

```csharp
// While the mod loads
game.Multichoice.Prepare();

// Later, from any thread
var request = game.Multichoice.Open(new MultichoiceMenu(
[
    new MultichoiceOption("Red", 1),
    new MultichoiceOption("Blue", 2),
    new MultichoiceOption("Yellow", 3),
])
{
    Closed = e => mod.Log.Info($"The cursor was on {e.HighlightedId}."),
});
```

[`Prepare`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#gamemultichoiceprepare) defines your mod's runner script and checks the build has
what menus need. [`Open`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#gamemultichoiceopenmultichoicemenu) waits for an idle field, and
for any other mod's menu to close, then locks the player, shows the menu and releases the player when it closes. Only
one menu is open at a time, across all mods.

## Read the choice

The request tells you how the menu ended. When the player chose an option, its
[`SelectedId`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#multichoicerequestselectedid) is the option's ID; when they cancelled or the
menu couldn't open, it's `null`, and [`State`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#multichoicerequeststate) says which.

## Shape the menu

A [`MultichoiceMenu`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#multichoicemenu) sets more than its options:

- where it sits, `Left` and `Top`, and how many options show at once, `MaxVisible`;
- whether B cancels it, `AllowCancel`, and which option the cursor starts on, `InitialId`;
- a `Preview` shown beside the menu for the option under the cursor;
- `Opened`, `SelectionChanged` and `Closed`, called on the game thread as the menu opens, moves and closes.

An option's label is text of yours, or one of the game's own texts
([`FromGameText`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#multichoiceoptionfromgametextuint-int)). Labels must fit the game's buffer,
[`MaxLabelBytes`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#multichoicemenumaxlabelbytes), and a menu has at most
[`MaxOptions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Multichoice.md#multichoicemenumaxoptions) options.

To offer a menu inside one of your own scripts instead, see [event scripts](Event-scripts).
