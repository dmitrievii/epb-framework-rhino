using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

public sealed record EawInterzoneAirflowDefinition(
    string FromZoneId,
    string ToZoneId,
    double VolumeFlowCubicMetresPerSecond,
    EpbSourceReference Source)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(FromZoneId) || string.IsNullOrWhiteSpace(ToZoneId) || FromZoneId == ToZoneId)
            throw new ArgumentException("Interzone airflow requires two distinct stable ZoneIds.");
        if (VolumeFlowCubicMetresPerSecond < 0d || !double.IsFinite(VolumeFlowCubicMetresPerSecond))
            throw new ArgumentOutOfRangeException(nameof(VolumeFlowCubicMetresPerSecond));
    }
}

public sealed record EawInterzoneCoupling(
    string PairId,
    string ZoneA,
    string ZoneB,
    IReadOnlyList<string> BoundaryIdsA,
    IReadOnlyList<string> BoundaryIdsB,
    double TransmissionHeatTransferCoefficientWattsPerKelvin,
    double AirflowAToBCubicMetresPerSecond,
    double AirflowBToACubicMetresPerSecond,
    double VentilationHeatTransferCoefficientAToBWattsPerKelvin,
    double VentilationHeatTransferCoefficientBToAWattsPerKelvin,
    string BoundaryConditionMode,
    string AirflowMode,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics)
{
    public bool HasBidirectionalAirflow => AirflowAToBCubicMetresPerSecond > 0d && AirflowBToACubicMetresPerSecond > 0d;
}

public sealed record EawZoneThermalCapacityContribution(
    string BoundaryId,
    EawConstructionRole Role,
    double NetOpaqueAreaSquareMetres,
    double ArealHeatCapacityJoulesPerSquareMetreKelvin,
    double HeatCapacityJoulesPerKelvin)
{
    public double? StaticArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }
    public double? Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }
    public double? InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }
    public string InteriorEffectiveHeatCapacitySource { get; init; } = "UNRESOLVED";
}

/// <summary>
/// Zone effective heat-capacity aggregation for the Austrian monthly route. κ_static=Σρcd remains an
/// audit/material property, κ_m;op remains owned by ISO 52016 hourly opaque nodes, and this record uses
/// κ_int,eff seen from the conditioned-zone side (ISO 13786 detailed, 24 h) for C=Σ(κ_int,eff·A).
/// The public volumetric value is C/V/3600 in Wh/(m³K). A compatibility κ_m;op fallback is explicit
/// in diagnostics when a declared-U construction has no physical dynamic layers.
/// </summary>
public sealed record EawZoneThermalCapacityResolution(
    string ZoneId,
    double ZoneVolumeCubicMetres,
    double OpaqueEffectiveHeatCapacityJoulesPerKelvin,
    double VolumetricHeatCapacityJoulesPerCubicMetreKelvin,
    double VolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
    IReadOnlyList<EawZoneThermalCapacityContribution> Contributions,
    string ValueOwner,
    IReadOnlyList<string> Diagnostics)
{
    public double StaticOpaqueHeatCapacityJoulesPerKelvin { get; init; }
    public double Iso52016OpaqueHeatCapacityJoulesPerKelvin { get; init; }
    public double EffectiveHeatCapacityWattHoursPerKelvin => OpaqueEffectiveHeatCapacityJoulesPerKelvin/3600d;
}

