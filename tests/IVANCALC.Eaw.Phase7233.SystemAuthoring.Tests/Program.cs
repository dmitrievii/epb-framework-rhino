using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;

var failures = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else failures.Add($"FAIL {name}: {detail}");
}

var model = new BuildingModelSnapshot
{
    ModelId = "PHASE-7.23.3-AUTHORING",
    IsValid = true,
    Zones = new[]
    {
        new ZoneRecord { ZoneId="Z01", BuildingId="B1", StoreyId="S1", LevelIndex=0, ComponentIndex=0, ExternalKey="Zone 01", SourceGroup="Test", FloorAreaM2=50, VolumeM3=150 },
        new ZoneRecord { ZoneId="Z02", BuildingId="B1", StoreyId="S1", LevelIndex=0, ComponentIndex=1, ExternalKey="Zone 02", SourceGroup="Test", FloorAreaM2=45, VolumeM3=135 },
    }
};

var manager = new ZoneManagerComponent();
var da = new GH_TestDataAccess().WithInput(0, model);
manager.TestSolve(da);
var plan = (EawZoneAssignmentPlan)da.Data[0]!;
var canonical = plan.CanonicalTechnicalSystems;
Check(!plan.IsPlaceholder && plan.Systems is not null && !plan.Systems.IsPlaceholder, "existing Assignment Plan numerical contract preserved");
Check(canonical is not null, "Assignment Plan carries canonical technical-system production seam");
if (canonical is not null)
{
    Check(canonical.SchemaVersion == "7.23.3-production-authoring-seam-1", "canonical production seam schema frozen", canonical.SchemaVersion);
    Check(canonical.BuildingModelId == model.ModelId, "canonical seam owns exact Building Model");
    Check(canonical.NumericalProviderAuthoritative, "H505x numerical provider remains authoritative");
    Check(canonical.NumericalProviderId.Contains("H505X", StringComparison.Ordinal), "numerical-provider identity explicit", canonical.NumericalProviderId);
    Check(canonical.ZoneServices.Count == model.Zones.Count * 3, "per-zone H/C/V authoring ownership emitted", canonical.ZoneServices.Count.ToString());

    foreach (var zone in model.Zones)
    {
        var h = canonical.Find(new(zone.ZoneId), "Heating")!;
        var c = canonical.Find(new(zone.ZoneId), "Cooling")!;
        var v = canonical.Find(new(zone.ZoneId), "Ventilation")!;
        Check(h.State == EawTechnicalSystemAuthoringState.CanonicalResolved, $"{zone.ZoneId} Heating resolves canonical path", h.State.ToString());
        Check(h.EmissionIds.Count > 0 && h.CircuitIds.Count > 0 && h.PlantIds.Count > 0 && h.GeneratorUnitIds.Count > 0, $"{zone.ZoneId} Heating exposes Emission/Circuit/Plant/Generator ownership");
        Check(c.State == EawTechnicalSystemAuthoringState.CanonicalResolved, $"{zone.ZoneId} Cooling resolves canonical path", c.State.ToString());
        Check(c.EmissionIds.Count > 0 && c.CircuitIds.Count > 0 && c.PlantIds.Count > 0 && c.GeneratorUnitIds.Count > 0, $"{zone.ZoneId} Cooling exposes Emission/Circuit/Plant/Generator ownership");
        Check(v.State == EawTechnicalSystemAuthoringState.ProviderOnly, $"{zone.ZoneId} natural Ventilation stays provider-only instead of fabricating air topology", v.State.ToString());
    }
    Check(canonical.AreConditioningBranchesResolved, "default H/C conditioning branches are canonical-resolved");
    Check(canonical.CanonicalModel.ZoneEmissionAssignments.Count >= model.Zones.Count * 2, "canonical model contains zone emission assignments");
    Check(plan.Systems!.Cooling.Count == 0, "residential H5058 numerical applicability remains unchanged while Cooling authoring is retained");
    var coolingOwners = model.Zones.Select(z => canonical.Find(new(z.ZoneId), "Cooling")!.PlantIds.Single()).Distinct(StringComparer.Ordinal).ToArray();
    Check(coolingOwners.Length == 1, "one Stage-G authoring source owns one shared Cooling Plant across both zones", string.Join(",", coolingOwners));
    Check(canonical.Find(new("Z01"), "Cooling")!.SourceId.Contains("7.23.3", StringComparison.Ordinal), "canonical Cooling ownership is explicitly Phase-7.23.3 sourced");
}

