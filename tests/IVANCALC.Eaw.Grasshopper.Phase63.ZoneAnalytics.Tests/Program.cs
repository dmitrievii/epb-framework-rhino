using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.OibRl6_2025;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso10077;

var failures = new List<string>();
void Check(bool ok,string name,string detail="") { if(!ok) failures.Add(name+": "+detail); }

var model = BuildModel();
var office = new ZonePhysicsUseSpec("Z1","Office 1","OFFICE",20,26,ConstructionMassClass.Medium,true,true,false);
var office2 = office with { ZoneId="Z2", ZoneName="Office 2" };
var uses = new Dictionary<string,ZonePhysicsUseSpec>{{"Z1",office},{"Z2",office2}};
var r = BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(model,OibEnvelopePresetCatalog.NewBuildingId,office,uses,"B01",0.70));
Check(r.IsValid,"two-zone materialization",string.Join(" | ",r.Diagnostics.Select(x=>x.Message)));
Check(r.Zones.Count==2,"zone identity count",$"{r.Zones.Count}");
Check(r.OpaqueElements.Any(x=>x.Name=="WALL1" && Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-0.35)<1e-12),"OIB wall U");
Check(r.OpaqueElements.Any(x=>x.Name=="ROOF1" && Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-0.20)<1e-12),"OIB roof U");
Check(r.OpaqueElements.Any(x=>x.Name=="GROUND-DEEP" && Math.Abs(x.TemperatureCorrectionFactorHeating-0.60)<1e-12),"B8110 Table6 deep ground wall");
Check(r.OpaqueElements.Any(x=>x.Name=="GROUND-FLOOR" && Math.Abs(x.TemperatureCorrectionFactorHeating-0.70)<1e-12),"B8110 Table6 shallow ground floor");
Check(r.TransparentElements.Any(x=>Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-1.70)<1e-12),"OIB nonresidential window U");
Check(r.Zones.Select(x=>x.Id.Value).SequenceEqual(new[]{"Z1","Z2"}),"stable ZoneId preservation",string.Join(",",r.Zones.Select(x=>x.Id.Value)));

// Phase 7.1 physical-U source priority: scalar override > standard-calculated construction > OIB fallback.
var iso6946Performance = P71Performance(0.18);
var constructionOnly = new BuildingPhysicsOverrides { OutdoorWallConstruction = iso6946Performance };
var constructionResult = BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(
    model,OibEnvelopePresetCatalog.NewBuildingId,office,uses,"B01",0.70,constructionOnly));
Check(constructionResult.OpaqueElements.Any(x=>x.Name=="WALL1" && Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-0.18)<1e-12),
    "ISO6946 construction physical U applied");
var constructionRow = constructionResult.SurfaceProperties.FirstOrDefault(x=>x.SurfaceElementId=="WALL1");
Check(constructionRow is not null && constructionRow.ValueSource.Contains("EN_ISO_6946",StringComparison.Ordinal) &&
      constructionRow.Note.Contains("OIB external-wall maximum remains",StringComparison.Ordinal),
    "ISO6946 physical U keeps OIB regulatory reference", constructionRow?.ValueSource+" | "+constructionRow?.Note);

var scalarWinsOverrides = new BuildingPhysicsOverrides(OutdoorWallU:0.24) { OutdoorWallConstruction = iso6946Performance };
var scalarWinsResult = BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(
    model,OibEnvelopePresetCatalog.NewBuildingId,office,uses,"B01",0.70,scalarWinsOverrides));
Check(scalarWinsResult.OpaqueElements.Any(x=>x.Name=="WALL1" && Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-0.24)<1e-12),
    "scalar physical U override wins over ISO6946 construction");
var scalarRow = scalarWinsResult.SurfaceProperties.FirstOrDefault(x=>x.SurfaceElementId=="WALL1");
Check(scalarRow is not null && scalarRow.ValueSource.Contains("Project U override",StringComparison.Ordinal),
    "scalar override source provenance", scalarRow?.ValueSource??"missing");

