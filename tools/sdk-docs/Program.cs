// Writes and checks docs/sdk/reference from the Emerald Expansion SDK's source.
//
//   generate  Writes a skeleton page for every SDK source file with public types that has no page yet, rewrites the
//             pages of the generated Data views in full, and rewrites the file list in reference/README.md.
//             A page someone has started writing is never overwritten.
//   check     Fails when a public type or member has no entry, when an entry's signature differs from the code, when
//             a generated page or the file list is stale, or when a page still has a TODO.
//
// The SDK is compiled here from its source so every entry lands on the page of the file that declares it, against the
// contract packages this tool references. The SDK's build writes its global usings, so build it first:
//   dotnet build src/EmeraldExpansion.Sdk -c Release
//   dotnet run --project tools/sdk-docs -- check

using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var mode = args.FirstOrDefault();
if (mode is not ("generate" or "check" or "links"))
{
    Console.Error.WriteLine("usage: sdk-docs generate|check|links [--configuration Release]");
    return 2;
}
var configuration = args.SkipWhile(a => a != "--configuration").Skip(1).FirstOrDefault() ?? "Release";

var repository = FindRepository();
if (mode == "links")
{
    var broken = Links.Check(Path.Combine(repository, "docs", "sdk"));
    foreach (var problem in broken) Console.WriteLine(problem);
    Console.WriteLine(broken.Count == 0 ? "pass: every link resolves" : $"fail: {broken.Count} broken links");
    return broken.Count == 0 ? 0 : 1;
}
var sdkRoot = Path.Combine(repository, "src", "EmeraldExpansion.Sdk");
var referenceRoot = Path.Combine(repository, "docs", "sdk", "reference");
var api = SdkApi.Load(sdkRoot, configuration);
var pages = api.Files.Select(f => Page.Render(api, f)).ToList();

var problems = new List<string>();
foreach (var page in pages)
{
    var path = Path.Combine(referenceRoot, page.RelativePath);
    var exists = File.Exists(path);
    // Git may check Markdown out with CRLF endings; pages are compared and written with LF.
    var current = exists ? File.ReadAllText(path).Replace("\r\n", "\n") : null;
    if (mode == "generate")
    {
        // A hand page nobody has started (it still has the skeleton's file-level TODO) is refreshed with the skeleton too
        bool untouched = current is not null && current.Contains("<!-- TODO: what this file is for", StringComparison.Ordinal);
        if (page.Generated || untouched ? current != page.Text : !exists)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException($"'{path}' is a root and has no parent folder."));
            File.WriteAllText(path, page.Text);
            Console.WriteLine($"wrote {page.RelativePath}");
        }
        continue;
    }
    if (current is null) problems.Add($"{page.RelativePath}: missing");
    else if (page.Generated && current != page.Text) problems.Add($"{page.RelativePath}: stale, run generate");
    else if (!page.Generated) problems.AddRange(Page.Check(page, current));
}

var indexPath = Path.Combine(referenceRoot, "README.md");
var index = Page.Index(api, pages);
var indexText = File.Exists(indexPath) ? File.ReadAllText(indexPath).Replace("\r\n", "\n") : null;
var updated = Page.ReplaceIndex(indexText, index);
if (mode == "generate")
{
    if (updated != indexText)
    {
        File.WriteAllText(indexPath, updated);
        Console.WriteLine("wrote README.md");
    }
}
else if (updated != indexText)
{
    problems.Add("README.md: file list is stale, run generate");
}
else if (indexText?.Contains("<!-- TODO", StringComparison.Ordinal) == true)
{
    problems.Add("README.md: still has a TODO");
}

var platformIndexPath = Path.Combine(referenceRoot, "platform", "README.md");
var platformIndex = Page.PlatformIndex(pages);
var platformText = File.Exists(platformIndexPath) ? File.ReadAllText(platformIndexPath).Replace("\r\n", "\n") : null;
var platformUpdated = Page.ReplaceIndex(platformText, platformIndex, "# Platform reference");
if (mode == "generate")
{
    if (platformUpdated != platformText)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(platformIndexPath) ?? throw new ArgumentException($"'{platformIndexPath}' is a root and has no parent folder."));
        File.WriteAllText(platformIndexPath, platformUpdated);
        Console.WriteLine("wrote platform/README.md");
    }
}
else if (platformUpdated != platformText)
{
    problems.Add("platform/README.md: type list is stale, run generate");
}
else if (platformText?.Contains("<!-- TODO", StringComparison.Ordinal) == true)
{
    problems.Add("platform/README.md: still has a TODO");
}

var documented = pages.Select(p => Path.GetFullPath(Path.Combine(referenceRoot, p.RelativePath))).ToHashSet(StringComparer.OrdinalIgnoreCase);
if (mode == "check" && Directory.Exists(referenceRoot))
{
    foreach (var file in Directory.EnumerateFiles(referenceRoot, "*.md", SearchOption.AllDirectories))
    {
        var relative = Path.GetRelativePath(referenceRoot, file).Replace('\\', '/');
        if (relative is "README.md" or "platform/README.md") continue;
        if (!documented.Contains(Path.GetFullPath(file)))
            problems.Add(relative.StartsWith("platform/", StringComparison.Ordinal)
                ? $"{relative}: the SDK's public API uses no platform type for this page"
                : $"{relative}: no SDK source file has public types for this page");
    }
}

if (mode == "check")
{
    foreach (var problem in problems) Console.WriteLine(problem);
    Console.WriteLine(problems.Count == 0
        ? $"pass: {pages.Count} pages, {api.Entries.Count} entries"
        : $"fail: {problems.Count} problems");
    return problems.Count == 0 ? 0 : 1;
}
return 0;

