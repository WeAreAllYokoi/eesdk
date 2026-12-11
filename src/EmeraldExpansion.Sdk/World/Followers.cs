using EmeraldExpansion.Sdk.Data;
using EmeraldExpansion.Sdk.Layout;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// Emerald Expansion's own following Pokémon, as <see cref="ExpansionGame.Followers"/>. Build 41 reads <c>OW_FOLLOWERS_ENABLED</c>
/// at run time, so <see cref="GamePokemonFollowers.Enable"/> selects it and the game's own <c>UpdateFollowingPokemon</c>
/// (src/event_object_movement.c) runs. On a build where it is no run-time option, <see cref="Enable"/> replaces
/// <c>UpdateFollowingPokemon</c> with build 41's body instead, calling the game's own functions for every step, as the
/// follower-pokemon-sdk example does; all of its callers (map load, return to field, field poison, the <c>updatefollowingmon</c>
/// special) go through its patch slot. Everything else a follower needs (the follow-player movement, Poké Ball enter and exit
/// animations, graphics and palettes, talking to it, surf, stair, door and warp handling) runs once a follower object exists.
/// </summary>
public sealed class GamePokemonFollowers
{
    /// <summary>What <see cref="Enable"/> needs of the build: the functions the body calls, with their prototypes, and the members and constants it reads.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions:
        [
            "UpdateFollowingPokemon()->void", "GetFollowerObject()->ptr", "GetFollowerInfo(ptr,ptr,ptr)->u8", "SpeciesToGraphicsInfo(u32,u32,u32)->ptr",
            "FlagGet(u32)->u8", "PlayerHasFollowerNPC()->u32", "RemoveFollowingPokemon()->void", "GetGraphicsIdForMon(u32,u32,u32)->u16",
            "SpawnSpecialObjectEventParameterized(u16,u8,u8,s16,s16,u8)->u8", "MoveObjectEventToMapCoords(ptr,s16,s16)->void",
            "FollowerSetGraphics(ptr,u32,u32,u32)->void",
        ],
        symbols: ["gObjectEvents", "gSprites"],
        fields:
        [
            "ObjectEvent.invisible:u8", "ObjectEvent.active:u8", "ObjectEvent.currentElevation:u8", "ObjectEvent.graphicsId:u16", "ObjectEvent.spriteId:u8",
            "ObjectEvent.currentCoords:struct:Coords16", "Coords16.x:s16", "Coords16.y:s16", "SaveBlock1.pos:struct:Coords16", "PlayerAvatar.objectEventId:u8",
            "MapHeader.mapType:u8", "ObjectEventGraphicsInfo.oam:ptr", "OamData.size:u8", "Sprite.data:s16[]",
        ],
        constants:
        [
            "OBJECT_EVENTS_COUNT", "OBJ_EVENT_ID_FOLLOWER", "MOVEMENT_TYPE_FOLLOW_PLAYER", "FLAG_TEMP_HIDE_FOLLOWER", "MAP_TYPE_INDOOR", "ST_OAM_SIZE_2",
            "MAP_OFFSET", "OBJ_EVENT_MON_SHINY", "OBJ_EVENT_MON_FEMALE", "OBJ_EVENT_MON_SPECIES_MASK",
        ]);

    private const string NotEnabled = "Following Pokémon are not enabled.";

    private readonly ExpansionGame _game;
    private bool _enabled;

    // Symbols, members and constants of the running build, resolved when enabled
    private uint _objectEvents;
    private uint _sprites;
    private FieldAccess _invisible = FieldAccess.Unavailable(NotEnabled);
    private FieldAccess _spriteData = FieldAccess.Unavailable(NotEnabled);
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

    internal GamePokemonFollowers(ExpansionGame game) => _game = game;

    /// <summary>The following Pokémon's object while there is one (<see cref="ObjectEventTable.Follower"/>).</summary>
    public ObjectEvent? Current => _game.ObjectEvents.Follower;

    /// <summary>
    /// Turns the game's followers on. A build that can select <c>OW_FOLLOWERS_ENABLED</c> at run time (build 41) selects it
    /// <c>TRUE</c>, so the game's own body runs. Otherwise <c>UpdateFollowingPokemon</c> is replaced with build 41's body,
    /// which also reads the options <c>OW_POKEMON_OBJECT_EVENTS</c> and <c>B_FLAG_FOLLOWERS_DISABLED</c>; only one mod can
    /// replace it (a second is a conflict the mod runtime reports, naming both). Enabling twice from one mod does nothing more.
    /// </summary>
    /// <exception cref="InvalidOperationException">The build lacks something the body needs (the message names it).</exception>
    public void Enable()
    {
        if (_enabled)
        {
            return;
        }

        if (_game.Config.Options.Contains("OW_FOLLOWERS_ENABLED") && _game.Config.IsSelectable("OW_FOLLOWERS_ENABLED"))
        {
            _game.Config.ConfigureNamed("OW_FOLLOWERS_ENABLED", "TRUE");
            _enabled = true;
            return;
        }

        _game.Validator.Require(Requirements, "enable following Pokémon");
        _game.Validator.Require(_game.Config.RequirementsFor(PokemonObjectEvents), "enable following Pokémon");
        _game.Validator.Require(_game.Config.RequirementsFor(FollowersDisabled), "enable following Pokémon");
        var layout = _game.Layout;
        _objectEvents = _game.Symbols.Address("gObjectEvents");
        _sprites = _game.Symbols.Address("gSprites");
        _invisible = layout.Access("ObjectEvent", "invisible");
        _spriteData = layout.Access("Sprite", "data");
        if (_invisible.Field is not { IsBitField: true, BitCount: 1 } invisibleBit)
        {
            throw new InvalidDataException($"ObjectEvent.invisible is not a one-bit field in {layout.Identity.GameId}.");
        }

        _invisibleShift = invisibleBit.BitShift;

        _objectEventsCount = (uint)layout.Constant("OBJECT_EVENTS_COUNT");
        _followerLocalId = (uint)_game.Ids.ObjectEventIds["OBJ_EVENT_ID_FOLLOWER"];
        _movementTypeFollowPlayer = (uint)_game.Ids.MovementTypes["MOVEMENT_TYPE_FOLLOW_PLAYER"];
        _flagTempHideFollower = (uint)_game.Ids.Flags["FLAG_TEMP_HIDE_FOLLOWER"];
        _mapTypeIndoor = _game.Ids.MapTypes["MAP_TYPE_INDOOR"];
        _oamSize32x32 = (uint)layout.Constant("ST_OAM_SIZE_2");
        _mapOffset = (int)layout.Constant("MAP_OFFSET");
        _monShiny = (uint)layout.Constant("OBJ_EVENT_MON_SHINY");
        _monFemale = (uint)layout.Constant("OBJ_EVENT_MON_FEMALE");
        _monSpeciesMask = (uint)layout.Constant("OBJ_EVENT_MON_SPECIES_MASK");

        _game.Functions.Replace("UpdateFollowingPokemon", UpdateFollowingPokemon);
        _enabled = true;
    }

    /// <summary>Removes the following Pokémon now (<c>RemoveFollowingPokemon</c>); an enabled follower comes back at the next map load.</summary>
    public void Remove(GuestContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        _game.Functions.Call(ctx, "RemoveFollowingPokemon");
    }

    // The options build 41's body reads at run time: OW_POKEMON_OBJECT_EVENTS through ADMG_GetConfig, and the flag
    // B_FLAG_FOLLOWERS_DISABLED is bound to through ADMG_GetFeatureBinding (0 when unbound)
    private const string PokemonObjectEvents = "OW_POKEMON_OBJECT_EVENTS";
    private const string FollowersDisabled = "B_FLAG_FOLLOWERS_DISABLED";

    // void UpdateFollowingPokemon(void), build 41's body without its OW_FOLLOWERS_ENABLED check, which is what this replacement
    // turns on. The other checks stay, in the game's order: OW_POKEMON_OBJECT_EVENTS, FlagGet of the flag B_FLAG_FOLLOWERS_DISABLED
    // is bound to (FlagGet(0) when unbound, as the game calls it), then the lead Pokémon, its graphics, FLAG_TEMP_HIDE_FOLLOWER and
    // PlayerHasFollowerNPC. Functions.Call leaves every register as it was, so the replacement returns with the registers it was
    // called with.
    private void UpdateFollowingPokemon(GuestContext ctx)
    {
        var functions = _game.Functions;
        uint objEvent = functions.Call(ctx, "GetFollowerObject").AsUInt32();
        if (_game.Config.Current(ctx, PokemonObjectEvents) == 0
         || functions.Call(ctx, "FlagGet", _game.Config.Current(ctx, FollowersDisabled)).AsByte() != 0)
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
         || (_game.MapHeader.MapType == _mapTypeIndoor
             && new OamDataView(new ObjectEventGraphicsInfoView(graphicsInfo).Oam).Size > _oamSize32x32)
         || functions.Call(ctx, "FlagGet", _flagTempHideFollower).AsByte() != 0
         || (byte)functions.Call(ctx, "PlayerHasFollowerNPC").AsUInt32() != 0)
        {
            functions.Call(ctx, "RemoveFollowingPokemon");
            return;
        }

        var playerObject = ObjectEventView.ElementAt(_objectEvents, _game.ObjectEvents.PlayerAvatar.ObjectEventId);
        if (objEvent == 0)
        {
            // Spawn the follower with the template upstream builds: the player's saved position, the player's elevation when the
            // player object is active (3 otherwise), MOVEMENT_TYPE_FOLLOW_PLAYER, local ID OBJ_EVENT_ID_FOLLOWER
            var pos = new SaveBlock1View(_game.SaveBlocks.SaveBlock1).Pos;
            uint elevation = playerObject.Active != 0 ? playerObject.CurrentElevation : 3u;
            uint graphicsId = functions.Call(ctx, "GetGraphicsIdForMon", species, shiny, female).AsUInt16();
            // The x and y parameters are s16: passed as the C call does, converted to s16 and sign-extended
            uint objId = functions.Call(ctx, "SpawnSpecialObjectEventParameterized",
                graphicsId, _movementTypeFollowPlayer, _followerLocalId,
                (uint)(short)(pos.X + _mapOffset), (uint)(short)(pos.Y + _mapOffset), elevation).AsByte();
            if (objId >= _objectEventsCount)
            {
                return;
            }

            objEvent = ObjectEventView.ElementAt(_objectEvents, (int)objId).Address;
            SetInvisible(ctx, objEvent);
        }

        // The follower's appearance changed: move it to the player and hide it until it steps out
        var follower = new ObjectEventView(objEvent);
        uint currentGraphicsId = follower.GraphicsId;
        if (species != (currentGraphicsId & _monSpeciesMask)
         || shiny != (currentGraphicsId & _monShiny)
         || female != (currentGraphicsId & _monFemale))
        {
            functions.Call(ctx, "MoveObjectEventToMapCoords", objEvent, (uint)playerObject.CurrentCoords.X, (uint)playerObject.CurrentCoords.Y);
            functions.Call(ctx, "FollowerSetGraphics", objEvent, species, shiny, female);
            SetInvisible(ctx, objEvent);
        }

        // sprite->data[6] = 0; // set animation data
        uint sprite = SpriteView.ElementAt(_sprites, follower.SpriteId).Address;
        ctx.Write16(_spriteData.ElementAddress(sprite, 6), 0);
    }

    // objEvent->invisible = TRUE: the one byte that holds the bit, read and written the way the game does
    private void SetInvisible(GuestContext ctx, uint objEvent)
    {
        int shift = _invisibleShift;
        uint address = _invisible.AddressIn(objEvent) + (uint)(shift / 8);
        ctx.Write8(address, (byte)(ctx.Read8(address) | (1 << (shift % 8))));
    }
}
