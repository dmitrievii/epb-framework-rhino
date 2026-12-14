using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>
/// Versioned serialized prepared-project contract. Version 1.5.0 adds the optional dwelling-unit
/// count required by the simplified permanent-shading rule and expands the movable-shading control
/// enumeration with the two manual control classes of B 8110-6-1 Table 18.
/// </summary>
public static class EawProjectSchema
{
    public static SchemaVersion Current { get; } = new("1.5.0");

    public static IReadOnlySet<string> SupportedVersions { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "1.1.0",
        "1.2.0",
        "1.3.0",
        "1.4.0",
        "1.5.0",
    };

    public static bool IsSupported(SchemaVersion version) =>
        !string.IsNullOrWhiteSpace(version.Value) && SupportedVersions.Contains(version.Value);
}
