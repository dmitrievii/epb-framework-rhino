using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Diagnostics;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Two service ratios from the SAME combined reference calculation. This receipt is
/// annual, before PV and conversion, and never an independently selectable physical source.</summary>
public sealed record H5050ReferenceServicePair(
    H5050ReferenceElectricityExpenditureReceipt Heating,
    H5050ReferenceElectricityExpenditureReceipt Dhw)
{
    public double CombinedAllowanceKwh => Heating.AllowableElectricityKwh + Dhw.AllowableElectricityKwh;
    public bool StatutoryAdmission => false;
    public double SelectDirectServiceAllowance(H5050DirectElectricReferencePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.HeatingApplies && !plan.DhwApplies) throw new InvalidOperationException("No direct electric service selected.");
        var result = (plan.HeatingApplies ? Heating.AllowableElectricityKwh : 0) + (plan.DhwApplies ? Dhw.AllowableElectricityKwh : 0);
        if (!double.IsFinite(result)) throw new ArithmeticException("Nonfinite combined allowance.");
        return result;
    }
}

public sealed record H5050ReferenceRequirementBoundary(
    IReadOnlyList<H5050ReferenceEquipmentPlan> Plans,
    H5050ReferenceServicePair? ServiceExpenditure,
    string Status)
{
    public H5050ReferencePlantReceipt? IndependentPlant { get; init; }
    public bool NormativeLimitAvailable => false;
    public bool RequiresDirectElectricityExpenditure => Plans.Any(x => x.DirectHeatingExpenditure || x.DirectDhwExpenditure);

    public static H5050ReferenceRequirementBoundary Evaluate(IReadOnlyList<H5050ReferenceEquipmentPlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        // No independently materialized reference plant receipt currently exists. Actual equipment
        // HEB is not a reference projection. Never read an actual/allowable legacy ledger as one.
        if (plans.Any(p => string.IsNullOrWhiteSpace(p.ZoneId)) || plans.Select(p => p.ZoneId).Distinct(StringComparer.Ordinal).Count() != plans.Count)
            return new(Array.AsReadOnly(plans.ToArray()), null, "REFERENCE_ZONE_OWNERSHIP_HOLD");
        return new(Array.AsReadOnly(plans.ToArray()), null, plans.Count == 0 ? "REFERENCE_EQUIPMENT_MISSING" :
            plans.Any(p => p.DirectHeatingExpenditure || p.DirectDhwExpenditure) ? "REFERENCE_COMBINED_HP_SERVICE_RECEIPT_HOLD" : "REFERENCE_EQUIPMENT_EXECUTION_HOLD");
    }

    /// <summary>Only a separate, source-closed combined air/water reference result may supply the
    /// numerator. The caller must pass the *allowable* useful reference heating demand and
    /// useful DHW demand on the same annual kWh basis, not Q* or actual HWB. No output posting.
    /// Current source gate is intentionally closed pending independent reference materialization.</summary>
    public static H5050ReferenceServicePair CalculatePair(H5050ReferenceEquipmentPlan plan,
        H5056HeatingDhwResult reference, double allowableUsefulHeatingKwh, double usefulDhwKwh)
    {
        ArgumentNullException.ThrowIfNull(plan); ArgumentNullException.ThrowIfNull(reference);
        if (plan.DirectElectricBenchmark is not { Executable: true } ||
            !reference.NormativelyClosed || !reference.CompleteHeatingEnergyDemandCalculated ||
            reference.Diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            throw new InvalidOperationException("EAW-H5050-REF6B: independently source-closed combined reference HP required.");
        if (reference.Zones.Count != 1 || reference.Zones.Any(z => z.GeneratorClassification is not
            { GeneratorKind: H5056GeneratorKind.HeatPump, Fuel: H5056EnergyCarrier.Electricity, HeatPumpSourceSinkFamily: H5056HeatPumpSourceSinkFamily.OutdoorAirToWater }))
            throw new InvalidOperationException("EAW-H5050-REF6B: combined single reference ownership not established.");
        var ledger = reference.Zones.Single().Ledger;
        return CalculatePairArithmetic(allowableUsefulHeatingKwh, usefulDhwKwh,
            ledger.GenerationFinalEnergyElectricityHeating.AnnualSum, ledger.GenerationFinalEnergyElectricityDhw.AnnualSum,
            ledger.AuxiliaryEnergyHeating.AnnualSum, ledger.AuxiliaryEnergyDhw.AnnualSum);
    }

    // Algebraic kernel tests only; does not create source proof or enter an EEB ledger.
    public static H5050ReferenceServicePair CalculatePairArithmetic(double h, double w, double eh, double ew, double ah, double aw) =>
        new(H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,h,eh,ah),
            H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,w,ew,aw));
}
