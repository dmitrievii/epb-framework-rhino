using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Parameters;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.OibRl6_2025;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Source-backed bridge from BuildingCreator topology to the existing EAW typed building contract.
/// Geometry is not recalculated here: stable zone/surface identities are preserved and only physical
/// properties required by the AT2025 calculation are materialized.
/// </summary>
public sealed class BuildingPhysicsPresetComponent : GH_Component
{
    private static readonly At2025UsageProfileService UsageProfiles = new(new At2025ClimateDataRepository());

    public BuildingPhysicsPresetComponent() : base(
        "Building Physics Preset", "Physics",
        "Assigns source-backed OIB envelope properties to a Zone Generator model and materializes typed EAW Building + Zones without collapsing thermal zones. Optional glazing/product changes are supplied through Physics Override.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("F31A35E9-7E65-4A53-9E1C-D92A20BB2D01");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Legacy direct BuildingCreator-to-physics bridge; Zone Manager and Construction Set own the standard workflow.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model", "Model", "Typed BuildingModelSnapshot from Zone Generator.", GH_ParamAccess.item);
        p.AddTextParameter("Preset", "Preset", "Source-backed OIB envelope design preset.", GH_ParamAccess.item);
        p.AddTextParameter("Usage Profile", "Profile", "ÖNORM B 8110-5 usage-profile ID. One value applies to all zones; alternatively provide one profile ID per generated zone.", GH_ParamAccess.list);
        p.AddBooleanParameter("Heated", "H", "Optional. One value applies to all zones; otherwise one value per generated zone. Unconnected defaults to heated.", GH_ParamAccess.list);
        p.AddBooleanParameter("Cooled", "C", "Optional. One value applies to all zones; otherwise one value per generated zone. Unconnected = Auto: installed cooling availability is resolved later from the technical-system assignment. A cooling comfort criterion does not imply an installed cooling system.", GH_ParamAccess.list);
        p.AddTextParameter("Thermal Mass", "Mass", "One value applies to all zones; otherwise one per zone: Light, Medium or Heavy.", GH_ParamAccess.list);
        p.AddGenericParameter("Physics Override", "Override", "Optional Physics Override payload including glazing type / window product data. Unconnected = use source-backed preset/catalog authoring defaults.", GH_ParamAccess.item);
        p.AddBooleanParameter("Run", "Run", "Materialize building physics and typed EAW objects.", GH_ParamAccess.item);
        for (var i = 0; i < 8; i++) p[i].Optional = i != 0;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(EawParameterFactory.Create("eaw.gh.building"), "Building", "Building", "Typed EAW Building. Connect directly to Model.", GH_ParamAccess.item);
        p.AddParameter(EawParameterFactory.Create("eaw.gh.zone"), "Zones", "Zones", "Typed EAW zones in stable generator order. Connect directly to System Presets.", GH_ParamAccess.list);
        p.AddGenericParameter("Surface Properties", "Surfaces", "Machine-readable per-surface building-physics properties and source provenance.", GH_ParamAccess.list);
        p.AddTextParameter("Zone Map", "Zone Map", "Stable zone index → ZoneId → function/profile map.", GH_ParamAccess.list);
        p.AddParameter(EawParameterFactory.Create("eaw.gh.diagnostics"), "Diagnostics", "Diagnostics", "Fail-closed authoring diagnostics.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Readable preset, zone and envelope materialization report.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Preset", new[]
        {
            Item("OIB 6:2025 — New building minimum", "OIB_2025_NEW_BUILDING_MINIMUM", true),
            Item("OIB 6:2025 — Renovation method 2", "OIB_2025_RENOVATION_METHOD_2", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Usage Profile", new[]
        {
            Item("Office", "OFFICE", true),
            Item("Residential — 1–2 units", "WG_1_2", false),
            Item("Residential — 3–9 units", "WG_3_9", false),
            Item("Residential — 10+ units", "WG_10_PLUS", false),
            Item("Education", "EDUCATION", false), Item("Hospital", "HOSPITAL", false),
            Item("Care home", "HOME", false), Item("Hotel / pension", "HOTEL", false),
            Item("Restaurant", "RESTAURANT", false), Item("Event / multipurpose", "EVENT", false),
            Item("Sports", "SPORTS", false), Item("Retail", "RETAIL", false),
        });
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 3, "Heated", true);
        // Cooling is automatic by default. The optional Boolean is an explicit availability override only;
        // unconnected C is resolved later from actual H 5058 technical-system ownership.
        // A profile cooling criterion never creates an installed system.
        EawCanvasControlFactory.ScheduleValueList(document, this, 5, "Thermal Mass", new[]
        {
            Item("Light", "Light", false), Item("Medium", "Medium", true), Item("Heavy", "Heavy", false),
        });
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 7, "Run", false);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var run = EawDataAccess.Boolean(da, 7, false);
        if (!run)
        {
            SetMessage("Ready");
            da.SetData(5, "Building Physics Preset\nStatus: Run is False.");
            return;
        }

