Emerald Expansion can show a name box above a message, saying who's talking. A mod adds names of its own for that box,
through [`game.Speakers`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Speakers.md#gamespeakers), and its scripts set them before a message.

## Add a speaker and use it

Define every speaker first, then the scripts that use them, all while your mod loads:

```csharp
var guide = game.Speakers.Define("guide", "GUIDE");

game.Scripts.Define("guide-hello", script => script
    .LockAll()
    .SetSpeaker(guide)
    .Message("Welcome to the island!")
    .WaitButtonPress()
    .ReleaseAll()
    .End());
```

[`Define`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Speakers.md#gamespeakersdefinestring-string) gives the name a key, `your-mod-id:guide`.
`SetSpeaker` in a script puts it in the name box for the messages that follow; see [event scripts](Event-scripts).
A message's own text can also start with the speaker's [`Code`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Speakers.md#speakercode).

## Define speakers before any script that uses one

Speakers get their IDs once, the first time any speaker's ID is read, and no mod can define a speaker after that. A
script that uses a speaker reads its ID when the script is defined. So:

- Define all your speakers before any of your scripts that use one, as above.
- Once any mod has defined a script that uses a speaker, mods that load after it can't define speakers: their
  `Define` throws. So two mods that both add speakers and use them in scripts can't run together. This is a limit of
  the SDK.

The IDs can change when the set of mods changes, so always use `Speaker.Id`, never a number.

Speakers and their IDs stay through a soft reset, because mods don't load again after a reset.

## Trainers' names

Trainers who walk up to the player can show their own names, from their trainer data, when the
`OW_NAME_BOX_NPC_TRAINER` option is on; see [configuration](Configuration). To hide the name box for a
while, bind `OW_FLAG_SUPPRESS_NAME_BOX` and set its flag ([feature bindings](Feature-bindings)).
