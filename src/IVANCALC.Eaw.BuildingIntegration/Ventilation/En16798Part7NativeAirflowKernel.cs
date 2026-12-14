using System.Collections.ObjectModel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// EN 16798-7:2017-12, Method 1 single-zone pressure/mass-balance subset.
/// The selected leakage-path calculation uses Eq. (62); signed mass conversion
/// uses Eqs. (65)-(66); the closure is Eq. (67). Numerical bisection is a
/// software choice, not a procedure or tolerance mandated by the standard.
/// This contract is deliberately separate from EN 16798-1 REQUIRED airflow.
/// </summary>
public static class En16798Part7NativeAirflowKernel
{
    /// <summary>One physical envelope leakage path; exterior pressure is an explicit input provided by the weather/pressure owner.</summary>
    public sealed record LeakagePath(
        string PathId,
        double ExteriorEquivalentPressurePa,
        double FlowCoefficientM3PerHourPerPaToExponent,
        double FlowExponent,
        string Source);

    /// <summary>
    /// Signed prescribed mass flow from an independent source, e.g. mechanical M5-6.
    /// Such flow is NOT recalculated from a ventilation requirement or from an
    /// overall leakage rate, and MUST NOT be duplicated as a pressure path.
    /// </summary>
    public sealed record PrescribedMassPath(
        string PathId,
        double SignedMassFlowKgPerHour,
        PrescribedAirflowKind Kind,
        string Source);

    public enum PrescribedAirflowKind
    {
        MechanicalSupply,
        MechanicalExtract,
        OtherExternalMethod
    }

    public sealed record ZoneHourInput(
        string ZoneId,
        int HourIndex,
        string ClimateScenarioId,
        double OutdoorAirDensityKgPerM3,
        double IndoorAirDensityKgPerM3,
        IReadOnlyList<LeakagePath> LeakagePaths,
        IReadOnlyList<PrescribedMassPath> PrescribedMassPaths,
        double LowerReferencePressurePa,
        double UpperReferencePressurePa,
        double MassBalanceToleranceKgPerHour,
        double PressureTolerancePa,
        int MaxIterations);

    public sealed record SignedPathReceipt(
        string PathId,
        string Kind,
        double SignedVolumeFlowM3PerHour,
        double SignedMassFlowKgPerHour,
        string Source);

    /// <summary>
    /// No recovery or fan electricity is inferred here. Envelope outdoor-air
    /// inflow is NOT equivalent to mechanical supply and must not be passed
    /// through a mechanical heat-recovery temperature model.
    /// </summary>
    public sealed record ZoneHourResult(
        string ZoneId,
        int HourIndex,
        string ClimateScenarioId,
        double ReferencePressurePa,
        double MassBalanceResidualKgPerHour,
        double MassBalanceToleranceKgPerHour,
        int Iterations,
        bool Converged,
        double EnvelopeOutdoorInflowM3PerHour,
        double EnvelopeOutflowM3PerHour,
        double MechanicalSupplyM3PerHour,
        double MechanicalExtractM3PerHour,
        double TotalIncomingMassKgPerHour,
        double TotalOutgoingMassKgPerHour,
        IReadOnlyList<SignedPathReceipt> Paths,
        string Provenance)
    {
        public bool MassBalanceWithinSpecifiedTolerance => Converged &&
            Math.Abs(MassBalanceResidualKgPerHour) <= MassBalanceToleranceKgPerHour;
    }

    /// <summary>Eq. (62), positive toward the zone; no implicit pressure or exponent defaults.</summary>
    public static double LeakageVolumeFlowM3PerHour(double coefficient, double exteriorMinusZonePressurePa, double exponent)
    {
        Nonnegative(coefficient, nameof(coefficient));
        Finite(exteriorMinusZonePressurePa, nameof(exteriorMinusZonePressurePa));
        Positive(exponent, nameof(exponent));
        return coefficient * Math.Sign(exteriorMinusZonePressurePa) *
               Math.Pow(Math.Abs(exteriorMinusZonePressurePa), exponent);
    }

    /// <summary>Eqs. (65)-(66), densities are caller-sourced physical states, not an inferred Table 11 default.</summary>
    public static double SignedMassFlowKgPerHour(double signedVolumeFlowM3PerHour, double outdoorDensity, double zoneDensity)
    {
        Finite(signedVolumeFlowM3PerHour, nameof(signedVolumeFlowM3PerHour));
        Positive(outdoorDensity, nameof(outdoorDensity));
        Positive(zoneDensity, nameof(zoneDensity));
        return signedVolumeFlowM3PerHour * (signedVolumeFlowM3PerHour >= 0d ? outdoorDensity : zoneDensity);
    }

