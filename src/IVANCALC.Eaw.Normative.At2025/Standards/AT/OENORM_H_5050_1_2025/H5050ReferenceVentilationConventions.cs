using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Pure H 5050-1:2025 §7.1 conventions used to select the residential reference-ventilation
/// profile. Residential buildings keep their corresponding B 8110-5 residential profile. Only
/// non-residential buildings use the H 5050 BGF mapping (≤1000 m² -> WG_3_9; >1000 m² ->
/// WG_10_PLUS). The distinction is material for EFH because WG_1_2 has nL,hyg=0.28 1/h.
/// </summary>
public static class H5050ReferenceVentilationConventions
{
    public const string InterpretationId = "AT25-X-002";
    public const double ReferenceRoomHeightMetres = 2.6;
    public const double EffectiveVolumeFactor = 0.8;

    /// <summary>H 5050 §7.1 BGF mapping, applicable to NWG only.</summary>
    public static UsageProfileId ResolveNwgReferenceUsageProfile(double conditionedGrossFloorAreaSquareMetres)
    {
        if (!double.IsFinite(conditionedGrossFloorAreaSquareMetres) || conditionedGrossFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(conditionedGrossFloorAreaSquareMetres));
        return conditionedGrossFloorAreaSquareMetres <= 1000.0
            ? new UsageProfileId("WG_3_9")
            : new UsageProfileId("WG_10_PLUS");
    }

    /// <summary>
    /// AT25-X-002: residential buildings retain the corresponding B8110-5 residential usage
    /// profile; only NWG applies the H5050 §7.1 BGF mapping. Multi-zone residential inputs with
    /// conflicting profile families fail visible instead of being silently collapsed.
    /// </summary>
    public static UsageProfileId ResolveReferenceUsageProfile(EawProject physicalProject)
    {
        ArgumentNullException.ThrowIfNull(physicalProject);
        if (physicalProject.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
            return ResolveNwgReferenceUsageProfile(physicalProject.Building.ConditionedGrossFloorAreaSquareMetres);

        var ids = physicalProject.UseZones
            .Select(z => z.UsageProfileId.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (ids.Length != 1)
            throw new InvalidOperationException("H 5050 Eq.(9) residential reference ventilation requires one unambiguous corresponding residential usage-profile family.");
        if (ids[0] is not ("WG_1_2" or "WG_3_9" or "WG_10_PLUS"))
            throw new InvalidOperationException($"H 5050 Eq.(9) residential project uses non-residential profile '{ids[0]}'.");
        return new UsageProfileId(ids[0]);
    }

    public static double ReferenceEffectiveAirVolumeCubicMetres(double conditionedGrossFloorAreaSquareMetres)
    {
        if (!double.IsFinite(conditionedGrossFloorAreaSquareMetres) || conditionedGrossFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(conditionedGrossFloorAreaSquareMetres));
        return conditionedGrossFloorAreaSquareMetres * ReferenceRoomHeightMetres * EffectiveVolumeFactor;
    }
}
