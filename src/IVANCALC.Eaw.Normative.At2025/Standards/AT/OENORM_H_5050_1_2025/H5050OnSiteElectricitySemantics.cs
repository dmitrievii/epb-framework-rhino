using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>H 5056-1:2025 §16 Eq.(311)-(316) building electricity-generation balance.</summary>
public static class H5050OnSiteElectricitySemantics
{
    public const string ProfileId = "AT2025-H5056-SECTION16-CHP-PV-BUILDING-ELECTRICITY-BALANCE-v1";

    public static H5050OnSiteElectricityMonthAllocation AllocateMonth(
        double buildingElectricityDemandKilowattHours,
        double chpGrossGenerationKilowattHours,
        double photovoltaicGrossGenerationKilowattHours)
    {
        RequireNonNegative(buildingElectricityDemandKilowattHours, nameof(buildingElectricityDemandKilowattHours));
        RequireNonNegative(chpGrossGenerationKilowattHours, nameof(chpGrossGenerationKilowattHours));
        RequireNonNegative(photovoltaicGrossGenerationKilowattHours, nameof(photovoltaicGrossGenerationKilowattHours));
        var produced = chpGrossGenerationKilowattHours + photovoltaicGrossGenerationKilowattHours; // Eq.(316)
        if (!double.IsFinite(produced)) throw new ArgumentOutOfRangeException(nameof(chpGrossGenerationKilowattHours), "Combined production must be finite.");
        var exported = Math.Max(0.0, produced - buildingElectricityDemandKilowattHours);              // Eq.(312)/(313)
        var direct = Math.Min(produced, buildingElectricityDemandKilowattHours);                      // Eq.(311), cancellation-safe
        var componentClosed = exported == 0.0 || buildingElectricityDemandKilowattHours == 0.0 ||
            chpGrossGenerationKilowattHours == 0.0 || photovoltaicGrossGenerationKilowattHours == 0.0;
        double? chpExport = !componentClosed ? null : buildingElectricityDemandKilowattHours == 0.0
            ? chpGrossGenerationKilowattHours : photovoltaicGrossGenerationKilowattHours == 0.0 ? exported : 0.0;
        double? pvExport = !componentClosed ? null : buildingElectricityDemandKilowattHours == 0.0
            ? photovoltaicGrossGenerationKilowattHours : chpGrossGenerationKilowattHours == 0.0 ? exported : 0.0;
        return new(produced, direct, exported, chpExport, pvExport, componentClosed,
            componentClosed
                ? "H 5056-1 Eq.(311)-(316); No surplus exists, all production is exported, or only one technology produces electricity; technology-specific export is uniquely determined."
                : "H 5056-1 Eq.(311)-(316) closes the aggregate CHP+PV surplus only. The standard does not prescribe a technology-priority split of mixed export; component attribution remains source-open.");
    }

    private static void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(name);
    }
}

public sealed record H5050OnSiteElectricityMonthAllocation(
    double GrossProducedKilowattHours,
    double DirectUseKilowattHours,
    double ExportKilowattHours,
    double? ChpExportKilowattHours,
    double? PhotovoltaicExportKilowattHours,
    bool ComponentExportAttributionSourceClosed,
    string SourceNote);

public sealed record H5050OnSiteElectricityAllocationResult(
    MonthlyValues<EnergyKWh> BuildingElectricityDemand,
    MonthlyValues<EnergyKWh> ChpGrossGeneration,
    MonthlyValues<EnergyKWh> PhotovoltaicGrossGeneration,
    MonthlyValues<EnergyKWh> GrossProduced,
    MonthlyValues<EnergyKWh> DirectUse,
    MonthlyValues<EnergyKWh> TechnicalExport,
    MonthlyValues<EnergyKWh>? ChpTechnicalExport,
    MonthlyValues<EnergyKWh>? PhotovoltaicTechnicalExport,
    bool ComponentExportAttributionSourceClosed,
    string SourceProfileId,
    string SourceNote);
