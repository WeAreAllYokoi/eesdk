using AGBModern;
using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.Recipe38.Tests;

public sealed partial class NativePolicyTests
{
    // npc-followers (FNPC_ENABLE_NPC_FOLLOWERS with the host follower record): FNPC_NPC_FOLLOWER_PARTY_PREVIEW in the partner
    // battle's pre-init (battle_main.c CB2_PreInitIngamePlayerPartnerBattle), the FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE binding at
    // a partner battle's end (battle_setup.c CB2_EndWildBattle), FNPC_FACE_NPC_FOLLOWER_ON_DOOR_EXIT (follower_npc.c
    // Task_FollowerNPCOutOfDoor) and FNPC_NPC_FOLLOWER_SHOW_AFTER_LEAVE_ROUTE after an Escape Rope and a Fly arrival (field_effect.c)
    // npc-followers variants: "on" keeps FNPC_NPC_FOLLOWER_PARTY_PREVIEW, FNPC_FACE_NPC_FOLLOWER_ON_DOOR_EXIT and
    // FNPC_NPC_FOLLOWER_SHOW_AFTER_LEAVE_ROUTE at their compiled TRUE; "off" selects FALSE for all three. Both enable NPC followers
    // and bind the partner-wild-battle and heal flags (set and cleared while the game runs).
    private static void ConfigureNpcFollowers(GameConfig config, string variant)
    {
        config.ConfigureNamed("FNPC_ENABLE_NPC_FOLLOWERS", "TRUE");
        config.Configure("FNPC_FLAG_PARTNER_WILD_BATTLES", 1);
        config.Configure("FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE", 1);
        if (variant == "off")
            foreach (string option in new[] { "FNPC_NPC_FOLLOWER_PARTY_PREVIEW", "FNPC_FACE_NPC_FOLLOWER_ON_DOOR_EXIT", "FNPC_NPC_FOLLOWER_SHOW_AFTER_LEAVE_ROUTE" })
                config.ConfigureNamed(option, "FALSE");
        else if (variant != "on") throw new ArgumentException("npc-followers variant " + variant);
    }

