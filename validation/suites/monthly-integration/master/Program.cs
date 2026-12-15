using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Enums;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using System.Text.Json;
using System.Reflection;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using R=IVANCALC.Eaw.Orchestration.H505xMonthlyGeneratorRequests;
using ClimateBasis=IVANCALC.Eaw.Core.Model.ClimateBasis;
if(args.Length<2||args.Length>3||(args.Length==3&&args[2]!="--require-m01"))throw new ArgumentException("Expected repository root, output directory and optional --require-m01.");
Directory.CreateDirectory(args[1]);
foreach (var stamp in new[] {
    new DateTimeOffset(2024,3,1,0,0,0,TimeSpan.FromHours(1)),
    new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.FromHours(1)) })
{
    foreach (var meaning in new EpbWeatherTimestampMeaning?[] {
        EpbWeatherTimestampMeaning.IntervalEnd, EpbWeatherTimestampMeaning.HourNumberEnd,
        EpbWeatherTimestampMeaning.IntervalStart, EpbWeatherTimestampMeaning.IntervalMidpoint, null })
    {
        bool endLabel = meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd;
        int expectedMonth = endLabel ? stamp.AddDays(-1).Month : stamp.Month;
        if (EpbWeatherCalendar.AggregationMonth(stamp,meaning)!=expectedMonth ||
            EpbWeatherCalendar.AggregationMonth(stamp.AddHours(1),meaning)!=stamp.Month)
            throw new InvalidOperationException($"Weather month boundary mismatch at {stamp:O} for {meaning}");
    }
}
Console.WriteLine("PASS common weather month grouping across year-end and leap day");
// Table 3 and Tables 22–24 are independent characteristics of the same emitter.
// Monthly test boundary: 20 days x 10 h/day x 100 m², thermostatic valves and individual billing.
foreach (var (terminal, curve, expectedKwh) in new[] {
    (H5056EmitterType.FanCoil, 1.4, 27.5),
    (H5056EmitterType.RadiatorOrIndividualHeater, 1.3, 30.0),
    (H5056EmitterType.SurfaceHeating, 1.1, 35.0) })
{
    var specificLoss = H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(
        H5056RoomControlType.ThermostaticValves, terminal, H5056HeatingCostAccountingType.Individual);
    var monthlyLoss = H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(specificLoss,20,10,100);
    if (Math.Abs(monthlyLoss-expectedKwh)>1e-10 || !double.IsFinite(monthlyLoss) ||
        H5056HeatingDistributionCatalog.EmitterExponent(terminal)!=curve ||
        H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(specificLoss,0,10,100)!=0)
        throw new InvalidOperationException($"Emitter characteristic mismatch for {terminal}");
}
try
{
    H5056HeatingDistributionCatalog.EmitterExponent(H5056EmitterType.NotApplicable);
    throw new Exception("Missing physical emitter was assigned a heating curve");
}
catch (InvalidOperationException) { }
Console.WriteLine("PASS emitter curves and monthly emission losses, including zero days and absent emitter");
var source=new EpbSourceReference("MASTER-F01-CONTROL","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture,Note:"Ordinary residential control, not M01.");
int checks=0;
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);checks++;Console.WriteLine("PASS "+label);}
void Hold(Action a,string label){bool rejected=false;try{a();}catch(InvalidOperationException){rejected=true;}Check(rejected,label);}
bool Near(double a,double b)=>Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
var n=2;var profile="WG_1_2";
var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0);
new ClimateComponent().TestSolve(climateDa);var climate=climateDa.Data[0]!;
    var ids=Enumerable.Range(1,n).Select(i=>$"Z{i}").ToArray();
    string Bid(string id)=>profile=="SEPARATE_BUILDINGS"?"B-"+id:"B";
    string Sid(string id)=>profile=="SEPARATE_BUILDINGS"?"S-"+id:"S";
    var building=new BuildingModelSnapshot{ModelId=$"CLEAN-{profile}-{n}",GroundElevationM=0,IsValid=true,
      Buildings=ids.GroupBy(Bid).Select(g=>new BuildingRecord{BuildingId=g.Key,GeometryRevision="G-"+g.Key,VolumeM3=g.Count()*300,ZoneIds=g.ToArray()}).ToArray(),
      Storeys=ids.GroupBy(Sid).Select(g=>new StoreyRecord{StoreyId=g.Key,BuildingId=Bid(g.First()),LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=g.ToArray()}).ToArray(),
      Zones=ids.Select((id,i)=>new ZoneRecord{ZoneId=id,BuildingId=Bid(id),StoreyId=Sid(id),GeometryRevision="ZG-"+id,LevelIndex=0,ComponentIndex=i,ExternalKey=id,VolumeM3=300,FloorAreaM2=100}).ToArray(),
      Boundaries=ids.Select(id=>new BoundaryRecord{BoundaryId="EXT-"+id,BuildingId=Bid(id),StoreyId=Sid(id),ZoneId=id,GeometryRevision="EXT-G-"+id,Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray(),
      SurfaceElements=Array.Empty<SurfaceElementRecord>(),Openings=Array.Empty<OpeningRecord>(),Validation=Array.Empty<ValidationMessage>()};
    var construction=BuildConstruction(building,source);
    var manager=new ZoneManagerComponent();
    EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,building);manager.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
    var plan=Solve();
    if(profile!="UNTOUCHED"&&profile!="SEPARATE_BUILDINGS"){
      void Edit(string name,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,args);
      Edit("ActivateSet","Default");Edit("SetProfile","WG_1_2");Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Cooling","NOT_INSTALLED");if(profile!="WG_1_2")Edit("SetSystemService","Heating",profile);plan=Solve();
    }

Check(!plan.IsPlaceholder,"ordinary Zone Manager control");
var modelDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,plan);
new EpbModelComponent().TestSolve(modelDa);
var model=modelDa.Data.GetValueOrDefault(0) as EawModelGoo??throw new InvalidOperationException("ordinary EPB Model control missing");
var disabled=new GH_TestDataAccess().WithInput(0,model).WithInput(1,false).WithInput(2,"MONTHLY");
new EawCalculateCompleteComponent().TestSolve(disabled);
var stopped=(disabled.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
Check(stopped is {Status:"NotRun",IsComplete:false,SixStateProduction:null},"Run=false publishes no state");
var calc=new GH_TestDataAccess().WithInput(0,model).WithInput(1,true).WithInput(2,"MONTHLY");
new EawCalculateCompleteComponent().TestSolve(calc);
var data=(calc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data??throw new InvalidOperationException("ordinary Calculate result missing");
var receipt=data.SixStateProduction??throw new InvalidOperationException("six-state result missing");
Check(receipt.AllSixPublished,"ordinary control publishes six independent state keys");
Check(receipt.States.Select(x=>x.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>()),"exact scenario roster");
var report=H5050ProductionReporting.Build(data)??throw new InvalidOperationException("six-state report missing");
double maxResidual=0;
foreach(var s in receipt.States)
{
    var e=s.PublishedEnergy!;
    Check(e.Scenario==s.Scenario&&s.MonthlyResultAdmitted,"correct state energy "+s.Scenario);
    Check(e.HeatingEnergyDemand.ToArray().Length==12&&e.FinalEnergyDemand.ToArray().All(v=>double.IsFinite(v)&&v>=0),"finite monthly output "+s.Scenario);
    Check(e.HeatingEnergyDemand.AnnualSum>0,"positive annual heating "+s.Scenario);
    Check(!e.Ledger.Flows.Any(f=>f.IsExport),"no export in control "+s.Scenario);
    for(int m=0;m<12;m++)
    {
        var sum=e.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]);
        maxResidual=Math.Max(maxResidual,Math.Abs(e.FinalEnergyDemand[m]-sum));
        Check(Near(e.FinalEnergyDemand[m],sum),"monthly EEB carrier balance "+s.Scenario+"/"+(m+1));
    }
    var row=report.States.Single(x=>x.State==H5050ProductionReporting.Label(s.Scenario));
    Check(row.Eeb is double ee&&Near(ee,e.FinalEnergyKilowattHoursPerSquareMetreYear),"Results/Export EEB identity "+s.Scenario);
}
var rows=receipt.States.ToArray();
var duplicate=receipt with{States=rows.Take(5).Append(rows[0]).ToArray()};
Check(!duplicate.AllSixPublished&&!duplicate.AllSixSourceClosed,"duplicate state cannot be six-state complete");
Check(!(receipt with{States=rows.Take(5).ToArray()}).AllSixPublished,"missing state rejected");
var wrong=rows[0] with{PublishedEnergy=rows[1].PublishedEnergy};
Check(!wrong.MonthlyResultAdmitted&&!wrong.SourceClosed,"wrong scenario ledger cannot be admitted");
Check(!(receipt with{States=new[]{wrong}.Concat(rows.Skip(1)).ToArray()}).AllSixPublished,"mismatched energy state rejected");
var noEnergy=rows[0] with{PublishedEnergy=null};
Check(!noEnergy.MonthlyResultAdmitted&&!noEnergy.SourceClosed,"missing energy is not zero or published");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=receipt with{States=new[]{wrong}.Concat(rows.Skip(1)).ToArray()}},rows[0].Scenario),"Results/Export rejects wrong state ledger");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=receipt with{States=rows.Skip(1).ToArray()}},rows[0].Scenario),"Results/Export cannot fall back to a missing receipt state");
Hold(()=>MasterM01Acceptance.Run(model,Path.Combine(args[1],"wrong-model-negative")),"ordinary two-zone control is not admitted as M01");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=duplicate},rows[1].Scenario),"Results/Export rejects duplicate unrelated state");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=receipt with{States=rows.Take(5).ToArray()}},rows[0].Scenario),"Results/Export rejects incomplete roster even for a present state");
var badCandidate=rows[0] with{PhysicalCandidate=rows[1].PublishedEnergy};
Hold(()=>H5050ProductionReporting.Build(data with{SixStateProduction=receipt with{States=new[]{badCandidate}.Concat(rows.Skip(1)).ToArray()}}),"Results/Export rejects mismatched separate candidate");
var extra=rows[0] with{Scenario=(H5050ScenarioKind)999};
Hold(()=>H5050ProductionReporting.Build(data with{SixStateProduction=receipt with{States=rows.Append(extra).ToArray()}}),"Results/Export rejects extraneous scenario");