static string FindRepository()
{
    var directory = Directory.GetCurrentDirectory();
    while (directory is not null && !File.Exists(Path.Combine(directory, "eesdk.slnx"))) directory = Path.GetDirectoryName(directory);
    return directory ?? throw new InvalidOperationException("Run this from inside the eesdk repository.");
}

/// <summary>An assembly's XML documentation file, read once, for its metadata reference.</summary>
sealed class XmlDocumentation(string path) : DocumentationProvider
{
    readonly Dictionary<string, string> _members = XDocument.Load(path).Descendants("member")
        .Where(m => m.Attribute("name") is not null)
        .GroupBy(m => m.Attribute("name")?.Value ?? "")
        .ToDictionary(g => g.Key, g => g.First().ToString(SaveOptions.DisableFormatting), StringComparer.Ordinal);

    protected override string GetDocumentationForSymbol(string documentationMemberID, System.Globalization.CultureInfo preferredCulture, CancellationToken cancellationToken = default) =>
        _members.TryGetValue(documentationMemberID, out var xml) ? xml : "";

    public override bool Equals(object? obj) => obj is XmlDocumentation other && other._path == _path;

    public override int GetHashCode() => _path.GetHashCode(StringComparison.Ordinal);

    readonly string _path = path;
}

/// <summary>One documented symbol: a public type or member, with the file and heading it is written under.</summary>
sealed record Entry(ISymbol Symbol, string File, string Heading, string Signature, string Anchor);

/// <summary>The SDK's public surface, compiled from source and grouped by declaring file.</summary>
sealed class SdkApi
{
    public required string SdkRoot { get; init; }
    public required List<string> Files { get; init; }
    public required List<Entry> Entries { get; init; }
    public required Dictionary<string, Entry> ByDocumentationId { get; init; }

