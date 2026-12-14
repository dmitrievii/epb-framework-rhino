using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Serialization;

/// <summary>
/// Serializes all strongly typed identifiers as compact JSON strings. For diagnostic compatibility,
/// the reader also accepts the earlier object shape { "value": "..." }.
/// </summary>
internal sealed class StringIdentifierJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsValueType && typeof(IStringIdentifier).IsAssignableFrom(typeToConvert);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var converterType = typeof(StringIdentifierJsonConverter<>).MakeGenericType(typeToConvert);
        return (JsonConverter)(Activator.CreateInstance(converterType)
            ?? throw new InvalidOperationException($"Could not create identifier converter for {typeToConvert}."));
    }

    private sealed class StringIdentifierJsonConverter<TIdentifier> : JsonConverter<TIdentifier>
        where TIdentifier : struct, IStringIdentifier
    {
        private static readonly ConstructorInfo Constructor = typeof(TIdentifier).GetConstructor(new[] { typeof(string) })
            ?? throw new InvalidOperationException($"Identifier type {typeof(TIdentifier)} requires a public string constructor.");

        public override TIdentifier Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string? value;
            if (reader.TokenType == JsonTokenType.String)
            {
                value = reader.GetString();
            }
            else if (reader.TokenType == JsonTokenType.StartObject)
            {
                using var document = JsonDocument.ParseValue(ref reader);
                var root = document.RootElement;
                if (!root.TryGetProperty("value", out var property) && !root.TryGetProperty("Value", out property))
                    throw new JsonException($"Identifier object for {typeof(TIdentifier).Name} does not contain a value property.");
                value = property.GetString();
            }
            else
            {
                throw new JsonException($"Expected a string identifier for {typeof(TIdentifier).Name}.");
            }

            return (TIdentifier)Constructor.Invoke(new object?[] { value ?? string.Empty });
        }

        public override void Write(Utf8JsonWriter writer, TIdentifier value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }
}
