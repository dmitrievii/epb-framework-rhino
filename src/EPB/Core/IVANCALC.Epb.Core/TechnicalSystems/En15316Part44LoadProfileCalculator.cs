using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>
/// EN 15316-4-4:2017 §6.4, one device/time step, Eqs. (1)-(29) and (7a).
/// All powers in kW, energy in kWh, time in h. Q_CHW,gen,out is externally
/// resolved M10-8 useful generation output; no implicit distribution conversion.
/// Separate external EN 15316-5 storage and H5056/H5050 ownership is mandatory.
/// The test-point standby abscissa is not Table 8 data; frozen provenance required.
/// </summary>
public static class En15316Part44LoadProfileCalculator
{
    private static void Require(bool condition, string code, string message)
    {
        if (!condition) throw new InvalidOperationException("EN44-6D2-" + code + ": " + message);
    }
    private static double Interpolate(double x, double x0, double y0, double x1, double y1)
    {
        Require(double.IsFinite(x) && x1 > x0, "I01", "Finite abscissa and distinct ordered test points required");
        return y0 + (y1 - y0) * ((x - x0) / (x1 - x0));
    }
    private static double Nonnegative(double v, string code, string description)
    {
        Require(double.IsFinite(v) && v >= 0, code, description + " must be finite and nonnegative");
        return v;
    }
    private static double? Ratio(double numerator, double denominator) => denominator > 0 ? numerator / denominator : null;

    public static En15316Part44GenerationStep Calculate(En15316Part44FrozenChpContract frozen, En15316Part44DispatchRequest dispatch)
    {
        En15316Part44FrozenChpValidator.ValidateDispatch(frozen, dispatch);
        var a = frozen.Authoring;
        var p0 = a.Chp100Sup0;
        var p1 = a.Chp100Sup100;
        var h = dispatch.StepHours;
        var requested = Nonnegative(dispatch.RequestedUsefulHeatOutputKilowattHours, "001", "M10-8 useful generation output");
        // Eq. (1) is a capacity cap, but an executable calculation cannot misrepresent
        // externally confirmed generated energy as delivered when it was not. Reject
        // the infeasible request and leave unmet heat to the upstream dispatcher.
        Require(requested <= p1.UsefulHeatKilowatts * h + 1e-10, "002", "Useful generation receipt exceeds device maximum; dispatch must settle unmet demand");
        var heatPower = Math.Min(p1.UsefulHeatKilowatts, requested / h); // Eq. (1)
        var standbyHeat = a.StandbyThermalPowerKilowatts!.Value;
        Require(heatPower + 1e-12 >= standbyHeat, "003", "Below-standby interpolation is not defined by EN 15316-4-4");
        Require(h >= 1 && h <= 8760, "004", "Table 11 time-step range 1..8760 h");
        bool low = heatPower <= p0.UsefulHeatKilowatts;
        var x0 = low ? standbyHeat : p0.UsefulHeatKilowatts;
        var x1 = low ? p0.UsefulHeatKilowatts : p1.UsefulHeatKilowatts;
        var electrical = Interpolate(heatPower, x0,
            low ? a.StandbyElectricalOutputKilowatts : p0.ElectricalOutputKilowatts,
            x1, low ? p0.ElectricalOutputKilowatts : p1.ElectricalOutputKilowatts); // (2)/(3)
        var electricalEnergy = electrical * h; // (4)
        double? auxiliaryPower = null;
        double auxiliaryEnergy;
        if (a.AuxiliaryBasis == En15316Part44AuxiliaryBasis.ExplicitInterpolatedPower)
        {
            auxiliaryPower = Interpolate(heatPower, x0,
                low ? a.StandbyAuxiliaryPowerKilowatts : p0.AuxiliaryPowerKilowatts,
                x1, low ? p0.AuxiliaryPowerKilowatts : p1.AuxiliaryPowerKilowatts); // (5)/(6)
            auxiliaryEnergy = auxiliaryPower.Value * h; // (7)
        }
        else
        {
            // (7a) is distinct from (5)-(7): don't invent load-dependent auxiliaries.
            // Source-specific Table 11 condition: positive standby duration >=1 h.
            Require(dispatch.StandbyHours >= 1 && dispatch.StandbyHours <= 8760, "005", "Eq. (7a) needs positive standby duration, 1..8760 h");
            auxiliaryEnergy = a.StandbyAuxiliaryPowerKilowatts * dispatch.StandbyHours;
        }
        var lossStandby = a.StandbyHeatLossKilowatts + a.PermanentPilotHeatInputKilowatts; // (8)
        var inputP0 = p0.UsefulHeatKilowatts / p0.ThermalEfficiency; // (9)
        var inputP1 = p1.UsefulHeatKilowatts / p1.ThermalEfficiency; // (10)
        var rawLossP0 = (1 - p0.ThermalEfficiency - p0.ElectricalEfficiency) * inputP0; // (11)
        var rawLossP1 = (1 - p1.ThermalEfficiency - p1.ElectricalEfficiency) * inputP1; // (12)
        // §6.4.4: interpolate absolute test-point losses, but retain signed algebraic
        // values for audit. Never silently clamp the algebraic test-point equations.
        var lossPower = Interpolate(heatPower, x0,
            low ? lossStandby : Math.Abs(rawLossP0), x1,
            low ? Math.Abs(rawLossP0) : Math.Abs(rawLossP1)); // (13)/(14)
        var lossEnergy = lossPower * h; // (15)
        var recovered = a.Location == En15316Part44Location.INT ? a.StandbyHeatLossKilowatts * h : 0; // (16)/(17)
        var inputPower = heatPower + electrical + lossPower; // (18)
        var inputEnergy = inputPower * h; // (19), routed only to frozen CGN_FUEL (20)-(24)
        // Enforce the first-law closure without including auxiliary electricity in the
        // fuel balance: the standard reports W_gen,aux on a separate electrical bus.
        Require(Math.Abs(inputEnergy - (requested + electricalEnergy + lossEnergy)) <=
                Math.Max(1e-9, 1e-10 * inputEnergy), "006", "EN 15316-4-4 thermal/electrical/fuel closure");
        return new En15316Part44GenerationStep(
            a.GeneratorId, a.Fuel, a.ElectricalBusId, a.PhysicalStorageId,
            dispatch.ClimateScenarioId, dispatch.ControllerReceipt, dispatch.UsefulHeatGenerationOutputReceipt,
            requested, h, heatPower, electrical, electricalEnergy, auxiliaryPower,
            auxiliaryEnergy, lossPower, lossEnergy, recovered, inputPower, inputEnergy,
            Ratio(electricalEnergy,inputEnergy), Ratio(requested,inputEnergy),
            Math.Min(1.0,requested/(p1.UsefulHeatKilowatts*h))*h, // (27)
            Ratio(inputEnergy, requested+electricalEnergy), // (28)
            Ratio(electricalEnergy-auxiliaryEnergy, requested), // (29), may be negative
            low ? "STANDBY_TO_CHP100_SUP0" : "CHP100_SUP0_TO_CHP100_SUP100",
            a.AuxiliaryBasis, rawLossP0, rawLossP1,
            a.UseInformativeAnnexB, a.TestReportReference);
    }
    /// <summary>Conserving aggregation. Reject cross-device, climate, fuel, bus, and storage mixing.</summary>
    public static En15316Part44GenerationTotals Aggregate(IReadOnlyList<En15316Part44GenerationStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        Require(steps.Count > 0, "A01", "At least one settled step required");
        var first = steps[0];
        var distinct = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in steps)
        {
            Require(s.GeneratorId == first.GeneratorId && s.Fuel == first.Fuel &&
                s.ElectricalBusId == first.ElectricalBusId &&
                s.StorageId == first.StorageId && s.ClimateScenarioId == first.ClimateScenarioId,
                "A02", "Cross-device, bus, storage, fuel or climate aggregation forbidden");
            Require(distinct.Add(s.ControllerReceipt + "|" + s.UsefulHeatGenerationOutputReceipt),
                "A03", "Duplicate upstream dispatch receipt");
            Require(double.IsFinite(s.GenerationInputKilowattHours)&&s.GenerationInputKilowattHours>=0,
                "A04", "Invalid generated energy");
        }
        return new En15316Part44GenerationTotals(first.GeneratorId, first.Fuel,
            first.ElectricalBusId, first.StorageId, first.ClimateScenarioId, steps.Count,
            steps.Sum(s=>s.StepHours),steps.Sum(s=>s.UsefulHeatKilowattHours),
            steps.Sum(s=>s.ElectricalOutputKilowattHours),steps.Sum(s=>s.AuxiliaryKilowattHours),
            steps.Sum(s=>s.LossKilowattHours),steps.Sum(s=>s.RecoverableLossKilowattHours),
            steps.Sum(s=>s.GenerationInputKilowattHours));
    }
}

