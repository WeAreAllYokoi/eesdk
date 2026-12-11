namespace EmeraldExpansion.Sdk;

public sealed partial class ExpansionGame
{
    private ExpansionFlags? _flags;
    private ExpansionVars? _vars;

    /// <summary>
    /// The game's flags: checked reads and writes through its own <c>FlagGet</c>, <c>FlagSet</c> and <c>FlagClear</c>, reads of
    /// saved flags from anywhere, what kind each id is, and reservations of the free saved flags.
    /// </summary>
    public ExpansionFlags Flags => CreateOnce(ref _flags, () =>
    {
        RequireCapability(Capabilities.Flags);
        return new ExpansionFlags(this);
    });

    /// <summary>
    /// The game's vars: checked reads and writes through its own <c>VarGet</c> and <c>VarSet</c>, reads of saved vars from
    /// anywhere, what kind each id is, and reservations of the free saved vars.
    /// </summary>
    public ExpansionVars Vars => CreateOnce(ref _vars, () =>
    {
        RequireCapability(Capabilities.Flags);
        return new ExpansionVars(this);
    });
}
