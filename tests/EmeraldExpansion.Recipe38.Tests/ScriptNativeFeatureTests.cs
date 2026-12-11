using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string NamedSpeakerFeature = "nameboxes/named-speaker-box";
    private const string ItemDescriptionScriptFeature = "item-descriptions/script-controlled-show-and-hide";
    private const string CodeOpenFeature = "codes/open-a-code-entry-screen";
    private const string CodeValidateFeature = "codes/validate-an-entered-code";
    private const string CodeDispatchFeature = "codes/dispatch-a-reward-or-event";
    private const string SpeakerVariantsFeature = "nameboxes/npc-trainer-and-pokenav-variants";

    private static bool IsScriptNativeFeature(string? feature) =>
        feature is NamedSpeakerFeature or ItemDescriptionScriptFeature or CodeOpenFeature or CodeValidateFeature or CodeDispatchFeature or SpeakerVariantsFeature;

    // The mod speaker the speaker-variants feature defines while it loads
    private static Speaker? s_modSpeaker;

    // What a feature's mod defines while it loads, before the scripts compose
    private sealed record ScriptNativePreparation(Dictionary<string, ContentKey> Scripts, Dictionary<string, int> Redeemed);

    private static ScriptNativePreparation PrepareScriptNativeFeature(ExpansionGame game, string feature)
    {
        var scripts = new Dictionary<string, ContentKey>(StringComparer.Ordinal);
        var redeemed = new Dictionary<string, int>(StringComparer.Ordinal);
        switch (feature)
        {
            case NamedSpeakerFeature:
                scripts["named"] = game.Scripts.Define("named-speaker", s => s.Lock().SetSpeaker("JEREMY").MsgBox("Yo!").Release().End());
                scripts["player"] = game.Scripts.Define("player-speaker", s => s.Lock().SetSpeaker(SpeakerName.Player).MsgBox("It's me.").Release().End());
                scripts["none"] = game.Scripts.Define("no-speaker", s => s.Lock().SetSpeaker(SpeakerName.None).MsgBox("Nobody.").Release().End());
                break;
            case SpeakerVariantsFeature:
            {
                // A mod's speaker, shown by setspeaker and by the in-text speaker code; trainers' names when approaching (the
                // setting is chosen here: on unless EE_R38_NPC_TRAINER_NAMEBOX is 0)
                var birch = s_modSpeaker = game.Speakers.Define("birch", "BIRCH");
                scripts["set"] = game.Scripts.Define("mod-speaker-set", s => s.Lock().SetSpeaker(birch).MsgBox("Hello!").Release().End());
                scripts["code"] = game.Scripts.Define("mod-speaker-code", s => s.Lock().MsgBox(birch.Code + "Hi there!").Release().End());
                game.Config.Configure("OW_NAME_BOX_NPC_TRAINER", Environment.GetEnvironmentVariable("EE_R38_NPC_TRAINER_NAMEBOX") == "0" ? 0u : 1u);
                break;
            }
            case ItemDescriptionScriptFeature:
                // Feature settings are chosen while mods load: ALWAYS unless EE_R38_ITEM_DESCRIPTION_MODE names another (OFF)
                game.Config.ConfigureNamed("OW_SHOW_ITEM_DESCRIPTIONS",
                    "OW_ITEM_DESCRIPTIONS_" + (Environment.GetEnvironmentVariable("EE_R38_ITEM_DESCRIPTION_MODE") ?? "ALWAYS"));
                scripts["repel"] = game.Scripts.Define("repel-description", s => s.Lock().SetVarWord("VAR_0x8006", ContentRef.Base("ITEM_REPEL"))
                    .ShowItemDescription().MsgBox("Look!").HideItemDescription().Release().End());
                break;
            default:
                // Codes: one exact, one case-folded, one once per save; each handler counts, and the desk script branches on VAR_RESULT
                foreach (var (name, definition) in new[] { ("abc", new CodeDefinition("ABC")), ("typed", new CodeDefinition("Abc")), ("loose", new CodeDefinition("Rare-1") { CaseSensitive = false }),
                             ("candy", new CodeDefinition("RARECANDY") { OneTime = true }) })
                {
                    redeemed[name] = 0;
                    game.Codes.Register(name, definition, r =>
                    {
                        redeemed[name]++;
                        game.Vars.Set(r.Context, game.Scripts.Encoding.Var("VAR_TEMP_2"), (uint)redeemed[name]);
                    });
                }

                game.Codes.Prepare();
                scripts["check"] = game.Scripts.Define("code-check-only", s => game.Codes.CheckCode(s.LockAll()).ReleaseAll().End());
                scripts["desk"] = game.Scripts.Define("code-desk", s => game.Codes.CheckCode(s.LockAll())
                    .GotoIf("VAR_RESULT", Comparison.Equal, (int)CodeResult.Matched, s.Label("ok"))
                    .GotoIf("VAR_RESULT", Comparison.Equal, (int)CodeResult.AlreadyRedeemed, s.Label("again"))
                    .SetVar("VAR_TEMP_1", 0x0BAD).ReleaseAll().End()
                    .Mark(s.Label("ok")).SetVar("VAR_TEMP_1", 0x600D).ReleaseAll().End()
                    .Mark(s.Label("again")).SetVar("VAR_TEMP_1", 0x0A6A).ReleaseAll().End());
                break;
        }

        return new ScriptNativePreparation(scripts, redeemed);
    }

    // The script-native features on the prepared game: mod scripts built with the game-function commands run on the real script
    // engine from an idle field, with the game's own message box, name box, item description and code screen; keys go through
    // gMain. Nothing native is replaced. The fixture seeds an idle field with no map; after the code screen the field reload
    // (CB2_ReturnToFieldContinueScript) is stood in for by re-creating the field's text windows and re-enabling the script, as
    // that reload does. Nothing is rendered or claimed visually.
    private static void VerifyScriptNativeFeature(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work, string feature,
        ScriptNativePreparation prepared)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        uint Address(string name) => game.Symbols.Address(name);
        uint Allocate(string name) => NativeMemory.Allocate(game.Layout.Struct(name).Size, "script-native-proof-" + name);
        uint main = Address("gMain");
        uint Member(string name) => main + checked((uint)game.Layout.Struct("Main")[name].Offset);
        uint callback2 = Member("callback2"), vblank = Member("vblankCallback");
        uint newKeys = Member("newKeys"), heldKeys = Member("heldKeys"), repeatedKeys = Member("newAndRepeatedKeys");
        const ushort A = 1, Right = 0x10, Start = 8; // pinned GBA key bits
        bool OnCallback(string function) => (Memory.Read32(callback2) & ~1u) == (Address(function) & ~1u);
        void Invoke(uint address, string label)
        {
            if (address != 0) GuestCall.Invoke(context, label, Recomp.LookupFunc(address), []);
        }

        // One frame: in the field, the boundary (queued SDK work), then the script engine, tasks, sprites and text, as the field runs
        // them (no map is loaded); in a full-screen scene, its own main callback and V-blank callback and the GPU/DMA services.
        int frames = 0;
        void Frame(ushort keys = 0)
        {
            Memory.Write16(newKeys, keys);
            Memory.Write16(heldKeys, keys);
            Memory.Write16(repeatedKeys, keys);
            frames++;
            if (OnCallback("CB2_Overworld"))
            {
                Call("Overworld_SendKeysToLinkIsRunning");
                Call("ScriptContext_RunScript");
                Call("RunTasks");
                Call("AnimateSprites");
                Call("BuildOamBuffer");
                Call("RunTextPrinters");
                return;
            }

            Invoke(Memory.Read32(callback2), "script-native scene main callback");
            Invoke(Memory.Read32(vblank), "script-native scene VBlank");
            Call("CopyBufferedValuesToGpuRegs");
            Call("ProcessDma3Requests");
        }
        void Press(ushort key) { Frame(key); for (int i = 0; i < 4; i++) Frame(); }
        void Until(Func<bool> done, string what, int limit = 240)
        {
            for (int frame = 0; frame < limit && !done(); frame++) Frame();
            Assert.True(done(), $"{what} (callback2 {game.Symbols.Function(Memory.Read32(callback2))}, frame {frames})");
        }
        bool ScriptRunning() => Call("ScriptContext_IsEnabled") != 0 || Call("ArePlayerFieldControlsLocked") != 0;
        // Through a message box to the script's end, pressing A whenever text waits
        void FinishScript(Action? whileShown = null)
        {
            for (int frame = 0; frame < 600 && ScriptRunning(); frame++)
            {
                whileShown?.Invoke();
                Frame(frame % 8 == 0 ? A : (ushort)0);
            }

            Frame();
            Assert.False(ScriptRunning(), "the script ends");
            Assert.True(game.IsFieldIdle(context));
        }
        void FieldWindows()
        {
            Call("ResetBgsAndClearDma3BusyFlags", 0);
            Call("InitBgsFromTemplates", 0, Address("sOverworldBgTemplates"), 4);
            Call("InitStandardTextBoxWindows");
            Call("InitTextBoxGfxAndPrinters");
        }
        void Run(string script)
        {
            Assert.True(game.IsFieldIdle(context));
            game.Scripts.Run(context, prepared.Scripts[script].ToString());
        }

        uint heap = NativeMemory.Allocate(0x40000, "script-native-proof-heap");
        Call("InitHeap", heap, 0x40000);
        Call("SetDefaultFontsPointer");
        Call("ResetTasks");
        Call("ResetSpriteData");
        Call("FreeAllSpritePalettes");
        Call("ResetPaletteFade");
        Call("ClearDma3Requests");
        Memory.Write32(Address("gSaveBlock1Ptr"), Allocate("SaveBlock1"));
        uint block2 = Allocate("SaveBlock2");
        Memory.Write32(Address("gSaveBlock2Ptr"), block2);
        // A player name with its terminator ({PLAYER} and SP_NAME_PLAYER expand it; a zeroed block has none)
        byte[] playerName = game.Scripts.Encoding.EncodeText("MAY");
        uint nameField = block2 + checked((uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset);
        for (int i = 0; i < playerName.Length; i++) Memory.Write8(nameField + (uint)i, playerName[i]);
        Memory.Write32(Address("gSaveBlock3Ptr"), Allocate("SaveBlock3"));
        FieldWindows();
        Call("ScriptContext_Init");
        Call("UnlockPlayerFieldControls");
        Call("SetMainCallback2", Address("CB2_Overworld") | 1u);
        Assert.True(game.IsFieldIdle(context));
        // The offset requests_effects=1 adds, as the build measures it, is the one the builder writes
        Assert.Equal(ScriptGameFunctions.RomSize, Named("SCRIPT_NATIVE_EFFECTS_OFFSET"));
        // special numbers come from the build's own table: ShowMapNamePopup is listed twice in data/specials.inc, and like
        // SPECIAL_ShowMapNamePopup it takes the later number
        var functions = ScriptRegistry.Current!.Functions!;
        uint specials = Address("gSpecials"), popup = Address("ShowMapNamePopup") & ~1u;
        var popupEntries = Enumerable.Range(0, (int)((Address("gSpecialsEnd") - specials) / 4))
            .Where(i => (Memory.Read32(specials + 4 * (uint)i) & ~1u) % ScriptGameFunctions.RomSize == popup % ScriptGameFunctions.RomSize).ToList();
        Assert.Equal(2, popupEntries.Count);
        Assert.Equal(popupEntries[^1], functions.Special("ShowMapNamePopup"));
        Assert.Equal(Address("EnterCode") & ~1u, Memory.Read32(specials + 4u * functions.Special("EnterCode")) & ~1u);

        // gWindows[id].window (struct WindowTemplate, include/window.h: bg, tilemapLeft, tilemapTop, width, height, paletteNum,
        // baseBlock), 12 bytes a window with its tileData pointer
        uint windows = Address("gWindows");
        (byte Bg, byte Left, byte Top, byte Width, byte Height, ushort BaseBlock) Window(uint id)
        {
            uint at = windows + 12 * id;
            return (Memory.Read8(at), Memory.Read8(at + 1), Memory.Read8(at + 2), Memory.Read8(at + 3), Memory.Read8(at + 4), Memory.Read16(at + 6));
        }
        uint ScriptAddress(string script) => game.Scripts.AddressOf(prepared.Scripts[script].ToString());
        byte[] Bytes(uint address, int count) => [.. Enumerable.Range(0, count).Select(i => Memory.Read8(address + (uint)i))];
        uint Word(uint address) => BitConverter.ToUInt32(Bytes(address, 4)); // script operands are unaligned; Read32 aligns as the bus does
        var facts = new List<string>();

        switch (feature)
        {
            case NamedSpeakerFeature:
            {
                uint speaker = Address("gSpeakerName");
                Assert.Equal(0xFFu, Call("GetNameboxWindowId"));
                // lock; callnative SetSpeaker; .4byte text: the word the script carries is its own placed text
                uint named = ScriptAddress("named");
                Assert.Equal(0u, Call("ScriptContext_IsEnabled"));
                Assert.Equal((Address("SetSpeaker") & ~1u) | 1u, Word(named + 2));
                uint text = Word(named + 6);
                Assert.Equal(game.Scripts.Encoding.EncodeText("JEREMY"), Bytes(text, 7));
                Run("named");
                Until(() => Call("GetNameboxWindowId") != 0xFF, "the name box opens with the message");
                Assert.Equal(text, Memory.Read32(speaker));
                uint id = Call("GetNameboxWindowId");
                var window = Window(id);
                uint width = game.Config.Current(context, "OW_NAME_BOX_DEFAULT_WIDTH"), height = game.Config.Current(context, "OW_NAME_BOX_DEFAULT_HEIGHT");
                uint expectedWidth = game.Config.Current(context, "OW_NAME_BOX_USE_DYNAMIC_WIDTH") != 0
                    ? Math.Min(Call("ConvertPixelWidthToTileWidth", Call("GetStringWidth", 0, text, 0xFFFFFFFF)), width) : width;
                Assert.Equal((0, 2, 13), (window.Bg, window.Left, window.Top));
                Assert.Equal((expectedWidth, height), ((uint)window.Width, (uint)window.Height));
                Assert.Equal(0x194 - width * height, window.BaseBlock);   // NAME_BOX_BASE_TILE_NUM
                facts.Add($"named: window {id} at (2,13) {window.Width}x{window.Height} base 0x{window.BaseBlock:X}, speaker 0x{text:X8}");
                FinishScript();
                Assert.Equal(0xFFu, Call("GetNameboxWindowId"));   // release closed the message and the box
                Assert.Equal(0u, Memory.Read32(speaker));

                Run("player");
                Until(() => Call("GetNameboxWindowId") != 0xFF, "the built-in speaker's name box opens");
                Assert.Equal(Memory.Read32(Address("gSpeakerNamesTable") + 4 * (uint)SpeakerName.Player), Memory.Read32(speaker));
                FinishScript();
                Assert.Equal(0xFFu, Call("GetNameboxWindowId"));

                bool boxShown = false, messageShown = false;
                Run("none");
                FinishScript(() =>
                {
                    boxShown |= Call("GetNameboxWindowId") != 0xFF;
                    messageShown |= Call("IsFieldMessageBoxHidden") == 0;
                });
                Assert.True(messageShown, "the message itself is shown");
                Assert.False(boxShown, "SP_NAME_NONE shows no name box");
                facts.Add("player: gSpeakerNamesTable[SP_NAME_PLAYER]; none: message without box");
                break;
            }

            case SpeakerVariantsFeature:
            {
                var birch = s_modSpeaker ?? throw new InvalidOperationException("The speaker was not defined while mods loaded.");
                uint speaker = Address("gSpeakerName");
                uint count = Named("SP_NAME_COUNT");
                Assert.Equal(count, birch.Id);   // the first ID after the game's own
                uint birchName = game.Speakers.NameAddress(context, birch.Id);
                Assert.NotEqual(0u, birchName);
                Assert.Equal("BIRCH", game.Speakers.Name(context, birch.Id));
                // The game's own names are unchanged, and an ID nobody defines has none (no read past gSpeakerNamesTable)
                Assert.Equal(Memory.Read32(Address("gSpeakerNamesTable") + 4 * (uint)SpeakerName.Mom), game.Speakers.NameAddress(context, (uint)SpeakerName.Mom));
                Assert.Equal(0u, game.Speakers.NameAddress(context, 250));

                // NPC dialogue: setspeaker with the mod's speaker, then the in-text code, each opening the box with its name
                foreach (string script in new[] { "set", "code" })
                {
                    Run(script);
                    Until(() => Call("GetNameboxWindowId") != 0xFF, $"the {script} speaker's name box opens");
                    Assert.Equal(birchName, Memory.Read32(speaker));
                    FinishScript();
                    Assert.Equal(0xFFu, Call("GetNameboxWindowId"));
                }

                // PokéNav: a match call finds its speaker with IsSpeakerBuffered on the message (MatchCall_PrintIntro), the in-text code
                // at its start; an unknown ID finds none
                uint message = NativeMemory.Allocate(8, "speaker-variants-match-call");
                try
                {
                    void Buffer(byte id)
                    {
                        byte[] bytes = [0xFC, 0x19, id, .. game.Scripts.Encoding.EncodeText("Hi")];
                        for (int i = 0; i < bytes.Length; i++) Memory.Write8(message + (uint)i, bytes[i]);
                        Memory.Write32(speaker, 0);
                    }
                    Buffer(checked((byte)birch.Id));
                    Assert.Equal(1u, Call("IsSpeakerBuffered", message));
                    Assert.Equal(birchName, Memory.Read32(speaker));
                    Buffer(250);
                    Assert.Equal(0u, Call("IsSpeakerBuffered", message));
                    Assert.Equal(0u, Memory.Read32(speaker));
                }
                finally { NativeMemory.Free(message); }

                // Trainers: an approaching trainer's intro shows its trainer name when OW_NAME_BOX_NPC_TRAINER is on
                bool trainerBox = game.Config.Current(context, "OW_NAME_BOX_NPC_TRAINER") != 0;
                var parameters = game.Layout.Struct("_TrainerBattleParameter");
                uint battle = Address("gTrainerBattleParameter");
                uint trainer = 1;
                uint intro = NativeMemory.Allocate(16, "speaker-variants-intro");
                try
                {
                    byte[] introText = game.Scripts.Encoding.EncodeText("Let's battle!");
                    for (int i = 0; i < introText.Length; i++) Memory.Write8(intro + (uint)i, introText[i]);
                    void Field(string name, uint value)
                    {
                        var field = parameters[name];
                        uint at = battle + (uint)field.Offset;
                        if (field.Size == 2) Memory.Write16(at, (ushort)value);
                        else if (field.Size == 1) Memory.Write8(at, (byte)value);
                        else for (int i = 0; i < 4; i++) Memory.Write8(at + (uint)i, (byte)(value >> (8 * i)));   // packed: unaligned
                    }
                    Field("opponentA", trainer);
                    Field("introTextA", intro);
                    Memory.Write8(Address("gApproachingTrainerId"), 0);
                    Memory.Write32(speaker, 0);
                    Call("ShowTrainerIntroSpeech");
                    bool shown = false;
                    for (int frame = 0; frame < 120 && !shown; frame++)
                    {
                        Frame();
                        shown = Call("GetNameboxWindowId") != 0xFF;
                    }

                    uint trainerName = Call("GetTrainerNameFromId", trainer);
                    if (trainerBox)
                    {
                        Assert.True(shown, "the trainer's name box opens with its intro");
                        Assert.Equal(trainerName, Memory.Read32(speaker));
                    }
                    else
                    {
                        Assert.False(shown, "no name box with OW_NAME_BOX_NPC_TRAINER off");
                    }

                    for (int frame = 0; frame < 120 && Call("IsFieldMessageBoxHidden") == 0; frame++) Frame(frame % 8 == 0 ? A : (ushort)0);
                    Call("HideFieldMessageBox");
                    Call("DestroyNamebox");
                    facts.Add($"trainer {trainer}: OW_NAME_BOX_NPC_TRAINER {(trainerBox ? 1 : 0)}, box {(shown ? "shown" : "not shown")}, name 0x{trainerName:X8}");
                }
                finally { NativeMemory.Free(intro); }

                facts.Add($"mod speaker {birch.Key} = ID {birch.Id} (SP_NAME_COUNT {count}) at 0x{birchName:X8}: setspeaker and in-text code open the box; " +
                    "match-call detection finds it; ID 250 has no name");
                break;
            }

            case ItemDescriptionScriptFeature:
            {
                const uint ItemTag = 0xA722; // ITEM_TAG, 0x2722 | BLEND_IMMUNE_FLAG
                uint repel = Named("ITEM_REPEL");
                var sprite = game.Layout.Struct("Sprite");
                uint sprites = Address("gSprites");
                (uint, uint, uint, uint) HeaderWindow() // the description header window (1,1) 28x3, if one is open
                {
                    for (uint i = 0; i < 32; i++)
                    {
                        var w = Window(i);
                        if (w.Bg == 0 && (w.Left, w.Top, w.Width, w.Height) == (1, 1, 28, 3)) return (i, w.Left, w.Top, w.BaseBlock);
                    }
                    return (0xFF, 0, 0, 0);
                }

                if (game.Config.Current(context, "OW_SHOW_ITEM_DESCRIPTIONS") == Named("OW_ITEM_DESCRIPTIONS_OFF"))
                {
                    // Off (the mode selected while the mod loaded): the same script shows nothing and still completes
                    Assert.Equal(0u, Call("ADMG_ItemDescriptionsEnabled"));
                    bool iconShown = false, messageShown = false;
                    Run("repel");
                    FinishScript(() =>
                    {
                        iconShown |= Call("IndexOfSpriteTileTag", ItemTag) != 0xFF || HeaderWindow().Item1 != 0xFF;
                        messageShown |= Call("IsFieldMessageBoxHidden") == 0;
                    });
                    Assert.True(messageShown);
                    Assert.False(iconShown, "OW_ITEM_DESCRIPTIONS_OFF shows no description");
                    Assert.Equal(repel, game.Vars.Get(context, game.Scripts.Encoding.Var("VAR_0x8006")));
                    facts.Add("off: message only, VAR_0x8006 set");
                    break;
                }

                Assert.Equal(Named("OW_ITEM_DESCRIPTIONS_ALWAYS"), game.Config.Current(context, "OW_SHOW_ITEM_DESCRIPTIONS"));
                Assert.Equal(1u, Call("ADMG_ItemDescriptionsEnabled"));
                Run("repel");
                Until(() => Call("IndexOfSpriteTileTag", ItemTag) != 0xFF, "the item icon appears");
                Until(() => Call("IsFieldMessageBoxHidden") == 0, "the message shows with the description");
                Assert.Equal(repel, game.Vars.Get(context, game.Scripts.Encoding.Var("VAR_0x8006")));
                uint icon = Memory.Read8(Address("sItemIconSpriteId"));
                uint iconSprite = sprites + icon * (uint)sprite.Size;
                Assert.Equal((26, 24), ((int)sprite.Access("x2").ReadInt(iconSprite), (int)sprite.Access("y2").ReadInt(iconSprite))); // ITEM_ICON_X/Y: in the header
                Assert.NotEqual(0xFFu, HeaderWindow().Item1);
                facts.Add($"always: icon sprite {icon} at (26,24), header window {HeaderWindow().Item1}");
                FinishScript();
                Assert.Equal(0xFFu, Call("IndexOfSpriteTileTag", ItemTag));
                Assert.Equal(0xFFu, Call("IndexOfSpritePaletteTag", ItemTag));
                Assert.Equal(0xFFu, HeaderWindow().Item1);
                break;
            }

            default:
            {
                uint buffer = Address("gStringVar2");
                ushort result = game.Scripts.Encoding.Var("VAR_RESULT"), temp1 = game.Scripts.Encoding.Var("VAR_TEMP_1");
                void Enter(string text)
                {
                    byte[] bytes = game.Scripts.Encoding.EncodeText(text);
                    for (int i = 0; i < bytes.Length; i++) Memory.Write8(buffer + (uint)i, bytes[i]);
                }
                string savePath = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "code-entry-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
                var save = NativeSaveGateway.Open(savePath, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1, game.Layout.Descriptor, owner => owner != "platform:native-section");
                NativeSaveStore.Current = save.Store; // as the host installs it

                if (feature == CodeOpenFeature)
                {
                    // The upstream code screen through the SDK runner: special EnterCode opens the naming screen titled "Enter code:";
                    // A, Right, A, Right, A types the first keyboard row's first three keys, START moves to OK and A leaves it. The
                    // first capital switches the keyboard to lower case where the build selects it (AUTO_LOWERCASE_KEYBOARD), so the
                    // entry is "Abc" then, "ABC" otherwise; each is a registered code. Keys wait for the page-swap animation, which
                    // ignores input while it runs.
                    var request = game.Codes.RequestEntry();
                    Assert.Equal(CodeEntryState.Queued, request.State);
                    Until(() => !OnCallback("CB2_Overworld"), "the code screen starts");
                    Assert.Equal(CodeEntryState.Open, request.State);
                    Until(() => OnCallback("CB2_NamingScreen"), "the code screen runs");
                    for (int frame = 0; frame < 90; frame++) Frame();   // its fade-in and opening animation
                    uint pageSwap = Address("Task_HandlePageSwapAnim") | 1u;
                    bool swapped = false;
                    void Key(ushort key)
                    {
                        Press(key);
                        swapped |= Call("FuncIsActiveTask", pageSwap) != 0;
                        Until(() => Call("FuncIsActiveTask", pageSwap) == 0, "the keyboard page swap ends");
                        for (int frame = 0; frame < 4; frame++) Frame();
                    }
                    Key(A); Key(Right); Key(A); Key(Right); Key(A);
                    Key(Start);
                    Key(A);
                    Until(() => OnCallback("CB2_ReturnToFieldContinueScript"), "the code screen returns to the field script");
                    string typed = swapped ? "Abc" : "ABC";
                    Assert.Equal(game.Scripts.Encoding.EncodeText(typed), Bytes(buffer, 4));
                    if (game.Symbols.TryGetAddress("sNamingScreen", out uint namingScreen)) Assert.Equal(0u, Memory.Read32(namingScreen));
                    Assert.Equal(CodeEntryState.Open, request.State);   // the script still waits
                    // The field reload's part this fixture stands in for: field windows back, the waiting script enabled
                    Call("SetMainCallback2", Address("CB2_Overworld") | 1u);
                    FieldWindows();
                    Call("ScriptContext_Enable");
                    Until(() => request.State != CodeEntryState.Open, "the entry is checked");
                    FinishScript();
                    string key = swapped ? "typed" : "abc";
                    Assert.Equal((CodeEntryState.Completed, CodeResult.Matched, (ContentKey?)new ContentKey(game.Mod.Manifest.Id, key)),
                        (request.State, request.Result, request.Code));
                    Assert.Equal(1u, game.Vars.Get(context, result));
                    Assert.Equal(1, prepared.Redeemed[key]);
                    facts.Add($"open: naming screen typed \"{typed}\" (lower-case swap {swapped}), returned through CB2_ReturnToFieldContinueScript, matched {key}");
                }
                else if (feature == CodeValidateFeature)
                {
                    // What the code screen leaves in gStringVar2, checked by the script command with no screen
                    foreach (var (text, expected, code) in new[] { ("ABC", CodeResult.Matched, "abc"), ("abc", CodeResult.NoMatch, ""), ("rARE-1", CodeResult.Matched, "loose"),
                                 ("RARE-2", CodeResult.NoMatch, ""), ("", CodeResult.NoMatch, ""), ("SampleCode", CodeResult.NoMatch, "") })
                    {
                        Enter(text);
                        Run("check");
                        FinishScript();
                        Assert.Equal((uint)expected, game.Vars.Get(context, result));
                        facts.Add($"\"{text}\" -> {expected}{(code.Length > 0 ? " " + code : "")}");
                    }

                    Assert.Equal((1, 0, 1, 0), (prepared.Redeemed["abc"], prepared.Redeemed["typed"], prepared.Redeemed["loose"], prepared.Redeemed["candy"]));
                    // The game's own special still answers for its own code
                    Enter("SampleCode");
                    Call("GetCodeFeedback");
                    Assert.Equal(1u, game.Vars.Get(context, result));
                }
                else
                {
                    // The script branches on the result; the handler grants; a one-time code is remembered by the save
                    ushort temp2 = game.Scripts.Encoding.Var("VAR_TEMP_2");
                    uint Desk(string text)
                    {
                        Enter(text);
                        Run("desk");
                        FinishScript();
                        return game.Vars.Get(context, temp1);
                    }

                    Assert.Equal(0x600Du, Desk("RARECANDY"));
                    Assert.Equal(1u, game.Vars.Get(context, temp2));
                    Assert.Equal(0x0A6Au, Desk("RARECANDY"));
                    Assert.Equal(1, prepared.Redeemed["candy"]);
                    Assert.Equal(0x0BADu, Desk("NOPE"));
                    Assert.Equal(0x600Du, Desk("ABC"));
                    Assert.Equal(0x600Du, Desk("ABC"));   // not one-time
                    Assert.Equal(2, prepared.Redeemed["abc"]);

                    // Saved and loaded: still redeemed; a different save: redeemable again
                    save.Store.Commit(new Dictionary<string, byte[]>(), _ => false);
                    NativeSaveStore.Current = NativeSaveGateway.Open(savePath, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1, game.Layout.Descriptor, owner => owner != "platform:native-section").Store;
                    Assert.NotNull(game.SaveData.Get("code-redeemed:candy"));
                    Assert.Equal(0x0A6Au, Desk("RARECANDY"));
                    string other = Path.Combine(Path.GetDirectoryName(savePath)!, "other-" + NativeSaveContainer.FileName);
                    NativeSaveStore.Current = NativeSaveGateway.Open(other, game.Layout.Identity.GameId, game.Layout.Identity.RomSha1, game.Layout.Descriptor, owner => owner != "platform:native-section").Store;
                    Assert.Equal(0x600Du, Desk("RARECANDY"));
                    Assert.Equal(2, prepared.Redeemed["candy"]);
                    facts.Add("desk: matched/again/none branches; one-time kept across save and load, fresh for another save");
                }

                break;
            }
        }

        Console.WriteLine($"{feature}: {string.Join("; ", facts)}.");
    }
}
