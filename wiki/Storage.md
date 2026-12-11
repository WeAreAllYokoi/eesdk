The PC boxes hold the Pokémon the player isn't carrying. A mod can read and edit the Pokémon in them, and deposit,
withdraw, move and release them, following the storage screen's own rules, through
[`game.Storage`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestorage).

## Read and edit a stored Pokémon

[`Read`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestoragereadint-int) decodes the Pokémon at a box and position, numbered from 0:

```csharp
var mon = game.Storage.Read(box: 0, position: 0);
```

[`Edit`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestorageeditguestcontext-int-int-actionpokemonrecord) changes one from field-boundary
work, and writes it back the way the game stores it, with a new checksum. Changing its held item applies its held-item
form too. [`Boxes`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestorageboxes) and
[`PositionsPerBox`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestoragepositionsperbox) give the PC's size.

## Move Pokémon in and out

From field-boundary work:

```csharp
game.RunAtFieldBoundary(ctx =>
{
    var result = game.Storage.Deposit(ctx, partySlot: 1, box: 0);
    if (result != StorageResult.Done)
        mod.Log.Info($"Deposit refused: {result}");
});
```

- [`Deposit`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestoragedepositguestcontext-int-int-int) puts a party Pokémon in a box, at a
  position or wherever there's room.
- [`Withdraw`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestoragewithdrawguestcontext-int-int) takes one into the party.
- [`Move`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestoragemoveguestcontext-int-int-int-int) moves one between box positions.
- [`Release`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Storage.md#gamestoragereleaseguestcontext-int-int) releases one.

They follow the storage screen's rules, and say why when they refuse:

- Depositing and withdrawing heal the Pokémon, under `OW_PC_HEAL` `GEN_7` or older, and apply its deposit and withdraw
  forms.
- The party's last Pokémon that can battle, and a Pokémon holding mail, stay in the party.
- A release needs at least three usable Pokémon across the party and boxes, and keeps the last one that knows a move the
  current map needs.

The game refuses all of them while the storage screen is open, since the screen holds its own copies of the Pokémon.

To make a new Pokémon to store, see [creating Pokémon](Creating-Pokémon). For the party, see
[world state](World-state#the-party).
