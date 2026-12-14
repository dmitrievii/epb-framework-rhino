using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.OibRl6_2025;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.BuildingIntegration;

public sealed record ZonePhysicsUseSpec(
    string ZoneId,
    string ZoneName,
    string UsageProfileId,
    double HeatingSetpointCelsius,
    double? CoolingSetpointCelsius,
    ConstructionMassClass ConstructionMassClass,
    bool IsHeated,
    bool IsCooled,
    bool IsResidential,
    int? NumberOfDwellingUnits = null,
    double? NetFloorAreaSquareMetres = null);

public sealed record BuildingPhysicsOverrides(
    double? OutdoorWallU = null,
    double? RoofU = null,
    double? GroundWallU = null,
    double? GroundFloorU = null,
    double? ExteriorFloorU = null,
    double? WindowU = null,
    double? WindowG = null,
    double? WindowVisibleTransmittance = null,
    double? EffectiveGlazingFraction = null,
    string? GlazingTypeId = null)
{
    /// <summary>Optional standard-calculated construction property. A connected scalar U override remains higher priority.</summary>
    public EpbConstructionThermalPerformance? OutdoorWallConstruction { get; init; }
    public EpbConstructionThermalPerformance? RoofConstruction { get; init; }
    public EpbConstructionThermalPerformance? ExteriorFloorConstruction { get; init; }
    /// <summary>Optional EN ISO 10077-1 whole-window thermal performance. Scalar WindowU remains higher priority.</summary>
    public EpbFenestrationThermalPerformance? WindowConstruction { get; init; }
}

public sealed record BuildingPhysicsMaterializationRequest(
    BuildingModelSnapshot Model,
    string PresetId,
    ZonePhysicsUseSpec DefaultZoneUse,
    IReadOnlyDictionary<string, ZonePhysicsUseSpec>? ZoneUses = null,
    string DefaultGlazingTypeId = "B01",
    double EffectiveGlazingFraction = 0.70,
    BuildingPhysicsOverrides? Overrides = null);

public sealed record BuildingPhysicsSurfacePropertyRow(
    string SurfaceElementId,
    string ZoneId,
    string SurfaceClass,
    string BoundaryCondition,
    double AreaSquareMetres,
    double AzimuthDegrees,
    double TiltDegrees,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double TemperatureCorrectionHeating,
    double TemperatureCorrectionCooling,
    double? SolarEnergyTransmittance,
    double? VisibleTransmittance,
    string ValueSource,
    string Note);

public sealed record BuildingPhysicsDiagnostic(string Severity, string Code, string Message, string? ObjectId = null);

