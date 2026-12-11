A mod can add options to the game's Start menu through [`game.StartMenu`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/StartMenu.md#gamestartmenu). The
menu closes when the player chooses one, and your code runs once the player can walk again.

## Add an option

Add it while your mod loads:

```csharp
game.Scripts.Define("quests", script => script
    .LockAll()
    .MsgBox("You have no quests yet.", MessageBox.Default)
    .ReleaseAll()
    .End());

game.StartMenu.Add("QUESTS", context => game.Scripts.Run(context, "quests"));
```

The label is game text. The game writes its own options in capitals, and about seven capitals fit.

## Show it only sometimes

[`Add`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/StartMenu.md#gamestartmenuaddstring-actionguestcontext) returns the option. Set
[`IsVisible`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/StartMenu.md#startmenuoptionisvisible) to hide or show it from the next time the menu opens:

```csharp
var quests = game.StartMenu.Add("QUESTS", context => game.Scripts.Run(context, "quests"));
quests.IsVisible = false;
```

## Where options go

Every mod's options are above SAVE, in the order the mods loaded. Nine options fit on the screen; with more, the menu
scrolls, with arrows that show there's more above or below.

Menus without SAVE, such as the Safari Zone's and a link's, stay the game's own.
