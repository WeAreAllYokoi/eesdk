using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Scripts;

/// <summary>What composing the mods' scripts did.</summary>
public sealed class ScriptComposition
{
    /// <summary>Each placed script's address, by key.</summary>
    public required IReadOnlyDictionary<ContentKey, uint> Placed { get; init; }

    /// <summary>
    /// Scripts that were not placed, with why: a script they refer to is missing or was not placed itself, or they are empty, call a
    /// game function or script the running game cannot give them, or name an item, map or trainer that does not resolve.
    /// </summary>
    public required IReadOnlyDictionary<ContentKey, string> Missing { get; init; }

    /// <summary>The placed script payload bytes, excluding allocator alignment.</summary>
    public required int Bytes { get; init; }
}

/// <summary>
/// The scripts every mod defines (<see cref="GameScripts.Define"/>), keyed <c>mod-id:name</c>. When every mod has loaded and
/// before the game starts (<see cref="IRelocations.Freezing"/>) they are composed at once: in key order, so the result depends
/// only on which scripts there are, not on the order mods loaded; each placed in its own keyed native allocation with its
/// texts; and every reference to another script, of the same mod or another, written with that script's address. A script
/// that cannot be linked (it refers to a script no mod defines, or names a game function, game script, item, map or trainer
/// that does not resolve) is not placed, nor is any script that refers to it, and each is reported; the other scripts are
/// placed as usual, and running one that was not says why. Nothing changes after that.
/// </summary>
public sealed class ScriptRegistry
{
    private const string OwnerPrefix = "platform:script/";

    private readonly SortedDictionary<string, (ContentKey Key, ScriptProgram Program)> _scripts = new(StringComparer.Ordinal);
    private readonly Action<string> _log;
    private readonly Action<string> _warn;
    private readonly Lock _sync = new();
    private (uint Start, uint End, ContentKey Key)[] _ranges = [];
    private string? _failure;

    internal ScriptRegistry(ScriptEncoding encoding, Action<string> log, Action<string> warn, ScriptGameFunctions? functions = null)
    {
        Encoding = encoding;
        ContextLayout = new ScriptContextLayout(encoding);
        _log = log;
        _warn = warn;
        Functions = functions;
    }

    /// <summary>The running game's functions that scripts call with <c>callnative</c> and <c>special</c>, or null when the host gave none.</summary>
    public ScriptGameFunctions? Functions { get; }

    /// <summary>The scripts of the running game, once the host has installed them.</summary>
    public static ScriptRegistry? Current { get; private set; }

    /// <summary>The build's script facts.</summary>
    public ScriptEncoding Encoding { get; }

    /// <summary>What composition did, or null before it.</summary>
    public ScriptComposition? Composition { get; private set; }

    internal ScriptContextLayout ContextLayout { get; }