    /// <summary>Eq. (67): signed mass-balance residual of all distinct physical flow paths.
    /// No flow is inferred from a ventilation requirement.</summary>
    public static double MassBalanceResidualKgH(IEnumerable<double> signedPhysicalMassFlowsKgH)
    {
        ArgumentNullException.ThrowIfNull(signedPhysicalMassFlowsKgH);
        double residual = 0d;
        foreach (var flow in signedPhysicalMassFlowsKgH)
        {
            Finite(flow, nameof(signedPhysicalMassFlowsKgH));
            residual += flow;
        }
        return residual;
    }

    public static ZoneHourResult Solve(ZoneHourInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.ZoneId) || string.IsNullOrWhiteSpace(input.ClimateScenarioId))
            throw new ArgumentException("An identified zone and climate scenario are mandatory.");
        if (input.HourIndex < 0 || input.HourIndex >= 8784)
            throw new ArgumentOutOfRangeException(nameof(input.HourIndex));
        Positive(input.OutdoorAirDensityKgPerM3, nameof(input.OutdoorAirDensityKgPerM3));
        Positive(input.IndoorAirDensityKgPerM3, nameof(input.IndoorAirDensityKgPerM3));
        Finite(input.LowerReferencePressurePa, nameof(input.LowerReferencePressurePa));
        Finite(input.UpperReferencePressurePa, nameof(input.UpperReferencePressurePa));
        if (input.LowerReferencePressurePa >= input.UpperReferencePressurePa)
            throw new ArgumentException("Reference pressure bounds must be increasing.");
        Positive(input.MassBalanceToleranceKgPerHour, nameof(input.MassBalanceToleranceKgPerHour));
        Positive(input.PressureTolerancePa, nameof(input.PressureTolerancePa));
        if (input.MaxIterations <= 0) throw new ArgumentOutOfRangeException(nameof(input.MaxIterations));
        ArgumentNullException.ThrowIfNull(input.LeakagePaths);
        ArgumentNullException.ThrowIfNull(input.PrescribedMassPaths);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in input.LeakagePaths)
        {
            ArgumentNullException.ThrowIfNull(path);
            ValidatePathId(path.PathId, path.Source, ids);
            Finite(path.ExteriorEquivalentPressurePa, nameof(path.ExteriorEquivalentPressurePa));
            Nonnegative(path.FlowCoefficientM3PerHourPerPaToExponent, nameof(path.FlowCoefficientM3PerHourPerPaToExponent));
            Positive(path.FlowExponent, nameof(path.FlowExponent));
        }
        foreach (var path in input.PrescribedMassPaths)
        {
            ArgumentNullException.ThrowIfNull(path);
            ValidatePathId(path.PathId, path.Source, ids);
            Finite(path.SignedMassFlowKgPerHour, nameof(path.SignedMassFlowKgPerHour));
            if (!Enum.IsDefined(path.Kind)) throw new ArgumentOutOfRangeException(nameof(path.Kind));
            if (path.Kind == PrescribedAirflowKind.MechanicalSupply && path.SignedMassFlowKgPerHour < 0d)
                throw new ArgumentException("Mechanical supply must be positive or zero.");
            if (path.Kind == PrescribedAirflowKind.MechanicalExtract && path.SignedMassFlowKgPerHour > 0d)
                throw new ArgumentException("Mechanical extract must be negative or zero.");
        }
        if (!input.LeakagePaths.Any(x => x.FlowCoefficientM3PerHourPerPaToExponent > 0d))
            throw new InvalidOperationException("HOLD: no pressure-dependent path; zone reference pressure is not identifiable by this selected model.");

        IReadOnlyList<SignedPathReceipt> Evaluate(double zonePressure)
        {
            var flows = new List<SignedPathReceipt>(ids.Count);
            foreach (var path in input.LeakagePaths)
            {
                var vol = LeakageVolumeFlowM3PerHour(path.FlowCoefficientM3PerHourPerPaToExponent,
                    path.ExteriorEquivalentPressurePa - zonePressure, path.FlowExponent);
                var mass = SignedMassFlowKgPerHour(vol, input.OutdoorAirDensityKgPerM3, input.IndoorAirDensityKgPerM3);
                Finite(mass, "pressure-path mass flow");
                flows.Add(new SignedPathReceipt(path.PathId, "EN16798_7_EQ62_ENVELOPE_LEAKAGE", vol, mass, path.Source));
            }
            foreach (var path in input.PrescribedMassPaths)
            {
                var mass = path.SignedMassFlowKgPerHour;
                var density = mass >= 0d ? input.OutdoorAirDensityKgPerM3 : input.IndoorAirDensityKgPerM3;
                flows.Add(new SignedPathReceipt(path.PathId, path.Kind.ToString(), mass / density, mass, path.Source));
            }
            return flows;
        }
        static double Residual(IReadOnlyList<SignedPathReceipt> receipts) => MassBalanceResidualKgH(receipts.Select(x => x.SignedMassFlowKgPerHour));

        var lower = input.LowerReferencePressurePa;
        var upper = input.UpperReferencePressurePa;
        var current = Evaluate(lower);
        var rLower = Residual(current);
        if (Math.Abs(rLower) <= input.MassBalanceToleranceKgPerHour)
            return Build(lower, rLower, 0, current, input);
        var upperFlows = Evaluate(upper);
        var rUpper = Residual(upperFlows);
        if (Math.Abs(rUpper) <= input.MassBalanceToleranceKgPerHour)
            return Build(upper, rUpper, 0, upperFlows, input);
        if (Math.Sign(rLower) == Math.Sign(rUpper))
            throw new InvalidOperationException("HOLD: pressure bracket does not contain a mass-balance root.");

        for (var iteration = 1; iteration <= input.MaxIterations; iteration++)
        {
            var mid = lower + (upper - lower) / 2d;
            current = Evaluate(mid);
            var residual = Residual(current);
            if (Math.Abs(residual) <= input.MassBalanceToleranceKgPerHour)
                return Build(mid, residual, iteration, current, input);
            if (Math.Sign(rLower) != Math.Sign(residual))
            {
                upper = mid;
                rUpper = residual;
            }
            else
            {
                lower = mid;
                rLower = residual;
            }
            if (upper - lower <= input.PressureTolerancePa)
                throw new InvalidOperationException("HOLD: pressure interval closed before the mass residual tolerance was met.");
        }
        throw new InvalidOperationException("HOLD: reference pressure did not converge within MaxIterations.");
    }

    private static ZoneHourResult Build(double pressure, double residual, int iterations,
        IReadOnlyList<SignedPathReceipt> paths, ZoneHourInput input)
    {
        var inbound = paths.Where(x => x.SignedMassFlowKgPerHour > 0d).Sum(x => x.SignedMassFlowKgPerHour);
        var outbound = -paths.Where(x => x.SignedMassFlowKgPerHour < 0d).Sum(x => x.SignedMassFlowKgPerHour);
        var envelopeIn = paths.Where(x => x.Kind == "EN16798_7_EQ62_ENVELOPE_LEAKAGE" && x.SignedVolumeFlowM3PerHour > 0d)
            .Sum(x => x.SignedVolumeFlowM3PerHour);
        var envelopeOut = -paths.Where(x => x.Kind == "EN16798_7_EQ62_ENVELOPE_LEAKAGE" && x.SignedVolumeFlowM3PerHour < 0d)
            .Sum(x => x.SignedVolumeFlowM3PerHour);
        var mechanicalIn = paths.Where(x => x.Kind == nameof(PrescribedAirflowKind.MechanicalSupply))
            .Sum(x => x.SignedVolumeFlowM3PerHour);
        var mechanicalOut = -paths.Where(x => x.Kind == nameof(PrescribedAirflowKind.MechanicalExtract))
            .Sum(x => x.SignedVolumeFlowM3PerHour);
        return new ZoneHourResult(input.ZoneId, input.HourIndex, input.ClimateScenarioId, pressure, residual,
            input.MassBalanceToleranceKgPerHour, iterations, true, envelopeIn, envelopeOut, mechanicalIn, mechanicalOut, inbound, outbound,
            new ReadOnlyCollection<SignedPathReceipt>(paths.ToArray()),
            "EN16798-7:2017-12:METHOD1:EQ62+65+66+67:EXPLICIT_BRACKET:NO_AUTO_NATIONAL_DEFAULTS");
    }

    private static void ValidatePathId(string pathId, string source, HashSet<string> ids)
    {
        if (string.IsNullOrWhiteSpace(pathId) || string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("All physical airflow paths require a stable ID and source provenance.");
        if (!ids.Add(pathId)) throw new InvalidOperationException($"Duplicate physical airflow path ID: {pathId}");
    }
    private static void Finite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Value must be finite.");
    }
    private static void Positive(double value, string name)
    {
        Finite(value, name);
        if (value <= 0d) throw new ArgumentOutOfRangeException(name, "Value must be positive.");
    }
    private static void Nonnegative(double value, string name)
    {
        Finite(value, name);
        if (value < 0d) throw new ArgumentOutOfRangeException(name, "Value must be nonnegative.");
    }
}
