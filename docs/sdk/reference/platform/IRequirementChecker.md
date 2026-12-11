# IRequirementChecker

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Capabilities`.

Checks requirements against the running build: the functions, symbols, fields, constants and capabilities a
feature needs. A game SDK makes one with `IPluginContext.CreateRequirementChecker`.

## `IRequirementChecker`

```csharp
public interface IRequirementChecker
```

Checks requirements against the running build and the capabilities registered for it. The host makes it.

### `IRequirementChecker.Evaluate(Requirements)`

```csharp
CompatibilityResult Evaluate(Requirements requirements)
```

Checks `requirements`.

| Parameter | Type | Meaning |
|---|---|---|
| `requirements` | `Requirements` | What to check. |

**Returns:** Whether they hold, and every one that doesn't.

**Warnings.** Throws `FormatException`: an item is malformed; the message names it.

### `IRequirementChecker.Check(string)`

```csharp
CompatibilityResult Check(string capability)
```

Checks one capability expression (`sdk.party`, `a|b`, `recomp:^0.1.0`).

| Parameter | Type | Meaning |
|---|---|---|
| `capability` | `string` | The expression. |

**Returns:** Whether it holds, and why not.

### `IRequirementChecker.Require(Requirements, string)`

```csharp
void Require(Requirements requirements, string what)
```

Checks requirements and throws unless every one holds, for a feature before it hooks anything.

| Parameter | Type | Meaning |
|---|---|---|
| `requirements` | `Requirements` | What the feature needs. |
| `what` | `string` | The feature, for the message. |

**Warnings.** Throws `InvalidOperationException`: a requirement does not hold, or can't be checked because the build has no descriptor; the message names every one. Throws `FormatException`: an item is malformed; the message names it.
