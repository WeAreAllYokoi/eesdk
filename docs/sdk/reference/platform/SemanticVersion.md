# SemanticVersion

Assembly: `ADMG101.ModApi`. Namespace: `ADMG101.ModApi`.

A version number, such as a mod's version or the ModApi version a game SDK plugin was built against.

## `SemanticVersion`

```csharp
public readonly struct SemanticVersion : IEquatable<SemanticVersion>, IComparable<SemanticVersion>
```

A version written `major.minor.patch`, optionally followed by `-` and a pre-release label, such as `1.4.0` or `0.2.0-beta.1`. Versions order by major, minor and patch; a pre-release orders before the same version without a label, and two labels order by ordinal string comparison.

### `SemanticVersion(int, int, int, string)`

```csharp
public SemanticVersion(int major, int minor, int patch, string prerelease = "")
```

A version from its parts.

| Parameter | Type | Meaning |
|---|---|---|
| `major` | `int` | The major version. |
| `minor` | `int` | The minor version. |
| `patch` | `int` | The patch version. |
| `prerelease` | `string` | The pre-release label, without the `-`, or empty for a release. |

**Warnings.** Throws `ArgumentOutOfRangeException`: a number is negative.

### `SemanticVersion.Parse(string)`

```csharp
public static SemanticVersion Parse(string value)
```

Reads a version from `value`.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `string` | The text, such as `1.4.0`. |

**Returns:** The version.

**Warnings.** Throws `FormatException`: `value` is not a version.

### `SemanticVersion.TryParse(string?, SemanticVersion)`

```csharp
public static bool TryParse(string? value, out SemanticVersion result)
```

Reads a version from `value`, if it holds one.

The text is three numbers of digits only, separated by dots, optionally followed by `-` and a label. Spaces around it are ignored.

| Parameter | Type | Meaning |
|---|---|---|
| `value` | `string?` | The text, or null. |
| `result` | `SemanticVersion` | The version, when it is one; otherwise `0.0.0`. |

**Returns:** `true` if `value` is a version.

### `SemanticVersion.CompareTo(SemanticVersion)`

```csharp
public int CompareTo(SemanticVersion other)
```

Orders this version against another, as the type's summary says.

| Parameter | Type | Meaning |
|---|---|---|
| `other` | `SemanticVersion` | The other version. |

**Returns:** Less than 0 if this one is earlier, 0 if they are equal, more than 0 if it is later.

### `SemanticVersion.Equals(SemanticVersion)`

```csharp
public bool Equals(SemanticVersion other)
```

Whether two versions have the same numbers and label.

| Parameter | Type | Meaning |
|---|---|---|
| `other` | `SemanticVersion` | The other version. |

**Returns:** `true` if they are equal.

### `SemanticVersion.Equals(object?)`

```csharp
public override bool Equals(object? obj)
```

Whether `obj` is an equal version.

| Parameter | Type | Meaning |
|---|---|---|
| `obj` | `object?` | Anything. |

**Returns:** `true` if it is a `SemanticVersion` equal to this one.

### `SemanticVersion.GetHashCode()`

```csharp
public override int GetHashCode()
```

A hash code that equal versions share.

**Returns:** The hash code.

### `SemanticVersion.operator ==(SemanticVersion, SemanticVersion)`

```csharp
public static bool operator ==(SemanticVersion a, SemanticVersion b)
```

Whether two versions are the same.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `SemanticVersion` | One version. |
| `b` | `SemanticVersion` | The other. |

**Returns:** `true` if they are equal.

### `SemanticVersion.operator !=(SemanticVersion, SemanticVersion)`

```csharp
public static bool operator !=(SemanticVersion a, SemanticVersion b)
```

Whether two versions differ.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `SemanticVersion` | One version. |
| `b` | `SemanticVersion` | The other. |

**Returns:** `true` if they differ.

### `SemanticVersion.operator <(SemanticVersion, SemanticVersion)`

```csharp
public static bool operator <(SemanticVersion a, SemanticVersion b)
```

Whether `a` orders before `b`.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `SemanticVersion` | One version. |
| `b` | `SemanticVersion` | The other. |

**Returns:** `true` if `a` is earlier.

### `SemanticVersion.operator >(SemanticVersion, SemanticVersion)`

```csharp
public static bool operator >(SemanticVersion a, SemanticVersion b)
```

Whether `a` orders after `b`.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `SemanticVersion` | One version. |
| `b` | `SemanticVersion` | The other. |

**Returns:** `true` if `a` is later.

### `SemanticVersion.operator <=(SemanticVersion, SemanticVersion)`

```csharp
public static bool operator <=(SemanticVersion a, SemanticVersion b)
```

Whether `a` orders before `b` or is the same version.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `SemanticVersion` | One version. |
| `b` | `SemanticVersion` | The other. |

**Returns:** `true` if `a` is earlier or equal.

### `SemanticVersion.operator >=(SemanticVersion, SemanticVersion)`

```csharp
public static bool operator >=(SemanticVersion a, SemanticVersion b)
```

Whether `a` orders after `b` or is the same version.

| Parameter | Type | Meaning |
|---|---|---|
| `a` | `SemanticVersion` | One version. |
| `b` | `SemanticVersion` | The other. |

**Returns:** `true` if `a` is later or equal.

### `SemanticVersion.ToString()`

```csharp
public override string ToString()
```

The version as text, such as `1.4.0` or `0.2.0-beta.1`.

**Returns:** The version as text, such as `1.4.0` or `0.2.0-beta.1`.

### `SemanticVersion.Major`

```csharp
public int Major { get; }
```

The major version: it changes when the contract breaks.

Read-only.

### `SemanticVersion.Minor`

```csharp
public int Minor { get; }
```

The minor version: it changes when the contract gains something.

Read-only.

### `SemanticVersion.Patch`

```csharp
public int Patch { get; }
```

The patch version: it changes for fixes.

Read-only.

### `SemanticVersion.Prerelease`

```csharp
public string Prerelease { get; }
```

The pre-release label after the `-`, or empty for a release.

Read-only.