    static readonly SymbolDisplayFormat SignatureFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
        memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers | SymbolDisplayMemberOptions.IncludeType
            | SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeRef | SymbolDisplayMemberOptions.IncludeConstantValue,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        extensionMethodStyle: SymbolDisplayExtensionMethodStyle.StaticMethod,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeDefaultValue
            | SymbolDisplayParameterOptions.IncludeParamsRefOut | SymbolDisplayParameterOptions.IncludeExtensionThis | SymbolDisplayParameterOptions.IncludeModifiers,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        kindOptions: SymbolDisplayKindOptions.IncludeTypeKeyword | SymbolDisplayKindOptions.IncludeMemberKeyword,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier | SymbolDisplayMiscellaneousOptions.UseErrorTypeSymbolName);

    public static readonly SymbolDisplayFormat ShortType = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static SdkApi Load(string sdkRoot, string configuration)
    {
        var output = Path.Combine(sdkRoot, "bin", configuration, "net10.0");
        var intermediate = Path.Combine(sdkRoot, "obj", configuration, "net10.0");
        if (!File.Exists(Path.Combine(output, "EmeraldExpansion.Sdk.dll")))
            throw new InvalidOperationException($"Build the SDK first: dotnet build src/EmeraldExpansion.Sdk -c {configuration}");

        var sources = Directory.EnumerateFiles(sdkRoot, "*.cs", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(sdkRoot, f))
            .Concat(Directory.EnumerateFiles(intermediate, "*.GlobalUsings.g.cs"))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        var parse = new CSharpParseOptions(LanguageVersion.Preview);
        var trees = sources.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parse, f)).ToList();

        var platform = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? throw new InvalidOperationException("The runtime lists no trusted platform assemblies.")).Split(Path.PathSeparator);
        var own = Directory.EnumerateFiles(output, "*.dll").Where(f => !Path.GetFileName(f).Equals("EmeraldExpansion.Sdk.dll", StringComparison.OrdinalIgnoreCase));
        // The platform assemblies' XML documentation comes with them, so their skeletons carry their summaries
        var references = platform.Concat(own)
            .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last())
            .Select(f => Path.ChangeExtension(f, ".xml") is var xml && File.Exists(xml)
                ? MetadataReference.CreateFromFile(f, documentation: new XmlDocumentation(xml))
                : MetadataReference.CreateFromFile(f));
        var compilation = CSharpCompilation.Create("EmeraldExpansion.Sdk", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable,
                // Private members too, so a compiled record struct's PrintMembers shows it's a record (IsRecordType)
                metadataImportOptions: MetadataImportOptions.All));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
            throw new InvalidOperationException($"The SDK did not compile here ({errors.Count} errors), first: {errors[0]}");

        var entries = new List<Entry>();
        var anchors = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        foreach (var type in AllTypes(compilation.Assembly.GlobalNamespace).Where(IsPublic).OrderBy(t => t.ToDisplayString(), StringComparer.Ordinal))
        {
            var typeFile = FileOf(sdkRoot, type);
            if (typeFile is null) continue;
            entries.Add(Make(type, typeFile, TypeHeading(type)));
            if (type.TypeKind == TypeKind.Enum || type.TypeKind == TypeKind.Delegate) continue;
            foreach (var member in type.GetMembers().Where(m => IsPublic(m) && IsDocumentable(m)))
            {
                var file = FileOf(sdkRoot, member) ?? typeFile;
                entries.Add(Make(member, file, MemberHeading(member)));
            }
        }

        // The platform types a mod meets get a page each under platform/: those the SDK's public API names, and those
        // their public members name (mod.Log, a call's CallResult). One step only: past it are the platform's own workings.
        var platformTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var entry in entries.ToList()) foreach (var used in TypesIn(entry.Symbol)) Collect(used);
        // A mod implements or calls these directly, so no SDK signature names them
        foreach (var name in EntryTypes) if (compilation.GetTypeByMetadataName(name) is { } entryType) Collect(entryType);
        foreach (var type in platformTypes.ToList())
            foreach (var member in type.GetMembers().Where(m => IsPublic(m) && IsDocumentable(m) && !IsCompilerWritten(m)).Prepend(type))
                foreach (var used in TypesIn(member)) Collect(used);
        foreach (var type in platformTypes.OrderBy(t => t.ToDisplayString(), StringComparer.Ordinal))
        {
            var file = PlatformFile(type);
            entries.Add(Make(type, file, TypeHeading(type)));
            if (type.TypeKind == TypeKind.Enum || type.TypeKind == TypeKind.Delegate) continue;
            foreach (var member in type.GetMembers().Where(m => IsPublic(m) && IsDocumentable(m) && !IsCompilerWritten(m)))
                entries.Add(Make(member, file, MemberHeading(member)));
        }
        // aislop-ignore-next-line ai-slop/csharp-linq-count -- a GroupBy group is a list, so Count() reads its stored count
        var clashes = platformTypes.Where(t => t.ContainingType is null).GroupBy(PlatformFile).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (clashes.Count > 0) throw new InvalidOperationException($"Two platform types share a page: {string.Join(", ", clashes)}");

        return new SdkApi
        {
            SdkRoot = sdkRoot,
            Files = entries.Select(e => e.File).Distinct().OrderBy(f => f, StringComparer.Ordinal).ToList(),
            Entries = entries,
            ByDocumentationId = entries.Select(e => (Id: e.Symbol.GetDocumentationCommentId(), Entry: e)).Where(p => p.Id is not null)
                .GroupBy(p => p.Id ?? "").ToDictionary(g => g.Key, g => g.First().Entry),
        };

        // A type the SDK's surface names, its type arguments and element types, and the types it's nested in
        void Collect(ITypeSymbol type)
        {
            switch (type)
            {
                case IArrayTypeSymbol array: Collect(array.ElementType); return;
                case IPointerTypeSymbol pointer: Collect(pointer.PointedAtType); return;
                case INamedTypeSymbol named:
                    foreach (var argument in named.TypeArguments) Collect(argument);
                    var definition = named.OriginalDefinition;
                    if (IsPlatform(definition) && IsPublic(definition) && platformTypes.Add(definition) && definition.ContainingType is { } outer)
                        Collect(outer);
                    return;
            }
        }

        Entry Make(ISymbol symbol, string file, string heading)
        {
            var used = anchors.TryGetValue(file, out var u) ? u : anchors[file] = new(StringComparer.Ordinal);
            var slug = Markdown.Slug(heading);
            var anchor = used.TryGetValue(slug, out var count) ? $"{slug}-{count}" : slug;
            used[slug] = count + 1;
            return new Entry(symbol, file, heading, Signature(symbol), anchor);
        }
    }

    /// <summary>The assemblies a mod gets with the SDK: their types are documented under platform/.</summary>
    static readonly string[] PlatformAssemblies = ["ADMG101.Gen3", "ADMG101.ModApi"];

    /// <summary>
    /// The platform types a mod reaches without an SDK signature naming them: its entry point, the resource store it adds
    /// and replaces graphics through, with the formats the store knows, the converters a mod provides and the PNG decoder
    /// one starts from, the audio routing it replaces and adds sounds through, with the sound file formats it plays, and the
    /// render passes, UI layers and canvas it draws with, and the input actions it reads.
    /// </summary>
    static readonly string[] EntryTypes =
    [
        "ADMG101.ModApi.IMod",
        "ADMG101.ModApi.Resources.IResourceStore",
        "ADMG101.ModApi.Resources.GbaFormats",
        "ADMG101.ModApi.Resources.IResourceConverter",
        "ADMG101.ModApi.Resources.Png",
        "ADMG101.ModApi.Audio.IAudioRouting",
        "ADMG101.ModApi.Audio.IAudioSource",
        "ADMG101.ModApi.Audio.AudioFormats",
        "ADMG101.ModApi.Rendering.IRenderPass",
        "ADMG101.ModApi.UI.IUiLayer",
        "ADMG101.ModApi.UI.UiCanvas",
        "ADMG101.ModApi.Input.IInputActions",
    ];

    static bool IsPlatform(ISymbol symbol) => symbol.ContainingAssembly is { } assembly && PlatformAssemblies.Contains(assembly.Name, StringComparer.Ordinal);

    public static bool IsPlatformFile(string file) => file.StartsWith("platform/", StringComparison.Ordinal);

    // A nested type goes on its outermost type's page
    static string PlatformFile(INamedTypeSymbol type)
    {
        var outer = type;
        while (outer.ContainingType is not null) outer = outer.ContainingType;
        return $"platform/{outer.Name}.cs";
    }

    static IEnumerable<ITypeSymbol> TypesIn(ISymbol symbol) => symbol switch
    {
        INamedTypeSymbol { DelegateInvokeMethod: { } invoke } => TypesIn(invoke),
        INamedTypeSymbol type => type.Interfaces.Concat(type.BaseType is { } b ? [b] : Array.Empty<ITypeSymbol>()),
        IMethodSymbol method => method.Parameters.Select(p => p.Type).Prepend(method.ReturnType),
        IPropertySymbol property => property.Parameters.Select(p => p.Type).Prepend(property.Type),
        IFieldSymbol field => [field.Type],
        IEventSymbol e => [e.Type],
        _ => [],
    };

    // From metadata the compiler's record members aren't marked implicit: they carry [CompilerGenerated], or are the copy
    // constructor and the record plumbing
    static bool IsCompilerWritten(ISymbol member) =>
        member.GetAttributes().Any(a => a.AttributeClass?.Name == "CompilerGeneratedAttribute")
        || IsRecordType(member.ContainingType) && (member.Name is "EqualityContract" or "Deconstruct" or "PrintMembers"
            || member is IMethodSymbol { MethodKind: MethodKind.Constructor, Parameters: [var only] } && SymbolEqualityComparer.Default.Equals(only.Type, member.ContainingType));

    static bool IsBuildOutput(string root, string file)
    {
        var parts = Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts[0] is "bin" or "obj";
    }

    static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers())
            foreach (var nested in WithNested(type)) yield return nested;
        foreach (var child in ns.GetNamespaceMembers())
            foreach (var type in AllTypes(child)) yield return type;
    }

    static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type)
    {
        yield return type;
        foreach (var nested in type.GetTypeMembers())
            foreach (var inner in WithNested(nested)) yield return inner;
    }

    /// <summary>Whether a mod can see the symbol: public, or protected in a type it can derive from, all the way out.</summary>
    static bool IsPublic(ISymbol symbol)
    {
        for (var s = symbol; s is not null and not INamespaceSymbol; s = s.ContainingSymbol)
        {
            var visible = s.DeclaredAccessibility switch
            {
                Accessibility.Public => true,
                Accessibility.Protected or Accessibility.ProtectedOrInternal => s.ContainingType is { IsSealed: false, IsStatic: false },
                _ => false,
            };
            if (!visible) return false;
        }
        return true;
    }

    static bool IsDocumentable(ISymbol member)
    {
        if (member.IsImplicitlyDeclared) return false;
        if (member is INamedTypeSymbol) return false;
        if (member is IMethodSymbol method)
            return method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor or MethodKind.UserDefinedOperator or MethodKind.Conversion;
        return member is IPropertySymbol or IFieldSymbol or IEventSymbol;
    }

    /// <summary>The SDK-relative file a symbol is written under: for a type, the file named after it if there is one.</summary>
    static string? FileOf(string root, ISymbol symbol)
    {
        var files = symbol.Locations.Where(l => l.IsInSource).Select(l => l.SourceTree?.FilePath).OfType<string>()
            .Where(f => !IsBuildOutput(root, f)).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).ToList();
        if (files.Count == 0) return null;
        if (symbol is INamedTypeSymbol)
        {
            var named = files.FirstOrDefault(f => Path.GetFileName(f) is var n && (n == symbol.Name + ".cs" || n == symbol.Name + ".g.cs"));
            if (named is not null) return named;
        }
        return files.OrderBy(f => f, StringComparer.Ordinal).First();
    }

    static string TypeHeading(INamedTypeSymbol type) => type.ToDisplayString(ShortType);

    static string MemberHeading(ISymbol member)
    {
        var owner = member.ContainingType.ToDisplayString(ShortType);
        string Parameters(IEnumerable<IParameterSymbol> ps) => string.Join(", ", ps.Select(p => p.Type.ToDisplayString(ShortType)));
        return member switch
        {
            IMethodSymbol { MethodKind: MethodKind.Constructor } c => $"{owner}({Parameters(c.Parameters)})",
            IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion } o =>
                $"{owner}.{o.ToDisplayString(new SymbolDisplayFormat(memberOptions: SymbolDisplayMemberOptions.None))}({Parameters(o.Parameters)})",
            IMethodSymbol m => $"{owner}.{m.Name}{(m.TypeParameters.Length > 0 ? "<" + string.Join(", ", m.TypeParameters.Select(t => t.Name)) + ">" : "")}({Parameters(m.Parameters)})",
            IPropertySymbol { IsIndexer: true } i => $"{owner}[{Parameters(i.Parameters)}]",
            _ => $"{owner}.{member.Name}",
        };
    }

    static readonly SymbolDisplayFormat TypeName = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    /// <summary>
    /// Whether a type is a record. Roslyn knows a record struct read from a compiled assembly (the platform's) only by the
    /// <c>PrintMembers(StringBuilder)</c> method the compiler writes for every record, which needs private members imported.
    /// </summary>
    static bool IsRecordType(INamedTypeSymbol type) =>
        type.IsRecord || type.TypeKind == TypeKind.Struct
            && type.GetMembers("PrintMembers").Any(m => m is IMethodSymbol { Parameters: [{ Type.Name: "StringBuilder" }] });

    /// <summary>What a type is declared as: <c>public sealed record</c>, <c>public readonly struct</c> and so on.</summary>
    static string TypePrefix(INamedTypeSymbol type)
    {
        var words = new List<string> { type.DeclaredAccessibility == Accessibility.Public ? "public" : "protected" };
        if (type.IsStatic) words.Add("static");
        else if (type.IsAbstract && type.TypeKind == TypeKind.Class) words.Add("abstract");
        else if (type.IsSealed && type.TypeKind == TypeKind.Class) words.Add("sealed");
        if (type.TypeKind == TypeKind.Struct && type.IsReadOnly) words.Add("readonly");
        if (type.IsRefLikeType) words.Add("ref");
        words.Add(type switch
        {
            _ when IsRecordType(type) && type.TypeKind == TypeKind.Struct => "record struct",
            _ when IsRecordType(type) => "record",
            { TypeKind: TypeKind.Struct } => "struct",
            { TypeKind: TypeKind.Interface } => "interface",
            { TypeKind: TypeKind.Enum } => "enum",
            { TypeKind: TypeKind.Delegate } => "delegate",
            _ => "class",
        });
        return string.Join(" ", words) + " ";
    }

    public static string Signature(ISymbol symbol)
    {
        var text = symbol.ToDisplayString(SignatureFormat);
        // A property whose setter a mod cannot call is read-only to the mod.
        if (symbol is IPropertySymbol { SetMethod: { } setter } && !IsPublic(setter))
            text = Regex.Replace(text, @"\s*(private|internal|private protected|protected internal|protected)?\s*(set|init);", "");
        if (symbol is INamedTypeSymbol type)
        {
            // C# puts a type's constraints after its base list
            string withConstraints = type.ToDisplayString(TypeName), nameOnly = type.ToDisplayString(ShortType);
            string constraints = withConstraints.StartsWith(nameOnly, StringComparison.Ordinal) ? withConstraints[nameOnly.Length..] : "";
            text = type.TypeKind == TypeKind.Delegate
                ? TypePrefix(type) + Regex.Replace(text, @"^((public|protected|internal|private) )*(delegate )?", "")
                : TypePrefix(type) + nameOnly;
            if (type.TypeKind == TypeKind.Delegate) return Regex.Replace(text, @"\s+", " ").Trim();
            var bases = new List<string>();
            if (type.BaseType is { SpecialType: not (SpecialType.System_Object or SpecialType.System_ValueType or SpecialType.System_Enum) } b
                && type.TypeKind == TypeKind.Class) bases.Add(b.ToDisplayString(ShortType));
            if (type.TypeKind == TypeKind.Enum && type.EnumUnderlyingType is { SpecialType: not SpecialType.System_Int32 } u)
                bases.Add(u.ToDisplayString(ShortType));
            // A record's IEquatable<itself> is the compiler's, not part of what the author declared.
            bases.AddRange(type.Interfaces.Where(i => IsPublic(i) && !(IsRecordType(type) && i.Name == "IEquatable" && SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type)))
                .Select(i => i.ToDisplayString(ShortType)));
            if (bases.Count > 0) text += " : " + string.Join(", ", bases);
            text += constraints;
        }
        return Regex.Replace(text, @"\s+", " ").Trim();
    }
}