        try
        {
            var snapshot = Unwrap<BuildingModelSnapshot>(EawDataAccess.Object(da, 0))
                ?? throw new ArgumentException("A valid Zone Generator Building Model is required.");
            var orderedZones = snapshot.Zones.OrderBy(x => x.LevelIndex).ThenBy(x => x.ComponentIndex).ThenBy(x => x.ZoneId, StringComparer.Ordinal).ToArray();
            var profileIds = Expand(ReadTextList(da, 2), orderedZones.Length, "OFFICE", "Usage Profile");
            var profiles = profileIds.Select(id => UsageProfiles.Resolve(new UsageProfileId(id))).ToArray();
            var zoneUses = profiles.Select(profile => new EawZoneUseData(
                profile, "NormativeProfile", profile.HeatingSetpointCelsius, profile.CoolingSetpointCelsius,
                profile.HygienicAirChangePerHour, profile.InternalGainsHeatingWattsPerSquareMetre,
                profile.InternalGainsCoolingWattsPerSquareMetre, false)).ToArray();
            var heated = Expand(ReadBoolList(da, 3), orderedZones.Length, true, "Heated");
            var rawCooled = ReadBoolList(da, 4);
            var coolingModes = rawCooled.Count == 0
                ? Enumerable.Repeat(EawCoolingAvailabilityMode.Auto, orderedZones.Length).ToArray()
                : Expand(rawCooled, orderedZones.Length, "Cooled").Select(x => x ? EawCoolingAvailabilityMode.Available : EawCoolingAvailabilityMode.Unavailable).ToArray();
            // Building Physics owns the authoring intent, not system availability. AUTO starts uncooled
            // in this provisional physical object and is resolved by Model after technical systems are assigned.
            var cooled = coolingModes.Select(x => x == EawCoolingAvailabilityMode.Available).ToArray();
            var masses = Expand(ReadTextList(da, 5), orderedZones.Length, "Medium", "Thermal Mass");

            var specs = new Dictionary<string, ZonePhysicsUseSpec>(StringComparer.Ordinal);
            for (var i = 0; i < orderedZones.Length; i++)
            {
                var data = zoneUses[i];
                var mass = ParseMass(masses[i]);
                var zoneName = string.IsNullOrWhiteSpace(data.SourceProfile.Name) ? $"Zone {i + 1}" : $"{data.SourceProfile.Name} {i + 1}";
                specs[orderedZones[i].ZoneId] = new ZonePhysicsUseSpec(
                    orderedZones[i].ZoneId, zoneName, data.SourceProfile.Id.Value,
                    data.HeatingSetpointCelsius, data.CoolingSetpointCelsius, mass,
                    heated[i], cooled[i], data.SourceProfile.Group == UsageProfileGroup.Residential);
            }

            var presetId = EawDataAccess.Text(da, 1, "OIB_2025_NEW_BUILDING_MINIMUM");
            var overrides = Unwrap<BuildingPhysicsOverrides>(EawDataAccess.Object(da, 6));
            var defaultSpec = specs.Values.First();
            var materialized = BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(
                snapshot, presetId, defaultSpec, specs, "B01", 0.70, overrides));

