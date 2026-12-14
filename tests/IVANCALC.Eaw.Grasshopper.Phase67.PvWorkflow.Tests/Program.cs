using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

var failures = new List<string>();
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

var document = new GH_Document();
var systemsWorkflow = EawWorkflowBuilder.Resolve("SYSTEMS_RENEWABLES");
Check(EawWorkflowBuilder.Create(systemsWorkflow, document, new System.Drawing.PointF(0, 0)) == systemsWorkflow.Nodes.Count,
    "Systems & Renewables workflow component count", $"count={systemsWorkflow.Nodes.Count}");
var workflowPv = document.Objects.OfType<PhotovoltaicComponent>().SingleOrDefault();
var workflowManager = document.Objects.OfType<ZoneManagerComponent>().SingleOrDefault();
Check(workflowPv is not null && workflowManager is not null, "PV workflow nodes", "Stage-D PV/Zone Manager node missing");
if (workflowPv is not null && workflowManager is not null)
{
    var roofIn=workflowPv.Params.Input.Single(x=>x.Name=="PV Surfaces");
    Check(roofIn.Sources.Count == 1 && roofIn.Sources[0].Name == "Roof",
        "Roof -> PV workflow wire", "Zone Generator Roof output is not wired to PV Surfaces.");
    var pvOut=workflowPv.Params.Output.Single(x=>x.Name=="Photovoltaic");
    var pvIn=workflowManager.Params.Input.Single(x=>x.Name=="Photovoltaic");
    Check(pvIn.Sources.Count == 1 && ReferenceEquals(pvIn.Sources[0], pvOut),
        "PV -> Zone Manager workflow wire", "Photovoltaic output is not wired to Zone Manager.");
}
var pvAreaControl = EawStandardControlCatalog.ForComponent("eaw.renewable.photovoltaic").SingleOrDefault(x => x.InputSlot == 0);
Check(pvAreaControl is { Kind: EawStandardControlKind.NumberSlider, Minimum: 0.0, Maximum: 10000.0, Value: 0.0 },
    "PV area default slider contract", pvAreaControl?.ToString() ?? "missing");

var areaPv = Solve<EawPhotovoltaicSystemGoo>(new EawRenewablePhotovoltaicComponent(),
    new GH_TestDataAccess().WithInput(0, 20.0));
Check(areaPv.Value.Data is { IndependentTechnicalGeneration: true, SourceInputsClosed: true },
    "independent PV contract", areaPv.Value.Summary);
Check(Math.Abs((areaPv.Value.Data?.TotalAreaSquareMetres ?? 0) - 20.0) < 1e-12 &&
      Math.Abs((areaPv.Value.Data?.TotalPeakPowerKilowatts ?? 0) - 3.0) < 1e-12 &&
      Math.Abs((areaPv.Value.Data?.ModuleEfficiency ?? 0) - 0.15) < 1e-12 &&
      Math.Abs((areaPv.Value.Data?.SystemPerformanceFactor ?? 0) - 0.80) < 1e-12,
    "monocrystalline roof-mounted defaults", areaPv.Value.Summary);
Check(areaPv.Value.Data?.PvSurfaces.Count == 1 &&
      Math.Abs(areaPv.Value.Data.PvSurfaces[0].TiltDegrees) < 1e-12,
    "numeric area horizontal assumption", areaPv.Value.Summary);
Check(areaPv.Value.Data?.PeakPowerPartition.TotalPeakPowerKilowatts == 0.0,
    "no invented legal PV partition", areaPv.Value.Summary);

var south45 = new SurfaceGeometryProxy(10_000_000, 0, -0.7071067811865476, 0.7071067811865476, "PV-S45");
var surfacePv = Solve<EawPhotovoltaicSystemGoo>(new EawRenewablePhotovoltaicComponent(),
    new GH_TestDataAccess().WithInput(1, new object[] { south45 }));
Check(Math.Abs((surfacePv.Value.Data?.TotalAreaSquareMetres ?? 0) - 10.0) < 1e-9 &&
      Math.Abs((surfacePv.Value.Data?.PvSurfaces[0].TiltDegrees ?? 0) - 45.0) < 1e-6,
    "surface-derived area and tilt", surfacePv.Value.Summary);

