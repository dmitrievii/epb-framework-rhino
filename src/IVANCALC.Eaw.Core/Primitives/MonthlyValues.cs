using System.Globalization;
using System.Text.Json.Serialization;

namespace IVANCALC.Eaw.Core.Primitives;

/// <summary>
/// Immutable, strongly tagged twelve-month numeric vector. Values are stored without normative rounding.
/// </summary>
public sealed record MonthlyValues<TUnit>
    where TUnit : struct, IMonthlyUnit
{
    public const int MonthCount = 12;

    public double January { get; }
    public double February { get; }
    public double March { get; }
    public double April { get; }
    public double May { get; }
    public double June { get; }
    public double July { get; }
    public double August { get; }
    public double September { get; }
    public double October { get; }
    public double November { get; }
    public double December { get; }

    public MonthlyValues(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var v = values.ToArray();
        if (v.Length != MonthCount)
            throw new ArgumentException($"Exactly {MonthCount} monthly values are required.", nameof(values));
        for (var i = 0; i < v.Length; i++)
            EnsureFinite(v[i], i);
        January=v[0]; February=v[1]; March=v[2]; April=v[3]; May=v[4]; June=v[5];
        July=v[6]; August=v[7]; September=v[8]; October=v[9]; November=v[10]; December=v[11];
    }

    [JsonConstructor]
    public MonthlyValues(
        double january, double february, double march, double april, double may, double june,
        double july, double august, double september, double october, double november, double december)
        : this(new[] { january, february, march, april, may, june, july, august, september, october, november, december }) { }

    public static MonthlyValues<TUnit> Zero { get; } = new(new double[MonthCount]);
    [JsonIgnore] public int Count => MonthCount;
    [JsonIgnore] public string UnitSymbol => TUnit.Symbol;
    [JsonIgnore] public double AnnualSum => Values().Sum();

    public double this[int index] => index switch
    {
        0 => January, 1 => February, 2 => March, 3 => April, 4 => May, 5 => June,
        6 => July, 7 => August, 8 => September, 9 => October, 10 => November, 11 => December,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "Month index must be 0..11."),
    };

    public double this[Month month] => this[(int)month - 1];
    public double[] ToArray() => Values().ToArray();
    public override string ToString() => $"[{string.Join(", ", Values().Select(x => x.ToString("G17", CultureInfo.InvariantCulture)))}] {TUnit.Symbol}";

    private IEnumerable<double> Values()
    {
        yield return January; yield return February; yield return March; yield return April;
        yield return May; yield return June; yield return July; yield return August;
        yield return September; yield return October; yield return November; yield return December;
    }

    private static void EnsureFinite(double value, int index)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, $"Monthly value at index {index} must be finite.");
    }
}