// Explicit NOT_INSTALLED is represented by absence of canonical emission ownership while the current
// production calculation route remains valid and unchanged.
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
typeof(ZoneManagerComponent).GetMethod("SetMode", flags)!.Invoke(manager, new object[] { "Systems" });
typeof(ZoneManagerComponent).GetMethod("SetSystemService", flags)!.Invoke(manager, new object[] { "Heating", "NOT_INSTALLED" });
var noHeatDa = new GH_TestDataAccess().WithInput(0, model);
manager.TestSolve(noHeatDa);
var noHeatPlan = (EawZoneAssignmentPlan)noHeatDa.Data[0]!;
var noHeatCanonical = noHeatPlan.CanonicalTechnicalSystems;
Check(!noHeatPlan.IsPlaceholder && noHeatPlan.Systems is not null && !noHeatPlan.Systems.IsPlaceholder, "NOT_INSTALLED keeps current production Assignment Plan valid");
Check(noHeatPlan.Systems!.Heating.Count == 0, "NOT_INSTALLED does not fabricate H5056 heating systems");
Check(noHeatCanonical is not null, "NOT_INSTALLED still emits canonical authoring seam");
if (noHeatCanonical is not null)
{
    foreach (var zone in model.Zones)
    {
        var h = noHeatCanonical.Find(new(zone.ZoneId), "Heating")!;
        Check(h.State == EawTechnicalSystemAuthoringState.NotInstalled, $"{zone.ZoneId} Heating authoring state is explicit NOT_INSTALLED", h.State.ToString());
        Check(h.EmissionIds.Count == 0 && h.CircuitIds.Count == 0 && h.PlantIds.Count == 0 && h.GeneratorUnitIds.Count == 0, $"{zone.ZoneId} NOT_INSTALLED owns no canonical physical nodes");
        Check(!noHeatCanonical.CanonicalModel.IsHeated(new(zone.ZoneId)), $"{zone.ZoneId} canonical conditioning semantics derive Heating=false from no emission");
    }
}

// Direct electric heating is a valid collapsed topology: Generator -> Emission -> Zone, no fake hydronic circuit.
// Use a fresh editor instance so this regression verifies the canonical route independently of the prior NOT_INSTALLED UI-state mutation.
var directManager = new ZoneManagerComponent();
var directInitDa = new GH_TestDataAccess().WithInput(0, model);
directManager.TestSolve(directInitDa);
typeof(ZoneManagerComponent).GetMethod("SetMode", flags)!.Invoke(directManager, new object[] { "Systems" });
typeof(ZoneManagerComponent).GetMethod("SetSystemService", flags)!.Invoke(directManager, new object[] { "Heating", "DIRECT_ELECTRIC" });
var directDa = new GH_TestDataAccess().WithInput(0, model);
directManager.TestSolve(directDa);
var directPlan = (EawZoneAssignmentPlan)directDa.Data[0]!;
var directCanonical = directPlan.CanonicalTechnicalSystems ?? throw new InvalidOperationException("direct-electric canonical seam missing");
Check(true, "direct-electric route emits canonical seam");
foreach (var zone in model.Zones)
{
    var h = directCanonical.Find(new(zone.ZoneId), "Heating")!;
    Check(h.State == EawTechnicalSystemAuthoringState.CanonicalResolved, $"{zone.ZoneId} direct-electric path complete", h.State.ToString());
    Check(h.EmissionIds.Count > 0 && h.CircuitIds.Count == 0 && h.GeneratorUnitIds.Count > 0 && h.PlantIds.Count > 0, $"{zone.ZoneId} direct-electric route has no fabricated distribution circuit");
}
Check(directPlan.Systems!.Heating.Count > 0, "direct-electric H5056 numerical systems remain production-owned");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"FAILED: {failures.Count}/{checks}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

Console.WriteLine($"PHASE 7.23.3 CANONICAL SYSTEM AUTHORING / PRODUCTION SEAM PASS: {checks}/{checks}");
return 0;
