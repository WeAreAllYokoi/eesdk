using EmeraldExpansion.Sdk;

namespace EmeraldExpansion.SdkExamples.FailureIsolation;

/// <summary>
/// A test mod that only reserves <see cref="FlagName"/>. Two copies of it (sdk-flag-conflict-a and sdk-flag-conflict-b)
/// reserve the same flag: the one that loads second fails its load with a message naming the first, and the host, which
/// stops the game when a mod fails to load, does not start the game. It is never meant for players.
/// </summary>
public sealed class FlagConflictMod : IMod
{
    /// <summary>The free saved flag both copies reserve.</summary>
    public const string FlagName = "FLAG_UNUSED_0x91E";

    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        uint flag = game.Flags.Reserve(FlagName);
        mod.Log.Info($"Reserved flag={FlagName} id=0x{flag:X3}");
    }
}
