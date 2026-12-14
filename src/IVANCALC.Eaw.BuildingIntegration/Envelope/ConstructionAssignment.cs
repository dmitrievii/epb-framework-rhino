using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13789;
using IVANCALC.Epb.Iso13786;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

public enum EawConstructionRole
{
    ExternalWall,
    Roof,
    GroundFloor,
    GroundWall,
    InternalWall,
    InterzoneFloor,
    FloorOverOutdoorAir,
    FloorOverUnconditionedSpace,
    Window,
    Door,
}

public enum EawLayerAuthoringDirection
{
    ExteriorToInterior,
    InteriorToExterior,
    NotApplicable,
}

public enum EawSurfaceColourClass
{
    Light,
    Intermediate,
    Dark,
    Explicit,
}

public sealed record EawAssignedOpaqueConstruction(
    EawConstructionRole Role,
    string ShortName,
    EpbOpaqueConstruction? Construction,
    EpbConstructionThermalPerformance ThermalPerformance,
    Iso52016MassDistributionClass MassDistributionClass,
    EawLayerAuthoringDirection AuthoringDirection,
    EawSurfaceColourClass SurfaceColourClass,
    double SolarAbsorptance,
    string ConnectionType,
    EpbSourceReference Source,
    double? ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin = null,
    string HeatCapacitySource = "PHYSICAL_LAYERS")
{
    /// <summary>κ_static = Σρcd from the complete physical material stack [J/(m²K)]. Audit/material property only.</summary>
    public double? StaticArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }

    /// <summary>κ_m;op used by ISO 52016 opaque-node heat-capacity distribution [J/(m²K)].</summary>
    public double? Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }

    /// <summary>κ_int,eff seen from the conditioned-zone interior, resolved by ISO 13786 at the 24 h period [J/(m²K)].</summary>
    public double? InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }
    public string InteriorEffectiveHeatCapacitySource { get; init; } = "UNRESOLVED";

    /// <summary>Optional nominal construction thickness used only where a downstream geometry method explicitly requires thickness and no physical layer stack exists.</summary>
    public double? NominalThicknessMetres { get; init; }
    public string NominalThicknessSource { get; init; } = "UNRESOLVED";
}

public sealed record EawAssignedWindowConstruction(
    EawConstructionRole Role,
    string ShortName,
    EpbFenestrationThermalPerformance ThermalPerformance,
    double SolarEnergyTransmittance,
    double? VisibleTransmittance,
    double EffectiveGlazingFraction,
    string ConnectionType,
    EpbSourceReference Source);

/// <summary>Explicit numerical ownership of one thermal-bridge conductance term by a thermal zone.</summary>
/// <remarks>
/// This is an EAW aggregation/integrity contract, not a normative ISO 14683 redistribution rule.
/// It exists because one physical junction can reference more than one zone while the zone solver
/// requires each W/K term exactly once. Negative shares are allowed when the source bridge value is negative.
/// </remarks>
public sealed record EawThermalBridgeZoneAllocation(
    string ZoneId,
    double ConductanceWattsPerKelvin);

public sealed record EawAssignedLinearThermalBridge(
    EpbLinearThermalBridgePerformance Performance,
    string? JunctionId = null,
    IReadOnlyList<string>? ZoneIds = null,
    IReadOnlyList<string>? BoundaryIds = null,
    IReadOnlyList<string>? OpeningIds = null,
    IReadOnlyList<EawThermalBridgeZoneAllocation>? ZoneAllocations = null)
{
    public IReadOnlyList<string> ResolvedZoneIds => ZoneIds ?? Array.Empty<string>();
    public IReadOnlyList<string> ResolvedBoundaryIds => BoundaryIds ?? Array.Empty<string>();
    public IReadOnlyList<string> ResolvedOpeningIds => OpeningIds ?? Array.Empty<string>();
    public IReadOnlyList<EawThermalBridgeZoneAllocation> ResolvedZoneAllocations => ZoneAllocations ?? Array.Empty<EawThermalBridgeZoneAllocation>();
}

