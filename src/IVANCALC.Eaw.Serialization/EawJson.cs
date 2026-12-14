using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;

namespace IVANCALC.Eaw.Serialization;

public static class EawJson
{
    public static JsonSerializerOptions CreateOptions(bool writeIndented = true) => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
        WriteIndented = writeIndented,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.Strict,
        Converters =
        {
            new StringIdentifierJsonConverterFactory(),
            new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumCamelCasePolicy),
        },
    };

    public static string SerializeProject(EawProject project, bool writeIndented = true) =>
        JsonSerializer.Serialize(project, CreateOptions(writeIndented));

    public static EawProject DeserializeProject(string json) =>
        JsonSerializer.Deserialize<EawProject>(json, CreateOptions())
        ?? throw new InvalidDataException("Project JSON is empty.");

    public static string ComputeCanonicalProjectSha256(EawProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return ComputeCanonicalSha256(EawProjectNormalizer.Normalize(project));
    }

    public static string ComputeCanonicalSha256<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, CreateOptions(writeIndented: false));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
