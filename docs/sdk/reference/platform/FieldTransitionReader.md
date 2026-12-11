# FieldTransitionReader

Assembly: `ADMG101.Gen3`. Namespace: `ADMG101.Gen3Field`.

Reads the overworld's transitions and the menus on screen. Get it from
[`FieldPresentation.Transitions`](FieldPresentation.md#fieldpresentationtransitions).

## `FieldTransitionReader`

```csharp
public sealed class FieldTransitionReader
```

Reads the field's transition and menu state. `gMain` and `SaveBlock1` come from the descriptor. `PaletteFadeControl`,
`Task` and `Window` come from it when it measures them, and otherwise from offsets pinned to the source, checked on each
read: the fade's coefficients must be 0 to 16, a task's `isActive` 0 or 1, and a window's background 0 to 3 or `0xFF`.

`Task` is the same in every Gen III decompilation, and `Window` in all but Ruby and Sapphire, which have none.
`PaletteFadeControl` is pinned only for the Expansion, whose fade differs from the retail games', so a retail build's
fade needs its descriptor.

### `FieldTransitionReader.Read()`

```csharp
public FieldTransitionState Read()
```

The transition and menu state now, read from memory without calling the game.

**Returns:** the state, which lists what couldn't be read in its `Issues`.

### `FieldTransitionReader.LayoutSources`

```csharp
public IReadOnlyDictionary<string, string> LayoutSources { get; }
```

Where each struct's offsets come from, by struct name.

Read-only.
