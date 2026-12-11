# ILinkSessionSource

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Link`.

The host's link play session, as mods see it. An Emerald Expansion mod reaches it through
[`ExpansionLink`](../Link.md).

## `ILinkSessionSource`

```csharp
public interface ILinkSessionSource
```

The host's link play session, as mods see it: its state, its changes, and a way to end it. A host provides one as a
service; the mods of a game with an SDK reach it through that SDK.

The session is the host's link port, not the game's link workflow. `Linked` means the other seats answered, not that the
games have started a trade or a battle; those are the game's own, and an SDK reports them from the game's functions.

### `ILinkSessionSource.RequestEnd(string)`

```csharp
bool RequestEnd(string reason)
```

Asks the host to end the session. At the end of the current frame, it unplugs the game's link port, as pulling the
cable or switching off the adapter would. The game then shows its own link error, and so do the other seats' games;
there's no resuming. This saves nothing for the player: the game saves only where its own link workflow does.

| Parameter | Type | Meaning |
|---|---|---|
| `reason` | `string` | Why, for the log and [`Detail`](LinkSessionInfo.md#linksessioninfodetail). |

**Returns:** `false` when there's no session to end: none, or one already lost or ended.

### `ILinkSessionSource.Current`

```csharp
LinkSessionInfo Current { get; }
```

The session now. See [`LinkSessionInfo`](LinkSessionInfo.md).

Read-only.

### `ILinkSessionSource.Changed`

```csharp
event Action<LinkSessionInfo>? Changed
```

The session changed.

**When it fires:** on the thread that changed it: the host's own, or the game's thread for a request. Keep the handler
short, and don't call game functions from it.
