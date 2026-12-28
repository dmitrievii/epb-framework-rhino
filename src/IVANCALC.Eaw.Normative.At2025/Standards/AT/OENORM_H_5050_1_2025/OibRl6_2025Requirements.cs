using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>OIB-Richtlinie 6:2025 requirement/default service used by H 5050.</summary>
public static class OibRl6_2025Requirements
{
    public const double ResidentialHouseholdElectricityKilowattHoursPerSquareMetreYear = 13.89;
    public const double NonResidentialLightingRequirementFactor = 0.50;
    // OIB-Richtlinie 6, September 2025, §8 (PDF p. 17) and §8.2.6 (PDF p. 19).
    public const double AirWaterReferenceHeatPumpQualityFactor = 0.36;

    public static double AllowableReferenceHeatingDemand(
        BuildingCategory category,
        OibBuildingMeasure measure,
        OibCompliancePath path,
        double characteristicLengthMetres,
        bool requirementsFrom2030 = false)
    {
        if (!double.IsFinite(characteristicLengthMetres) || characteristicLengthMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(characteristicLengthMetres));

        var lc = characteristicLengthMetres;
        var designNew = requirementsFrom2030 ? 8.0 : 9.0;
        if (path == OibCompliancePath.Path1DesignReferenceDemand)
            return measure == OibBuildingMeasure.NewBuilding
                ? designNew * (1.0 + 3.0 / lc)
                : 14.0 * (1.0 + 2.8 / lc);

        return measure == OibBuildingMeasure.NewBuilding
            ? 13.0 * (1.0 + 3.0 / lc)
            : 20.0 * (1.0 + 2.5 / lc);
    }


    /// <summary>
    /// Building-specific allowable reference HWB. H 5050-2 §6.1 requires NWG allowable/benchmark
    /// values to be multiplied by (V/BGF)/3; this is the inverse of the §7.2.7 transform applied to
    /// a computed NWG reference result.
    /// </summary>
    public static double AllowableReferenceHeatingDemandForBuilding(
        BuildingCategory category,
        OibBuildingMeasure measure,
        OibCompliancePath path,
        double characteristicLengthMetres,
        double grossFloorAreaSquareMetres,
        double conditionedGrossVolumeCubicMetres,
        bool requirementsFrom2030 = false)
    {
        var residentialBenchmark = AllowableReferenceHeatingDemand(
            category, measure, path, characteristicLengthMetres, requirementsFrom2030);
        return category == BuildingCategory.NonResidentialBuilding
            ? H5050ReferenceDemandConventions.NormalizeAllowableNwgReferenceHeatingDemand(
                residentialBenchmark, grossFloorAreaSquareMetres, conditionedGrossVolumeCubicMetres)
            : residentialBenchmark;
    }

    public static double AllowableExternalCoolingDemand(OibBuildingMeasure measure) =>
        measure == OibBuildingMeasure.NewBuilding ? 1.0 : 2.0;

    public static double ReferenceCoolingEnergyRatio(OibReferenceCoolingType type) => type switch
    {
        OibReferenceCoolingType.None => 0.0,
        OibReferenceCoolingType.Absorption => 1.5,
        OibReferenceCoolingType.Compression => 0.3,
        OibReferenceCoolingType.Passive => 0.3,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}

public enum OibReferenceCoolingType
{
    None,
    Absorption,
    Compression,
    Passive,
}