// R2 acceptance-policy unit controls only; no fixture values are used in a real calculation.
var r2Services=new[]{H5050EnergyUse.DomesticHotWater,H5050EnergyUse.Humidification,H5050EnergyUse.Lighting,H5050EnergyUse.OperationalElectricity}
    .Select(u=>new H5050MonthlyEnergyFlow(u,H5050EnergyCarrier.Electricity,
        new MonthlyValues<EnergyKWh>(Enumerable.Repeat(1.0,12)),"test-only-R2:"+u)).ToArray();
MasterM01Acceptance.VerifyR2ActualServices(r2Services);
Check(true,"R2 exact positive independent electric services accepted by ledger policy");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Where(f=>f.Use!=H5050EnergyUse.DomesticHotWater).ToArray()),"R2 missing DHW rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Where(f=>f.Use!=H5050EnergyUse.Humidification).ToArray()),"R2 missing steam rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Select(f=>f.Use==H5050EnergyUse.DomesticHotWater?f with{Carrier=H5050EnergyCarrier.GaseousFossil}:f).ToArray()),"R2 gas DHW rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Append(r2Services[0] with{Use=H5050EnergyUse.SharedHeatingDhwPlant}).ToArray()),"R2 competing combined gas DHW rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Where(f=>f.Use!=H5050EnergyUse.OperationalElectricity).ToArray()),"R2 missing OFFICE electricity rejected");

