namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage A persistent System Set identity. An older GH document has only names; its first read
/// deterministically migrates that name to an ID. Subsequent saves persist the ID and renames never
/// change it. Ids do not encode service, preset, or equipment and are not numerical payloads.
/// </summary>

/// <summary>Binary-compatible legacy facade for existing EPB Rhino integrations.
/// The domain implementation is the single calculation authority.
/// Keep this name and signature for saved projects and external callers.</summary>
public static class SystemSetIdentityFacade
{
    public const string Default = global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.Default;

    public const int SerializationVersion = global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.SerializationVersion;

    public static string FromLegacyName(string name)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.FromLegacyName(name);

    public static string FromSerialized(string? savedId, string legacyName)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.FromSerialized(savedId, legacyName);

    public static string CreateProjectId()
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.CreateProjectId();
}
