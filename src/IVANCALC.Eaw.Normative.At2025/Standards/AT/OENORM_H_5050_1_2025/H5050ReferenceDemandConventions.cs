using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// H 5050-1:2025 §7.2.7 conventions for the non-residential reference heating-demand state and
/// H 5050-2:2025 §6.1 height transforms used by validation/requirement states.
///
/// The source documents use two intentionally different transforms:
/// - computed NWG reference HWB: multiply by 3 / (V/BGF),
/// - allowable/benchmark HWB: multiply by (V/BGF) / 3.
/// They must never be represented by one generic "height correction" flag.
/// </summary>
public static class H5050ReferenceDemandConventions
{
    public const string NwgReferenceInterpretationId = "AT25-H50-NWG-REF-001";
    public const string NwgValidationOverlayInterpretationId = "AT25-H50-NWG-VAL-001";
    public const double ReferenceStoreyHeightMetres = 3.0;
    public const double NwgValidationLightingGainFraction = 0.50;

    /// <summary>H 5050-1 §7.2.7: BGF &lt; 1000 → WG 3–9; BGF ≥ 1000 → WG 10+.</summary>
    public static UsageProfileId ResolveNwgReferenceUsageProfile(double grossFloorAreaSquareMetres)
    {
        ValidatePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return grossFloorAreaSquareMetres < 1000.0
            ? new UsageProfileId("WG_3_9")
            : new UsageProfileId("WG_10_PLUS");
    }

    /// <summary>
    /// Representative dwelling-unit count used only to materialize the B 8110 residential analogue.
    /// The source family is authoritative; the representative count exists solely because the B 8110
    /// simplified-shading API is expressed through dwelling-unit count. For the WG10+ reference family
    /// we use 11 so the B 8110-6-1 &gt;10 shading branch is selected; exact 10 is a documented cross-standard
    /// nomenclature boundary conflict and is not silently treated as a physical dwelling count.
    /// </summary>
    public static int ResolveRepresentativeDwellingUnits(double grossFloorAreaSquareMetres)
    {
        var profile = ResolveNwgReferenceUsageProfile(grossFloorAreaSquareMetres);
        return profile.Value == "WG_3_9" ? 9 : 11;
    }

    public static double ResolveReferenceHeatingShadingFactor(double grossFloorAreaSquareMetres)
    {
        ValidatePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        return grossFloorAreaSquareMetres < 1000.0 ? 0.50 : 0.40;
    }

    public static double MeanStoreyHeightMetres(double grossFloorAreaSquareMetres, double conditionedGrossVolumeCubicMetres)
    {
        ValidatePositive(grossFloorAreaSquareMetres, nameof(grossFloorAreaSquareMetres));
        ValidatePositive(conditionedGrossVolumeCubicMetres, nameof(conditionedGrossVolumeCubicMetres));
        return conditionedGrossVolumeCubicMetres / grossFloorAreaSquareMetres;
    }

    /// <summary>H 5050-1 §7.2.7 transform for a computed NWG HWBRef result.</summary>
    public static double ComputedReferenceHeatingDemandHeightFactor(
        double grossFloorAreaSquareMetres,
        double conditionedGrossVolumeCubicMetres) =>
        ReferenceStoreyHeightMetres / MeanStoreyHeightMetres(grossFloorAreaSquareMetres, conditionedGrossVolumeCubicMetres);

    /// <summary>H 5050-2 §6.1 transform for allowable/benchmark NWG reference HWB.</summary>
    public static double AllowableBenchmarkHeightFactor(
        double grossFloorAreaSquareMetres,
        double conditionedGrossVolumeCubicMetres) =>
        MeanStoreyHeightMetres(grossFloorAreaSquareMetres, conditionedGrossVolumeCubicMetres) / ReferenceStoreyHeightMetres;

    public static double NormalizeComputedNwgReferenceHeatingDemand(
        double rawKilowattHoursPerSquareMetreYear,
        double grossFloorAreaSquareMetres,
        double conditionedGrossVolumeCubicMetres)
    {
        if (!double.IsFinite(rawKilowattHoursPerSquareMetreYear) || rawKilowattHoursPerSquareMetreYear < 0.0)
            throw new ArgumentOutOfRangeException(nameof(rawKilowattHoursPerSquareMetreYear));
        return rawKilowattHoursPerSquareMetreYear *
               ComputedReferenceHeatingDemandHeightFactor(grossFloorAreaSquareMetres, conditionedGrossVolumeCubicMetres);
    }