public sealed record EawAssignedPointThermalBridge(
    EpbPointThermalBridgePerformance Performance,
    IReadOnlyList<string>? ZoneIds = null,
    IReadOnlyList<string>? BoundaryIds = null,
    IReadOnlyList<EawThermalBridgeZoneAllocation>? ZoneAllocations = null)
{
    public IReadOnlyList<string> ResolvedZoneIds => ZoneIds ?? Array.Empty<string>();
    public IReadOnlyList<string> ResolvedBoundaryIds => BoundaryIds ?? Array.Empty<string>();
    public IReadOnlyList<EawThermalBridgeZoneAllocation> ResolvedZoneAllocations => ZoneAllocations ?? Array.Empty<EawThermalBridgeZoneAllocation>();
}

public sealed record EawGroundOverrideDefinition(
    EpbGroundContactType? ContactType = null,
    EpbGroundProperties? GroundProperties = null,
    double? WallThicknessMetres = null,
    IReadOnlyList<EpbGroundEdgeInsulation>? EdgeInsulationAlternatives = null,
    double? GroundBaseInsulationResistanceSquareMetreKelvinPerWatt = null,
    double? UnderfloorWallThermalTransmittanceWattsPerSquareMetreKelvin = null,
    double? VentilationOpeningAreaSquareMetresPerPerimeterMetre = null,
    double? WindSpeedMetresPerSecond = null,
    double? WindShieldingFactor = null,
    double? BasementWallHeightAboveGroundMetres = null,
    double? BasementWallAboveGroundThermalTransmittanceWattsPerSquareMetreKelvin = null,
    double? BasementVentilationAirChangesPerHour = null,
    double? BasementAirVolumeCubicMetres = null,
    double? FloorBetweenInternalAndBasementThermalTransmittanceWattsPerSquareMetreKelvin = null,
    double? HeatedGroundFraction = null,
    EpbSourceReference? Source = null);


public sealed record EawOpaqueEnvelopeOverride(
    string BoundaryId,
    EawAssignedOpaqueConstruction Construction,
    int Priority = 0,
    string Source = "OPAQUE_OVERRIDE");

public sealed record EawWindowFixedShadingGeometry(
    string ElementId,
    string Kind,
    string Side,
    double? ProjectionMetres,
    double? OffsetMetres,
    double? Extension1Metres,
    double? Extension2Metres,
    double? WidthMetres,
    double? HeightMetres,
    string Source);

public sealed record EawWindowEnvelopeOverride(
    string OpeningId,
    EawAssignedWindowConstruction? Construction = null,
    double? FixedShadingFactorHeating = null,
    double? FixedShadingFactorCooling = null,
    double? ActivatedSolarEnergyTransmittance = null,
    string SolarProtectionControl = "",
    string SolarProtectionType = "",
    int Priority = 0,
    string Source = "WINDOW_OVERRIDE",
    string SolarProtectionHourlyControl = "OFF",
    string SolarProtectionLowGtotJustification = "")
{
    /// <summary>Project-local fixed-shading geometry retained for country-neutral hourly solar masking. Normative AT monthly factors remain separate.</summary>
    public IReadOnlyList<EawWindowFixedShadingGeometry> FixedShadingGeometry { get; init; } = Array.Empty<EawWindowFixedShadingGeometry>();
    /// <summary>Source-backed visible transmittance of the activated solar protection.
    /// Must be independently authored: active gTot alone DOES NOT determine tau-v.
    /// Null is retained as missing, never silently inferred from the open state.</summary>
    public double? ActivatedDaylightTransmittance { get; init; }

}

public sealed record EawConstructionAuditRow(
    string ShortName,
    EawConstructionRole Role,
    string ConnectionType,
    EawLayerAuthoringDirection AuthoringDirection,
    EpbHeatFlowDirection? ResolvedHeatFlowDirection,
    double? ComponentResistanceSquareMetreKelvinPerWatt,
    double? EffectiveComponentResistanceSquareMetreKelvinPerWatt,
    double? CalculatedArealHeatCapacityJoulesPerSquareMetreKelvin,
    double? ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin,
    Iso52016MassDistributionClass? MassDistributionClass,
    double? SolarAbsorptance,
    double? SolarEnergyTransmittance,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double? InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double? InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double? ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double? ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double? SkyViewFactor,
    int NodeCount,
    string ValueOwner,
    IReadOnlyList<string> Diagnostics);