/// <summary>
/// Checks every relative link in a doc set: the file must exist, and an anchor must be a heading's slug (GitHub's, with
/// -1, -2 for repeats) or an explicit <c>&lt;a id&gt;</c>. A link out of the doc set is reported too, since the set must
/// stand alone.
/// </summary>
static class Links
{
    public static List<string> Check(string root)
    {
        var problems = new List<string>();
        // Each anchor maps to its heading's text (empty for an explicit <a id>)
        var anchors = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> AnchorsOf(string file)
        {
            if (anchors.TryGetValue(file, out var known)) return known;
            var set = new Dictionary<string, string>(StringComparer.Ordinal);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            bool fenced = false;
            foreach (var line in File.ReadAllLines(file))
            {
                if (line.StartsWith("```", StringComparison.Ordinal)) fenced = !fenced;
                if (fenced) continue;
                var heading = Regex.Match(line, @"^#{1,6} (.+)$");
                if (heading.Success)
                {
                    var title = heading.Groups[1].Value.Replace("`", "");
                    var slug = Markdown.Slug(title);
                    set[counts.TryGetValue(slug, out int n) ? $"{slug}-{n}" : slug] = title;
                    counts[slug] = n + 1;
                }
                foreach (Match id in Regex.Matches(line, @"<a id=""([^""]+)""")) set[id.Groups[1].Value] = "";
            }
            return anchors[file] = set;
        }

        foreach (var file in Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            var lines = File.ReadAllLines(file);
            bool fenced = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("```", StringComparison.Ordinal)) fenced = !fenced;
                if (fenced) continue;
                // Inline code can hold brackets that are not links
                var text = Regex.Replace(lines[i], "`[^`]*`", m => m.Value.Contains("](") ? m.Value : "``");
                foreach (Match link in Regex.Matches(lines[i], @"\[([^\]]*)\]\(([^)\s]+)\)"))
                {
                    if (!text.Contains(link.Groups[2].Value, StringComparison.Ordinal)) continue;
                    var label = link.Groups[1].Value.Replace("`", "");
                    var target = link.Groups[2].Value;
                    if (Regex.IsMatch(target, @"^[a-z]+:", RegexOptions.IgnoreCase)) continue;
                    var hash = target.IndexOf('#');
                    var path = hash >= 0 ? target[..hash] : target;
                    var anchor = hash >= 0 ? target[(hash + 1)..] : null;
                    var resolved = path.Length == 0 ? file : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file) ?? throw new ArgumentException($"'{file}' is a root and has no parent folder."), path));
                    if (!resolved.StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase))
                        problems.Add($"{relative}:{i + 1}: {target} leaves docs/sdk");
                    else if (!File.Exists(resolved))
                        problems.Add($"{relative}:{i + 1}: {target}: no such file");
                    else if (anchor is not null && resolved.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                    {
                        var known = AnchorsOf(resolved);
                        if (!known.TryGetValue(anchor, out var title))
                            problems.Add($"{relative}:{i + 1}: {target}: no such anchor");
                        // Repeated slugs: a link named after one heading that lands on another
                        else if (title.Length > 0 && title != label && known.FirstOrDefault(k => k.Value == label).Key is { } meant
                                 && Regex.Replace(meant, @"-\d+$", "") == Regex.Replace(anchor, @"-\d+$", ""))
                            problems.Add($"{relative}:{i + 1}: {target} lands on \"{title}\"; the heading \"{label}\" is #{meant}");
                    }
                }
            }
        }
        return problems;
    }
}