    public static double NormalizeAllowableNwgReferenceHeatingDemand(
        double residentialBenchmarkKilowattHoursPerSquareMetreYear,
        double grossFloorAreaSquareMetres,
        double conditionedGrossVolumeCubicMetres)
    {
        if (!double.IsFinite(residentialBenchmarkKilowattHoursPerSquareMetreYear) || residentialBenchmarkKilowattHoursPerSquareMetreYear < 0.0)
            throw new ArgumentOutOfRangeException(nameof(residentialBenchmarkKilowattHoursPerSquareMetreYear));
        return residentialBenchmarkKilowattHoursPerSquareMetreYear *
               AllowableBenchmarkHeightFactor(grossFloorAreaSquareMetres, conditionedGrossVolumeCubicMetres);
    }

    /// <summary>
    /// Creates the calculation view required for an NWG §7.2.7 reference-HWB state. Physical geometry
    /// and envelope properties remain unchanged. Only calculation-category/profile/shading semantics are
    /// replaced by the residential analogue. External lighting and recoverable-DHW transfers are removed
    /// because residential Eq.(63) already contains the normative integrated internal-gain density and
    /// §7.2.5 Qh,Ref,RK is not the recoverable-DHW QRH state.
    /// </summary>
    public static H5050ReferenceDemandView CreateReferenceDemandView(EawProject physicalProject)
    {
        ArgumentNullException.ThrowIfNull(physicalProject);
        var bgf = physicalProject.Building.ConditionedGrossFloorAreaSquareMetres;
        var profile = ResolveNwgReferenceUsageProfile(bgf);
        var fsHeating = ResolveReferenceHeatingShadingFactor(bgf);
        var representativeUnits = ResolveRepresentativeDwellingUnits(bgf);

        if (physicalProject.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding)
        {
            return new H5050ReferenceDemandView(
                physicalProject,
                false,
                physicalProject.UseZones.FirstOrDefault()?.UsageProfileId,
                null,
                1.0,
                1.0,
                NwgReferenceInterpretationId,
                "Residential building: no NWG residential-analogue transform required.");
        }

        var zeroTransfers = physicalProject.ExternalBalanceTransfers.ZoneTransfers
            .Select(x => x with
            {
                RecoverableDomesticHotWaterLosses = MonthlyValues<EnergyKWh>.Zero,
                LightingHeatGains = MonthlyValues<EnergyKWh>.Zero,
                SourceId = x.SourceId + "; H5050 §7.2.7 residential-analogue reference state: external DHW/lighting transfers suppressed"
            })
            .ToArray();

        var calculationProject = physicalProject with
        {
            RegulatoryContext = physicalProject.RegulatoryContext with { BuildingCategory = BuildingCategory.MultiFamilyHouse },
            Building = physicalProject.Building with { NumberOfDwellingUnits = representativeUnits },
            UseZones = physicalProject.UseZones
                .Select(z => z with { UsageProfileId = profile, ProfileOverrides = null, IsCooled = false })
                .ToArray(),
            TransparentElements = physicalProject.TransparentElements
                .Select(w => w with
                {
                    Shading = w.Shading with { FixedShadingFactorHeating = fsHeating }
                })
                .ToArray(),
            ExternalBalanceTransfers = new ExternalBalanceTransfers(zeroTransfers)
        };

        return new H5050ReferenceDemandView(
            calculationProject,
            true,
            profile,
            fsHeating,
            ComputedReferenceHeatingDemandHeightFactor(
                physicalProject.Building.ConditionedGrossFloorAreaSquareMetres,
                physicalProject.Building.ConditionedGrossVolumeCubicMetres),
            AllowableBenchmarkHeightFactor(
                physicalProject.Building.ConditionedGrossFloorAreaSquareMetres,
                physicalProject.Building.ConditionedGrossVolumeCubicMetres),
            NwgReferenceInterpretationId,
            "NWG §7.2.7 heating-only residential analogue. The calculation view disables cooling because the substituted residential heating profile has no cooling setpoint and Qh,Ref,RK is a heating-demand state. Raw monthly Qh,Ref,RK remains un-normalized for B 8110-6-2 comparison; downstream H 5050 HWBRef applies 3/(V/BGF). H 5050-2 allowable benchmark uses the inverse (V/BGF)/3 transform.");
    }

    private static void ValidatePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
            throw new ArgumentOutOfRangeException(name, value, "Value must be finite and positive.");
    }
}

public sealed record H5050ReferenceDemandView(
    EawProject CalculationProject,
    bool IsNwgResidentialAnalogue,
    UsageProfileId? ReferenceUsageProfileId,
    double? ReferenceHeatingShadingFactor,
    double ComputedReferenceHeatingDemandHeightFactor,
    double AllowableBenchmarkHeightFactor,
    string InterpretationId,
    string SourceNote);
