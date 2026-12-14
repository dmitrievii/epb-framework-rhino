namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>
/// H 5058 part-load correction curves at 10 % load bins. Air-cooled curves A-G and water-cooled
/// curves I-VII are kept as source data. Production never reads H 5058-2 validation outputs.
/// </summary>
public static class H5058PartLoadCatalog
{
    public const int BinCount = 10;

    private static readonly IReadOnlyDictionary<string, double[]> AirCooled = new Dictionary<string, double[]>(StringComparer.Ordinal)
    {
        ["A"] = new[] {1.52,1.49,1.45,1.40,1.35,1.29,1.22,1.15,1.08,1.00},
        ["B"] = new[] {1.60,1.75,1.66,1.56,1.42,1.40,1.32,1.21,1.10,1.00},
        ["C"] = new[] {0.95,0.96,1.15,1.29,1.32,1.06,1.09,1.08,1.04,1.00},
        ["D"] = new[] {1.34,1.34,1.34,1.34,1.27,1.23,1.16,1.09,1.02,0.95},
        ["E"] = new[] {0.68,0.73,0.77,0.80,0.86,0.93,0.95,0.97,0.94,0.90},
        ["F"] = new[] {1.52,1.54,1.57,1.69,1.45,1.31,1.21,1.09,1.03,0.95},
        ["G"] = new[] {0.77,1.18,1.42,1.55,1.54,1.46,1.35,1.19,1.06,0.92},
    };

    private static readonly IReadOnlyDictionary<string, double[]> WaterCooled = new Dictionary<string, double[]>(StringComparer.Ordinal)
    {
        ["I"]   = new[] {0.96,0.94,0.92,0.90,0.90,0.90,0.92,0.94,0.96,1.00},
        ["II"]  = new[] {1.14,1.17,1.19,1.20,1.18,1.16,1.13,1.10,1.05,1.00},
        ["III"] = new[] {0.44,0.54,0.62,0.70,0.76,0.82,0.88,0.92,0.96,1.00},
        ["IV"]  = new[] {0.30,0.33,0.43,0.52,0.61,0.70,0.78,0.87,0.93,1.00},
        ["V"]   = new[] {0.45,0.67,0.80,0.91,0.99,1.03,1.05,1.04,1.02,1.00},
        ["VI"]  = new[] {0.50,0.72,0.84,0.93,0.99,1.01,1.03,1.02,1.01,1.00},
        ["VII"] = new[] {0.61,0.88,1.00,1.06,1.06,1.05,1.04,1.03,1.01,1.00},
    };

    public static IReadOnlyList<double> AirCooledCurve(string curve) => Get(AirCooled, curve);
    public static IReadOnlyList<double> WaterCooledCurve(string curve) => Get(WaterCooled, curve);

    public static IReadOnlyList<double> Curve(H5058PartLoadControlKind kind) => kind switch
    {
        H5058PartLoadControlKind.AirCooledA => AirCooledCurve("A"),
        H5058PartLoadControlKind.AirCooledB => AirCooledCurve("B"),
        H5058PartLoadControlKind.AirCooledC => AirCooledCurve("C"),
        H5058PartLoadControlKind.OnOffSingleZoneD => AirCooledCurve("D"),
        H5058PartLoadControlKind.AirCooledE => AirCooledCurve("E"),
        H5058PartLoadControlKind.AirCooledF => AirCooledCurve("F"),
        H5058PartLoadControlKind.AirCooledG => AirCooledCurve("G"),
        H5058PartLoadControlKind.WaterCooledI => WaterCooledCurve("I"),
        H5058PartLoadControlKind.PistonScrollMultistageII => WaterCooledCurve("II"),
        H5058PartLoadControlKind.WaterCooledIII => WaterCooledCurve("III"),
        H5058PartLoadControlKind.WaterCooledIV => WaterCooledCurve("IV"),
        H5058PartLoadControlKind.ScrewSlideSingleStageV => WaterCooledCurve("V"),
        H5058PartLoadControlKind.WaterCooledVI => WaterCooledCurve("VI"),
        H5058PartLoadControlKind.LibrAbsorptionVII => WaterCooledCurve("VII"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), "No normative H 5058 part-load curve is assigned to this control kind."),
    };

    public static double FactorAtBin(H5058PartLoadControlKind kind, int tenPercentBinOneBased)
    {
        if (tenPercentBinOneBased is < 1 or > BinCount) throw new ArgumentOutOfRangeException(nameof(tenPercentBinOneBased));
        return Curve(kind)[tenPercentBinOneBased - 1];
    }

    /// <summary>
    /// Annual mean part-load factor PLVav from the standard 10 %-load-bin hour distribution.
    /// This is intentionally histogram-based: a monthly aggregate cooling demand cannot uniquely reconstruct PLVav.
    /// </summary>
    public static double WeightedMean(H5058PartLoadControlKind kind, IReadOnlyList<double> operatingHoursByTenPercentBin)
    {
        ArgumentNullException.ThrowIfNull(operatingHoursByTenPercentBin);
        if (operatingHoursByTenPercentBin.Count != BinCount) throw new ArgumentException("Exactly ten 10 %-load bins are required.", nameof(operatingHoursByTenPercentBin));
        if (operatingHoursByTenPercentBin.Any(x => !double.IsFinite(x) || x < 0.0)) throw new ArgumentOutOfRangeException(nameof(operatingHoursByTenPercentBin));
        var hours = operatingHoursByTenPercentBin.Sum();
        if (hours <= 0.0) throw new ArgumentOutOfRangeException(nameof(operatingHoursByTenPercentBin), "At least one operating hour is required to determine PLVav.");
        var curve = Curve(kind);
        var weighted = 0.0;
        for (var i = 0; i < BinCount; i++) weighted += operatingHoursByTenPercentBin[i] * curve[i];
        return weighted / hours;
    }

    private static IReadOnlyList<double> Get(IReadOnlyDictionary<string,double[]> table, string curve)
    {
        if (string.IsNullOrWhiteSpace(curve) || !table.TryGetValue(curve.Trim().ToUpperInvariant(), out var values))
            throw new ArgumentOutOfRangeException(nameof(curve));
        return values;
    }
}
