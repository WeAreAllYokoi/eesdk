
namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    /// <summary>
    /// Your mod's own data in the game's native save (a registry-capable build): named byte blocks that commit with the
    /// game's next save, in the same file and the same step, so they always describe the moment the game state beside
    /// them does. A change no save follows is dropped when the game loads its save, like the game's own progress.
    /// </summary>
    /// <example>
    /// <code>
    /// var data = game.SaveData;
    /// int visits = data.Get("visits") is { } bytes ? BitConverter.ToInt32(bytes) : 0;
    /// data.Set("visits", BitConverter.GetBytes(visits + 1));
    /// </code>
    /// </example>
    /// <exception cref="NotSupportedException">The game saves to cartridge flash, not to a native save.</exception>
    public IModSaveData SaveData => SdkHost.Context.ContentStore?.ForMod(Mod.Manifest.Id)
        ?? throw new NotSupportedException($"{Surface.Description} has no native save; mod save data needs a registry-capable build.");
}
