#!/usr/bin/env python3
"""Writes the SDK's read-only struct views (C#), src/EmeraldExpansion.Sdk/Data/*.g.cs, from a game API descriptor.

  gen_views.py <ADMG-101 checkout>          write the views
  gen_views.py --check <ADMG-101 checkout>  fail if the committed views differ from what it would write

ADMG-101 makes the descriptors (tools/sdk-layout/) and keeps one per build in target-profiles/api-descriptors/. The views come
from the newest, the build the SDK targets.

For every struct of the descriptor it writes <Struct>View.g.cs: a readonly struct over a guest address with one property per
scalar, enum, bool, pointer or bit-field member (PascalCase name, the C declaration in its doc comment), indexed methods for
arrays of those, and nested views for members and arrays of measured structs. ViewFields.g.cs holds one precomputed
FieldAccess per member, bound to the registered build's layout at run time, so a property read is a static field load and a
memory read, and the views carry no offset of their own. Each reader is bound with the API type its property returns
(u8, s16, bool, ptr, struct:Name, ...[] for array elements): a build whose member no longer fits that type (wider, signedness
changed, another kind) leaves the reader unavailable instead of reading it as the old type. ViewFields.ApiTypes lists every
member the views read with its API type, so a mod's field requirements are checked against them.
"""

import json
import re
import sys
from pathlib import Path

DATA = Path(__file__).resolve().parents[2] / "src/EmeraldExpansion.Sdk/Data"
DESCRIPTORS = "target-profiles/api-descriptors/"

RESERVED = {"Address", "StructSize", "ElementAt", "Equals", "GetHashCode", "ToString", "GetType"}
UNSIGNED = {1: "byte", 2: "ushort", 4: "uint", 8: "ulong"}
SIGNED = {1: "sbyte", 2: "short", 4: "int", 8: "long"}
API = {
    "byte": "u8",
    "sbyte": "s8",
    "ushort": "u16",
    "short": "s16",
    "uint": "u32",
    "int": "s32",
    "ulong": "u64",
    "long": "s64",
    "bool": "bool",
}


def pascal(path):
    parts = [p for p in re.split(r"[._]+", path) if p]
    name = "".join(p[0].upper() + p[1:] for p in parts) or "Field"
    return "F" + name if name[0].isdigit() else name


def ident(path):
    return re.sub(r"[^A-Za-z0-9_]", "__", path)


def xml(text):
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def declaration(f):
    t = f["type"]
    if "[" in t:
        i = t.index("[")
        return "%s %s%s" % (t[:i], f["name"], t[i:])
    return "%s %s" % (t, f["name"])


def bits_type(bits, signed):
    for size in (1, 2, 4, 8):
        if bits <= size * 8:
            return (SIGNED if signed else UNSIGNED)[size]
    return None


def scalar(kind, size, signed):
    """(C# type, reader) for a non-bit-field scalar, or None."""
    if kind == "bool":
        return "bool", "ReadBool"
    if kind in ("uint", "pointer") or (kind == "enum" and not signed):
        return UNSIGNED.get(size), "ReadUInt64" if size == 8 else "ReadUInt"
    if kind == "int" or (kind == "enum" and signed):
        return SIGNED.get(size), "ReadInt64" if size == 8 else "ReadInt"
    return None


def member(struct, f, structs):
    """(C# lines, API type) for one member; ([], None) when the view has nothing for it."""
    lines = member_lines(struct, f, structs)
    return lines, (api_type(f, lines[1]) if lines else None)


def api_type(f, line):
    """The type the property returns, in descriptor terms: what the member must still fit in another build."""
    m = re.match(r"public (\w+?)(View)? \{name\}(\()?", line)
    t, is_view = m.group(1), m.group(2)
    suffix = "[]" if f["kind"] == "array" else ""
    if is_view:
        return "struct:%s%s" % (t, suffix)
    if f["kind"] == "pointer" or (f["kind"] == "array" and f["element"]["kind"] == "pointer"):
        return "ptr" + suffix
    return API[t] + suffix


