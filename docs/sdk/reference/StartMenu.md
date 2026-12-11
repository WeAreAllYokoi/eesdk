# StartMenu.cs

Source: `src/EmeraldExpansion.Sdk/StartMenu.cs`. Namespace: `EmeraldExpansion.Sdk`.

Options that mods add to the game's Start menu. Get them from [`ExpansionGame.StartMenu`](#expansiongamestartmenu). See the
[guide](https://github.com/WeAreAllYokoi/eesdk/wiki/Start-menu).

### `ExpansionGame.StartMenu`

```csharp
public GameStartMenu StartMenu { get; }
```

The Start menu. See [`GameStartMenu`](#gamestartmenu).

Read-only.

**Warnings.** Getting it checks [`GameStartMenu.Requirements`](#gamestartmenurequirements) and what
[`ExpansionGame.RunAtFieldBoundary`](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext) needs, until a check
passes, and throws `InvalidOperationException` naming whatever the build lacks.

## `GameStartMenu`

```csharp
public sealed class GameStartMenu
```

The game's Start menu, which mods add options to. They go above SAVE, in the order the mods loaded. Nine options fit on the
screen; with more, the menu scrolls. The menus without SAVE, such as the Safari Zone's, stay the game's own.

**Example:**

```csharp
game.StartMenu.Add("QUESTS", context => game.Scripts.Run(context, "quests"));
```

### `GameStartMenu.Requirements`

```csharp
public static Requirements Requirements { get; }
```

What added options need from the build: the game's Start menu functions, the variables and table they use, and the members
of `struct MenuAction`. They're checked when you get [`ExpansionGame.StartMenu`](#expansiongamestartmenu).

Read-only.

### `GameStartMenu.Add(string, Action<GuestContext>)`

```csharp
public StartMenuOption Add(string label, Action<GuestContext> chosen)
```

Adds an option to the Start menu. When the player chooses it, the menu closes, and `chosen` runs at the next moment the
field is idle, as work given to
[`ExpansionGame.RunAtFieldBoundary`](ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext) does. It shows from
the start; see [`StartMenuOption.IsVisible`](#startmenuoptionisvisible).

| Parameter | Type | Meaning |
|---|---|---|
| `label` | `string` | What the menu shows, in game text. Keep it to the menu's width, about seven capital letters: the SDK doesn't check it. Placeholders such as `{PLAYER}` aren't filled in. |
| `chosen` | `Action<GuestContext>` | What the option does. |

**Returns:** the option. See [`StartMenuOption`](#startmenuoption).

**Warnings.** Add options while your mod loads: once mods have finished loading, it throws `InvalidOperationException`.

## `StartMenuOption`

```csharp
public sealed class StartMenuOption
```

An option a mod added to the Start menu with
[`GameStartMenu.Add`](#gamestartmenuaddstring-actionguestcontext).

### `StartMenuOption.Label`

```csharp
public string Label { get; }
```

What the menu shows.

Read-only.

### `StartMenuOption.IsVisible`

```csharp
public bool IsVisible { get; set; }
```

Whether the menu shows the option, from the next time it opens. It's `true` at first. In a process that runs several games,
it's the same for all of them.

Read-write.
