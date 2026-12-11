# LinkSessionState

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi.Link`.

Where a link play session stands.

## `LinkSessionState`

```csharp
public enum LinkSessionState
```

Where a link play session stands, as the host reports it to its launcher. See [`LinkSessionInfo`](LinkSessionInfo.md).

| Value | Number | Meaning |
|---|---|---|
| `None` | 0 | The game runs without link play: nothing is plugged into its link port. |
| `Connecting` | 1 | The host has its ticket and is connecting to the other seats. |
| `Linked` | 2 | A cable, wireless adapter or hosted stream is plugged in, and the other seats answered. |
| `Slow` | 3 | Linked, but the cable's measured latency keeps the game below full speed. Cable only. |
| `PeerLost` | 4 | The other side went away: an unplugged cable or a silent host. The game shows its own link error. |
| `Refused` | 5 | The session couldn't start, such as for a wrong ticket, other mods, or a link too slow; the game didn't start. |
| `Ended` | 6 | The session is over: this host unplugged its link, when asked to or because the game closed. |