def member_lines(struct, f, structs):
    """C# lines for one member, or [] when the view has nothing for it."""
    field_ref = "ViewFields.%s_%s" % (struct, ident(f["name"]))
    kind = f["kind"]
    signed = bool(f.get("signed")) or kind == "int"
    doc = xml(declaration(f))
    if f.get("aggregate"):
        return []
    if "bitfield" in f:
        bits = f["bitfield"]["bits"]
        if kind == "bool":
            return [
                "/// <summary><c>%s : %d</c>.</summary>" % (doc, bits),
                "public bool {name} => %s.ReadBool(Address);" % field_ref,
            ]
        t = bits_type(bits, signed)
        if t is None or kind not in ("uint", "int", "enum"):
            return []
        reader = ("ReadInt64" if signed else "ReadUInt64") if bits > 32 else ("ReadInt" if signed else "ReadUInt")
        cast = "" if t in ("uint", "int", "ulong", "long") else "(%s)" % t
        return [
            "/// <summary><c>%s : %d</c>.</summary>" % (doc, bits),
            "public %s {name} => %s%s.%s(Address);" % (t, cast, field_ref, reader),
        ]
    if kind == "struct":
        target = f.get("struct")
        if target in structs:
            return [
                "/// <summary><c>%s</c>.</summary>" % doc,
                "public %sView {name} => new(%s.AddressIn(Address));" % (target, field_ref),
            ]
        return []
    if kind == "array":
        e, dims = f["element"], f["dims"]
        if len(dims) not in (1, 2) or 0 in dims:
            return []
        params = "int index" if len(dims) == 1 else "int row, int column"
        args = "index" if len(dims) == 1 else "row, column"
        if e["kind"] == "struct" and e.get("struct") in structs:
            return [
                "/// <summary><c>%s</c>: one element.</summary>" % doc,
                "public %sView {name}(%s) => new(%s.ElementAddress(Address, %s));"
                % (e["struct"], params, field_ref, args),
            ]
        esigned = bool(e.get("signed")) or e["kind"] == "int"
        if e["kind"] == "bool":
            return [
                "/// <summary><c>%s</c>: one element.</summary>" % doc,
                "public bool {name}(%s) => %s.ReadElement(Address, %s) != 0;" % (params, field_ref, args),
            ]
        if e["kind"] not in ("uint", "int", "enum", "pointer") or e["size"] not in (1, 2, 4):
            return []
        t = (SIGNED if esigned else UNSIGNED)[e["size"]]
        reader = "ReadElementInt" if esigned else "ReadElement"
        cast = "" if t in ("uint", "int") else "(%s)" % t
        return [
            "/// <summary><c>%s</c>: one element.</summary>" % doc,
            "public %s {name}(%s) => %s%s.%s(Address, %s);" % (t, params, cast, field_ref, reader, args),
        ]
    s = scalar(kind, f["size"], signed)
    if s is None or s[0] is None:
        return []
    t, reader = s
    cast = "" if t in ("uint", "int", "ulong", "long", "bool") else "(%s)" % t
    note = ", a guest address" if kind == "pointer" else ""
    return [
        "/// <summary><c>%s</c>%s.</summary>" % (doc, note),
        "public %s {name} => %s%s.%s(Address);" % (t, cast, field_ref, reader),
    ]


HEADER = """// <auto-generated>
// Generated by tools/sdk-views/gen_views.py from ADMG-101's {source}. Do not edit.
// </auto-generated>
#nullable enable
"""


def view(name, s, structs, source):
    lines = [
        HEADER.format(source=source),
        "namespace EmeraldExpansion.Sdk.Data;",
        "",
        "/// <summary>",
        "/// A <c>struct %s</c> in game memory, read in place. Offsets and bit positions come from the registered build's layout,"
        % name,
        '/// and reads cost the game no cycles (<see cref="IGuestMemory.Peek{T}"/>), so they work on RAM and ROM only.',
        "/// </summary>",
        '/// <param name="address">Where the struct is.</param>',
        "public readonly struct %sView(uint address) : IEquatable<%sView>" % (name, name),
        "{",
        "    /// <summary>Where the struct is.</summary>",
        "    public uint Address { get; } = address;",
        "",
        "    /// <summary><c>sizeof(struct %s)</c> in the registered build.</summary>" % name,
        '    public static int StructSize => ViewFields.Require(ViewFields.%s, "%s").Size;' % (name, name),
        "",
        '    /// <summary>Element <paramref name="index"/> of an array of these structs that starts at <paramref name="address"/>.</summary>',
        "    public static %sView ElementAt(uint address, int index) => new(ViewFields.Element(address, index, StructSize));"
        % name,
        "",
    ]
    used = set(RESERVED) | {name + "View"}
    for f in s["fields"]:
        body, _ = member(name, f, structs)
        if not body:
            continue
        member_name = pascal(f["name"])
        if member_name in used:
            member_name += "Value"
        n = 2
        while member_name in used:
            member_name = "%s%d" % (pascal(f["name"]), n)
            n += 1
        used.add(member_name)
        lines += ["    " + body[0], "    " + body[1].replace("{name}", member_name), ""]
    lines += [
        "    /// <summary>Whether both views are of the same address.</summary>",
        "    public static bool operator ==(%sView left, %sView right) => left.Address == right.Address;"
        % (name, name),
        "",
        "    /// <summary>Whether the views are of different addresses.</summary>",
        "    public static bool operator !=(%sView left, %sView right) => left.Address != right.Address;"
        % (name, name),
        "",
        "    /// <inheritdoc/>",
        "    public bool Equals(%sView other) => Address == other.Address;" % name,
        "",
        "    /// <inheritdoc/>",
        "    public override bool Equals(object? obj) => obj is %sView other && Equals(other);" % name,
        "",
        "    /// <inheritdoc/>",
        "    public override int GetHashCode() => (int)Address;",
        "",
        "    /// <inheritdoc/>",
        '    public override string ToString() => $"struct %s at 0x{Address:X8}";' % name,
        "}",
    ]
    return "\n".join(lines) + "\n"


