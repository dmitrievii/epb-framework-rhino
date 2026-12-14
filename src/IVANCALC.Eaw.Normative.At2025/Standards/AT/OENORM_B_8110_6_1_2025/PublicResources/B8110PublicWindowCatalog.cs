namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;

/// <summary>
/// Source-backed public glazing defaults from ÖNORM B 8110-6-1:2025-10, Table 15.
/// H05 is represented only as the printed opal modifier of H01-H04 and never as an independent glazing.
/// </summary>
public sealed record B8110WindowDefault(
    string Id,
    string DisplayName,
    double GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin,
    double SolarEnergyTransmittance,
    double VisibleTransmittance,
    double? SourcePrintedWholeWindowUwWattsPerSquareMetreKelvin,
    string SourceReference)
{
    // Compatibility alias for older internal tests/code. The value is explicitly Ug, never Uw.
    public double ThermalTransmittanceWattsPerSquareMetreKelvin => GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin;
}

public static class B8110PublicWindowCatalog
{
    private const string Source = "ÖNORM B 8110-6-1:2025-10 Table 15";

    private static readonly IReadOnlyDictionary<string, B8110WindowDefault> Rows =
        new Dictionary<string, B8110WindowDefault>(StringComparer.OrdinalIgnoreCase)
        {
            ["A01"] = Row("A01", "Single glazing (existing window)", 5.8, 0.86, 0.91, 5.8),
            ["A02"] = Row("A02", "Box window", 2.8, 0.81, 0.83, 2.5),
            ["A03"] = Row("A03", "Coupled window", 2.8, 0.81, 0.83, 3.0),
            ["A04"] = Row("A04", "Uncoated insulating glazing", 2.9, 0.77, 0.81, 2.9),
            ["A05"] = Row("A05", "Coated insulating glazing", 1.8, 0.76, 0.75, 1.9),
            ["B01"] = Row("B01", "Low-E double glazing", 1.1, 0.65, 0.81, 1.4),
            ["B02"] = Row("B02", "Low-E double glazing, enhanced coating", 1.0, 0.58, 0.78),
            ["B03"] = Row("B03", "Low-E triple glazing", 0.7, 0.46, 0.67),
            ["B04"] = Row("B04", "Low-E triple glazing, krypton", 0.5, 0.46, 0.67),
            ["C01"] = Row("C01", "Absorbing solar-control glazing, grey", 1.2, 0.35, 0.40),
            ["C02"] = Row("C02", "Absorbing solar-control glazing, green", 1.2, 0.38, 0.66),
            ["C03"] = Row("C03", "Absorbing solar-control glazing, light blue", 1.2, 0.43, 0.66),
            ["C04"] = Row("C04", "Absorbing solar-control glazing, dark blue", 1.2, 0.35, 0.52),
            ["D01"] = Row("D01", "Selective solar-control double glazing", 1.2, 0.37, 0.70),
            ["D02"] = Row("D02", "Selective solar-control double glazing, medium g", 1.2, 0.30, 0.47),
            ["D03"] = Row("D03", "Selective solar-control double glazing, low g", 1.2, 0.19, 0.30),
            ["D04"] = Row("D04", "Selective solar-control triple glazing", 0.7, 0.34, 0.64),
            ["D05"] = Row("D05", "Selective solar-control triple glazing, medium g", 0.7, 0.27, 0.43),
            ["D06"] = Row("D06", "Selective solar-control triple glazing, low g", 0.7, 0.20, 0.36),
            ["E01"] = Row("E01", "Vacuum insulating glazing (VIG)", 0.7, 0.59, 0.81),
            ["E02"] = Row("E02", "Hybrid VIG with thermal-insulation glazing", 0.5, 0.45, 0.70),
            ["E03"] = Row("E03", "VIG with solar-control function", 0.7, 0.39, 0.73),
            ["E04"] = Row("E04", "Hybrid VIG with solar-control function", 0.5, 0.31, 0.61),
            ["F01"] = Row("F01", "Flat-roof window, double clear glazing", 1.2, 0.50, 0.68),
            ["F02"] = Row("F02", "Flat-roof window, double opal solar-control glazing", 1.2, 0.20, 0.25),
            ["F03"] = Row("F03", "Flat-roof window, triple clear glazing", 1.0, 0.49, 0.63),
            ["F04"] = Row("F04", "Flat-roof window, double-shell dome", 1.1, 0.40, 0.75),
            ["F05"] = Row("F05", "Flat-roof window, triple-shell dome", 1.0, 0.38, 0.69),
            ["F06"] = Row("F06", "Flat-roof window, multi-shell clear", 0.9, 0.34, 0.63),
            ["F07"] = Row("F07", "Flat-roof window, multi-shell solar-control", 0.9, 0.29, 0.57),
            ["G01"] = Row("G01", "Plastic glazing, double-shell clear", 1.6, 0.56, 0.46),
            ["G02"] = Row("G02", "Plastic glazing, triple-shell clear", 1.4, 0.53, 0.42),
            ["G03"] = Row("G03", "Plastic glazing, four-shell clear", 1.2, 0.53, 0.39),
            ["G04"] = Row("G04", "Plastic glazing, multi-shell clear", 1.1, 0.50, 0.37),
            ["H01"] = Row("H01", "Clear multi-shell skylight H01", 2.7, 0.70, 0.82),
            ["H02"] = Row("H02", "Clear multi-shell skylight H02", 1.8, 0.65, 0.75),
            ["H03"] = Row("H03", "Clear multi-shell skylight H03", 1.5, 0.58, 0.68),
            ["H04"] = Row("H04", "Clear multi-shell skylight H04", 1.1, 0.50, 0.62),
        };

    public static IReadOnlyList<B8110WindowDefault> All => Rows.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();

    public static bool TryResolve(string? id, out B8110WindowDefault value)
    {
        var normalized = (id ?? string.Empty).Trim();
        if (normalized.EndsWith("+H05", StringComparison.OrdinalIgnoreCase))
        {
            var baseId = normalized[..^4];
            if (Rows.TryGetValue(baseId, out var baseRow) && baseId.StartsWith("H", StringComparison.OrdinalIgnoreCase))
            {
                value = baseRow with
                {
                    Id = baseRow.Id + "+H05",
                    DisplayName = baseRow.DisplayName + " + H05 opal correction",
                    SolarEnergyTransmittance = Math.Max(0.0, baseRow.SolarEnergyTransmittance - 0.10),
                    VisibleTransmittance = Math.Max(0.0, baseRow.VisibleTransmittance - 0.07),
                    SourceReference = Source + ", H05 correction",
                };
                return true;
            }
        }
        return Rows.TryGetValue(normalized, out value!);
    }

    private static B8110WindowDefault Row(string id, string name, double ug, double g, double tv, double? sourcePrintedUw = null) =>
        new(id, name, ug, g, tv, sourcePrintedUw, Source);
}
