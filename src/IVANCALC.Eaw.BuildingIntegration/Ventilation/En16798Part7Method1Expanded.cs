using System.Collections.ObjectModel;
using K = IVANCALC.Eaw.BuildingIntegration.En16798Part7NativeAirflowKernel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// EN 16798-7:2017-12, Method 1 single-zone, actual-airflow physical paths.
/// Formulae (2), (4)-(6), (53)-(59), (62), (65)-(67); the bisection is a software method.
/// This is NOT a multizone/duct-network model, and does not infer national Annex A defaults.
/// </summary>
public static class En16798Part7Method1Expanded
{
    public enum PathCategory { Leakage, VentilationOpening, OpenWindowSegment, MechanicalSupply, MechanicalExtract,
        Combustion, ExternalIndependentlyVerified }

    /// <summary>One aperture (opening or leakage) with an independently sourced physical coefficient and Cp.</summary>
    public sealed record PressurePath(string Id, PathCategory Category, double HeightM,
        double WindCp, double CoefficientM3HPerPaPowN, double Exponent, string Source);

    /// <summary>Window Eq. (53)-(57), evaluated as N+1 segments. Coefficient is for the entire open window.</summary>
    public sealed record WindowPath(string Id, double MidHeightM, double FreeOpeningHeightM,
        int Divisions, double WindCp, double CoefficientM3HPerPaPowN, double Exponent, string Source);

    public sealed record MechanicalPath(string Id, PathCategory Category, double SignedMassKgH, string Source);

    /// <summary>All air properties and coefficients are caller-sourced; weather winds must already be site-corrected.</summary>
    public sealed record Input(string ZoneId, string Scenario, int Hour, double ReferenceDensityKgM3,
        double ReferenceOutdoorTemperatureK, double OutdoorTemperatureK, double ZoneTemperatureK,
        double OutdoorDensityKgM3, double ZoneDensityKgM3, double SiteWindSpeedMS,
        IReadOnlyList<PressurePath> PressurePaths, IReadOnlyList<WindowPath> Windows,
        IReadOnlyList<MechanicalPath> PrescribedPaths, double BracketLowerPa, double BracketUpperPa,
        double MassToleranceKgH, double PressureTolerancePa, int MaxIterations,
        double GravityMS2 = 9.81);

    public sealed record Receipt(string Id, PathCategory Category, double SignedVolumeM3H,
        double SignedMassKgH, string Source);

    public sealed record Result(string ZoneId, string Scenario, int Hour, double ReferencePressurePa,
        double ResidualKgH, int Iterations, IReadOnlyList<Receipt> Receipts,
        double MechanicalSupplyM3H, double MechanicalExtractM3H,
        double UncontrolledOutdoorInflowM3H, double UncontrolledOutdoorOutflowM3H,
        double TotalIncomingMassKgH, double TotalOutgoingMassKgH,
        string Provenance);

    public static double AirDensity(double temperatureK, double referenceTemperatureK, double referenceDensityKgM3)
        => Pos(referenceDensityKgM3, nameof(referenceDensityKgM3)) *
           Pos(referenceTemperatureK, nameof(referenceTemperatureK)) / Pos(temperatureK, nameof(temperatureK));

    public static double CorrectWind(double roughnessSite, double topographySite,
        double roughnessMet, double topographyMet, double windAtMeteorologicalStationMS)
        => Nonneg(roughnessSite, nameof(roughnessSite)) * Nonneg(topographySite, nameof(topographySite)) /
           (Pos(roughnessMet, nameof(roughnessMet)) * Pos(topographyMet, nameof(topographyMet))) *
           Nonneg(windAtMeteorologicalStationMS, nameof(windAtMeteorologicalStationMS));

    // EN 16798-7, Eq. (5)
    public static double ExternalPressure(double rhoReference, double tReferenceK, double tOutdoorK,
        double cpWind, double windSiteMS, double pathHeightM, double gravityMS2 = 9.81)
        => Pos(rhoReference, nameof(rhoReference)) * Pos(tReferenceK, nameof(tReferenceK)) /
           Pos(tOutdoorK, nameof(tOutdoorK)) * (0.5 * Finite(cpWind, nameof(cpWind)) *
           Math.Pow(Nonneg(windSiteMS, nameof(windSiteMS)), 2) -
           Nonneg(pathHeightM, nameof(pathHeightM)) * Pos(gravityMS2, nameof(gravityMS2)));

