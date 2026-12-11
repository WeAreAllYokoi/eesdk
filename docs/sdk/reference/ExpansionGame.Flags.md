# ExpansionGame.Flags.cs

Source: `src/EmeraldExpansion.Sdk/ExpansionGame.Flags.cs`. Namespace: `EmeraldExpansion.Sdk`.

Where a mod gets the game's flags and vars.

### `ExpansionGame.Flags`

```csharp
public ExpansionFlags Flags { get; }
```

The game's flags: checked reads and writes through its own `FlagGet`, `FlagSet` and `FlagClear`, reads of saved flags
from anywhere, what kind each ID is, and reservations of the free saved flags. See
[`ExpansionFlags`](Flags/FlagsAndVars.md#expansionflags).

Read-only.

**Warnings.** Getting it checks [`Capabilities.Flags`](Capabilities.md#capabilitiesflags), until a check passes. It
throws
`InvalidOperationException` if the build lacks something flags need, and `NotSupportedException` if the build has no
API descriptor.

### `ExpansionGame.Vars`

```csharp
public ExpansionVars Vars { get; }
```

The game's vars: checked reads and writes through its own `VarGet` and `VarSet`, reads of saved vars from anywhere,
what kind each ID is, and reservations of the free saved vars. See [`ExpansionVars`](Flags/FlagsAndVars.md#expansionvars).

Read-only.

**Warnings.** The same as for [`Flags`](#expansiongameflags): the check is the same capability.
