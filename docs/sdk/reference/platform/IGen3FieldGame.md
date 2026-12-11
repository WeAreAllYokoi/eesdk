# IGen3FieldGame

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

What the field readers need of a running Gen III build. The Emerald Expansion SDK implements it for you.

## `IGen3FieldGame`

```csharp
public interface IGen3FieldGame
```

What the field readers need of a running Gen III build. A game SDK implements it over its own game object; a host for a
game without an SDK can use the platform's own.

### `IGen3FieldGame.Game`

```csharp
ModKey Game { get; }
```

The game's key, such as `game:emerald-expansion`, which the scene source reports and messages name.

Read-only.

### `IGen3FieldGame.Engine`

```csharp
Gen3Engine Engine { get; }
```

Which engine the build runs, where the readers differ.

Read-only.

### `IGen3FieldGame.Symbols`

```csharp
IGameSymbols Symbols { get; }
```

The build's symbols, found in the loaded game. See [`IGameSymbols`](IGameSymbols.md).

Read-only.

### `IGen3FieldGame.Descriptor`

```csharp
GameApiDescriptor Descriptor { get; }
```

The build's API descriptor: struct layouts, tables and constants under the decompilation's own names. A struct or
member it lacks makes the reader that needs it not ready, with the reason; it never throws. See
[`GameApiDescriptor`](GameApiDescriptor.md).

Read-only.

### `IGen3FieldGame.Names`

```csharp
Gen3Names Names { get; }
```

The game's own names for the structs and members the readers name as the Expansion does, and which of them the game
lacks.

Read-only.

### `IGen3FieldGame.SaveBlock1`

```csharp
Gen3SaveBlock1 SaveBlock1 { get; }
```

Where the build keeps SaveBlock1.

Read-only.

### `IGen3FieldGame.MapNames`

```csharp
Func<Gen3MapId, string?>? MapNames { get; }
```

The build's name for a map, such as `MAP_ROUTE101`, or `null` for one it doesn't name. With no function, the game has no
map names: maps are named by group and number, and any map the game's map groups hold is accepted.

Read-only.
