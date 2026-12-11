using System.Text;
using ADMG101.Modding.Persistence;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>
/// A mod's view of the native save: its own sections through <see cref="ExpansionGame.SaveData"/>, the IDs its added content
/// keeps from session to session, and a save recovered from its backup. Each test opens its save in a folder of its own.
/// </summary>
public sealed class PersistenceSdkTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("sdk-save").FullName;

    private string SavePath => Path.Combine(_directory, NativeSaveContainer.FileName);

    public void Dispose()
    {
        NativeSaveStore.Current = null;
        Directory.Delete(_directory, recursive: true);
    }

    private NativeSaveStore Open() => NativeSaveStore.Current = new NativeSaveStore(SavePath, ComposedContent.GameId, "ab", "cd");

    private static ExpansionGame Game() => PlacedSurface.Game(new Dictionary<string, uint>());

    [Fact]
    public void ModSectionsCommitWithTheGamesSaveAndAChangeNoSaveFollowsIsDropped()
    {
        var game = Game();
        Assert.Throws<NotSupportedException>(() => game.SaveData); // a cartridge-flash build has no native save

        var store = Open();
        game.SaveData.Set("visits", [3]);
        game.SaveData.Set("scratch", [1]);
        game.SaveData.Remove("scratch");
        Assert.Equal([3], game.SaveData.Get("visits"));
        Assert.False(File.Exists(SavePath)); // nothing reaches the disk before the game saves

        store.Commit(new Dictionary<string, byte[]> { ["game/saveblock1"] = [1] }, _ => true);
        var reopened = Open();
        Assert.Equal(["game/saveblock1", "mods/sdk-test-c/visits"], reopened.Committed!.Sections.Keys);
        Assert.Equal([3], Game().SaveData.Get("visits"));
        Assert.Equal(["visits"], Game().SaveData.Names);

        // The game reloads its save without saving: the mod's change goes with the game's unsaved progress
        Game().SaveData.Set("visits", [4]);
        reopened.DiscardUncommittedModData();
        Assert.Equal([3], Game().SaveData.Get("visits"));
    }

    [Fact]
    public void AddedContentKeepsItsIdAcrossSessionsAndARemovedKeyIsNeverReused()
    {
        uint glimmerfox, mossling;
        using (var first = new ComposedContent(Open()))
        {
            var mod = first.Game.Content;
            var a = mod.Add(ExpansionContent.Species, "glimmerfox", r => r.CopyFrom("SPECIES_EEVEE"));
            var b = mod.Add(ExpansionContent.Species, "mossling", r => r.CopyFrom("SPECIES_EEVEE"));
            first.Compose();
            (glimmerfox, mossling) = (first.Added(ExpansionContent.Species, a), first.Added(ExpansionContent.Species, b));

            // The mod keeps the key, not the number, in its own save data
            first.Game.SaveData.Set("partner", Encoding.UTF8.GetBytes(a.ToString()));
            NativeSaveStore.Current!.Commit(new Dictionary<string, byte[]> { ["game/saveblock1"] = [1] }, _ => true);
        }

        // The next session: glimmerfox is gone, a new species comes first in composition order
        using var second = new ComposedContent(Open());
        var content = second.Game.Content;
        var added = content.Add(ExpansionContent.Species, "aardling", r => r.CopyFrom("SPECIES_EEVEE"));
        var kept = content.Add(ExpansionContent.Species, "mossling", r => r.CopyFrom("SPECIES_EEVEE"));
        second.Compose();

        Assert.Equal(mossling, second.Added(ExpansionContent.Species, kept));
        uint aardling = second.Added(ExpansionContent.Species, added);
        Assert.True(aardling > Math.Max(glimmerfox, mossling)); // glimmerfox's ID is quarantined, not reused
        Assert.Contains(second.Registry.Report!.Quarantined[ExpansionContent.Species], key => key.ToString() == "sdk-test-c:glimmerfox");
        Assert.Equal("sdk-test-c:glimmerfox", Encoding.UTF8.GetString(second.Game.SaveData.Get("partner")!));
    }

    [Fact]
    public void ApricornTreesKeepTheirPickedStateByNameWhenTheirIdsChange()
    {
        const string fixture = "apricorn-picked-by-name";
        string[] functions = ["ADMG_GetApricornTree", "ADMG_PickApricornTree", "ADMG_SetApricornTreePicked", "IsApricornTreePicked",
            "DailyResetApricornTrees", "ADMG_GetFeatureState", "CopyPartyAndObjectsToSave", "CopyPartyAndObjectsFromSave"];
        var layout = SdkLayout.From(TestDescriptors.Edited(root => FixtureFunctionAliases.Add(root, fixture, functions)));
        // The picked bits by tree ID, as the native record keeps them
        var native = SyntheticGame.Load(new GameLoadContext(fixture), SyntheticGame.Source([("gMain", 0x03001000u)],
            functions.Select((name, i) => (FixtureFunctionAliases.Prefix(fixture) + name, 0x08198000u + (uint)(16 * i), name switch
            {
                "ADMG_SetApricornTreePicked" => "if (ctx.R1 != 0) Seen[0] |= 1u << (int)ctx.R0; else Seen[0] &= ~(1u << (int)ctx.R0); ctx.R0 = 1;",
                "IsApricornTreePicked" => "ctx.R0 = (Seen[0] >> (int)ctx.R0) & 1;",
                "ADMG_GetFeatureState" => "ctx.R0 = 0x02030000;",
                _ => "ctx.R0 = 0;",
            }))));
        Assert.True(layout.Descriptor.TryGetNamedValue("ITEM_RED_APRICORN", out long item));
        var store = Open();

        (ExpansionGame Game, ModSession Session, Dictionary<string, int> Ids) Launch(params string[] trees)
        {
            GameApricorns.ResetTrees();
            LibRecomp.Relocations.Reset();
            ExpansionGame? game = null;
            var ids = new Dictionary<string, int>();
            var session = ModSession.Load(LibRecomp.Mods.ModLoadFailurePolicy.StopGame, mod =>
            {
                game = SdkTestHost.Attach(ModApiMod.For(mod), layout, native.Binding, false);
                foreach (string tree in trees) ids[tree] = game.Apricorns.Define(tree, new((uint)item, 1, 1));
            });
            Assert.Empty(session.Errors);
            return (game!, session, ids);
        }

        void Call(ExpansionGame game, string function) =>
            Threads.InContext(new LibRecomp.RecompContext { R13 = 0x03007E00 }, context => game.Functions.Call(context, function));

        byte[] block;
        var first = Launch("oak", "pine");
        using (first.Session)
        {
            native.Seen[0] = 1u << first.Ids["pine"];
            Call(first.Game, "CopyPartyAndObjectsToSave");   // the game saves: the mod records its picked trees by name
            block = first.Game.SaveData.Get("apricorn-trees-picked")!;
            Assert.Equal("[\"pine\"]", Encoding.UTF8.GetString(block));
        }

        // The next launch defines another tree first, so pine has a new ID, and oak's old bit is set
        var second = Launch("elm", "oak", "pine");
        using (second.Session)
        {
            Assert.NotEqual(first.Ids["pine"], second.Ids["pine"]);
            second.Game.SaveData.Set("apricorn-trees-picked", block);   // the same mod's save data (the test's mod IDs differ by session)
            native.Seen[0] = 1u << second.Ids["oak"];
            Call(second.Game, "CopyPartyAndObjectsFromSave");   // the game has read its save
            Assert.Equal(1u << second.Ids["pine"], native.Seen[0]);
        }
    }

    [Fact]
    public void ADamagedSaveLoadsFromItsBackupWithTheModDataOfThatSave()
    {
        var store = Open();
        Game().SaveData.Set("visits", [1]);
        store.Commit(new Dictionary<string, byte[]> { ["game/saveblock1"] = [1] }, _ => true);
        Game().SaveData.Set("visits", [2]);
        store.Commit(new Dictionary<string, byte[]> { ["game/saveblock1"] = [2] }, _ => true);
        Assert.False(Open().LoadedFromBackup);

        // The save is damaged: the platform loads the backup, the commit before it, and says so
        byte[] bytes = File.ReadAllBytes(SavePath);
        bytes[^1] ^= 0xFF;
        File.WriteAllBytes(SavePath, bytes);
        var recovered = Open();

        Assert.True(recovered.LoadedFromBackup);
        Assert.Equal([1], Game().SaveData.Get("visits"));
        Assert.Equal([1], recovered.Committed!.Sections["game/saveblock1"]);
    }
}
