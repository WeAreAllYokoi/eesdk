# CapabilityDeclaration

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Capabilities`.

One capability a game SDK offers, by the id mods name in `requires.capabilities`, with what it needs from the
build. A [`CapabilitySet`](CapabilitySet.md) holds a game's.

## `CapabilityDeclaration`

```csharp
public sealed record CapabilityDeclaration
```

A feature a game SDK offers and what it needs from the running build.

### `CapabilityDeclaration(string, string, Requirements)`

```csharp
public CapabilityDeclaration(string Id, string Description, Requirements Requirements)
```

A feature a game SDK offers and what it needs from the running build.

| Parameter | Type | Meaning |
|---|---|---|
| `Id` | `string` | Its id in a mod's `requires.capabilities` (`sdk.events.battle`). |
| `Description` | `string` | What it is, for messages. |
| `Requirements` | `Requirements` | What it needs: functions with prototypes, symbols, fields, constants, other capabilities. |

### `CapabilityDeclaration.Id`

```csharp
public string Id { get; init; }
```

Its id in a mod's `requires.capabilities` (`sdk.events.battle`).

Set when the object is created (`init`), read-only after that.

### `CapabilityDeclaration.Description`

```csharp
public string Description { get; init; }
```

What it is, for messages.

Set when the object is created (`init`), read-only after that.

### `CapabilityDeclaration.Requirements`

```csharp
public Requirements Requirements { get; init; }
```

What it needs: functions with prototypes, symbols, fields, constants, other capabilities.

Set when the object is created (`init`), read-only after that.