public sealed record EawIso52016NodeAuditRow(
    string ShortName,
    EawConstructionRole Role,
    int NodeCount,
    IReadOnlyList<double?> ConductancesWattsPerSquareMetreKelvin,
    IReadOnlyList<double?> NodeHeatCapacitiesJoulesPerSquareMetreKelvin,
    IReadOnlyList<double?> NodeSolarAbsorptances,
    double? EffectiveSolarTransmittance,
    IReadOnlyList<string> NodeRoles,
    double? VirtualGroundConductanceWattsPerSquareMetreKelvin = null);

public sealed record EawConstructionAssignment(
    BuildingModelSnapshot? BuildingModel,
    IReadOnlyDictionary<EawConstructionRole, EawAssignedOpaqueConstruction> OpaqueConstructions,
    EawAssignedWindowConstruction? WindowConstruction,
    IReadOnlyList<EawAssignedLinearThermalBridge> LinearThermalBridges,
    IReadOnlyList<EawAssignedPointThermalBridge> PointThermalBridges,
    EawGroundOverrideDefinition? GroundOverride,
    IReadOnlyList<EawConstructionAuditRow> Summary,
    IReadOnlyList<EawIso52016NodeAuditRow> NodeAudit,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyDictionary<string,EawOpaqueEnvelopeOverride>? OpaqueOverridesByBoundaryId = null,
    IReadOnlyDictionary<string,EawWindowEnvelopeOverride>? WindowOverridesByOpeningId = null)
{
    public IReadOnlyDictionary<string,EawOpaqueEnvelopeOverride> ResolvedOpaqueOverridesByBoundaryId => OpaqueOverridesByBoundaryId ?? new Dictionary<string,EawOpaqueEnvelopeOverride>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,EawWindowEnvelopeOverride> ResolvedWindowOverridesByOpeningId => WindowOverridesByOpeningId ?? new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal);

    public bool TryGetOpaque(EawConstructionRole role, out EawAssignedOpaqueConstruction construction) =>
        OpaqueConstructions.TryGetValue(role, out construction!);

    public EawAssignedOpaqueConstruction ResolveOpaque(EawConstructionRole role,string boundaryId)
    {
        if(!string.IsNullOrWhiteSpace(boundaryId) && ResolvedOpaqueOverridesByBoundaryId.TryGetValue(boundaryId,out var ov)) return ov.Construction;
        if(TryGetOpaque(role,out var x)) return x;
        throw new InvalidOperationException($"No opaque construction assigned for role {role}; required by boundary {boundaryId}.");
    }

    public EawAssignedWindowConstruction ResolveWindow(string openingId)
    {
        if(!string.IsNullOrWhiteSpace(openingId) && ResolvedWindowOverridesByOpeningId.TryGetValue(openingId,out var ov) && ov.Construction is not null) return ov.Construction;
        return WindowConstruction ?? throw new InvalidOperationException($"Opening {openingId} exists but Construction Assignment has no Window construction.");
    }

    public EawWindowEnvelopeOverride? WindowOverride(string openingId) => ResolvedWindowOverridesByOpeningId.TryGetValue(openingId,out var ov)?ov:null;

    public double TotalLinearThermalBridgeConductanceWattsPerKelvin => LinearThermalBridges.Sum(x => x.Performance.ConductanceWattsPerKelvin);
    public double TotalPointThermalBridgeConductanceWattsPerKelvin => PointThermalBridges.Sum(x => x.Performance.PointThermalTransmittanceWattsPerKelvin);

    public string Report => ConstructionAssignmentMaterializer.Report(this);
}