    private static void VerifyNpcFollowers(FieldScene scene, string variant, List<object> cases)
    {
        var game = scene.Game;
        var config = game.Config;
        bool on = variant == "on";
        uint Data(string type) => scene.Call("GetFollowerNPCData", scene.Named("FNPC_DATA_" + type));
        void SetData(string type, uint value) => scene.Call("SetFollowerNPCData", scene.Named("FNPC_DATA_" + type), value);
        var objectEvent = game.Layout.Struct("ObjectEvent");
        uint objects = scene.Address("gObjectEvents");
        uint Follower() => objects + Data("OBJ_ID") * (uint)objectEvent.Size;
        uint Player() => objects + Memory.Read8(scene.Address("gPlayerAvatar") + scene.Offset("PlayerAvatar", "objectEventId")) * (uint)objectEvent.Size;
        uint Facing(uint obj) => scene.Get("ObjectEvent", "facingDirection", obj);
        bool Invisible(uint obj) => scene.Get("ObjectEvent", "invisible", obj) != 0;
        (uint X, uint Y) Coords(uint obj) => (Memory.Read16(obj + scene.Offset("ObjectEvent", "currentCoords")), Memory.Read16(obj + scene.Offset("ObjectEvent", "currentCoords") + 2));
        const uint south = 1, east = 4; // DIR_SOUTH, DIR_EAST (include/constants/global.h)

        scene.Warp("MAP_ROUTE101", 10, 10);
        GiveStrongLead(scene);
        scene.GiveMon("SPECIES_PIKACHU", 30, "MOVE_TACKLE");
        Assert.Equal(1u, scene.Call("ADMG_NPCFollowerStateAvailable"));
        scene.Call("CreateFollowerNPC", 5, 0, 0); // OBJ_EVENT_GFX_NINJA_BOY, no flags, no script
        Assert.Equal(1u, scene.Call("PlayerHasFollowerNPC"));

        // partner-team-preview-and-healing: the showcase party menu before a partner battle, and the heal after one
        int showcases = 0;
        game.Functions.Wrap("ShowPartyMenuToShowcaseMultiBattleParty", (_, next) => showcases++); // counted, not opened
        uint main = scene.Address("gMain"), savedCallbackAt = main + scene.Offset("Main", "savedCallback");
        uint communication = scene.Address("gBattleCommunication");
        int Preview()
        {
            int before = showcases;
            uint saved = Memory.Read32(savedCallbackAt);
            Memory.Write8(communication, 0); // MULTIUSE_STATE
            scene.Call("CB2_PreInitIngamePlayerPartnerBattle");
            uint party = Memory.Read32(scene.Address("gMultiPartnerParty"));
            if (party != 0) { scene.Call("Free", party); Memory.Write32(scene.Address("gMultiPartnerParty"), 0); }
            Memory.Write32(savedCallbackAt, saved);
            Memory.Write8(communication, 0);
            return showcases - before;
        }
        SetData("BATTLE_PARTNER", 1);
        Assert.Equal(1u, scene.Call("FollowerNPCIsBattlePartner"));
        int withPartner = Preview();
        SetData("BATTLE_PARTNER", 0);
        int withoutPartner = Preview(); // without a follower partner the showcase is the normal multi-battle one
        Assert.True(withPartner == (on ? 1 : 0) && withoutPartner == 1, $"showcases: with the partner {withPartner}, without {withoutPartner}");

        // Heal: a wild partner battle (FNPC_FLAG_PARTNER_WILD_BATTLES) ends through CB2_EndWildBattle, which restores the party
        // saved before the battle and heals it when the heal flag is set
        SetData("BATTLE_PARTNER", 1);
        ushort wildSlot = config.SlotOf("FNPC_FLAG_PARTNER_WILD_BATTLES"), healSlot = config.SlotOf("FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE");
        game.Flags.Set(scene.Context, wildSlot);
        Assert.Equal(1u, scene.Call("IsNPCFollowerWildBattle"));
        uint value = scene.Allocate(4, "hp");
        (uint[] Hp, uint[] Max) EndPartnerBattle(bool heal)
        {
            if (heal) game.Flags.Set(scene.Context, healSlot); else game.Flags.Clear(scene.Context, healSlot);
            for (int i = 0; i < 2; i++) { Memory.Write32(value, 1); scene.Call("SetMonData", scene.PartyMon(i), scene.Named("MON_DATA_HP"), value); }
            scene.Call("SavePlayerParty");
            Memory.Write8(scene.Address("gBattleOutcome"), checked((byte)scene.Named("B_OUTCOME_WON")));
            scene.Call("SetMainCallback2", scene.Address("CB2_EndWildBattle") | 1u);
            scene.Until(scene.Idle, "the field after the partner battle", 1200);
            return ([.. Enumerable.Range(0, 2).Select(i => scene.MonData(scene.PartyMon(i), "MON_DATA_HP"))], [.. Enumerable.Range(0, 2).Select(i => scene.MonData(scene.PartyMon(i), "MON_DATA_MAX_HP"))]);
        }
        var healed = EndPartnerBattle(heal: true);
        var notHealed = EndPartnerBattle(heal: false);
        game.Flags.Clear(scene.Context, wildSlot);
        SetData("BATTLE_PARTNER", 0);
        scene.Call("HealPlayerParty");
        Assert.True(healed.Hp.SequenceEqual(healed.Max), $"heal flag set: HP {string.Join(",", healed.Hp)} of {string.Join(",", healed.Max)}");
        Assert.True(notHealed.Hp.All(hp => hp == 1), $"heal flag clear: HP {string.Join(",", notHealed.Hp)}");
        cases.Add(new { feature = "npc-followers/partner-team-preview-and-healing",
            preview = new { option = "FNPC_NPC_FOLLOWER_PARTY_PREVIEW", selected = on, showcaseWithFollowerPartner = withPartner, showcaseWithoutFollowerPartner = withoutPartner },
            heal = new { binding = "FNPC_FLAG_HEAL_AFTER_FOLLOWER_BATTLE", route = "CB2_EndWildBattle with FNPC_FLAG_PARTNER_WILD_BATTLES set", hpWithFlag = healed.Hp, maxHp = healed.Max, hpWithoutFlag = notHealed.Hp },
            limit = "the battle itself is not fought: the party state a partner battle leaves is set up, then the game's own end-of-battle callback runs" });

        // companion-emergence-and-facing: leaving a door with the follower beside the player turns the player toward it
        uint player = Player(), follower = Follower();
        var at = Coords(player);
        uint DoorExit()
        {
            scene.Call("ObjectEventTurn", player, south);
            scene.Call("MoveObjectEventToMapCoords", follower, at.X + 1, at.Y);
            scene.Set("ObjectEvent", "invisible", follower, 0);
            uint task = scene.Call("CreateTask", scene.Address("Task_FollowerNPCOutOfDoor") | 1u, 1);
            uint data = scene.Address("gTasks") + task * (uint)game.Layout.Struct("Task").Size + scene.Offset("Task", "data");
            Memory.Write16(data + 4, (ushort)(at.X + 1)); // tDoorX (data[2])
            Memory.Write16(data + 6, (ushort)at.Y);       // tDoorY (data[3])
            scene.Frame();
            uint facing = Facing(player);
            // The option acts on the task's first step. The rest (the follower walking out of an animated door) needs a real door
            // warp: FreezeObjectEvents in OPEN_DOOR also stops the follower here, so end the task as REALLOW_MOVEMENT would
            scene.Call("DestroyTask", task);
            scene.Call("UnfreezeObjectEvents");
            scene.Call("ObjectEventClearHeldMovement", follower);
            scene.Until(scene.Idle, "idle after the door", 300);
            return facing;
        }
        uint faced = DoorExit();
        Assert.True(faced == (on ? east : south), $"door exit: player facing {faced}");

        // Arriving by Escape Rope or Fly: the follower hides when leaving and reappears beside the player only with the option
        (bool Visible, uint WarpEnd) Arrive(string callback)
        {
            scene.Call("FollowerNPCHideForLeaveMap", Follower());
            scene.Warp("MAP_OLDALE_TOWN", 10, 10, fieldCallback: callback);
            scene.Wait(30);
            return (!Invisible(Follower()), Data("WARP_END"));
        }
        var rope = Arrive("FieldCallback_EscapeRopeWarpIn");
        var fly = Arrive("FieldCallback_FlyIntoMap");
        const uint warpNone = 0, warpReappear = 1; // FNPC_WARP_NONE, FNPC_WARP_REAPPEAR (include/follower_npc.h)
        var expected = on ? (true, warpNone) : (false, warpReappear);
        Assert.True(rope == expected && fly == expected, $"arrivals: rope {rope}, fly {fly}");
        cases.Add(new { feature = "npc-followers/companion-emergence-and-facing", selected = on,
            doorExit = new { option = "FNPC_FACE_NPC_FOLLOWER_ON_DOOR_EXIT", followerEastOfPlayer = true, playerFacing = faced, directions = "1 south, 4 east" },
            leaveRoute = new { option = "FNPC_NPC_FOLLOWER_SHOW_AFTER_LEAVE_ROUTE", escapeRope = new { visible = rope.Visible, warpEnd = rope.WarpEnd }, fly = new { visible = fly.Visible, warpEnd = fly.WarpEnd } } });
        scene.Call("DestroyFollowerNPC");
    }
}
