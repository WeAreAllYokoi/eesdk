using System.IO.Compression;
using ADMG101.Modding.Binding;
using GBARenderer;
using GBARenderer.Reference;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Developer tools (game.DeveloperTools), EE_R38_VERIFY_FEATURE=c-tests/<debug-field|debug-battle|quickstart|visualizer>/...:
    // the Expansion's own debug menu, battle debug menu, quickstart and sprite visualizer, opened only by a session, driven by
    // the game's own frame loop (FrameHarness) and, where a menu is the feature, by its own keys.
    private static object VerifyDeveloperTools(ExpansionGame game, ExpansionGame other, GameAssemblyBinding binding, GuestContext context, string output, string feature)
    {
        var h = new FrameHarness(game, context);
        h.AfterCallbacks = () => h.Call("MapMusicMain"); // AgbMain's map music step: DoWarp waits for BGMusicStopped
        var tools = game.DeveloperTools;
        try
        {
            object result = feature switch
            {
                "debug-field/debug-warp" => DebugWarp(game, other, h),
                "debug-field/inspect-flags-and-variables" => InspectFlagsAndVars(game, h),
                "debug-field/generate-items-pokemon-or-eggs" => GenerateItemsPokemonEggs(game, h),
                "debug-field/trainer-and-randomizer-inspection" => TrainerAndRandomizer(game, h),
                "debug-field/time-and-daily-event-debugging" => TimeAndDailyEvents(game, binding, h, output),
                "debug-battle/inspect-active-battlers" => InspectBattlers(game, h),
                "debug-battle/edit-development-battle-state" => EditBattleState(game, h),
                "debug-battle/force-a-test-battle-result" => ForceBattleResult(game, h),
                "quickstart/skip-the-ordinary-opening" => QuickstartSkip(game, h),
                "quickstart/choose-starting-location-and-party" => QuickstartDefinition(game, h),
                "quickstart/quickstart-development-display" => QuickstartDisplay(game, h, output),
                "visualizer/species-and-appearance-preview" => VisualizerAppearance(game, h),
                "visualizer/animation-preview" => VisualizerAnimation(game, h),
                "visualizer/background-and-icon-preview" => VisualizerBackgroundAndIcon(game, h),
                _ => throw new InvalidOperationException("No developer-tools test for " + feature),
            };
            return new { result, frames = h.Frames };
        }
        finally
        {
            GameDeveloperTools.Current?.End();
            h.FreeAll();
        }
    }

    private static bool IsDeveloperToolsFeature(string feature) =>
        feature.StartsWith("debug-field/", StringComparison.Ordinal) || feature.StartsWith("debug-battle/", StringComparison.Ordinal)
        || feature.StartsWith("quickstart/", StringComparison.Ordinal) || feature.StartsWith("visualizer/", StringComparison.Ordinal);

    // ---------- shared helpers ----------

    private static void Press(FrameHarness h, ushort key, int settle = 2)
    {
        h.Frame(key);
        for (int i = 0; i < settle; i++) h.Frame();
    }

    /// <summary>Field input once the field has run its on-frame map scripts (a map's first input frame can go to one: Route 101's
    /// TryRunOnFrameMapScript returns TRUE once after a warp, and the keys of that frame are not read).</summary>
    private static void FieldKeys(FrameHarness h, ushort keys)
    {
        for (int i = 0; i < 8; i++) h.Frame();
        h.Until(h.Idle, "an idle field before the keys", 300);
        h.Frame(keys);
    }

    private static string Tasks(ExpansionGame game, FrameHarness h)
    {
        var task = game.Layout.Struct("Task");
        var names = new List<string>();
        for (uint i = 0; i < h.Named("NUM_TASKS"); i++)
        {
            uint at = h.Address("gTasks") + i * (uint)task.Size;
            if (game.Layout.Access("Task", "isActive").ReadUInt(at) != 0) names.Add(game.Symbols.Function(game.Layout.Access("Task", "func").ReadUInt(at)));
        }
        return string.Join(",", names);
    }

    private static uint MonData(FrameHarness h, uint mon, string field) => h.Call("GetMonData2", mon, h.Named("MON_DATA_" + field));

    private static bool TaskRunning(ExpansionGame game, FrameHarness h, string function)
    {
        var task = game.Layout.Struct("Task");
        uint tasks = h.Address("gTasks"), target = h.Address(function) & ~1u;
        for (uint i = 0; i < h.Named("NUM_TASKS"); i++)
        {
            uint at = tasks + i * (uint)task.Size;
            if (game.Layout.Access("Task", "isActive").ReadUInt(at) != 0 && (game.Layout.Access("Task", "func").ReadUInt(at) & ~1u) == target) return true;
        }
        return false;
    }

    private static uint Location(FrameHarness h) => Memory.Read32(h.Save1Field("location"));

    private static (uint X, uint Y) Position(ExpansionGame game, FrameHarness h)
    {
        uint pos = h.Save1Field("pos");
        return (Memory.Read16(pos + (uint)game.Layout.Struct("Coords16")["x"].Offset), Memory.Read16(pos + (uint)game.Layout.Struct("Coords16")["y"].Offset));
    }

    private static string PlayerName(ExpansionGame game, FrameHarness h)
    {
        uint at = Memory.Read32(h.Address("gSaveBlock2Ptr")) + (uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset;
        var bytes = new List<byte>();
        for (uint i = 0; i <= h.Named("PLAYER_NAME_LENGTH") && Memory.Read8(at + i) != 0xFF; i++) bytes.Add(Memory.Read8(at + i));
        return Convert.ToHexString([.. bytes]);
    }

    private static string Encoded(ExpansionGame game, string text)
    {
        byte[] bytes = ScriptEncoding.For(game.Layout).EncodeText(text);
        int end = Array.IndexOf(bytes, (byte)0xFF);
        return Convert.ToHexString(end >= 0 ? bytes[..end] : bytes);
    }

    private static uint Gender(ExpansionGame game, FrameHarness h) =>
        Memory.Read8(Memory.Read32(h.Address("gSaveBlock2Ptr")) + (uint)game.Layout.Struct("SaveBlock2")["playerGender"].Offset);

    private static void FieldStart(FrameHarness h, string species = "SPECIES_MUDKIP", uint level = 20)
    {
        h.StartPrivateGame();
        h.GiveMon(species, level);
        h.Warp("MAP_ROUTE101", 10, 10);
    }

    // ---------- debug-field ----------

    private static object DebugWarp(ExpansionGame game, ExpansionGame other, FrameHarness h)
    {
        FieldStart(h);
        // Ordinary play: R+START does not open the debug menu (the start menu opens instead; closed with B)
        FieldKeys(h, FrameHarness.Start | 0x100 /* R */);
        for (int i = 0; i < 20; i++) h.Frame();
        Assert.Equal(0u, h.Call("ADMG_IsFieldDebugMenuOpen"));
        for (int i = 0; !h.Idle(); i++) { if (i > 600) throw new TimeoutException("the start menu did not close"); h.Frame(i % 2 == 0 ? FrameHarness.B : (ushort)0); }

        var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu);
        // One session at a time, owned by the mod that began it
        var second = Assert.Throws<InvalidOperationException>(() => other.DeveloperTools.BeginSession(DeveloperTool.All));
        Assert.Contains("native-proof-a", second.Message);

        // The upstream menu by its own keys: R+START, Utilities, Warp to map warp, map group, map number, warp 0
        MapId target = game.Ids.Maps["MAP_OLDALE_TOWN"];
        uint group = target.Value >> 8, number = target.Value & 0xFF;
        FieldKeys(h, FrameHarness.Start | 0x100);
        h.Until(() => h.Call("ADMG_IsFieldDebugMenuOpen") != 0, "the debug menu opened by R+START", 30);
        for (int i = 0; i < 10; i++) h.Frame();
        Press(h, FrameHarness.A, 4);                    // Utilities…
        h.Log("tasks " + Tasks(game, h));
        Press(h, FrameHarness.Down, 2);
        Press(h, FrameHarness.A, 4);                    // Warp to map warp…
        h.Log("tasks " + Tasks(game, h));
        for (uint i = 0; i < group; i++) Press(h, FrameHarness.Up);
        Press(h, FrameHarness.A, 4);
        for (uint i = 0; i < number; i++) Press(h, FrameHarness.Up);
        Press(h, FrameHarness.A, 4);
        uint selectionOpen = h.Call("ADMG_IsFieldDebugMenuOpen");
        h.Log($"warp selection: menu open {selectionOpen}, location {Location(h):X}, group {group} number {number}, tasks {Tasks(game, h)}");
        Press(h, FrameHarness.A, 4);                    // warp 0
        uint lockedAfter = h.Call("ArePlayerFieldControlsLocked");
        h.Log($"after warp 0: callback2 {h.Callback2}, location {Location(h):X}, locked {lockedAfter}, tasks {Tasks(game, h)}");
        h.Until(() => h.OnCallback("CB2_Overworld") && Location(h) == target.Value, "the debug menu's warp to MAP_OLDALE_TOWN", 900);
        for (int i = 0; i < 120; i++) h.Frame();
        uint lockedThere = h.Call("ArePlayerFieldControlsLocked"), scriptRunning = h.Call("ScriptContext_IsEnabled");
        h.Log($"at Oldale: idle {h.Idle()}, locked {lockedThere}, script enabled {scriptRunning}, tasks {Tasks(game, h)}");
        h.Until(h.Idle, "the debug menu's warp to MAP_OLDALE_TOWN", 900);
        Assert.Equal(target.Value, Location(h));
        Assert.Equal(0u, h.Call("ADMG_IsFieldDebugMenuOpen"));
        var menuWarp = Position(game, h);

        // The API: a map warp, a tile, and refusals
        MapId littleroot = game.Ids.Maps["MAP_LITTLEROOT_TOWN"];
        Assert.Equal(DeveloperToolsStatus.Refused, session.Field.Warp(h.Context, littleroot, 99).Status);
        Assert.True(session.Field.Warp(h.Context, littleroot, 0).Succeeded);
        h.Until(h.Idle, "the API warp to MAP_LITTLEROOT_TOWN warp 0", 900);
        Assert.Equal(littleroot.Value, Location(h));
        MapId route = game.Ids.Maps["MAP_ROUTE101"];
        Assert.True(session.Field.WarpTo(h.Context, route, 9, 12).Succeeded);
        h.Until(h.Idle, "the API warp to Route 101 (9, 12)", 900);
        Assert.Equal(route.Value, Location(h));
        var tile = Position(game, h);
        Assert.Equal((9u, 12u), tile);
        Assert.True(session.Field.OpenMenu(h.Context).Succeeded);
        Assert.NotEqual(0u, h.Call("ADMG_IsFieldDebugMenuOpen"));
        Assert.Equal(DeveloperToolsStatus.WrongState, session.Field.OpenMenu(h.Context).Status); // not over an open menu
        Press(h, FrameHarness.B, 4);                    // the menu's own close
        h.Until(h.Idle, "the debug menu closed with B", 300);
        Assert.Equal(0u, h.Call("ADMG_IsFieldDebugMenuOpen"));
        session.End();
        Assert.Equal(DeveloperToolsStatus.SessionEnded, session.Field.WarpTo(h.Context, route, 10, 10).Status);
        FieldKeys(h, FrameHarness.Start | 0x100);
        for (int i = 0; i < 20; i++) h.Frame();
        Assert.Equal(0u, h.Call("ADMG_IsFieldDebugMenuOpen")); // closed again after the session
        return new { menuWarp = new { map = "MAP_OLDALE_TOWN", group, number, warp = 0, position = new[] { menuWarp.X, menuWarp.Y } },
            apiWarp = "MAP_LITTLEROOT_TOWN warp 0", apiTile = new[] { tile.X, tile.Y }, secondOwnerRefused = second.Message,
            fixture = "R+START sent in one frame (the harness sets new and held keys together); the warp keys are the menu's own" };
    }

    private static object InspectFlagsAndVars(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu);
        var field = session.Field;
        uint badge = game.Flags.IdOf("FLAG_BADGE01_GET");
        var before = field.InspectFlag(h.Context, badge);
        Assert.Equal(("FLAG_BADGE01_GET", 1u, true), (before.Name, before.Value, before.Saved));
        Assert.True(field.SetFlag(h.Context, badge, false).Succeeded);
        Assert.Equal(0u, h.Call("FlagGet", badge));
        Assert.Equal(0u, field.InspectFlag(h.Context, badge).Value);
        Assert.True(field.SetFlag(h.Context, badge, true).Succeeded);
        Assert.Equal(1u, h.Call("FlagGet", badge));

        uint saved = game.Vars.IdOf("VAR_LITTLEROOT_INTRO_STATE"), temp = game.Vars.IdOf("VAR_0x8004");
        Assert.True(field.SetVar(h.Context, saved, 3).Succeeded);
        Assert.True(field.SetVar(h.Context, temp, 0x1234).Succeeded);
        var savedVar = field.InspectVar(h.Context, saved);
        var tempVar = field.InspectVar(h.Context, temp);
        Assert.Equal((3u, true), (savedVar.Value, savedVar.Saved));
        Assert.Equal((0x1234u, false), (tempVar.Value, tempVar.Saved));
        Assert.Equal(3u, h.Call("VarGet", saved));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.InspectFlag(h.Context, 0xFFFF));

        // The menu's own Flags & Vars page reads the same state: open it (R+START, Flags & Vars) and back out with B
        FieldKeys(h, FrameHarness.Start | 0x100);
        h.Until(() => h.Call("ADMG_IsFieldDebugMenuOpen") != 0, "the debug menu", 30);
        for (int i = 0; i < 8; i++) Press(h, FrameHarness.Down, 1);
        Press(h, FrameHarness.A, 6);                    // Flags & Vars…
        Assert.NotEqual(0u, h.Call("ADMG_IsFieldDebugMenuOpen"));
        Press(h, FrameHarness.B, 4);
        Press(h, FrameHarness.B, 4);
        h.Until(h.Idle, "the debug menu closed", 300);
        session.End();
        Assert.Equal(DeveloperToolsStatus.SessionEnded, field.SetFlag(h.Context, badge, false).Status);
        Assert.Equal(1u, h.Call("FlagGet", badge));
        return new { flag = before, savedVar, tempVar };
    }

    private static object GenerateItemsPokemonEggs(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu);
        var field = session.Field;
        int potion = game.Ids.Items["ITEM_POTION"];
        Assert.True(field.GiveItem(h.Context, potion, 5).Succeeded);
        Assert.NotEqual(0u, h.Call("CheckBagHasItem", (uint)potion, 5));
        Assert.Equal(DeveloperToolsStatus.Refused, field.GiveItem(h.Context, (int)h.Named("ITEMS_COUNT"), 1).Status);

        uint pikachu = (uint)game.Ids.Species["SPECIES_PIKACHU"];
        var mon = field.GivePokemon(h.Context, new PokemonCreation { Species = pikachu, Level = 12, IsShiny = true });
        Assert.Equal(GiveDestination.Party, mon.Destination);
        uint slot = (uint)mon.PartySlot!.Value;
        Assert.Equal((pikachu, 12u), (MonData(h, h.PlayerMon(slot), "SPECIES"), MonData(h, h.PlayerMon(slot), "LEVEL")));
        Assert.True(mon.Pokemon.IsShiny);

        uint togepi = (uint)game.Ids.Species["SPECIES_TOGEPI"];
        var egg = field.GiveEgg(h.Context, togepi);
        Assert.Equal(GiveDestination.Party, egg.Destination);
        uint eggSlot = (uint)egg.PartySlot!.Value;
        Assert.Equal(togepi, MonData(h, h.PlayerMon(eggSlot), "SPECIES"));
        Assert.Equal(1u, MonData(h, h.PlayerMon(eggSlot), "IS_EGG"));

        // Daycare egg: refused with no parents, made ready with two compatible ones (the game's own TriggerPendingDaycareEgg)
        var none = field.GiveDaycareEgg(h.Context);
        Assert.Equal(DeveloperToolsStatus.Refused, none.Status);
        h.GiveMon("SPECIES_DITTO", 30);
        h.GiveMon("SPECIES_ZIGZAGOON", 30);
        uint daycare = h.Save1Field("daycare");
        uint daycareMon = (uint)game.Layout.Struct("DaycareMon").Size, mons = daycare + (uint)game.Layout.Struct("DayCare")["mons"].Offset;
        uint count = h.Call("CalculatePlayerPartyCount");
        h.Call("StorePokemonInDaycare", h.PlayerMon(count - 1), mons);
        h.Call("StorePokemonInDaycare", h.PlayerMon(count - 2), mons + daycareMon);
        uint pending = game.Flags.IdOf("FLAG_PENDING_DAYCARE_EGG");
        Assert.Equal(0u, h.Call("FlagGet", pending));
        Assert.True(field.GiveDaycareEgg(h.Context).Succeeded);
        Assert.Equal(1u, h.Call("FlagGet", pending));
        return new { potion = 5, pikachu = new { slot, level = 12, shiny = true }, egg = new { slot = eggSlot, species = "SPECIES_TOGEPI" },
            daycareEgg = new { withoutParents = none.Detail, withDittoAndZigzagoon = "FLAG_PENDING_DAYCARE_EGG set" } };
    }

    private static object TrainerAndRandomizer(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu);
        var field = session.Field;
        int calvin = game.Ids.Trainers["TRAINER_CALVIN_1"];
        var before = field.InspectTrainer(h.Context, calvin);
        var record = game.Trainers[calvin];
        Assert.Equal("TRAINER_CALVIN_1", before.ConstantName);
        Assert.False(before.Defeated);
        Assert.Equal(record.Party.Count, before.Party.Count);
        Assert.Equal(record.Party.Select(m => m.Species), before.Party.Select(m => m.Species));
        Assert.NotEmpty(before.Party);
        h.Call("SetTrainerFlag", (uint)calvin);
        Assert.True(field.InspectTrainer(h.Context, calvin).Defeated);

        // The randomizer pages: 27 draws of the game's own built-in options, as "Test Species/Item Randomizer" lists them
        var random = game.RandomGeneration;
        var species = field.SampleSpecies(h.Context, random.BuiltIn("SPECIES_GENERATOR_NO_SUPERMONS"));
        Assert.Equal(27, species.Count);
        // a sampled search may give up on a draw (SearchExhausted, the game's own report); most draws must succeed
        Assert.All(species, s => Assert.NotEqual(RandomGenerationStatus.NoEligibleCandidate, s.Status));
        Assert.True(species.Count(s => s.Status == RandomGenerationStatus.Generated) >= 20, "too few species draws succeeded");
        Assert.All(species.Where(s => s.Status == RandomGenerationStatus.Generated), s => Assert.InRange(s.Id, 1u, h.Named("NUM_SPECIES") - 1));
        var items = field.SampleItems(h.Context, random.BuiltIn("ITEM_GENERATOR_STANDARD"));
        Assert.Equal(27, items.Count);
        Assert.All(items, i => Assert.InRange(i.Id, 0u, h.Named("ITEMS_COUNT") - 1));
        return new { trainer = new { before.ConstantName, before.Name, party = before.Party, defeatedAfterFlag = true },
            species = species.Select(s => s.Id), items = items.Select(i => i.Id) };
    }

    private static object TimeAndDailyEvents(ExpansionGame game, GameAssemblyBinding binding, FrameHarness h, string output)
    {
        FieldStart(h);
        // The fake clock: host-backed feature state and OW_USE_FAKE_RTC, as the time-encounter tests set it up
        string savePath = Path.Combine(output, "dev-tools-time-save-" + Guid.NewGuid().ToString("N") + ".sav");
        var save = NativeSaveGateway.Open(savePath, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1, game.Layout.Descriptor, owner => owner != "platform:native-section");
        save.AttachFeatureState(binding);
        game.Config.Configure("OW_USE_FAKE_RTC", 1u);
        Assert.True(game.Clock.IsActive(h.Context));
        game.Clock.SetTime(h.Context, new DateTime(2024, 8, 5, 12, 0, 0)); // a Monday, midday

        var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu);
        var field = session.Field;
        var cases = new List<object>();
        foreach (var (time, name) in new[] { (DebugTimeOfDay.Night, "TIME_NIGHT"), (DebugTimeOfDay.Morning, "TIME_MORNING"), (DebugTimeOfDay.Evening, "TIME_EVENING") })
        {
            Assert.True(field.SetTimeOfDay(h.Context, time).Succeeded);
            h.Until(h.Idle, "the map reloaded after " + time, 900);
            Assert.Equal(h.Named(name), h.Call("GetTimeOfDay"));
            cases.Add(new { time = time.ToString(), clock = game.Clock.GetTime(h.Context) });
        }
        uint rtc = h.Call("FakeRtc_GetCurrentTime");
        Assert.True(field.SetWeekday(h.Context, (int)h.Named("WEEKDAY_FRI")).Succeeded);
        h.Until(h.Idle, "the map reloaded after the weekday", 900);
        Assert.Equal(h.Named("WEEKDAY_FRI"), game.Layout.Access("SiiRtcInfo", "dayOfWeek").ReadUInt(rtc));

        // Redo daily events: the game's DoDailyEvents(1) clears the daily flags
        var daily = game.Ids.Flags.First(f => f.Key.StartsWith("FLAG_DAILY_", StringComparison.Ordinal) && game.Flags.Kind((ushort)f.Value) != FlagVarKind.Invalid);
        h.Call("FlagSet", (uint)daily.Value);
        int calls = 0; uint days = 0;
        game.Functions.Wrap("DoDailyEvents", (c, next) => { calls++; days = c.Argument(0); next(); });
        Assert.True(field.RedoDailyEvents(h.Context).Succeeded);
        h.Until(h.Idle, "the map reloaded after the daily events", 900);
        Assert.Equal((1, 1u), (calls, days));
        Assert.Equal(0u, h.Call("FlagGet", (uint)daily.Value));
        Assert.Equal(game.Ids.Maps["MAP_ROUTE101"].Value, Location(h));
        return new { timesOfDay = cases, weekday = "WEEKDAY_FRI", dailyFlagCleared = daily.Key };
    }

    // ---------- debug-battle ----------

    // HandleInputChooseAction is a static of several controllers: compare the function the address names
    private static bool AtActionChoice(FrameHarness h) => h.OnCallback("BattleMainCB2")
        && h.Game.Symbols.Function(Memory.Read32(h.Address("gBattleMainFunc"))) is "HandleTurnActionSelectionState"
        && (h.Game.Symbols.Function(Memory.Read32(h.Address("gBattlerControllerFuncs"))) ?? "").StartsWith("HandleInputChooseAction", StringComparison.Ordinal);

    private static void WildBattleToActionChoice(FrameHarness h, string species, uint level)
    {
        h.StartScriptedWildBattle(species, level);
        for (int i = 0; !AtActionChoice(h); i++)
        {
            if (i % 100 == 0) h.Log($"battle main {h.Game.Symbols.Function(Memory.Read32(h.Address("gBattleMainFunc")))} controller0 {h.Game.Symbols.Function(Memory.Read32(h.Address("gBattlerControllerFuncs")))}");
            if (i >= 3000) throw new TimeoutException("Did not reach the player's first action choice in 3000 frames.");
            // the intro messages wait for A (Controller_WaitForString); never A once the action choice is up
            bool message = (h.Game.Symbols.Function(Memory.Read32(h.Address("gBattlerControllerFuncs"))) ?? "").StartsWith("Controller_WaitForString", StringComparison.Ordinal);
            h.Frame(message && i % 2 == 0 ? FrameHarness.A : (ushort)0);
        }
        for (int i = 0; i < 4; i++) h.Frame();
    }

    private static void UntilBattleDebug(FrameHarness h, DeveloperSession session, BattleDebugState state, string what) =>
        h.Until(() => session.Battle.State(h.Context) == state, what, 300);

    private static object InspectBattlers(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        WildBattleToActionChoice(h, "SPECIES_ZIGZAGOON", 5);
        // Ordinary play: SELECT does not open the battle debug menu
        Press(h, 0x4 /* SELECT */, 20);
        Assert.True(AtActionChoice(h));
        Assert.Equal(0u, h.Call("ADMG_GetBattleDebugMenuState"));

        var session = game.DeveloperTools.BeginSession(DeveloperTool.BattleMenu);
        var battle = session.Battle;
        var battlers = battle.Query(h.Context);
        Assert.Equal(2, battlers.Count);
        Assert.Equal(((int)game.Ids.Species["SPECIES_MUDKIP"], 20), (battlers[0].Species, battlers[0].Level));
        Assert.Equal(((int)game.Ids.Species["SPECIES_ZIGZAGOON"], 5), (battlers[1].Species, battlers[1].Level));
        Assert.Equal((int)MonData(h, h.PlayerMon(0), "HP"), battlers[0].Hp);
        Assert.Equal((int)MonData(h, h.EnemyMon(0), "MAX_HP"), battlers[1].MaxHp);
        Assert.All(battlers, b => Assert.All(b.StatStages, s => Assert.Equal((int)h.Named("DEFAULT_STAT_STAGE"), s)));

        // SELECT now opens the upstream menu; R shows the next battler; SELECT closes it
        Press(h, 0x4, 2);
        UntilBattleDebug(h, session, BattleDebugState.Open, "the battle debug menu by SELECT");
        Assert.Equal(0, battle.SelectedBattler(h.Context));
        Press(h, 0x100 /* R */, 2);
        Assert.Equal(1, battle.SelectedBattler(h.Context));
        Press(h, 0x4, 2);
        h.Until(() => AtActionChoice(h) && battle.State(h.Context) == BattleDebugState.Closed, "back at the action choice after SELECT", 600);

        // Open as a request: queued, then open at the next action choice; closed by the API
        Assert.True(battle.Open(h.Context).Succeeded);
        Assert.Equal(BattleDebugState.Queued, battle.State(h.Context));
        UntilBattleDebug(h, session, BattleDebugState.Open, "the requested battle debug menu");
        Assert.Equal(1, battle.SelectedBattler(h.Context)); // the menu keeps the last battler (gBattleStruct->debugBattler)
        Assert.True(battle.Close(h.Context).Succeeded);
        h.Until(() => AtActionChoice(h), "back at the action choice after Close", 600);
        Assert.Equal(battlers.Select(b => b.Hp), battle.Query(h.Context).Select(b => b.Hp)); // looking changes nothing
        return new { battlers };
    }

    private static object EditBattleState(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.BattleMenu);
        var battle = session.Battle;
        uint leftovers = (uint)game.Ids.Items["ITEM_LEFTOVERS"], surf = (uint)game.Ids.Moves["MOVE_SURF"];
        uint paralysis = h.Named("STATUS1_PARALYSIS"), speed = h.Named("STAT_SPEED");

        // Battle 1: HP, status, stat stage and held item, then the edit decides the battle (one hit at 1 HP wins it)
        WildBattleToActionChoice(h, "SPECIES_ZIGZAGOON", 5);
        Assert.Equal(DeveloperToolsStatus.WrongState, battle.Apply(h.Context, 1, BattleDebugField.Hp, 1).Status); // only while open
        Assert.True(battle.Open(h.Context).Succeeded);
        UntilBattleDebug(h, session, BattleDebugState.Open, "the battle debug menu");
        int maxHp = battle.Query(h.Context)[1].MaxHp;
        Assert.Equal(DeveloperToolsStatus.Refused, battle.Apply(h.Context, 1, BattleDebugField.Hp, maxHp + 1).Status);
        Assert.Equal(DeveloperToolsStatus.Refused, battle.Apply(h.Context, 0, BattleDebugField.StatStage, 13, (int)speed).Status);
        Assert.Equal(DeveloperToolsStatus.Refused, battle.Apply(h.Context, 4, BattleDebugField.Hp, 1).Status);
        Assert.True(battle.Apply(h.Context, 1, BattleDebugField.Hp, 1).Succeeded);
        Assert.True(battle.Apply(h.Context, 1, BattleDebugField.Status1, (int)paralysis).Succeeded);
        Assert.True(battle.Apply(h.Context, 0, BattleDebugField.StatStage, 12, (int)speed).Succeeded);
        Assert.True(battle.Apply(h.Context, 0, BattleDebugField.HeldItem, (int)leftovers).Succeeded);
        Assert.True(battle.Close(h.Context).Succeeded);
        h.Until(() => AtActionChoice(h), "back at the action choice", 600);
        var after = battle.Query(h.Context);
        Assert.Equal((1, paralysis), (after[1].Hp, after[1].Status1 & paralysis));
        Assert.Equal(12, after[0].StatStages[(int)speed]);
        Assert.Equal((int)leftovers, after[0].HeldItem);
        // The menu's own UpdateMonData wrote the changed battlers back to their party Pokémon
        Assert.Equal(1u, MonData(h, h.EnemyMon(0), "HP"));
        Assert.Equal(paralysis, MonData(h, h.EnemyMon(0), "STATUS") & paralysis);
        Assert.Equal(leftovers, MonData(h, h.PlayerMon(0), "HELD_ITEM"));
        int won = 0;
        game.Functions.Wrap("HandleEndTurn_BattleWon", (c, next) => { won++; next(); });
        h.PlayUntilIdle("the edited battle", 20_000);
        Assert.Equal(1, won);
        Assert.Equal(h.Named("B_OUTCOME_WON"), Memory.Read8(h.Address("gBattleOutcome")) & 0x7Fu);

        // Battle 2: a move and its PP, written back to the party; the battle is then ended by ForceResult (see the finding below)
        WildBattleToActionChoice(h, "SPECIES_ZIGZAGOON", 5);
        Assert.True(battle.Open(h.Context).Succeeded);
        UntilBattleDebug(h, session, BattleDebugState.Open, "the battle debug menu");
        Assert.True(battle.Apply(h.Context, 0, BattleDebugField.Move, (int)surf, 1).Succeeded);
        Assert.True(battle.Apply(h.Context, 0, BattleDebugField.Pp, 5, 1).Succeeded);
        Assert.Equal(DeveloperToolsStatus.Refused, battle.Apply(h.Context, 0, BattleDebugField.Move, (int)h.Named("MOVES_COUNT"), 1).Status);
        Assert.True(battle.Close(h.Context).Succeeded);
        h.Until(() => AtActionChoice(h), "back at the action choice", 600);
        var moved = battle.Query(h.Context)[0];
        Assert.Equal(((int)surf, 5), (moved.Moves[1], moved.Pp[1]));
        Assert.Equal(surf, h.Call("GetMonData2", h.PlayerMon(0), h.Named("MON_DATA_MOVE1") + 1)); // MON_DATA_MOVE2
        // The edited moveset is the turn's baseline: the battle plays on to its end instead of stalling
        won = 0;
        h.PlayUntilIdle("the move-edited battle", 20_000);
        Assert.Equal(1, won);
        return new { battle1 = new { enemy = new { hp = 1, status1 = paralysis }, player = new { speedStage = 12, heldItem = "ITEM_LEFTOVERS" }, outcome = "won with the first hit" },
            battle2 = new { move2 = "MOVE_SURF", pp2 = 5, writtenBack = true, ended = "won by playing on" },
            refused = new[] { "HP above max", "stat stage 13", "battler 4", "move MOVES_COUNT", "edit while closed" },
            fix = "Changing a move slot stalled the next turn: the recorder's moveset check refused a move outside the turn-start moveset every frame. The debug edit now makes the edited moveset the baseline (patch 0116)." };
    }

    private static object ForceBattleResult(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.BattleMenu);
        var battle = session.Battle;
        var paths = new Dictionary<string, int>();
        foreach (string end in new[] { "HandleEndTurn_BattleWon", "HandleEndTurn_RanFromBattle", "HandleEndTurn_BattleLost" })
            game.Functions.Wrap(end, (c, next) => { paths[end] = paths.GetValueOrDefault(end) + 1; next(); });
        var results = new List<object>();
        foreach (var (outcome, constant, path) in new[] { (BattleDebugOutcome.Won, "B_OUTCOME_WON", "HandleEndTurn_BattleWon"),
                     (BattleDebugOutcome.Ran, "B_OUTCOME_RAN", "HandleEndTurn_RanFromBattle"), (BattleDebugOutcome.Lost, "B_OUTCOME_LOST", "HandleEndTurn_BattleLost") })
        {
            WildBattleToActionChoice(h, "SPECIES_ZIGZAGOON", 5);
            Assert.Equal(DeveloperToolsStatus.WrongState, battle.ForceResult(h.Context, outcome).Status);
            Assert.True(battle.Open(h.Context).Succeeded);
            UntilBattleDebug(h, session, BattleDebugState.Open, "the battle debug menu");
            Assert.True(battle.ForceResult(h.Context, outcome).Succeeded);
            h.PlayUntilIdle("the forced " + outcome, 20_000);
            Assert.Equal(h.Named(constant), Memory.Read8(h.Address("gBattleOutcome")) & 0x7Fu);
            Assert.Equal(1, paths.GetValueOrDefault(path));
            results.Add(new { outcome = outcome.ToString(), exitPath = path, map = game.Ids.Maps.NameOf(new MapId(Location(h))) });
            if (outcome == BattleDebugOutcome.Lost)
            {
                // The whiteout path: back at the last heal location with the party healed
                Assert.Equal(MonData(h, h.PlayerMon(0), "MAX_HP"), MonData(h, h.PlayerMon(0), "HP"));
            }
            else
            {
                Assert.Equal(game.Ids.Maps["MAP_ROUTE101"].Value, Location(h));
            }
        }
        return new { results };
    }

    // ---------- quickstart ----------

    private static void BootToTitle(FrameHarness h, ExpansionGame game)
    {
        h.Call("ResetTasks");
        h.Call("ResetSpriteData");
        h.Call("FreeAllSpritePalettes");
        h.Call("SetMainCallback2", h.Address("CB2_InitTitleScreen") | 1u);
        h.Until(() => TaskRunning(game, h, "Task_TitleScreenPhase3"), "the title screen waiting for input", 4000);
        for (int i = 0; i < 10; i++) h.Frame();
    }

    private static object QuickstartSkip(ExpansionGame game, FrameHarness h)
    {
        h.StartPrivateGame();
        BootToTitle(h, game);
        Press(h, 0x4 /* SELECT */, 60);                 // ordinary play: nothing
        Assert.True(TaskRunning(game, h, "Task_TitleScreenPhase3"));

        var session = game.DeveloperTools.BeginSession(DeveloperTool.Quickstart);
        var seen = new HashSet<string>();
        h.Frame(0x4);
        for (int i = 0; i < 2000 && !(h.OnCallback("CB2_Overworld") && Location(h) == game.Ids.Maps["MAP_INSIDE_OF_TRUCK"].Value); i++)
        {
            seen.Add(h.Callback2);
            h.Frame();
        }
        Assert.True(h.OnCallback("CB2_Overworld"), "did not reach the field; callbacks " + string.Join(",", seen));
        Assert.Equal(game.Ids.Maps["MAP_INSIDE_OF_TRUCK"].Value, Location(h));
        Assert.Contains("CB2_NewGame", seen);
        Assert.DoesNotContain(seen, c => c.Contains("MainMenu", StringComparison.Ordinal) || c.Contains("BirchSpeech", StringComparison.Ordinal));
        Assert.True(session.IsQuickstartGame(h.Context));
        string name = PlayerName(game, h);
        uint gender = Gender(game, h);
        Assert.Equal(Encoded(game, gender == 1 ? "MAY" : "BRENDAN"), name);
        return new { callbacks = seen, map = "MAP_INSIDE_OF_TRUCK", gender, name = gender == 1 ? "MAY" : "BRENDAN" };
    }

    private static object QuickstartDefinition(ExpansionGame game, FrameHarness h)
    {
        h.StartPrivateGame();
        uint torchic = (uint)game.Ids.Species["SPECIES_TORCHIC"], pikachu = (uint)game.Ids.Species["SPECIES_PIKACHU"];
        MapId oldale = game.Ids.Maps["MAP_OLDALE_TOWN"];
        var definition = new QuickstartDefinition
        {
            Gender = 1, PlayerName = "TESTER", Map = oldale, X = 10, Y = 10,
            Party = [new PokemonCreation { Species = torchic, Level = 15 }, new PokemonCreation { Species = pikachu, Level = 20, IsShiny = true }],
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => game.DeveloperTools.BeginSession(DeveloperTool.Quickstart, definition with { Gender = 2 }));
        var session = game.DeveloperTools.BeginSession(DeveloperTool.Quickstart, definition);
        Assert.Equal(DeveloperToolsStatus.WrongState, session.StartQuickstart(h.Context).Status); // not at the title screen
        BootToTitle(h, game);
        Assert.True(session.StartQuickstart(h.Context).Succeeded);
        var seen = new HashSet<string>();
        for (int i = 0; i < 2000 && !h.Idle(); i++) { seen.Add(h.Callback2); h.Frame(); }
        Assert.True(h.Idle(), "did not reach an idle field; callbacks " + string.Join(",", seen));
        Assert.Equal(oldale.Value, Location(h));
        Assert.Equal((10u, 10u), Position(game, h));
        Assert.Equal(1u, Gender(game, h));
        Assert.Equal(Encoded(game, "TESTER"), PlayerName(game, h));
        Assert.Equal(2u, h.Call("CalculatePlayerPartyCount"));
        Assert.Equal((torchic, 15u), (MonData(h, h.PlayerMon(0), "SPECIES"), MonData(h, h.PlayerMon(0), "LEVEL")));
        Assert.Equal((pikachu, 20u), (MonData(h, h.PlayerMon(1), "SPECIES"), MonData(h, h.PlayerMon(1), "LEVEL")));
        Assert.Equal(1u, h.Call("IsMonShiny", h.PlayerMon(1)));
        Assert.DoesNotContain("ExecuteTruckSequence", seen);
        return new { map = "MAP_OLDALE_TOWN", position = new[] { 10, 10 }, gender = "FEMALE", name = "TESTER", party = new[] { "SPECIES_TORCHIC 15", "SPECIES_PIKACHU 20 shiny" } };
    }

    private static object QuickstartDisplay(ExpansionGame game, FrameHarness h, string output)
    {
        const uint HudTag = 2000; // TAG_SKIP_INTRO (src/quickstart.c)
        using var capture = new FrameCapture();
        h.StartPrivateGame();
        int created = 0;
        game.Functions.Wrap("CreateQuickstartHud", (c, next) => { created++; next(); });
        BootToTitle(h, game);
        Assert.Equal(0, created); // ordinary play: no HUD
        Assert.Equal(0xFFFFu, h.Call("GetSpriteTileStartByTag", HudTag));
        string plain = capture.Save(h, Path.Combine(output, "dt-title-default.png"));

        // As the developer-tools mod's default settings begin it: every tool, the HUD included
        var session = game.DeveloperTools.BeginSession(DeveloperTool.All);
        BootToTitle(h, game);
        Assert.Equal(1, created);
        string withHud = capture.Save(h, Path.Combine(output, "dt-title-developer-tools.png"));
        uint tiles = h.Call("GetSpriteTileStartByTag", HudTag);
        Assert.NotEqual(0xFFFFu, tiles);
        session.End();

        session = game.DeveloperTools.BeginSession(DeveloperTool.Quickstart); // quickstart without its display
        BootToTitle(h, game);
        Assert.Equal(1, created);
        Assert.Equal(0xFFFFu, h.Call("GetSpriteTileStartByTag", HudTag));
        return new { hudTileStart = tiles, withoutSession = "no HUD", quickstartWithoutHud = "no HUD", renders = new[] { plain, withHud } };
    }

    /// <summary>The title screen as the player sees it: each finished frame drawn by the windowless Vulkan reference renderer.</summary>
    private sealed class FrameCapture : IDisposable
    {
        private readonly VulkanFrameRenderer _renderer = new() { UsesIntegerScaling = false };
        private readonly FrameMotion _motion = new();
        private readonly FrameMargins _margins = new();
        private readonly Action<VideoFrame> _submit;

        public FrameCapture()
        {
            _submit = frame => _renderer.Submit(frame, _motion, _margins);
            Video.FrameFinished += _submit;
        }

        public string Save(FrameHarness h, string path)
        {
            for (int i = 0; i < 4; i++) h.Frame();
            _renderer.Render(240, 160);
            var shot = _renderer.TakeScreenshot() ?? throw new InvalidOperationException("Nothing was rendered.");
            using var raw = new MemoryStream();
            for (int y = 0; y < shot.Height; y++) { raw.WriteByte(0); raw.Write(shot.Pixels, y * shot.Width * 4, shot.Width * 4); }
            using var file = File.Create(path);
            file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
            var header = new byte[13];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header, shot.Width);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), shot.Height);
            header[8] = 8; header[9] = 6;
            Chunk(file, "IHDR", header);
            using (var compressed = new MemoryStream())
            {
                using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw.ToArray());
                Chunk(file, "IDAT", compressed.ToArray());
            }
            Chunk(file, "IEND", []);
            return path;
        }

        private static void Chunk(Stream stream, string type, byte[] data)
        {
            var length = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
            stream.Write(length);
            byte[] typed = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
            stream.Write(typed);
            var crc = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typed));
            stream.Write(crc);
        }

        private static uint Crc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return ~crc;
        }

        public void Dispose()
        {
            Video.FrameFinished -= _submit;
            _renderer.Dispose();
        }
    }

    // ---------- visualizer ----------

    private static SpriteVisualizerState OpenVisualizer(FrameHarness h, DeveloperSession session, uint species, bool shiny = false, bool female = false)
    {
        Assert.True(session.Visualizer.Open(h.Context, species, shiny, female).Succeeded);
        h.Until(() => h.OnCallback("CB2_PokemonSpriteVisualizerRunner") && session.Visualizer.Query(h.Context) is not null, "the sprite visualizer", 600);
        for (int i = 0; i < 20; i++) h.Frame();
        return session.Visualizer.Query(h.Context)!;
    }

    private static void CloseVisualizer(FrameHarness h, DeveloperSession session)
    {
        while (session.Visualizer.Query(h.Context) is { Submenu: > 0 }) Press(h, FrameHarness.B, 4);
        Press(h, FrameHarness.B, 2);
        h.Until(h.Idle, "the field after the visualizer", 900);
        Assert.Null(session.Visualizer.Query(h.Context));
    }

    private static bool SpriteInUse(ExpansionGame game, FrameHarness h, int sprite) =>
        game.Layout.Access("Sprite", "inUse").ReadUInt(h.Address("gSprites") + (uint)(sprite * game.Layout.Struct("Sprite").Size)) != 0;

    private static string ObjPalette(FrameHarness h, int slot)
    {
        uint at = h.Address("gPlttBufferUnfaded") + 0x200 + (uint)(slot * 32);
        return string.Concat(Enumerable.Range(0, 16).Select(i => Memory.Read16(at + (uint)(2 * i)).ToString("X4")));
    }

    private static object VisualizerAppearance(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.FieldMenu);
        uint pikachu = (uint)game.Ids.Species["SPECIES_PIKACHU"];
        Assert.Equal(DeveloperToolsStatus.ToolDisabled, session.Visualizer.Open(h.Context, pikachu).Status);
        session.End();
        session = game.DeveloperTools.BeginSession(DeveloperTool.SpriteVisualizer);
        Assert.Equal(DeveloperToolsStatus.Refused, session.Visualizer.Open(h.Context, 0).Status);

        var opened = OpenVisualizer(h, session, pikachu, shiny: true, female: true);
        Assert.Equal(((int)pikachu, true, true, 0), (opened.Species, opened.Shiny, opened.Female, opened.Submenu));
        Assert.True(SpriteInUse(game, h, opened.FrontSprite) && SpriteInUse(game, h, opened.BackSprite) && SpriteInUse(game, h, opened.IconSprite));
        string shinyPalette = ObjPalette(h, 1);
        Press(h, FrameHarness.Start, 4);                 // the visualizer's own shiny toggle
        var plain = session.Visualizer.Query(h.Context)!;
        Assert.False(plain.Shiny);
        Assert.NotEqual(shinyPalette, ObjPalette(h, 1));
        Press(h, 0x4 /* SELECT */, 4);                   // gender: Pikachu looks different
        Assert.False(session.Visualizer.Query(h.Context)!.Female);
        for (int i = 0; i < 3; i++) Press(h, FrameHarness.Right, 1); // the species digits: the last one counts by one
        Press(h, FrameHarness.Up, 6);                    // next species
        var next = session.Visualizer.Query(h.Context)!;
        Assert.Equal((int)pikachu + 1, next.Species);
        CloseVisualizer(h, session);
        Assert.Equal(game.Ids.Maps["MAP_ROUTE101"].Value, Location(h));
        return new { opened = new { opened.Species, opened.Shiny, opened.Female }, shinyToggled = true, genderToggled = true, nextSpecies = next.Species, returnedTo = "MAP_ROUTE101" };
    }

    private static object VisualizerAnimation(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.SpriteVisualizer);
        uint mudkip = (uint)game.Ids.Species["SPECIES_MUDKIP"];
        var opened = OpenVisualizer(h, session, mudkip);
        Assert.False(opened.FrontAnimating || opened.BackAnimating);

        bool Animating(Func<SpriteVisualizerState, bool> which, int frames)
        {
            for (int i = 0; i < frames; i++) { if (which(session.Visualizer.Query(h.Context)!)) return true; h.Frame(); }
            return false;
        }
        h.Frame(0x100 /* R: front animation */);
        Assert.True(Animating(s => s.FrontAnimating, 120), "R did not animate the front sprite");
        h.Until(() => !session.Visualizer.Query(h.Context)!.FrontAnimating, "the front animation to end", 600);
        h.Frame(0x200 /* L: back animation */);
        Assert.True(Animating(s => s.BackAnimating, 60), "L did not animate the back sprite");
        h.Until(() => !session.Visualizer.Query(h.Context)!.BackAnimating, "the back animation to end", 600);

        // The animations submenu: rows 0 (back) and 1 (front) choose the animation the buttons play
        Press(h, FrameHarness.A, 4);
        Assert.Equal(1, session.Visualizer.Query(h.Context)!.Submenu);
        Press(h, FrameHarness.Right, 4);
        var backChanged = session.Visualizer.Query(h.Context)!;
        Assert.NotEqual(opened.BackAnim, backChanged.BackAnim);
        Press(h, FrameHarness.Down, 2);
        Press(h, FrameHarness.Right, 4);
        var frontChanged = session.Visualizer.Query(h.Context)!;
        Assert.Equal(1, frontChanged.OptionRow);
        Assert.NotEqual(opened.FrontAnim, frontChanged.FrontAnim);
        h.Frame(0x100);
        Assert.True(Animating(s => s.FrontAnimating, 120), "R did not play the chosen front animation");
        h.Until(() => !session.Visualizer.Query(h.Context)!.FrontAnimating, "the chosen animation to end", 600);
        CloseVisualizer(h, session);
        return new { species = "SPECIES_MUDKIP", front = new { opened.FrontAnim, chosen = frontChanged.FrontAnim }, back = new { opened.BackAnim, chosen = backChanged.BackAnim } };
    }

    private static object VisualizerBackgroundAndIcon(ExpansionGame game, FrameHarness h)
    {
        FieldStart(h);
        var session = game.DeveloperTools.BeginSession(DeveloperTool.SpriteVisualizer);
        uint treecko = (uint)game.Ids.Species["SPECIES_TREECKO"];
        var opened = OpenVisualizer(h, session, treecko);
        // The icon is the species' own icon image
        Assert.Equal(h.Call("GetMonIconPtr", treecko, 0), opened.IconImage);
        for (int i = 0; i < 3; i++) Press(h, FrameHarness.Right, 1);
        Press(h, FrameHarness.Up, 6);
        var nextIcon = session.Visualizer.Query(h.Context)!;
        Assert.Equal(h.Call("GetMonIconPtr", treecko + 1, 0), nextIcon.IconImage);
        Assert.NotEqual(opened.IconImage, nextIcon.IconImage);

        // Battle backgrounds: the animations submenu's row 2
        string BgPalette() => string.Concat(Enumerable.Range(0, 48).Select(i => Memory.Read16(h.Address("gPlttBufferUnfaded") + (uint)(2 * i)).ToString("X4")));
        Press(h, FrameHarness.A, 4);
        Press(h, FrameHarness.Down, 2);
        Press(h, FrameHarness.Down, 2);
        Assert.Equal(2, session.Visualizer.Query(h.Context)!.OptionRow);
        string grass = BgPalette();
        int environment = session.Visualizer.Query(h.Context)!.BattleEnvironment;
        Press(h, FrameHarness.Right, 6);
        var changed = session.Visualizer.Query(h.Context)!;
        Assert.Equal(environment + 1, changed.BattleEnvironment);
        Assert.NotEqual(grass, BgPalette());

        // Move backgrounds: the last submenu
        for (int i = 0; i < 4 && session.Visualizer.Query(h.Context)!.Submenu != 4; i++) Press(h, FrameHarness.A, 4);
        var moveBgs = session.Visualizer.Query(h.Context)!;
        Assert.Equal(4, moveBgs.Submenu);
        Press(h, FrameHarness.Right, 6);
        var moveBg = session.Visualizer.Query(h.Context)!;
        Assert.NotEqual(moveBgs.MoveBackground, moveBg.MoveBackground);
        CloseVisualizer(h, session);
        return new { icon = new { treecko = $"0x{opened.IconImage:X8}", next = $"0x{nextIcon.IconImage:X8}" },
            battleEnvironment = new { from = environment, to = changed.BattleEnvironment }, moveBackground = new { from = moveBgs.MoveBackground, to = moveBg.MoveBackground } };
    }
}