public sealed record BuildingPhysicsMaterializationResult(
    BuildingDefinition? Building,
    IReadOnlyList<EawUseZone> Zones,
    IReadOnlyList<OpaqueEnvelopeElement> OpaqueElements,
    IReadOnlyList<TransparentEnvelopeElement> TransparentElements,
    IReadOnlyList<BuildingPhysicsSurfacePropertyRow> SurfaceProperties,
    IReadOnlyList<BuildingPhysicsDiagnostic> Diagnostics,
    OibEnvelopePreset Preset,
    B8110WindowDefault GlazingType,
    BuildingPhysicsOverrides EffectiveOverrides,
    double EffectiveGlazingFraction,
    bool IsValid)
{
    public string Report
    {
        get
        {
            static string F(double value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            static double U(double? scalar, EpbConstructionThermalPerformance? construction, double fallback) =>
                scalar ?? construction?.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin ?? fallback;
            static string Src(double? scalar, EpbConstructionThermalPerformance? construction) =>
                scalar.HasValue ? "project U override" : construction is not null ? $"{construction.StandardId} calculated construction" : "OIB preset fallback physical U / legal limit";
            var lines = new List<string>
            {
                $"Building physics preset: {Preset.DisplayName}",
                $"Source: {Preset.SourceReference}",
                $"Zones: {Zones.Count}",
                $"Opaque surfaces: {OpaqueElements.Count}",
                $"Windows: {TransparentElements.Count}",
                "Assigned thermal properties:",
                $"- U wall: {F(U(EffectiveOverrides.OutdoorWallU, EffectiveOverrides.OutdoorWallConstruction, Preset.OutdoorWallU))} W/(m²K) [{Src(EffectiveOverrides.OutdoorWallU, EffectiveOverrides.OutdoorWallConstruction)}]",
                $"- U roof / external ceiling: {F(U(EffectiveOverrides.RoofU, EffectiveOverrides.RoofConstruction, Preset.RoofOrCeilingOutdoorU))} W/(m²K) [{Src(EffectiveOverrides.RoofU, EffectiveOverrides.RoofConstruction)}]",
                $"- U ground wall: {F(EffectiveOverrides.GroundWallU ?? Preset.GroundWallU)} W/(m²K) [{(EffectiveOverrides.GroundWallU.HasValue ? "project U override" : "OIB preset fallback physical U / legal limit")}]",
                $"- U ground floor: {F(EffectiveOverrides.GroundFloorU ?? Preset.GroundFloorU)} W/(m²K) [{(EffectiveOverrides.GroundFloorU.HasValue ? "project U override" : "OIB preset fallback physical U / legal limit")}]",
                $"- U floor over outdoor air: {F(U(EffectiveOverrides.ExteriorFloorU, EffectiveOverrides.ExteriorFloorConstruction, Preset.ExteriorFloorU))} W/(m²K) [{Src(EffectiveOverrides.ExteriorFloorU, EffectiveOverrides.ExteriorFloorConstruction)}]",
                $"- Uw whole window, residential: {F(EffectiveOverrides.WindowU ?? EffectiveOverrides.WindowConstruction?.ThermalTransmittanceWattsPerSquareMetreKelvin ?? Preset.ResidentialWindowU)} W/(m²K) [{WindowUSource(EffectiveOverrides)}]",
                $"- Uw whole window, non-residential: {F(EffectiveOverrides.WindowU ?? EffectiveOverrides.WindowConstruction?.ThermalTransmittanceWattsPerSquareMetreKelvin ?? Preset.NonResidentialWindowU)} W/(m²K) [{WindowUSource(EffectiveOverrides)}]",
                $"- Glazing type: {GlazingType.Id} — {GlazingType.DisplayName} [{(string.IsNullOrWhiteSpace(EffectiveOverrides.GlazingTypeId) ? "default B 8110 authoring seed" : "project override")}]",
                $"- Ug glazing: {F(GlazingType.GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin)} W/(m²K) [ÖNORM B 8110-6-1 Table 15; not whole-window Uw]",
                $"- g glazing: {F(EffectiveOverrides.WindowG ?? GlazingType.SolarEnergyTransmittance)} [-] [{(EffectiveOverrides.WindowG.HasValue ? "project override" : "catalog")}]",
                $"- Tv glazing: {F(EffectiveOverrides.WindowVisibleTransmittance ?? GlazingType.VisibleTransmittance)} [-] [{(EffectiveOverrides.WindowVisibleTransmittance.HasValue ? "project override" : "catalog")}]",
                $"- Effective glazing fraction fg: {F(EffectiveGlazingFraction)} [-] [{(EffectiveOverrides.EffectiveGlazingFraction.HasValue ? "project override" : "preset/catalog")}]",
                "Thermal mass by zone:",
            };
            foreach (var group in Zones.GroupBy(x => x.ConstructionMassClass).OrderBy(x => x.Key.ToString(), StringComparer.Ordinal))
            {
                var factor = MassCapacityFactorWhPerCubicMetreKelvin(group.Key);
                var effectiveWhPerK = group.Sum(x => factor * x.ConditionedGrossVolumeCubicMetres);
                lines.Add($"- {group.Key}: {F(factor)} Wh/(m³K); {group.Count()} zone(s); ΣCeff={F(effectiveWhPerK / 1000.0)} kWh/K [ÖNORM B 8110-6-1 §10.1.2]");
            }
            lines.Add("Resolved surface classes:");
            foreach (var group in SurfaceProperties.GroupBy(x => x.SurfaceClass).OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var u = string.Join(", ", group.Select(x => F(x.ThermalTransmittanceWattsPerSquareMetreKelvin)).Distinct(StringComparer.Ordinal));
                var g = string.Join(", ", group.Where(x => x.SolarEnergyTransmittance.HasValue).Select(x => F(x.SolarEnergyTransmittance!.Value)).Distinct(StringComparer.Ordinal));
                lines.Add($"- {group.Key}: {group.Count()} surface(s); U={u} W/(m²K){(string.IsNullOrWhiteSpace(g) ? string.Empty : $"; g={g}")}");
            }
            lines.Add($"Status: {(IsValid ? "PASS" : "FAIL-CLOSED")}");
            lines.AddRange(Diagnostics.Select(x => $"{x.Severity} {x.Code}: {x.Message}"));
            return string.Join(Environment.NewLine, lines);
        }
    }

    private static string WindowUSource(BuildingPhysicsOverrides overrides) =>
        overrides.WindowU.HasValue ? "project U override" :
        overrides.WindowConstruction is not null ? $"{overrides.WindowConstruction.StandardId} calculated window construction" :
        "OIB preset fallback physical U / legal limit";

    private static double MassCapacityFactorWhPerCubicMetreKelvin(ConstructionMassClass massClass) => massClass switch
    {
        ConstructionMassClass.Light => 10.0,
        ConstructionMassClass.Medium => 20.0,
        ConstructionMassClass.Heavy => 30.0,
        _ => 0.0,
    };
}

/// <summary>
/// Converts the stable BuildingCreator topology into EAW calculation inputs without collapsing zones.
/// Every envelope element retains its source ZoneId.  External, ground and conditioned-adjacent
/// boundaries are treated explicitly; unresolved or unmodelled-interior boundaries fail closed.
/// </summary>
public static class BuildingPhysicsMaterializer
{
    public static BuildingPhysicsMaterializationResult Materialize(BuildingPhysicsMaterializationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Model);
        var diagnostics = new List<BuildingPhysicsDiagnostic>();
        var preset = OibEnvelopePresetCatalog.Resolve(request.PresetId);
        var overrides = request.Overrides ?? new BuildingPhysicsOverrides();
        var glazingTypeId = string.IsNullOrWhiteSpace(overrides.GlazingTypeId) ? request.DefaultGlazingTypeId : overrides.GlazingTypeId!;
        if (!B8110PublicWindowCatalog.TryResolve(glazingTypeId, out var windowType))
            throw new ArgumentOutOfRangeException(nameof(request.DefaultGlazingTypeId), glazingTypeId, "Unknown ÖNORM B 8110-6-1 Table-15 glazing type.");
        var effectiveGlazingFraction = overrides.EffectiveGlazingFraction ?? request.EffectiveGlazingFraction;
        if (!(effectiveGlazingFraction > 0 && effectiveGlazingFraction <= 1) || !double.IsFinite(effectiveGlazingFraction))
            throw new ArgumentOutOfRangeException(nameof(request.EffectiveGlazingFraction), "Effective glazing fraction must be within (0,1].");
        if (overrides.WindowG is { } gOverride && (!(gOverride >= 0 && gOverride <= 1) || !double.IsFinite(gOverride)))
            throw new ArgumentOutOfRangeException(nameof(request.Overrides), "Window g override must be within [0,1].");
        if (overrides.WindowVisibleTransmittance is { } tvOverride && (!(tvOverride >= 0 && tvOverride <= 1) || !double.IsFinite(tvOverride)))
            throw new ArgumentOutOfRangeException(nameof(request.Overrides), "Window visible-transmittance override must be within [0,1].");

        foreach (var source in request.Model.Validation.Where(x => x.Severity == ValidationSeverity.Error))
            diagnostics.Add(Error("EAW-BC-UPSTREAM", source.Text, source.EntityId));
        if (!request.Model.IsValid)
            diagnostics.Add(Error("EAW-BC-MODEL", "BuildingCreator model is not valid; EAW materialization remains fail-closed."));

        var useMap = request.ZoneUses ?? new Dictionary<string, ZonePhysicsUseSpec>(StringComparer.Ordinal);
        var zones = new List<EawUseZone>();
        var useByZone = new Dictionary<string, ZonePhysicsUseSpec>(StringComparer.Ordinal);
        foreach (var z in request.Model.Zones.OrderBy(x => x.LevelIndex).ThenBy(x => x.ComponentIndex).ThenBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            var use = useMap.TryGetValue(z.ZoneId, out var specific) ? specific : request.DefaultZoneUse with { ZoneId = z.ZoneId };
            if (string.IsNullOrWhiteSpace(use.UsageProfileId))
            {
                diagnostics.Add(Error("EAW-BC-ZONEUSE", $"Zone '{z.ZoneId}' has no usage profile.", z.ZoneId));
                continue;
            }
            var name = string.IsNullOrWhiteSpace(use.ZoneName) ? $"Zone {zones.Count + 1}" : use.ZoneName;
            var zoneId = new ZoneId(z.ZoneId);
            zones.Add(new EawUseZone(
                zoneId, name, new UsageProfileId(use.UsageProfileId), z.FloorAreaM2, z.VolumeM3,
                use.ConstructionMassClass, null, use.IsHeated, use.IsCooled,
                Provenance(EvidenceType.DesignValue, "BuildingCreator/ZoneGeometry"), use.NetFloorAreaSquareMetres));
            useByZone[z.ZoneId] = use;
        }

        ValidateAdjacentZoneSetpoints(request.Model, useByZone, diagnostics);

        var boundaries = request.Model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        var opaque = new List<OpaqueEnvelopeElement>();
        var transparent = new List<TransparentEnvelopeElement>();
        var rows = new List<BuildingPhysicsSurfacePropertyRow>();

        foreach (var element in request.Model.SurfaceElements.OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal))
        {
            if (!boundaries.TryGetValue(element.ParentBoundaryId, out var boundary))
            {
                diagnostics.Add(Error("EAW-BC-BOUNDARY", $"Surface '{element.SurfaceElementId}' references missing boundary '{element.ParentBoundaryId}'.", element.SurfaceElementId));
                continue;
            }
            if (!useByZone.TryGetValue(element.ZoneId, out var zoneUse))
            {
                diagnostics.Add(Error("EAW-BC-ZONE", $"Surface '{element.SurfaceElementId}' references missing materialized zone '{element.ZoneId}'.", element.SurfaceElementId));
                continue;
            }

            if (element.Condition == BoundaryConditionKind.Unresolved)
            {
                diagnostics.Add(Error("EAW-BC-UNRESOLVED", $"Boundary '{boundary.BoundaryId}' is Unresolved; the BuildingCreator topology must classify it before EAW materialization.", boundary.BoundaryId));
                continue;
            }

            // BuildingCreator explicitly classifies InteriorUnmodelledSpace as an adiabatic
            // topology boundary.  Such sides arise, for example, when a valid conditioned zone
            // shares a construction cut with a disconnected/unzoned residual volume.  They are
            // not part of the external/ground B 8110 thermal envelope and must therefore not
            // invalidate an otherwise closed EAW model.  Preserve the topology upstream, but do
            // not manufacture a pseudo-exterior heat-transfer element here.
            if (element.Condition == BoundaryConditionKind.InteriorUnmodelledSpace)
            {
                continue;
            }

            // Conditioned-adjacent interfaces belong to the BuildingCreator zone topology, not to
            // the external thermal envelope. The current B 8110 production kernel has no
            // source-closed inter-zone heat-flow term; unequal setpoints are guarded separately
            // by ValidateAdjacentZoneSetpoints(). Do not inject these interfaces as pseudo-exterior
            // opaque elements merely to make a geometry closure counter balance.
            if (element.Condition is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding)
                continue;

            if (element.Kind is SurfaceElementKind.Window or SurfaceElementKind.Rooflight)
            {
                if (element.Condition != BoundaryConditionKind.Outdoors)
                {
                    diagnostics.Add(Error("EAW-BC-WINDOW-BOUNDARY", $"Transparent element '{element.SurfaceElementId}' is not outdoors; current EAW transparent public route is OutdoorAir only.", element.SurfaceElementId));
                    continue;
                }
                var u = ResolveWindowU(preset, zoneUse, overrides);
                var windowG = overrides.WindowG ?? windowType.SolarEnergyTransmittance;
                var windowTv = overrides.WindowVisibleTransmittance ?? windowType.VisibleTransmittance;
                var core = new TransparentEnvelopeElement(
                    new ElementId(element.SurfaceElementId), new ZoneId(element.ZoneId), element.SurfaceElementId,
                    BoundaryType.OutdoorAir, element.AreaM2, effectiveGlazingFraction, u,
                    windowG, element.AzimuthDegrees, element.TiltDegrees,
                    new SolarShadingDefinition(ShadingControlMode.None, 1.0, 1.0),
                    Provenance(EvidenceType.NormativeDefault, $"{preset.SourceReference}; {windowType.SourceReference}"));
                transparent.Add(core);
                rows.Add(new BuildingPhysicsSurfacePropertyRow(element.SurfaceElementId, element.ZoneId,
                    element.Kind.ToString(), element.Condition.ToString(), element.AreaM2, element.AzimuthDegrees, element.TiltDegrees,
                    u, 1.0, 1.0, windowG, windowTv,
                    overrides.WindowU.HasValue || overrides.WindowG.HasValue || overrides.WindowVisibleTransmittance.HasValue
                        ? "Project override + normative catalog"
                        : overrides.WindowConstruction is not null ? $"{overrides.WindowConstruction.StandardId} + {windowType.SourceReference}" : preset.SourceReference,
                    $"Solar properties: {windowType.Id} / {windowType.SourceReference}; fg={effectiveGlazingFraction:0.###}"));
                continue;
            }

            if (element.Kind is not (SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor or SurfaceElementKind.Door))
            {
                diagnostics.Add(Error("EAW-BC-KIND", $"Surface kind '{element.Kind}' is not supported by the automatic EAW building-physics adapter.", element.SurfaceElementId));
                continue;
            }

            try
            {
                if (boundary.Role == BoundaryRole.Mixed)
                    diagnostics.Add(new BuildingPhysicsDiagnostic("Warning", "EAW-BC-MIXED-DOMINANT",
                        $"Curved boundary '{boundary.BoundaryId}' is geometrically mixed and is resolved from integrated local-normal areas (wall={boundary.WallLikeAreaM2:F2} m², roof={boundary.RoofLikeAreaM2:F2} m², floor={boundary.FloorLikeAreaM2:F2} m²).", boundary.BoundaryId));
                var resolved = ResolveOpaque(boundary, element, preset, overrides, request.Model.GroundElevationM);
                opaque.Add(new OpaqueEnvelopeElement(
                    new ElementId(element.SurfaceElementId), new ZoneId(element.ZoneId), element.SurfaceElementId,
                    resolved.Boundary, element.AreaM2, resolved.U, resolved.Fh, resolved.Fc,
                    boundary.AzimuthDegrees, boundary.TiltDegrees,
                    Provenance(EvidenceType.NormativeDefault, resolved.Source),
                    resolved.MaxCorrectedU, resolved.MaxCorrectedU));
                rows.Add(new BuildingPhysicsSurfacePropertyRow(element.SurfaceElementId, element.ZoneId,
                    resolved.SurfaceClass, element.Condition.ToString(), element.AreaM2, boundary.AzimuthDegrees, boundary.TiltDegrees,
                    resolved.U, resolved.Fh, resolved.Fc, null, null,
                    resolved.Source, resolved.Note));
            }
            catch (Exception ex)
            {
                diagnostics.Add(Error("EAW-BC-OPAQUE", ex.Message, element.SurfaceElementId));
            }
        }

        var adiabaticInteriorBoundaries = request.Model.Boundaries
            .Where(x => x.Condition == BoundaryConditionKind.InteriorUnmodelledSpace)
            .ToArray();
        if (adiabaticInteriorBoundaries.Length > 0)
        {
            diagnostics.Add(new BuildingPhysicsDiagnostic(
                "Information",
                "EAW-BC-UNZONED-ADIABATIC",
                $"{adiabaticInteriorBoundaries.Length} boundary side(s), ΣA={adiabaticInteriorBoundaries.Sum(x => x.GrossAreaM2):F2} m², face unmodelled/unzoned interior space and are retained as adiabatic BuildingCreator topology; they are excluded from the external/ground EAW envelope."));
        }

        var externalEnvelope = opaque.Where(x => IsExternal(x.BoundaryType)).Sum(x => x.AreaSquareMetres)
            + transparent.Where(x => IsExternal(x.BoundaryType)).Sum(x => x.GrossAreaSquareMetres);
        var totalGfa = zones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
        var totalVolume = zones.Sum(x => x.ConditionedGrossVolumeCubicMetres);
        var storeys = Math.Max(1, request.Model.Storeys.Count == 0 ? request.Model.Zones.Select(x => x.LevelIndex).DefaultIfEmpty(0).Max() + 1 : request.Model.Storeys.Count);
        var dwellings = useByZone.Values.Where(x => x.NumberOfDwellingUnits.HasValue).Sum(x => x.NumberOfDwellingUnits ?? 0);
        var building = zones.Count == 0 ? null : new BuildingDefinition(
            "Generated Building", totalGfa, totalVolume, externalEnvelope, storeys,
            Provenance(EvidenceType.DesignValue, "BuildingCreator+BuildingPhysicsPreset"),
            ReferenceFloorAreaBasis.GrossFloorAreaFactor,
            zones.All(x => x.ConditionedNetFloorAreaSquareMetres.HasValue) ? zones.Sum(x => x.ConditionedNetFloorAreaSquareMetres!.Value) : null,
            dwellings > 0 ? dwellings : null);

        var valid = building is not null && diagnostics.All(x => !string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
        return new BuildingPhysicsMaterializationResult(building, zones, opaque, transparent, rows, diagnostics, preset, windowType, overrides, effectiveGlazingFraction, valid);
    }

    private static void ValidateAdjacentZoneSetpoints(BuildingModelSnapshot model, IReadOnlyDictionary<string, ZonePhysicsUseSpec> uses, List<BuildingPhysicsDiagnostic> diagnostics)
    {
        foreach (var b in model.Boundaries.Where(x => x.Condition == BoundaryConditionKind.AdjacentZone && !string.IsNullOrWhiteSpace(x.AdjacentZoneId)))
        {
            if (string.CompareOrdinal(b.ZoneId, b.AdjacentZoneId) >= 0) continue;
            if (!uses.TryGetValue(b.ZoneId, out var a) || !uses.TryGetValue(b.AdjacentZoneId, out var c)) continue;
            var hDiff = Math.Abs(a.HeatingSetpointCelsius - c.HeatingSetpointCelsius);
            var coolingComparable = a.CoolingSetpointCelsius.HasValue && c.CoolingSetpointCelsius.HasValue;
            var cDiff = coolingComparable ? Math.Abs(a.CoolingSetpointCelsius!.Value - c.CoolingSetpointCelsius!.Value) : 0.0;
            if (hDiff > 1e-9 || cDiff > 1e-9 || a.IsHeated != c.IsHeated || a.IsCooled != c.IsCooled)
                diagnostics.Add(new BuildingPhysicsDiagnostic(
                    "Information",
                    "EAW-BC-INTERZONE-TOPOLOGY",
                    $"Adjacent conditioned zones '{b.ZoneId}' and '{b.AdjacentZoneId}' retain distinct conditioning criteria (ΔθH={hDiff:0.###} K, ΔθC={(coolingComparable?cDiff.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture):"N/A")}). No software-only temperature-equivalence gate is applied; the stable pair '{b.PairId}' is retained for downstream ISO 52016 Annex-D coupling.",
                    b.PairId));
        }
    }

    private static double ResolveWindowU(OibEnvelopePreset preset, ZonePhysicsUseSpec zoneUse, BuildingPhysicsOverrides overrides)
    {
        if (overrides.WindowU is { } u) return ValidateU(u, "Window U override");
        if (overrides.WindowConstruction is { } construction)
        {
            construction.Validate();
            if (construction.ProductKind != EpbFenestrationProductKind.Window)
                throw new InvalidOperationException($"Window Construction expects a window performance, received {construction.ProductKind}.");
            return ValidateU(construction.ThermalTransmittanceWattsPerSquareMetreKelvin, $"{construction.StandardId} window construction");
        }
        // OIB 4.5.1 distinguishes residential and non-residential windows. The public GH adapter
        // resolves this from the authoritative B 8110 usage-profile group and passes it explicitly;
        // no naming-convention inference is permitted here.
        return zoneUse.IsResidential ? preset.ResidentialWindowU : preset.NonResidentialWindowU;
    }

    private sealed record OpaqueResolution(BoundaryType Boundary, string SurfaceClass, double U, double Fh, double Fc, double? MaxCorrectedU, string Source, string Note);

    private static BoundaryRole ResolveDominantRole(BoundaryRecord boundary)
    {
        if (boundary.Role is not (BoundaryRole.Mixed or BoundaryRole.Unknown)) return boundary.Role;
        double wall = Math.Max(0.0, boundary.WallLikeAreaM2);
        double roof = Math.Max(0.0, boundary.RoofLikeAreaM2);
        double floor = Math.Max(0.0, boundary.FloorLikeAreaM2);
        double total = wall + roof + floor;
        if (total <= 1.0e-9) return BoundaryRole.Unknown;
        if (wall >= roof && wall >= floor) return BoundaryRole.Wall;
        if (roof >= floor) return BoundaryRole.Roof;
        return BoundaryRole.Floor;
    }

    private static OpaqueResolution ResolveOpaque(BoundaryRecord boundary, SurfaceElementRecord element, OibEnvelopePreset preset, BuildingPhysicsOverrides ov, double groundElevation)
    {
        var role = ResolveDominantRole(boundary);
        if (role == BoundaryRole.Unknown)
            throw new InvalidOperationException($"Boundary '{boundary.BoundaryId}' has no resolvable geometric role.");

        if (element.Condition == BoundaryConditionKind.Ground)
        {
            var isWall = role == BoundaryRole.Wall;
            if (!isWall && role is not (BoundaryRole.Floor or BoundaryRole.Ceiling))
                throw new InvalidOperationException($"Ground boundary '{boundary.BoundaryId}' has unsupported role '{role}'.");
            var correction = B8110GroundTemperatureCorrectionCatalog.Resolve(isWall, boundary.MinimumElevationM, boundary.MaximumElevationM, groundElevation);
            var u = isWall ? (ov.GroundWallU ?? preset.GroundWallU) : (ov.GroundFloorU ?? preset.GroundFloorU);
            return new OpaqueResolution(BoundaryType.Ground, isWall ? "Ground wall" : "Ground floor", ValidateU(u, "Ground U"),
                correction.HeatingFactor, correction.CoolingFactor, correction.MaximumCorrectedTransmittanceWattsPerSquareMetreKelvin,
                $"{preset.SourceReference}; {correction.SourceReference}", correction.DisplayName);
        }

        if (element.Condition == BoundaryConditionKind.AdjacentZone)
        {
            var horizontal = role is BoundaryRole.Roof or BoundaryRole.Ceiling or BoundaryRole.Floor;
            var u = horizontal ? preset.AdjacentUnitCeilingU : preset.AdjacentUnitWallU;
            return new OpaqueResolution(BoundaryType.ConditionedAdjacentZone, horizontal ? "Conditioned adjacent ceiling/floor" : "Conditioned adjacent wall",
                u, 1.0, 1.0, null, preset.SourceReference, "Excluded from external transmission by the current EAW kernel; retained for geometry/topology closure.");
        }
        if (element.Condition == BoundaryConditionKind.AdjacentBuilding)
        {
            var horizontal = role is BoundaryRole.Roof or BoundaryRole.Ceiling or BoundaryRole.Floor;
            var u = horizontal ? preset.AdjacentUnitCeilingU : preset.AdjacentUnitWallU;
            return new OpaqueResolution(BoundaryType.ConditionedAdjacentBuilding, horizontal ? "Conditioned adjacent building ceiling/floor" : "Conditioned adjacent building wall",
                u, 1.0, 1.0, null, preset.SourceReference, "Excluded from external transmission by the current EAW kernel; retained for geometry/topology closure.");
        }
        if (element.Condition != BoundaryConditionKind.Outdoors)
            throw new InvalidOperationException($"Boundary condition '{element.Condition}' has no automatic source-backed public route.");

        // OIB 4.5.1 explicitly treats roof slopes >60° from horizontal as walls.
        if (role == BoundaryRole.Wall || (role is BoundaryRole.Roof or BoundaryRole.Ceiling && boundary.TiltDegrees > 60.0))
        {
            var resolved = ResolvePhysicalU(ov.OutdoorWallU, ov.OutdoorWallConstruction, preset.OutdoorWallU, "Wall U");
            return new OpaqueResolution(BoundaryType.OutdoorAir, "External wall", resolved.U, 1.0, 1.0, null, resolved.Source, $"{resolved.Note} OIB external-wall maximum remains the regulatory reference; roof slope >60° is treated as wall.");
        }
        if (role is BoundaryRole.Roof or BoundaryRole.Ceiling)
        {
            var resolved = ResolvePhysicalU(ov.RoofU, ov.RoofConstruction, preset.RoofOrCeilingOutdoorU, "Roof U");
            return new OpaqueResolution(BoundaryType.OutdoorAir, "Roof / external ceiling", resolved.U, 1.0, 1.0, null, resolved.Source, $"{resolved.Note} OIB roof/ceiling maximum remains the regulatory reference.");
        }
        if (role == BoundaryRole.Floor)
        {
            var resolved = ResolvePhysicalU(ov.ExteriorFloorU, ov.ExteriorFloorConstruction, preset.ExteriorFloorU, "Exterior floor U");
            return new OpaqueResolution(BoundaryType.OutdoorAir, "Floor over outdoor air", resolved.U, 1.0, 1.0, null, resolved.Source, $"{resolved.Note} OIB ceiling/floor-over-outdoor-air maximum remains the regulatory reference.");
        }
        throw new InvalidOperationException($"Outdoor boundary '{boundary.BoundaryId}' has unsupported role '{role}'.");
    }

    private sealed record PhysicalUResolution(double U, string Source, string Note);

    private static PhysicalUResolution ResolvePhysicalU(
        double? scalarOverride,
        EpbConstructionThermalPerformance? calculatedConstruction,
        double presetFallback,
        string name)
    {
        if (scalarOverride is { } explicitU)
            return new PhysicalUResolution(ValidateU(explicitU, name), "Project U override", "Explicit scalar project/product U override has highest priority.");
        if (calculatedConstruction is not null)
        {
            var u = ValidateU(calculatedConstruction.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin, name);
            return new PhysicalUResolution(u, $"{calculatedConstruction.StandardId}; {calculatedConstruction.Source.StandardId}", "Physical U resolved from the connected standard-calculated construction; direction-independent component U uses its horizontal result.");
        }
        return new PhysicalUResolution(ValidateU(presetFallback, name), "OIB-Richtlinie 6:2025 preset", "OIB preset value is intentionally used as the fallback physical surface U when no override/resolved construction is supplied, and simultaneously remains the legal maximum/reference value.");
    }

    private static double ValidateU(double value, string name)
    {
        if (!(value > 0) || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "U-value must be finite and >0 W/(m²K).");
        return value;
    }

    private static bool IsExternal(BoundaryType t) => t is BoundaryType.OutdoorAir or BoundaryType.Ground or BoundaryType.UnconditionedSpace;
    private static ValueProvenance Provenance(EvidenceType evidence, string source) => new(evidence, source);
    private static BuildingPhysicsDiagnostic Error(string code, string message, string? objectId = null) => new("Error", code, message, objectId);
    private static BuildingPhysicsDiagnostic Warning(string code, string message, string? objectId = null) => new("Warning", code, message, objectId);
}
