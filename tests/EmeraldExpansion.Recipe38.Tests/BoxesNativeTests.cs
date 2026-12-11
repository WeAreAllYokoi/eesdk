using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // boxes: the Pokémon Box Link key item (item_use.c ItemUseOutOfBattle_PokemonBoxLink -> EventScript_AccessPokemonBoxLink,
    // data/scripts/pc.inc) opening the PC's storage menu away from a PC, and OW_PC_MOVE_ORDER deciding which storage mode the
    // menu's first (default) entry opens (pokemon_storage_system.c Task_PCMainMenu / ADMG_GetPcMenuOptionAt / EnterPokeStorage).
    // boxes variants: OW_PC_MOVE_ORDER "latest" (compiled GEN_LATEST), "gen3" and "gen5"
    // "empty-slot" is a probe of the compiled order with nothing in the box slot the cursor opens on
    private static void ConfigureBoxes(GameConfig config, string variant)
    {
        if (variant == "empty-slot") return;
        if (variant is "gen3" or "gen5") config.ConfigureNamed("OW_PC_MOVE_ORDER", variant == "gen3" ? "GEN_3" : "GEN_5");
        else if (variant != "latest") throw new ArgumentException("boxes variant " + variant);
    }

    private static void VerifyBoxes(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        int pcOpened = 0, pcTurnedOff = 0;
        var entered = new List<uint>();
        game.Functions.Wrap("ShowPokemonStorageSystemPC", (_, next) => { pcOpened++; next(); });
        game.Functions.Wrap("DoPCTurnOffEffect", (_, next) => { pcTurnedOff++; next(); });
        game.Functions.Wrap("EnterPokeStorage", (c, next) => { entered.Add(c.Argument(0) & 0xFF); next(); });
        var taskLayout = game.Layout.Struct("Task");
        // The display-mon palette the storage screen loads as it opens (pokemon_storage_system.c CreateDisplayMonSprite)
        var displayPalettes = new List<uint>();
        game.Functions.Wrap("LoadSpritePalette", (c, next) =>
        {
            if (Memory.Read16(c.Argument(0) + 4) == 0xDAC6) displayPalettes.Add(Memory.Read32(c.Argument(0))); // PALTAG_DISPLAY_MON
            next();
        });
        uint tasks = scene.Address("gTasks");

        scene.Warp("MAP_ROUTE101", 10, 10);
        scene.GiveMon("SPECIES_BULBASAUR", 20, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_PIKACHU", 20, "MOVE_TACKLE"); // two, so the deposit mode is not refused for the last Pokémon
        // A Pokémon in box 1's first slot, where the box cursor opens: with that slot empty the screen loads the display palette
        // through sStorage->displayMonPalette, which nothing has set (the probe variant below)
        if (variant != "empty-slot")
        {
            scene.GiveMon("SPECIES_ZIGZAGOON", 5, "MOVE_TACKLE");
            Assert.Equal(scene.Named("MON_GIVEN_TO_PC"), scene.Call("CopyMonToPC", scene.PartyMon(2)));
            scene.Call("ZeroMonData", scene.PartyMon(2));
            scene.Call("CalculatePlayerPartyCount");
        }
        uint boxLink = scene.Item("ITEM_POKEMON_BOX_LINK");
        Assert.Equal(1u, scene.Call("AddBagItem", boxLink, 1));
        uint fieldUse = game.Functions.Exists("GetItemFieldFunc") ? scene.Call("GetItemFieldFunc", boxLink) & ~1u : 0;

        // Uses the item as a registered key item (Select), the bag-less path (SetUpItemUseOnFieldCallback), opens storage in the
        // default menu entry's mode, leaves storage, then leaves the PC menu
        (int Opened, uint Mode, int TurnedOff, bool Returned) UseBoxLink()
        {
            int opened = pcOpened, turnedOff = pcTurnedOff, modes = entered.Count;
            uint task = scene.Call("CreateTask", scene.Address("TaskDummy") | 1u, 80);
            Memory.Write16(tasks + task * (uint)taskLayout.Size + (uint)taskLayout["data"].Offset + 2 * 3, 1); // tUsingRegisteredKeyItem (data[3])
            scene.Call("ItemUseOutOfBattle_PokemonBoxLink", task);
            // "Storage System opened." then the PC menu
            for (int i = 0; !scene.TaskActive("Task_PCMainMenu"); i++)
            {
                if (i > 600) throw new TimeoutException("The Box Link did not open the PC menu.");
                scene.Frame(i % 2 == 0 ? FieldScene.A : (ushort)0);
            }
            scene.Wait(30);
            scene.Press(FieldScene.A, 0); // the entry the cursor starts on
            scene.Until(() => entered.Count > modes, "storage", 600);
            scene.Until(() => scene.TaskActive("Task_PokeStorageMain") || scene.OnCallback("CB2_PokeStorage"), "the storage screen", 900);
            scene.Wait(60);
            // Leave storage: B (closing the party box first in deposit mode), then Yes to "Exit from the BOX?"
            for (int i = 0; !scene.TaskActive("Task_PCMainMenu"); i++)
            {
                if (i > 3000) throw new TimeoutException($"Storage did not return to the PC menu (callback2 {scene.Callback2Name}).");
                scene.Frame(i % 90 is 0 or 30 ? FieldScene.B : i % 90 == 60 ? FieldScene.A : (ushort)0);
            }
            bool returned = true;
            scene.Wait(40);
            scene.Press(FieldScene.B, 0);
            scene.PlayUntilIdle("leaving the PC", 1200);
            return (pcOpened - opened, entered[^1], pcTurnedOff - turnedOff, returned);
        }

        if (variant == "empty-slot")
        {
            // Probe: Expansion keeps the display-mon palette as a pointer (vanilla: a buffer in sStorage), set only when the slot
            // under the cursor holds a Pokémon; sStorage comes from Alloc, not AllocZeroed
            string? fault = null;
            try { UseBoxLink(); }
            catch (Exception error) { fault = error.InnerException?.Message ?? error.Message; }
            uint pointer = displayPalettes.Count > 0 ? displayPalettes[^1] : 0;
            bool backed = pointer is >= 0x02000000 and < 0x03008000 || pointer is >= 0x08000000 and < 0x0A000000 || (pointer != 0 && Memory.TryGetSpan(pointer, 32, out _));
            cases.Add(new { probe = "boxes/empty-slot-display-palette", mode = "MOVE POKéMON (GEN_LATEST default entry), box 1 slot 1 empty", displayPaletteDataPointer = $"0x{pointer:X8}",
                pointsAtBackedMemory = backed, fault,
                upstreamDefect = "pokemon_storage_system.c CreateDisplayMonSprite loads struct SpritePalette { sStorage->displayMonPalette, PALTAG_DISPLAY_MON } while displayMonPalette (const u16 *) is still uninitialised: sStorage = Alloc(...) and SetDisplayMonData assigns it only for a non-empty slot" });
            return;
        }

        // box-link-access: the item opens storage from the field, turns the PC off afterwards and stays in the bag
        uint[] menu = [scene.Call("ADMG_GetPcMenuOptionAt", 0), scene.Call("ADMG_GetPcMenuOptionAt", 1), scene.Call("ADMG_GetPcMenuOptionAt", 2)];
        var use = UseBoxLink();
        Assert.True(use.Opened == 1 && use.TurnedOff == 1, $"Box Link: {use}");
        Assert.Equal(1u, scene.Call("CheckBagHasItem", boxLink, 1)); // a key item: not used up
        Assert.True(scene.Idle());
        if (fieldUse != 0) Assert.Equal(scene.Address("ItemUseOutOfBattle_PokemonBoxLink"), fieldUse);
        cases.Add(new { feature = "boxes/box-link-access", item = "ITEM_POKEMON_BOX_LINK", fieldUseFunction = fieldUse == 0 ? "not measured" : game.Symbols.Function(fieldUse),
            route = "registered key item (Select) -> Task_AccessPokemonBoxLink -> EventScript_AccessPokemonBoxLink", storageSystemOpened = use.Opened,
            pcTurnedOff = use.TurnedOff, keptInBag = true, accessRules = "none upstream (item_use.c has no map or flag check)" });

        // default-to-move-mode: the entry the cursor starts on opens Move (GEN_LATEST), Withdraw (GEN_3) or Deposit (GEN_5)
        const uint withdraw = 0, deposit = 1, move = 2; // OPTION_WITHDRAW, OPTION_DEPOSIT, OPTION_MOVE_MONS (pokemon_storage_system.c)
        uint expected = variant switch { "gen3" => withdraw, "gen5" => deposit, _ => move };
        Assert.Equal(expected, menu[0]);
        Assert.Equal(expected, use.Mode);
        cases.Add(new { feature = "boxes/default-to-move-mode", option = "OW_PC_MOVE_ORDER", order = variant, menuOrder = menu, defaultEntryOpened = use.Mode,
            modes = "0 withdraw, 1 deposit, 2 move Pokémon" });
    }
}
