using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace IVANCALC.Eaw.Core.Serialization;

/// <summary>Frozen serialized property name; CLR names may evolve independently.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class LegacyWireNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>Preserves the original PascalCase and camelCase wire contracts of renamed members.</summary>
public static class LegacyWireNames
{
    public static DefaultJsonTypeInfoResolver CamelCaseResolver()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(typeInfo =>
        {
            foreach (var property in typeInfo.Properties)
                if (property.AttributeProvider is MemberInfo member && member.GetCustomAttribute<LegacyWireNameAttribute>() is { } legacy)
                    property.Name = JsonNamingPolicy.CamelCase.ConvertName(legacy.Name);
        });
        return resolver;
    }

    public static JsonNamingPolicy EnumIdentityPolicy { get; } = new EnumWirePolicy(false);
    public static JsonNamingPolicy EnumCamelCasePolicy { get; } = new EnumWirePolicy(true);
    private sealed class EnumWirePolicy(bool camelCase) : JsonNamingPolicy
    {
        public override string ConvertName(string name)
        {
            if (name == "CompressorAndBoilerRuntimeDiagnostic") name = "Ref5wCompressorAndBoilerDiagnostic";
            return camelCase ? CamelCase.ConvertName(name) : name;
        }
    }
}