var comparative=rows[0] with{PublishedEnergy=rows[0].PublishedEnergy! with{IsComplete=false}};
Check(comparative.MonthlyResultAdmitted&&!comparative.SourceClosed,"comparative energy never source closed");
// Reuse actual calculated ledgers to exercise the common comparative publication boundary.
var commonReceiptFactory=typeof(H5050SixStateProductionReceipt).GetMethod("FromComparativeStates",BindingFlags.Static|BindingFlags.NonPublic)
    ??throw new InvalidOperationException("Common comparative receipt factory missing");
H5050SixStateProductionReceipt MakeComparative(Dictionary<H5050ScenarioKind,H5050ScenarioResult> map)
    => (H5050SixStateProductionReceipt)commonReceiptFactory.Invoke(null,new object[]{
        "Master comparative publication control",map,
        (Func<H5050ScenarioKind,H5050ScenarioResult?,string?>)((kind,e)=>"owner:"+kind),
        (Func<H5050ScenarioKind,H5050ScenarioResult?,string>)((kind,e)=>e?.CompletenessNote??"explicit HOLD"),
        "invalid comparative state"})!;
var comparativeMap=rows.ToDictionary(s=>s.Scenario,s=>s.PublishedEnergy! with{IsComplete=false});
var emptyComparative=MakeComparative(new());
Check(emptyComparative.States.Count==6&&!emptyComparative.AllSixPublished&&emptyComparative.States.All(s=>s.PublishedEnergy is null&&s.Holds.Single()=="explicit HOLD"),"common publication preserves missing states");
var oneComparative=MakeComparative(new(){{rows[0].Scenario,comparativeMap[rows[0].Scenario]}});
Check(oneComparative.States.Count(s=>s.MonthlyResultAdmitted)==1&&!oneComparative.AllSixPublished,"common publication partial state coverage");
var allComparative=MakeComparative(comparativeMap);
Check(allComparative.AllSixPublished&&!allComparative.AllSixSourceClosed,"common comparative publication never establishes statutory admission");
Check(allComparative.States.All(s=>ReferenceEquals(s.PublishedEnergy,comparativeMap[s.Scenario])&&s.PlantAuthority=="owner:"+s.Scenario),"common publication preserves original ledger and owner identity");
void RejectComparative(Dictionary<H5050ScenarioKind,H5050ScenarioResult> map,string label)
{
    bool rejected=false;
    try{_ = MakeComparative(map);}catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){rejected=true;}
    Check(rejected,label);
}
RejectComparative(new(){{rows[1].Scenario,comparativeMap[rows[0].Scenario]}},"common publication rejects wrong scenario ledger");
RejectComparative(new(){{(H5050ScenarioKind)999,comparativeMap[rows[0].Scenario]}},"common publication rejects unknown scenario");
RejectComparative(new(){{rows[0].Scenario,comparativeMap[rows[0].Scenario] with{IsComplete=true}}},"comparative factory rejects source-closed ledger");
// Keep execution and admission tests in the existing Master suite; no separate qualification route.
// Common plant-set owner boundary: exercise production assembly internals,
 // not test-linked copies of the implementation.
