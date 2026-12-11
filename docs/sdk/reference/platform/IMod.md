# IMod

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

Your mod's entry point, which you implement. See [mod lifecycle](https://github.com/WeAreAllYokoi/eesdk/wiki/Mod-lifecycle) for when it runs.

## `IMod`

```csharp
public interface IMod
```

Your mod's entry point. Your mod's assembly needs exactly one public class that implements it, with a constructor that
takes no arguments. The host makes one, and calls [`Load`](#imodloadmod).

**Example:**

```csharp
public sealed class MyMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        game.Functions.Hook("FlagSet", ctx => mod.Log.Info($"FlagSet(0x{ctx.Argument(0):X})"));
    }
}
```

### `IMod.Load(Mod)`

```csharp
void Load(Mod mod)
```

Sets your mod up. The host calls it once before the game starts, after every mod yours depends on has loaded. It's
where you attach to the game, install hooks and declare definitions. If it throws, everything your mod did in it is
taken back, and the native host doesn't start the game.

| Parameter | Type | Meaning |
|---|---|---|
| `mod` | `Mod` | Your mod. See [`Mod`](Mod.md). |

**Warnings.** A second public class that implements `IMod`, or one without a constructor that takes no arguments, fails
the mod's load before `Load` is called.