    // EN 16798-7, Eq. (6)
    public static double InternalPressure(double pZoneReference, double rhoReference, double h,
        double tReferenceK, double tZoneK, double gravityMS2 = 9.81)
        => Finite(pZoneReference, nameof(pZoneReference)) -
           Pos(rhoReference, nameof(rhoReference)) * Nonneg(h, nameof(h)) *
           Pos(gravityMS2, nameof(gravityMS2)) * Pos(tReferenceK, nameof(tReferenceK)) /
           Pos(tZoneK, nameof(tZoneK));

    // Eq. (55)
    public static double WindowSegmentHeight(double midpointM, double freeHeightM, int divisions, int indexOneBased)
    {
        Nonneg(midpointM, nameof(midpointM)); Nonneg(freeHeightM, nameof(freeHeightM));
        if (divisions < 1 || indexOneBased < 1 || indexOneBased > divisions + 1)
            throw new ArgumentOutOfRangeException(nameof(indexOneBased));
        return midpointM - freeHeightM / 2 + freeHeightM / (2 * (divisions + 1d)) +
               freeHeightM / (divisions + 1d) * (indexOneBased - 1);
    }

    // Eq. (54)
    public static double WindowFlowCoefficient(double dischargeCoefficient, double openingAreaM2,
        double referenceDensityKgM3, double exponent)
        => 3600d * Nonneg(dischargeCoefficient, nameof(dischargeCoefficient)) *
           Nonneg(openingAreaM2, nameof(openingAreaM2)) *
           Math.Pow(2d / Pos(referenceDensityKgM3, nameof(referenceDensityKgM3)), Pos(exponent, nameof(exponent)));

    // Eq. (59); equivalent area is in cm²
    public static double OpeningFlowCoefficient(double dischargeCoefficient, double equivalentAreaCm2,
        double referenceDensityKgM3, double referencePressurePa, double exponent)
        => 3600d / 10000d * Nonneg(dischargeCoefficient, nameof(dischargeCoefficient)) *
           Nonneg(equivalentAreaCm2, nameof(equivalentAreaCm2)) *
           Math.Sqrt(2d / Pos(referenceDensityKgM3, nameof(referenceDensityKgM3))) *
           Math.Pow(1d / Pos(referencePressurePa, nameof(referencePressurePa)),
               Pos(exponent, nameof(exponent)) - 0.5d);

    private sealed record EffectivePath(string Id, PathCategory Category, double EquivalentExteriorPa,
        double Coefficient, double Exponent, string Source);