    /// <summary>
    /// Makes scripts available to the running game's mods: they compose as the relocations freeze. The SDK's plugin calls this for a build
    /// whose descriptor has the script opcodes and whose script encoding the SDK verified. Scripts that call the game's own
    /// functions (<c>callnative</c> of a game function, <c>special</c>) are placed only when it gives the game's
    /// <paramref name="functions"/>.
    /// </summary>
    public static ScriptRegistry Install(ScriptEncoding encoding, Action<string> log, Action<string> warn, ScriptGameFunctions? functions = null)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        var registry = new ScriptRegistry(encoding, log, warn, functions);
        Guest.Machine.Relocations.Freezing += registry.Compose;
        Current = registry;
        return registry;
    }

    /// <summary>Forgets the running registry, for tests and for a host that starts over.</summary>
    public static void Reset() => Current = null;

    /// <summary>The address of a placed script.</summary>
    /// <exception cref="InvalidOperationException">
    /// Scripts are not composed yet or their composition failed, or this one was not placed (the message says why).
    /// </exception>
    /// <exception cref="KeyNotFoundException">No mod defines it.</exception>
    public uint AddressOf(ContentKey key)
    {
        var composition = Composition ?? throw new InvalidOperationException(_failure is { } failure
            ? $"Script {key} has no address: composing the mods' scripts failed: {failure.TrimEnd('.')}."
            : $"Script {key} has no address yet: scripts are placed as the game starts.");
        if (composition.Placed.TryGetValue(key, out uint address))
        {
            return address;
        }

        return composition.Missing.TryGetValue(key, out string? why)
            ? throw new InvalidOperationException($"Script {key} was not placed: {why}.")
            : throw new KeyNotFoundException($"No mod defines script {key}.");
    }

    /// <summary>The placed script whose code or text holds <paramref name="address"/>, if any.</summary>
    public ContentKey? ScriptAt(uint address)
    {
        foreach (var (start, end, key) in _ranges)
        {
            if (address >= start && address < end)
            {
                return key;
            }
        }

        return null;
    }

    /// <summary>Adds a script.</summary>
    /// <exception cref="ArgumentException">The script is empty.</exception>
    /// <exception cref="InvalidOperationException">Scripts are composed already, or the key is defined already.</exception>
    internal void Define(ContentKey key, ScriptProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.CodeLength == 0)
        {
            throw new ArgumentException($"Script {key} is empty: it has no instruction, so the game would run whatever lies after it.", nameof(program));
        }

        lock (_sync)
        {
            if (Composition is not null)
            {
                throw new InvalidOperationException($"Script {key} cannot be defined: scripts are composed as the game starts; define them while your mod loads.");
            }

            if (!_scripts.TryAdd(key.ToString(), (key, program)))
            {
                throw new InvalidOperationException($"Script {key} is defined twice.");
            }
        }
    }

    /// <summary>Composes every script, once, as the relocations freeze (<see cref="IRelocations.Freezing"/>).</summary>
    internal void Compose()
    {
        lock (_sync)
        {
            if (Composition is not null)
            {
                return;
            }

            // A mod that failed to load after defining scripts takes them with it
            var loaded = SdkHost.Mod.LoadedMods.Select(m => m.Manifest.Id).ToHashSet(StringComparer.Ordinal);
            var allocations = new List<uint>();
            try
            {
                Composition = Place([.. _scripts.Values.Where(s => loaded.Contains(s.Key.ModId))], (key, size) =>
                {
                    uint address = AllocateScript(key, size);
                    allocations.Add(address);
                    return address;
                }, WriteBytes);
            }
            catch (Exception e)
            {
                foreach (uint address in allocations) Guest.Machine.NativeMemory.Free(address);
                _failure = e.Message;
                throw;
            }
        }

        if (_scripts.Count > 0)
        {
            _log($"Scripts composed: {Composition.Placed.Count} placed ({Composition.Bytes} bytes) from {_scripts.Values.Select(s => s.Key.ModId).Distinct().Count()} mods, {Composition.Missing.Count} not placed.");
        }

        foreach (var (key, why) in Composition.Missing)
        {
            _warn($"Script {key} was not placed: {why}. Running it will fail; the mod that defines it should depend on the mod with the missing script.");
        }
    }

    /// <summary>Allocates a whole script under its stable mod/script key.</summary>
    internal static uint AllocateScript(ContentKey key, int size)
    {
        key.Validate();
        return Guest.Machine.NativeMemory.Allocate(size, OwnerPrefix + key, 4);
    }

    /// <summary>Lays out and links scripts using keyed allocations and a writer, so tests can run it.</summary>
    internal ScriptComposition Place(IReadOnlyList<(ContentKey Key, ScriptProgram Program)> scripts, Func<ContentKey, int, uint> allocate, Action<uint, byte[]> write)
    {
        // Key order, whatever order the scripts came in
        scripts = [.. scripts.OrderBy(s => s.Key.ToString(), StringComparer.Ordinal)];
        foreach (var (key, _) in scripts) key.Validate();

        // A script is placed when every script it refers to is defined and placed: drop the others until nothing changes
        var defined = scripts.ToDictionary(s => s.Key);
        var missing = new SortedDictionary<ContentKey, string>(Comparer<ContentKey>.Create((a, b) => string.CompareOrdinal(a.ToString(), b.ToString())));

        // So is an empty script, one calling a game function the running game cannot give it, and one naming an item, map or
        // trainer that does not resolve: each fails alone, before anything is allocated
        foreach (var (key, program) in scripts)
        {
            if (program.CodeLength == 0)
            {
                missing[key] = "it is empty: it has no instruction";
                continue;
            }

            if (Unresolved(program) is { } unresolved)
            {
                missing[key] = unresolved;
                continue;
            }

            if (Functions is not { } functions)
            {
                if (program.GameFunctions.Count > 0 || program.GameScripts.Count > 0)
                {
                    missing[key] = $"it calls {program.GameFunctions.Concat(program.GameScripts).First()}, and this host resolves no game functions or scripts for scripts";
                }

                continue;
            }

            foreach (string label in program.GameScripts)
            {
                try
                {
                    functions.Script(label);
                }
                catch (KeyNotFoundException e)
                {
                    missing[key] = $"it calls {label}: {e.Message.TrimEnd('.')}";
                    break;
                }
            }

            if (missing.ContainsKey(key)) continue;

            foreach (var (function, special) in program.GameFunctionUses)
            {
                try
                {
                    if (special) functions.Special(function); else functions.Native(function);
                }
                catch (KeyNotFoundException e)
                {
                    missing[key] = $"it calls {function}: {e.Message.TrimEnd('.')}";
                    break;
                }
            }
        }

        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var (key, program) in scripts.Where(s => !missing.ContainsKey(s.Key)))
            {
                foreach (var reference in program.References)
                {
                    string? why = !defined.ContainsKey(reference) ? $"it refers to {reference}, which no loaded mod defines"
                        : missing.ContainsKey(reference) ? $"it refers to {reference}, which was not placed"
                        : null;
                    if (why is not null)
                    {
                        missing[key] = why;
                        changed = true;
                        break;
                    }
                }
            }
        }

        var placedScripts = scripts.Where(s => !missing.ContainsKey(s.Key)).ToList();
        int total = placedScripts.Sum(s => s.Program.Length);
        var placed = new Dictionary<ContentKey, uint>();
        var ranges = new List<(uint, uint, ContentKey)>();
        if (total > 0)
        {
            foreach (var (key, program) in placedScripts)
            {
                uint address = allocate(key, program.Length);
                placed[key] = address;
                ranges.Add((address, address + (uint)program.Length, key));
            }

            foreach (var (key, program) in placedScripts)
            {
                write(placed[key], program.Link(placed[key], reference => placed[reference], ResolveItem, Functions, ResolveMap, ResolveTrainer));
            }
        }

        _ranges = [.. ranges];
        return new ScriptComposition { Placed = placed, Missing = missing, Bytes = total };
    }

    // Why the first item, map or trainer the script names cannot be linked, or null when they all resolve
    private string? Unresolved(ScriptProgram program)
    {
        foreach (var (kind, references, resolve) in (IEnumerable<(string, IReadOnlyList<ContentRef>, Func<ContentRef, uint>)>)
            [("item", program.Items, ResolveItem), ("map", program.Maps, ResolveMap), ("trainer", program.Trainers, ResolveTrainer)])
        {
            foreach (var reference in references)
            {
                try
                {
                    // ITEM_NONE ends a shop list, so an item resolving to 0 names no item (ScriptProgram.Link refuses it)
                    if (resolve(reference) == 0 && kind == "item") return $"it names item {reference}, which is ITEM_NONE";
                }
                catch (KeyNotFoundException e)
                {
                    return $"it names {kind} {reference}: {e.Message.TrimEnd('.')}";
                }
            }
        }

        return null;
    }

    // Shop lists' items: added items by their composed IDs (the content registry composes before scripts), base items by name
    private uint ResolveItem(ContentRef item)
    {
        if (SdkHost.Registry is { } registry) return registry.Resolve(Content.ExpansionContent.Items, item);
        if (item.Id is { } id) return id;
        if (item.Key is { } key) throw new KeyNotFoundException($"Shop item {key} is an added item, and this build composes no content.");
        return item.BaseName is { } name && Encoding.Layout.Descriptor.TryGetNamedValue(name, out long value) && value is > 0 and <= uint.MaxValue
            ? (uint)value : throw new KeyNotFoundException($"The build has no item named {item.BaseName}.");
    }

    // Warp targets: added maps by their composed IDs, base maps by name (MAP_)
    private uint ResolveMap(ContentRef map)
    {
        if (SdkHost.Registry is { } registry && registry.Kinds.ContainsKey(Content.ExpansionContent.Maps)) return registry.Resolve(Content.ExpansionContent.Maps, map);
        if (map.Id is { } id) return id;
        if (map.Key is { } key) throw new KeyNotFoundException($"Warp target {key} is an added map, and this build composes no maps.");
        return map.BaseName is { } name && Encoding.Layout.Descriptor.TryGetNamedValue(name, out long value) && value is >= 0 and <= uint.MaxValue
            ? (uint)value : throw new KeyNotFoundException($"The build has no map named {map.BaseName}.");
    }

    // trainerbattle's trainers: added trainers by their composed IDs, base trainers by name
    private uint ResolveTrainer(ContentRef trainer)
    {
        if (SdkHost.Registry is { } registry) return registry.Resolve(Content.ExpansionContent.Trainers, trainer);
        if (trainer.Id is { } id) return id;
        if (trainer.Key is { } key) throw new KeyNotFoundException($"Trainer {key} is an added trainer, and this build composes no content.");
        return trainer.BaseName is { } name && Encoding.Layout.Descriptor.TryGetNamedValue(name, out long value) && value is > 0 and <= uint.MaxValue
            ? (uint)value : throw new KeyNotFoundException($"The build has no trainer named {trainer.BaseName}.");
    }

    private static void WriteBytes(uint address, byte[] bytes)
    {
        if (!Guest.Machine.NativeMemory.TryGetSpan(address, bytes.Length, out var span))
        {
            throw new InvalidOperationException($"Native memory at 0x{address:X8} does not hold {bytes.Length} bytes.");
        }

        bytes.CopyTo(span);
    }
}