public sealed record EawResolvedEpbModel(
    string ModelId,
    BuildingModelSnapshot BuildingModel,
    EpbClimateDataset Climate,
    IReadOnlyDictionary<string,EawUseContextDefinition> UseByZoneId,
    EawConstructionAssignment ConstructionContext,
    EawGroundAuditResult? GroundContext,
    EawHourlySystemOwnershipSet SystemOwnership,
    IReadOnlyDictionary<string,EawResolvedZoneOperatingContext> OperatingContextByZoneId,
    IReadOnlyList<EawInterzoneCoupling> AnnexDInterfaces,
    IReadOnlyList<string> AnnexDHourlyExecutionOrder,
    IReadOnlyList<string> Diagnostics)
{
    public IReadOnlyDictionary<string,EawZoneThermalCapacityResolution> ZoneThermalCapacityByZoneId { get; init; } = new Dictionary<string,EawZoneThermalCapacityResolution>(StringComparer.Ordinal);
    public bool AnnexDReady => !Diagnostics.Any(x => x.StartsWith("ERROR:ANNEXD_",StringComparison.Ordinal));
    public bool HourlyOwnershipReady => !Diagnostics.Any(x => x.StartsWith("ERROR:USE_",StringComparison.Ordinal) || x.StartsWith("ERROR:SYSTEM_",StringComparison.Ordinal) || x.StartsWith("ERROR:HOURLY_",StringComparison.Ordinal));
    public bool ConstructionReady => !ConstructionContext.Diagnostics.Any(x => x.StartsWith("ERROR:",StringComparison.Ordinal)) && !Diagnostics.Any(x => x.StartsWith("ERROR:THERMAL_BRIDGE_",StringComparison.Ordinal) || x.StartsWith("ERROR:ZONE_THERMAL_CAPACITY_",StringComparison.Ordinal));
    public bool HasGroundBoundaries => BuildingModel.Boundaries.Any(x => x.Condition == BoundaryConditionKind.Ground && x.NetOpaqueAreaM2 > 1e-9);
    public bool GroundReady => !HasGroundBoundaries || (GroundContext is not null && GroundContext.IsReady);
    /// <summary>
    /// True when the physical/use/system payload is sufficient to materialize the AT monthly spine from
    /// an hourly EPW climate. Hourly operating schedules and Annex-D execution topology are deliberately
    /// not prerequisites for this route: they gate ISO 52016/13790 hourly solvers, not B 8110 monthly.
    /// </summary>
    public bool MonthlyAtBridgeReady => BuildingModel.IsValid && BuildingModel.Zones.Count > 0
        && UseByZoneId.Count == BuildingModel.Zones.Count
        && SystemOwnership.Covers(BuildingModel.Zones.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal))
        && ConstructionReady && GroundReady;
    public bool IsResolved => MonthlyAtBridgeReady && OperatingContextByZoneId.Count == BuildingModel.Zones.Count && AnnexDReady && HourlyOwnershipReady;

    /// <summary>
    /// Explain EVERY predicate of MonthlyAtBridgeReady, without changing its fail-closed meaning.
    /// In particular, EPW climate acceptance is not proof that BuildingCreator, equipment, or
    /// ground-contact conditions are valid. These messages are projected into Stage-C Diagnostics.
    /// </summary>
    public IReadOnlyList<string> MonthlyReadinessBlockers
    {
        get
        {
            var blockers = new List<string>();
            if (!BuildingModel.IsValid)
            {
                blockers.Add("BUILDING_MODEL_INVALID: BuildingCreator IsValid=false; inspect Building Model validation, not EPW climate.");
                var modelErrors = BuildingModel.Validation
                    .Where(x => string.Equals(x.Severity.ToString(), "Error", StringComparison.Ordinal))
                    .OrderBy(x => x.EntityId, StringComparer.Ordinal).ThenBy(x => x.Code, StringComparer.Ordinal);
                foreach (var e in modelErrors)
                    blockers.Add($"BUILDING_MODEL_VALIDATION: entity={e.EntityId}; code={e.Code}; {e.Text}");
                if (!modelErrors.Any())
                    blockers.Add("BUILDING_MODEL_VALIDATION_UNREPORTED: BuildingCreator IsValid=false, but there are no Error-severity validation entries. Rebuild/check the upstream Building Model snapshot.");
            }
            if (BuildingModel.Zones.Count == 0)
                blockers.Add("BUILDING_ZONES_EMPTY: Building Model contains no thermal zones.");
            if (UseByZoneId.Count != BuildingModel.Zones.Count)
                blockers.Add($"USE_OWNER_COUNT_MISMATCH: {UseByZoneId.Count} use owners for {BuildingModel.Zones.Count} zones.");
            var zones = BuildingModel.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
            if (!SystemOwnership.Covers(zones))
            {
                foreach (var z in zones.Where(x => !SystemOwnership.ByZoneId.ContainsKey(x)).OrderBy(x => x, StringComparer.Ordinal))
                    blockers.Add($"SYSTEM_OWNER_MISSING: zone={z}.");
                foreach (var z in SystemOwnership.ByZoneId.Keys.Where(x => !zones.Contains(x)).OrderBy(x => x, StringComparer.Ordinal))
                    blockers.Add($"SYSTEM_OWNER_UNKNOWN_ZONE: zone={z}.");
                foreach (var entry in SystemOwnership.ByZoneId.Where(x => !x.Value.IsValid).OrderBy(x => x.Key, StringComparer.Ordinal))
                {
                    var owner = entry.Value;
                    var reason = owner.MechanicalVentilationInstalled && owner.MechanicalOutdoorAirflowCubicMetresPerSecond is not > 0d
                        ? "MECHANICAL_DESIGN_AIRFLOW_MISSING_OR_NONPOSITIVE"
                        : owner.CapacityMode == EawHvacCapacityMode.InstalledCapacity && owner.HeatingSystemInstalled && owner.MaximumHeatingPowerWatts is null
                        ? "INSTALLED_HEATING_CAPACITY_MISSING"
                        : owner.CapacityMode == EawHvacCapacityMode.InstalledCapacity && owner.CoolingSystemInstalled && owner.MaximumCoolingPowerWatts is null
                        ? "INSTALLED_COOLING_CAPACITY_MISSING"
                        : "INVALID_HOURLY_SYSTEM_CONFIGURATION";
                    blockers.Add($"SYSTEM_OWNER_INVALID: zone={entry.Key}; {reason}. See Zone Manager / Systems configuration.");
                }
                foreach (var d in SystemOwnership.Diagnostics.Where(x => x.StartsWith("ERROR:", StringComparison.Ordinal)))
                    blockers.Add("SYSTEM_OWNER_DIAGNOSTIC: " + d);
            }
            if (!ConstructionReady)
            {
                blockers.Add("CONSTRUCTION_NOT_READY: construction or thermal-capacity/thermal-bridge resolution failed.");
                foreach (var d in ConstructionContext.Diagnostics.Where(x => x.StartsWith("ERROR:", StringComparison.Ordinal)))
                    blockers.Add("CONSTRUCTION_DIAGNOSTIC: " + d);
                foreach (var d in Diagnostics.Where(x => x.StartsWith("ERROR:THERMAL_BRIDGE_", StringComparison.Ordinal)
                    || x.StartsWith("ERROR:ZONE_THERMAL_CAPACITY_", StringComparison.Ordinal)))
                    blockers.Add("CONSTRUCTION_DIAGNOSTIC: " + d);
            }
            if (!GroundReady)
            {
                blockers.Add("GROUND_NOT_READY: analytical ground-contact context is missing or not ready for EPW monthly aggregation.");
                if (GroundContext is null)
                    blockers.Add("GROUND_CONTEXT_MISSING: inspect GroundContactRegions and analytical floor perimeter in Building Model.");
                else
                {
                    foreach (var g in GroundContext.Cases.Where(x => !x.BoundaryConditions.Ready))
                        blockers.Add($"GROUND_REGION_BOUNDARY_PENDING: region={g.Region.GroundContactRegionId}; {string.Join("; ", g.BoundaryConditions.Diagnostics)}");
                    foreach (var d in GroundContext.Diagnostics.Where(x => x.StartsWith("ERROR:", StringComparison.Ordinal)))
                        blockers.Add("GROUND_DIAGNOSTIC: " + d);
                    if (GroundContext.Cases.Count == 0)
                        blockers.Add("GROUND_CASES_EMPTY: no ISO 13370 cases were materialized.");
                }
            }
            return blockers.Distinct(StringComparer.Ordinal).ToArray();
        }
    }
    public string Report => string.Join(Environment.NewLine,new[]
    {
        $"Resolved EPB Model: {ModelId}",
        $"Zones: {BuildingModel.Zones.Count}",
        $"Use owners: {UseByZoneId.Count}",
        $"System owners: {SystemOwnership.ByZoneId.Count}",
        $"Hourly operating contexts: {OperatingContextByZoneId.Count}",
        $"Ground context: {(!HasGroundBoundaries?"not applicable":GroundContext is null?"missing":GroundContext.IsReady?"ready":"not ready")}",
        $"Zone thermal-capacity aggregates: {ZoneThermalCapacityByZoneId.Count}",
        $"Annex-D interfaces: {AnnexDInterfaces.Count}",
        $"Annex-D order: {string.Join(" -> ",AnnexDHourlyExecutionOrder)}",
        $"Status: {(IsResolved?"RESOLVED":"NOT RESOLVED")}",
    }.Concat(MonthlyReadinessBlockers.Select(x => "Monthly readiness blocker: " + x)).Concat(OperatingContextByZoneId.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>$"Operating {x.Key}: use={x.Value.Use.ProfileId}; schedule={x.Value.OperatingProfile.Id}; H-installed={x.Value.SystemOwnership.HeatingSystemInstalled}; C-installed={x.Value.SystemOwnership.CoolingSystemInstalled}; mech-vent={x.Value.SystemOwnership.MechanicalVentilationInstalled}")).Concat(Diagnostics.Select(x=>"Diagnostic: "+x)));
}