// Phase 7.2 physical-U source priority for windows: scalar override > EN ISO 10077-1 construction > OIB fallback.
var iso10077Performance = Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest());
var windowConstructionOnly = new BuildingPhysicsOverrides { WindowConstruction = iso10077Performance };
var windowConstructionResult = BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(
    model,OibEnvelopePresetCatalog.NewBuildingId,office,uses,"B01",0.70,windowConstructionOnly));
Check(windowConstructionResult.TransparentElements.Any(x=>Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-1.7)<1e-12),
    "ISO10077 construction physical Uw applied");
var windowConstructionRow = windowConstructionResult.SurfaceProperties.FirstOrDefault(x=>x.SurfaceClass=="Window");
Check(windowConstructionRow is not null && windowConstructionRow.ValueSource.Contains("EN_ISO_10077_1",StringComparison.Ordinal),
    "ISO10077 window source provenance", windowConstructionRow?.ValueSource??"missing");

var windowScalarWins = new BuildingPhysicsOverrides(WindowU:1.11) { WindowConstruction = iso10077Performance };
var windowScalarWinsResult = BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(
    model,OibEnvelopePresetCatalog.NewBuildingId,office,uses,"B01",0.70,windowScalarWins));
Check(windowScalarWinsResult.TransparentElements.Any(x=>Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-1.11)<1e-12),
    "scalar Window Uw override wins over ISO10077 construction");

var fallbackRow = r.SurfaceProperties.FirstOrDefault(x=>x.SurfaceElementId=="WALL1");
Check(fallbackRow is not null && fallbackRow.ValueSource.Contains("OIB-Richtlinie 6:2025 preset",StringComparison.Ordinal) &&
      fallbackRow.Note.Contains("fallback physical surface U",StringComparison.Ordinal),
    "OIB preset dual fallback/legal-limit semantics", fallbackRow?.ValueSource+" | "+fallbackRow?.Note);

var renovation=BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(model,OibEnvelopePresetCatalog.RenovationMethod2Id,office,uses,"B01",0.70));
Check(renovation.OpaqueElements.Any(x=>x.Name=="WALL1" && Math.Abs(x.ThermalTransmittanceWattsPerSquareMetreKelvin-0.35*0.76)<1e-12),"OIB renovation 24% undercut");

var mismatchUses = new Dictionary<string,ZonePhysicsUseSpec>{{"Z1",office},{"Z2",office2 with { HeatingSetpointCelsius=18 }}};
var mismatch=BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(model,OibEnvelopePresetCatalog.NewBuildingId,office,mismatchUses,"B01",0.70));
Check(mismatch.IsValid && mismatch.Diagnostics.Any(x=>x.Code=="EAW-BC-INTERZONE-TOPOLOGY"),
    "inter-zone differing criteria retained for coupled-zone topology", string.Join(" | ", mismatch.Diagnostics.Select(x=>x.Code+":"+x.Message)));

// Interior/unzoned topology is explicitly adiabatic in BuildingCreator and must not poison the
// external EAW envelope. Only truly Unresolved boundaries remain fail-closed.
var unzonedModel=BuildModel();
var interiorBoundary=new BoundaryRecord{BoundaryId="B-UZ",BuildingId="B1",StoreyId="S1",ZoneId="Z1",GeometryRevision="UZG",Role=BoundaryRole.Ceiling,Condition=BoundaryConditionKind.InteriorUnmodelledSpace,ThermalTreatment=ThermalBoundaryTreatment.Adiabatic,GrossAreaM2=8,NetOpaqueAreaM2=8,TiltDegrees=0,AzimuthDegrees=0,MinimumElevationM=3,MaximumElevationM=3};
unzonedModel.Boundaries=unzonedModel.Boundaries.Concat(new[]{interiorBoundary}).ToArray();
unzonedModel.SurfaceElements=unzonedModel.SurfaceElements.Concat(new[]{S("UZ-SURF","B-UZ","Z1",SurfaceElementKind.OpaqueRoof,BoundaryConditionKind.InteriorUnmodelledSpace,8)}).ToArray();
unzonedModel.UnzonedVolumes=new[]{new UnzonedVolumeRecord{UnzonedVolumeId="UZ1",BuildingId="B1",GeometryRevision="UZ1G",Reason="disconnected residual",VolumeM3=12}};
var unzonedResult=BuildingPhysicsMaterializer.Materialize(new BuildingPhysicsMaterializationRequest(unzonedModel,OibEnvelopePresetCatalog.NewBuildingId,office,uses,"B01",0.70));
Check(unzonedResult.IsValid && unzonedResult.Diagnostics.Any(x=>x.Code=="EAW-BC-UNZONED-ADIABATIC"),"unzoned/interior adiabatic materialization",string.Join(" | ",unzonedResult.Diagnostics.Select(x=>x.Code+":"+x.Message)));

