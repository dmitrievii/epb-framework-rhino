using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso13370;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// R7G R2: genuine monthly SIA/AT building input. No EpbClimateDataset and no hourly
/// weather samples are constructed. Site and reference climate remain separate and typed.
/// The normative site climate supplies the thermal boundary and plane irradiation;
/// the SIA operating schedule supplies the independent calendar-independent weekly averages.
/// </summary>
public sealed record Sia2024AtNormativeMonthlyContext(
    BuildingModelSnapshot BuildingModel,
    EawConstructionAssignment ConstructionContext,
    EawClimateContextDefinition ClimateContext,
    IReadOnlyDictionary<string,EawUseContextDefinition> UseByZoneId,
    EawHourlySystemOwnershipSet SystemOwnership,
    IReadOnlyDictionary<string,EawResolvedZoneOperatingContext> OperatingContextByZoneId,
    EawGroundAuditResult? GroundContext,
    IReadOnlyDictionary<string,EawZoneThermalCapacityResolution> ZoneThermalCapacityByZoneId,
    IReadOnlyList<string> Diagnostics)
{
    public bool MonthlyAtBridgeReady => BuildingModel.IsValid && BuildingModel.Zones.Count>0 &&
        ClimateContext.HasNormativeComparisonPair && ClimateContext.SiteMonthlyAt2025 is not null &&
        ClimateContext.ElevationMetres is { } elevation && double.IsFinite(elevation) &&
        ConstructionContext.Diagnostics.All(x=>!x.StartsWith("ERROR:",StringComparison.Ordinal)) &&
        SystemOwnership.Covers(BuildingModel.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal)) &&
        OperatingContextByZoneId.Count==BuildingModel.Zones.Count &&
        ZoneThermalCapacityByZoneId.Count==BuildingModel.Zones.Count &&
        (!BuildingModel.Boundaries.Any(b=>b.Condition==BoundaryConditionKind.Ground && b.NetOpaqueAreaM2>1e-9) || GroundContext?.IsReady==true) &&
        !Diagnostics.Any(x=>x.StartsWith("ERROR:",StringComparison.Ordinal));
}

public static class Sia2024AtNormativeMonthlyMaterializer
{
    public static Sia2024AtNormativeMonthlyContext Create(
        EawConstructionAssignment construction, EawClimateContextDefinition climate,
        IReadOnlyDictionary<string,EawUseContextDefinition> useByZoneId, EawHourlySystemOwnershipSet systems)
    {
        ArgumentNullException.ThrowIfNull(construction);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(useByZoneId);
        ArgumentNullException.ThrowIfNull(systems);
        if(climate.Mode!=EawClimateModeKind.AtNormative || climate.SiteMonthlyAt2025 is null || !climate.HasNormativeComparisonPair)
            throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: AT_NORMATIVE requires site and reference monthly climate.");
        var raw=construction.BuildingModel ?? throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: construction has no Building Model.");
        var diagnostics=new List<string>();
        var building=EawResolvedEpbModelMaterializer.RecoverGroundContactRegionsFromAnalyticalJunctions(raw,diagnostics);
        if(!ReferenceEquals(building,raw))construction=construction with {BuildingModel=building};
        var zones=building.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(zones.Count==0 || !building.IsValid)diagnostics.Add("ERROR:R7G_R2_BUILDING_INVALID");
        if(!zones.SetEquals(useByZoneId.Keys))diagnostics.Add("ERROR:R7G_R2_SIA_ZONE_OWNERSHIP_INCOMPLETE");
        if(climate.ElevationMetres is not { } elevation || !double.IsFinite(elevation))
            diagnostics.Add("ERROR:R7G_R2_SITE_ELEVATION_UNRESOLVED");
        if(!systems.Covers(zones))diagnostics.Add("ERROR:R7G_R2_SYSTEM_ZONE_OWNERSHIP_INCOMPLETE");
        foreach(var d in construction.Diagnostics.Where(x=>x.StartsWith("ERROR:",StringComparison.Ordinal)))diagnostics.Add(d);
        foreach(var d in systems.Diagnostics.Where(x=>x.StartsWith("ERROR:",StringComparison.Ordinal)))diagnostics.Add(d);
        var contexts=new Dictionary<string,EawResolvedZoneOperatingContext>(StringComparer.Ordinal);
        foreach(var zone in building.Zones)
        {
            if(!useByZoneId.TryGetValue(zone.ZoneId,out var use) || use.Profile is not null || use.OperatingProfile is null ||
               !string.Equals(use.OperatingProfile.Provenance.StandardId,"SIA2024_USER_CODE_PROFILE_LIBRARY",StringComparison.OrdinalIgnoreCase) ||
               !systems.ByZoneId.TryGetValue(zone.ZoneId,out var owner))
            {
                diagnostics.Add("ERROR:R7G_R2_NON_SIA_OR_UNOWNED_ZONE:"+zone.ZoneId);
                continue;
            }
            contexts.Add(zone.ZoneId,new EawResolvedZoneOperatingContext(zone.ZoneId,use,use.OperatingProfile,owner,
                "OPERATIVE",new[]{"SIA source operating schedule; monthly source DaysPerWeek weekday/weekend weighting."}));
        }
        var thermalCapacity=EawResolvedEpbModelMaterializer.ResolveZoneThermalCapacity(building,construction,out var capacityDiagnostics);
        diagnostics.AddRange(capacityDiagnostics);
        EawGroundAuditResult? ground=null;
        if(building.GroundContactRegions.Count>0)
        {
            ground=GroundAuditMaterializer.CalculateFromMonthlySiteClimate(construction,
                climate.SiteMonthlyAt2025.MonthlyOutdoorTemperatureCelsius.ToArray(),
                useByZoneId);
            diagnostics.AddRange(ground.Diagnostics);
        }
        if(building.Boundaries.Any(b=>b.Condition==BoundaryConditionKind.Ground && b.NetOpaqueAreaM2>1e-9) && ground is null)
            diagnostics.Add("ERROR:R7G_R2_GROUND_REGION_MISSING");
        return new(building,construction,climate,new Dictionary<string,EawUseContextDefinition>(useByZoneId,StringComparer.Ordinal),
            systems,contexts,ground,thermalCapacity,diagnostics);
    }

    private static readonly At2025ClimateDataRepository ClimateRepository=new();

    public static IReadOnlyList<double> SitePlaneIrradiation(
        Sia2024AtNormativeMonthlyContext context,double tiltDegrees,double azimuthNorthClockwiseDegrees)
    {
        var site=context.ClimateContext.SiteMonthlyAt2025 ?? throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: site climate missing.");
        if(tiltDegrees>90d) return new double[12]; // Downward-facing: no sky solar gain.
        if(!double.IsFinite(tiltDegrees) || tiltDegrees<0d)
            throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: invalid physical surface tilt.");
        var surface=new SurfaceOrientation(new IVANCALC.Eaw.Core.Primitives.ElementId("R7G-R2-SOLAR"),azimuthNorthClockwiseDegrees,tiltDegrees);
        var repo=ClimateRepository;
        var elevation=context.ClimateContext.ElevationMetres ?? throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: site elevation missing.");
        var monthly=At2025SurfaceIrradiationCalculator.CalculateSite(surface,elevation,
            site.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,repo.TranspositionFactors);
        return monthly.MonthlyIrradiationKWhPerSquareMetre.ToArray();
    }
}
