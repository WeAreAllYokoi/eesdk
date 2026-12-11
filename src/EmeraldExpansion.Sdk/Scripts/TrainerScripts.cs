using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>Which of the game's builders made a trainer battle's steps (<c>enum ADMG_TrainerScriptKind</c>).</summary>
public enum TrainerScriptKind
{
    /// <summary>A <c>trainerbattle</c> run from a script (the player talked to the trainer, or a script started it).</summary>
    Talk,

    /// <summary>A trainer that saw the player and walks up.</summary>
    Approach,

    /// <summary>A Battle Pyramid or Trainer Hill trainer talked to.</summary>
    Facility,

    /// <summary>A Battle Pyramid or Trainer Hill trainer that saw the player.</summary>
    FacilityApproach,
}

/// <summary>One step of a trainer battle: a game snippet, or a script of a mod (by key).</summary>
public sealed record TrainerScriptStep(uint Address, TrainerSnippet? Snippet, ContentKey? Script)
{
    /// <inheritdoc/>
    public override string ToString() => Snippet?.ToString() ?? Script?.ToString() ?? $"0x{Address:X8}";
}

/// <summary>
/// The steps one trainer battle is about to run, in order, given to a composer (<see cref="GameTrainerScripts.Compose"/>) between
/// the game's builder and the script context. Valid only during the composer. A step a mod inserts is one of its scripts (or
/// another mod's) that ends with <c>return</c>, like the game's snippets; it runs where it is placed.
/// </summary>
public sealed class TrainerScriptComposition
{
    private readonly List<TrainerScriptStep> _steps;
    private readonly Func<string, TrainerScriptStep> _script;

    internal TrainerScriptComposition(TrainerScriptKind kind, int contextDepth, List<TrainerScriptStep> steps, Func<string, TrainerScriptStep> script, GuestContext guest)
    {
        Kind = kind;
        ContextDepth = contextDepth;
        _steps = steps;
        _script = script;
        Guest = guest;
    }

    /// <summary>Which builder made the steps.</summary>
    public TrainerScriptKind Kind { get; }

    /// <summary>The game thread's context, to read game state (the battle's <c>gTrainerBattleParameter</c> is set).</summary>
    public GuestContext Guest { get; }

    /// <summary>The script stack entries the context's own <c>call</c> frames use.</summary>
    public int ContextDepth { get; }

    /// <summary>The steps, first to run first.</summary>
    public IReadOnlyList<TrainerScriptStep> Steps => _steps;

    /// <summary>How many more steps fit: a script context holds 19 entries (<c>ADMG_TRAINER_SCRIPT_CAPACITY</c>) with its call frames.</summary>
    public int Capacity => GameTrainerScripts.ContextCapacity - ContextDepth - _steps.Count;

    /// <summary>Why it was refused, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Whether the battle has <paramref name="snippet"/> as a step.</summary>
    public bool Has(TrainerSnippet snippet) => _steps.Any(s => s.Snippet == snippet);

    /// <summary>Puts a script (key) before the first <paramref name="anchor"/> step.</summary>
    /// <exception cref="InvalidOperationException">The battle has no such step, or no room is left.</exception>
    public void InsertBefore(TrainerSnippet anchor, string script) => Insert(IndexOf(anchor), script);

    /// <summary>Puts a script (key) after the first <paramref name="anchor"/> step.</summary>
    /// <exception cref="InvalidOperationException">The battle has no such step, the anchor ends the script, or no room is left.</exception>
    public void InsertAfter(TrainerSnippet anchor, string script)
    {
        if (anchor is TrainerSnippet.EndTrainerBattle or TrainerSnippet.NotEnoughMonsForDoubleBattle or TrainerSnippet.Refused)
            throw new InvalidOperationException($"{anchor} ends the script, so nothing after it runs.");
        Insert(IndexOf(anchor) + 1, script);
    }