def fields_file(layout, source):
    lines = [
        HEADER.format(source=source),
        "using ADMG101.ModApi.Descriptors;",
        "using EmeraldExpansion.Sdk.Layout;",
        "",
        "namespace EmeraldExpansion.Sdk.Data;",
        "",
        "internal static partial class ViewFields",
        "{",
    ]
    binds, apis = [], []
    structs = set(layout["structs"])
    for name, s in layout["structs"].items():
        lines.append("    internal static StructLayout? %s;" % name)
        binds.append('        %s = Struct(layout, "%s");' % (name, name))
        for f in s["fields"]:
            _, api = member(name, f, structs)
            lines.append("    internal static FieldAccess %s_%s = NoLayout;" % (name, ident(f["name"])))
            if api:
                binds.append(
                    '        %s_%s = Field(layout, "%s", "%s", "%s");' % (name, ident(f["name"]), name, f["name"], api)
                )
                apis.append('        ("%s.%s", "%s"),' % (name, f["name"], api))
            else:
                binds.append(
                    '        %s_%s = Field(layout, "%s", "%s", null);' % (name, ident(f["name"]), name, f["name"])
                )
        lines.append("")
    lines += (
        [
            "    /// <summary>Every member a view reads, as <c>Struct.member</c>, with the API type its property returns.</summary>",
            "    internal static readonly (string Field, string ApiType)[] ApiTypes =",
            "    [",
        ]
        + apis
        + [
            "    ];",
            "",
            '    /// <summary>Points every view at <paramref name="layout"/>, or at nothing when it is null.</summary>',
            "    internal static void Bind(SdkLayout? layout)",
            "    {",
        ]
        + binds
        + ["    }", "}"]
    )
    return "\n".join(lines) + "\n"


def views(descriptor):
    """Every generated file of a descriptor: its name and text."""
    layout = json.loads(descriptor.read_text(encoding="utf-8"))
    source = DESCRIPTORS + layout["identity"]["gameId"] + ".json"
    structs = set(layout["structs"])
    files = {name + "View.g.cs": view(name, s, structs, source) for name, s in layout["structs"].items()}
    files["ViewFields.g.cs"] = fields_file(layout, source)
    return files


def write(files):
    for old in DATA.glob("*.g.cs"):
        old.unlink()
    for name, text in files.items():
        (DATA / name).write_text(text, encoding="utf-8", newline="\n")
    print(f"{len(files)} files written to {DATA}")


def check(files, descriptor):
    committed = {path.name: path.read_text(encoding="utf-8") for path in DATA.glob("*.g.cs")}
    stale = sorted(n for n in committed.keys() | files.keys() if committed.get(n) != files.get(n))
    if stale:
        sys.exit(f"These don't match {descriptor.name}: {', '.join(stale)}. Write them again with gen_views.py.")
    print(f"pass: {len(files)} files match {descriptor.name}")


def main():
    arguments = sys.argv[1:]
    checking = "--check" in arguments
    if checking:
        arguments.remove("--check")
    if len(arguments) != 1:
        sys.exit(__doc__)
    descriptors = (Path(arguments[0]) / DESCRIPTORS).glob("emerald-expansion-*-r*.json")
    descriptor = max(descriptors, key=lambda path: int(path.stem.rpartition("-r")[2]))
    if checking:
        check(views(descriptor), descriptor)
    else:
        write(views(descriptor))


if __name__ == "__main__":
    main()
