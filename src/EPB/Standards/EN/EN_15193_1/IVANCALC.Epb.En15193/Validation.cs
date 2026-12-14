using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Ivancalc.Epb.En15193;

/// <summary>Validation helpers mirroring the frozen Python input contracts; all numeric inputs must be finite.</summary>
public static class InputGuard
{
    public static double Finite(double v, string n)
    {
        if (!double.IsFinite(v)) throw new ArgumentOutOfRangeException(n, "Value must be finite");
        return v;
    }
    public static double Nonnegative(double v, string n)
    {
        Finite(v, n);
        if (v < 0.0) throw new ArgumentOutOfRangeException(n, "Value must be nonnegative");
        return v;
    }
    public static double Positive(double v, string n)
    {
        Finite(v, n);
        if (v <= 0.0) throw new ArgumentOutOfRangeException(n, "Value must be positive");
        return v;
    }
    public static double Fraction(double v, string n)
    {
        Finite(v, n);
        if (v < 0.0 || v > 1.0) throw new ArgumentOutOfRangeException(n, "Expected [0,1]");
        return v;
    }
    public static double Angle(double v, string n, double min = 0, double max = 90)
    {
        Finite(v, n);
        if (v < min || v > max) throw new ArgumentOutOfRangeException(n, $"Expected [{min}, {max}]");
        return v;
    }
    public static double[] Values(IEnumerable<double> values, string n)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Select(x => Nonnegative(x, n)).ToArray();
    }
    public static void SameLength(params Array[] a)
    {
        if (a.Length > 0 && a.Any(x => x.Length != a[0].Length))
            throw new ArgumentException("Expected sequences of equal length");
    }
    public static void ExactlyTwelve(double[] values)
    {
        if (values.Length != 12) throw new ArgumentException("Expected exactly 12 monthly values");
    }
    public static double NumericTable(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Number) throw new ArgumentException("Unavailable source table cell");
        return Finite(element.GetDouble(), "sourceTableValue");
    }
}

/// <summary>Frozen embedded source tables. No network, Python runtime or mutable national defaults.</summary>
public static class SourceTables
{
    public const string Standard = "ÖNORM EN 15193-1:2021-11-01 / EN 15193-1:2017+A1:2021";
    public const string SourceRelease = "v1.0_final_audit_validated";
    private static readonly Dictionary<string, JsonDocument> Documents = new(StringComparer.Ordinal);
    private static readonly object Sync = new();

    public static JsonElement Root(string file)
    {
        if (file.IndexOfAny(new[] {'/', '\\'}) >= 0 || !file.EndsWith(".json", StringComparison.Ordinal))
            throw new ArgumentException("Invalid embedded source-table filename", nameof(file));
        lock (Sync)
        {
            if (!Documents.TryGetValue(file, out var doc))
            {
                var assembly = typeof(SourceTables).Assembly;
                using var stream = assembly.GetManifestResourceStream("Ivancalc.Epb.En15193.data." + file)
                    ?? throw new InvalidOperationException("Missing source table: " + file);
                doc = JsonDocument.Parse(stream);
                Documents[file] = doc;
            }
            return doc.RootElement;
        }
    }
    public static JsonElement Key(JsonElement element, string key)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(key, out var v))
            throw new ArgumentException("Unlisted source-table key: " + key);
        return v;
    }
    public static double Value(JsonElement obj, string key) => InputGuard.NumericTable(Key(obj, key));
    public static double[] Array(JsonElement array) => array.EnumerateArray().Select(InputGuard.NumericTable).ToArray();
    public static int ExactGridIndex(JsonElement grid, double x)
    {
        InputGuard.Finite(x, nameof(x));
        int index = 0;
        foreach (var v in grid.EnumerateArray())
        {
            if (Math.Abs(v.GetDouble()-x) <= 1e-12) return index;
            index++;
        }
        throw new ArgumentOutOfRangeException(nameof(x), "Not a source-tabulated point");
    }
    public static double InterpolateRoomIndex(JsonElement table, double roomIndex, int upwardFluxPercent, bool capAtFive)
    {
        var grid = Array(Key(table,"room_index_grid"));
        if (!double.IsFinite(roomIndex) || roomIndex < grid[0] || (!capAtFive && roomIndex > grid[^1]))
            throw new ArgumentOutOfRangeException(nameof(roomIndex));
        var rows = Key(table,"rows_by_upward_flux_fraction_percent");
        var values = Array(Key(rows, upwardFluxPercent.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var k = capAtFive ? Math.Min(roomIndex, 5.0) : roomIndex;
        for (int i = 0; i < grid.Length; i++) if (Math.Abs(grid[i] - k) <= 1e-12) return values[i];
        for (int i = 0; i < grid.Length - 1; i++) if (grid[i] < k && k < grid[i+1])
            return values[i]+(k-grid[i])/(grid[i+1]-grid[i])*(values[i+1]-values[i]);
        throw new InvalidOperationException("Interpolation domain not covered");
    }
}