            var diagnostics = materialized.Diagnostics.Select(x => new EawDiagnosticEntry(x.Code, x.Severity, x.Message, x.ObjectId, null)).ToList();
            if (!materialized.IsValid || materialized.Building is null)
            {
                foreach (var d in diagnostics.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)))
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Error, d.Message);
                da.SetData(4, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Building Physics Preset", diagnostics)));
                da.SetData(5, materialized.Report);
                SetMessage("FAIL-CLOSED");
                return;
            }

            var units = new EawGeometryUnitContext("Meters", 1.0, "BuildingCreator/SI");
            var coreById = materialized.Zones.ToDictionary(x => x.Id.Value, StringComparer.Ordinal);
            var zoneWrappers = orderedZones.Select((z, i) =>
            {
                var core = coreById[z.ZoneId];
                var closedArea = snapshot.Boundaries.Where(x => x.ZoneId == z.ZoneId).Sum(x => x.GrossAreaM2);
                var geo = new EawZoneGeometryDescriptor(1, z.FloorAreaM2, z.VolumeM3, closedArea, 1, z.GeometryRevision, "BuildingCreatorZoneFloorArea", units);
                var data = zoneUses[i];
                return new EawZone($"{core.Name}: BGF={z.FloorAreaM2:0.###} m², V={z.VolumeM3:0.###} m³", EawFingerprint.Of(new { core, z.GeometryRevision, data }), false)
                {
                    CoreZone = core, Geometry = geo, ZoneUseData = data, CoolingAvailabilityMode = coolingModes[i],
                };
            }).ToArray();

            var rowByElement = materialized.SurfaceProperties.ToDictionary(x => x.SurfaceElementId, StringComparer.Ordinal);
            var opaqueWrappers = materialized.OpaqueElements.Select(e =>
            {
                var row = rowByElement[e.Id.Value];
                var source = snapshot.SurfaceElements.First(x => x.SurfaceElementId == e.Id.Value);
                return new EawOpaqueSurface($"{row.SurfaceClass}: {row.AreaSquareMetres:0.###} m², U={row.ThermalTransmittanceWattsPerSquareMetreKelvin:0.###}", EawFingerprint.Of(row), false)
                {
                    CoreElement = e,
                    Geometry = new EawSurfaceGeometryDescriptor(row.AreaSquareMetres, row.AzimuthDegrees, row.TiltDegrees, source.GeometryRevision, units),
                    ConstructionFingerprint = EawFingerprint.Of(new { row.ThermalTransmittanceWattsPerSquareMetreKelvin, row.ValueSource }),
                    SurfaceClass = row.SurfaceClass,
                    AdjacentZoneId = snapshot.Boundaries.First(x => x.BoundaryId == source.ParentBoundaryId).AdjacentZoneId,
                    TemperatureCorrectionSourceClosed = true,
                    OpaqueSolarColour = "Grey",
                    OpaqueSolarSource = e.BoundaryType == BoundaryType.OutdoorAir ? "Automatic" : "None",
                };
            }).ToArray();

            // Thermal-envelope closure is not zone-solid closure. Conditioned-adjacent interfaces
            // are retained in BuildingCreator topology but intentionally excluded from the external
            // B 8110 envelope. Compare only Outdoor/Ground parent boundaries against their
            // materialized net opaque + transparent areas.
            var thermalBoundaries = snapshot.Boundaries
                .Where(x => x.Condition is BoundaryConditionKind.Outdoors or BoundaryConditionKind.Ground)
                .ToArray();
            var totalClosed = thermalBoundaries.Sum(x => x.GrossAreaM2);
            var opaqueArea = materialized.OpaqueElements.Sum(x => x.AreaSquareMetres);
            var transparentArea = materialized.TransparentElements.Sum(x => x.GrossAreaSquareMetres);
            var residual = totalClosed - opaqueArea - transparentArea;
            var relative = totalClosed > 0 ? Math.Abs(residual) / totalClosed : 0.0;
            var materializedIds = materialized.OpaqueElements.Select(x => x.Id.Value)
                .Concat(materialized.TransparentElements.Select(x => x.Id.Value))
                .ToHashSet(StringComparer.Ordinal);
            var uncovered = thermalBoundaries
                .Where(b => !snapshot.SurfaceElements.Any(s => s.ParentBoundaryId == b.BoundaryId && materializedIds.Contains(s.SurfaceElementId)))
                .Select(b => b.ZoneId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var duplicates = snapshot.SurfaceElements.GroupBy(x => x.SurfaceElementId, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            var completeness = new EawEnvelopeCompleteness(totalClosed, opaqueArea, transparentArea, opaqueArea + transparentArea,
                residual, relative, relative <= 1e-6 && uncovered.Length == 0 && duplicates.Length == 0, uncovered, duplicates);
            if (!completeness.IsComplete)
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-BC-ENVELOPE", $"Generated external/ground thermal envelope does not close after materialization: residual={residual:0.######} m²; relative={relative:P4}; uncovered-zone-count={uncovered.Length}."));

            var building = new EawBuilding(
                $"Generated building: {zoneWrappers.Length} zone(s), Aenv={materialized.Building.ThermalEnvelopeAreaSquareMetres:0.###} m²",
                EawFingerprint.Of(new { materialized.Building, materialized.OpaqueElements, materialized.TransparentElements }), false)
            {
                CoreBuilding = materialized.Building,
                Zones = materialized.Zones,
                ZoneContracts = zoneWrappers,
                OpaqueSurfaces = opaqueWrappers,
                OpaqueElements = materialized.OpaqueElements,
                TransparentElements = materialized.TransparentElements,
                EnvelopeCompleteness = completeness,
            };

            var zoneMap = orderedZones.Select((z, i) => $"{i}: {z.ZoneId} → {zoneUses[i].SourceProfile.Name} [{zoneUses[i].SourceProfile.Id.Value}], H={heated[i]}, cooling criterion={(profiles[i].CoolingSetpointCelsius is { } criterion ? criterion.ToString("0.###") + " °C" : "n/a")}, installed cooling={coolingModes[i]}").ToArray();
            var diagValue = EawDiagnosticsFactory.Build("Building Physics Preset", diagnostics);
            da.SetData(0, new EawBuildingGoo(building));
            da.SetDataList(1, zoneWrappers.Select(x => new EawZoneGoo(x)));
            da.SetDataList(2, materialized.SurfaceProperties.Cast<object>());
            da.SetDataList(3, zoneMap);
            da.SetData(4, new EawDiagnosticsGoo(diagValue));
            da.SetData(5, materialized.Report + Environment.NewLine + $"External/ground envelope closure residual: {residual:0.######} m² ({relative:P4})");
            SetMessage(diagnostics.Any(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)) ? "FAIL-CLOSED" : $"{zoneWrappers.Length} zones");
        }
        catch (Exception ex)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
            var d = EawDiagnosticsFactory.Build("Building Physics Preset", new[] { EawDiagnosticsFactory.Error("EAW-BC-GH", ex.Message) });
            da.SetData(4, new EawDiagnosticsGoo(d));
            da.SetData(5, "Building Physics Preset\nStatus: ERROR\n" + ex);
            SetMessage("ERROR");
        }
    }

    private void SetMessage(string text)
    {
#if !GRASSHOPPER_STUBS
        Message = text;
#endif
    }

    private static EawValueListItemSpec Item(string label, string value, bool selected) => new(label, $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"", selected);

    private static T? Unwrap<T>(object? raw) where T : class
    {
        if (raw is T direct) return direct;
        if (raw is IGH_Goo goo && goo.ScriptVariable() is T scripted) return scripted;
        return null;
    }

    private static IReadOnlyList<bool> ReadBoolList(IGH_DataAccess da, int index)
    {
        var values = new List<bool>();
        da.GetDataList(index, values);
        return values;
    }

    private static IReadOnlyList<string> ReadTextList(IGH_DataAccess da, int index)
    {
        var values = new List<string>();
        da.GetDataList(index, values);
        return values;
    }

    private static T[] Expand<T>(IReadOnlyList<T> values, int count, string name)
    {
        if (count == 0) return Array.Empty<T>();
        if (values.Count == 1) return Enumerable.Repeat(values[0], count).ToArray();
        if (values.Count == count) return values.ToArray();
        throw new ArgumentException($"{name} must contain either one value or exactly {count} values (one per generated zone); received {values.Count}.");
    }

    private static T[] Expand<T>(IReadOnlyList<T> values, int count, T fallback, string name)
    {
        if (values.Count == 0) return Enumerable.Repeat(fallback, count).ToArray();
        return Expand(values, count, name);
    }

    private static ConstructionMassClass ParseMass(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "light" => ConstructionMassClass.Light,
        "heavy" => ConstructionMassClass.Heavy,
        _ => ConstructionMassClass.Medium,
    };
}