    /// <summary>Removes the first <paramref name="snippet"/> step; false when there is none.</summary>
    /// <exception cref="InvalidOperationException">It is the battle itself or the step that ends the script.</exception>
    public bool Remove(TrainerSnippet snippet)
    {
        if (snippet is TrainerSnippet.EndTrainerBattle or TrainerSnippet.Refused)
            throw new InvalidOperationException($"{snippet} ends the script; without it the field stays locked.");
        int index = _steps.FindIndex(s => s.Snippet == snippet);
        if (index < 0) return false;
        _steps.RemoveAt(index);
        return true;
    }

    /// <summary>
    /// Replaces the first <paramref name="snippet"/> step with a script (key): for instance the battle step with a script that starts
    /// another battle. The script must end with <c>return</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The battle has no such step, or it is the step that ends the script.</exception>
    public void Replace(TrainerSnippet snippet, string script)
    {
        if (snippet is TrainerSnippet.EndTrainerBattle or TrainerSnippet.Refused)
            throw new InvalidOperationException($"{snippet} ends the script; replace the steps before it.");
        _steps[IndexOf(snippet)] = _script(script);
    }

    /// <summary>Refuses the battle: nothing starts, the script releases the field and ends.</summary>
    public void Refuse(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Refusal = reason;
    }

    private int IndexOf(TrainerSnippet snippet)
    {
        int index = _steps.FindIndex(s => s.Snippet == snippet);
        return index >= 0 ? index : throw new InvalidOperationException($"This {Kind} battle has no {snippet} step (steps: {string.Join(", ", _steps)}).");
    }

    private void Insert(int index, string script)
    {
        if (Capacity <= 0)
            throw new InvalidOperationException($"No room for {script}: a script context holds {GameTrainerScripts.ContextCapacity} entries, {ContextDepth} used by its calls and {_steps.Count} by steps.");
        _steps.Insert(index, _script(script));
    }
}

/// <summary>
/// Changes which steps trainer battles run (upstream's dynamic trainer scripting, docs/tutorials/how_to_dynamic_trainer_script.md,
/// whose customisation point is the C builders in battle_setup.c). Each composer runs once per trainer battle, on the game thread,
/// after the game built the steps and before they move onto the script context (<c>ADMG_ComposeTrainerBattleScript</c>); composers
/// run up the player's list, so the composer of the mod highest in the list runs last and sees the others' changes. A composer that throws, or refuses, or a list that does not fit the
/// context, refuses the battle natively: the script releases the field and ends. Write the battles themselves with
/// <see cref="ScriptBuilder.TrainerBattle"/>.
/// </summary>
/// <example>
/// <code>
/// game.Scripts.Define("heal", s =&gt; s.MsgBox("Let me heal you first.").CallGameScript("Common_EventScript_OutOfCenterPartyHeal").Return());
/// game.TrainerScripts.Compose(c =&gt;
/// {
///     if (c.Kind == TrainerScriptKind.Talk &amp;&amp; c.Has(TrainerSnippet.DoTrainerBattle)) c.InsertBefore(TrainerSnippet.DoTrainerBattle, "heal");
/// });
/// </code>
/// </example>
public sealed class GameTrainerScripts
{
    internal const int ContextCapacity = 19; // ADMG_TRAINER_SCRIPT_CAPACITY: SCRIPT_STACK_SIZE - 1 (ScriptPush)

    /// <summary>What the API needs from the build.</summary>
    public static Requirements Requirements { get; } = Requirements.Create(
        functions: ["ADMG_ComposeTrainerBattleScript(u32,ptr,u32)->u32"],
        fields: ["ScriptStack.stackDepth:u8", "ScriptStack.stack"],
        constants: ["ADMG_TRAINER_SCRIPT_CAPACITY", "ADMG_TRAINER_SCRIPT_TALK", "ADMG_TRAINER_SCRIPT_APPROACH", "ADMG_TRAINER_SCRIPT_FACILITY",
            "ADMG_TRAINER_SCRIPT_FACILITY_APPROACH"]);

    private readonly ExpansionGame _game;
    private readonly StructLayout _stack;
    private readonly Dictionary<uint, TrainerSnippet> _snippets = [];