// Component-level authoring route: Building Physics resolves the normative usage profile directly.
var bpDa = new GH_TestDataAccess()
    .WithInput(0, model)
    .WithInput(1, OibEnvelopePresetCatalog.NewBuildingId)
    .WithInput(2, new[] { "OFFICE" })
    .WithInput(3, new[] { true })
    .WithInput(5, new[] { "Medium" })
    .WithInput(7, true);
var physicsComponent = new BuildingPhysicsPresetComponent();
physicsComponent.TestSolve(bpDa);
Check(physicsComponent.Params.Input.Count == 8 && physicsComponent.Params.Input.All(x => !string.Equals(x.NickName, "Auto C", StringComparison.OrdinalIgnoreCase)),
    "Building Physics Auto C removed / C auto-by-default contract", string.Join(",", physicsComponent.Params.Input.Select(x => x.NickName)));
Check(bpDa.Data.TryGetValue(0, out var buildingRaw) && buildingRaw is EawBuildingGoo bg && bg.Value.CoreBuilding is not null,
    "Building Physics component Building output", buildingRaw?.ToString() ?? "null");
Check(bpDa.Data.TryGetValue(1, out var zonesRaw) && CountItems(zonesRaw)==2,
    "Building Physics component Zones output", zonesRaw?.ToString() ?? "null");
Check(bpDa.Data.TryGetValue(4, out var bpDiagRaw) && bpDiagRaw is EawDiagnosticsGoo bpDiag &&
      !bpDiag.Value.Entries.Any(x => x.Code == "EAW-BC-ENVELOPE"),
    "Building Physics external-envelope closure", bpDiagRaw?.ToString() ?? "null");
Check(bpDa.Data.TryGetValue(5, out var bpReportRaw) &&
      bpReportRaw?.ToString()?.Contains("Medium: 20 Wh/(m³K)", StringComparison.Ordinal) == true &&
      bpReportRaw?.ToString()?.Contains("Ug glazing: 1.1", StringComparison.Ordinal) == true,
    "Building Physics transparent mass/Ug report", bpReportRaw?.ToString() ?? "null");
Check(buildingRaw is EawBuildingGoo bg2 && bg2.Value.OpaqueElements.All(x =>
      x.BoundaryType is not (BoundaryType.ConditionedAdjacentZone or BoundaryType.ConditionedAdjacentBuilding)),
    "conditioned-adjacent topology excluded from thermal envelope");

if (zonesRaw is System.Collections.IEnumerable zenum)
{
    var ids = zenum.Cast<object>().OfType<EawZoneGoo>().Select(x=>x.Value.CoreZone?.Id.Value).Where(x=>x is not null).ToArray();
    Check(ids.SequenceEqual(new[]{"Z1","Z2"}), "Building Physics component stable Zone IDs", string.Join(",", ids));
    var cooledFlags=zenum.Cast<object>().OfType<EawZoneGoo>().Select(x=>x.Value.CoreZone?.IsCooled).ToArray();
    Check(cooledFlags.All(x=>x==false), "Building Physics cooling Auto does not infer installed cooling from OFFICE comfort criterion", string.Join(",",cooledFlags.Select(x=>x?.ToString()??"null")));
}

