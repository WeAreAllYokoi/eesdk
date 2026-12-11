using ADMG101.Modding;
using ADMG101.Modding.Binding;
using ADMG101.Modding.Persistence;
using ADMG101.Modding.Registry;
using AGBModern;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.World;
using LibRecomp;
using NativeSaveGateway = ADMG101.NativeHost.NativeSave;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    private sealed record RecordedArrival(
        int MapSection,
        string MapSectionName,
        uint Map,
        long Frame,
        uint ScriptContextIsEnabled,
        uint ArePlayerFieldControlsLocked,
        uint MapHeaderOnFrameScript);

    private static object VerifyFirstArrivals(ExpansionGame game, GameAssemblyBinding binding, GuestContext context, string output)
    {
        // GameArrivals stores its per-save bitset in game.SaveData, which requires the private native save store to be
        // installed (SdkTestHost.Context.ContentStore reads NativeSaveStore.Current) before subscribing to FirstArrival.
        // Subscribing installs runtime function hooks (MapEntered, ContinueGame, and FieldBoundary on first entry) rather
        // than content-composition patches, so subscription happens here once the save store is ready.
        var descriptor = game.Layout.Descriptor;
        string savePath = Path.Combine(
            Directory.CreateDirectory(Path.Combine(output, "arrivals-first-arrival-save-" + Guid.NewGuid().ToString("N"))).FullName,
            NativeSaveContainer.FileName);
        var save = NativeSaveGateway.Open(savePath, descriptor.Identity.GameId, descriptor.Identity.RomSha1, descriptor,
            owner => owner != "platform:native-section");
        var registry = new ContentRegistry(descriptor, new GameSymbols(binding), ExpansionContent.Kinds(descriptor),
            _ => throw new InvalidOperationException("This fixture declares no new text."), _ => { });
        registry.InstallForSdk(save.Store);
        Relocations.Freeze();
        save.AttachFeatureState(binding);
        save.InstallHooks(binding);
        NativeSaveStore.Current = save.Store;

        var h = new FrameHarness(game, context);
        var arrivals = new List<RecordedArrival>();
        void OnFirstArrival(FirstArrivalContext e)
        {
            uint scriptEnabled = game.Functions.Call(e.Context, "ScriptContext_IsEnabled").Value & 0xFF;
            uint controlsLocked = game.Functions.Call(e.Context, "ArePlayerFieldControlsLocked").Value & 0xFF;
            uint onFrameScript = game.Functions.Call(e.Context, "MapHeaderCheckScriptTable", 2u).Value;
            arrivals.Add(new RecordedArrival(
                e.MapSection,
                e.MapSectionName,
                e.Map.Value,
                h.Frames,
                scriptEnabled,
                controlsLocked,
                onFrameScript));
        }

        game.Arrivals.FirstArrival += OnFirstArrival;
        try
        {
            h.StartPrivateGame();

            int secRoute101 = game.Arrivals.MapSection("MAPSEC_ROUTE_101");
            int secOldale = game.Arrivals.MapSection("MAPSEC_OLDALE_TOWN");
            int secSlateport = game.Arrivals.MapSection("MAPSEC_SLATEPORT_CITY");
            int secNeverEntered = game.Arrivals.MapSection("MAPSEC_DEWFORD_TOWN");

            uint route101Map = game.Ids.Maps["MAP_ROUTE101"].Value;
            uint oldaleMap = game.Ids.Maps["MAP_OLDALE_TOWN"].Value;
            uint slateportMap = game.Ids.Maps["MAP_SLATEPORT_CITY"].Value;

            Assert.False(game.Arrivals.HasArrived(secRoute101));
            Assert.False(game.Arrivals.HasArrived(secOldale));
            Assert.False(game.Arrivals.HasArrived(secSlateport));
            Assert.False(game.Arrivals.HasArrived(secNeverEntered));

            // (a) Route 101 warp and camera transitions across the north edge into Oldale Town.
            // Route101_OnFrame runs a one-frame HideMapNamePopup script when VAR_ROUTE101_STATE == 0; set state 3
            // (post-Birch-rescue, matching StartPrivateGame hiding Route 101's intro objects) so Route 101 has no on-frame scene.
            h.Call("VarSet", h.Named("VAR_ROUTE101_STATE"), 3);
            // (9, 1) sits on the open north-edge road directly south of Oldale Town's south entrance (8..10, 19)
            // with connection offset 0 (data/maps/Route101/map.json, data/maps/OldaleTown/map.json, OldaleTown/scripts.inc).
            h.Warp("MAP_ROUTE101", 9, 1);
            // h.Warp returns on the frame the field becomes idle; step to the next frame boundary so FirstArrival fires,
            // then run a few extra idle frames to confirm it fires only once.
            h.Until(() => arrivals.Count >= 1, "first arrival on Route 101", 60);
            for (int i = 0; i < 8; i++) h.Frame();

            Assert.Single(arrivals);
            Assert.Equal(secRoute101, arrivals[0].MapSection);
            Assert.Equal("MAPSEC_ROUTE_101", arrivals[0].MapSectionName);
            Assert.Equal(route101Map, arrivals[0].Map);
            Assert.True(game.Arrivals.HasArrived(secRoute101));
            Assert.False(game.Arrivals.HasArrived(secOldale));

            // Walk north across the map edge into Oldale Town (camera transition, not a warp).
            h.Until(() => h.MapId() == oldaleMap, "walking north into Oldale Town", 240, FrameHarness.Up);
            h.Until(() => arrivals.Count >= 2, "first arrival in Oldale Town", 60);
            for (int i = 0; i < 20; i++) h.Frame(); // let the step onto Oldale (9, 19) finish and confirm no duplicate raise

            Assert.Equal(2, arrivals.Count);
            Assert.Equal(secOldale, arrivals[1].MapSection);
            Assert.Equal("MAPSEC_OLDALE_TOWN", arrivals[1].MapSectionName);
            Assert.Equal(oldaleMap, arrivals[1].Map);
            Assert.True(game.Arrivals.HasArrived(secRoute101));
            Assert.True(game.Arrivals.HasArrived(secOldale));
            Assert.False(game.Arrivals.HasArrived(secNeverEntered));

            // Walk back south into Route 101 and north into Oldale Town again: neither should raise FirstArrival again.
            h.Until(() => h.MapId() == route101Map, "walking south back into Route 101", 240, FrameHarness.Down);
            for (int i = 0; i < 20; i++) h.Frame();
            h.Until(() => h.MapId() == oldaleMap, "walking north into Oldale Town again", 240, FrameHarness.Up);
            for (int i = 0; i < 20; i++) h.Frame();
            Assert.Equal(2, arrivals.Count);

            // (b) An on-frame arrival scene that keeps the player on the map: Slateport City's Scott scene outside the
            // Oceanic Museum (data/maps/SlateportCity/scripts.inc, VAR_SLATEPORT_OUTSIDE_MUSEUM_STATE == 1).
            // Petalburg City's ON_FRAME scenes both warp the player indoors (Gym / Wally's House); Slateport's scene uses
            // only movements, MSGBOX_DEFAULT dialogue and a fanfare, leaves the player on MAP_SLATEPORT_CITY, and sets
            // VAR_SLATEPORT_OUTSIDE_MUSEUM_STATE = 2 on completion.
            // Hide the Team Aqua grunts occupying (20..31, 27) and hide Scott initially (as EventScript_ResetAllMapFlags
            // does) so OnTransition places him at (22, 27) and addobject spawns him cleanly.
            h.Call("FlagSet", h.Named("FLAG_HIDE_SLATEPORT_CITY_TEAM_AQUA"));
            h.Call("FlagSet", h.Named("FLAG_HIDE_SLATEPORT_CITY_SCOTT"));
            h.Call("VarSet", h.Named("VAR_SLATEPORT_OUTSIDE_MUSEUM_STATE"), 1);

            // Warp to (30, 27) right outside Oceanic Museum's left door (30, 26) without h.Warp's Until(Idle), because
            // the ON_FRAME scene starts on the first unlocked frame and waits for A presses on its dialogue boxes.
            h.Log("warp to MAP_SLATEPORT_CITY (30, 27) with Scott arrival scene due");
            h.Call("SetWarpDestination", slateportMap, 0xFFFFFFFF, 30, 27);
            h.Call("WarpIntoMap");
            h.Call("ResetInitialPlayerAvatarState");
            Memory.Write32(h.Address("gFieldCallback"), 0);
            h.Call("SetMainCallback2", h.Address("CB2_LoadMap") | 1u);

            h.Until(() => h.OnCallback("CB2_Overworld") && (h.Call("ScriptContext_IsEnabled") & 0xFF) != 0,
                "Slateport Scott arrival scene to start", 1800);
            long sceneStartFrame = h.Frames;
            Assert.Equal(2, arrivals.Count);
            Assert.False(game.Arrivals.HasArrived(secSlateport));

            int sceneScriptFrames = 0;
            h.PlayUntilIdle("Slateport Scott arrival scene", 6000, () =>
            {
                if ((h.Call("ScriptContext_IsEnabled") & 0xFF) != 0)
                {
                    sceneScriptFrames++;
                    Assert.Equal(2, arrivals.Count);
                    Assert.False(game.Arrivals.HasArrived(secSlateport));
                }
            });
            long sceneEndFrame = h.Frames;
            Assert.True(sceneScriptFrames > 0, "Expected Slateport Scott arrival scene to run across multiple frames.");
            Assert.Equal(slateportMap, h.MapId());
            Assert.Equal(2u, h.Call("VarGet", h.Named("VAR_SLATEPORT_OUTSIDE_MUSEUM_STATE")));

            // FirstArrival must be raised only after the scene finishes, on the next idle frame boundary.
            h.Until(() => arrivals.Count >= 3, "first arrival in Slateport City after scene", 60);
            for (int i = 0; i < 8; i++) h.Frame();

            Assert.Equal(3, arrivals.Count);
            Assert.Equal(secSlateport, arrivals[2].MapSection);
            Assert.Equal("MAPSEC_SLATEPORT_CITY", arrivals[2].MapSectionName);
            Assert.Equal(slateportMap, arrivals[2].Map);
            Assert.True(arrivals[2].Frame >= sceneEndFrame,
                $"Slateport FirstArrival fired at frame {arrivals[2].Frame}, before scene ended at frame {sceneEndFrame}.");
            Assert.Equal(0u, arrivals[2].ScriptContextIsEnabled);
            Assert.Equal(0u, arrivals[2].MapHeaderOnFrameScript);
            Assert.True(game.Arrivals.HasArrived(secSlateport));
            Assert.False(game.Arrivals.HasArrived(secNeverEntered));

            // (c) Every raise happened with ScriptContext_IsEnabled == 0 and ArePlayerFieldControlsLocked == 0.
            Assert.All(arrivals, a =>
            {
                Assert.Equal(0u, a.ScriptContextIsEnabled);
                Assert.Equal(0u, a.ArePlayerFieldControlsLocked);
                Assert.Equal(0u, a.MapHeaderOnFrameScript);
            });

            return new
            {
                arrivals,
                scene = new
                {
                    map = "MAP_SLATEPORT_CITY",
                    section = "MAPSEC_SLATEPORT_CITY",
                    varName = "VAR_SLATEPORT_OUTSIDE_MUSEUM_STATE",
                    triggerValue = 1,
                    endValue = h.Call("VarGet", h.Named("VAR_SLATEPORT_OUTSIDE_MUSEUM_STATE")),
                    startFrame = sceneStartFrame,
                    endFrame = sceneEndFrame,
                    scriptFrames = sceneScriptFrames,
                },
                hasArrived = new
                {
                    route101 = game.Arrivals.HasArrived(secRoute101),
                    oldale = game.Arrivals.HasArrived(secOldale),
                    slateport = game.Arrivals.HasArrived(secSlateport),
                    dewfordNeverEntered = game.Arrivals.HasArrived(secNeverEntered),
                },
            };
        }
        finally
        {
            game.Arrivals.FirstArrival -= OnFirstArrival;
            NativeSaveStore.Current = null;
            h.FreeAll();
        }
    }
}
