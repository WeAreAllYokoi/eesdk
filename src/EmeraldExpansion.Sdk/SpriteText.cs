using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Text drawn into a sprite's tiles by the game's own sprite text printer (<c>AddSpriteTextPrinterParameterized</c>, the routine
/// battle and menu sprites print with), as <see cref="ExpansionGame.SpriteText"/>. The text is written in the game's charmap,
/// with the same control codes as scripts (<see cref="ScriptEncoding.EncodeText"/>). New on-screen text that is not part of a
/// game sprite belongs in a host UI layer instead.
/// </summary>
public sealed class GameSpriteText
{
    /// <summary>The native printer this facade calls.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["AddSpriteTextPrinterParameterized(u8,u8,ptr,u8,u8,u8,ptr)->u16"]);

    private readonly ExpansionGame _game;

    internal GameSpriteText(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "sprite text");
    }

    /// <summary>
    /// Prints <paramref name="text"/> into sprite <paramref name="spriteId"/>'s tiles at (<paramref name="x"/>, <paramref name="y"/>)
    /// with font <paramref name="fontId"/> and that font's colours and spacing, at once (speed 0: the printer finishes before it
    /// returns, so the text needs no lifetime beyond the call). Returns what the game's printer returns (true when it printed).
    /// </summary>
    public bool Print(GuestContext context, uint spriteId, uint fontId, string text, uint x = 0, uint y = 0)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (spriteId > byte.MaxValue || fontId > byte.MaxValue || x > byte.MaxValue || y > byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(spriteId), "Sprite, font and coordinates are bytes in the game's printer.");
        byte[] encoded = ScriptEncoding.For(_game.Layout).EncodeText(text);
        uint address = Guest.Machine.NativeMemory.Allocate(encoded.Length, "sprite-text");
        try
        {
            for (int i = 0; i < encoded.Length; i++) Guest.Memory.Write8(address + (uint)i, encoded[i]);
            return _game.Functions.Call(context, "AddSpriteTextPrinterParameterized", spriteId, fontId, address, x, y, 0, 0).Value != 0;
        }
        finally { Guest.Machine.NativeMemory.Free(address); }
    }
}

public sealed partial class ExpansionGame
{
    private GameSpriteText? _spriteText;

    /// <summary>Text printed into game sprites (<see cref="GameSpriteText"/>).</summary>
    public GameSpriteText SpriteText => CreateOnce(ref _spriteText, () => new GameSpriteText(this));
}