object? InvokeInternal(MethodInfo method,object? target,params object?[] values)
{
    try{return method.Invoke(target,values);}
    catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){throw ex.InnerException;}
}
var validatePlantRoster=typeof(H5056SharedMonthlyPlan).GetMethod("ValidatePlantRoster",BindingFlags.Static|BindingFlags.NonPublic)!;
void ValidatePlantRoster(IEnumerable<string> zones,IEnumerable<(string GeneratorId,string PlantId,IReadOnlyList<string> Zones)> groups)
    =>InvokeInternal(validatePlantRoster,null,zones,groups);
var stateSchedule=typeof(H5056SharedMonthlyPlan).Assembly.GetType("IVANCALC.Eaw.Orchestration.H5050MonthlyStateSchedule",true)!;
IReadOnlyList<(ClimateBasis Climate,bool ReferenceVentilation,H5050ScenarioKind Scenario)> InstalledStates(bool includeReference)
    =>(IReadOnlyList<(ClimateBasis Climate,bool ReferenceVentilation,H5050ScenarioKind Scenario)>)InvokeInternal(stateSchedule.GetMethod("InstalledStates",BindingFlags.Static|BindingFlags.NonPublic)!,null,includeReference)!;
var groupOne=("gen-1","plant-1",(IReadOnlyList<string>)new[]{"z1","z2"});
var groupTwo=("gen-2","plant-2",(IReadOnlyList<string>)new[]{"z3","z4"});
var zoneRoster=new[]{"z1","z2","z3","z4"};
ValidatePlantRoster(zoneRoster,new[]{groupOne,groupTwo});
ValidatePlantRoster(zoneRoster,new[]{("gen-all","plant-all",(IReadOnlyList<string>)zoneRoster)});
Check(true,"same owner boundary accepts one shared or several disjoint plants");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-1","plant-2",groupTwo.Item3)}),"one generator cannot settle twice");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-2","plant-1",groupTwo.Item3)}),"one plant cannot settle twice");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-2","plant-2",(IReadOnlyList<string>)new[]{"z2","z4"})}),"overlapping physical zone ownership rejected");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne}),"incomplete physical plant coverage rejected");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-2","plant-2",(IReadOnlyList<string>)new[]{"z3","foreign"})}),"foreign zone rejected");
var installedStates=InstalledStates(true);
Check(installedStates.Select(s=>s.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate}),"common installed state order and identity");
Check(InstalledStates(false).Select(s=>s.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate}),"Actual-only state roster does not invent Ref or Zul");
var batchType=stateSchedule.GetNestedType("Batch",BindingFlags.NonPublic)!;
var scheduleBatch=Activator.CreateInstance(batchType,true)!;
void ClaimState(H5050ScenarioKind kind)=>InvokeInternal(batchType.GetMethod("Claim",BindingFlags.Instance|BindingFlags.NonPublic)!,scheduleBatch,kind,CancellationToken.None);
void VerifyState(H5050ScenarioKind kind,H5050ScenarioKind actual)=>InvokeInternal(batchType.GetMethod("Verify",BindingFlags.Static|BindingFlags.NonPublic)!,null,kind,actual,CancellationToken.None);
ClaimState(installedStates[0].Scenario);
Hold(()=>ClaimState(installedStates[0].Scenario),"duplicate installed state execution rejected");
Hold(()=>VerifyState(installedStates[0].Scenario,installedStates[1].Scenario),"cross-state publication rejected");

// Common lifecycle controls for the same production state executor used by
// catalog equipment, air-service and fuel-cell thermal preparation.
var validatePrepared=stateSchedule.GetMethod("ValidatePreparedRoster",BindingFlags.Static|BindingFlags.NonPublic)!;
void ValidatePrepared(params (H5050ScenarioKind Kind,ClimateBasis? Climate,bool HasFailure)[] roster)
    =>InvokeInternal(validatePrepared,null,(object)roster);
var actualRk=H5050ScenarioKind.RealReferenceClimate;
var actualSk=H5050ScenarioKind.RealSiteClimate;
var zulRk=H5050ScenarioKind.AllowableReferenceClimate;
ValidatePrepared((actualRk,ClimateBasis.Reference,false),(actualSk,ClimateBasis.Site,false),(zulRk,null,true));
Check(true,"common state roster accepts independently materialized states and explicit preparation hold");
Hold(()=>ValidatePrepared((actualRk,ClimateBasis.Reference,false),(actualRk,ClimateBasis.Reference,false)),"common state roster rejects duplicate physical state");
Hold(()=>ValidatePrepared((actualRk,ClimateBasis.Site,false)),"common state roster rejects wrong input climate");
Hold(()=>ValidatePrepared((actualSk,null,false)),"common state roster rejects missing input without hold");
Hold(()=>ValidatePrepared((actualRk,ClimateBasis.Reference,true)),"common state roster rejects input and preparation hold together");
Hold(()=>ValidatePrepared(((H5050ScenarioKind)999,ClimateBasis.Reference,false)),"common state roster rejects invalid state identity");
var lifecycleInput=new EawCalculationRequest(model.Value.CoreProject!,ClimateBasis.Reference,null,null,null,null,
    EawCalculationPolicies.Production(model.Value.ThermalBridgeMethod));
