Emerald Expansion has a screen for typing a code, like a password, that a script opens with `special EnterCode`. A mod
registers the codes the player can type and what each one does, through
[`game.Codes`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Codes.md#gamecodes). The SDK checks what the player typed against every mod's codes.

## Register a code and a place to enter it

```csharp
// While the mod loads
uint reward = game.Vars.Reserve("VAR_UNUSED_0x404E");
game.Codes.Register("bonus", new CodeDefinition("RARECANDY") { OneTime = true },
    redemption => game.Vars.Set(redemption.Context, reward, 1));

game.Scripts.Define("code-desk", s => game.Codes.EnterCode(s.Lock())
    .GotoIf("VAR_RESULT", Comparison.Equal, (int)CodeResult.Matched, s.Label("ok"))
    .MsgBox("Nothing happened.").Release().End()
    .Mark(s.Label("ok")).MsgBox("The code worked!").Release().End());
```

1. [`Register`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Codes.md#gamecodesregisterstring-codedefinition-actioncoderedemption) gives the code and
   the handler that runs when the player enters it. The handler runs on the game thread, with a context for game calls.
2. [`EnterCode`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Codes.md#gamecodesentercodescriptbuilder) writes the commands that open the code screen and
   check what was typed into a script. Give that script to an object on a map, as in [event scripts](Event-scripts).
3. The script then reads the [`CodeResult`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Codes.md#coderesult) from `VAR_RESULT`: `Matched`, `NoMatch`, or
   `AlreadyRedeemed` for a one-time code the save has already used.

## What a code can be

A code is up to 11 characters the code screen's keyboard has: letters, digits, the space and some punctuation, not
starting or ending with a space ([`CodeDefinition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Codes.md#codedefinition)). Case matters unless you set
`CaseSensitive = false`.

A `OneTime` code works once per save. The SDK remembers it in your mod's [save data](Save-data), so
each save file can redeem it once.

## After a soft reset

Registered codes stay through a soft reset, because mods don't load again after a reset. A code entry you asked for
with `RequestEntry` that hasn't finished ends as `Cancelled`.
