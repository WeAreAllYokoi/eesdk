using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace FollowerPokemonSdk;

/// <summary>
/// Turns on Pokémon Emerald Expansion's own follower Pokémon, using only the Emerald Expansion SDK: the mod carries no
/// build facts of its own.
/// <para>
/// Build 41 leaves <c>OW_FOLLOWERS_ENABLED</c> FALSE by default. Everything else the follower needs is compiled in (the
/// follow-player movement type, Poké Ball enter/exit, follower graphics and palettes, talking to the follower, surf/warp/stair
/// handling), because it is reached only once a follower object exists. The one function that creates it,
/// <c>UpdateFollowingPokemon</c> (src/event_object_movement.c), opens with
/// <c>if (... || OW_FOLLOWERS_ENABLED == FALSE || ...) { RemoveFollowingPokemon(); return; }</c>. This mod replaces it with
/// build 41's body without that check, calling the game's own functions for every step and reading the other options the game
/// reads (<c>OW_POKEMON_OBJECT_EVENTS</c>, <c>B_FLAG_FOLLOWERS_DISABLED</c>). Every caller goes through
/// its patch slot. (<c>game.Followers.Enable</c> does the same job through the game's own option; this example shows a
/// replacement.)
/// </para>
/// <para>
/// The SDK checks the build when the mod attaches. Functions are replaced and called by name, symbols are resolved in the loaded
/// game, struct members are read through the SDK's views and written at the offsets of the running build's layout, and constants
/// come from that layout and its name tables.
/// </para>
/// </summary>
public sealed class FollowerPokemonSdkMod : IMod
{
    // The game functions the body calls
    private static readonly string[] Called =
    [
        "GetFollowerObject", "GetFollowerInfo", "SpeciesToGraphicsInfo", "FlagGet", "PlayerHasFollowerNPC", "RemoveFollowingPokemon",
        "GetGraphicsIdForMon", "SpawnSpecialObjectEventParameterized", "MoveObjectEventToMapCoords", "FollowerSetGraphics",
    ];

    private ExpansionGame? _game;
    private ExpansionGame Game => _game ?? throw new InvalidOperationException("The mod has not loaded yet.");

    // Symbols, members and constants of the running build, resolved once at load
    private uint _objectEvents;
    private uint _sprites;
    private FieldAccess? _invisible;
    private FieldAccess Invisible => _invisible ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private FieldAccess? _spriteData;
    private FieldAccess SpriteData => _spriteData ?? throw new InvalidOperationException("The mod has not loaded yet.");
    private int _invisibleShift;
    private uint _objectEventsCount;
    private uint _followerLocalId;
    private uint _movementTypeFollowPlayer;
    private uint _flagTempHideFollower;
    private int _mapTypeIndoor;
    private uint _oamSize32x32;
    private int _mapOffset;
    private uint _monShiny;
    private uint _monFemale;
    private uint _monSpeciesMask;

    // The options build 41's body reads at run time: OW_POKEMON_OBJECT_EVENTS through ADMG_GetConfig, and the flag
    // B_FLAG_FOLLOWERS_DISABLED is bound to through ADMG_GetFeatureBinding (0 when unbound)
    private const string PokemonObjectEvents = "OW_POKEMON_OBJECT_EVENTS";
    private const string FollowersDisabled = "B_FLAG_FOLLOWERS_DISABLED";

    // Checks this mod's "requires" block (functions with their prototypes, members, constants, capabilities) against the
    // running build; a build that lacks one refuses the mod, naming it. No ROM check: any build that has them works.
    public void Load(Mod mod) => Bind(ExpansionSdk.Attach(mod));

    // Everything Load does once the game is attached
    private void Bind(ExpansionGame game)
    {
        _game = game;
        Game.Functions.Require([.. Called, "UpdateFollowingPokemon"]);
        _ = Game.Config.Describe(PokemonObjectEvents);   // both options exist in this build, or the mod is refused here
        _ = Game.Config.Describe(FollowersDisabled);

        var layout = Game.Layout;
        _objectEvents = Game.Symbols.Address("gObjectEvents");
        _sprites = Game.Symbols.Address("gSprites");
        _invisible = layout.Access("ObjectEvent", "invisible");
        _spriteData = layout.Access("Sprite", "data");
        if (Invisible.Field is not { IsBitField: true, BitCount: 1 } invisibleBit)
        {
            throw new InvalidDataException($"ObjectEvent.invisible is not a one-bit field in {layout.Identity.GameId}.");
        }

        _invisibleShift = invisibleBit.BitShift;

        _objectEventsCount = (uint)layout.Constant("OBJECT_EVENTS_COUNT");
        _followerLocalId = (uint)Game.Ids.ObjectEventIds["OBJ_EVENT_ID_FOLLOWER"];
        _movementTypeFollowPlayer = (uint)Game.Ids.MovementTypes["MOVEMENT_TYPE_FOLLOW_PLAYER"];
        _flagTempHideFollower = (uint)Game.Ids.Flags["FLAG_TEMP_HIDE_FOLLOWER"];
        _mapTypeIndoor = Game.Ids.MapTypes["MAP_TYPE_INDOOR"];
        _oamSize32x32 = (uint)layout.Constant("ST_OAM_SIZE_2");
        _mapOffset = (int)layout.Constant("MAP_OFFSET");
        _monShiny = (uint)layout.Constant("OBJ_EVENT_MON_SHINY");
        _monFemale = (uint)layout.Constant("OBJ_EVENT_MON_FEMALE");
        _monSpeciesMask = (uint)layout.Constant("OBJ_EVENT_MON_SPECIES_MASK");

        Game.Functions.Replace("UpdateFollowingPokemon", UpdateFollowingPokemon);
    }

