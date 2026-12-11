using System.Text.Json;
using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private const string ConfigMoveDataFeature = "config/move-data";

    // B_UPDATED_MOVE_DATA selected alone (it changes hundreds of move, item and ability rows, which would overlap the other
    // data options' rows): its battle-animation reads follow the selection, and every
    // measured row is composed. Isolated private save and registry; nothing is installed.
    private static void VerifyConfigMoveData(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string work)
    {
        const string option = "B_UPDATED_MOVE_DATA";
        var descriptor = game.Layout.Descriptor;
        uint Named(string name) => descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        Assert.True(descriptor.TryGetSection("configVariants", out var variants));
        Assert.True(descriptor.TryGetSection("structs", out var structs));
        uint gen6 = Named("GEN_6");
        var writes = variants.GetProperty("options").GetProperty(option).GetProperty("values").GetProperty(gen6.ToString()).EnumerateArray().ToArray();
        Assert.NotEmpty(writes);
        var tables = writes.Select(w => w.GetProperty("table").GetString()!).ToHashSet();

        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "config-move-data-save-" + Guid.NewGuid().ToString("N"))).FullName, NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(path, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor, owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor).Where(kind => tables.Contains(kind.Table)),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);

        var config = game.Config;
        Assert.Contains(option, config.FixedOptions);                          // compiled data reads it ...
        Assert.True(config.IsSelectable(option), config.Describe(option).Reason); // ... measured per value, no code read left

        // The animation task Leech Life and Poison Gas branch on, run as createvisualtask runs it
        uint args = game.Symbols.Address("gBattleAnimArgs"), visualTasks = game.Symbols.Address("gAnimVisualTaskCount");
        uint task = game.Symbols.Address("AnimTask_UpdatedMoveDataAtLeast");
        bool AtLeast(string generation)
        {
            uint id = Call("CreateTask", task | 1, 2);
            Memory.Write8(visualTasks, 1);
            Memory.Write16(args, (ushort)Named(generation));
            Call("AnimTask_UpdatedMoveDataAtLeast", id);
            Assert.Equal(0, Memory.Read8(visualTasks)); // it ends itself as a visual task
            return Memory.Read16(args + 2 * Named("ARG_RET_ID")) != 0;
        }
        Assert.True(AtLeast("GEN_7")); // the source value, GEN_LATEST: Leech Life uses Giga Drain's absorb effect
        config.ConfigureNamed(option, "GEN_6");
        Assert.False(AtLeast("GEN_7")); // Gen 6 Leech Life: the old absorb effect
        Assert.True(AtLeast("GEN_5"));  // Gen 6 Poison Gas still blends the whole defending side
        Assert.Equal(gen6, config.Current(context, option));
        Assert.NotEqual(gen6, config.Default(context, option));

        Relocations.Freeze();
        foreach (string table in tables)
        {
            string element = descriptor.Table(table).Element!;
            AssertConfigWrites(game, structs, [.. writes.Where(w => w.GetProperty("table").GetString() == table)], table, element);
        }
        Assert.Equal(gen6, config.Current(context, option));
    }
}
