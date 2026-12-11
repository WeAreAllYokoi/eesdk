using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // GetSetPokedexFlag's cases (include/constants/pokedex.h)
    private const uint DexGetSeen = 0, DexGetCaught = 1, DexSetSeen = 2, DexSetCaught = 3;
    // enum ADMG_ExtendedStore (include/admg_extended.h), and NATIONAL_DEX_BULBASAUR
    private const uint ExtendedDexSeen = 1, ExtendedDexCaught = 2, NationalDexBulbasaur = 1;

    // new-game/extended-stores: what a new game does to the extended stores (src/admg_extended.c), the saved state indexed by
    // content added at run time. A save holds an added trainer beaten and an added National Dex number seen and caught; the
    // game loads it, as it does once at boot before the title screen, and the player then picks New Game (NewGameInitData).
    // A new game must start with all of them clear, like the base game's defeat flags and Pokédex bits it clears beside them.
    private static object VerifyNewGameClearsExtendedStores(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        var layout = game.Layout;
        var descriptor = layout.Descriptor;
        Assert.Contains(descriptor.Durable, d => d.Section == "ADMG_SAVE_SECTION_EXTENDED_TRAINER_DEFEATS");
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(output, "new-game-extended-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var encoding = ScriptEncoding.For(layout);
        new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor), encoding.EncodeText, _ => { }).InstallForSdk(save.Store);
        // One added trainer (its defeat flag is the first extended flag) and one added National Dex number
        var trainer = game.Content.Add(ExpansionContent.Trainers, "new-game-beaten", r => r.CopyFrom(ContentRef.Base("TRAINER_CALVIN_1")));
        var dex = game.Content.Add(ExpansionContent.NationalDex, "new-game-dex");
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        Relocations.Freeze();
        var h = new FrameHarness(game, context);
        try
        {
            h.StartPrivateGame();
            uint trainerId = game.ContentId(ExpansionContent.Trainers, ContentRef.Added(trainer));
            uint dexNo = game.ContentId(ExpansionContent.NationalDex, ContentRef.Added(dex));
            uint defeatFlag = h.Named("ADMG_ADDED_TRAINER_FLAGS_START") + (trainerId - h.Named("FIRST_ADDED_TRAINER"));
            Assert.Equal(h.Named("FIRST_ADDED_NATIONAL_DEX"), dexNo);
            uint baseDex = NationalDexBulbasaur;
            uint badge = h.Named("FLAG_BADGE01_GET");
            uint Dex(uint number, uint getCase) => h.Call("GetSetPokedexFlag", number, getCase) & 0xFF;
            (uint Defeated, uint Seen, uint Caught, uint BaseSeen, uint Badge) State() =>
                (h.Call("FlagGet", defeatFlag), Dex(dexNo, DexGetSeen), Dex(dexNo, DexGetCaught), Dex(baseDex, DexGetSeen), h.Call("FlagGet", badge));

            // The player beats the added trainer, sees and catches the added species' number, sees Bulbasaur and wins a badge
            h.Call("SetTrainerFlag", trainerId);
            h.Call("GetSetPokedexFlag", dexNo, DexSetSeen);
            h.Call("GetSetPokedexFlag", dexNo, DexSetCaught);
            h.Call("GetSetPokedexFlag", baseDex, DexSetSeen);
            h.Call("FlagSet", badge);
            Assert.Equal((1u, 1u, 1u, 1u, 1u), State());
            Assert.Equal(SaveStatusOk, h.Call("TrySavingData", SaveNormal));

            // Boot: the stores start zeroed (ADMG_InitExtendedStores), and LoadGameSave reads the save into them
            uint defeatByte = h.Call("ADMG_GetExtendedFlagPointer", defeatFlag);
            uint seenByte = h.Call("ADMG_GetExtendedBitPointer", ExtendedDexSeen, dexNo - h.Named("FIRST_ADDED_NATIONAL_DEX"));
            uint caughtByte = h.Call("ADMG_GetExtendedBitPointer", ExtendedDexCaught, dexNo - h.Named("FIRST_ADDED_NATIONAL_DEX"));
            Assert.True(defeatByte != 0 && seenByte != 0 && caughtByte != 0, "the extended stores hold the added trainer and dex number");
            Memory.Write8(defeatByte, 0); Memory.Write8(seenByte, 0); Memory.Write8(caughtByte, 0);
            Assert.Equal((0u, 0u, 0u), (h.Call("FlagGet", defeatFlag), Dex(dexNo, DexGetSeen), Dex(dexNo, DexGetCaught)));
            Assert.Equal(SaveStatusOk, h.Call("LoadGameSave", SaveNormal));
            var loaded = State();
            Assert.Equal((1u, 1u, 1u, 1u, 1u), loaded);

            // The title screen's New Game
            h.Call("NewGameInitData");
            var afterNewGame = State();
            // What the base game keeps in SaveBlock1 starts clear
            Assert.Equal((0u, 0u), (afterNewGame.BaseSeen, afterNewGame.Badge));
            var result = new
            {
                defeatFlag = $"0x{defeatFlag:X}", dexNumber = dexNo,
                loaded = new { loaded.Defeated, loaded.Seen, loaded.Caught, loaded.BaseSeen, loaded.Badge },
                afterNewGame = new { afterNewGame.Defeated, afterNewGame.Seen, afterNewGame.Caught, afterNewGame.BaseSeen, afterNewGame.Badge },
            };
            Assert.Equal((0u, 0u, 0u), (afterNewGame.Defeated, afterNewGame.Seen, afterNewGame.Caught));   // ADMG_ClearExtendedStores
            return result;
        }
        finally
        {
            h.FreeAll();
        }
    }
}