/// <summary>Turns XML documentation into Markdown and slugs headings the way GitHub does.</summary>
static class Markdown
{
    public static string Slug(string heading)
    {
        var builder = new StringBuilder();
        foreach (var c in heading.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_') builder.Append(c);
            else if (c == ' ') builder.Append('-');
        }
        return builder.ToString();
    }

    public sealed record Doc(string Summary, string Remarks, Dictionary<string, string> Parameters, string Returns, string Value)
    {
        public List<(string Exception, string When)> Exceptions { get; init; } = [];

        public string Example { get; init; } = "";
    }

    public static Doc Documentation(ISymbol symbol, Func<string, string> cref)
    {
        var xml = symbol.GetDocumentationCommentXml(expandIncludes: true);
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        var empty = new Doc("", "", parameters, "", "");
        if (string.IsNullOrWhiteSpace(xml)) return empty;
        XElement root;
        // Whitespace between elements is meaningful: "<c>a</c> <c>b</c>" must keep its space.
        try { root = XElement.Parse(xml, LoadOptions.PreserveWhitespace); }
        catch (System.Xml.XmlException) { return empty; }
        foreach (var p in root.Elements("param")) parameters[(string?)p.Attribute("name") ?? ""] = Text(p, cref);
        foreach (var p in root.Elements("typeparam")) parameters[(string?)p.Attribute("name") ?? ""] = Text(p, cref);
        return new Doc(Text(root.Element("summary"), cref), Text(root.Element("remarks"), cref), parameters,
            Text(root.Element("returns"), cref), Text(root.Element("value"), cref))
        {
            Exceptions = [.. root.Elements("exception").Select(e => (Short((string?)e.Attribute("cref") ?? ""), Text(e, cref)))],
            Example = Text(root.Element("example"), cref),
        };
    }

