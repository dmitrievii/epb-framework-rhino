using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025;

public sealed record NormativeDocumentManifest(string Id, string Edition, string Sha256);
public sealed record NormativeDatasetManifest(string Id, string RuntimeStatus, string Sha256);
public sealed record NormativePackageManifest(string ProfileId, string SchemaVersion, string Release, IReadOnlyList<NormativeDocumentManifest> Documents, IReadOnlyList<NormativeDatasetManifest> Datasets);

public static class At2025NormativeProfile
{
    public static NormativeProfileId Id { get; } = new("AT-OIB6-2025-ONORM-2025-10");

    public static NormativePackageManifest LoadManifest()
    {
        var assembly = typeof(At2025NormativeProfile).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(x => x.EndsWith("normative-package-manifest.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"Missing resource '{resource}'.");
        return JsonSerializer.Deserialize<NormativePackageManifest>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Normative package manifest is empty.");
    }
}