// A normative profile without a cooling setpoint must not author a cooled zone merely because a
// former workflow toggle defaulted to true. This is the upstream repair for EAW-HLOSS-010.
var residentialBpDa = new GH_TestDataAccess()
    .WithInput(0, model)
    .WithInput(1, OibEnvelopePresetCatalog.NewBuildingId)
    .WithInput(2, new[] { "WG_1_2" })
    .WithInput(3, new[] { true })
    .WithInput(5, new[] { "Medium" })
    .WithInput(7, true);
new BuildingPhysicsPresetComponent().TestSolve(residentialBpDa);
Check(residentialBpDa.Data.TryGetValue(1, out var residentialZonesRaw) && residentialZonesRaw is System.Collections.IEnumerable rz &&
      rz.Cast<object>().OfType<EawZoneGoo>().All(x => x.Value.CoreZone?.IsCooled == false),
    "Building Physics cooling Auto remains unavailable without technical system ownership", residentialZonesRaw?.ToString() ?? "null");

var physical = new EawPhysicalAnalysisData(new[]{
    ZoneRow("Z1","Office 1",100,300,1), ZoneRow("Z2","Office 2",80,240,2)
}, new[]{"N","NE","E","SE","S","SW","W","NW"}.Select((d,i)=>new EawOrientationBucketData(d,i*45,10+i,2+i,2,1)).ToArray(),50,40,"conductance split","test");
var scenario = new EawScenarioResultData("Real_SK",H5050ScenarioKind.RealSiteClimate,true,"",180,new Dictionary<string,EawMetricSeriesData>(),new[]{
    Ledger(H5050EnergyUse.SpaceHeating,10), Ledger(H5050EnergyUse.DomesticHotWater,3), Ledger(H5050EnergyUse.Cooling,2), Ledger(H5050EnergyUse.Lighting,1), Ledger(H5050EnergyUse.Ventilation,0.5), Ledger(H5050EnergyUse.OperationalElectricity,4)
},Array.Empty<EawRequirementCheckData>(),true,"test");
var data = new EawCalculationResultData("test","m","c","Completed",DateTimeOffset.UtcNow,true,false,"NonResidentialBuilding","NewBuilding",new[]{scenario},new EawSourceClosureData(true,"Complete",Array.Empty<EawModuleClosureData>(),Array.Empty<string>(),""),Array.Empty<EawDiagnosticEntry>(),"test") { PhysicalAnalysis=physical };
var result = new EawResult("test","fp",false){Data=data};

var monthlyDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Energy Balance").WithInput(2,"Monthly").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(monthlyDa);
Check(monthlyDa.Data.TryGetValue(1,out var sn) && sn is System.Collections.IEnumerable && CountItems(sn)>=6,"monthly energy chart series",sn?.ToString()??"null");
if (sn is System.Collections.IEnumerable seriesNames)
{
    var names=seriesNames.Cast<object>().Select(x=>x?.ToString()??"").ToArray();
    Check(names.Contains("Heating") && names.Contains("Domestic hot water"), "monthly heating/DHW separation", string.Join(",",names));
}
Check(monthlyDa.Data.TryGetValue(4,out var monthlyReport) && (monthlyReport?.ToString()??"").Contains("Stacked service columns",StringComparison.Ordinal),
    "monthly chart stacked rendering contract", monthlyReport?.ToString()??"null");
var monthlyNormalizedDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Energy Balance").WithInput(2,"Monthly").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,true).WithInput(6,false);
new EnergyChartsComponent().TestSolve(monthlyNormalizedDa);
if(monthlyNormalizedDa.Data.TryGetValue(2,out var normalizedRows) && normalizedRows is System.Collections.IEnumerable normalizedEnum)
{
    var heatingRow=normalizedEnum.Cast<object>().OfType<EawChartSeriesData>().FirstOrDefault(x=>x.Name=="Heating");
    Check(heatingRow is not null && heatingRow.Unit=="kWh/m²" && Math.Abs(heatingRow.Values[0]-10.0/180.0)<1e-12,
        "monthly chart normalization", heatingRow?.Values[0].ToString()??"missing");
}
else Check(false,"monthly chart normalization payload","missing series data");
var annualEnergyDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Energy Balance").WithInput(2,"Annual").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(annualEnergyDa);
Check(annualEnergyDa.Data.TryGetValue(0,out var annualCats) && annualCats is System.Collections.IEnumerable && CountItems(annualCats)==1,
    "chart two-level annual aggregation",annualCats?.ToString()??"null");
var roseDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Orientation Rose").WithInput(2,"Annual").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(roseDa);
Check(roseDa.Data.TryGetValue(0,out var cats) && cats is System.Collections.IEnumerable && CountItems(cats)==8,"orientation rose categories",cats?.ToString()??"null");
var roseNormalizedDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Orientation Rose").WithInput(2,"Annual").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,true).WithInput(6,false);
new EnergyChartsComponent().TestSolve(roseNormalizedDa);
if(roseNormalizedDa.Data.TryGetValue(3,out var roseTotals) && roseTotals is System.Collections.IEnumerable roseTotalsEnum)
{
    var total=roseTotalsEnum.Cast<object>().OfType<double>().Sum();
    Check(Math.Abs(total-100.0)<1e-9,"orientation rose normalization",total.ToString("G17"));
}
else Check(false,"orientation rose normalization payload","missing totals");
var zoneDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Zone Comparison").WithInput(2,"Annual").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,true).WithInput(6,false);
new EnergyChartsComponent().TestSolve(zoneDa);
Check(zoneDa.Data.TryGetValue(0,out var zcats) && zcats is System.Collections.IEnumerable && CountItems(zcats)==2,"zone comparison categories",zcats?.ToString()??"null");

var heatLossDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Envelope Loss Breakdown").WithInput(2,"Annual").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(heatLossDa);
if (heatLossDa.Data.TryGetValue(0,out var heatLossCats) && heatLossCats is System.Collections.IEnumerable heatLossEnum)
{
    var names=heatLossEnum.Cast<object>().Select(x=>x?.ToString()??"").ToArray();
    Check(names.Contains("Ventilation") && names.Contains("Infiltration"),"heat-loss ventilation/infiltration separation",string.Join(",",names));
}
else Check(false,"heat-loss ventilation/infiltration separation","missing categories");

var heatBalanceDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Heating Balance").WithInput(2,"Monthly").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(heatBalanceDa);
if (heatBalanceDa.Data.TryGetValue(1,out var heatBalanceNames) && heatBalanceNames is System.Collections.IEnumerable heatBalanceEnum)
{
    var names=heatBalanceEnum.Cast<object>().Select(x=>x?.ToString()??"").ToArray();
    Check(names.Contains("Ventilation") && names.Contains("Infiltration"),"heating-balance ventilation/infiltration separation",string.Join(",",names));
}
else Check(false,"heating-balance ventilation/infiltration separation","missing series");
if (heatBalanceDa.Data.TryGetValue(1,out var heatBalanceSeriesRaw) && heatBalanceSeriesRaw is System.Collections.IEnumerable heatSeriesEnum)
{
    var names=heatSeriesEnum.Cast<object>().Select(x=>x?.ToString()??"").ToArray();
    Check(names.Contains("Internal gains (utilized)") && names.Contains("Solar gains (utilized)") && !names.Contains("Utilization / thermal-storage balance"),
        "heating balance uses utilized rather than gross gains", string.Join(",",names));
}