    internal GameTrainerScripts(ExpansionGame game)
    {
        _game = game;
        game.Validator.Require(Requirements, "trainer battle composition");
        if (game.Layout.Descriptor.Constant("ADMG_TRAINER_SCRIPT_CAPACITY") != ContextCapacity)
            throw new NotSupportedException($"{game.Identity.GameId}'s trainer script capacity is not {ContextCapacity}.");
        _stack = game.Layout.Struct("ScriptStack");
    }

    /// <summary>The steps each <c>Compose</c> call saw last, for diagnostics: kind, steps before, steps after, refusal.</summary>
    public event Action<TrainerScriptKind, IReadOnlyList<TrainerScriptStep>, TrainerScriptComposition>? Composed;

    /// <summary>
    /// Adds a composer: <paramref name="composer"/> sees every trainer battle's steps and may insert, remove or replace steps, or refuse
    /// the battle. Declare it while your mod loads.
    /// </summary>
    public void Compose(Action<TrainerScriptComposition> composer)
    {
        ArgumentNullException.ThrowIfNull(composer);
        _game.Functions.Wrap("ADMG_ComposeTrainerBattleScript", (context, next) =>
        {
            uint kindWord = context.Argument(0), stack = context.Argument(1), depth = context.Argument(2);
            next();
            if (context.Result == 0) return; // refused by a composer that ran first
            var kind = (TrainerScriptKind)kindWord;
            var steps = Read(stack);
            var before = steps.ToArray();
            var composition = new TrainerScriptComposition(kind, (int)depth, steps, Script, context);
            try
            {
                composer(composition);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                composition.Refuse($"{_game.Mod.Manifest.Id}'s trainer script composer failed: {e.Message}");
            }

            // Steps that cannot run refuse the battle, with the reason on the composition (the game ends the script, released)
            if (composition.Refusal is null && steps.Count == 0) composition.Refuse("the composed battle has no steps");
            else if (composition.Refusal is null && steps.Count + (int)depth > ContextCapacity)
                composition.Refuse($"{steps.Count} steps do not fit the script context {depth} calls deep (capacity {ContextCapacity})");
            Composed?.Invoke(kind, before, composition);
            if (composition.Refusal is not null)
            {
                context.Result = 0;
                return;
            }

            Write(stack, steps);
        });
    }

    // The game's snippets by address, found once in the running build
    private TrainerSnippet? SnippetAt(uint address)
    {
        if (_snippets.Count == 0)
        {
            foreach (var snippet in Enum.GetValues<TrainerSnippet>())
            {
                if (_game.Symbols.TryGetAddress(TrainerSnippets.Label(snippet), out uint at)) _snippets[at] = snippet;
            }
        }

        return _snippets.TryGetValue(address, out var found) ? found : null;
    }

    private TrainerScriptStep Script(string script)
    {
        var key = script.Contains(':', StringComparison.Ordinal) ? ContentKey.Parse(script) : new ContentKey(_game.Mod.Manifest.Id, script);
        key.Validate();
        uint address = (ScriptRegistry.Current ?? throw new InvalidOperationException("No scripts are placed in this game.")).AddressOf(key);
        return new TrainerScriptStep(address, SnippetAt(address), key);
    }

    private List<TrainerScriptStep> Read(uint stack)
    {
        int depth = (int)_game.Layout.Access("ScriptStack", "stackDepth").ReadUInt(stack);
        uint entries = stack + (uint)_stack["stack"].Offset;
        var steps = new List<TrainerScriptStep>(depth);
        for (int i = 0; i < depth && i < ContextCapacity; i++)
        {
            uint address = Guest.Memory.Read32(entries + (uint)(i * 4));
            steps.Add(new TrainerScriptStep(address, SnippetAt(address), ScriptRegistry.Current?.ScriptAt(address)));
        }

        return steps;
    }

    private void Write(uint stack, List<TrainerScriptStep> steps)
    {
        uint entries = stack + (uint)_stack["stack"].Offset;
        for (int i = 0; i < steps.Count; i++) Guest.Memory.Write32(entries + (uint)(i * 4), steps[i].Address);
        Guest.Memory.Write8(stack + (uint)_stack["stackDepth"].Offset, (byte)steps.Count);
    }
}