// Phase 7.23.11 Repair2 regression: GH_Surface-like goo must preserve its Value/Brep
// orientation before a potentially lossy ScriptVariable cast.  The two proxies deliberately
// disagree: Value points upward, ScriptVariable points downward.
var preservedFace = new SurfaceGeometryProxy(10_000_000, 0, -0.7071067811865476, 0.7071067811865476, "PV-GH-VALUE");
var lossyScriptFace = new SurfaceGeometryProxy(10_000_000, 0, 0.7071067811865476, -0.7071067811865476, "PV-GH-SCRIPT");
var wrappedSurfacePv = Solve<EawPhotovoltaicSystemGoo>(new PhotovoltaicComponent(),
    new GH_TestDataAccess().WithInput(0, new object[] { new SurfaceValueGoo(preservedFace, lossyScriptFace) }));
Check(wrappedSurfacePv.Value.Data?.PvSurfaces.Count == 1 &&
      (wrappedSurfacePv.Value.Data.PvSurfaces[0].ActiveNormalZ ?? -1.0) > 0.0 &&
      Math.Abs(wrappedSurfacePv.Value.Data.PvSurfaces[0].TiltDegrees - 45.0) < 1e-6,
    "GH_Surface Value preserves Brep active-face orientation before ScriptVariable", wrappedSurfacePv.Value.Summary);

var standardFree = Solve<EawPhotovoltaicSystemGoo>(new PhotovoltaicComponent(),
    new GH_TestDataAccess().WithInput(1, 20.0).WithInput(2, "MONOCRYSTALLINE_SILICON").WithInput(3, "FREE_STANDING")
        .WithInput(4, 35.0).WithInput(5, 180.0));
var method6Free = Solve<EawPhotovoltaicSystemGoo>(new PhotovoltaicComponent(),
    new GH_TestDataAccess().WithInput(1, 20.0).WithInput(2, "MONOCRYSTALLINE_SILICON").WithInput(3, "REAR_FREE_EN15316_METHOD6")
        .WithInput(4, 35.0).WithInput(5, 180.0));
Check(Math.Abs((standardFree.Value.Data?.SystemPerformanceFactor ?? -1.0) - 0.82)<1e-12,
    "explicit H5056 free-standing PV fPVA=0.82",standardFree.Value.Summary);
Check(Math.Abs((method6Free.Value.Data?.SystemPerformanceFactor ?? -1.0) - 1.00)<1e-12,
    "explicit EN 15316-4-3 Method 6 rear-free PV fperf=1.00",method6Free.Value.Summary);
Check(method6Free.Value.Data is { SourceInputsClosed:true } &&
      (method6Free.Value.Data.SourceNote.Contains("EN 15316-4-3:2017",StringComparison.Ordinal)) &&
      (method6Free.Value.Data.InstallationType=="REAR_FREE_EN15316_METHOD6"),
    "EN Method 6 provenance and persistent PV choice carried through typed system",method6Free.Value.Summary);
Check(Math.Abs((method6Free.Value.Data?.TotalPeakPowerKilowatts ?? -1.0) -
    (standardFree.Value.Data?.TotalPeakPowerKilowatts ?? 1.0))<1e-12,
    "changing explicit PV factor does not modify peak power",method6Free.Value.Summary);

var pvNationalKwh = IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(
    100.0, standardFree.Value.Data!.TotalPeakPowerKilowatts, standardFree.Value.Data.SystemPerformanceFactor, 1.0);
var pvEnMethod6Kwh = IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(
    100.0, method6Free.Value.Data!.TotalPeakPowerKilowatts, method6Free.Value.Data.SystemPerformanceFactor, 1.0);
Check(Math.Abs(pvEnMethod6Kwh - pvNationalKwh / 0.82)<1e-10,
    "one PV equation retains explicitly selected fperf=1.00 versus national fPVA=0.82",
    $"EN={pvEnMethod6Kwh:R}, AT={pvNationalKwh:R}");

var officeUse = Solve<EawZoneUseGoo>(new EawProfileZoneUseComponent(), new GH_TestDataAccess().WithInput(0, "OFFICE"));
var officeZone = Solve<EawZoneGoo>(new EawGeometryZoneComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { new ZoneGeometryProxy(120_000_000, 300_000_000_000, 50_000_000, 1, "OFFICE-PV") })
    .WithInput(1, "Office PV").WithInput(2, officeUse).WithInput(3, true).WithInput(4, true).WithInput(5, true).WithInput(6, "Medium"));
