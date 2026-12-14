namespace IVANCALC.Eaw.Grasshopper.Runtime.Identity;

using IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage A persistent System Set identity. An older GH document has only names; its first read
/// deterministically migrates that name to an ID. Subsequent saves persist the ID and renames never
/// change it. Ids do not encode service, preset, or equipment and are not numerical payloads.
/// </summary>
public static class SystemSetIdentity
{
    public const string Default = "SYSTEM_SET_DEFAULT";
    public const int SerializationVersion = 2;

    public static string FromLegacyName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Legacy System Set name is required.", nameof(name));
        if (string.Equals(name, "Default", StringComparison.Ordinal)) return Default;
        var hash = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes("EPB-RHINO-STAGEA-LEGACY-SET:" + name));
        return "LEGACY_" + Convert.ToHexString(hash.AsSpan(0, 12));
    }

    public static string FromSerialized(string? savedId, string legacyName)
        => string.IsNullOrWhiteSpace(savedId) ? FromLegacyName(legacyName) : savedId;

    public static string CreateProjectId() => Guid.NewGuid().ToString("N");
}