public static class ConstructionAssignmentMaterializer
{
    public static EawConstructionAssignment Create(
        BuildingModelSnapshot? model,
        IEnumerable<EawAssignedOpaqueConstruction> opaque,
        EawAssignedWindowConstruction? window = null,
        IEnumerable<EawAssignedLinearThermalBridge>? linearBridges = null,
        IEnumerable<EawAssignedPointThermalBridge>? pointBridges = null,
        EawGroundOverrideDefinition? groundOverride = null,
        IEnumerable<EawOpaqueEnvelopeOverride>? opaqueOverrides = null,
        IEnumerable<EawWindowEnvelopeOverride>? windowOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        var diagnostics = new List<string>();
        var map = new Dictionary<EawConstructionRole, EawAssignedOpaqueConstruction>();
        foreach (var item in opaque)
        {
            if (map.ContainsKey(item.Role))
                throw new InvalidOperationException($"Construction role '{item.Role}' is assigned more than once.");
            var kStatic = item.Construction is null ? (double?)null : StaticArealHeatCapacity(item.Construction);
            var kMop = item.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin ?? kStatic;
            double? kInt = null;
            var kIntSource = "UNRESOLVED";
            if (item.Construction is not null)
            {
                try
                {
                    kInt = InteriorEffectiveArealHeatCapacity(item.Construction,item.Role);
                    kIntSource = "EN ISO 13786:2017 κ_int,eff (24 h; conditioned-zone side)";
                }
                catch
                {
                    // A declared-U/C-class construction can still use κ_m;op in ISO 52016. The
                    // monthly zone-capacity resolver reports a compatibility fallback explicitly.
                }
            }
            map[item.Role] = item with
            {
                StaticArealHeatCapacityJoulesPerSquareMetreKelvin = kStatic,
                Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin = kMop,
                InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin = kInt,
                InteriorEffectiveHeatCapacitySource = kIntSource,
            };
        }
        if (window is not null && window.Role != EawConstructionRole.Window)
            throw new ArgumentException("Transparent construction must use Window role.", nameof(window));

        var linear = (linearBridges ?? Array.Empty<EawAssignedLinearThermalBridge>()).ToArray();
        var point = (pointBridges ?? Array.Empty<EawAssignedPointThermalBridge>()).ToArray();
        var opaqueOverrideMap = ResolveOpaqueOverrides(model, map, opaqueOverrides ?? Array.Empty<EawOpaqueEnvelopeOverride>(), diagnostics);
        var windowOverrideMap = ResolveWindowOverrides(model, window, windowOverrides ?? Array.Empty<EawWindowEnvelopeOverride>(), diagnostics);
        if (model is not null)
        {
            var junctionIds = model.AnalyticalJunctions.Select(x => x.JunctionId).ToHashSet(StringComparer.Ordinal);
            foreach (var bridge in linear.Where(x => !string.IsNullOrWhiteSpace(x.JunctionId) && !junctionIds.Contains(x.JunctionId!)))
                diagnostics.Add($"THERMAL_BRIDGE_JUNCTION_NOT_FOUND:{bridge.JunctionId}");
            ValidateThermalBridgeAllocations(model, linear, point, diagnostics);
        }

        var summary = new List<EawConstructionAuditRow>();
        var nodes = new List<EawIso52016NodeAuditRow>();
        foreach (var item in map.Values.OrderBy(x => x.Role))
        {
            var direction = DirectionFor(item.Role);
            var perf = item.ThermalPerformance.For(direction);
            var coeff = Iso13789Tables.SurfaceCoefficients(direction);
            var kCalc = item.StaticArealHeatCapacityJoulesPerSquareMetreKelvin ?? (item.Construction is null ? (double?)null : StaticArealHeatCapacity(item.Construction));
            var kResolved = item.Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin ?? item.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin ?? kCalc;
            var sky = item.Role is EawConstructionRole.GroundFloor or EawConstructionRole.GroundWall ? 0d : DefaultSkyViewFactor(item.Role);
            var diag = new List<string>();
            if (item.AuthoringDirection == EawLayerAuthoringDirection.ExteriorToInterior)
                diag.Add("AUTHORING_E_TO_I; ISO13786 layer-owner order must be materialized explicitly where required.");
            summary.Add(new EawConstructionAuditRow(
                item.ShortName, item.Role, item.ConnectionType, item.AuthoringDirection, direction,
                perf.ComponentResistanceSquareMetreKelvinPerWatt, null, kCalc, kResolved,
                item.MassDistributionClass, item.SolarAbsorptance, null,
                perf.ThermalTransmittanceWattsPerSquareMetreKelvin,
                coeff.InternalConvectiveWattsPerSquareMetreKelvin,
                coeff.InternalRadiativeWattsPerSquareMetreKelvin,
                item.Role is EawConstructionRole.GroundFloor or EawConstructionRole.GroundWall ? 0 : coeff.ExternalConvectiveWattsPerSquareMetreKelvin,
                item.Role is EawConstructionRole.GroundFloor or EawConstructionRole.GroundWall ? 0 : coeff.ExternalRadiativeWattsPerSquareMetreKelvin,
                sky, 5, item.ThermalPerformance.StandardId, diag));

            if(kResolved is null || !(kResolved.Value>0d) || !double.IsFinite(kResolved.Value))
                throw new InvalidOperationException($"{item.ShortName} has no positive resolved areal heat capacity for ISO 52016 hourly node materialization.");
            var hpl = Iso52016HourlyNodeProperties.OpaqueNodeConductancesEq43(perf.ComponentResistanceSquareMetreKelvinPerWatt).Select(x => (double?)x).ToArray();
            var kpl = Iso52016HourlyNodeProperties.OpaqueNodeHeatCapacitiesEq44To47(kResolved.Value, item.MassDistributionClass).Select(x => (double?)x).ToArray();
            var asol = new double?[] { item.SolarAbsorptance, 0, 0, 0, 0 };
            nodes.Add(new EawIso52016NodeAuditRow(item.ShortName,item.Role,5,hpl,kpl,asol,null,
                new[]{"external node","node 2","node 3","node 4","internal node"}));
        }

        if (window is not null)
        {
            summary.Add(new EawConstructionAuditRow(window.ShortName, window.Role, window.ConnectionType,
                EawLayerAuthoringDirection.NotApplicable, null, null, null, 0, 0, null, 0,
                window.SolarEnergyTransmittance, window.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin,
                null,null,null,null,0.5,2,window.ThermalPerformance.StandardId,
                new[]{"Transparent element: ISO52016 prescribed two-node representation; node heat capacities are zero."}));
            nodes.Add(new EawIso52016NodeAuditRow(window.ShortName,window.Role,2,
                new double?[]{window.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin},
                new double?[]{0,0},new double?[]{0,0},window.SolarEnergyTransmittance,
                new[]{"external transparent node","internal transparent node"}));
        }

        return new EawConstructionAssignment(model,map,window,linear,point,groundOverride,summary,nodes,diagnostics,opaqueOverrideMap,windowOverrideMap);
    }