    static string Text(XElement? element, Func<string, string> cref)
    {
        if (element is null) return "";
        var builder = new StringBuilder();
        Append(element, builder, cref);
        // Prose lines are joined; code blocks keep their lines and indentation
        var parts = Regex.Split(builder.ToString(), @"(\n```csharp\n[\s\S]*?\n```\n)");
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- rewrites parts[i] in place
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].StartsWith("\n```csharp\n", StringComparison.Ordinal)) continue;
            var prose = Regex.Replace(parts[i], @"[ \t]*\n[ \t]*", "\n");
            prose = Regex.Replace(prose, @"(?<!\n)\n(?!\n|- )", " ");
            parts[i] = Regex.Replace(prose, @"[ \t]{2,}", " ");
        }
        var text = Regex.Replace(string.Concat(parts), @"\n{3,}", "\n\n");
        return text.Trim();
    }

    static void Append(XElement element, StringBuilder builder, Func<string, string> cref)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(text.Value);
                    break;
                case XElement { Name.LocalName: "c" } c:
                    builder.Append('`').Append(c.Value).Append('`');
                    break;
                case XElement { Name.LocalName: "code" } code:
                    builder.Append("\n\n```csharp\n").Append(Dedent(code.Value)).Append("\n```\n\n");
                    break;
                case XElement { Name.LocalName: "para" } para:
                    builder.Append("\n\n");
                    Append(para, builder, cref);
                    builder.Append("\n\n");
                    break;
                case XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("langword") is { } word:
                    builder.Append('`').Append(word.Value).Append('`');
                    break;
                case XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("cref") is { } target:
                    builder.Append(see.Value.Length > 0 ? cref(target.Value).Replace("`" + Short(target.Value) + "`", "`" + see.Value + "`") : cref(target.Value));
                    break;
                case XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("href") is { } href:
                    builder.Append('[').Append(see.Value.Length > 0 ? see.Value : href.Value).Append("](").Append(href.Value).Append(')');
                    break;
                case XElement { Name.LocalName: "paramref" or "typeparamref" } reference:
                    builder.Append('`').Append((string?)reference.Attribute("name")).Append('`');
                    break;
                case XElement { Name.LocalName: "list" } list:
                    builder.Append('\n');
                    foreach (var item in list.Elements("item"))
                    {
                        builder.Append("\n- ");
                        var term = item.Element("term");
                        var description = item.Element("description");
                        if (term is not null)
                        {
                            var inner = new StringBuilder();
                            Append(term, inner, cref);
                            builder.Append("**").Append(inner.ToString().Trim()).Append("**");
                            if (description is not null) builder.Append(": ");
                        }
                        Append(description ?? item, builder, cref);
                    }
                    builder.Append("\n\n");
                    break;
                case XElement other:
                    Append(other, builder, cref);
                    break;
            }
        }
    }

    // A doc comment's <code> keeps the comment's indentation; drop what every line shares
    static string Dedent(string code)
    {
        var lines = code.Replace("\r\n", "\n").Trim('\n').Split('\n');
        int indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join("\n", lines.Select(l => l.Length >= indent ? l[indent..] : l.TrimStart())).TrimEnd();
    }

    /// <summary>The readable name in a documentation ID: <c>M:A.B.C(System.Int32)</c> is <c>C</c>.</summary>
    public static string Short(string id)
    {
        var name = id.Length > 2 && id[1] == ':' ? id[2..] : id;
        var paren = name.IndexOf('(');
        if (paren >= 0) name = name[..paren];
        name = Regex.Replace(name, @"``?\d+", "");
        var dot = name.LastIndexOf('.');
        name = dot >= 0 ? name[(dot + 1)..] : name;
        return name == "#ctor" ? Short(id[..id.IndexOf(".#ctor", StringComparison.Ordinal)]) : name;
    }
}

/// <summary>One reference page: the entries of one SDK source file.</summary>
sealed record Page(string SourceFile, string RelativePath, bool Generated, List<Entry> Entries, string Text)
{
    const string Todo = "<!-- TODO";