/// <summary>Complete immutable physical CHP output. Electrical output is gross; auxiliary is separate.</summary>
public sealed record En15316Part44GenerationStep(
    string GeneratorId, En15316Part44Fuel Fuel, string ElectricalBusId, string? StorageId,
    string ClimateScenarioId, string ControllerReceipt, string UsefulHeatGenerationOutputReceipt,
    double UsefulHeatKilowattHours, double StepHours,
    double ThermalPowerKilowatts, double ElectricalPowerKilowatts, double ElectricalOutputKilowattHours,
    double? AuxiliaryPowerKilowatts, double AuxiliaryKilowattHours,
    double LossPowerKilowatts, double LossKilowattHours, double RecoverableLossKilowattHours,
    double GenerationInputPowerKilowatts, double GenerationInputKilowattHours,
    double? ElectricalEfficiency, double? ThermalEfficiency,
    double EquivalentFullLoadHours, double? ExpenditureValue, double? PowerToHeatRatio,
    string InterpolationSegment, En15316Part44AuxiliaryBasis AuxiliaryBasis,
    double RawChp100Sup0LossKilowatts, double RawChp100Sup100LossKilowatts,
    bool UsesInformativeAnnexB, string ProductEvidence);

public sealed record En15316Part44GenerationTotals(
    string GeneratorId, En15316Part44Fuel Fuel, string ElectricalBusId, string? StorageId,
    string ClimateScenarioId, int Steps, double Hours, double UsefulHeatKilowattHours,
    double ElectricalOutputKilowattHours, double AuxiliaryKilowattHours,
    double LossKilowattHours, double RecoverableLossKilowattHours,
    double GenerationInputKilowattHours);