var gainsDa = new GH_TestDataAccess().WithInput(0,new EawResultGoo(result)).WithInput(1,"Gains Utilization").WithInput(2,"Monthly").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(gainsDa);
if (gainsDa.Data.TryGetValue(2,out var gainsRowsRaw) && gainsRowsRaw is System.Collections.IEnumerable gainsRowsEnum)
{
    var rows=gainsRowsEnum.Cast<object>().OfType<EawChartSeriesData>().ToArray();
    var names=rows.Select(x=>x.Name).ToArray();
    Check(new[]{"Solar gains (gross)","Internal gains (gross)","Utilized gains","Unutilized gains","Utilization factor η"}.All(names.Contains),
        "gains utilization five-series contract", string.Join(",",names));
    var eta=rows.FirstOrDefault(x=>x.Name=="Utilization factor η");
    Check(eta is not null && eta.Values.All(x=>x>=0 && x<=1) && eta.AnnualOrTotal>=0 && eta.AnnualOrTotal<=1,
        "gains utilization eta bounds/weighted total", eta?.AnnualOrTotal.ToString("G17")??"missing");
}
else Check(false,"gains utilization payload","missing series data");

if(failures.Count>0){Console.Error.WriteLine("PHASE 6.3 TESTS FAILED\n"+string.Join("\n",failures));Environment.Exit(1);} 
Console.WriteLine("PHASE 6.3 ZONE GENERATOR / BUILDING PHYSICS / ANALYTICS TESTS PASS");
Console.WriteLine($"Zones={r.Zones.Count}; opaque={r.OpaqueElements.Count}; windows={r.TransparentElements.Count}; interzone-failclosed=PASS; charts=3/3");

static int CountItems(object? x) => x is System.Collections.IEnumerable e ? e.Cast<object>().Count() : 0;
static EawCarrierLedgerRowData Ledger(H5050EnergyUse use,double m)=>new($"{use}",H5050EnergyCarrier.Electricity,use,false,"test",Enumerable.Repeat(m,12).ToArray());
static EawZonePhysicalBalanceData ZoneRow(string id,string name,double area,double vol,double k)
{
    double[] V(double x)=>Enumerable.Repeat(x*k,12).ToArray();
    double[] F(double x)=>Enumerable.Repeat(x,12).ToArray();
    return new(id,name,area,vol,
        V(10),V(2),V(4),V(5),V(3),V(6),
        V(7),V(11),F(0.5),F(0.4),F(1.0),
        V(1),V(.5),V(.7),V(.2),V(.8),V(.1),V(.15),V(.9),V(.25),
        V(1),V(.5),V(.7),V(.2),V(.8),V(.1),V(.15),V(.9),V(.25));
}

static EpbConstructionThermalPerformance P71Performance(double u)
{
    var d = new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0.0,u);
    var up = d with { HeatFlowDirection=EpbHeatFlowDirection.Upward };
    var down = d with { HeatFlowDirection=EpbHeatFlowDirection.Downward };
    return new EpbConstructionThermalPerformance(
        "EN_ISO_6946", up, d, down, EpbThermalTransmittanceSourceKind.CalculatedByStandard,
        new EpbSourceReference("EN_ISO_6946","2017-corrected-2021-12",Clause:"6.5/6.7",EvidenceStatus:EpbSourceEvidenceStatus.Normative,Note:"Phase 7.1 test construction"),
        Array.Empty<string>());
}