var systems = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, "DISTRICT_HEATING")
    .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION").WithInput(3, "MECHANICAL_AIR_RENEWAL")
    .WithInput(4, new object[] { areaPv }));
Check(systems.Value.Photovoltaic.Count == 1 && ReferenceEquals(systems.Value.Photovoltaic[0].Data, areaPv.Value.Data),
    "System Presets carries PV independently", systems.Value.Summary);
Check(systems.Value.Battery.Count == 0,
    "System Presets battery remains zero/source-open", $"battery-count={systems.Value.Battery.Count}");

var load = Constant(100.0);
var generation = Constant(30.0);
var ledger = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
{
    new(H5050EnergyUse.OperationalElectricity, H5050EnergyCarrier.Electricity, load, "phase6.7-load"),
    new(H5050EnergyUse.PhotovoltaicTechnicalGeneration, H5050EnergyCarrier.Electricity, generation, "phase6.7-pv", true),
});
var scenario = new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(
    H5050ScenarioKind.RealSiteClimate, ledger, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
    load, load, 100.0, true, "Phase6.7"));
Nearly(scenario.FinalEnergyDemand[0], 100.0, "legal final energy unchanged without SolG/Komp/Opt");
Nearly(scenario.OnSiteElectricityAllocation!.PhotovoltaicGrossGeneration[0], 30.0, "technical PV gross");
Nearly(scenario.PhotovoltaicTechnicalSelfUse![0], 30.0, "technical PV self-use");
Nearly(scenario.TechnicalGridElectricityImport[0], 70.0, "technical grid import");
Nearly(scenario.TechnicalOperationalCarbonDioxideEquivalentKilograms[0], 70.0 * 74.0 / 1000.0, "technical operational CO2");
Check(scenario.PhotovoltaicAllocation is null, "legal/physical PV separation", "independent PV created a legal allocation");

EawRhinoUnitContext.SetTestOverride(null);
if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 6.7 INDEPENDENT PV WORKFLOW TESTS FAILED: {failures.Count}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}
Console.WriteLine("PHASE 6.7 INDEPENDENT PV / ON-SITE ELECTRICITY WORKFLOW TESTS PASS");
Console.WriteLine("Workflow Roof→PV→Zone Manager=PASS; numeric/surface authoring=PASS; ηPVM=0.15; fPVA=0.80; technical balance/CO2=PASS; legal partition remains explicit.");
return 0;

T Solve<T>(GH_Component component, GH_TestDataAccess data) where T : class
{
    component.TestSolve(data);
    if (!data.Data.TryGetValue(0, out var raw) || raw is not T typed)
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}.");
    return typed;
}
void Check(bool condition, string name, string detail) { if (!condition) failures.Add($"FAIL {name}: {detail}"); }
void Nearly(double actual, double expected, string name, double tolerance = 1e-9)
{
    if (Math.Abs(actual - expected) > tolerance) failures.Add($"FAIL {name}: expected {expected:R}, got {actual:R}");
}
MonthlyValues<EnergyKWh> Constant(double value) => new(Enumerable.Repeat(value, 12).ToArray());
sealed record ZoneGeometryProxy(double GrossFloorAreaDocumentUnitsSquared, double VolumeDocumentUnitsCubed,
    double BoundaryAreaDocumentUnitsSquared, int ConditionedStoreys, string GeometrySignature) : IEawZoneGeometryProxy;
sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared, double NormalX, double NormalY, double NormalZ,
    string GeometrySignature) : IEawSurfaceGeometryProxy;

sealed class SurfaceValueGoo : Grasshopper.Kernel.Types.IGH_Goo
{
    public object Value { get; }
    private readonly object _scriptVariable;
    public SurfaceValueGoo(object value, object scriptVariable) { Value = value; _scriptVariable = scriptVariable; }
    public bool IsValid => true;
    public string IsValidWhyNot => string.Empty;
    public string TypeName => "SurfaceValueGoo";
    public string TypeDescription => "Repair2 GH_Surface orientation regression proxy";
    public Grasshopper.Kernel.Types.IGH_Goo Duplicate() => new SurfaceValueGoo(Value, _scriptVariable);
    public object? ScriptVariable() => _scriptVariable;
    public bool CastFrom(object source) => false;
    public bool CastTo<Q>(ref Q target) => false;
    public bool Write(GH_IO.Serialization.GH_IWriter writer) => true;
    public bool Read(GH_IO.Serialization.GH_IReader reader) => true;
}