    // void UpdateFollowingPokemon(void), build 41's body without its OW_FOLLOWERS_ENABLED check. The other checks stay, in the
    // game's order: OW_POKEMON_OBJECT_EVENTS, FlagGet of the flag B_FLAG_FOLLOWERS_DISABLED is bound to (FlagGet(0) when unbound,
    // as the game calls it), then the lead Pokémon, its graphics, FLAG_TEMP_HIDE_FOLLOWER and PlayerHasFollowerNPC.
    // Functions.Call leaves every register as it was, so the replacement returns with the registers it was called with.
    private void UpdateFollowingPokemon(GuestContext ctx)
    {
        var functions = Game.Functions;
        uint objEvent = functions.Call(ctx, "GetFollowerObject").AsUInt32();
        if (Game.Config.Current(ctx, PokemonObjectEvents) == 0
         || functions.Call(ctx, "FlagGet", Game.Config.Current(ctx, FollowersDisabled)).AsByte() != 0)
        {
            functions.Call(ctx, "RemoveFollowingPokemon");
            return;
        }

        // GetFollowerInfo(&species, &shiny, &female): enum Species and both bool32s are words
        uint info = ctx.Reserve(12);
        bool hasMon = functions.Call(ctx, "GetFollowerInfo", info, info + 4, info + 8).AsByte() != 0;
        uint species = ctx.Read32(info);
        uint shiny = ctx.Read32(info + 4);
        uint female = ctx.Read32(info + 8);

        uint graphicsInfo = hasMon ? functions.Call(ctx, "SpeciesToGraphicsInfo", species, shiny, female).AsUInt32() : 0;
        if (!hasMon
         || graphicsInfo == 0
         || (Game.MapHeader.MapType == _mapTypeIndoor
             && new OamDataView(new ObjectEventGraphicsInfoView(graphicsInfo).Oam).Size > _oamSize32x32)
         || functions.Call(ctx, "FlagGet", _flagTempHideFollower).AsByte() != 0
         || (byte)functions.Call(ctx, "PlayerHasFollowerNPC").AsUInt32() != 0)
        {
            functions.Call(ctx, "RemoveFollowingPokemon");
            return;
        }

        var playerObject = PlayerObject();
        if (objEvent == 0)
        {
            // Spawn follower, with the template upstream builds: player's saved position, player's elevation
            // when the player object is active (3 otherwise), MOVEMENT_TYPE_FOLLOW_PLAYER, local ID OBJ_EVENT_ID_FOLLOWER.
            // SpawnSpecialObjectEventParameterized builds that same zeroed template; it takes map coordinates.
            var pos = new SaveBlock1View(Game.SaveBlocks.SaveBlock1).Pos;
            int x = pos.X;
            int y = pos.Y;
            uint elevation = playerObject.Active != 0 ? playerObject.CurrentElevation : 3u;
            uint graphicsId = functions.Call(ctx, "GetGraphicsIdForMon", species, shiny, female).AsUInt16();
            // The x and y parameters are s16: pass them as the C call does, converted to s16 and sign-extended
            uint objId = functions.Call(ctx, "SpawnSpecialObjectEventParameterized",
                graphicsId, _movementTypeFollowPlayer, _followerLocalId,
                (uint)(short)(x + _mapOffset), (uint)(short)(y + _mapOffset), elevation).AsByte();
            if (objId >= _objectEventsCount)
            {
                return;
            }

            objEvent = ObjectEventView.ElementAt(_objectEvents, (int)objId).Address;
            SetInvisible(ctx, objEvent);
        }

        // Follower appearance changed; move to player and set invisible
        var follower = new ObjectEventView(objEvent);
        uint currentGraphicsId = follower.GraphicsId;
        if (species != (currentGraphicsId & _monSpeciesMask)
         || shiny != (currentGraphicsId & _monShiny)
         || female != (currentGraphicsId & _monFemale))
        {
            // s16 coordinates, sign-extended as the C call passes them
            functions.Call(ctx, "MoveObjectEventToMapCoords", objEvent,
                (uint)playerObject.CurrentCoords.X,
                (uint)playerObject.CurrentCoords.Y);
            // FollowerSetGraphics is static in event_object_movement.c; the build has exactly one by that name, which the SDK
            // resolves (a name several files define would be refused as ambiguous)
            functions.Call(ctx, "FollowerSetGraphics", objEvent, species, shiny, female);
            SetInvisible(ctx, objEvent);
        }

        // sprite->data[6] = 0; // set animation data
        uint sprite = SpriteView.ElementAt(_sprites, follower.SpriteId).Address;
        ctx.Write16(SpriteData.ElementAddress(sprite, 6), 0);
    }

    // &gObjectEvents[gPlayerAvatar.objectEventId], active or not, as upstream takes it
    private ObjectEventView PlayerObject() =>
        ObjectEventView.ElementAt(_objectEvents, Game.ObjectEvents.PlayerAvatar.ObjectEventId);

    // objEvent->invisible = TRUE: the one byte that holds the bit, read and written the way the game does
    private void SetInvisible(GuestContext ctx, uint objEvent)
    {
        int shift = _invisibleShift;
        uint address = Invisible.AddressIn(objEvent) + (uint)(shift / 8);
        ctx.Write8(address, (byte)(ctx.Read8(address) | (1 << (shift % 8))));
    }
}
