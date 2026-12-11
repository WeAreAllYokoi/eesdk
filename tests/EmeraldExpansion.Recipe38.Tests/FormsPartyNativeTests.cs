using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Forms, the party menu, storage, evolution and the move relearner, as field groups
    // (EE_R38_VERIFY_FEATURE=field/<group>, EE_R38_FIELD_VARIANT):
    //   forms:base       forms/held-item-and-used-item-forms, forms/hp-and-weather-forms, forms/battle-and-overworld-form-changes,
    //                    forms/form-specific-moves
    //   forms:fusion     forms/fusion-and-separation (base Kyurem + Reshiram and a mod's species through the game's fusion item use)
    //   party-ui:base    party-ui/move-a-held-item, party-ui/repeated-candy-use, party-ui/reorder-party-pokemon,
    //                    party-ui/item-evolution-and-fusion-actions
    //   storage:base     boxes/edit-stored-pokemon-safely
    //   storage:summary  boxes/stored-pokemon-summary-and-relearning (P_SUMMARY_SCREEN_MOVE_RELEARNER on)
    //   evolution:base   evolution/request-and-complete-evolution
    //   relearner:default, relearner:enabled (P_ENABLE_MOVE_RELEARNERS)   teachable/move-relearner-eligibility
    private const string FormsMod = "native-proof-a";

    private static void ConfigureFormsParty(ExpansionGame game, GameConfig config, string group, string variant)
    {
        switch (group, variant)
        {
            case ("forms", "base"):
                // The Castform deposit row (and its overworld weather rows) is compiled under OW_FOLLOWERS_WEATHER_FORMS
                config.ConfigureNamed("OW_FOLLOWERS_WEATHER_FORMS", "TRUE");
                // A mod's held-item form, written with typed rules: holding a Light Ball turns test:form-base into test:form-alt
                var alt = ContentRef.Added(new ContentKey(FormsMod, "form-alt"));
                var baseForm = ContentRef.Added(new ContentKey(FormsMod, "form-base"));
                game.Content.Add(ExpansionContent.Species, "form-base", row => game.Forms.WriteFormChanges(row.CopyFrom(ContentRef.Base("SPECIES_PIKACHU")),
                    [new FormChangeRule(FormChangeMethod.ItemHold, alt, Item: ContentRef.Base("ITEM_LIGHT_BALL"))]));
                game.Content.Add(ExpansionContent.Species, "form-alt", row => game.Forms.WriteFormChanges(row.CopyFrom(ContentRef.Base("SPECIES_PIKACHU")),
                    [new FormChangeRule(FormChangeMethod.ItemHold, baseForm, Item: ContentRef.Base("ITEM_NONE"))]));
                // A mod's item-form moves: the Rotom Catalog's wash form learns Surf instead of Hydro Pump and forgets Overheat
                game.Forms.ItemFormMoves(ContentRef.Base("ITEM_ROTOM_CATALOG"), ContentRef.Base("SPECIES_ROTOM_WASH"), ContentRef.Base("MOVE_SURF"), ContentRef.Base("MOVE_OVERHEAT"));
                break;
            case ("forms", "fusion"):
                var first = ContentRef.Added(new ContentKey(FormsMod, "fusion-first"));
                var second = ContentRef.Added(new ContentKey(FormsMod, "fusion-second"));
                var fused = ContentRef.Added(new ContentKey(FormsMod, "fusion-fused"));
                foreach (var name in new[] { "fusion-first", "fusion-second", "fusion-fused" })
                    game.Content.Add(ExpansionContent.Species, name, row => row.CopyFrom(ContentRef.Base("SPECIES_PIKACHU")));
                Assert.Equal(4, game.Forms.DefineFusion(new FusionDefinition(ContentRef.Base("ITEM_DNA_SPLICERS"), first, second, fused, ContentRef.Base("MOVE_SURF"))));
                break;
            case ("storage", "summary"):
                config.Configure("P_SUMMARY_SCREEN_MOVE_RELEARNER", 1);
                break;
            case ("relearner", "enabled"):
                config.ConfigureNamed("P_ENABLE_MOVE_RELEARNERS", "TRUE");
                break;
            case ("party-ui", "base") or ("storage", "base") or ("evolution", "base") or ("relearner", "default"):
                break;
            default:
                throw new ArgumentException($"No {group} variant {variant}");
        }
    }

    private static void VerifyFormsParty(FieldScene scene, string group, string variant, List<object> cases)
    {
        // Fast text, as a player with the option set: the menus' messages finish in a few frames
        scene.Set("SaveBlock2", "optionsTextSpeed", scene.SaveBlock2, 2);
        scene.Warp("MAP_LITTLEROOT_TOWN", 10, 10);
        switch (group, variant)
        {
            case ("forms", "base"): VerifyForms(scene, cases); break;
            case ("forms", "fusion"): VerifyFusion(scene, cases); break;
            case ("party-ui", _): VerifyPartyUi(scene, cases); break;
            case ("storage", "base"): VerifyStorage(scene, cases); break;
            case ("storage", "summary"): VerifyStoredSummary(scene, cases); break;
            case ("evolution", _): VerifyEvolutionRequests(scene, cases); break;
            case ("relearner", _): VerifyRelearner(scene, variant, cases); break;
        }
    }

    // --- helpers -----------------------------------------------------------------------------------------------------------

    private static uint AddedSpecies(string name) =>
        ContentRegistry.Current!.Report!.Added[ExpansionContent.Species][new ContentKey(FormsMod, name)];

    private static uint SpeciesAt(FieldScene scene, int slot) => scene.MonData(scene.PartyMon(slot), "MON_DATA_SPECIES");
    private static uint ItemAt(FieldScene scene, int slot) => scene.MonData(scene.PartyMon(slot), "MON_DATA_HELD_ITEM");
    private static uint[] MovesAt(FieldScene scene, int slot) => [.. Enumerable.Range(1, 4).Select(i => scene.MonData(scene.PartyMon(slot), "MON_DATA_MOVE" + i))];
    private static uint Bag(FieldScene scene, string item) => scene.Call("CountTotalItemQuantityInBag", scene.Item(item));

    private static void GiveSpecies(FieldScene scene, uint species, uint level, params string[] moves)
    {
        Assert.Equal(scene.Named("MON_GIVEN_TO_PARTY"), scene.Call("ScriptGiveMon", species, level, 0));
        int slot = (int)scene.Call("CalculatePlayerPartyCount") - 1;
        for (int i = 0; i < moves.Length; i++) scene.Call("SetMonMoveSlot", scene.PartyMon(slot), scene.Move(moves[i]), (uint)i);
    }

    private static void SetMon(FieldScene scene, uint mon, string field, uint value)
    {
        uint data = scene.Allocate(4, "mon-data");
        Memory.Write32(data, value);
        scene.Call("SetMonData", mon, scene.Named(field), data);
    }

    // Runs frames, pressing a key every few frames, until done
    private static int Drive(FieldScene scene, Func<bool> done, string what, int limit = 3000, ushort key = FieldScene.A, int period = 24)
    {
        for (int i = 0; ; i++)
        {
            if (done()) return i;
            if (i >= limit) throw new TimeoutException($"Did not reach {what} in {limit} frames (callback2 {scene.Callback2Name}).");
            scene.Frame(i % period == period - 1 ? key : (ushort)0);
        }
    }

    // The party menu waiting for a Pokémon to be chosen, with no text printing
    private static bool ChoosingMon(FieldScene scene) => scene.OnCallback("CB2_UpdatePartyMenu") && scene.TaskActive("Task_HandleChooseMonInput")
        && (scene.Call("IsPartyMenuTextPrinterActive") & 0xFF) == 0;

    // gSpecialVar_ItemId, the item a form-change check reads, at its measured width (enum Item)
    private static void SetItemVar(FieldScene scene, string item)
    {
        uint address = scene.Address("gSpecialVar_ItemId");
        // enum Item's width, measured on a struct member of that type
        if (scene.Game.Layout.Struct("FormChangeContext")["partyItemUsed"].Size == 2) Memory.Write16(address, checked((ushort)scene.Item(item)));
        else Memory.Write32(address, scene.Item(item));
    }

    // gPaletteFade.active (include/palette.h: a u32 and two pointers, then 9+6+5+5+6 bits of one word, so bit 31 of the word
    // at offset 12; the descriptor does not measure PaletteFadeControl). The party menu ignores input while a fade runs.
    private static bool Fading(FieldScene scene) => (Memory.Read32(scene.Address("gPaletteFade") + 12) >> 31) != 0;

    private static void WaitChoosing(FieldScene scene, string what) { scene.Until(() => ChoosingMon(scene) && !Fading(scene), what, 900); scene.Wait(2); }

    // --- forms -------------------------------------------------------------------------------------------------------------

    private static void VerifyForms(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        var ctx = scene.Context;
        uint S(string name) => scene.Species(name);

        // forms/held-item-and-used-item-forms: a held item applied through the SDK takes its form (TryFormChange ITEM_HOLD)
        scene.ClearParty();
        scene.GiveMon("SPECIES_ARCEUS", 50, "MOVE_TACKLE");
        uint maxHpBefore = scene.MonData(scene.PartyMon(0), "MON_DATA_MAX_HP");
        Assert.Equal(PartyActionResult.Done, game.PartyActions.SetHeldItem(ctx, 0, scene.Item("ITEM_FLAME_PLATE")));
        uint plated = SpeciesAt(scene, 0);
        Assert.Equal(S("SPECIES_ARCEUS_FIRE"), plated);
        Assert.Equal(PartyActionResult.Done, game.PartyActions.SetHeldItem(ctx, 0, 0));
        Assert.Equal(S("SPECIES_ARCEUS"), SpeciesAt(scene, 0));
        // A stored Pokémon edited through the SDK: its held-item form, as the storage screen gives it
        Assert.Equal(scene.Named("MON_GIVEN_TO_PC"), scene.Call("CopyMonToPC", scene.PartyMon(0)));
        uint box = scene.Call("StorageGetCurrentBox");
        Assert.Equal(StorageResult.Done, game.Storage.Edit(ctx, (int)box, 0, r => r.HeldItem = (int)scene.Item("ITEM_ZAP_PLATE")));
        uint storedPlated = (uint)game.Storage.Read((int)box, 0)!.Species;
        Assert.Equal(S("SPECIES_ARCEUS_ELECTRIC"), storedPlated);
        scene.Call("ZeroBoxMonAt", box, 0);
        // A mod's species with a typed form-change table (SpeciesInfo.formChangeTable): the Light Ball form and back
        uint formBase = AddedSpecies("form-base"), formAlt = AddedSpecies("form-alt");
        GiveSpecies(scene, formBase, 20, "MOVE_TACKLE");
        Assert.Equal(PartyActionResult.Done, game.PartyActions.SetHeldItem(ctx, 1, scene.Item("ITEM_LIGHT_BALL")));
        uint modForm = SpeciesAt(scene, 1);
        Assert.Equal(formAlt, modForm);
        Assert.Equal(PartyActionResult.Done, game.PartyActions.SetHeldItem(ctx, 1, 0));
        Assert.Equal(formBase, SpeciesAt(scene, 1));
        // An item-use form through the bag's own route (the party menu's form-change item use): Reveal Glass on Enamorus
        scene.ClearParty();
        scene.GiveMon("SPECIES_ENAMORUS_INCARNATE", 50, "MOVE_TACKLE");
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_REVEAL_GLASS"), 1));
        var reveal = game.PartyActions.UseItem(scene.Item("ITEM_REVEAL_GLASS"));
        WaitChoosing(scene, "the party menu for the Reveal Glass");
        Assert.Equal(PartyMenuRequestState.Active, reveal.State);
        scene.Press(FieldScene.A, 2);
        Drive(scene, () => reveal.State == PartyMenuRequestState.Completed, "the Reveal Glass use to end");
        scene.Until(scene.Idle, "the field after the Reveal Glass", 900);
        Assert.Equal(S("SPECIES_ENAMORUS_THERIAN"), SpeciesAt(scene, 0));
        Assert.Equal(1u, Bag(scene, "ITEM_REVEAL_GLASS")); // not used up (ItemUseOutOfBattle_FormChange)
        Assert.Contains(reveal.Changes, c => c.Slot == 0 && c.ToSpecies == S("SPECIES_ENAMORUS_THERIAN"));
        cases.Add(new { feature = "forms/held-item-and-used-item-forms", arceusFlamePlate = plated, maxHpBefore, maxHpAfter = "recalculated by TryFormChange",
            storedArceusZapPlate = storedPlated, modSpeciesLightBall = new { formBase, formAlt, held = modForm },
            revealGlass = new { route = "PartyActions.UseItem -> ItemUseOutOfBattle_FormChange (registered-item route) -> ItemUseCB_FormChange", after = SpeciesAt(scene, 0), keptInBag = true, reveal.State } });

        // forms/hp-and-weather-forms: the decision with battle inputs (HP percent, weather), and the out-of-battle reverts
        uint FormTarget(string method, uint species, string ability, ushort hp, ushort maxHp) => game.FeatureRecords.FormChangeTarget(ctx, new FormChangeQuery
        {
            Method = (ushort)scene.Named("FORM_CHANGE_" + method), Species = species, Ability = (uint)game.Ids.Abilities[ability], Hp = hp, MaxHp = maxHp, Level = 50,
        });
        uint zygardeLow = FormTarget("BATTLE_HP_PERCENT_TURN_END", S("SPECIES_ZYGARDE_50_POWER_CONSTRUCT"), "ABILITY_POWER_CONSTRUCT", 40, 100);
        uint zygardeHigh = FormTarget("BATTLE_HP_PERCENT_TURN_END", S("SPECIES_ZYGARDE_50_POWER_CONSTRUCT"), "ABILITY_POWER_CONSTRUCT", 60, 100);
        uint miniorLow = FormTarget("BATTLE_HP_PERCENT_TURN_END", S("SPECIES_MINIOR_METEOR_RED"), "ABILITY_SHIELDS_DOWN", 40, 100);
        Assert.Equal(S("SPECIES_ZYGARDE_COMPLETE"), zygardeLow);
        Assert.Equal(S("SPECIES_ZYGARDE_50_POWER_CONSTRUCT"), zygardeHigh);
        Assert.Equal(S("SPECIES_MINIOR_CORE_RED"), miniorLow);
        // Battle weather is read live (gBattleWeather, a u16, and HasWeatherEffect over gBattlersCount battlers)
        Memory.Write8(scene.Address("gBattlersCount"), 0);
        Memory.Write16(scene.Address("gBattleWeather"), checked((ushort)scene.Named("B_WEATHER_RAIN")));
        uint castformRain = FormTarget("BATTLE_WEATHER", S("SPECIES_CASTFORM_NORMAL"), "ABILITY_FORECAST", 50, 100);
        Memory.Write16(scene.Address("gBattleWeather"), checked((ushort)scene.Named("B_WEATHER_NONE")));
        uint castformClear = FormTarget("BATTLE_WEATHER", S("SPECIES_CASTFORM_RAINY"), "ABILITY_FORECAST", 50, 100);
        Assert.Equal(S("SPECIES_CASTFORM_RAINY"), castformRain);
        Assert.Equal(S("SPECIES_CASTFORM_NORMAL"), castformClear);
        // Out of battle: a weather form deposited (Storage.Deposit) or sent to the PC (CopyMonToPC) takes the deposit form
        scene.ClearParty();
        scene.GiveMon("SPECIES_PIKACHU", 20, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_CASTFORM_RAINY", 20, "MOVE_TACKLE");
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 1, 0));
        uint deposited = (uint)game.Storage.Read(0, 0)!.Species;
        Assert.Equal(S("SPECIES_CASTFORM_NORMAL"), deposited);
        scene.GiveMon("SPECIES_CASTFORM_RAINY", 20, "MOVE_TACKLE");
        Assert.Equal(scene.Named("MON_GIVEN_TO_PC"), scene.Call("CopyMonToPC", scene.PartyMon(1)));
        uint sentBox = scene.Call("StorageGetCurrentBox"), sentPos = Memory.Read32(scene.Address("gSpecialVar_MonBoxPos"));
        uint sent = (uint)game.Storage.Read((int)sentBox, (int)sentPos)!.Species;
        Assert.Equal(S("SPECIES_CASTFORM_NORMAL"), sent);
        scene.Call("ZeroMonData", scene.PartyMon(1)); scene.Call("CalculatePlayerPartyCount");
        cases.Add(new { feature = "forms/hp-and-weather-forms", zygarde = new { hp40 = zygardeLow, hp60 = zygardeHigh }, minior40 = miniorLow,
            castform = new { rain = castformRain, clear = castformClear }, depositedRainyCastform = deposited, sentToPcRainyCastform = sent,
            note = "battle inputs from FormChangeQuery and the live gBattleWeather; deposit and PC forms through the game's storage rules" });

        // forms/battle-and-overworld-form-changes: battle start and end on the party (moves included), days passed, withdraw
        scene.ClearParty();
        scene.GiveMon("SPECIES_ZACIAN_HERO", 70, "MOVE_TACKLE", "MOVE_IRON_HEAD");
        Assert.Equal(PartyActionResult.Done, game.PartyActions.SetHeldItem(ctx, 0, scene.Item("ITEM_RUSTED_SWORD")));
        Assert.Equal(FormChangeResult.Changed, game.Forms.TryChangeParty(ctx, 0, FormChangeMethod.BeginBattle));
        uint crowned = SpeciesAt(scene, 0);
        uint[] crownedMoves = MovesAt(scene, 0);
        Assert.Equal(S("SPECIES_ZACIAN_CROWNED"), crowned);
        Assert.Equal(scene.Move("MOVE_BEHEMOTH_BLADE"), crownedMoves[1]);
        Assert.Equal(FormChangeResult.Changed, game.Forms.TryChangeParty(ctx, 0, FormChangeMethod.EndBattle));
        Assert.Equal(S("SPECIES_ZACIAN_HERO"), SpeciesAt(scene, 0));
        Assert.Equal(scene.Move("MOVE_IRON_HEAD"), MovesAt(scene, 0)[1]);
        Assert.Equal(FormChangeResult.NoChange, game.Forms.TryChangeParty(ctx, 0, FormChangeMethod.EndBattle));
        // Hoopa: the Prison Bottle's item-use form sets a three-day limit; three days passed revert it
        scene.GiveMon("SPECIES_HOOPA_CONFINED", 70, "MOVE_TACKLE");
        SetItemVar(scene, "ITEM_PRISON_BOTTLE");
        Assert.Equal(FormChangeResult.Changed, game.Forms.TryChangeParty(ctx, 1, FormChangeMethod.ItemUse));
        uint unbound = SpeciesAt(scene, 1), days = scene.MonData(scene.PartyMon(1), "MON_DATA_DAYS_SINCE_FORM_CHANGE");
        Assert.Equal(S("SPECIES_HOOPA_UNBOUND"), unbound);
        game.Forms.ApplyDaysPassed(ctx, 3);
        uint afterDays = SpeciesAt(scene, 1);
        Assert.Equal(S("SPECIES_HOOPA_CONFINED"), afterDays);
        // Withdraw form (Hoopa Unbound comes out of the PC Confined)
        SetItemVar(scene, "ITEM_PRISON_BOTTLE");
        Assert.Equal(FormChangeResult.Changed, game.Forms.TryChangeParty(ctx, 1, FormChangeMethod.ItemUse));
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 1, 1, 0));
        Assert.Equal(StorageResult.Done, game.Storage.Withdraw(ctx, 1, 0));
        uint withdrawn = SpeciesAt(scene, 1);
        Assert.Equal(S("SPECIES_HOOPA_CONFINED"), withdrawn);
        // Refused outside an idle field (a script running)
        scene.Call("LockPlayerFieldControls");
        Assert.Equal(FormChangeResult.Refused, game.Forms.TryChangeParty(ctx, 0, FormChangeMethod.BeginBattle));
        scene.Call("UnlockPlayerFieldControls");
        cases.Add(new { feature = "forms/battle-and-overworld-form-changes", zacian = new { beginBattle = crowned, moves = crownedMoves, endBattle = "SPECIES_ZACIAN_HERO with Iron Head" },
            hoopa = new { prisonBottle = unbound, daysSinceFormChange = days, afterThreeDays = afterDays, withdrawn }, refusedWhileLocked = true });

        // forms/form-specific-moves: battle move swaps above (Zacian), the known-move form (Keldeo) and item-use form
        // moves through the party menu, for the Rotom Catalog and for a mod's rule (ADMG_ItemFormChangeMoves)
        scene.ClearParty();
        scene.GiveMon("SPECIES_KELDEO_ORDINARY", 50, "MOVE_TACKLE", "MOVE_SURF");
        scene.Call("SetMonMoveSlot", scene.PartyMon(0), scene.Move("MOVE_SECRET_SWORD"), 1);
        uint keldeo = SpeciesAt(scene, 0);
        Assert.Equal(S("SPECIES_KELDEO_RESOLUTE"), keldeo);
        scene.ClearParty();
        scene.GiveMon("SPECIES_ROTOM", 50, "MOVE_TACKLE", "MOVE_THUNDER_SHOCK");
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_ROTOM_CATALOG"), 1));
        (uint Species, uint[] Moves) UseCatalog(int appliance)
        {
            var request = game.PartyActions.UseItem(scene.Item("ITEM_ROTOM_CATALOG"));
            WaitChoosing(scene, "the party menu for the Rotom Catalog");
            scene.Press(FieldScene.A, 2); // the catalog's appliance list
            scene.Until(() => scene.TaskActive("Task_HandleSelectionMenuInput") && (scene.Call("IsPartyMenuTextPrinterActive") & 0xFF) == 0, "the appliance list", 600);
            scene.Wait(4);
            for (int i = 0; i < appliance; i++) scene.Press(FieldScene.Down, 6);
            Assert.Equal((uint)appliance, scene.Call("Menu_GetCursorPos") & 0xFF);
            scene.Press(FieldScene.A, 6);
            Drive(scene, () => request.State == PartyMenuRequestState.Completed, "the Rotom Catalog use to end", 4000);
            scene.Until(scene.Idle, "the field after the Rotom Catalog", 900);
            return (SpeciesAt(scene, 0), MovesAt(scene, 0));
        }
        var heat = UseCatalog(1); // the list: light bulb (base form), heat, wash, frost, fan, mow
        Assert.Equal(S("SPECIES_ROTOM_HEAT"), heat.Species);
        Assert.Contains(scene.Move("MOVE_OVERHEAT"), heat.Moves);
        var wash = UseCatalog(2);
        Assert.Equal(S("SPECIES_ROTOM_WASH"), wash.Species);
        Assert.Contains(scene.Move("MOVE_SURF"), wash.Moves);
        Assert.DoesNotContain(scene.Move("MOVE_OVERHEAT"), wash.Moves);
        Assert.DoesNotContain(scene.Move("MOVE_HYDRO_PUMP"), wash.Moves);
        cases.Add(new { feature = "forms/form-specific-moves", battleSwap = "Zacian: Iron Head <-> Behemoth Blade at battle start and end (above)", keldeoWithSecretSword = keldeo,
            rotomHeat = heat, modRuleRotomWash = new { wash.Species, wash.Moves, rule = "learn MOVE_SURF, forget MOVE_OVERHEAT (game.Forms.ItemFormMoves)" } });
    }

    private static void VerifyFusion(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        uint splicers = scene.Item("ITEM_DNA_SPLICERS");
        Assert.Equal(1u, scene.Call("AddBagItem", splicers, 1));
        uint fusions = scene.Address("gPokemonStoragePtr");
        object Fuse(uint first, uint second, uint fusedExpected, int partnerSlot)
        {
            scene.ClearParty();
            GiveSpecies(scene, first, 50, "MOVE_TACKLE");
            GiveSpecies(scene, second, 50, "MOVE_TACKLE");
            var fuse = game.PartyActions.UseItem(splicers);
            WaitChoosing(scene, "the party menu for the splicers");
            scene.Press(FieldScene.A, 4);            // the first Pokémon
            WaitChoosing(scene, "the second Pokémon's choice");
            scene.Press(FieldScene.Down, 6);
            scene.Press(FieldScene.A, 4);            // the second
            Drive(scene, () => fuse.State == PartyMenuRequestState.Completed, "the fusion to end", 5000);
            scene.Until(scene.Idle, "the field after fusing", 900);
            uint fused = SpeciesAt(scene, 0), count = scene.Call("CalculatePlayerPartyCount");
            var partner = game.Forms.FusionPartner(partnerSlot);
            Assert.Equal(fusedExpected, fused);
            Assert.Equal(1u, count);
            Assert.Equal((int)second, partner!.Species);
            // Separation: the partner comes back to the party, the slot empties
            var separate = game.PartyActions.UseItem(splicers);
            WaitChoosing(scene, "the party menu to separate");
            scene.Press(FieldScene.A, 4);
            Drive(scene, () => separate.State == PartyMenuRequestState.Completed, "the separation to end", 5000);
            scene.Until(scene.Idle, "the field after separating", 900);
            uint[] after = [SpeciesAt(scene, 0), SpeciesAt(scene, 1)];
            Assert.Equal(new[] { first, second }, after);
            Assert.Null(game.Forms.FusionPartner(partnerSlot));
            return new { first, second, fused, partySizeFused = count, partnerSlot, partnerSpecies = second, separated = after,
                changes = new { fuse = fuse.Changes, separate = separate.Changes } };
        }
        var kyurem = Fuse(scene.Species("SPECIES_KYUREM"), scene.Species("SPECIES_RESHIRAM"), scene.Species("SPECIES_KYUREM_WHITE"), 0);
        var mod = Fuse(AddedSpecies("fusion-first"), AddedSpecies("fusion-second"), AddedSpecies("fusion-fused"), 4);
        Assert.Equal(1u, Bag(scene, "ITEM_DNA_SPLICERS")); // a key item
        _ = fusions;
        cases.Add(new { feature = "forms/fusion-and-separation", route = "PartyActions.UseItem(ITEM_DNA_SPLICERS) -> ItemUseCB_Fusion -> Task_TryItemUseFusionChange",
            baseFusion = kyurem, modFusion = mod, modTable = "game.Forms.DefineFusion: ADMG_GetFusionTable wrapped, partner slot 4 (patch 0106: 16 slots)" });
    }

    // --- party-ui ----------------------------------------------------------------------------------------------------------

    private static void VerifyPartyUi(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        var ctx = scene.Context;
        uint S(string name) => scene.Species(name);

        // party-ui/move-a-held-item: the MOVE action outside the menu, with its rules and the held-item forms
        scene.ClearParty();
        scene.GiveMon("SPECIES_PIKACHU", 20, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_ARCEUS", 50, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_BULBASAUR", 20, "MOVE_TACKLE");
        game.PartyActions.SetHeldItem(ctx, 0, scene.Item("ITEM_FLAME_PLATE"));
        var moved = game.PartyActions.MoveHeldItem(ctx, 0, 1);
        Assert.Equal(PartyActionResult.ItemMoved, moved);
        Assert.Equal(0u, ItemAt(scene, 0));
        Assert.Equal(S("SPECIES_ARCEUS_FIRE"), SpeciesAt(scene, 1));
        game.PartyActions.SetHeldItem(ctx, 2, scene.Item("ITEM_POTION"));
        var swapped = game.PartyActions.MoveHeldItem(ctx, 1, 2);
        Assert.Equal(PartyActionResult.ItemSwapped, swapped);
        Assert.Equal(scene.Item("ITEM_POTION"), ItemAt(scene, 1));
        Assert.Equal(S("SPECIES_ARCEUS"), SpeciesAt(scene, 1)); // the plate went to Bulbasaur
        var refusals = new
        {
            sameSlot = game.PartyActions.MoveHeldItem(ctx, 1, 1),
            noItem = game.PartyActions.MoveHeldItem(ctx, 0, 1),
            invalid = game.PartyActions.MoveHeldItem(ctx, 1, 5),
            mailTarget = MailTarget(),
        };
        PartyActionResult MailTarget()
        {
            // A mail holder (SetMonData directly: the SDK refuses to give mail)
            SetMon(scene, scene.PartyMon(0), "MON_DATA_HELD_ITEM", scene.Item("ITEM_ORANGE_MAIL"));
            var result = game.PartyActions.MoveHeldItem(ctx, 1, 0);
            Assert.Equal(scene.Item("ITEM_ORANGE_MAIL"), ItemAt(scene, 0));
            SetMon(scene, scene.PartyMon(0), "MON_DATA_HELD_ITEM", 0);
            return result;
        }
        Assert.Equal(PartyActionResult.SameSlot, refusals.sameSlot);
        Assert.Equal(PartyActionResult.NoItem, refusals.noItem);
        Assert.Equal(PartyActionResult.Invalid, refusals.invalid);
        Assert.Equal(PartyActionResult.Mail, refusals.mailTarget);
        // In the menu: moving an item onto a mail holder is refused the way an egg target is
        cases.Add(new { feature = "party-ui/move-a-held-item", moved, swapped, refusals, forms = "Arceus took the Flame Plate's form and lost it when the plate moved on" });

        // party-ui/reorder-party-pokemon: Swap outside the menu, then the menu's SWITCH choosing the lead second
        byte[] Record(int slot) { var bytes = new byte[scene.MonSize]; for (int i = 0; i < bytes.Length; i++) bytes[i] = Memory.Read8(scene.PartyMon(slot) + (uint)i); return bytes; }
        uint steps = scene.Address("gFollowerSteps");
        byte[] a = Record(0), c = Record(2);
        Memory.Write16(steps, 50); // u16 gFollowerSteps
        Assert.Equal(PartyActionResult.Done, game.PartyActions.Swap(ctx, 1, 2));
        uint stepsWithoutLead = Memory.Read16(steps);
        Assert.Equal(PartyActionResult.Done, game.PartyActions.Swap(ctx, 0, 1));
        uint stepsWithLead = Memory.Read16(steps);
        Assert.Equal(c, Record(0)); // whole records moved, byte for byte
        Assert.Equal(a, Record(1));
        Assert.Equal(50u, stepsWithoutLead);
        Assert.Equal(0u, stepsWithLead);
        Assert.Equal(PartyActionResult.SameSlot, game.PartyActions.Swap(ctx, 1, 1));
        Assert.Equal(PartyActionResult.Invalid, game.PartyActions.Swap(ctx, 0, 4));
        // The menu: open, choose slot 1, SWITCH (summary, switch, item, cancel), then slot 0
        uint lead = SpeciesAt(scene, 0), second = SpeciesAt(scene, 1);
        Memory.Write16(steps, 50); // u16 gFollowerSteps
        var menu = game.PartyActions.Open();
        WaitChoosing(scene, "the party menu");
        scene.Press(FieldScene.Down, 6);
        scene.Press(FieldScene.A, 20);
        scene.Press(FieldScene.Down, 6);
        scene.Press(FieldScene.A, 6);   // SWITCH
        WaitChoosing(scene, "the switch target");
        scene.Press(FieldScene.Up, 6);
        scene.Press(FieldScene.A, 6);   // into the lead
        WaitChoosing(scene, "the menu after the switch");
        uint stepsAfterMenuSwitch = Memory.Read16(steps);
        Assert.Equal(new[] { second, lead }, new[] { SpeciesAt(scene, 0), SpeciesAt(scene, 1) });
        Assert.Equal(0u, stepsAfterMenuSwitch);
        scene.Press(FieldScene.B, 4);
        scene.Until(() => menu.State == PartyMenuRequestState.Completed, "the party menu to close", 900);
        scene.Until(scene.Idle, "the field after the party menu", 900);
        cases.Add(new { feature = "party-ui/reorder-party-pokemon", sdkSwap = new { followerStepsWithoutLead = stepsWithoutLead, followerStepsWithLead = stepsWithLead, bytesMoved = true },
            menuSwitch = new { chosen = "slot 1, then slot 0", order = new[] { SpeciesAt(scene, 0), SpeciesAt(scene, 1) }, followerSteps = stepsAfterMenuSwitch,
                fix = "patch 0105: the reset is checked in SwitchPartyMon once both slots are chosen (upstream checked a stale slotId2 in CursorCb_Switch)" },
            menu.State, menu.Changes });

        // party-ui/repeated-candy-use: three Rare Candies in one use from the field; the menu returns to the choice each time
        scene.ClearParty();
        scene.GiveMon("SPECIES_MAGIKARP", 5, "MOVE_SPLASH");
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_RARE_CANDY"), 3));
        int candyUses = 0, choiceReturns = 0;
        game.Functions.Hook("ItemUseCB_RareCandy", _ => candyUses++);
        game.Functions.Hook("Task_ReturnToChooseMonAfterText", _ => choiceReturns++);
        var candy = game.PartyActions.UseItem(scene.Item("ITEM_RARE_CANDY"));
        WaitChoosing(scene, "the party menu for the candies");
        Drive(scene, () => candy.State == PartyMenuRequestState.Completed, "three candies and the menu's close", 6000, period: 30);
        scene.Until(scene.Idle, "the field after the candies", 900);
        uint level = scene.MonData(scene.PartyMon(0), "MON_DATA_LEVEL");
        Assert.Equal(3, candyUses);
        Assert.Equal(8u, level);
        Assert.Equal(0u, Bag(scene, "ITEM_RARE_CANDY"));
        Assert.True(choiceReturns > 0);
        cases.Add(new { feature = "party-ui/repeated-candy-use", candiesUsedInOneRequest = candyUses, levelFrom = 5, level, bagAfter = 0,
            returnsToChoice = choiceReturns, candy.State });

        // party-ui/item-evolution-and-fusion-actions: an evolution stone from the party menu returns here after the scene
        scene.ClearParty();
        scene.GiveMon("SPECIES_EEVEE", 20, "MOVE_TACKLE");
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_FIRE_STONE"), 1));
        int scenes = 0;
        game.Functions.Hook("BeginEvolutionScene", _ => scenes++);
        var stone = game.PartyActions.UseItem(scene.Item("ITEM_FIRE_STONE"));
        WaitChoosing(scene, "the party menu for the Fire Stone");
        scene.Press(FieldScene.A, 4);
        Drive(scene, () => stone.State == PartyMenuRequestState.Completed, "the evolution to return", 6000, period: 40);
        scene.Until(scene.Idle, "the field after the evolution", 1200);
        Assert.Equal(1, scenes);
        Assert.Equal(S("SPECIES_FLAREON"), SpeciesAt(scene, 0));
        Assert.Equal(0u, Bag(scene, "ITEM_FIRE_STONE"));
        Assert.Contains(stone.Changes, ch => ch.Slot == 0 && ch.FromSpecies == S("SPECIES_EEVEE") && ch.ToSpecies == S("SPECIES_FLAREON"));
        // Refusals: an item not in the bag, and one the bag does not use on a Pokémon (a TM asks in the bag first)
        var missing = game.PartyActions.UseItem(scene.Item("ITEM_FIRE_STONE"));
        scene.Until(() => missing.State != PartyMenuRequestState.Queued && missing.State != PartyMenuRequestState.Active, "the refusal", 120);
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_TM06"), 1));
        var tm = game.PartyActions.UseItem(scene.Item("ITEM_TM06"));
        scene.Until(() => tm.State != PartyMenuRequestState.Queued && tm.State != PartyMenuRequestState.Active, "the refusal", 120);
        Assert.Equal((PartyMenuRequestState.Rejected, PartyMenuRefusal.NotInBag), (missing.State, missing.Refusal));
        Assert.Equal((PartyMenuRequestState.Rejected, PartyMenuRefusal.NotAPartyItem), (tm.State, tm.Refusal));
        Assert.True(scene.Idle());
        cases.Add(new { feature = "party-ui/item-evolution-and-fusion-actions", fireStone = new { stone.State, stone.Changes, evolutionScenes = scenes, bagAfter = 0,
                returned = "through the request's callback (gCB2_AfterEvolution = gPartyMenu.exitCallback), then the field" },
            refusals = new { notInBag = missing.Refusal, tm = tm.Refusal }, fusion = "forms:fusion run (forms/fusion-and-separation): fuse and separate through the same request" });
    }

    // --- storage -----------------------------------------------------------------------------------------------------------

    private static void VerifyStorage(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        var ctx = scene.Context;
        scene.ClearParty();
        scene.GiveMon("SPECIES_PIKACHU", 20, "MOVE_TACKLE");
        // Deposit refusals: the last Pokémon able to battle, a mail holder
        var lastAlive = game.Storage.Deposit(ctx, 0, 0);
        scene.GiveMon("SPECIES_BULBASAUR", 20, "MOVE_TACKLE");
        SetMon(scene, scene.PartyMon(1), "MON_DATA_HELD_ITEM", scene.Item("ITEM_ORANGE_MAIL"));
        var mail = game.Storage.Deposit(ctx, 1, 0);
        SetMon(scene, scene.PartyMon(1), "MON_DATA_HELD_ITEM", 0);
        Assert.Equal(StorageResult.LastAlive, lastAlive);
        Assert.Equal(StorageResult.HoldsMail, mail);
        // A damaged Pokémon deposited: kept as it is (OW_PC_HEAL GEN_LATEST does not heal), the party compacts
        SetMon(scene, scene.PartyMon(1), "MON_DATA_HP", 5);
        scene.GiveMon("SPECIES_SQUIRTLE", 20, "MOVE_TACKLE");
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 1, 0, 3));
        var stored = game.Storage.Read(0, 3)!;
        Assert.True(stored.ChecksumValid);
        Assert.Equal((int)scene.Species("SPECIES_BULBASAUR"), stored.Species);
        Assert.True(stored.HpLost > 0);
        Assert.Equal(2u, scene.Call("CalculatePlayerPartyCount"));
        Assert.Equal(scene.Species("SPECIES_SQUIRTLE"), SpeciesAt(scene, 1)); // compacted
        var occupied = game.Storage.Deposit(ctx, 1, 0, 3);
        Assert.Equal(StorageResult.Occupied, occupied);
        // Edit a stored record: nickname-free change (friendship), re-encoded with a valid checksum
        Assert.Equal(StorageResult.Done, game.Storage.Edit(ctx, 0, 3, r => r.Friendship = 200));
        Assert.Equal(200, game.Storage.Read(0, 3)!.Friendship);
        Assert.True(game.Storage.Read(0, 3)!.ChecksumValid);
        Assert.Equal(1u, scene.Call("CheckBoxMonSanityAt", 0, 3));
        // Move within and across boxes (swap when occupied)
        Assert.Equal(StorageResult.Done, game.Storage.Move(ctx, 0, 3, 1, 0));
        Assert.Null(game.Storage.Read(0, 3));
        scene.GiveMon("SPECIES_CHARMANDER", 20, "MOVE_TACKLE");
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 2, 0, 0));
        Assert.Equal(StorageResult.Done, game.Storage.Move(ctx, 0, 0, 1, 0));
        Assert.Equal((int)scene.Species("SPECIES_BULBASAUR"), game.Storage.Read(0, 0)!.Species);
        Assert.Equal((int)scene.Species("SPECIES_CHARMANDER"), game.Storage.Read(1, 0)!.Species);
        // Withdraw, and the full party
        Assert.Equal(StorageResult.Done, game.Storage.Withdraw(ctx, 1, 0));
        Assert.Equal(scene.Species("SPECIES_CHARMANDER"), SpeciesAt(scene, 2));
        Assert.Equal(StorageResult.Empty, game.Storage.Withdraw(ctx, 1, 0));
        for (int i = 0; i < 3; i++) scene.GiveMon("SPECIES_ZIGZAGOON", 5, "MOVE_TACKLE");
        var partyFull = game.Storage.Withdraw(ctx, 0, 0);
        Assert.Equal(StorageResult.PartyFull, partyFull);
        // Release: the held item comes back (OW_PC_RELEASE_ITEM GEN_LATEST), the last Surf user stays, three usable are needed
        Assert.Equal(StorageResult.Done, game.Storage.Edit(ctx, 0, 0, r => r.HeldItem = (int)scene.Item("ITEM_POTION")));
        uint potions = Bag(scene, "ITEM_POTION");
        Assert.Equal(StorageResult.Done, game.Storage.Release(ctx, 0, 0));
        Assert.Equal(potions + 1, Bag(scene, "ITEM_POTION"));
        Assert.Null(game.Storage.Read(0, 0));
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 5, 3)); // room in the party for the Surf user
        scene.GiveMon("SPECIES_WAILMER", 30, "MOVE_SURF");
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 5, 2, 0));
        var requiredMove = game.Storage.Release(ctx, 2, 0);
        Assert.Equal(StorageResult.KnowsRequiredMove, requiredMove);
        var screenOpen = Guarded();
        StorageResult Guarded()
        {
            scene.Call("LockPlayerFieldControls");
            try { return game.Storage.Release(ctx, 2, 0); } finally { scene.Call("UnlockPlayerFieldControls"); }
        }
        Assert.Equal(StorageResult.NotIdle, screenOpen);
        Assert.Equal(StorageResult.Invalid, game.Storage.Withdraw(ctx, 99, 0));
        cases.Add(new { feature = "boxes/edit-stored-pokemon-safely", refusals = new { lastAlive, mail, occupied, partyFull, requiredMove, notIdle = screenOpen },
            deposit = new { healed = false, hpLost = stored.HpLost, partyCompacted = true, checksumValid = true }, edit = "friendship 200, checksum valid, sanity check passes",
            moveAndSwap = true, withdraw = true, release = new { heldItemReturned = true } });
    }

    private static void VerifyStoredSummary(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        scene.ClearParty();
        scene.GiveMon("SPECIES_PIKACHU", 20, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_BULBASAUR", 20, "MOVE_TACKLE", "MOVE_GROWL");
        // Two free move slots (a level-20 Bulbasaur is given its learnset's last four moves)
        for (uint i = 2; i < 4; i++) scene.Call("SetMonMoveSlot", scene.PartyMon(1), 0, i);
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(scene.Context, 1, 0, 0));
        int relearner = 0, summaries = 0, stopMenu = 0;
        var boxSummaryIndices = new List<uint>();
        game.Functions.Hook("CB2_InitLearnMove", _ => relearner++);
        game.Functions.Wrap("ShowPokemonSummaryScreen", (c, next) => { summaries++; boxSummaryIndices.Add(c.Argument(2) & 0xFF); next(); });
        game.Functions.Hook("Task_MoveRelearner_Giveup_Answer", _ => stopMenu++);
        uint[] Stored() => [.. Enumerable.Range(0, 4).Select(i => (uint)game.Storage.Read(0, 0)!.Move(i))];
        uint[] before = Stored();
        var request = game.Summary.RequestBox(0, 0);
        scene.Until(() => request.State == SummaryRequestState.Active && summaries == 1, "the stored summary", 600);
        scene.Wait(180);
        scene.Press(FieldScene.Right, 60); scene.Press(FieldScene.Right, 60); // Information -> Skills -> Battle moves
        scene.Press(FieldScene.Start, 240);  // the relearner, for the stored Pokémon
        Assert.Equal(1, relearner);
        Assert.Equal(scene.Named("PC_MON_CHOSEN"), Memory.Read16(scene.Address("gSpecialVar_0x8004")));
        scene.Press(FieldScene.A, 240);      // the list's first level-up move
        scene.Press(FieldScene.A, 360);      // learn it into the free slot
        scene.Press(FieldScene.A, 120);
        uint[] after = Stored();
        var record = game.Storage.Read(0, 0)!;
        Assert.True(record.ChecksumValid);
        Assert.Equal(0u, before[2]);
        Assert.NotEqual(0u, after[2]);
        scene.Press(FieldScene.B, 0);
        for (int i = 0; i < 900 && stopMenu == 0; i++) scene.Frame();
        Assert.True(stopMenu > 0, "The relearner's stop menu never became active.");
        scene.Press(FieldScene.A, 240);      // stop: back to the stored Pokémon's summary
        Assert.Equal(2, summaries);
        Assert.Equal(scene.Named("PC_MON_CHOSEN"), boxSummaryIndices[1]);
        Assert.Equal(SummaryRequestState.Active, request.State);
        scene.Frame(FieldScene.B);
        scene.Until(() => request.State == SummaryRequestState.Completed, "the summary to close", 600);
        scene.Until(scene.Idle, "the field after the summary", 900);
        // An empty position is rejected
        var empty = game.Summary.RequestBox(0, 5);
        scene.Until(() => empty.State != SummaryRequestState.Queued && empty.State != SummaryRequestState.Active, "the refusal", 120);
        Assert.Equal(SummaryRequestState.Rejected, empty.State);
        cases.Add(new { feature = "boxes/stored-pokemon-summary-and-relearning", request = request.State, relearnerOpened = relearner, movesBefore = before, movesAfter = after,
            checksumValid = record.ChecksumValid, summaryReopenedFromBox = boxSummaryIndices, emptyPosition = empty.State,
            route = "Summary.RequestBox -> ShowPokemonSummaryScreen(SUMMARY_MODE_BOX, PC_MON_CHOSEN) -> Start -> CB2_InitLearnMove -> Task_MoveRelearner_Quit -> summary -> request callback" });
    }

    // --- evolution ---------------------------------------------------------------------------------------------------------

    private static void VerifyEvolutionRequests(FieldScene scene, List<object> cases)
    {
        var game = scene.Game;
        var ctx = scene.Context;
        uint S(string name) => scene.Species(name);
        scene.ClearParty();
        scene.GiveMon("SPECIES_BULBASAUR", 16, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_BULBASAUR", 15, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_EEVEE", 20, "MOVE_TACKLE");
        scene.GiveMon("SPECIES_BULBASAUR", 16, "MOVE_TACKLE");
        game.PartyActions.SetHeldItem(ctx, 3, scene.Item("ITEM_EVERSTONE"));
        var checks = new
        {
            level16 = game.Evolution.Check(ctx, 0, EvolutionTrigger.LevelUp),
            level15 = game.Evolution.Check(ctx, 1, EvolutionTrigger.LevelUp),
            everstone = game.Evolution.Check(ctx, 3, EvolutionTrigger.LevelUp),
            fireStone = game.Evolution.Check(ctx, 2, EvolutionTrigger.Item, scene.Item("ITEM_FIRE_STONE")),
            noSlot = game.Evolution.Check(ctx, 5, EvolutionTrigger.LevelUp),
        };
        Assert.Equal(new EvolutionCheck(S("SPECIES_IVYSAUR"), true), checks.level16);
        Assert.Equal(0u, checks.level15.Target);
        Assert.Equal(0u, checks.everstone.Target);
        Assert.Equal(new EvolutionCheck(S("SPECIES_FLAREON"), false), checks.fireStone);
        int scenes = 0;
        game.Functions.Hook("BeginEvolutionScene", _ => scenes++);
        // Level-up evolution, left to finish
        var levelUp = game.Evolution.Request(0, EvolutionTrigger.LevelUp);
        Drive(scene, () => levelUp.State is EvolutionRequestState.Completed or EvolutionRequestState.Cancelled, "the evolution to end", 6000, period: 60);
        scene.Until(scene.Idle, "the field after the evolution", 1200);
        Assert.Equal(EvolutionRequestState.Completed, levelUp.State);
        Assert.Equal(S("SPECIES_IVYSAUR"), SpeciesAt(scene, 0));
        // Stopped with B (held through the scene)
        // A second level-16 Bulbasaur, in slot 4
        scene.GiveMon("SPECIES_BULBASAUR", 16, "MOVE_TACKLE");
        var stopped = game.Evolution.Request(4, EvolutionTrigger.LevelUp);
        Drive(scene, () => stopped.State is not (EvolutionRequestState.Queued or EvolutionRequestState.Active), "the stopped evolution", 6000, key: FieldScene.B, period: 2);
        scene.Until(scene.Idle, "the field after the stopped evolution", 1200);
        Assert.Equal(EvolutionRequestState.Cancelled, stopped.State);
        Assert.Equal(S("SPECIES_BULBASAUR"), SpeciesAt(scene, 4));
        // An evolution item: refused without it in the bag; with it, used up, and B cannot stop it
        var noStone = game.Evolution.Request(2, EvolutionTrigger.Item, scene.Item("ITEM_FIRE_STONE"));
        scene.Until(() => noStone.State != EvolutionRequestState.Queued, "the refusal", 120);
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_FIRE_STONE"), 1));
        var stone = game.Evolution.Request(2, EvolutionTrigger.Item, scene.Item("ITEM_FIRE_STONE"));
        Drive(scene, () => stone.State is EvolutionRequestState.Completed or EvolutionRequestState.Cancelled, "the stone evolution", 6000, key: FieldScene.B, period: 2);
        scene.Until(scene.Idle, "the field after the stone evolution", 1200);
        Assert.Equal(EvolutionRequestState.Refused, noStone.State);
        Assert.Equal(EvolutionRequestState.Completed, stone.State);
        Assert.Equal(S("SPECIES_FLAREON"), SpeciesAt(scene, 2));
        Assert.Equal(0u, Bag(scene, "ITEM_FIRE_STONE"));
        // Refused: an Everstone holder, an empty slot
        var held = game.Evolution.Request(3, EvolutionTrigger.LevelUp);
        var empty = game.Evolution.Request(5, EvolutionTrigger.LevelUp);
        scene.Until(() => held.State != EvolutionRequestState.Queued && empty.State != EvolutionRequestState.Queued, "the refusals", 120);
        Assert.Equal(EvolutionRequestState.Refused, held.State);
        Assert.Equal(EvolutionRequestState.Refused, empty.State);
        Assert.Equal(3, scenes);
        cases.Add(new { feature = "evolution/request-and-complete-evolution", checks, levelUp = new { levelUp.State, levelUp.FromSpecies, levelUp.ToSpecies },
            stoppedWithB = new { stopped.State, species = SpeciesAt(scene, 4) }, fireStone = new { noStone = noStone.State, stone.State, bagAfter = 0, cancelBlocked = true },
            refusals = new { everstone = held.State, emptySlot = empty.State }, evolutionScenes = scenes });
    }

    // --- relearner ---------------------------------------------------------------------------------------------------------

    private sealed class AddMoveRule(uint species, uint move) : IRelearnerEligibility
    {
        public void Adjust(RelearnerQuery query, IList<uint> moves) { if (query.Species == species) moves.Add(move); }
    }

    private static void VerifyRelearner(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        var ctx = scene.Context;
        var relearner = game.MoveRelearner;
        bool enabled = variant == "enabled";
        scene.ClearParty();
        scene.GiveMon("SPECIES_IVYSAUR", 30, "MOVE_TACKLE");
        // Level-up: every learnset move at or below the level the Pokémon does not know, read independently from the learnset
        var levelUp = relearner.Moves(ctx, PokemonLocation.Party(0), RelearnerList.LevelUp);
        var expected = new List<uint>();
        uint[] known = MovesAt(scene, 0);
        void FromLearnset(uint species)
        {
            uint learnset = scene.Call("GetSpeciesLevelUpLearnset", species);
            int size = scene.Game.Layout.Struct("LevelUpMove").Size;
            var move = scene.Game.Layout.Struct("LevelUpMove")["move"];
            var lv = scene.Game.Layout.Struct("LevelUpMove")["level"];
            uint end = scene.Named("LEVEL_UP_MOVE_END");
            for (uint at = learnset; ; at += (uint)size)
            {
                uint id = move.Size == 2 ? Memory.Read16(at + (uint)move.Offset) : Memory.Read32(at + (uint)move.Offset);
                if (id == end || Memory.Read16(at + (uint)lv.Offset) > 30) break;
                if (!known.Contains(id) && !expected.Contains(id)) expected.Add(id);
            }
        }
        FromLearnset(scene.Species("SPECIES_IVYSAUR"));
        if (game.Config.Current(ctx, "P_PRE_EVO_MOVES") != 0) FromLearnset(scene.Species("SPECIES_BULBASAUR"));
        Assert.Equal(expected, levelUp);
        // The prompt agrees with the list for every list (one collector)
        var lists = Enum.GetValues<RelearnerList>().ToDictionary(list => list, list => new
        {
            active = relearner.IsActive(ctx, list),
            moves = relearner.Moves(ctx, PokemonLocation.Party(0), list),
            prompt = scene.Call("HasMoveToRelearn", scene.PartyMon(0), scene.Named(list switch
            {
                RelearnerList.LevelUp => "MOVE_RELEARNER_LEVEL_UP_MOVES", RelearnerList.Egg => "MOVE_RELEARNER_EGG_MOVES",
                RelearnerList.Machine => "MOVE_RELEARNER_TM_MOVES", _ => "MOVE_RELEARNER_TUTOR_MOVES",
            })) != 0,
        });
        foreach (var (list, result) in lists) Assert.Equal(result.moves.Count > 0, result.prompt);
        Assert.True(lists[RelearnerList.LevelUp].active);
        Assert.Equal(enabled, lists[RelearnerList.Egg].active);
        Assert.Equal(enabled, lists[RelearnerList.Tutor].active);
        if (enabled) Assert.True(lists[RelearnerList.Machine].active);
        // The machine list: the bag's TMs only, every compatible one from a script
        var machineScript = relearner.Moves(ctx, PokemonLocation.Party(0), RelearnerList.Machine, fromScript: true);
        Assert.True(machineScript.Count >= lists[RelearnerList.Machine].moves.Count);
        Assert.Equal(1u, scene.Call("AddBagItem", scene.Item("ITEM_TM06"), 1)); // Toxic, which Ivysaur learns
        var machineWithToxic = relearner.Moves(ctx, PokemonLocation.Party(0), RelearnerList.Machine);
        Assert.Contains(scene.Move("MOVE_TOXIC"), machineWithToxic);
        Assert.Contains(scene.Move("MOVE_TOXIC"), machineScript);
        // A stored Pokémon reads the same
        scene.GiveMon("SPECIES_PIKACHU", 10, "MOVE_TACKLE");
        Assert.Equal(StorageResult.Done, game.Storage.Deposit(ctx, 0, 0, 0));
        var stored = relearner.Moves(ctx, PokemonLocation.Stored(0, 0), RelearnerList.LevelUp);
        Assert.Equal(levelUp, stored);
        // A mod's rule: Surf for Ivysaur in its level-up list; the game's prompt and list follow it
        relearner.AddEligibility(RelearnerList.LevelUp, new AddMoveRule(scene.Species("SPECIES_IVYSAUR"), scene.Move("MOVE_SURF")));
        var withRule = relearner.Moves(ctx, PokemonLocation.Stored(0, 0), RelearnerList.LevelUp);
        Assert.Equal(levelUp.Append(scene.Move("MOVE_SURF")), withRule);
        // A Pokémon that knows every level-up move has nothing to relearn, unless a rule adds one
        scene.GiveMon("SPECIES_MAGIKARP", 5, "MOVE_SPLASH");
        int karp = (int)scene.Call("CalculatePlayerPartyCount") - 1;
        uint karpBefore = scene.Call("HasMoveToRelearn", scene.PartyMon(karp), scene.Named("MOVE_RELEARNER_LEVEL_UP_MOVES"));
        relearner.AddEligibility(RelearnerList.LevelUp, new AddMoveRule(scene.Species("SPECIES_MAGIKARP"), scene.Move("MOVE_BOUNCE")));
        uint karpAfter = scene.Call("HasMoveToRelearn", scene.PartyMon(karp), scene.Named("MOVE_RELEARNER_LEVEL_UP_MOVES"));
        Assert.Equal(0u, karpBefore);
        Assert.NotEqual(0u, karpAfter);
        cases.Add(new { feature = "teachable/move-relearner-eligibility", variant, levelUp, expectedFromLearnset = expected,
            lists = lists.ToDictionary(p => p.Key.ToString(), p => new { p.Value.active, count = p.Value.moves.Count, p.Value.prompt }),
            machine = new { fromBag = machineWithToxic, fromScriptCount = machineScript.Count }, storedSameAsParty = true, modRule = new { withRule, magikarpPrompt = new { karpBefore, karpAfter } } });
    }
}
