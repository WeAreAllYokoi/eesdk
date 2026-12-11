# SymbolLookup

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Symbols`.

What looking up a name in the game found.

## `SymbolLookup`

```csharp
public enum SymbolLookup
```

What a name lookup in the game found. See [`IGameSurface`](IGameSurface.md).

| Value | Number | Meaning |
|---|---|---|
| `Found` | 0 | Exactly one symbol has the name. |
| `Missing` | 1 | No symbol has the name. |
| `Ambiguous` | 2 | More than one symbol of the build has the name, such as static symbols of several files, or the name is one the recompiler made unique by adding the symbol's address. Neither picks out one symbol for certain. |
