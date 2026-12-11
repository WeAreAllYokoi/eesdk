# GuestWrapper

Assembly: `ADMG101.Modding`. Namespace: `ADMG101.Modding`.

A wrapper on a game function, as [`GameFunctions.Wrap`](IGameFunctions.md#igamefunctionswrapstring-guestwrapper)
takes it.

## `GuestWrapper`

```csharp
public delegate void GuestWrapper(GuestContext context, Action next)
```

Code that runs in place of a function, and decides when the function runs, by calling `next`. Not calling it skips the
function and the wrappers inside yours. See [`GameFunctions.Wrap`](IGameFunctions.md#igamefunctionswrapstring-guestwrapper).

| Parameter | Type | Meaning |
|---|---|---|
| `context` | `GuestContext` | The game's registers while your wrapper runs. See [`GuestContext`](GuestContext.md). |
| `next` | `Action` | Runs the function, along with any wrappers inside yours. It throws `InvalidOperationException` while your wrapper has reserved stack. |