    public static string PathFor(string sourceFile) =>
        Regex.Replace(sourceFile, @"(\.g)?\.cs$", ".md");

    public static Page Render(SdkApi api, string file)
    {
        var entries = api.Entries.Where(e => e.File == file).ToList();
        var generated = file.EndsWith(".g.cs", StringComparison.Ordinal);
        var path = PathFor(file);
        string Link(string id)
        {
            if (api.ByDocumentationId.TryGetValue(id, out var target))
            {
                var href = target.File == file ? "" : Path.GetRelativePath(Path.GetDirectoryName("/" + path) ?? "/", "/" + PathFor(target.File)).Replace('\\', '/');
                return $"[`{Markdown.Short(id)}`]({href}#{target.Anchor})";
            }
            return $"`{Markdown.Short(id)}`";
        }

        var builder = new StringBuilder();
        var platform = SdkApi.IsPlatformFile(file);
        builder.Append("# ").Append(platform ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(file)).Append("\n\n");
        if (generated)
            builder.Append("<!-- Generated by tools/sdk-docs from src/EmeraldExpansion.Sdk/").Append(file).Append(". Do not edit: run `generate`. -->\n\n");
        var ns = entries.First().Symbol is INamedTypeSymbol t ? t.ContainingNamespace.ToDisplayString() : entries.First().Symbol.ContainingNamespace.ToDisplayString();
        if (platform)
            builder.Append("Assembly: `").Append(entries.First().Symbol.ContainingAssembly.Name).Append("`. Namespace: `").Append(ns).Append("`.\n\n");
        else
            builder.Append("Source: `src/EmeraldExpansion.Sdk/").Append(file).Append("`. Namespace: `").Append(ns).Append("`.\n\n");
        if (!generated) builder.Append(Todo).Append(": what this file is for, in a sentence or two. -->\n\n");

        foreach (var entry in entries)
        {
            var isType = entry.Symbol is INamedTypeSymbol;
            builder.Append(isType ? "## `" : "### `").Append(entry.Heading).Append("`\n\n");
            builder.Append("```csharp\n").Append(entry.Signature).Append("\n```\n\n");
            var doc = Markdown.Documentation(entry.Symbol, Link);
            // A primary constructor carries its type's comment; its summary would only repeat the type's.
            var primary = entry.Symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } ctor
                && ctor.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax);
            if (primary) doc = doc with { Summary = "", Remarks = "" };
            // A record's positional property is described by its type's <param>.
            if (entry.Symbol is IPropertySymbol && doc.Summary.Length == 0
                && Markdown.Documentation(entry.Symbol.ContainingType, Link).Parameters.TryGetValue(entry.Symbol.Name, out var described))
                doc = doc with { Summary = described };
            if (doc.Summary.Length > 0) builder.Append(doc.Summary).Append("\n\n");
            else if (primary) { }
            else if (!generated) builder.Append(Todo).Append(": one-line summary. -->\n\n");
            if (doc.Remarks.Length > 0) builder.Append(doc.Remarks).Append("\n\n");
            if (!generated) builder.Append(Todo).Append(": what it does; when it fires or what it triggers; default; warnings; example. Leave out what doesn't apply. -->\n\n");

            var parameters = entry.Symbol switch
            {
                IMethodSymbol m => m.Parameters,
                IPropertySymbol p => p.Parameters,
                INamedTypeSymbol { DelegateInvokeMethod: { } invoke } => invoke.Parameters,
                _ => [],
            };
            if (parameters.Length > 0)
            {
                // A generated page whose source describes none of the parameters lists them without an empty Meaning column
                bool meanings = !generated || parameters.Any(p => doc.Parameters.TryGetValue(p.Name, out var m) && m.Length > 0);
                builder.Append(meanings ? "| Parameter | Type | Meaning |\n|---|---|---|\n" : "| Parameter | Type |\n|---|---|\n");
                foreach (var p in parameters)
                {
                    var meaning = doc.Parameters.TryGetValue(p.Name, out var m) && m.Length > 0 ? m.Replace("\n", " ").Replace("|", "\\|") : generated ? "" : Todo + " -->";
                    builder.Append("| `").Append(p.Name).Append("` | `").Append(p.Type.ToDisplayString(SdkApi.ShortType).Replace("|", "\\|")).Append('`');
                    builder.Append(meanings ? " | " + meaning + " |\n" : " |\n");
                }
                builder.Append('\n');
            }
            if (entry.Symbol is IMethodSymbol { ReturnsVoid: false, MethodKind: not MethodKind.Constructor } && (doc.Returns.Length > 0 || !generated))
            {
                builder.Append("**Returns:** ").Append(doc.Returns.Length > 0 ? doc.Returns : Todo + " -->").Append("\n\n");
            }
            if (entry.Symbol is IPropertySymbol property)
            {
                var signature = SdkApi.Signature(property);
                if (doc.Value.Length > 0) builder.Append("**Value:** ").Append(doc.Value).Append("\n\n");
                builder.Append(signature.Contains(" set;") ? "Read-write.\n\n"
                    : signature.Contains(" init;") ? "Set when the object is created (`init`), read-only after that.\n\n"
                    : "Read-only.\n\n");
            }
            if (doc.Exceptions.Count > 0)
            {
                builder.Append("**Warnings.**");
                foreach (var (exception, when) in doc.Exceptions)
                    builder.Append(" Throws `").Append(exception).Append('`').Append(when.Length > 0 ? ": " + char.ToLowerInvariant(when[0]) + when[1..].TrimEnd('.') + "." : ".");
                builder.Append("\n\n");
            }
            if (doc.Example.Length > 0) builder.Append("**Example:**\n\n").Append(doc.Example.Trim()).Append("\n\n");
            if (entry.Symbol is IFieldSymbol field && !field.ContainingType.TypeKind.Equals(TypeKind.Enum))
                builder.Append(field.IsConst || field.IsReadOnly ? "Read-only.\n\n" : "Read-write.\n\n");
            if (entry.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
            {
                builder.Append("| Value | Number | Meaning |\n|---|---|---|\n");
                foreach (var value in enumType.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
                {
                    var meaning = Markdown.Documentation(value, Link).Summary.Replace("\n", " ").Replace("|", "\\|");
                    builder.Append("| `").Append(value.Name).Append("` | ").Append(value.ConstantValue).Append(" | ")
                        .Append(meaning.Length > 0 ? meaning : generated ? "" : Todo + " -->").Append(" |\n");
                }
                builder.Append('\n');
            }
        }
        var text = builder.ToString().TrimEnd('\n') + "\n";
        return new Page(file, path, generated, entries, text);
    }