    private static IReadOnlyDictionary<string,EawOpaqueEnvelopeOverride> ResolveOpaqueOverrides(
        BuildingModelSnapshot? model,
        IReadOnlyDictionary<EawConstructionRole,EawAssignedOpaqueConstruction> defaults,
        IEnumerable<EawOpaqueEnvelopeOverride> overrides,
        List<string> diagnostics)
    {
        var rows=overrides.Where(x=>x is not null).ToArray();
        if(rows.Length==0)return new Dictionary<string,EawOpaqueEnvelopeOverride>(StringComparer.Ordinal);
        if(model is null)throw new InvalidOperationException("Opaque surface overrides require a Building Model.");
        var byBoundary=model.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
        var result=new Dictionary<string,EawOpaqueEnvelopeOverride>(StringComparer.Ordinal);
        foreach(var group in rows.GroupBy(x=>x.BoundaryId,StringComparer.Ordinal))
        {
            if(!byBoundary.TryGetValue(group.Key,out var boundary))throw new InvalidOperationException($"Opaque override target boundary '{group.Key}' does not exist in Building Model.");
            var max=group.Max(x=>x.Priority);var winners=group.Where(x=>x.Priority==max).ToArray();
            var signatures=winners.Select(x=>$"{x.Construction.Role}|{x.Construction.ShortName}|{x.Construction.ThermalPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin:R}").Distinct(StringComparer.Ordinal).ToArray();
            if(signatures.Length>1)throw new InvalidOperationException($"Contradictory Opaque Overrides target boundary '{group.Key}' at equal priority {max}.");
            var winner=winners[0];var expected=EawResolvedEpbModelMaterializer.ResolveRole(boundary);
            if(winner.Construction.Role!=expected)throw new InvalidOperationException($"Opaque override boundary '{group.Key}' resolves to role {expected}, but construction override was authored as {winner.Construction.Role}.");
            result[group.Key]=winner;diagnostics.Add($"OPAQUE_OVERRIDE:{group.Key}:{winner.Construction.ShortName}:priority={winner.Priority}");
        }
        return result;
    }