var verifyPrepared=stateSchedule.GetMethod("VerifyPreparedSource",BindingFlags.Static|BindingFlags.NonPublic)!;
void VerifyPrepared(EawCalculationRequest expected,EawCalculationRequest? returned,ClimateBasis inputClimate,ClimateBasis? calculatedClimate)
    =>InvokeInternal(verifyPrepared,null,actualRk,expected,returned,inputClimate,calculatedClimate,CancellationToken.None);
VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Reference,ClimateBasis.Reference);
VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Reference,null);
Check(true,"common executor preserves exact source identity including uncalculated thermal hold");
Hold(()=>VerifyPrepared(lifecycleInput,lifecycleInput with{},ClimateBasis.Reference,ClimateBasis.Reference),"common executor rejects substituted physical request");
Hold(()=>VerifyPrepared(lifecycleInput,null,ClimateBasis.Reference,ClimateBasis.Reference),"common executor rejects missing source");
Hold(()=>VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Site,ClimateBasis.Reference),"common executor rejects changed request climate");
Hold(()=>VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Reference,ClimateBasis.Site),"common executor rejects changed calculated climate");

// A final Zul energy state and its independent heating basis have separate
// lifecycles; duplicated work within either purpose is still rejected.
var validateWorkRoster=stateSchedule.GetMethod("ValidatePreparedWorkRoster",BindingFlags.Static|BindingFlags.NonPublic)!;
void ValidateWorkRoster(params (H5050ScenarioKind Kind,ClimateBasis? Climate,bool HasFailure,bool IndependentBasis)[] roster)
    =>InvokeInternal(validateWorkRoster,null,(object)roster);
ValidateWorkRoster((zulRk,ClimateBasis.Reference,false,false),(zulRk,ClimateBasis.Reference,false,true));
Check(true,"independent Zul thermal basis cannot collide with final energy state");
Hold(()=>ValidateWorkRoster((zulRk,ClimateBasis.Reference,false,true),(zulRk,ClimateBasis.Reference,false,true)),"duplicate independent thermal basis rejected");
Hold(()=>ValidateWorkRoster((actualRk,ClimateBasis.Reference,false,true)),"Actual cannot claim independent allowable heating basis");
Hold(()=>ValidateWorkRoster((zulRk,ClimateBasis.Site,false,true)),"independent basis must retain its climate");
Hold(()=>ValidateWorkRoster(),"empty work roster rejected");

// Common physical provider binding: use the actual control project's roster,
// not a manufactured generator identity or numerical target.
var physicalBinding=typeof(H5056SharedMonthlyPlan).Assembly.GetType("IVANCALC.Eaw.Orchestration.H505xPhysicalInputBinding",true)!;
var validateBindings=physicalBinding.GetMethod("ValidateServiceBindings",BindingFlags.Static|BindingFlags.NonPublic)!;
var projectForBinding=lifecycleInput.Project;
var heatBindings=projectForBinding.UseZones.Select(z=>new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.EfhGasCombination70_55,"binding control")).ToArray();
void ValidateBindings(IReadOnlyList<H5056HeatingDhwDefinition> heating)
    =>InvokeInternal(validateBindings,null,projectForBinding,heating,
        Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>(),Array.Empty<H5058CoolingDefinition>());
ValidateBindings(heatBindings);
Check(true,"common physical binding accepts multiple zone heating definitions");
Hold(()=>ValidateBindings(heatBindings.Append(heatBindings[0]).ToArray()),"common physical binding rejects duplicate heating owner");
Hold(()=>ValidateBindings(new[]{heatBindings[0] with{ZoneId=new ZoneId("foreign-zone")}}),"common physical binding rejects foreign heating zone");
var localBinding=physicalBinding.GetMethod("RequireLocalHeating",BindingFlags.Static|BindingFlags.NonPublic)!;
Hold(()=>InvokeInternal(localBinding,null,lifecycleInput with{HeatingDhwDefinitions=heatBindings},null),"local operator cannot claim a multi-zone building");

