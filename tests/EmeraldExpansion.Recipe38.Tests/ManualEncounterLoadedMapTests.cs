using System.Text.Json;
using System.Reflection;
using AGBModern;
using EmeraldExpansion.Sdk;
using LibRecomp;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // Executable selector: isolated private state, real existing map, real loader, graphics and sprite consumers.
    // No object/template is inserted directly into live state, and no native consumer is replaced.
    private static void VerifyDeclaredManualEncounterOnLoadedMap(ExpansionGame game, GuestContext context, string work, bool automatic = false)
    {
        uint Call(string name, params uint[] args) => game.Functions.Call(context, name, args).Value;
        uint Named(string name) => game.Layout.Descriptor.TryGetNamedValue(name, out long value) ? checked((uint)value) : throw new InvalidDataException("Missing measured identity: " + name);
        var map = game.Ids.Maps[automatic ? "MAP_ROUTE101" : "MAP_LITTLEROOT_TOWN"];
        uint species = (uint)game.Ids.Species["SPECIES_PIKACHU"];
        const byte localId = 200, level = 10;
        // This goes through the public declaration route, before startup freezes declarations.
        Assert.False(Relocations.IsFrozen);
        game.OverworldEncounters.DeclareManual(map, new(localId, species, level, new(5, 10)));
        if (automatic)
        {
            game.Config.Configure("WE_OW_ENCOUNTERS", 1u);
            foreach (var option in new[] { "WE_OWE_SHINY_SPARKLE", "WE_OWE_PREVENT_SHINY_DESPAWN",
                "WE_OWE_SPAWN_REPLACEMENT", "WE_OWE_NO_REPEL_DEXNAV_COLLISION", "WE_OWE_DESPAWN_ON_ENTER_TOWN" })
                game.Config.ConfigureNamed(option, "TRUE");
            foreach (var binding in new[] { "WE_OWE_FLAG_DISABLED", "DN_FLAG_SEARCHING", "P_FLAG_FORCE_SHINY" })
                game.FeatureBindings.Configure(binding, true);
        }
        Relocations.Freeze();

        var allocations = new List<uint>();
        uint Allocate(int size, string label)
        {
            uint address = NativeMemory.Allocate(size, "native-proof-manual-owe-" + label);
            allocations.Add(address);
            return address;
        }
        uint save1Pointer = game.Symbols.Address("gSaveBlock1Ptr"), save2Pointer = game.Symbols.Address("gSaveBlock2Ptr");
        uint previousSave1 = Memory.Read32(save1Pointer), previousSave2 = Memory.Read32(save2Pointer);
        uint save3Pointer = game.Symbols.Address("gSaveBlock3Ptr"), previousSave3 = Memory.Read32(save3Pointer);
        uint main = game.Symbols.Address("gMain");
        var mainLayout = game.Layout.Struct("Main");
        Assert.True(Memory.TryGetSpan(main, mainLayout.Size, out var originalMain));
        byte[] previousMain = originalMain.ToArray();
        try
        {
            Memory.Write32(save1Pointer, Allocate(game.Layout.Struct("SaveBlock1").Size, "save1"));
            uint save2 = Allocate(game.Layout.Struct("SaveBlock2").Size, "save2");
            Memory.Write32(save2Pointer, save2);
            Memory.Write32(save3Pointer, Allocate(game.Layout.Struct("SaveBlock3").Size, "save3"));
            uint playerName = save2 + (uint)game.Layout.Struct("SaveBlock2")["playerName"].Offset;
            Memory.Write8(playerName, 0xBB); Memory.Write8(playerName + 1, 0xFF); // Valid native player name and EOS.
            Call("InitHeap", Allocate(0x80000, "heap"), 0x80000);
            Call("ResetTasks");
            Call("ResetSpriteData");
            Call("ResetPaletteFade");
            Call("FreeAllSpritePalettes");
            Call("FieldEffectActiveListClear");
            // Match the proven isolated native scene startup: DMA/audio require the platform engines even without frames.
            typeof(Video).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [false]);
            typeof(APU).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            Call("m4aSoundInit");
            Call("InitIntrHandlers");
            Call("ScriptContext_Init");

            // WarpIntoMap calls ApplyCurrentWarp, LoadCurrentMapData and SetPlayerCoordsFromWarp.
            // The real template and grid loaders then use the SDK-composed native map header.
            Call("SetWarpDestination", map.Value, 0xFFFFFFFF, 10, 10);
            Call("WarpIntoMap");
            Call("LoadObjEventTemplatesFromHeader");
            Call("InitMap");
            VerifyDeclaredManualTemplate(game, context, map.Value, localId, species, level);

            // Object palettes stay unreserved, as ResumeMap leaves them (FreeAllSpritePalettes above). The legacy
            // InitObjectEventPalettes reserved 12 of 16 slots, and Expansion's LoadSpritePalette eviction then recursed
            // on the same despawning encounter until the game's stack overflowed.
            Call("StartWeather");
            Call("ResetObjectEvents");
            Call("ResetInitialPlayerAvatarState");
            uint border = Named("MAP_OFFSET");
            // Native InitPlayerAvatar creates its real player object, sprite and warp-arrow sprite.
            // Male gender is the normal zero-initialized private SaveBlock2 identity.
            Call("InitPlayerAvatar", 10 + border, 10 + border, Named("DIR_SOUTH"), 0);
            Assert.Equal(0u, Call("GetNumberOfActiveOWEs", Named("OWE_ANY")));
            Assert.True(Call("GetObjectEventIdByLocalId", Named("LOCALID_PLAYER")) < Named("OBJECT_EVENTS_COUNT"));
            Call("ScriptContext_Init");
            Call("UnlockPlayerFieldControls");
            Memory.Write32(mainLayout.Access("callback2").AddressIn(main), game.Symbols.Address("CB2_Overworld") | 1u);
            Assert.True(game.IsFieldIdle(context));

            // Select an actual free ordinary tile from the loaded map's real collision/elevation consumers.
            // No map block, collision bit, or template coordinate is fabricated to force success.
            OverworldEncounterPosition? selected = null;
            for (int y = 2; y < 18 && selected is null; y++)
                for (int x = 2; x < 18 && selected is null; x++)
                {
                    uint gx = (uint)x + border, gy = (uint)y + border;
                    if (Call("AreCoordsInsidePlayerMap", gx, gy) == 0 || Call("MapGridGetCollisionAt", gx, gy) != 0) continue;
                    uint elevation = Call("MapGridGetElevationAt", gx, gy);
                    if (elevation == Named("ELEVATION_TRANSITION") || elevation == Named("ELEVATION_MULTI_LEVEL")) continue;
                    if (Call("GetObjectEventIdByPosition", gx, gy, 0) < Named("OBJECT_EVENTS_COUNT")) continue;
                    selected = new(x, y);
                }
            Assert.True(selected.HasValue, "The real Littleroot map contains no free ordinary encounter tile.");
            if (automatic)
            {
                VerifyAutomaticOverworldEncounterConsumers(game, context, work, Allocate);
                return;
            }
            VerifyManualOverworldEncounterLifecycle(game, context, localId, selected.Value, species, level);
            Assert.Equal(0u, game.OverworldEncounters.Count(context, OverworldEncounterKind.Manual));

            string path = Environment.GetEnvironmentVariable("EE_R38_OWE_REPORT") ?? Path.Combine(work, "native-manual-overworld-encounter.json");
            File.WriteAllText(path, JsonSerializer.Serialize(new
            {
                status = "PASS", selector = "overworld-manual-encounter", map = map.Value, localId, species, level,
                position = selected.Value,
                consumers = new[] { "DeclareManual", "WarpIntoMap", "LoadObjEventTemplatesFromHeader", "InitMap",
                    "InitPlayerAvatar", "ADMG_SpawnManualOverworldEncounter", "ADMG_RemoveManualOverworldEncounter" },
                cases = new[] { "declaration-copied-to-live-template", "spawned-real-object", "duplicate-refused", "native-removal", "second-removal-not-present" },
                nativeConsumersReplaced = false, framesRun = 0, installationOrSaveAccess = false,
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            // This fixture is process-isolated, but release its private allocations and avoid dangling save pointers.
            Memory.Write32(save1Pointer, previousSave1);
            Memory.Write32(save2Pointer, previousSave2);
            Memory.Write32(save3Pointer, previousSave3);
            for (int i = 0; i < previousMain.Length; i++) Memory.Write8(main + (uint)i, previousMain[i]);
            foreach (uint address in allocations) NativeMemory.Free(address);
        }
    }
}
