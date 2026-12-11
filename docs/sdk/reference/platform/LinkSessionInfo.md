# LinkSessionInfo

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Link`.

One moment of a link play session. Get it from [`ILinkSessionSource.Current`](ILinkSessionSource.md#ilinksessionsourcecurrent).

## `LinkSessionInfo`

```csharp
public sealed record LinkSessionInfo
```

One moment of a link play session. Each property but [`State`](#linksessioninfostate) is `null` where the host doesn't
know it: with no session, or before the ticket is read.

### `LinkSessionInfo(LinkSessionState, string?, int?, int?, double?, string?)`

```csharp
public LinkSessionInfo(LinkSessionState State, string? Medium = null, int? Seat = null, int? Players = null, double? RoundTripMilliseconds = null, string? Detail = null)
```

Describes a moment. The host makes these.

| Parameter | Type | Meaning |
|---|---|---|
| `State` | `LinkSessionState` | Where the session stands. |
| `Medium` | `string?` | How the seats are linked. |
| `Seat` | `int?` | This host's seat. |
| `Players` | `int?` | How many seats. |
| `RoundTripMilliseconds` | `double?` | The cable's round trip. |
| `Detail` | `string?` | Why it ended, failed or was lost. |

**Default:** everything but `State` is `null`.

### `LinkSessionInfo.State`

```csharp
public LinkSessionState State { get; init; }
```

Where the session stands. See [`LinkSessionState`](LinkSessionState.md).

Set when the object is created (`init`), read-only after that.

### `LinkSessionInfo.Medium`

```csharp
public string? Medium { get; init; }
```

How the seats are linked: `cable`, `wireless` or `hosted`.

Set when the object is created (`init`), read-only after that.

### `LinkSessionInfo.Seat`

```csharp
public int? Seat { get; init; }
```

This host's player number; 0 is the parent, or leader.

Set when the object is created (`init`), read-only after that.

### `LinkSessionInfo.Players`

```csharp
public int? Players { get; init; }
```

How many seats the session has.

Set when the object is created (`init`), read-only after that.

### `LinkSessionInfo.RoundTripMilliseconds`

```csharp
public double? RoundTripMilliseconds { get; init; }
```

The cable's median round trip, in milliseconds, measured as it was plugged in.

Set when the object is created (`init`), read-only after that.

### `LinkSessionInfo.Detail`

```csharp
public string? Detail { get; init; }
```

Why the session ended, failed or was lost, in the host's words.

Set when the object is created (`init`), read-only after that.

### `LinkSessionInfo.None`

```csharp
public static LinkSessionInfo None { get; }
```

No link play: state `None`, and nothing else known.

Read-only.

### `LinkSessionInfo.IsActive`

```csharp
public bool IsActive { get; }
```

Whether the seats are linked now: the state is `Linked` or `Slow`. A session that's still connecting isn't active yet.

Read-only.
