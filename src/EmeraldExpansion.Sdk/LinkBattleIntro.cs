using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// How a link battle opens (include/admg_battle_intro.h): the game shows both players' characters, and their teams in a team
/// battle. A build without <c>gADMG_BattleIntro</c> opens battles with the game's own VS screen. One instance serves every
/// game in the process, so what a battle needs is kept in its <see cref="Opening"/>.
/// </summary>
internal sealed class LinkBattleIntro
{
    // struct ADMG_BattleIntro as build 46 has it (its API descriptor doesn't describe it): style, hasOpponentLook,
    // teamColors[2], teamNames[2][ADMG_TEAM_NAME_LENGTH + 1], opponentLook
    private const byte None = 0, Cards = 1, Showdown = 2;
    internal const int TeamNameLength = 25, TeamColorCount = 6;
    private const uint HasLook = 1, TeamColors = 2, TeamNames = 4;
    private const uint OpponentLook = TeamNames + (2 * (TeamNameLength + 1));
    internal const int LookSize = 18;
    private const byte End = 0xFF;

    private readonly ExpansionGame _game;
    private readonly uint _intro, _saveBlock2, _lookOffset;

    /// <summary>An opening checked and encoded for the game, before the battle starts.</summary>
    internal sealed record Opening(byte Style, byte[]? Look, byte[][]? Names, byte[]? Colors)
    {
        /// <summary>No opening was asked for.</summary>
        internal static Opening Empty { get; } = new(None, null, null, null);
    }

    internal LinkBattleIntro(ExpansionGame game)
    {
        _game = game;
        if (game.Symbols.TryGetAddress("gADMG_BattleIntro", out uint intro)
            && game.Layout.Struct("CharacterLook")["choices"].Size == LookSize) // the struct itself is padded to 20
        {
            _intro = intro;
            _saveBlock2 = game.Symbols.Address("gSaveBlock2Ptr");
            _lookOffset = (uint)game.Layout.Struct("SaveBlock2")["characterLook"].Offset;
        }
    }

    /// <summary>The player's character, or null in a build without them or before the game has set up its save.</summary>
    internal byte[]? ReadLook()
    {
        if (_intro == 0 || Guest.Memory.Read32(_saveBlock2) is not (not 0 and var save))
        {
            return null;
        }

        var look = new byte[LookSize];
        for (uint i = 0; i < LookSize; i++)
        {
            look[i] = Guest.Memory.Peek<byte>(save + _lookOffset + i);
        }

        return look;
    }

    /// <summary>
    /// Checks an opening and encodes its team names, so nothing it asks for can fail once the battle starts. A name is cut
    /// at 25 characters, and a character the game's text can't write shows as a question mark.
    /// </summary>
    /// <exception cref="ArgumentException">A look of the wrong length, or a color the game hasn't got.</exception>
    internal Opening Prepare(LinkBattleOpening opening)
    {
        if (opening.OpponentLook is { Length: not LookSize } look)
        {
            throw new ArgumentException($"OpponentLook has {look.Length} bytes; a character has {LookSize}.", nameof(opening));
        }

        if (opening.Teams is not { } teams)
        {
            return new(Cards, opening.OpponentLook?.ToArray(), null, null);
        }

        ArgumentNullException.ThrowIfNull(teams.Own, nameof(opening));
        ArgumentNullException.ThrowIfNull(teams.Opponent, nameof(opening));

        return new(Showdown, opening.OpponentLook?.ToArray(), [Encode(teams.Own.Name), Encode(teams.Opponent.Name)],
            [Color(teams.Own.Color), Color(teams.Opponent.Color)]);
    }

    /// <summary>
    /// Tells the game how its next link battle opens. False if it won't show the opening: a build without it, or a player
    /// whose game skips the battle's intro slide, where the screen fades as before.
    /// </summary>
    internal bool Write(GuestContext context, Opening opening)
    {
        if (_intro == 0 || opening.Style == None || SkipsIntro(context))
        {
            return false;
        }

        Guest.Memory.Write8(_intro + HasLook, opening.Look is null ? (byte)0 : (byte)1);
        for (uint i = 0; opening.Look is not null && i < LookSize; i++)
        {
            Guest.Memory.Write8(_intro + OpponentLook + i, opening.Look[i]);
        }

        for (uint side = 0; opening.Names is not null && side < 2; side++)
        {
            Guest.Memory.Write8(_intro + TeamColors + side, opening.Colors![side]);
            uint at = _intro + TeamNames + (side * (TeamNameLength + 1));
            byte[] name = opening.Names[side];
            for (int i = 0; i <= TeamNameLength; i++)
            {
                Guest.Memory.Write8(at + (uint)i, i < name.Length ? name[i] : End);
            }
        }

        Guest.Memory.Write8(_intro, opening.Style);
        return true;
    }

    /// <summary>Lets the Poké Balls finish crossing the map. True once nothing of them is left to wait for.</summary>
    internal bool Finish(GuestContext context, bool shown) => !shown
        || (_game.Functions.Call(context, "ADMG_FinishBattleTransition").Value & 0xFF) != 0;

    /// <summary>Drops an opening whose battle never came, so the next battle doesn't open with it.</summary>
    internal void Clear()
    {
        if (_intro != 0)
        {
            Guest.Memory.Write8(_intro, None);
            Guest.Memory.Write8(_intro + HasLook, 0);
        }
    }

    private bool SkipsIntro(GuestContext context)
    {
        try
        {
            return _game.Config.Current(context, "B_FAST_INTRO_NO_SLIDE") != 0;
        }
        catch (NotSupportedException)
        {
            return false; // a build without the setting always slides
        }
    }

    // One byte a character: the game's banner draws plain text, so script syntax and control codes are written as '?'
    private byte[] Encode(string name)
    {
        ArgumentNullException.ThrowIfNull(name, nameof(LinkBattleTeam.Name));
        var encoding = ScriptEncoding.For(_game.Layout);
        byte unknown = TryEncode(encoding, '?') is [var mark, End] ? mark : End;
        var bytes = new List<byte>(TeamNameLength);
        foreach (var rune in name.EnumerateRunes().Take(TeamNameLength)) // a character, even outside UTF-16's first plane
        {
            byte[] encoded = !rune.IsBmp || (char)rune.Value is '\\' or '{' or '}' or '$' ? [] : TryEncode(encoding, (char)rune.Value);
            bytes.Add(encoded is [var value, End] ? value : unknown);
        }

        return [.. bytes];
    }

    private static byte[] TryEncode(ScriptEncoding encoding, char c)
    {
        try
        {
            return encoding.EncodeText(c.ToString());
        }
        catch (ArgumentException)
        {
            return [];
        }
    }

    private static byte Color(int color) => color is >= 0 and < TeamColorCount
        ? (byte)color
        : throw new ArgumentException($"A team's color is 0 to {TeamColorCount - 1}; {color} isn't one.", nameof(LinkBattleTeam.Color));
}