public static class EawResolvedEpbModelMaterializer
{
    private const double MirroredConductanceToleranceRelative = 0.01d;

    public static EawResolvedEpbModel Create(
        EawConstructionAssignment construction,
        EpbClimateDataset climate,
        EawUseContextDefinition use,
        EawGroundAuditResult? ground = null,
        IEnumerable<EawInterzoneAirflowDefinition>? interzoneAirflows = null,
        EawHourlySystemOwnershipSet? systems = null) =>
        Create(construction,climate,construction.BuildingModel?.Zones.ToDictionary(z=>z.ZoneId,_=>use,StringComparer.Ordinal)
            ?? throw new InvalidOperationException("Construction Assignment has no Building Model."),ground,interzoneAirflows,systems);

    public static EawResolvedEpbModel Create(
        EawConstructionAssignment construction,
        EpbClimateDataset climate,
        IReadOnlyDictionary<string,EawUseContextDefinition> useByZoneId,
        EawGroundAuditResult? ground = null,
        IEnumerable<EawInterzoneAirflowDefinition>? interzoneAirflows = null,
        EawHourlySystemOwnershipSet? systems = null)
    {
        ArgumentNullException.ThrowIfNull(construction); ArgumentNullException.ThrowIfNull(climate); ArgumentNullException.ThrowIfNull(useByZoneId);
        var model=construction.BuildingModel ?? throw new InvalidOperationException("Construction Assignment has no Building Model.");
        if(model.Zones.Count==0) throw new InvalidOperationException("Resolved EPB Model requires at least one zone.");
        var diagnostics=new List<string>();
        model = RecoverGroundContactRegionsFromAnalyticalJunctions(model, diagnostics);
        if (!ReferenceEquals(model, construction.BuildingModel))
            construction = construction with { BuildingModel = model };
        var zoneIds=model.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        foreach(var z in zoneIds) if(!useByZoneId.ContainsKey(z)) diagnostics.Add($"ERROR:USE_OWNER_MISSING:{z}");
        foreach(var z in useByZoneId.Keys.Where(z=>!zoneIds.Contains(z))) diagnostics.Add($"ERROR:USE_OWNER_UNKNOWN_ZONE:{z}");

        var systemOwnership=systems ?? new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal),new[]{"SYSTEM_OWNERSHIP_NOT_SUPPLIED"});
        foreach(var z in zoneIds) if(!systemOwnership.ByZoneId.ContainsKey(z)) diagnostics.Add($"ERROR:SYSTEM_OWNER_MISSING:{z}");
        foreach(var z in systemOwnership.ByZoneId.Keys.Where(z=>!zoneIds.Contains(z))) diagnostics.Add($"ERROR:SYSTEM_OWNER_UNKNOWN_ZONE:{z}");
        foreach(var d in systemOwnership.Diagnostics)
            diagnostics.Add(d.StartsWith("ERROR:",StringComparison.Ordinal)?"ERROR:SYSTEM_"+d[6..]:"SYSTEM:"+d);
        foreach(var d in construction.Diagnostics)
            diagnostics.Add(d.StartsWith("ERROR:",StringComparison.Ordinal)?d:"CONSTRUCTION:"+d);

        var resolvedGround = ground;
        var hasGroundBoundaries = model.Boundaries.Any(x => x.Condition == BoundaryConditionKind.Ground && x.NetOpaqueAreaM2 > 1e-9);
        if (resolvedGround is null && hasGroundBoundaries && model.GroundContactRegions.Count == 0)
        {
            diagnostics.Add("ERROR:GROUND_ANALYTICAL_REGION_MISSING:" + string.Join(",", model.Boundaries
                .Where(x => x.Condition == BoundaryConditionKind.Ground && x.NetOpaqueAreaM2 > 1e-9)
                .Select(x => x.BoundaryId).OrderBy(x => x, StringComparer.Ordinal)));
        }
        if (resolvedGround is null && model.GroundContactRegions.Count > 0)
        {
            resolvedGround = GroundAuditMaterializer.Calculate(construction, climate, useByZoneId);
            diagnostics.Add("GROUND_CONTEXT=AUTO_FROM_BUILDING_MODEL_CONSTRUCTIONS_CLIMATE_USE");
        }
        if (resolvedGround is not null)
            foreach (var d in resolvedGround.Diagnostics) diagnostics.Add(d.StartsWith("ERROR:",StringComparison.Ordinal)?d:"GROUND:"+d);
        if (hasGroundBoundaries && (resolvedGround is null || !resolvedGround.IsReady))
            diagnostics.Add("ERROR:GROUND_CONTEXT_NOT_READY");

        var zoneThermalCapacity = ResolveZoneThermalCapacityCore(model, construction, diagnostics);

        var operatingContexts=new Dictionary<string,EawResolvedZoneOperatingContext>(StringComparer.Ordinal);
        foreach(var z in zoneIds.OrderBy(x=>x,StringComparer.Ordinal))
        {
            if(!useByZoneId.TryGetValue(z,out var use)) continue;
            if(use.OperatingProfile is null)
            {
                if(use.Profile is not null)
                {
                    // AT/B 8110 use profiles are complete for the native MONTHLY route, including
                    // EPW -> monthly climate aggregation, but they do not necessarily define a
                    // clock-positioned 24 h operating schedule. Do not invent one merely because
                    // the connected climate is hourly. The model remains MONTHLY-ready while the
                    // ISO 52016/13790 hourly routes stay unavailable until an explicit/bridged
                    // EpbOccupancyOperatingProfile exists.
                    diagnostics.Add($"HOURLY_OPERATING_PROFILE_NOT_PROVIDED_AT_MONTHLY_ONLY:{z}:{use.ProfileId}");
                }
                else
                {
                    diagnostics.Add($"ERROR:HOURLY_OPERATING_PROFILE_MISSING:{z}:{use.ProfileId}");
                }
                continue;
            }
            if(!systemOwnership.ByZoneId.TryGetValue(z,out var system)) continue;
            var od=new List<string>();
            if(!use.HeatingSetpointIsOverride) od.Add("Hourly heating criterion is taken from the operating profile; the B 8110-5 value remains available to national/monthly preprocessing.");
            if(!use.CoolingSetpointIsOverride) od.Add("Hourly cooling criterion is taken from the operating profile; the B 8110-5 value remains available to national/monthly preprocessing.");
            if(!system.HeatingSystemInstalled) od.Add("No installed heating system is assigned; generic ISO 52016 Thermal Balance remains an ideal-load energy-need calculation, not delivered-system simulation.");
            if(!system.CoolingSystemInstalled) od.Add("No installed cooling system is assigned; a cooling criterion may still define an ideal cooling need and does not imply installed cooling.");
            operatingContexts[z]=new EawResolvedZoneOperatingContext(z,use,use.OperatingProfile,system,"OPERATIVE",od);
        }

        var airflow=(interzoneAirflows??Array.Empty<EawInterzoneAirflowDefinition>()).ToArray();
        foreach(var a in airflow){a.Validate();if(!zoneIds.Contains(a.FromZoneId)||!zoneIds.Contains(a.ToZoneId))diagnostics.Add($"ERROR:ANNEXD_AIRFLOW_UNKNOWN_ZONE:{a.FromZoneId}->{a.ToZoneId}");}

        var adjacent=model.Boundaries.Where(b=>b.Condition==BoundaryConditionKind.AdjacentZone && b.ThermalTreatment==ThermalBoundaryTreatment.CoupledToAdjacentZone).ToArray();
        var interfaces=new List<EawInterzoneCoupling>();
        foreach(var group in adjacent.GroupBy(b=>string.IsNullOrWhiteSpace(b.PairId)?CanonicalPair(b.ZoneId,b.AdjacentZoneId):b.PairId,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal))
        {
            var sides=group.ToArray();
            var zones=sides.SelectMany(b=>new[]{b.ZoneId,b.AdjacentZoneId}).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if(zones.Length!=2){diagnostics.Add($"ERROR:ANNEXD_PAIR_TOPOLOGY:{group.Key}:zones={zones.Length}");continue;}
            var a=zones[0];var b=zones[1];
            var sideA=sides.Where(x=>x.ZoneId==a&&x.AdjacentZoneId==b).ToArray();var sideB=sides.Where(x=>x.ZoneId==b&&x.AdjacentZoneId==a).ToArray();
            if(sideA.Length==0||sideB.Length==0){diagnostics.Add($"ERROR:ANNEXD_PAIR_NOT_MIRRORED:{group.Key}");continue;}
            var hA=sideA.Sum(x=>OpaqueConductance(construction,x));var hB=sideB.Sum(x=>OpaqueConductance(construction,x));
            var scale=Math.Max(1e-9,Math.Max(Math.Abs(hA),Math.Abs(hB)));
            if(Math.Abs(hA-hB)/scale>MirroredConductanceToleranceRelative){diagnostics.Add($"ERROR:ANNEXD_PAIR_CONDUCTANCE_MISMATCH:{group.Key}:{hA:0.######}!={hB:0.######}");continue;}
            var htr=(hA+hB)/2d;
            var qAB=airflow.Where(x=>x.FromZoneId==a&&x.ToZoneId==b).Sum(x=>x.VolumeFlowCubicMetresPerSecond);
            var qBA=airflow.Where(x=>x.FromZoneId==b&&x.ToZoneId==a).Sum(x=>x.VolumeFlowCubicMetresPerSecond);
            if(qAB>0&&qBA>0) diagnostics.Add($"ERROR:ANNEXD_BIDIRECTIONAL_AIRFLOW_REQUIRES_ZONE_MERGE:{group.Key}");
            var hAB=Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(qAB,climate.ElevationM);
            var hBA=Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(qBA,climate.ElevationM);
            interfaces.Add(new(group.Key,a,b,sideA.Select(x=>x.BoundaryId).ToArray(),sideB.Select(x=>x.BoundaryId).ToArray(),htr,qAB,qBA,hAB,hBA,
                "PreviousHourAdjacentSurfaceNode",qAB==0&&qBA==0?"NO_EXPLICIT_INTERZONE_AIRFLOW":qAB>0?"ONE_WAY_A_TO_B":qBA>0?"ONE_WAY_B_TO_A":"BIDIRECTIONAL_REQUIRES_MERGE",
                Iso52016Standard.Source("Annex D",note:"Thermally coupled zones; previous-hour adjacent surface-node boundary and explicit airflow ownership."),
                qAB==0&&qBA==0?new[]{"No numerical interzone airflow default is provided; qV remains zero unless explicitly authored."}:Array.Empty<string>()));
        }

        var order=TopologicalOrder(zoneIds,interfaces,diagnostics);
        diagnostics.Add("ANNEXD_TRANSMISSION_BOUNDARY=PREVIOUS_HOUR_ADJACENT_SURFACE_NODE");
        if(airflow.Length==0) diagnostics.Add("ANNEXD_INTERZONE_AIRFLOW=UNSUPPLIED_NO_NUMERICAL_DEFAULT");
        var resolved=new EawResolvedEpbModel(model.ModelId,model,climate,new Dictionary<string,EawUseContextDefinition>(useByZoneId,StringComparer.Ordinal),construction,resolvedGround,systemOwnership,operatingContexts,interfaces,order,diagnostics)
        {
            ZoneThermalCapacityByZoneId = zoneThermalCapacity,
        };
        return resolved;
    }

    /// <summary>
    /// Resolves the Stage-C opaque effective heat-capacity aggregate without requiring an hourly
    /// climate dataset. This is shared by the hourly ISO 52016 materializer and the AT2025
    /// authoring adapter; no monthly climate is synthesized into an hourly dataset.
    /// </summary>
    public static IReadOnlyDictionary<string,EawZoneThermalCapacityResolution> ResolveZoneThermalCapacity(
        BuildingModelSnapshot model, EawConstructionAssignment construction, out IReadOnlyList<string> diagnostics)
    {
        var local = new List<string>();
        var result = ResolveZoneThermalCapacityCore(model, construction, local);
        diagnostics = local.ToArray();
        return result;
    }

    private static IReadOnlyDictionary<string,EawZoneThermalCapacityResolution> ResolveZoneThermalCapacityCore(
        BuildingModelSnapshot model, EawConstructionAssignment construction, List<string> diagnostics)
    {
        var result = new Dictionary<string,EawZoneThermalCapacityResolution>(StringComparer.Ordinal);
        var boundariesByZone = model.Boundaries.GroupBy(x=>x.ZoneId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.Ordinal);
        foreach (var zone in model.Zones.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
        {
            var local = new List<string>();
            var contributions = new List<EawZoneThermalCapacityContribution>();
            if (!(zone.VolumeM3 > 0d) || !double.IsFinite(zone.VolumeM3))
            {
                local.Add($"ERROR:ZONE_THERMAL_CAPACITY_INVALID_VOLUME:{zone.ZoneId}:{zone.VolumeM3}");
                diagnostics.AddRange(local);
                result[zone.ZoneId] = new(zone.ZoneId,zone.VolumeM3,0,0,0,contributions,"EN_ISO_13786_KAPPA_INT_EFF_24H",local);
                continue;
            }
            foreach (var boundary in boundariesByZone.GetValueOrDefault(zone.ZoneId,Array.Empty<BoundaryRecord>()))
            {
                if (!(boundary.NetOpaqueAreaM2 > 0d)) continue;
                var role = ResolveRole(boundary);
                EawAssignedOpaqueConstruction assigned;
                try { assigned = construction.ResolveOpaque(role,boundary.BoundaryId); }
                catch
                {
                    local.Add($"ERROR:ZONE_THERMAL_CAPACITY_CONSTRUCTION_MISSING:{zone.ZoneId}:{boundary.BoundaryId}:{role}");
                    continue;
                }
                var kStatic = assigned.StaticArealHeatCapacityJoulesPerSquareMetreKelvin;
                var kMop = assigned.Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin
                    ?? assigned.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin
                    ?? kStatic;
                var kInt = assigned.InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin;
                var kIntSource = assigned.InteriorEffectiveHeatCapacitySource;
                if (!kInt.HasValue && kMop is >0d)
                {
                    kInt=kMop;
                    kIntSource="COMPATIBILITY_FALLBACK_KAPPA_MOP_NOT_ISO13786";
                    local.Add($"WARNING:ZONE_THERMAL_CAPACITY_KAPPA_INT_EFF_FALLBACK_MOP:{zone.ZoneId}:{boundary.BoundaryId}:{role}");
                }
                if (!kInt.HasValue || !(kInt.Value > 0d) || !double.IsFinite(kInt.Value))
                {
                    local.Add($"ERROR:ZONE_THERMAL_CAPACITY_KAPPA_INT_EFF_MISSING:{zone.ZoneId}:{boundary.BoundaryId}:{role}");
                    continue;
                }
                var c = kInt.Value * boundary.NetOpaqueAreaM2;
                contributions.Add(new(boundary.BoundaryId,role,boundary.NetOpaqueAreaM2,kInt.Value,c)
                {
                    StaticArealHeatCapacityJoulesPerSquareMetreKelvin=kStatic,
                    Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin=kMop,
                    InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin=kInt,
                    InteriorEffectiveHeatCapacitySource=kIntSource,
                });
            }
            var totalJPerK = contributions.Sum(x=>x.HeatCapacityJoulesPerKelvin);
            var totalStaticJPerK = contributions.Sum(x=>(x.StaticArealHeatCapacityJoulesPerSquareMetreKelvin??0d)*x.NetOpaqueAreaSquareMetres);
            var totalMopJPerK = contributions.Sum(x=>(x.Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin??0d)*x.NetOpaqueAreaSquareMetres);
            var jPerM3K = totalJPerK / zone.VolumeM3;
            var whPerM3K = jPerM3K / 3600d;
            if(local.Count>0) diagnostics.AddRange(local);
            var owner=local.Any(x=>x.StartsWith("WARNING:ZONE_THERMAL_CAPACITY_KAPPA_INT_EFF_FALLBACK_MOP",StringComparison.Ordinal))
                ? "EN_ISO_13786_KAPPA_INT_EFF_24H_WITH_EXPLICIT_MOP_FALLBACK"
                : "EN_ISO_13786_KAPPA_INT_EFF_24H";
            result[zone.ZoneId] = new(zone.ZoneId,zone.VolumeM3,totalJPerK,jPerM3K,whPerM3K,contributions,owner,local)
            {
                StaticOpaqueHeatCapacityJoulesPerKelvin=totalStaticJPerK,
                Iso52016OpaqueHeatCapacityJoulesPerKelvin=totalMopJPerK,
            };
        }
        return result;
    }

    /// <summary>
    /// Recovers a missing GroundContactRegion only from BuildingCreator analytical geometry truth.
    /// Modern BuildingCreator emits a GroundFloorExternalWall analytical junction whose length is
    /// exactly the ISO 13370 exposed perimeter. This compatibility path never invents a rectangular
    /// or bounding-box perimeter; without the junction it remains fail-closed.
    /// </summary>
    internal static BuildingModelSnapshot RecoverGroundContactRegionsFromAnalyticalJunctions(
        BuildingModelSnapshot model,
        List<string> diagnostics)
    {
        if (model.GroundContactRegions.Count > 0) return model;
        var ground = model.Boundaries
            .Where(x => x.Condition == BoundaryConditionKind.Ground && x.NetOpaqueAreaM2 > 1e-9)
            .ToArray();
        if (ground.Length == 0) return model;

        static double LevelKey(double z) => Math.Round(z, 6, MidpointRounding.AwayFromZero);
        var recovered = new List<GroundContactRegionRecord>();
        foreach (var group in ground.GroupBy(x => (x.BuildingId, Level: LevelKey(x.MinimumElevationM))))
        {
            var boundaries = group.ToArray();
            var boundaryIds = boundaries.Select(x => x.BoundaryId).ToHashSet(StringComparer.Ordinal);
            var exactJunctions = model.AnalyticalJunctions
                .Where(x => x.Topology == AnalyticalJunctionTopologyKind.GroundFloorExternalWall
                    && string.Equals(x.BuildingId, group.Key.BuildingId, StringComparison.Ordinal)
                    && x.BoundaryIds.Any(boundaryIds.Contains))
                .ToArray();
            var perimeter = exactJunctions.Sum(x => x.LengthM);

            // Compatibility with older BuildingCreator snapshots: some revisions emitted the exact
            // GroundFloorExternalWall analytical junction but associated it with the adjacent wall
            // boundary rather than the ground-floor boundary. Boundary ids therefore cannot be the
            // sole ownership key. If the exact-id lookup is empty, accept only junctions from the same
            // building whose zone ownership intersects this ground-level group. This still consumes
            // analytical junction geometry; it never reconstructs a rectangular/bounding-box perimeter.
            if (!(perimeter > 1e-9) || !double.IsFinite(perimeter))
            {
                var zoneIdsForGroup = boundaries.Select(x => x.ZoneId)
                    .Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.Ordinal);
                var ownershipJunctions = model.AnalyticalJunctions
                    .Where(x => x.Topology == AnalyticalJunctionTopologyKind.GroundFloorExternalWall
                        && string.Equals(x.BuildingId, group.Key.BuildingId, StringComparison.Ordinal)
                        && x.ZoneIds.Any(zoneIdsForGroup.Contains))
                    .GroupBy(x => x.JunctionId, StringComparer.Ordinal).Select(x => x.First()).ToArray();
                perimeter = ownershipJunctions.Sum(x => x.LengthM);
                if (perimeter > 1e-9 && double.IsFinite(perimeter))
                    diagnostics.Add($"GROUND_REGION_RECOVERY_COMPAT:{group.Key.BuildingId}:{group.Key.Level:R}:ZONE_OWNED_ANALYTICAL_JUNCTIONS={ownershipJunctions.Length}");
            }
            if (!(perimeter > 1e-9) || !double.IsFinite(perimeter))
            {
                diagnostics.Add($"GROUND_REGION_RECOVERY_SKIPPED:{group.Key.BuildingId}:{group.Key.Level:R}:NO_ANALYTICAL_EXPOSED_PERIMETER");
                continue;
            }

            var area = boundaries.Sum(x => x.FloorLikeAreaM2 > 1e-9 ? x.FloorLikeAreaM2 : x.GrossAreaM2);
            if (!(area > 1e-9) || !double.IsFinite(area))
            {
                diagnostics.Add($"GROUND_REGION_RECOVERY_SKIPPED:{group.Key.BuildingId}:{group.Key.Level:R}:NO_ANALYTICAL_FLOOR_AREA");
                continue;
            }

            var ids = boundaryIds.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var zoneIds = boundaries.Select(x => x.ZoneId).Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            recovered.Add(new GroundContactRegionRecord
            {
                GroundContactRegionId = "GCR-RECOVERED-" + DeterministicShortId(
                    group.Key.BuildingId + "|" + group.Key.Level.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join("|", ids)),
                BuildingId = group.Key.BuildingId,
                FloorAreaM2 = area,
                ExposedPerimeterM = perimeter,
                GroundElevationM = model.GroundElevationM,
                FloorElevationM = group.Key.Level,
                MeanBasementDepthM = Math.Max(0d, model.GroundElevationM - group.Key.Level),
                ZoneIds = zoneIds,
                GroundBoundaryIds = ids,
            });
        }

        if (recovered.Count == 0) return model;
        var covered = recovered.SelectMany(x => x.GroundBoundaryIds).ToHashSet(StringComparer.Ordinal);
        if (ground.Any(x => !covered.Contains(x.BoundaryId)))
        {
            diagnostics.Add("GROUND_REGION_RECOVERY_PARTIAL:UNOWNED_GROUND_BOUNDARIES=" + string.Join(",", ground
                .Where(x => !covered.Contains(x.BoundaryId)).Select(x => x.BoundaryId).OrderBy(x => x, StringComparer.Ordinal)));
            return model;
        }

        diagnostics.Add($"GROUND_CONTEXT=RECOVERED_FROM_ANALYTICAL_GROUND_FLOOR_JUNCTIONS;regions={recovered.Count}");
        return new BuildingModelSnapshot
        {
            PackageType = model.PackageType,
            SchemaVersion = model.SchemaVersion,
            ComponentVersion = model.ComponentVersion,
            ModelId = model.ModelId,
            GroundElevationM = model.GroundElevationM,
            Buildings = model.Buildings,
            Storeys = model.Storeys,
            Zones = model.Zones,
            Boundaries = model.Boundaries,
            SurfaceDomains = model.SurfaceDomains,
            GroundContactRegions = recovered.OrderBy(x => x.GroundContactRegionId, StringComparer.Ordinal).ToArray(),
            AnalyticalJunctions = model.AnalyticalJunctions,
            Openings = model.Openings,
            SurfaceElements = model.SurfaceElements,
            UnzonedVolumes = model.UnzonedVolumes,
            Validation = model.Validation,
            TimingsSeconds = model.TimingsSeconds,
            IsValid = model.IsValid,
        };
    }

    private static string DeterministicShortId(string value)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes.AsSpan(0, 8));
    }

    private static string CanonicalPair(string a,string b)=>string.CompareOrdinal(a,b)<=0?$"PAIR_{a}_{b}":$"PAIR_{b}_{a}";

    private static double OpaqueConductance(EawConstructionAssignment construction,BoundaryRecord boundary)
    {
        var role=ResolveRole(boundary);
        var assigned=construction.ResolveOpaque(role,boundary.BoundaryId);
        var u=assigned.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role)).ThermalTransmittanceWattsPerSquareMetreKelvin;
        return Math.Max(0,boundary.NetOpaqueAreaM2)*u;
    }

    public static EawConstructionRole ResolveRole(BoundaryRecord b) => b.Condition switch
    {
        BoundaryConditionKind.Ground when b.Role==BoundaryRole.Wall => EawConstructionRole.GroundWall,
        BoundaryConditionKind.Ground => EawConstructionRole.GroundFloor,
        BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding when b.Role is BoundaryRole.Floor or BoundaryRole.Ceiling => EawConstructionRole.InterzoneFloor,
        BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding => EawConstructionRole.InternalWall,
        BoundaryConditionKind.InteriorUnmodelledSpace when b.Role is BoundaryRole.Floor or BoundaryRole.Ceiling => EawConstructionRole.FloorOverUnconditionedSpace,
        BoundaryConditionKind.InteriorUnmodelledSpace => EawConstructionRole.InternalWall,
        BoundaryConditionKind.Outdoors when b.Role==BoundaryRole.Roof => EawConstructionRole.Roof,
        BoundaryConditionKind.Outdoors when b.Role==BoundaryRole.Floor => EawConstructionRole.FloorOverOutdoorAir,
        _ => EawConstructionRole.ExternalWall,
    };

    private static IReadOnlyList<string> TopologicalOrder(IReadOnlySet<string> zones,IReadOnlyList<EawInterzoneCoupling> interfaces,List<string> diagnostics)
    {
        var incoming=zones.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);var edges=zones.ToDictionary(x=>x,_=>new List<string>(),StringComparer.Ordinal);
        foreach(var i in interfaces)
        {
            if(i.AirflowAToBCubicMetresPerSecond>0){edges[i.ZoneA].Add(i.ZoneB);incoming[i.ZoneB]++;}
            if(i.AirflowBToACubicMetresPerSecond>0){edges[i.ZoneB].Add(i.ZoneA);incoming[i.ZoneA]++;}
        }
        var q=new SortedSet<string>(incoming.Where(x=>x.Value==0).Select(x=>x.Key),StringComparer.Ordinal);var result=new List<string>();
        while(q.Count>0){var z=q.Min!;q.Remove(z);result.Add(z);foreach(var y in edges[z])if(--incoming[y]==0)q.Add(y);}
        if(result.Count!=zones.Count){diagnostics.Add("ERROR:ANNEXD_AIRFLOW_DEPENDENCY_CYCLE");return zones.OrderBy(x=>x,StringComparer.Ordinal).ToArray();}
        return result;
    }
}
