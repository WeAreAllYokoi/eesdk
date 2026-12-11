using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string MultichoiceFeature = "menus/dynamic-multichoice";

    // The six dynamic multichoice rows on the prepared game: the mod's runner script runs on the real script engine from an idle
    // field boundary, the real input task reads gMain's keys, and the native preview callbacks, list menu and teardown run as
    // they do in the field. Nothing native is replaced; test wrappers only count calls and always run the function they wrap.
    // The fixture seeds an idle field (no map is loaded) and does not render: no screenshot or visible output is claimed.
    private static void VerifyDynamicMultichoice(ExpansionGame game, ExpansionGame unprepared, GuestContext context)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Id(string name)
        {
            Assert.True(game.Layout.Descriptor.TryGetNamedValue(name, out long value), name);
            return checked((uint)value);
        }
        uint Address(string name) => game.Symbols.Address(name);
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "multichoice-proof-" + name);
        uint main = Address("gMain");
        uint Member(string name) => main + checked((uint)game.Layout.Struct("Main")[name].Offset);
        uint newKeys = Member("newKeys"), heldKeys = Member("heldKeys"), repeatedKeys = Member("newAndRepeatedKeys");
        const ushort A = 1, B = 2, Down = 0x80; // pinned GBA key bits
        uint scrollingTask = Address("Task_HandleScrollingMultichoiceInput") | 1u;

        // One field frame: the boundary (queued SDK work), then the script engine, tasks, sprites and text, as the field runs them.
        void Frame(ushort keys = 0)
        {
            Memory.Write16(newKeys, keys);
            Memory.Write16(heldKeys, keys);
            Memory.Write16(repeatedKeys, keys);
            Call("Overworld_SendKeysToLinkIsRunning");
            Call("ScriptContext_RunScript");
            Call("RunTasks");
            Call("AnimateSprites");
            Call("BuildOamBuffer");
            Call("RunTextPrinters");
        }
        void Press(ushort key) { Frame(key); Frame(); }
        void Until(Func<bool> done, string what)
        {
            for (int frame = 0; frame < 120 && !done(); frame++) Frame();
            Assert.True(done(), what);
        }
        void AssertFieldRestored()
        {
            Frame(); // the runner's end, which unlocks the field controls the script engine locked
            Assert.Equal(0u, Call("ScriptContext_IsEnabled"));
            Assert.Equal(0u, Call("ArePlayerFieldControlsLocked"));
            Assert.Equal(0u, Call("FuncIsActiveTask", Address("Task_FreezePlayer") | 1u)); // lockall's freeze finished and released
            Assert.Equal(0u, Call("FuncIsActiveTask", scrollingTask));
            Assert.Equal(0u, Memory.Read32(Address("sDynamicMultiChoiceStack")));
            Assert.Equal(0u, Memory.Read32(Address("sDynamicMenuEventScratchPad")));
            Assert.Equal(Id("DYN_MULTICHOICE_CB_NONE"), (uint)Memory.Read8(Address("sDynamicMenuEventId")));
            Assert.True(game.IsFieldIdle(context));
        }

        uint heap = NativeMemory.Allocate(0x40000, "multichoice-proof-heap");
        Call("InitHeap", heap, 0x40000);
        Call("SetDefaultFontsPointer");
        Call("ResetTasks");
        Call("ResetSpriteData");
        Call("FreeAllSpritePalettes");
        Call("ResetPaletteFade");
        Call("ClearDma3Requests");
        Memory.Write32(Address("gSaveBlock1Ptr"), Allocate("SaveBlock1"));
        Memory.Write32(Address("gSaveBlock2Ptr"), Allocate("SaveBlock2"));
        Memory.Write32(Address("gSaveBlock3Ptr"), Allocate("SaveBlock3"));
        Call("ResetBgsAndClearDma3BusyFlags", 0);
        Call("InitBgsFromTemplates", 0, Address("sOverworldBgTemplates"), 4);
        Call("InitStandardTextBoxWindows");
        Call("InitTextBoxGfxAndPrinters");
        Call("ScriptContext_Init");
        Call("UnlockPlayerFieldControls");
        Call("SetMainCallback2", Address("CB2_Overworld") | 1u);
        Assert.True(game.IsFieldIdle(context));

        // Native routes the API depends on: each wrapper counts and runs the real function.
        var reached = new Dictionary<string, int>();
        foreach (string name in new[] { "Task_HandleScrollingMultichoiceInput", "MultichoiceDynamic_MoveCursor", "ADMG_DynamicMultichoice_ShowStack",
                     "MultichoiceDynamicEventShowSprite_OnInit", "MultichoiceDynamicEventShowItem_OnSelectionChanged",
                     "MultichoiceDynamicEventShowPkmn_OnSelectionChanged", "MultichoiceDynamicEventShowSprite_OnDestroy" })
        {
            reached[name] = 0;
            game.Functions.Wrap(name, (_, next) => { reached[name]++; next(); });
        }
        uint Item(string name) => Call("GetItemName", Id(name));
        var log = new List<string>();
        MultichoiceMenu Logged(MultichoiceMenu menu) => menu with
        {
            Opened = e => log.Add($"opened {e.HighlightedId}"),
            SelectionChanged = e => log.Add($"changed {e.HighlightedId}"),
            Closed = e => log.Add($"closed {e.HighlightedId}"),
        };

        // Open needs the runner a mod prepares while it loads.
        var two = new MultichoiceMenu([MultichoiceOption.FromGameText(Address("gText_Yes"), 1), MultichoiceOption.FromGameText(Address("gText_No"), 2)]);
        Assert.Contains("Prepare", Assert.Throws<InvalidOperationException>(() => unprepared.Multichoice.Open(two)).Message);

        // A request withdrawn while queued starts no script.
        var withdrawn = game.Multichoice.Open(two);
        Assert.True(withdrawn.Cancel());
        Frame();
        Assert.Equal(MultichoiceState.Withdrawn, withdrawn.State);
        Assert.Equal(0, reached["ADMG_DynamicMultichoice_ShowStack"]);
        Assert.Equal(0u, Call("ScriptContext_IsEnabled"));

        // Rows 1-3: options pushed out of order and sorted by ID, three rows shown, the cursor starting on ID 20 after sorting;
        // the player scrolls down to the option whose ID is 127 (the B-button result value) and chooses it.
        log.Clear();
        var sorted = Logged(new MultichoiceMenu([
            MultichoiceOption.FromGameText(Item("ITEM_POTION"), 30), MultichoiceOption.FromGameText(Item("ITEM_POKE_BALL"), 10),
            MultichoiceOption.FromGameText(Item("ITEM_ANTIDOTE"), 127), MultichoiceOption.FromGameText(Item("ITEM_ESCAPE_ROPE"), 20),
            MultichoiceOption.FromGameText(Item("ITEM_REPEL"), 40)]) { SortById = true, MaxVisible = 3, InitialId = 20, Left = 1, Top = 1 });
        var chosen = game.Multichoice.Open(sorted);
        Assert.Equal(MultichoiceState.Queued, chosen.State);
        Until(() => chosen.State == MultichoiceState.Open, "the sorted menu opens");
        Assert.Equal(1, reached["ADMG_DynamicMultichoice_ShowStack"]);
        Assert.Equal(new[] { "opened 20" }, log);
        Assert.NotEqual(0u, Call("FuncIsActiveTask", scrollingTask));
        Assert.Equal(1u, Call("ArePlayerFieldControlsLocked"));
        Assert.Equal(0u, Memory.Read16(Address("gScrollableMultichoice_ScrollOffset")));
        Press(Down); Press(Down); Press(Down);
        Assert.Equal(new[] { "opened 20", "changed 30", "changed 40", "changed 127" }, log);
        Assert.Equal(2u, Memory.Read16(Address("gScrollableMultichoice_ScrollOffset"))); // 5 rows, 3 shown: scrolled to the end
        Assert.True(reached["MultichoiceDynamic_MoveCursor"] >= 3);   // the list menu's moveCursorFunc pointer reaches its patch slot
        Assert.True(reached["Task_HandleScrollingMultichoiceInput"] > 0); // RunTasks' task pointer reaches its patch slot
        Assert.Equal(MultichoiceState.Open, chosen.State);
        Frame(A);
        Until(() => chosen.IsDone, "the chosen menu finishes");
        Assert.Equal((MultichoiceState.Selected, (int?)127), (chosen.State, chosen.SelectedId));
        Assert.Equal(127u, game.Vars.Get(context, (ushort)Id("VAR_RESULT")));
        Assert.Equal("closed 127", log[^1]);
        AssertFieldRestored();

        // Row 4: B cancels, kept apart from the ID 127 result.
        var cancelled = game.Multichoice.Open(two);
        Until(() => cancelled.State == MultichoiceState.Open, "the cancellable menu opens");
        Press(B);
        Until(() => cancelled.IsDone, "the cancelled menu finishes");
        Assert.Equal((MultichoiceState.Cancelled, (int?)null), (cancelled.State, cancelled.SelectedId));
        Assert.Equal(Id("MULTI_B_PRESSED"), game.Vars.Get(context, (ushort)Id("VAR_RESULT")));
        AssertFieldRestored();
        // ...and B does nothing when cancellation is not allowed.
        var held = game.Multichoice.Open(two with { AllowCancel = false });
        Until(() => held.State == MultichoiceState.Open, "the uncancellable menu opens");
        Press(B);
        for (int frame = 0; frame < 10; frame++) Frame();
        Assert.Equal(MultichoiceState.Open, held.State);
        Press(Down);
        Frame(A);
        Until(() => held.IsDone, "the uncancellable menu finishes");
        Assert.Equal((MultichoiceState.Selected, (int?)2), (held.State, held.SelectedId));
        AssertFieldRestored();

        // Rows 5-6: the native item and Pokémon previews, set up, changed with the cursor and torn down with the menu.
        uint iconTag = 3000; // TAG_CB_SPRITE_ICON
        foreach (var (preview, first, second, changed) in new[] {
            (MultichoicePreview.Item, Id("ITEM_POTION"), Id("ITEM_POKE_BALL"), "MultichoiceDynamicEventShowItem_OnSelectionChanged"),
            (MultichoicePreview.Pokemon, Id("SPECIES_BULBASAUR"), Id("SPECIES_PIKACHU"), "MultichoiceDynamicEventShowPkmn_OnSelectionChanged") })
        {
            uint Name(uint id) => preview == MultichoicePreview.Item ? Call("GetItemName", id) : Call("GetSpeciesName", id);
            log.Clear();
            var (init, change, destroy) = (reached["MultichoiceDynamicEventShowSprite_OnInit"], reached[changed], reached["MultichoiceDynamicEventShowSprite_OnDestroy"]);
            var shown = game.Multichoice.Open(Logged(new MultichoiceMenu([MultichoiceOption.FromGameText(Name(first), (int)first),
                MultichoiceOption.FromGameText(Name(second), (int)second)]) { Preview = preview }));
            Until(() => shown.State == MultichoiceState.Open, $"the {preview} preview menu opens");
            Assert.Equal(init + 1, reached["MultichoiceDynamicEventShowSprite_OnInit"]);
            Assert.Equal(change + 1, reached[changed]); // the first highlighted option's preview
            Assert.NotEqual(0xFFu, Call("IndexOfSpriteTileTag", iconTag));
            Assert.NotEqual(0xFFu, Call("IndexOfSpritePaletteTag", iconTag));
            Press(Down);
            Assert.Equal(change + 2, reached[changed]);
            Assert.Equal(new[] { $"opened {first}", $"changed {second}" }, log);
            Assert.NotEqual(0xFFu, Call("IndexOfSpriteTileTag", iconTag)); // the next option's icon replaced the first
            Press(B);
            Until(() => shown.IsDone, $"the {preview} preview menu finishes");
            Assert.Equal(MultichoiceState.Cancelled, shown.State);
            Assert.Equal(destroy + 1, reached["MultichoiceDynamicEventShowSprite_OnDestroy"]);
            Assert.Equal(0xFFu, Call("IndexOfSpriteTileTag", iconTag));
            Assert.Equal(0xFFu, Call("IndexOfSpritePaletteTag", iconTag));
            AssertFieldRestored();
        }

        // Refusals end the runner without waiting: an ID the item preview cannot draw, and another multichoice's input task.
        int shows = reached["ADMG_DynamicMultichoice_ShowStack"];
        var badPreview = game.Multichoice.Open(new MultichoiceMenu([MultichoiceOption.FromGameText(Item("ITEM_POTION"), (int)Id("ITEMS_COUNT"))])
            { Preview = MultichoicePreview.Item });
        Until(() => badPreview.IsDone, "the unsupported preview request finishes");
        Assert.Equal((MultichoiceState.Rejected, MultichoiceRejection.UnsupportedPreviewId), (badPreview.State, badPreview.Rejection));
        Assert.Equal(shows, reached["ADMG_DynamicMultichoice_ShowStack"]);
        AssertFieldRestored();
        uint other = Call("CreateTask", Address("Task_HandleMultichoiceInput") | 1u, 80);
        var refused = game.Multichoice.Open(two);
        Until(() => refused.IsDone, "the natively refused request finishes");
        Assert.Equal((MultichoiceState.Rejected, MultichoiceRejection.NativeRefused), (refused.State, refused.Rejection));
        Assert.Equal(shows + 1, reached["ADMG_DynamicMultichoice_ShowStack"]); // the native menu itself refused
        Call("DestroyTask", other);
        AssertFieldRestored();
        Console.WriteLine($"Dynamic multichoice: sorted/scrolled ID 127 selection, B cancel and blocked B, item and Pokémon previews, preview-ID and native refusals; native routes reached: {string.Join(", ", reached.Select(r => $"{r.Key}={r.Value}"))}.");
    }
}