    private static IReadOnlyDictionary<string,EawWindowEnvelopeOverride> ResolveWindowOverrides(
        BuildingModelSnapshot? model,
        EawAssignedWindowConstruction? defaultWindow,
        IEnumerable<EawWindowEnvelopeOverride> overrides,
        List<string> diagnostics)
    {
        var rows=overrides.Where(x=>x is not null).ToArray();
        if(rows.Length==0)return new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal);
        if(model is null)throw new InvalidOperationException("Window overrides require a Building Model.");
        var known=model.Openings.Select(x=>x.OpeningId).ToHashSet(StringComparer.Ordinal);
        var result=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal);
        foreach(var group in rows.GroupBy(x=>x.OpeningId,StringComparer.Ordinal))
        {
            if(!known.Contains(group.Key))throw new InvalidOperationException($"Window override target opening '{group.Key}' does not exist in Building Model.");
            var max=group.Max(x=>x.Priority);var winners=group.Where(x=>x.Priority==max).ToArray();
            string Sig(EawWindowEnvelopeOverride x)=>string.Join("|",x.Construction?.ShortName??"inherit",x.FixedShadingFactorHeating?.ToString("R")??"",x.FixedShadingFactorCooling?.ToString("R")??"",x.ActivatedSolarEnergyTransmittance?.ToString("R")??"",x.ActivatedDaylightTransmittance?.ToString("R")??"",x.SolarProtectionControl,x.SolarProtectionType,x.SolarProtectionHourlyControl,x.SolarProtectionLowGtotJustification,string.Join(";",x.FixedShadingGeometry.Select(g=>$"{g.ElementId}:{g.Kind}:{g.Side}:{g.ProjectionMetres:R}:{g.OffsetMetres:R}:{g.Extension1Metres:R}:{g.Extension2Metres:R}:{g.WidthMetres:R}:{g.HeightMetres:R}")));
            if(winners.Select(Sig).Distinct(StringComparer.Ordinal).Count()>1)throw new InvalidOperationException($"Contradictory Window Overrides target opening '{group.Key}' at equal priority {max}.");
            var winner=winners[0];
            if(winner.Construction is not null && winner.Construction.Role!=EawConstructionRole.Window)throw new InvalidOperationException($"Window override for '{group.Key}' must use Window role construction.");
            if(winner.Construction is null && defaultWindow is null && winner.FixedShadingFactorHeating is null && winner.FixedShadingFactorCooling is null && winner.ActivatedSolarEnergyTransmittance is null)throw new InvalidOperationException($"Window override '{group.Key}' has no effective property and no default Window construction exists.");
            static void Frac(double? v,string n,string id){if(v.HasValue && (!double.IsFinite(v.Value)||v.Value<0||v.Value>1))throw new InvalidOperationException($"{n} for window '{id}' must be within 0..1.");}
            Frac(winner.FixedShadingFactorHeating,"FixedShadingFactorHeating",group.Key);Frac(winner.FixedShadingFactorCooling,"FixedShadingFactorCooling",group.Key);Frac(winner.ActivatedSolarEnergyTransmittance,"ActivatedSolarEnergyTransmittance",group.Key);
            result[group.Key]=winner;diagnostics.Add($"WINDOW_OVERRIDE:{group.Key}:{winner.Construction?.ShortName??"inherit"}:priority={winner.Priority}:fixedH={winner.FixedShadingFactorHeating?.ToString("0.###")??"inherit"}:fixedC={winner.FixedShadingFactorCooling?.ToString("0.###")??"inherit"}:solar={winner.SolarProtectionType}");
        }
        return result;
    }

    private const double ThermalBridgeAllocationAbsoluteToleranceWattsPerKelvin = 1e-9;
    private const double ThermalBridgeAllocationRelativeTolerance = 1e-9;

    private static void ValidateThermalBridgeAllocations(
        BuildingModelSnapshot model,
        IReadOnlyList<EawAssignedLinearThermalBridge> linear,
        IReadOnlyList<EawAssignedPointThermalBridge> point,
        List<string> diagnostics)
    {
        var knownZones = model.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
        foreach (var bridge in linear)
            ValidateOneAllocation(bridge.JunctionId ?? bridge.Performance.BridgeId, bridge.Performance.ConductanceWattsPerKelvin, bridge.ResolvedZoneIds, bridge.ResolvedZoneAllocations, knownZones, model.Zones.Count, diagnostics);
        foreach (var bridge in point)
            ValidateOneAllocation(bridge.Performance.BridgeId, bridge.Performance.PointThermalTransmittanceWattsPerKelvin, bridge.ResolvedZoneIds, bridge.ResolvedZoneAllocations, knownZones, model.Zones.Count, diagnostics);
    }

    private static void ValidateOneAllocation(
        string bridgeId,
        double globalConductanceWattsPerKelvin,
        IReadOnlyList<string> declaredZoneIds,
        IReadOnlyList<EawThermalBridgeZoneAllocation> allocations,
        IReadOnlySet<string> knownZones,
        int zoneCount,
        List<string> diagnostics)
    {
        if (!double.IsFinite(globalConductanceWattsPerKelvin))
        {
            diagnostics.Add($"ERROR:THERMAL_BRIDGE_GLOBAL_CONDUCTANCE_NONFINITE:{bridgeId}");
            return;
        }

        if (allocations.Count == 0)
        {
            // One explicitly owned zone is unambiguous. A one-zone model is also unambiguous.
            if (declaredZoneIds.Count == 1 || (declaredZoneIds.Count == 0 && zoneCount == 1)) return;
            diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_REQUIRED:{bridgeId}:owners={declaredZoneIds.Count}:zones={zoneCount}");
            return;
        }

        var duplicate = allocations.GroupBy(x => x.ZoneId, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null) diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_DUPLICATE:{bridgeId}:{duplicate.Key}");
        foreach (var allocation in allocations)
        {
            if (string.IsNullOrWhiteSpace(allocation.ZoneId) || !knownZones.Contains(allocation.ZoneId))
                diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_UNKNOWN_ZONE:{bridgeId}:{allocation.ZoneId}");
            if (!double.IsFinite(allocation.ConductanceWattsPerKelvin))
                diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_NONFINITE:{bridgeId}:{allocation.ZoneId}");
            if (declaredZoneIds.Count > 0 && !declaredZoneIds.Contains(allocation.ZoneId, StringComparer.Ordinal))
                diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_OUTSIDE_OWNERSHIP:{bridgeId}:{allocation.ZoneId}");
        }
        var sum = allocations.Sum(x => x.ConductanceWattsPerKelvin);
        var tolerance = ThermalBridgeAllocationAbsoluteToleranceWattsPerKelvin + ThermalBridgeAllocationRelativeTolerance * Math.Max(1d, Math.Abs(globalConductanceWattsPerKelvin));
        if (Math.Abs(sum - globalConductanceWattsPerKelvin) > tolerance)
            diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_SUM_MISMATCH:{bridgeId}:allocated={sum:0.############}:global={globalConductanceWattsPerKelvin:0.############}:tol={tolerance:0.############}");
    }

    public static EpbHeatFlowDirection DirectionFor(EawConstructionRole role) => role switch
    {
        EawConstructionRole.Roof => EpbHeatFlowDirection.Upward,
        EawConstructionRole.GroundFloor or EawConstructionRole.InterzoneFloor or EawConstructionRole.FloorOverOutdoorAir or EawConstructionRole.FloorOverUnconditionedSpace => EpbHeatFlowDirection.Downward,
        _ => EpbHeatFlowDirection.Horizontal,
    };

    public static double StaticArealHeatCapacity(EpbOpaqueConstruction construction)
    {
        ArgumentNullException.ThrowIfNull(construction);
        var value=construction.Layers.Sum(layer => layer switch
        {
            EpbMaterialLayer m when m.DynamicProperty is not null => m.ThicknessMetres * m.DynamicProperty.DensityKilogramsPerCubicMetre * m.DynamicProperty.SpecificHeatCapacityJoulesPerKilogramKelvin,
            _ => 0d,
        });
        if(!(value>0d)||!double.IsFinite(value)) throw new InvalidOperationException($"Construction '{construction.Id}' has no complete positive κ_static = Σρcd.");
        return value;
    }

    /// <summary>Compatibility alias retained for existing callers that historically computed Σρcd.</summary>
    public static double ArealHeatCapacity(EpbOpaqueConstruction construction) => StaticArealHeatCapacity(construction);

    /// <summary>κ_int,eff from the conditioned-zone side using the EN ISO 13786 detailed transfer-matrix method at 24 h.</summary>
    public static double InteriorEffectiveArealHeatCapacity(EpbOpaqueConstruction construction,EawConstructionRole role)
    {
        ArgumentNullException.ThrowIfNull(construction);
        // EAW authoring is exterior -> interior. Reversal makes side 1 the conditioned-zone interior.
        var performance=Iso13786Calculator.CalculateDetailedReversed(construction,24d*3600d,1d,DirectionFor(role));
        var value=performance.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin;
        if(!(value>0d)||!double.IsFinite(value)) throw new InvalidOperationException($"ISO 13786 returned invalid κ_int,eff={value} for '{construction.Id}'.");
        return value;
    }

    public static double DefaultSkyViewFactor(EawConstructionRole role) => role switch
    {
        EawConstructionRole.Roof => 1.0,
        EawConstructionRole.ExternalWall or EawConstructionRole.Door or EawConstructionRole.Window => 0.5,
        _ => 0.0,
    };

    public static string Report(EawConstructionAssignment assignment)
    {
        static string F(double? v) => v.HasValue ? v.Value.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture) : "N/A";
        var lines = new List<string>{"Construction Assignment — resolved construction set",
            "Shortname | Role | Connection | Direction | Rc/Rc,eff | κcalc | κresolved | Mass | αsol | g | U | hci | hri | hce | hre | Fsky | Nodes | Owner"};
        foreach(var r in assignment.Summary)
            lines.Add($"{r.ShortName} | {r.Role} | {r.ConnectionType} | {r.ResolvedHeatFlowDirection?.ToString() ?? "N/A"} | {F(r.EffectiveComponentResistanceSquareMetreKelvinPerWatt ?? r.ComponentResistanceSquareMetreKelvinPerWatt)} | {F(r.CalculatedArealHeatCapacityJoulesPerSquareMetreKelvin)} | {F(r.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin)} | {r.MassDistributionClass?.ToString() ?? "N/A"} | {F(r.SolarAbsorptance)} | {F(r.SolarEnergyTransmittance)} | {F(r.ThermalTransmittanceWattsPerSquareMetreKelvin)} | {F(r.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin)} | {F(r.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin)} | {F(r.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin)} | {F(r.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin)} | {F(r.SkyViewFactor)} | {r.NodeCount} | {r.ValueOwner}");
        lines.Add($"Linear bridges: {assignment.LinearThermalBridges.Count}; Σ(l·ψ)={assignment.TotalLinearThermalBridgeConductanceWattsPerKelvin:0.###} W/K");
        lines.Add($"Point bridges: {assignment.PointThermalBridges.Count}; Σχ={assignment.TotalPointThermalBridgeConductanceWattsPerKelvin:0.###} W/K");
        lines.Add($"Opaque addressed overrides: {assignment.ResolvedOpaqueOverridesByBoundaryId.Count}");
        foreach(var ov in assignment.ResolvedOpaqueOverridesByBoundaryId.Values.OrderBy(x=>x.BoundaryId,StringComparer.Ordinal)) lines.Add($"- {ov.BoundaryId} -> {ov.Construction.ShortName} ({ov.Construction.Role}); priority={ov.Priority}");
        lines.Add($"Window addressed overrides: {assignment.ResolvedWindowOverridesByOpeningId.Count}");
        foreach(var ov in assignment.ResolvedWindowOverridesByOpeningId.Values.OrderBy(x=>x.OpeningId,StringComparer.Ordinal)) lines.Add($"- {ov.OpeningId} -> {ov.Construction?.ShortName??"inherit construction"}; fixedH={F(ov.FixedShadingFactorHeating)}; fixedC={F(ov.FixedShadingFactorCooling)}; solar={ov.SolarProtectionType}; monthly-control={ov.SolarProtectionControl}; hourly-control={ov.SolarProtectionHourlyControl}; low-gTot-justification={(string.IsNullOrWhiteSpace(ov.SolarProtectionLowGtotJustification)?"none":ov.SolarProtectionLowGtotJustification)}; priority={ov.Priority}");
        if(assignment.GroundOverride is not null) lines.Add($"Ground override: {assignment.GroundOverride.ContactType?.ToString() ?? "AUTO"}");
        lines.AddRange(assignment.Diagnostics.Select(x=>"Diagnostic: "+x));
        return string.Join(Environment.NewLine,lines);
    }
}