// Generalized plant-set execution: author two single-zone plants using the
// existing Building editor, not a zone-split thermal model or expected output.
// Explicit physical values are test inputs, not inferred from a historical target.
var individualContracts=plan.Rows.Select(row=>{
    var id=new ZoneId(row.ZoneId);
    var draft=new SharedPlantDraft(SharedPlantDraft.Boiler.GasCondensing){
        Source="Master ordinary single-zone stored boiler control",
        CombinedRating=24,HeatingRating=12,Supply=70,Return=55,
        HeatingMain=8,HeatingRiser=4,DhwMain=6,DhwRiser=4,
        Circulation=false,CirculationMain=0,CirculationRiser=0,CylinderVolume=200,
        HeatingMainLocation=H5056PipeLocation.Unconditioned,HeatingRiserLocation=H5056PipeLocation.Unconditioned,
        DhwMainLocation=H5056PipeLocation.Unconditioned,DhwRiserLocation=H5056PipeLocation.Unconditioned,
        CylinderLocation=H5056PipeLocation.Conditioned,
        HeatingMainInsulation=H5056PipeInsulationRatio.ThreeThirds,HeatingRiserInsulation=H5056PipeInsulationRatio.ThreeThirds,
        DhwMainInsulation=H5056PipeInsulationRatio.ThreeThirds,DhwRiserInsulation=H5056PipeInsulationRatio.ThreeThirds,
        CylinderConnectionsInsulated=true};
    var share=new[]{new H5056SharedMonthlyMaterialization.Share(id,1d)};
    var unconditioned=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(share,null,"explicit test allocation");
    var conditioned=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(share,id,"explicit test thermal host");
    return draft.Build(plan with{Rows=new[]{row}},unconditioned,unconditioned,conditioned);
}).ToArray();
var individual=IndependentPlantAuthoring.Parse(IndependentPlantAuthoring.Create(plan,individualContracts));
Check(individual.Groups.Count==plan.Rows.Count&&individual.Groups.All(g=>g.Emissions.Count==1&&g.Owner.BuildingEquipment.Count==5),
    "ordinary editor authors a physical plant for each single zone");
Check(EawFingerprint.Of(IndependentPlantAuthoring.Parse(IndependentPlantAuthoring.Serialize(individual)))==EawFingerprint.Of(individual),
    "single-zone plants retain physical IDs and values on persistence round trip");
var individualRequest=lifecycleInput with{IndependentMonthlyPlantGroups=individual};
var individualPair=H5056IndependentMonthlyPlantGroups.CalculateActualPair(individualRequest);
Check(individualPair.Count==2&&individualPair.All(r=>r.MonthlyDemand!.Zones.Count==plan.Rows.Count&&
    r.H5056DhwPreBalance!.Zones.Count==plan.Rows.Count&&r.H5056HeatingPeriods!.Zones.Count==plan.Rows.Count),
    "single-zone plant groups consume one full-building demand and prebalance in each climate");
