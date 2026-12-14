using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

public sealed record EawMassDistributionResolution(
    string Requested,
    Iso52016MassDistributionClass ResolvedClass,
    string Source,
    double TotalArealHeatCapacityJoulesPerSquareMetreKelvin,
    double TotalLayerResistanceSquareMetreKelvinPerWatt,
    int DominantResistanceLayerIndex,
    string DominantResistanceLayerName,
    double DominantResistanceFraction,
    double ExteriorMassFraction,
    double InteriorMassFraction,
    double Confidence,
    string Reason);

/// <summary>
/// Transparent EAW preprocessing for the ISO 52016-1 mass-distribution input. ISO 52016 defines the
/// physical meaning of I/E/IE/D/M but does not prescribe a universal numerical classifier for an
/// arbitrary project layer stack. AUTO therefore remains an explicitly identified EAW preprocessor.
/// Layers are interpreted in the existing authoring order exterior -> interior.
/// </summary>
public static class EawConstructionAuthoringProperties
{
    public const string AutoSource = "AUTO_B13_LAYER_PATTERN";

    public static EawMassDistributionResolution ResolveMassDistribution(EpbOpaqueConstruction construction, string? requested)
    {
        ArgumentNullException.ThrowIfNull(construction);
        var token = string.IsNullOrWhiteSpace(requested) ? "AUTO" : requested.Trim().ToUpperInvariant();
        if (token != "AUTO")
        {
            var manual = token switch
            {
                "I" => Iso52016MassDistributionClass.I,
                "E" => Iso52016MassDistributionClass.E,
                "IE" => Iso52016MassDistributionClass.IE,
                "D" => Iso52016MassDistributionClass.D,
                "M" => Iso52016MassDistributionClass.M,
                _ => throw new ArgumentOutOfRangeException(nameof(requested), requested, "Mass Distribution must be AUTO, I, E, IE, D or M."),
            };
            var metrics = Metrics(construction, requireDynamic: false);
            return new EawMassDistributionResolution(token, manual, "PROJECT_OVERRIDE", metrics.TotalKappa, metrics.TotalR,
                metrics.DominantIndex, metrics.DominantName, metrics.DominantFraction, metrics.ExteriorMassFraction,
                metrics.InteriorMassFraction, 1.0, "Explicit per-construction mass-distribution override.");
        }

        var m = Metrics(construction, requireDynamic: true);
        // A weakly dominant resistance layer is not a defensible insulation separator. Treat the stack as
        // distributed rather than manufacturing a side classification.
        if (m.DominantFraction < 0.60)
            return Auto(m, Iso52016MassDistributionClass.D, 0.60,
                $"No single layer dominates thermal resistance (max R fraction={m.DominantFraction:0.###}); resolved as distributed D.");

        const double bothSidesThreshold = 0.20;
        const double sideDominanceThreshold = 0.70;
        if (m.ExteriorMassFraction >= bothSidesThreshold && m.InteriorMassFraction >= bothSidesThreshold)
            return Auto(m, Iso52016MassDistributionClass.IE, 0.90,
                $"Dominant resistance separates significant mass on both sides (exterior={m.ExteriorMassFraction:0.###}, interior={m.InteriorMassFraction:0.###}).");
        if (m.InteriorMassFraction >= sideDominanceThreshold)
            return Auto(m, Iso52016MassDistributionClass.I, 0.90,
                $"Mass is concentrated on the interior side of the dominant resistance layer (interior={m.InteriorMassFraction:0.###}).");
        if (m.ExteriorMassFraction >= sideDominanceThreshold)
            return Auto(m, Iso52016MassDistributionClass.E, 0.90,
                $"Mass is concentrated on the exterior side of the dominant resistance layer (exterior={m.ExteriorMassFraction:0.###}).");
        return Auto(m, Iso52016MassDistributionClass.D, 0.55,
            $"Layer pattern is not sufficiently side-dominant for I/E/IE (exterior={m.ExteriorMassFraction:0.###}, interior={m.InteriorMassFraction:0.###}); resolved as D.");
    }

