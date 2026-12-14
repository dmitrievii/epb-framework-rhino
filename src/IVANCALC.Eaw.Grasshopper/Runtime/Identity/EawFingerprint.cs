using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Runtime.Identity;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class EawFingerprint
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=FingerprintWireSchema.CreateResolver(),
        WriteIndented = false,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static string Of(object? value)
    {
        var json = JsonSerializer.Serialize(value, Options);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    // Same canonical JSON options and digest; stream UTF-8 directly into SHA-256.
    public static string OfStreaming(object? value)
    {
        using var sha=SHA256.Create();
        using(var stream=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write,leaveOpen:true))
        {
            JsonSerializer.Serialize(stream,value,Options);
            stream.FlushFinalBlock();
            return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
        }
    }

    public static string Short(object? value) => Of(value)[..16];
}