    /// <summary>What a hand-written page must still match: every entry's heading and signature, every enum value, no TODO.</summary>
    public static IEnumerable<string> Check(Page page, string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < lines.Length; i++)
        {
            var heading = Regex.Match(lines[i], @"^#{2,3} `(.+)`$");
            if (!heading.Success) continue;
            var j = i + 1;
            while (j < lines.Length && lines[j].Length == 0) j++;
            if (j + 1 < lines.Length && lines[j] == "```csharp") found.TryAdd(heading.Groups[1].Value, lines[j + 1]);
        }
        foreach (var entry in page.Entries)
        {
            if (!found.TryGetValue(entry.Heading, out var signature)) yield return $"{page.RelativePath}: no entry for {entry.Heading}";
            else if (signature != entry.Signature) yield return $"{page.RelativePath}: {entry.Heading} signature is `{signature}`, code has `{entry.Signature}`";
            if (entry.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
                foreach (var value in enumType.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
                    if (!Regex.IsMatch(text, $@"^\| `{Regex.Escape(value.Name)}` \| {Regex.Escape(value.ConstantValue?.ToString() ?? "")} \|", RegexOptions.Multiline))
                        yield return $"{page.RelativePath}: {entry.Heading} has no row for {value.Name} = {value.ConstantValue}";
        }
        foreach (var heading in found.Keys.Except(page.Entries.Select(e => e.Heading)))
            yield return $"{page.RelativePath}: {heading} is not public in the code";
        if (text.Contains(Todo, StringComparison.Ordinal)) yield return $"{page.RelativePath}: still has a TODO";
    }

    const string IndexStart = "<!-- file list: written by tools/sdk-docs -->";
    const string IndexEnd = "<!-- end of file list -->";

    /// <summary>The reference's file list, in source order: a link for each page, and the files that have no public API.</summary>
    public static string Index(SdkApi api, List<Page> pages)
    {
        var builder = new StringBuilder();
        var all = Directory.EnumerateFiles(api.SdkRoot, "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(api.SdkRoot, f).Replace('\\', '/'))
            .Where(f => !f.StartsWith("bin/", StringComparison.Ordinal) && !f.StartsWith("obj/", StringComparison.Ordinal))
            .ToList();
        // Folders first, then root files, each in ordinal order: the order the guides follow too.
        var ordered = all.OrderBy(f => f.Contains('/') ? 0 : 1).ThenBy(f => f, StringComparer.Ordinal).ToList();
        var byFile = pages.ToDictionary(p => p.SourceFile, StringComparer.Ordinal);
        string? folder = null;
        foreach (var file in ordered)
        {
            var slash = file.LastIndexOf('/');
            var current = slash >= 0 ? file[..slash] : "";
            if (current != folder)
            {
                folder = current;
                builder.Append(builder.Length == 0 ? "" : "\n").Append("### ").Append(current.Length > 0 ? current + "/" : "Root").Append("\n\n");
            }
            builder.Append(byFile.TryGetValue(file, out var page)
                ? $"- [{Path.GetFileName(file)}]({page.RelativePath})\n"
                : $"- {Path.GetFileName(file)}: no public API\n");
        }
        return IndexStart + "\n\n" + builder.ToString() + "\n" + IndexEnd;
    }

    /// <summary>The platform reference's type list, by assembly: a link for each type's page.</summary>
    public static string PlatformIndex(List<Page> pages)
    {
        var builder = new StringBuilder();
        foreach (var assembly in pages.Where(p => SdkApi.IsPlatformFile(p.SourceFile))
                     .GroupBy(p => p.Entries.First().Symbol.ContainingAssembly.Name).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            builder.Append(builder.Length == 0 ? "" : "\n").Append("### ").Append(assembly.Key).Append("\n\n");
            foreach (var page in assembly.OrderBy(p => p.SourceFile, StringComparer.Ordinal))
                builder.Append("- [").Append(Path.GetFileNameWithoutExtension(page.SourceFile)).Append("](").Append(Path.GetFileName(page.RelativePath)).Append(")\n");
        }
        return IndexStart + "\n\n" + builder.ToString() + "\n" + IndexEnd;
    }

    public static string ReplaceIndex(string? text, string index, string title = "# API reference")
    {
        if (text is null) return title + "\n\n" + Todo + ": what the reference is and how an entry is laid out. -->\n\n" + index + "\n";
        var start = text.IndexOf(IndexStart, StringComparison.Ordinal);
        var end = text.IndexOf(IndexEnd, StringComparison.Ordinal);
        if (start < 0 || end < start) return text.TrimEnd('\n') + "\n\n" + index + "\n";
        return text[..start] + index + text[(end + IndexEnd.Length)..];
    }
}