static BuildingModelSnapshot BuildModel()
{
    var boundaries=new[]{
        B("B-W1","Z1",BoundaryRole.Wall,BoundaryConditionKind.Outdoors,20,0,3,90,180),
        B("B-R1","Z1",BoundaryRole.Roof,BoundaryConditionKind.Outdoors,50,3,3,0,0),
        B("B-GD","Z1",BoundaryRole.Wall,BoundaryConditionKind.Ground,10,-3,-1.6,90,0),
        B("B-GF","Z1",BoundaryRole.Floor,BoundaryConditionKind.Ground,50,-0.2,0,180,0),
        B("B-A1","Z1",BoundaryRole.Wall,BoundaryConditionKind.AdjacentZone,12,0,3,90,90,"Z2","PAIR"),
        B("B-W2","Z2",BoundaryRole.Wall,BoundaryConditionKind.Outdoors,22,0,3,90,0),
        B("B-R2","Z2",BoundaryRole.Roof,BoundaryConditionKind.Outdoors,40,3,3,0,0),
        B("B-G2","Z2",BoundaryRole.Floor,BoundaryConditionKind.Ground,40,-.2,0,180,0),
        B("B-A2","Z2",BoundaryRole.Wall,BoundaryConditionKind.AdjacentZone,12,0,3,90,270,"Z1","PAIR"),
    };
    var surfaces=new[]{
        S("WALL1","B-W1","Z1",SurfaceElementKind.OpaqueWall,BoundaryConditionKind.Outdoors,15),
        S("WIN1","B-W1","Z1",SurfaceElementKind.Window,BoundaryConditionKind.Outdoors,5),
        S("ROOF1","B-R1","Z1",SurfaceElementKind.OpaqueRoof,BoundaryConditionKind.Outdoors,50),
        S("GROUND-DEEP","B-GD","Z1",SurfaceElementKind.OpaqueWall,BoundaryConditionKind.Ground,10),
        S("GROUND-FLOOR","B-GF","Z1",SurfaceElementKind.OpaqueFloor,BoundaryConditionKind.Ground,50),
        S("ADJ1","B-A1","Z1",SurfaceElementKind.OpaqueWall,BoundaryConditionKind.AdjacentZone,12),
        S("WALL2","B-W2","Z2",SurfaceElementKind.OpaqueWall,BoundaryConditionKind.Outdoors,22),
        S("ROOF2","B-R2","Z2",SurfaceElementKind.OpaqueRoof,BoundaryConditionKind.Outdoors,40),
        S("GROUND2","B-G2","Z2",SurfaceElementKind.OpaqueFloor,BoundaryConditionKind.Ground,40),
        S("ADJ2","B-A2","Z2",SurfaceElementKind.OpaqueWall,BoundaryConditionKind.AdjacentZone,12),
    };
    return new BuildingModelSnapshot{ModelId="TEST",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B1",GeometryRevision="G",VolumeM3=540,ZoneIds=new[]{"Z1","Z2"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S1",BuildingId="B1",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"Z1","Z2"}}},
        Zones=new[]{new ZoneRecord{ZoneId="Z1",BuildingId="B1",StoreyId="S1",GeometryRevision="Z1G",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100},new ZoneRecord{ZoneId="Z2",BuildingId="B1",StoreyId="S1",GeometryRevision="Z2G",LevelIndex=0,ComponentIndex=1,VolumeM3=240,FloorAreaM2=80}},
        Boundaries=boundaries,SurfaceElements=surfaces,Validation=Array.Empty<ValidationMessage>()};
}
static BoundaryRecord B(string id,string zone,BoundaryRole role,BoundaryConditionKind cond,double area,double min,double max,double tilt,double az,string adj="",string pair="")=>new(){BoundaryId=id,BuildingId="B1",StoreyId="S1",ZoneId=zone,GeometryRevision=id+"G",Role=role,Condition=cond,ThermalTreatment=cond==BoundaryConditionKind.Ground?ThermalBoundaryTreatment.GroundCoupled:cond==BoundaryConditionKind.AdjacentZone?ThermalBoundaryTreatment.CoupledToAdjacentZone:ThermalBoundaryTreatment.External,AdjacentZoneId=adj,PairId=pair,GrossAreaM2=area,NetOpaqueAreaM2=area,TiltDegrees=tilt,AzimuthDegrees=az,MinimumElevationM=min,MaximumElevationM=max};
static SurfaceElementRecord S(string id,string b,string z,SurfaceElementKind k,BoundaryConditionKind c,double a)=>new(){SurfaceElementId=id,ParentBoundaryId=b,BuildingId="B1",StoreyId="S1",ZoneId=z,GeometryRevision=id+"G",Kind=k,Condition=c,AreaM2=a};