    public static Result Solve(Input input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.ZoneId) || string.IsNullOrWhiteSpace(input.Scenario))
            throw new ArgumentException("Identified zone and scenario are required.");
        if (input.Hour < 0 || input.Hour >= 8784) throw new ArgumentOutOfRangeException(nameof(input.Hour));
        Pos(input.ReferenceDensityKgM3, nameof(input.ReferenceDensityKgM3));
        Pos(input.ReferenceOutdoorTemperatureK, nameof(input.ReferenceOutdoorTemperatureK));
        Pos(input.OutdoorTemperatureK, nameof(input.OutdoorTemperatureK));
        Pos(input.ZoneTemperatureK, nameof(input.ZoneTemperatureK));
        Pos(input.OutdoorDensityKgM3, nameof(input.OutdoorDensityKgM3));
        Pos(input.ZoneDensityKgM3, nameof(input.ZoneDensityKgM3));
        Nonneg(input.SiteWindSpeedMS, nameof(input.SiteWindSpeedMS));
        Pos(input.GravityMS2, nameof(input.GravityMS2));
        ArgumentNullException.ThrowIfNull(input.PressurePaths);
        ArgumentNullException.ThrowIfNull(input.Windows);
        ArgumentNullException.ThrowIfNull(input.PrescribedPaths);
        var paths = new List<EffectivePath>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        double EquivalentExterior(double height, double cp) =>
            ExternalPressure(input.ReferenceDensityKgM3, input.ReferenceOutdoorTemperatureK,
                input.OutdoorTemperatureK, cp, input.SiteWindSpeedMS, height, input.GravityMS2) +
            input.ReferenceDensityKgM3 * height * input.GravityMS2 *
                input.ReferenceOutdoorTemperatureK / input.ZoneTemperatureK;
        foreach (var p in input.PressurePaths)
        {
            ArgumentNullException.ThrowIfNull(p);
            if (p.Category is not (PathCategory.Leakage or PathCategory.VentilationOpening))
                throw new ArgumentException("Only leakage and ventilation-opening categories are valid pressure paths.");
            Id(p.Id, p.Source, ids);
            Nonneg(p.HeightM, nameof(p.HeightM));
            Nonneg(p.CoefficientM3HPerPaPowN, nameof(p.CoefficientM3HPerPaPowN));
            Pos(p.Exponent, nameof(p.Exponent));
            paths.Add(new(p.Id, p.Category, EquivalentExterior(p.HeightM, p.WindCp),
                p.CoefficientM3HPerPaPowN, p.Exponent, p.Source));
        }
        foreach (var w in input.Windows)
        {
            ArgumentNullException.ThrowIfNull(w);
            Id(w.Id, w.Source, ids);
            Nonneg(w.MidHeightM, nameof(w.MidHeightM)); Nonneg(w.FreeOpeningHeightM, nameof(w.FreeOpeningHeightM));
            Nonneg(w.CoefficientM3HPerPaPowN, nameof(w.CoefficientM3HPerPaPowN)); Pos(w.Exponent, nameof(w.Exponent));
            if (w.Divisions < 1 || w.Divisions > 1024) throw new ArgumentOutOfRangeException(nameof(w.Divisions));
            for (var i = 1; i <= w.Divisions + 1; i++)
            {
                var height = WindowSegmentHeight(w.MidHeightM, w.FreeOpeningHeightM, w.Divisions, i);
                if (height < 0) throw new InvalidOperationException("HOLD: window segment below zone floor datum.");
                var id = w.Id + ":segment:" + i;
                Id(id, w.Source, ids);
                paths.Add(new(id, PathCategory.OpenWindowSegment,
                    EquivalentExterior(height, w.WindCp), w.CoefficientM3HPerPaPowN / (w.Divisions + 1d),
                    w.Exponent, w.Source));
            }
        }
        var prescribed = new List<MechanicalPath>();
        foreach (var p in input.PrescribedPaths)
        {
            ArgumentNullException.ThrowIfNull(p);
            Id(p.Id, p.Source, ids); Finite(p.SignedMassKgH, nameof(p.SignedMassKgH));
            if (p.Category == PathCategory.MechanicalSupply && p.SignedMassKgH < 0d ||
                p.Category == PathCategory.MechanicalExtract && p.SignedMassKgH > 0d)
                throw new ArgumentException("Mechanical airflow sign is inconsistent with equipment identity.");
            if (p.Category is not (PathCategory.MechanicalSupply or PathCategory.MechanicalExtract or
                                    PathCategory.Combustion or PathCategory.ExternalIndependentlyVerified))
                throw new ArgumentException("Invalid independent mass-flow category.");
            prescribed.Add(p);
        }
        if (paths.All(p => p.Coefficient == 0))
            throw new InvalidOperationException("HOLD: no pressure-dependent path; reference pressure undetermined.");
        // One physical airflow operator (R15 Stage A), no competing EN/H505x implementation.
        var root = K.Solve(new K.ZoneHourInput(input.ZoneId, input.Hour, input.Scenario,
            input.OutdoorDensityKgM3, input.ZoneDensityKgM3,
            paths.Select(p => new K.LeakagePath(p.Id, p.EquivalentExteriorPa, p.Coefficient, p.Exponent, p.Source)).ToArray(),
            prescribed.Select(p => new K.PrescribedMassPath(p.Id, p.SignedMassKgH,
                p.Category switch
                {
                    PathCategory.MechanicalSupply => K.PrescribedAirflowKind.MechanicalSupply,
                    PathCategory.MechanicalExtract => K.PrescribedAirflowKind.MechanicalExtract,
                    _ => K.PrescribedAirflowKind.OtherExternalMethod
                }, p.Source)).ToArray(), input.BracketLowerPa, input.BracketUpperPa,
            input.MassToleranceKgH, input.PressureTolerancePa, input.MaxIterations));
        var kinds = paths.Select(p => (p.Id, p.Category)).Concat(prescribed.Select(p => (p.Id, p.Category)))
            .ToDictionary(p => p.Id, p => p.Category, StringComparer.Ordinal);
        var receipts = root.Paths.Select(r => new Receipt(r.PathId, kinds[r.PathId],
            r.SignedVolumeFlowM3PerHour, r.SignedMassFlowKgPerHour, r.Source)).ToArray();
        static double SignedTotal(IEnumerable<Receipt> items, bool incoming) => items
            .Where(r => incoming ? r.SignedVolumeM3H > 0 : r.SignedVolumeM3H < 0)
            .Sum(r => incoming ? r.SignedVolumeM3H : -r.SignedVolumeM3H);
        var outdoor = receipts.Where(r => r.Category is PathCategory.Leakage or
            PathCategory.VentilationOpening or PathCategory.OpenWindowSegment).ToArray();
        var mechIn = SignedTotal(receipts.Where(r => r.Category == PathCategory.MechanicalSupply), true);
        var mechOut = SignedTotal(receipts.Where(r => r.Category == PathCategory.MechanicalExtract), false);
        return new Result(input.ZoneId, input.Scenario, input.Hour, root.ReferencePressurePa,
            root.MassBalanceResidualKgPerHour, root.Iterations, new ReadOnlyCollection<Receipt>(receipts),
            mechIn, mechOut, SignedTotal(outdoor, true), SignedTotal(outdoor, false),
            root.TotalIncomingMassKgPerHour, root.TotalOutgoingMassKgPerHour,
            "EN16798-7:2017:METHOD1:EQ2+4-6+53-58+62+65-67:SINGLE_ZONE:PHYSICAL_IDS");
    }

    /// <summary>
    /// Zoned sensible ventilation effect for an ISO 52016 boundary. Thermal source temperature
    /// is applied *only to incoming mass*. Mechanical supply is a separately identified stream;
    /// no heat recovery is applied to infiltration or open-window airflow.
    /// </summary>
    public static SensibleBoundary SeparateSensibleBoundary(Result airflow,
        double outdoorTemperatureC, double zoneTemperatureC,
        double mechanicalSupplyTemperatureC, double specificHeatJPerKgK)
    {
        ArgumentNullException.ThrowIfNull(airflow);
        Finite(outdoorTemperatureC, nameof(outdoorTemperatureC));
        Finite(zoneTemperatureC, nameof(zoneTemperatureC));
        Finite(mechanicalSupplyTemperatureC, nameof(mechanicalSupplyTemperatureC));
        Pos(specificHeatJPerKgK, nameof(specificHeatJPerKgK));
        if (airflow.Receipts.Any(r => r.Category == PathCategory.ExternalIndependentlyVerified && r.SignedMassKgH > 0 ||
                                      r.Category == PathCategory.Combustion && r.SignedMassKgH > 0))
            throw new InvalidOperationException("HOLD: external/combustion inflow temperature or source location is unresolved.");
        var mechanicalMass = airflow.Receipts.Where(r => r.Category == PathCategory.MechanicalSupply && r.SignedMassKgH > 0)
            .Sum(r => r.SignedMassKgH);
        var uncontrolledMass = airflow.Receipts.Where(r => r.Category is PathCategory.Leakage or
            PathCategory.VentilationOpening or PathCategory.OpenWindowSegment)
            .Where(r => r.SignedMassKgH > 0).Sum(r => r.SignedMassKgH);
        return new SensibleBoundary(mechanicalMass, uncontrolledMass,
            mechanicalMass * specificHeatJPerKgK * (mechanicalSupplyTemperatureC - zoneTemperatureC) / 3600,
            uncontrolledMass * specificHeatJPerKgK * (outdoorTemperatureC - zoneTemperatureC) / 3600,
            "SEPARATE_MECHANICAL_SUPPLY_AND_UNCONTROLLED_OUTDOOR_NO_DOUBLE_HR");
    }

    public sealed record SensibleBoundary(double MechanicalIncomingMassKgH, double UncontrolledIncomingMassKgH,
        double MechanicalSensibleWatts, double UncontrolledSensibleWatts, string Provenance)
    {
        public double TotalSensibleWatts => MechanicalSensibleWatts + UncontrolledSensibleWatts;
    }

    private static void Id(string id, string source, HashSet<string> used)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Every airflow path requires a stable physical ID and source.");
        if (!used.Add(id)) throw new InvalidOperationException($"HOLD: duplicate physical airflow path {id}.");
    }
    private static double Finite(double x, string name)
    {
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(name);
        return x;
    }
    private static double Pos(double x, string name)
    {
        Finite(x, name); if (x <= 0) throw new ArgumentOutOfRangeException(name); return x;
    }
    private static double Nonneg(double x, string name)
    {
        Finite(x, name); if (x < 0) throw new ArgumentOutOfRangeException(name); return x;
    }
}