foreach(var calculated in individualPair){
    var settled=calculated.IndependentMonthlyPlantSettlement!;
    Check(settled.Groups.Count==individual.Groups.Count&&settled.Groups.All(g=>g.Balance.Boundary.Zones.Count==1)&&
        settled.Groups.Select(g=>g.Balance.Boundary.GeneratorId).Distinct(StringComparer.Ordinal).Count()==individual.Groups.Count,
        "once-only physical generator execution for independent single-zone groups "+calculated.Request.ClimateBasis);
    Check(Enumerable.Range(0,12).All(m=>Near(settled.Actual.HeatingEnergyDemand[m],settled.Groups.Sum(g=>g.Balance.Heb[m]))&&
        Near(settled.Actual.FinalEnergyDemand[m],settled.Actual.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),
        "monthly service and carrier balance for single-zone groups "+calculated.Request.ClimateBasis);
}
var editedIndividual=individual with{Groups=individual.Groups.Select((g,i)=>i==0?g with{
    Physical=g.Physical with{MainLengthMetres=g.Physical.MainLengthMetres+12}}:g).ToArray()};
var editedRun=new At2025EawCalculationOrchestrator().Calculate(individualRequest with{IndependentMonthlyPlantGroups=editedIndividual});
if(editedRun.Exception is not null||editedRun.IndependentMonthlyPlantSettlement is null)
    throw new InvalidOperationException("single-zone physical parameter sensitivity failed",editedRun.Exception);
var originalIndividual=individualPair.Single(r=>r.Request.ClimateBasis==individualRequest.ClimateBasis).IndependentMonthlyPlantSettlement!;
var editedSettlement=editedRun.IndependentMonthlyPlantSettlement;
Check(!originalIndividual.Groups[0].Balance.Heb.ToArray().SequenceEqual(editedSettlement.Groups[0].Balance.Heb.ToArray())&&
    originalIndividual.Groups.Skip(1).Zip(editedSettlement.Groups.Skip(1)).All(x=>x.First.Balance.Heb.ToArray().SequenceEqual(x.Second.Balance.Heb.ToArray())),
    "single-zone plant pipe edit affects only its physical owner");
Hold(()=>individual.ValidateTopology(individual.Groups.SelectMany(g=>g.Emissions.Select(e=>e.Id)).Skip(1)),
    "single-zone grouping does not permit missing served zone");

// Complete catalog technology census, including the equivalent direct-row representation.
// Tests independently preserve the historical applicability set; no expected energy is used.
int technologyCount=0,directTechnologyCount=0;
foreach(var meta in H5056HeatingDhwCatalog.All)
{
    var definition=new H5056HeatingDhwDefinition(new IVANCALC.Eaw.Core.Primitives.ZoneId("technology-census"),meta.Preset,"technology census");
    var hp=meta.Preset is H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler;
    var solar=meta.Preset==H5056HeatingDhwPreset.EfhSolarThermalWoodChip;
    Check(H5056ActualReferenceMethod.IsElectricalHeatPump(definition)==hp&&H5056ActualReferenceMethod.IsSolarWoodchip(definition)==solar&&
        H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(definition)==(meta.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35)&&
        H5056ResolvedHeatingEquipment.IsHydrogenFuelCell(definition)==(meta.Preset==H5056HeatingDhwPreset.EfhHydrogenFuelCell),
        "physical technology compatibility "+meta.Preset);
    technologyCount++;
    if(!H5056ActualReferenceMethod.Supports(meta.Preset)||!H5050ReferenceComparisonMethod.Supports(meta.Preset))continue;
    var e=H5056PhysicalOperatorResolution.DescribeLegacyOperator(meta.Preset);
    var direct=definition with{DirectEquipmentRows=new H5056DirectEquipmentRows(meta.Preset,e.ThermalAndRenewableParameters,e.Generation,e.Emission,e.Distribution,e.Dhw,e.Auxiliaries,e.HeatingStorage)
        {GeneratorKind=e.GeneratorKind,Carrier=e.Carrier,Services=e.Services}};
    Check(H5056ResolvedHeatingEquipment.GeneratorKind(direct)==H5056ResolvedHeatingEquipment.GeneratorKind(definition)&&
        H5056ResolvedHeatingEquipment.Carrier(direct)==H5056ResolvedHeatingEquipment.Carrier(definition)&&
        H5056ResolvedHeatingEquipment.Services(direct)==H5056ResolvedHeatingEquipment.Services(definition)&&
        H5056ActualReferenceMethod.IsRoom(direct)==H5056ActualReferenceMethod.IsRoom(definition)&&
        H5056ActualReferenceMethod.IsElectricalHeatPump(direct)==H5056ActualReferenceMethod.IsElectricalHeatPump(definition)&&
        H5056ActualReferenceMethod.IsInfrared(direct)==H5056ActualReferenceMethod.IsInfrared(definition)&&
        H5056ActualReferenceMethod.IsGasAbsorption(direct)==H5056ActualReferenceMethod.IsGasAbsorption(definition)&&
        H5056ActualReferenceMethod.IsTertiary(direct)==H5056ActualReferenceMethod.IsTertiary(definition)&&
        H5056ActualReferenceMethod.IsTwoPipe(direct)==H5056ActualReferenceMethod.IsTwoPipe(definition)&&
        H5056ActualReferenceMethod.IsSolarWoodchip(direct)==H5056ActualReferenceMethod.IsSolarWoodchip(definition),
        "same technology from catalog or direct rows "+meta.Preset);
    // The existing canonical graph builder consumes the same rows as the
    // numerical operator. Compare physical topology rather than source strings.
    var directGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(heatingDhw:new[]{direct}).Model;
    var catalogGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(heatingDhw:new[]{definition}).Model;
    Check(directGraph.GeneratorUnits.Select(g=>(g.Id,g.TechnologyId,g.Services)).SequenceEqual(catalogGraph.GeneratorUnits.Select(g=>(g.Id,g.TechnologyId,g.Services)))&&
        directGraph.Emissions.Select(e=>(e.Id,e.TechnologyId,e.Services)).SequenceEqual(catalogGraph.Emissions.Select(e=>(e.Id,e.TechnologyId,e.Services)))&&
        directGraph.Circuits.Select(c=>(c.Id,c.TechnologyId,c.Services)).SequenceEqual(catalogGraph.Circuits.Select(c=>(c.Id,c.TechnologyId,c.Services))),
        "canonical graph topology parity "+meta.Preset);
    directTechnologyCount++;
}
Console.WriteLine($"PHYSICAL TECHNOLOGY CENSUS PASS: {technologyCount} registered, {directTechnologyCount} supported direct-row families");

// Routing identity controls, synthetic inlet vectors, never production energy.
var rk=R.Scope.ForCalculatedState(H5050ScenarioKind.RealReferenceClimate,ClimateBasis.Reference,"model-a","climate-a");
var other=R.Scope.ForCalculatedState(H5050ScenarioKind.RealReferenceClimate,ClimateBasis.Reference,"model-a","climate-b");
var sk=R.Scope.ForCalculatedState(H5050ScenarioKind.RealSiteClimate,ClimateBasis.Site,"model-a","climate-c");
var zul=R.Scope.ForCalculatedState(H5050ScenarioKind.AllowableReferenceClimate,ClimateBasis.Reference,"zul-model","climate-a");
var link=new R.Connection("request","zone","generator",R.Service.SpaceHeating);
var request=new R.Request(rk,link,new MonthlyValues<EnergyKWh>(Enumerable.Range(1,12).Select(i=>(double)i)),"test-only",true);
R.Plan Bind(R.Scope scope)=>R.Bind(scope,new[]{"generator"},new[]{link},new[]{request});
Check(rk.HasCalculatedClimate&&Bind(rk).Groups.Single().ByService[R.Service.SpaceHeating].AnnualSum==78,"same-state request routes exact synthetic inlet");
Hold(()=>Bind(other),"same scenario but different climate fingerprint rejected");
Hold(()=>Bind(sk),"RK cannot be reused for SK");
Hold(()=>Bind(zul),"Actual cannot be reused for Zul");
Hold(()=>R.Scope.ForCalculatedState(H5050ScenarioKind.RealSiteClimate,ClimateBasis.Reference,"model","climate"),"scenario/climate disagreement rejected");
Hold(()=>R.Scope.ForCalculatedState(H5050ScenarioKind.RealReferenceClimate,ClimateBasis.Reference,"model",""),"missing climate fingerprint rejected");
Check(!new R.Scope(H5050ScenarioKind.RealReferenceClimate,"typed-fixture").HasCalculatedClimate,"legacy fixture scope not live calculated climate");
File.WriteAllText(Path.Combine(args[1],"control-six-state.json"),JsonSerializer.Serialize(new{Status="ORDINARY_CONTROL_NOT_M01",Checks=checks,MaxEebCarrierResidualKwh=maxResidual,receipt.AllSixPublished,receipt.AllSixSourceClosed,States=receipt.States.Select(s=>new{s.Scenario,s.Status,s.SourceClosed,Energy=s.PublishedEnergy})},new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(Path.Combine(args[1],"control-states.csv"),H5050ProductionReporting.StateCsv(report));
Console.WriteLine($"MASTER CONTROL PASS {checks}/{checks}");
var m01Directory=Path.Combine(args[1],"m01");
Directory.CreateDirectory(m01Directory);
void M01Status(string status,string? reason=null)=>File.WriteAllText(Path.Combine(m01Directory,"execution-status.json"),
    JsonSerializer.Serialize(new{Status=status,Reason=reason,NativeRhino="NOT_RUN"},new JsonSerializerOptions{WriteIndented=true}));
#if M01_FACTORY_AVAILABLE
M01Status("STARTED_ORDINARY_M01");
try
{
    var m01=M01Factory.Create(args[0],m01Directory);
    MasterM01Acceptance.Run(m01,m01Directory,System.Environment.GetEnvironmentVariable("EPB_REQUIRE_STATUTORY")=="1");
    M01Status("PASS_MANAGED_ORDINARY_M01_ENGINEERING");
}
catch(Exception ex)
{
    M01Status("FAIL_M01",ex.ToString());
    throw;
}
#else
M01Status("NOT_RUN_MODEL_FACTORY_MISSING","Model-owned ordinary M01Factory.cs has not been integrated.");
Console.WriteLine("M01 NOT RUN: model-owned factory missing.");
if(args.Length==3)throw new InvalidOperationException("M01 ACCEPTANCE HOLD: model-owned factory missing.");
#endif
static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model, EpbSourceReference source)
{
    var layer = new EpbMaterialLayer("L", "massive", 0.20, new EpbMaterialThermalProperty(0.20, null, source), source)
    { DynamicProperty = new EpbMaterialDynamicProperty(1800, 900, source) };
    var c = new EpbOpaqueConstruction("C", "fixture wall", new IEpbConstructionLayer[] { layer }, source);
    var perf = Performance(0.5, source);
    var external = new EawAssignedOpaqueConstruction(
        EawConstructionRole.ExternalWall, "EXT", c, perf, Iso52016MassDistributionClass.D,
        EawLayerAuthoringDirection.ExteriorToInterior, EawSurfaceColourClass.Intermediate, 0.6, "Outdoors", source,
        ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin: 0.20 * 1800 * 900,
        HeatCapacitySource: "STAGE_H_FIXTURE");
    return ConstructionAssignmentMaterializer.Create(model, new[] { external });
}

static EpbConstructionThermalPerformance Performance(double u, EpbSourceReference source)
{
    var d = new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal, 0.13, 0.04, 1.0 / u - 0.17, 1.0 / u, u, 0, u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946", d with { HeatFlowDirection = EpbHeatFlowDirection.Upward }, d, d with { HeatFlowDirection = EpbHeatFlowDirection.Downward }, EpbThermalTransmittanceSourceKind.CalculatedByStandard, source, Array.Empty<string>());
}


