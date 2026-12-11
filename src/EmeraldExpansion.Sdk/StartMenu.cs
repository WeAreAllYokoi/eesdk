using EmeraldExpansion.Sdk.Scripts;

namespace EmeraldExpansion.Sdk;

/// <summary>An option a mod added to the Start menu (<see cref="GameStartMenu.Add"/>).</summary>
public sealed class StartMenuOption
{
    internal StartMenuOption(ExpansionGame game, string label, byte[] text, Action<GuestContext> chosen) =>
        (Game, Label, Text, Chosen) = (game, label, text, chosen);

    /// <summary>What the menu shows.</summary>
    public string Label { get; }

    /// <summary>Whether the menu shows the option, from the next time it opens. In a process that runs several games, it is the same for all of them.</summary>
    public bool IsVisible { get; set; } = true;

    internal ExpansionGame Game { get; }

    // The label as the game writes text
    internal byte[] Text { get; }

    internal Action<GuestContext> Chosen { get; }
}

/// <summary>
/// The Start menu, as <see cref="ExpansionGame.StartMenu"/>: mods add options to it, above SAVE and in the order the mods loaded.
/// Nine options fit on the screen; with more, the menu scrolls. The menus without SAVE, such as the Safari Zone's, stay the game's
/// own.
/// </summary>
public sealed class GameStartMenu
{
    /// <summary>What added options need from the build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["AddStartMenuWindow", "InitMenuNormal", "Menu_MoveCursor", "RemoveStartMenuWindow", "StartMenuDebugCallback",
            "HandleStartMenuInput", "HideStartMenu", "GetStartMenuWindowId", "FillWindowPixelBuffer", "StringExpandPlaceholders", "AddTextPrinterParameterized",
            "AddScrollIndicatorArrowPairParameterized", "RemoveScrollIndicatorArrowPair"],
        symbols: ["sCurrentStartMenuActions", "sNumStartMenuActions", "sStartMenuCursorPos", "sStartMenuItems", "gMenuCallback",
            "gStringVar4", "gText_MenuSave"],
        fields: ["MenuAction.text", "MenuAction.func.void_u8"]);

    private readonly ExpansionGame _game;

    internal GameStartMenu(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "Start menu options");
        game.RequireCapability(Capabilities.FieldBoundary);
    }

    /// <summary>
    /// Adds an option to the Start menu. When the player chooses it, the menu closes, and <paramref name="chosen"/> runs at the next
    /// moment the field is idle (<see cref="ExpansionGame.RunAtFieldBoundary"/>).
    /// </summary>
    /// <param name="label">What the menu shows, in game text. Keep it to the menu's width, about seven capital letters: the SDK doesn't check it. Placeholders such as <c>{PLAYER}</c> aren't filled in.</param>
    /// <param name="chosen">What the option does.</param>
    /// <exception cref="InvalidOperationException">Mods have finished loading.</exception>
    public StartMenuOption Add(string label, Action<GuestContext> chosen)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(chosen);
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("Add Start menu options while mods load.");
        var option = new StartMenuOption(_game, label, ScriptEncoding.For(_game.Layout).EncodeText(label), chosen);
        StartMenuOptions.Add(option);
        return option;
    }
}

public sealed partial class ExpansionGame
{
    private GameStartMenu? _startMenu;

    /// <summary>The Start menu, which mods add options to (<see cref="GameStartMenu"/>).</summary>
    public GameStartMenu StartMenu => CreateOnce(ref _startMenu, () => new GameStartMenu(this));
}
