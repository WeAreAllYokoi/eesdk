using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // hgss: the HGSS-style Pokédex (POKEDEX_PLUS_HGSS, policy ADMG_POLICY_HGSS_POKEDEX; src/pokedex_plus_hgss.c) opened from the
    // field and driven with keys through its info, area, stats (with the moves list), evolution and forms pages; its style
    // options (HGSS_DARK_MODE, HGSS_DECAPPED), visibility options (HGSS_HIDE_UNSEEN_EVOLUTION_NAMES,
    // HGSS_HIDE_UNOWNED_EVOLUTION_METHODS) and the teachable-learnset order HGSS_SORT_TMS_BY_NUM (pokemon.c).
    // hgss variants, all with POKEDEX_PLUS_HGSS: "base"; "hidden" (HGSS_HIDE_UNSEEN_EVOLUTION_NAMES and
    // HGSS_HIDE_UNOWNED_EVOLUTION_METHODS); "sorted" (HGSS_SORT_TMS_BY_NUM); "dark", "decapped", "dark-decapped" (HGSS_DARK_MODE,
    // HGSS_DECAPPED)
    private static void ConfigureHgss(GameConfig config, string variant)
    {
        config.ConfigureNamed("POKEDEX_PLUS_HGSS", "TRUE");
        string[] options = variant switch
        {
            "base" => [], "hidden" => ["HGSS_HIDE_UNSEEN_EVOLUTION_NAMES", "HGSS_HIDE_UNOWNED_EVOLUTION_METHODS"], "sorted" => ["HGSS_SORT_TMS_BY_NUM"],
            "dark" => ["HGSS_DARK_MODE"], "decapped" => ["HGSS_DECAPPED"], "dark-decapped" => ["HGSS_DARK_MODE", "HGSS_DECAPPED"],
            _ => throw new ArgumentException("hgss variant " + variant),
        };
        foreach (string option in options) config.ConfigureNamed(option, "TRUE");
    }

    private static void VerifyHgssPokedex(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        // Everything printed (TextPrinterTemplate.currentChar), decoded
        var printed = new List<string>();
        game.Functions.Wrap("AddTextPrinter", (c, next) => { printed.Add(FieldScene.Decode(Memory.Read32(c.Argument(0)))); next(); });
        var counts = new Dictionary<string, int>();
        foreach (string name in new[] { "PrintStatsScreen_Left", "PrintStatsScreen_Abilities", "PrintStatsScreen_Moves_Top", "Task_LoadEvolutionScreen", "Task_LoadFormsScreen", "TryOpenPokedexPage_HGSS" })
        {
            counts[name] = 0;
            game.Functions.Wrap(name, (_, next) => { counts[name]++; next(); });
        }
        var bgPalettes = new List<uint>();
        game.Functions.Wrap("LoadPalette", (c, next) => { if (c.Argument(1) == 1) bgPalettes.Add(c.Argument(0)); next(); }); // BG_PLTT_ID(0) + 1
        var sheets = new List<uint>();
        var spritePalettes = new List<uint>();
        game.Functions.Wrap("LoadCompressedSpriteSheet", (c, next) => { sheets.Add(c.Argument(0)); next(); });
        game.Functions.Wrap("LoadSpritePalette", (c, next) => { spritePalettes.Add(c.Argument(0)); next(); });

        scene.Warp("MAP_ROUTE101", 10, 10);
        // National mode, numerical order; Bulbasaur seen and caught, Ivysaur seen, Venusaur unseen
        scene.Call("EnableNationalPokedex");
        uint Pokedex() => scene.SaveBlock2 + scene.Offset("SaveBlock2", "pokedex"); // the save blocks move
        scene.Set("Pokedex", "mode", Pokedex(), 1); // DEX_MODE_NATIONAL
        scene.Set("Pokedex", "order", Pokedex(), 0); // ORDER_NUMERICAL
        uint Dex(string species) => scene.Call("SpeciesToNationalPokedexNum", scene.Species(species));
        const uint setSeen = 2, setCaught = 3; // FLAG_SET_SEEN, FLAG_SET_CAUGHT (include/constants/pokedex.h)
        scene.Call("GetSetPokedexFlag", Dex("SPECIES_BULBASAUR"), setSeen);
        scene.Call("GetSetPokedexFlag", Dex("SPECIES_BULBASAUR"), setCaught);
        scene.Call("GetSetPokedexFlag", Dex("SPECIES_IVYSAUR"), setSeen);

        bool Task(string function) => scene.TaskActive(function);
        void Open()
        {
            scene.Call("SetMainCallback2", scene.Address("CB2_OpenPokedex") | 1u);
            scene.Wait(150);
        }
        void Close()
        {
            for (int i = 0; !scene.Idle(); i++)
            {
                if (i > 2400) throw new TimeoutException($"The Pokédex did not close (callback2 {scene.Callback2Name}).");
                scene.Frame(i % 40 == 0 ? FieldScene.B : (ushort)0);
            }
        }
        string TextSince(int from) => string.Join(" | ", printed.Skip(from));
        // From the list: A on the selected entry, then Right to each later page; returns what each page printed
        Dictionary<string, (bool Reached, string Text)> Pages(int down)
        {
            var pages = new Dictionary<string, (bool, string)>();
            Open();
            for (int i = 0; i < down; i++) { scene.Press(FieldScene.Down, 20); }
            int from = printed.Count;
            scene.Press(FieldScene.A, 150);
            pages["info"] = (Task("Task_HandleInfoScreenInput"), TextSince(from));
            // Right through area, stats and evolution; Start opens the forms page from the evolution page (Task_HandleEvolutionScreenInput)
            foreach (var (page, task, key) in new[] { ("area", "", FieldScene.Right), ("stats", "Task_HandleStatsScreenInput", FieldScene.Right),
                ("evolution", "Task_HandleEvolutionScreenInput", FieldScene.Right), ("forms", "Task_HandleFormsScreenInput", FieldScene.Start) })
            {
                from = printed.Count;
                scene.Press(key, 150);
                bool reached = task == "" || Task(task);
                pages[page] = (reached, TextSince(from));
                if (!reached) break;
            }
            Close();
            return pages;
        }

        int moveSize = game.Layout.Struct("SaveBlock1")["outbreakPokemonMoves"].Element!.Size; // the width of enum Move
        uint unavailable = scene.Named("MOVE_UNAVAILABLE");
        var tmOf = new Dictionary<uint, int>();
        foreach (var (name, item) in game.Ids.Items)
            if (name.StartsWith("ITEM_TM", StringComparison.Ordinal) && int.TryParse(name.AsSpan(7), out int number))
                tmOf.TryAdd(scene.Call("ItemIdToBattleMoveId", (uint)item), number);
        List<int> TmNumbers(string species)
        {
            uint list = scene.Call("GetSpeciesTeachableLearnset", scene.Species(species));
            var numbers = new List<int>();
            for (uint at = list; ; at += (uint)moveSize)
            {
                uint move = moveSize == 2 ? Memory.Read16(at) : Memory.Read32(at);
                if (move == unavailable || at - list > 2000) break;
                if (tmOf.TryGetValue(move, out int tm)) numbers.Add(tm);
            }
            return numbers;
        }
        bool dark = variant.Contains("dark"), decapped = variant.Contains("decapped");
        switch (variant)
        {
            case "base":
            {
                // detailed-species-information + move-evolution-and-form-information: Bulbasaur, caught
                var bulbasaur = Pages(0);
                Assert.True(counts["TryOpenPokedexPage_HGSS"] > 0);
                Assert.True(bulbasaur["info"].Reached && bulbasaur["stats"].Reached, $"pages reached: {string.Join(", ", bulbasaur.Select(p => $"{p.Key} {p.Value.Reached}"))}");
                string stats = bulbasaur["stats"].Text;
                Assert.True(counts["PrintStatsScreen_Left"] > 0 && counts["PrintStatsScreen_Abilities"] > 0 && counts["PrintStatsScreen_Moves_Top"] > 0, string.Join(", ", counts));
                // Base stats, catch rate, growth rate and the shown ability, as gSpeciesInfo gives them for Bulbasaur
                foreach (string shown in new[] { "Bulbasaur", "HP", "45", "49", "65", "VERY HARD", "MED. SLOW", "Overgrow" }) Assert.Contains(shown, stats);
                cases.Add(new { feature = "hgss/detailed-species-information", species = "SPECIES_BULBASAUR (caught)", statsPageReached = true,
                    printers = new { left = counts["PrintStatsScreen_Left"], abilities = counts["PrintStatsScreen_Abilities"] }, statsPageText = stats });
                Assert.True(bulbasaur["evolution"].Reached && bulbasaur["forms"].Reached, $"evolution {bulbasaur["evolution"].Reached}, forms {bulbasaur["forms"].Reached}");
                string evolution = bulbasaur["evolution"].Text;
                Assert.Contains("Ivysaur", evolution);
                Assert.Contains("Venusaur", evolution);
                Assert.Contains("16", evolution); // Bulbasaur evolves at level 16
                Assert.DoesNotContain("Unknown", evolution);
                cases.Add(new { feature = "hgss/move-evolution-and-form-information", species = "SPECIES_BULBASAUR (caught)", movesListPrinted = counts["PrintStatsScreen_Moves_Top"],
                    evolutionPage = evolution, formsPageReached = true, formsPageText = bulbasaur["forms"].Text,
                    limit = "egg moves under HGSS_SHOW_EGG_MOVES_FOR_EVOS are not counted (the moves list counters are in the unmeasured PokedexView)" });
                // Ivysaur, seen but not caught: the stats page refuses (SE_FAILURE) and nothing past the area page opens
                var ivysaur = Pages(1);
                Assert.True(ivysaur["info"].Reached && !ivysaur["stats"].Reached, $"Ivysaur pages: {string.Join(", ", ivysaur.Select(p => $"{p.Key} {p.Value.Reached}"))}");
                // The teachable list at the compiled order (by name): its TMs are not in TM order
                var tms = TmNumbers("SPECIES_BULBASAUR");
                Assert.False(tms.SequenceEqual(tms.Order()), "the default list is already in TM order");
                cases.Add(new { feature = "hgss/pokedex-visibility-and-sorting", setting = "compiled (nothing hidden, TMs by name)", seenNotCaughtStatsRefused = true,
                    evolutionPageShowsNamesAndMethods = evolution, teachableTmNumbers = tms });
                Style();
                Probe();
                break;
            }
            case "hidden":
            {
                string hidden = Pages(0)["evolution"].Text;
                Assert.Contains("???", hidden); // Venusaur, unseen
                Assert.DoesNotContain("Venusaur", hidden);
                Assert.Contains("Ivysaur", hidden); // seen
                Assert.Contains("Unknown", hidden); // Ivysaur's method: not caught
                cases.Add(new { feature = "hgss/pokedex-visibility-and-sorting", setting = "HGSS_HIDE_UNSEEN_EVOLUTION_NAMES, HGSS_HIDE_UNOWNED_EVOLUTION_METHODS", evolutionPage = hidden });
                break;
            }
            case "sorted":
            {
                // TM order in teachable learnsets (every reader, not only the Pokédex)
                var tms = TmNumbers("SPECIES_BULBASAUR");
                Assert.True(tms.Count >= 3 && tms.SequenceEqual(tms.Order()), $"TM numbers in the sorted list: {string.Join(",", tms)}");
                var pages = Pages(0);
                Assert.True(pages["stats"].Reached);
                cases.Add(new { feature = "hgss/pokedex-visibility-and-sorting", setting = "HGSS_SORT_TMS_BY_NUM", species = "SPECIES_BULBASAUR", teachableTmNumbers = tms, statsPage = pages["stats"].Text });
                break;
            }
            default:
                Style();
                break;
        }

        // dark-mode-and-text-style: the BG palettes (TryLoadPokedexBgPalette_HGSS) and the interface sprite sheet and palette
        // (sInterfaceSpriteSheet[HGSS_DECAPPED], sInterfaceSpritePalette[HGSS_DARK_MODE])
        void Style()
        {
            uint lightPal = scene.Address("sPokedexPlusHGSS_National_Pal") + 2, darkPal = scene.Address("sPokedexPlusHGSS_National_dark_Pal") + 2;
            bool haveSheets = game.Symbols.TryGetAddress("sInterfaceSpriteSheet", out uint sheetTable) & game.Symbols.TryGetAddress("sInterfaceSpritePalette", out uint paletteTable);
            bgPalettes.Clear(); sheets.Clear(); spritePalettes.Clear();
            int from = printed.Count;
            Open();
            string listText = TextSince(from);
            Close();
            Assert.Contains(dark ? darkPal : lightPal, bgPalettes);
            Assert.DoesNotContain(dark ? lightPal : darkPal, bgPalettes);
            if (haveSheets)
            {
                Assert.Contains(sheetTable + (decapped ? 8u : 0u), sheets); // struct CompressedSpriteSheet is 8 bytes
                Assert.Contains(paletteTable + (dark ? 8u : 0u), spritePalettes); // struct SpritePalette is 8 bytes
            }
            cases.Add(new { feature = "hgss/dark-mode-and-text-style", dark, decapped, bgPalette = dark ? "sPokedexPlusHGSS_National_dark_Pal" : "sPokedexPlusHGSS_National_Pal",
                interfaceTablesMeasured = haveSheets, interfaceSheetIndex = decapped ? 1 : 0, interfacePaletteIndex = dark ? 1 : 0, listText,
                screenshots = "none: Emerald Expansion's own screens, unchanged; palettes and sheets are checked by address" });
        }

        // Probe (not a listed feature): the Hoenn-mode list. CreatePokedexList (pokedex.c) loops i < REGIONAL_DEX_COUNT and asks
        // RegionalToNationalOrder(i + 1); HoennToNationalOrder returns 0 for HOENN_DEX_COUNT itself, and GetSetPokedexFlag(0, ...)
        // then indexes dexSeen[(0 - 1) / 8], 512 MB away
        void Probe()
        {
            uint hoennCount = 1;
            while (scene.Call("HoennToNationalOrder", hoennCount) != 0) hoennCount++;
            string? fault = null;
            scene.Set("Pokedex", "mode", Pokedex(), 0); // DEX_MODE_HOENN
            try { Open(); Close(); }
            catch (Exception error) { fault = error.InnerException?.Message ?? error.Message; }
            cases.Add(new { probe = "hgss/hoenn-mode-list", lastHoennNumberWithNationalOrder = hoennCount - 1, hoennToNationalOrderOfNext = 0, listOpenedInHoennMode = fault is null, fault });
        }
    }
}
