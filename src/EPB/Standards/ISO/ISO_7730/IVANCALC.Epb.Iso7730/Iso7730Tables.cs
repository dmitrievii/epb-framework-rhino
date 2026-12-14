using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace Ivancalc.Epb.Iso7730;

/// <summary>Frozen edition-locked native table lookup. Table content generated from Python v1.0 inventory.</summary>
public static class Iso7730Tables
{
    private static readonly Lazy<JsonDocument> Document = new(() =>
    {
        using var stream = typeof(Iso7730Tables).Assembly.GetManifestResourceStream("Ivancalc.Epb.Iso7730.tables.json")
            ?? throw new InvalidOperationException("Missing embedded ISO 7730 table resource.");
        return JsonDocument.Parse(stream);
    });

    public static JsonElement Get(string tableId, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableId);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!Document.Value.RootElement.TryGetProperty(tableId, out var table))
            throw new ArgumentException($"Unknown ISO 7730 table {tableId}.", nameof(tableId));
        if (!table.TryGetProperty(key, out var row))
            throw new ArgumentException($"Unknown row {key} in ISO 7730 table {tableId}.", nameof(key));
        return row.Clone();
    }
    public static IReadOnlyList<string> TableIds() => Document.Value.RootElement.EnumerateObject().Select(x => x.Name).ToArray();
    public static IReadOnlyList<string> Keys(string tableId)
    {
        if (!Document.Value.RootElement.TryGetProperty(tableId, out var table))
            throw new ArgumentException($"Unknown ISO 7730 table {tableId}.", nameof(tableId));
        return table.EnumerateObject().Select(x => x.Name).ToArray();
    }
}