    public static (EawSurfaceColourClass Colour, double SolarAbsorptance, string Source) ResolveSurfaceColour(string? requested)
    {
        var token = string.IsNullOrWhiteSpace(requested) ? "INTERMEDIATE" : requested.Trim().ToUpperInvariant();
        return token switch
        {
            "LIGHT" => (EawSurfaceColourClass.Light, 0.30, "PROJECT_CONSTRUCTION_COLOUR"),
            "INTERMEDIATE" or "MEDIUM" or "GREY" or "GRAY" => (EawSurfaceColourClass.Intermediate, 0.60, "PROJECT_CONSTRUCTION_COLOUR"),
            "DARK" => (EawSurfaceColourClass.Dark, 0.90, "PROJECT_CONSTRUCTION_COLOUR"),
            _ => throw new ArgumentOutOfRangeException(nameof(requested), requested, "Surface Colour must be LIGHT, INTERMEDIATE or DARK."),
        };
    }

    private static EawMassDistributionResolution Auto(MassMetrics m, Iso52016MassDistributionClass cls, double confidence, string reason) =>
        new("AUTO", cls, AutoSource, m.TotalKappa, m.TotalR, m.DominantIndex, m.DominantName,
            m.DominantFraction, m.ExteriorMassFraction, m.InteriorMassFraction, confidence, reason);

    private static MassMetrics Metrics(EpbOpaqueConstruction construction, bool requireDynamic)
    {
        construction.Validate();
        if (construction.Layers.Count == 0) throw new InvalidOperationException("Mass-distribution resolution requires at least one construction layer.");

        var rs = new double[construction.Layers.Count];
        var kappas = new double[construction.Layers.Count];
        for (var i = 0; i < construction.Layers.Count; i++)
        {
            var layer = construction.Layers[i];
            switch (layer)
            {
                case EpbMaterialLayer material:
                    rs[i] = material.ThermalProperty.DesignThermalConductivityWattsPerMetreKelvin is { } lambda
                        ? material.ThicknessMetres / lambda
                        : material.ThermalProperty.DesignThermalResistanceSquareMetreKelvinPerWatt ?? 0.0;
                    if (material.DynamicProperty is { } dyn)
                        kappas[i] = material.ThicknessMetres * dyn.DensityKilogramsPerCubicMetre * dyn.SpecificHeatCapacityJoulesPerKilogramKelvin;
                    else if (requireDynamic)
                        throw new InvalidOperationException($"AUTO mass distribution requires density and specific heat for every material layer; missing on '{material.Name}'. Use a manual per-construction override when dynamic product data are unavailable.");
                    break;
                case EpbAirLayer air:
                    // Air layers may separate massive layers but carry no material areal heat capacity.
                    rs[i] = air.ThicknessMetres > 0 ? 0.0 : 0.0;
                    kappas[i] = 0.0;
                    break;
                default:
                    throw new NotSupportedException($"Unsupported construction layer type '{layer.GetType().Name}'.");
            }
        }

        var totalR = rs.Sum();
        if (!(totalR > 0) || !double.IsFinite(totalR)) throw new InvalidOperationException("AUTO mass distribution requires finite positive layer thermal resistance.");
        var totalKappa = kappas.Sum();
        if (requireDynamic && (!(totalKappa > 0) || !double.IsFinite(totalKappa))) throw new InvalidOperationException("AUTO mass distribution requires finite positive areal heat capacity.");
        var dominant = Array.IndexOf(rs, rs.Max());
        var massExcludingSeparator = totalKappa - kappas[dominant];
        // If the dominant resistance layer itself carries most mass, the pattern is inherently distributed.
        var denominator = massExcludingSeparator > 1e-9 ? massExcludingSeparator : totalKappa;
        var exterior = denominator > 0 ? kappas.Take(dominant).Sum() / denominator : 0.0;
        var interior = denominator > 0 ? kappas.Skip(dominant + 1).Sum() / denominator : 0.0;
        var sum = exterior + interior;
        if (sum > 1e-12) { exterior /= sum; interior /= sum; }
        return new MassMetrics(totalKappa, totalR, dominant, construction.Layers[dominant].Name, rs[dominant] / totalR, exterior, interior);
    }

    private sealed record MassMetrics(double TotalKappa, double TotalR, int DominantIndex, string DominantName, double DominantFraction, double ExteriorMassFraction, double InteriorMassFraction);
}
