using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Analysis.Contracts;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using System.Reflection;

if(args.Contains("--ref13b-shared-only")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref13bSharedEditorTests.Run);return;}
if(args.Contains("--ref9l-worker-only")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref9lWorkerTests.Run);return;}
if(args.Contains("--ref9m-worker-only")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref9mWorkerTests.Run);return;}
if(args.Contains("--ref9n-worker-only")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref9nWorkerTests.Run);return;}
if(args.Contains("--ref9p-worker-only")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref9pWorkerTests.Run);return;}
if(args.Contains("--ref9o-worker-only")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref9oWorkerTests.Run);return;}
if(args.Contains("--ref14b-single")){Ref13qHf3Tests.Run(BuildModel(),true);return;}
if(args.Contains("--ref14b5-groups")){Ref9iSharedMonthlyTests.Run(true,true,true,Ref14b5IndependentPlantTests.Run);return;}
if(args.Contains("--ref14b-shared")){Ref9iSharedMonthlyTests.Run(true,true,true,(r,e)=>Ref13bSharedEditorTests.Run(r,e,true));return;}
if(args.Contains("--ref14d-properties")){Ref14dPropertyTests.Run(BuildModel());return;}
if(args.Contains("--ref14d2-equipment")){Ref14d2EquipmentTests.Run(BuildModel());return;}
if(args.Contains("--ref14e-interface")){Ref14eInterfaceTests.Run(BuildModel());return;}
if(args.Contains("--ref14c11-national")){Ref13qHf3Tests.Run(BuildModel(),ref14c11:true);return;}
if(args.Contains("--ref14c8-national")){Ref13qHf3Tests.Run(BuildModel(),ref14c8:true);return;}
if(args.Contains("--ref13q-hf3")){Ref13qHf3Tests.Run(BuildModel());return;}
int count=0;
void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);Console.WriteLine("PASS "+name);count++;}
void Reject(Action a,string name){try{a();}catch(Exception){Check(true,name);return;}throw new InvalidOperationException("Unexpected success: "+name);}
var src=new EpbSourceReference("REF7F authoring geometry", "1", EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var building=BuildModel();var construction=BuildConstruction(building,src);
var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0);new ClimateComponent().TestSolve(climateDa);var climate=climateDa.Data[0]!;
var manager=new ZoneManagerComponent();
Check(manager.Params.Input.Count==9 && manager.Params.Input[8].Name=="Automatic Reference Topology" && manager.Params.Input[8].Optional && manager.Params.Input[7].Name=="Shared Monthly Equipment" && manager.Params.Input[7].Optional && manager.Params.Input[5].Name=="HEB Study" && manager.Params.Input[5].Optional && manager.Params.Input[6].Name=="Installed Physical Equipment" && manager.Params.Input[6].Optional,"Zone Manager preserves HEB port and appends optional physical equipment port");
var calculate=new EawCalculateCompleteComponent();Check(calculate.Params.Output.Count==11 && calculate.Params.Output[10].Name=="HEB Study Result","Calculate appended study output");
GH_TestDataAccess Manager(object? study=null){var d=new GH_TestDataAccess().WithInput(0,building);if(study is not null)d.WithInput(5,study);manager.TestSolve(d);return d;}
var flags=BindingFlags.Instance|BindingFlags.NonPublic;
void Edit(string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(manager,args);
_=Manager();Edit("ActivateSet","Default");Edit("SetProfile","WG_1_2");Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Cooling","NOT_INSTALLED");Edit("SetSystemService","Heating","GAS_COMBINATION_BOILER");Edit("SetSystemService","Ventilation","NATURAL");
var before=(EawZoneAssignmentPlan)Manager().Data[0]!;
Check(!before.IsPlaceholder && before.HebStudy is null,"Ordinary Zone Manager plan ready and unaffected");
var sd=new GH_TestDataAccess().WithInput(0,"HeatingComparison").WithInput(1,"REF7F physical authoring test").WithInput(2,"MajorRenovation");new HebStudyAuthoringComponent().TestSolve(sd);
var study=(EawHebStudy)sd.Data[0]!;
var plan=(EawZoneAssignmentPlan)Manager(study).Data[0]!;
Check(!plan.IsPlaceholder && plan.HebStudy is not null && plan.ValueFingerprint!=before.ValueFingerprint,"HEB authoring changes plan fingerprint, not equipment");
Check(EawFingerprint.Of(before.Systems)==EawFingerprint.Of(plan.Systems),"Installed systems unchanged");
EawModel Assemble(EawZoneAssignmentPlan p){var d=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,p);new EpbModelComponent().TestSolve(d);return ((EawModelGoo)d.Data[0]!).Value;}
var ordinary=Assemble(before);var model=Assemble(plan);
Check(model.HebStudy is {Mode:EawHebStudyMode.HeatingComparison} && ordinary.HebStudy is null && ordinary.ValueFingerprint!=model.ValueFingerprint,"EPB Model carries study; ordinary model unchanged");
Check(EawFingerprint.Of(ordinary.HeatingDhwDefinitions)==EawFingerprint.Of(model.HeatingDhwDefinitions),"EPB equipment definitions unchanged");
if(args.Contains("--ref10a-port-only",StringComparer.Ordinal)||args.Contains("--ref10b-editor-only",StringComparer.Ordinal))
{
    var start=count;
    Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");
    var noHeat=(EawZoneAssignmentPlan)Manager().Data[0]!;
    var baseModel=Assemble(noHeat);
    Check(baseModel.HeatingDhwDefinitions.Count==0 && baseModel.RegulatoryPartitions.Count==1 && baseModel.RegulatoryPartitions[0].HeatingDhwDefinitions.Count==0,"REF10A no competing heating owner in Stage-C model");
    var zone=baseModel.CoreProject!.UseZones.Single();
    var equipment=new H5056InstalledPhysicalSelection(zone.Id,"REF10A synthetic installed gas boiler",
        H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.EfhGasCombination70_55),
        // Stage-C authors NewBuilding; keep the explicit physical selection consistent with that project.
        new H5056InstalledCatalogInputs("REF10A synthetic design condition",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,-13.4));
    GH_TestDataAccess Port(object input){var da=new GH_TestDataAccess().WithInput(0,building).WithInput(6,input);manager.TestSolve(da);return da;}
    var attached=(EawZoneAssignmentPlan)Port(equipment).Data[0]!;
    Check(attached.InstalledPhysicalSelection is not null && attached.HebStudy is null,"REF10A real Zone Manager typed source");
    var authored=Assemble(attached);
    Check(authored.IsAuthoringReady && authored.HeatingDhwDefinitions.Count==1 && authored.RegulatoryPartitions.Count==1 && ReferenceEquals(authored.HeatingDhwDefinitions,authored.RegulatoryPartitions[0].HeatingDhwDefinitions),"REF10A EPB Model one authoritative partition equipment view");
    var calcDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(authored)).WithInput(1,true).WithInput(2,"MONTHLY");
    calculate.TestSolve(calcDa);
    var computed=(calcDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
    Check(computed is {Status:"Partial",Scenarios.Count:6} && computed.CalculationProfileId==H5050CatalogComparisonEnergy.ProfileId && !computed.IsComplete && computed.Scenarios.All(x=>x.Metrics["HEB"].Values.Count==12),"REF10A ordinary full component chain Calculate: "+calcDa.Data.GetValueOrDefault(1)+" "+string.Join(";",computed?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
    var cached=EnergyAssessmentWorker.Execute(authored,allowInstalledMigration:true);
    Check(cached.WasCacheHit,"REF10A ordinary component cache readback");
    var bad=authored with {RegulatoryPartitions=new[]{authored.RegulatoryPartitions.Single() with {HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>()}}};
    var ref10aRefused=EnergyAssessmentWorker.Execute(bad,allowInstalledMigration:true);
    Check(!ref10aRefused.WasCacheHit && ref10aRefused.Result.Data?.Status=="Failed","REF10A stale partition rejected before cache");
    Reject(()=>Port(equipment with {ZoneId=new IVANCALC.Eaw.Core.Primitives.ZoneId("WRONG")}),"REF10A wrong zone rejected by Zone Manager");
    Reject(()=>PhysicalAuthoringRuntime.Attach(noHeat,equipment with {Equipment=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.NwgDistrictHeating60_35)}),"REF10A mismatched usage rejected by Zone Manager binding");
    Check(Manager().Data[0] is EawZoneAssignmentPlan ref10aDisconnected && ref10aDisconnected.InstalledPhysicalSelection is null && Assemble(ref10aDisconnected).HeatingDhwDefinitions.Count==0,"REF10A disconnect restores no-heating owner");
    Console.WriteLine($"REF10A component chain checks {count-start}/{count-start}");
    if(args.Contains("--ref10b-editor-only",StringComparer.Ordinal))
    {
        var editorStart=count;
        var serialized=InstalledEquipmentAuthoring.Serialize(equipment);
        Check(EawFingerprint.Of(InstalledEquipmentAuthoring.Parse(serialized))==EawFingerprint.Of(equipment.Freeze()),"REF10B lossless typed equipment round trip");
        Reject(()=>InstalledEquipmentAuthoring.Parse(serialized.Insert(1,"\"caseId\":\"T59\",")),"REF10B unknown case selector rejected");
        Reject(()=>InstalledEquipmentAuthoring.Parse(serialized.Insert(1,"\"sourceId\":\"duplicate\",")),"REF10B duplicate property rejected");
        Reject(()=>InstalledEquipmentAuthoring.Parse("{invalid}"),"REF10B corrupt stored contract rejected");
        Reject(()=>InstalledEquipmentAuthoring.Resolve(serialized,null,true),"REF10B empty connected source refused instead of fallback");
        Edit("SetInstalledMonthlyEquipment",serialized);
        var editorPlan=(EawZoneAssignmentPlan)Manager().Data[0]!;
        Check(EawFingerprint.Of(editorPlan.InstalledPhysicalSelection)==EawFingerprint.Of(attached.InstalledPhysicalSelection),"REF10B local editor and external port give same frozen owner");
        var storedModel=Assemble(editorPlan);
        Check(EawFingerprint.Of(storedModel.HeatingDhwDefinitions)==EawFingerprint.Of(authored.HeatingDhwDefinitions),"REF10B saved editor flows through Stage-C without changing equipment");
        var storedCalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(storedModel)).WithInput(1,true).WithInput(2,"MONTHLY");
        calculate.TestSolve(storedCalc);
        var storedResult=(storedCalc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Check(storedResult is {Status:"Partial",Scenarios.Count:6} && storedResult.Scenarios.Zip(computed!.Scenarios).All(pair=>pair.First.Metrics["HEB"].Values.SequenceEqual(pair.Second.Metrics["HEB"].Values)),"REF10B full local editor Calculate equals external input");
        Reject(()=>Port(equipment),"REF10B simultaneous port and saved owner refused");
        Reject(()=>Edit("SetInstalledMonthlyEquipment",InstalledEquipmentAuthoring.Serialize(equipment with {ZoneId=new IVANCALC.Eaw.Core.Primitives.ZoneId("WRONG")})),"REF10B wrong-zone edit refused");
        Check(((EawZoneAssignmentPlan)Manager().Data[0]!).InstalledPhysicalSelection is not null,"REF10B invalid edit does not erase existing owner");
        Edit("SetInstalledMonthlyEquipment",(object)null!);
        Check(Manager().Data[0] is EawZoneAssignmentPlan cleared && cleared.InstalledPhysicalSelection is null && Assemble(cleared).HeatingDhwDefinitions.Count==0,"REF10B clear restores no installed monthly owner");
        Console.WriteLine($"REF10B editor checks {count-editorStart}/{count-editorStart}");
        if(args.Contains("--ref10c-fields",StringComparer.Ordinal))
        {
            var fieldStart=count;
            var fields=EquipmentFieldEditor.Read(serialized);
            var untouched=EquipmentFieldEditor.Apply(serialized,fields.ToDictionary(f=>f.Path,f=>f.Value));
            Check(EawFingerprint.Of(InstalledEquipmentAuthoring.Parse(untouched))==EawFingerprint.Of(equipment.Freeze()),"REF10C all fields preserve typed contract");
            Check(fields.Select(f=>f.Path).Distinct().Count()==fields.Count && fields.Any(f=>f.Kind==System.Text.Json.JsonValueKind.Number),"REF10C unique typed physical paths");
            var edited=EquipmentFieldEditor.Apply(serialized,new Dictionary<string,string>{{"/sourceId","REF10C project declared source"}});
            Check(InstalledEquipmentAuthoring.Parse(edited).SourceId=="REF10C project declared source","REF10C string edit reaches typed source");
            Reject(()=>EquipmentFieldEditor.Apply(serialized,new Dictionary<string,string>{{"/caseId","T59"}}),"REF10C unknown field refused");
            Reject(()=>EquipmentFieldEditor.Apply(serialized,new Dictionary<string,string>{{"/equipment/usageProfileId","WRONG"}}),"REF10C immutable use profile refused");
            var number=fields.First(f=>f.Kind==System.Text.Json.JsonValueKind.Number&&!f.ReadOnly);
            Reject(()=>EquipmentFieldEditor.Apply(serialized,new Dictionary<string,string>{{number.Path,"NaN"}}),"REF10C invalid numeric value refused");
            Reject(()=>EquipmentFieldEditor.Apply(serialized,new Dictionary<string,string>{{"/equipment/generatorKind","Nonexistent"}}),"REF10C invalid technology refused");
            Edit("SetInstalledMonthlyEquipment",untouched);
            var fieldModel=Assemble((EawZoneAssignmentPlan)Manager().Data[0]!);
            Check(EawFingerprint.Of(fieldModel.HeatingDhwDefinitions)==EawFingerprint.Of(authored.HeatingDhwDefinitions),"REF10C field editor reuses authoritative owner");
            var fieldCalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(fieldModel)).WithInput(1,true).WithInput(2,"MONTHLY");calculate.TestSolve(fieldCalc);
            var fieldResult=(fieldCalc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
            Check(fieldResult is {Status:"Partial",Scenarios.Count:6} && fieldResult.Scenarios.Zip(computed!.Scenarios).All(pair=>pair.First.Metrics["HEB"].Values.SequenceEqual(pair.Second.Metrics["HEB"].Values)),"REF10C field editor Calculate preserves HEB");
            Console.WriteLine($"REF10C field checks {count-fieldStart}/{count-fieldStart}");
        }

    }
    return;
}
Console.WriteLine("AUTHORED_DEFINITION,"+System.Text.Json.JsonSerializer.Serialize(model.HeatingDhwDefinitions));
var dcalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");calculate.TestSolve(dcalc);
Console.WriteLine("AUTHORED_STATUS,"+dcalc.Data.GetValueOrDefault(1)+"; "+dcalc.Data.GetValueOrDefault(2));
var result=dcalc.Data.GetValueOrDefault(10) as EawHebStudyResult;
Check(result is {States.Count:3,StatutoryAdmission:false} && dcalc.Data.GetValueOrDefault(0) is null && dcalc.Data.GetValueOrDefault(7) is null && dcalc.Data.GetValueOrDefault(9) is null,"Physical gas study returns three independent comparative states without statutory result");
Check(result!.ActualReference is not null && result.ActualSite is not null && result.AllowableReference is not null && result.States.All(x=>x.MonthlyHebKilowattHours.Count==12 && x.MonthlyHebKilowattHours.All(v=>double.IsFinite(v)&&v>=0)),"36 authored monthly HEB values are finite and nonnegative");
Check(result.States.All(x=>x.CalculationRoute.Contains("AP parity unqualified")) && dcalc.Data.GetValueOrDefault(2)?.ToString()?.Contains("AP parity unqualified")==true,"Physical study does not claim independent reference-tool parity");
Check(result.States.All(x=>x.ComparativeH5050 is {IsComplete:false} v && v.ExecutionProfileId=="AT2025-H5050-PhysicalGasComparisonOnly-v1" && v.ReferenceRequirementBoundary?.NormativeLimitAvailable!=true),"Comparative EEB/PEB/CO2 attached to each state without statutory admission");
Check(result.States.All(x=>Enumerable.Range(0,12).All(i=>Math.Abs(x.ComparativeH5050!.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-x.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"36 authored monthly H5050 final-energy sums close against HEB plus HHSB");
Check(result.States.All(x=>x.ComparativeH5050!.Ledger.Flows.All(f=>f.Carrier is H5050EnergyCarrier.GaseousFossil or H5050EnergyCarrier.Electricity)),"No district carrier inherited from service template");
Check(result.ActualReference!.ComparativeH5050!.Ledger.Flows.Where(x=>x.Carrier==H5050EnergyCarrier.GaseousFossil).All(f=>f.SourceId.Contains("independent physical gas boiler")),"Gas carrier provenance labels installed generator, not district service template");
foreach(var receipt in result.States){var v=receipt.ComparativeH5050!;Console.WriteLine($"AUTHORED_H5050,{receipt.State},{receipt.ClimateBasis},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{v.HouseholdOrOperationalElectricity.AnnualSum:R}");}
foreach(var receipt in result.States) Console.WriteLine($"AUTHORED_HEB,{receipt.State},{receipt.ClimateBasis},{receipt.AnnualHebKilowattHours:R},{receipt.AnnualHebSpecific:R},"+string.Join(",",receipt.MonthlyHebKilowattHours.Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
var installed=model.HeatingDhwDefinitions.Single();
Check(H5056ActualReferenceMethod.IsPhysicalInstantaneousGas(installed) && installed.GeneratorClassification!.Fuel==H5056EnergyCarrier.NaturalGas && H5056HeatingDhwCatalog.Metadata(installed.Preset).EnergyCarrier==H5056EnergyCarrier.DistrictHeat,"Independent gas generator selected despite district service template");
var request=(EawCalculationRequest)typeof(EnergyAssessmentWorker).GetMethod("PrepareNativeRequest",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[]{model})!;
EawHebStudyResult Rated(double kw)
{
    var def=installed with {GeneratorClassification=installed.GeneratorClassification! with {NominalPowerKilowatts=kw,AutomaticNominalPower=false},Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:kw)};
    return study.Calculate(request with {HeatingDhwDefinitions=new[]{def}});
}
var rated12=Rated(12);var rated24=Rated(24);
Check(rated12.States.All(x=>x.MonthlyHebKilowattHours.Count==12) && rated24.States.All(x=>x.MonthlyHebKilowattHours.Count==12),"12 and 24 kW physical ratings execute both actual climates and allowable reference");
Check(Math.Abs(rated12.ActualReference!.AnnualHebKilowattHours-rated24.ActualReference!.AnnualHebKilowattHours)>1e-6,"Installed nominal rating changes actual HEB");
Check(rated12.States.Concat(rated24.States).All(x=>x.ComparativeH5050 is {IsComplete:false} && Enumerable.Range(0,12).All(i=>Math.Abs(x.ComparativeH5050.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-x.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"72 additional rated H5050 monthly sums close without statutory admission");
Check(rated12.AllowableReference!.MonthlyHebKilowattHours.Zip(rated24.AllowableReference!.MonthlyHebKilowattHours,(x,y)=>Math.Abs(x-y)).Max()<1e-8,"Independent allowable result does not inherit actual gas rating");
foreach(var tuple in new[]{(12d,rated12),(24d,rated24)})foreach(var receipt in tuple.Item2.States) Console.WriteLine($"RATED_HEB,{tuple.Item1:R},{receipt.State},{receipt.ClimateBasis},{receipt.AnnualHebKilowattHours:R}");
// REF7H exercises the actual typed Grasshopper authoring path, not a validation fixture.
var sixDa=new GH_TestDataAccess().WithInput(0,"SixStateComparison").WithInput(1,"REF7H authored six-state test").WithInput(2,"MajorRenovation");
new HebStudyAuthoringComponent().TestSolve(sixDa);
var sixStudy=(EawHebStudy)sixDa.Data[0]!;
var sixModel=Assemble((EawZoneAssignmentPlan)Manager(sixStudy).Data[0]!);
var sixCalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(sixModel)).WithInput(1,true).WithInput(2,"MONTHLY");calculate.TestSolve(sixCalc);
Console.WriteLine("SIX_STATE_STATUS,"+sixCalc.Data.GetValueOrDefault(1)+"; "+sixCalc.Data.GetValueOrDefault(2));
var six=sixCalc.Data.GetValueOrDefault(10) as EawHebStudyResult;
Check(six is {States.Count:6,StatutoryAdmission:false} && sixCalc.Data.GetValueOrDefault(0) is null && sixCalc.Data.GetValueOrDefault(7) is null && sixCalc.Data.GetValueOrDefault(9) is null,"Six-state authored route returns no statutory result");
Check(six!.States.Select(x=>x.ComparativeH5050!.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.AllowableReferenceClimate,H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate,H5050ScenarioKind.AllowableSiteClimate}),"Six states in RK/SK order, distinct identities");
Check(six.States.All(x=>x.ComparativeH5050 is {IsComplete:false} v && Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6)),"72 monthly comparative carrier sums close");
Check(six.AllowableDesignLtWattsPerKelvin>0 && six.AllowableCombinedPowerKilowatts>0,"Single declared RK allowable LT and installed reference rating");
Check(result.States.All(x=>x.MonthlyHebKilowattHours.SequenceEqual(six.States.Single(y=>y.State==x.State && y.ClimateBasis==x.ClimateBasis).MonthlyHebKilowattHours)),"Three REF7G states preserved exactly in six-state result");
EawHebStudyResult SixRated(double kw) => sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{installed with {GeneratorClassification=installed.GeneratorClassification! with {NominalPowerKilowatts=kw,AutomaticNominalPower=false},Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:kw)}}});
var six12=SixRated(12);var six24=SixRated(24);
Check(six12.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(six24.AllowableSite!.MonthlyHebKilowattHours) && six12.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(six24.AllowableReference!.MonthlyHebKilowattHours),"Both allowable climates independent of actual installed power");
Check(six12.ReferenceVentilationReference!.AnnualHebKilowattHours!=six24.ReferenceVentilationReference!.AnnualHebKilowattHours,"Reference ventilation states retain installed generator characteristics");
Check(six12.States.Concat(six24.States).All(x=>x.ComparativeH5050 is {IsComplete:false} v && Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6)),"144 additional monthly comparative carrier sums close");
foreach(var (label,x) in new[]{("Auto",six),("12",six12),("24",six24)})foreach(var receipt in x.States){var v=receipt.ComparativeH5050!;Console.WriteLine($"SIX_STATE,{label},{v.Scenario},{receipt.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{x.AllowableDesignLtWattsPerKelvin:R},{x.AllowableCombinedPowerKilowatts:R}");}
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{installed with {GeneratorClassification=installed.GeneratorClassification! with {Fuel=H5056EnergyCarrier.DistrictHeat}}}}),"Six-state unsupported generator refused atomically");
Reject(()=> (sixStudy with {SiteDesignOutdoorCelsius=-13}).Calculate(request),"Six-state climate sizing override refused");
// Independent installed storage is a physical contract, not a catalog retrofit.
var ownedGas=installed with {
 GeneratorClassification=installed.GeneratorClassification! with {GeneratorKind=H5056GeneratorKind.CondensingBoiler,Section18BoilerFamily=H5056Section18BoilerFamily.Condensing,GeneratorTypeId="GAS_CONDENSING_BOILER",NominalPowerKilowatts=12,AutomaticNominalPower=false},
 Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:12),
 NativeGeneratorIdentity=new H5056NativeGeneratorIdentity("ownedSystem","ownedBoiler",installed.ZoneId,H5056GeneratorKind.CondensingBoiler,H5056EnergyCarrier.NaturalGas,true,true,"ZONE_MANAGER:REF7H independent typed test"),
 DhwTopology=installed.DhwTopology! with {GeneratorPhysicalId="ownedBoiler",LossInput=installed.DhwTopology!.LossInput with {StorageType=H5056DhwStorageType.IndirectPost1994,StorageVolumeLitres=200,StorageConnectionsInsulated=true,StorageLocation=H5056PipeLocation.Unconditioned,ProjectDeclaredAndValidated=true,SourceTranscribed=false}},
 StorageTopology=new[]{new H5056StorageTopologyDescriptor(H5056StorageServiceRole.DomesticHotWater,"indirect",200,H5056PipeLocation.Unconditioned.ToString(),"REF7H independent typed test"){PhysicalStorageId="ownedCylinder"}}
};
Check(H5056ActualReferenceMethod.IsPhysicalStoredGas(ownedGas),"Owned stored gas classified independently from service template");
var stored=sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{ownedGas}});
Check(stored.States.Count==6 && stored.States.All(x=>x.ComparativeH5050 is {IsComplete:false} v && Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6)),"Owned indirect cylinder six-state 72-month closure");
Check(stored.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(six12.AllowableReference!.MonthlyHebKilowattHours) && stored.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(six12.AllowableSite!.MonthlyHebKilowattHours),"Stored gas allowable equipment independent of actual cylinder");
Check(stored.ActualReference!.AnnualHebKilowattHours!=six12.ActualReference!.AnnualHebKilowattHours,"Actual stored gas changes actual energy");
foreach(var receipt in stored.States){var v=receipt.ComparativeH5050!;Console.WriteLine($"SIX_STATE,Stored12,{v.Scenario},{receipt.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{stored.AllowableDesignLtWattsPerKelvin:R},{stored.AllowableCombinedPowerKilowatts:R}");}
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{ownedGas with {StorageTopology=Array.Empty<H5056StorageTopologyDescriptor>()}}}),"Stored gas without physical cylinder rejected");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{ownedGas with {StorageTopology=new[]{ownedGas.StorageTopology[0] with {VolumeLitres=201}}}}}),"Stored gas mismatched cylinder volume rejected");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{ownedGas with {NativeGeneratorIdentity=ownedGas.NativeGeneratorIdentity! with {GeneratorId="other"}}}}),"Stored gas mismatched owner rejected");
// REF7I: two distinct physical pellet families, independent of the legacy service preset.
H5056HeatingDhwDefinition Pellet(bool condensing,double power) => ownedGas with {
 GeneratorClassification=ownedGas.GeneratorClassification! with {Fuel=H5056EnergyCarrier.Biomass,GeneratorKind=condensing?H5056GeneratorKind.CondensingBoiler:H5056GeneratorKind.Boiler,Section18BoilerFamily=condensing?H5056Section18BoilerFamily.PelletCondensing:H5056Section18BoilerFamily.PelletAutomatic,GeneratorTypeId=condensing?"PELLET_CONDENSING":"PELLET_AUTOMATIC",NominalPowerKilowatts=power,ConstructionYear=2022},
 Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:power),
 NativeGeneratorIdentity=ownedGas.NativeGeneratorIdentity! with {Kind=condensing?H5056GeneratorKind.CondensingBoiler:H5056GeneratorKind.Boiler,Carrier=H5056EnergyCarrier.Biomass}
};
var pellet12=Pellet(false,12);var pellet24=Pellet(true,24);
Check(H5056ActualReferenceMethod.IsPhysicalPellet(pellet12) && H5056ActualReferenceMethod.IsPhysicalPellet(pellet24) && !H5056ActualReferenceMethod.IsPhysicalGas(pellet12),"Physical pellet families independently classified");
var p12=sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{pellet12}});
var p24=sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{pellet24}});
Check(p12.States.Count==6 && p24.States.Count==6,"Both pellet families execute six states");
Check(p12.States.Concat(p24.States).All(x=>x.ComparativeH5050 is {IsComplete:false} v && v.ExecutionProfileId=="AT2025-H5050-PhysicalPelletComparisonOnly-v1" && v.Ledger.Flows.Any(f=>f.Carrier==H5050EnergyCarrier.SolidBiogenic) && v.Ledger.Flows.All(f=>f.Carrier is H5050EnergyCarrier.SolidBiogenic or H5050EnergyCarrier.Electricity) && Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6)),"144 pellet monthly balances close without gas/district substitution");
Check(p12.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(p24.AllowableReference!.MonthlyHebKilowattHours) && p12.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(p24.AllowableSite!.MonthlyHebKilowattHours),"Pellet allowable plant independent of actual technology subtype/rating");
Check(p12.AllowableReference!.AnnualHebKilowattHours!=six12.AllowableReference!.AnnualHebKilowattHours,"Pellet and gas use distinct allowable equipment");
Check(p12.ActualReference!.AnnualHebKilowattHours!=p24.ActualReference!.AnnualHebKilowattHours,"Actual pellet family/rating affects energy");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{pellet12 with {GeneratorClassification=pellet12.GeneratorClassification! with {ConstructionYear=1994}}}}),"Pellet outside source table year rejected");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{pellet12 with {NativeGeneratorIdentity=pellet12.NativeGeneratorIdentity! with {Carrier=H5056EnergyCarrier.NaturalGas}}}}),"Pellet owner carrier mismatch rejected");
foreach(var (label,x) in new[]{("Pellet12",p12),("PelletCond24",p24)})foreach(var receipt in x.States){var v=receipt.ComparativeH5050!;Console.WriteLine($"SIX_STATE,{label},{v.Scenario},{receipt.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{x.AllowableDesignLtWattsPerKelvin:R},{x.AllowableCombinedPowerKilowatts:R}");}
// REF7J: physical district, no storage; explicitly typed supply class and owner.
var district=installed with {
 Overrides=null,
 GeneratorClassification=new H5056GeneratorClassification(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,"DISTRICT_SECONDARY",null,null){IndependentProductionGenerator=true,AutomaticNominalPower=true,DistrictSupplyClass=H5056DistrictSupplyClass.NonRenewable},
 NativeGeneratorIdentity=new H5056NativeGeneratorIdentity("districtSystem","exchanger",installed.ZoneId,H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,true,true,"ZONE_MANAGER:REF7J typed test"),
 DhwTopology=installed.DhwTopology! with {GeneratorPhysicalId="exchanger"},
 HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(H5056PipeLocation.Conditioned,H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,H5056PipeInsulationRatio.EqualDiameterPre2025,H5056PipeInsulationRatio.OneThird,true,true,true,SourceId:"REF7J district physical pipes",DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55)
};
Check(H5056ActualReferenceMethod.IsPhysicalDistrict(district),"Typed secondary district supply and owner admitted to comparison");
var districtSix=sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{district}});
Check(districtSix.States.Count==6 && districtSix.States.All(x=>x.ComparativeH5050 is {IsComplete:false} v && v.ExecutionProfileId=="AT2025-H5050-PhysicalDistrictComparisonOnly-v1" && v.Ledger.Flows.Any(f=>f.Carrier==H5050EnergyCarrier.DistrictHeatNonRenewable) && v.Ledger.Flows.All(f=>f.Carrier is H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.Electricity)),"Six district states, carrier separated, no statutory posting");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{district with {GeneratorClassification=district.GeneratorClassification! with {DistrictSupplyClass=null}}}}),"Undeclared district supply class rejected");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{district with {NativeGeneratorIdentity=district.NativeGeneratorIdentity! with {GeneratorId="other"}}}}),"Mismatched district generator owner rejected");
H5056HeatingDhwDefinition WithBuffer(H5056HeatingDhwDefinition d,double litres)=>d with {
 HeatingStorageAuthoring=new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:litres,Location:H5056PipeLocation.Unconditioned,ConnectionsInsulated:true,AgeClass:H5056HeatingStorageAgeClass.From1994,SizingRoute:H5056HeatingStorageSizingRoute.ExplicitVolume,TemperatureRoute:H5056HeatingStorageTemperatureRoute.Explicit,ExplicitMeanStorageTemperatureCelsius:38,HasElectricImmersionHeater:false,HasSolarRegister:false,SourceId:"REF7J explicit buffer"){PhysicalStorageId="buffer"},
 StorageTopology=d.StorageTopology.Append(new H5056StorageTopologyDescriptor(H5056StorageServiceRole.SpaceHeating,"buffer",litres,H5056PipeLocation.Unconditioned.ToString(),"REF7J explicit buffer"){PhysicalStorageId="buffer"}).ToArray()
};
var b200=WithBuffer(pellet12,200);var b400=WithBuffer(pellet12,400);
Check(H5056ActualReferenceMethod.IsPhysicalPellet(b200)&&H5056ActualReferenceMethod.HasOwnedHeatingBuffer(b200),"Independent DHW cylinder and heating buffer admitted");
var buf200=sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{b200}});var buf400=sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{b400}});
Check(buf200.States.Count==6 && buf400.States.Count==6,"Both buffer sizes execute six states");
Check(buf200.ActualReference!.AnnualHebKilowattHours!=p12.ActualReference!.AnnualHebKilowattHours && buf200.ActualReference.AnnualHebKilowattHours!=buf400.ActualReference!.AnnualHebKilowattHours,"Physical buffer and volume affect actual HEB");
Check(buf200.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(p12.AllowableReference!.MonthlyHebKilowattHours)&&buf400.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(p12.AllowableSite!.MonthlyHebKilowattHours),"Actual buffer does not change independent reference plant");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{b200 with {HeatingStorageAuthoring=b200.HeatingStorageAuthoring! with {PhysicalStorageId="ownedCylinder"}}}}),"Aliased buffer and DHW cylinder rejected");
Reject(()=>sixStudy.Calculate(request with {HeatingDhwDefinitions=new[]{b200 with {HeatingStorageAuthoring=b200.HeatingStorageAuthoring! with {ExplicitVolumeLitres=201}}}}),"Conflicting buffer volume rejected");
Check(districtSix.States.Concat(buf200.States).Concat(buf400.States).All(x=>x.ComparativeH5050 is {IsComplete:false} v && Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-x.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6)),"216 new monthly carrier balances close");
foreach(var (label,plant,baseline) in new[]{("Gas",installed,six),("District",district,districtSix),("Buffer",b200,buf200)}) {
 var alternative=(sixStudy with {RetainPrintedReferenceHeatingFraction=true}).Calculate(request with {HeatingDhwDefinitions=new[]{plant}});
 Check(alternative.States.Count==6 && alternative.States.All(x=>!x.StatutoryAdmission) && alternative.AllowableCombinedPowerKilowatts==baseline.AllowableCombinedPowerKilowatts && alternative.AllowableDesignLtWattsPerKelvin==baseline.AllowableDesignLtWattsPerKelvin,$"{label}: printed fraction alternative keeps independent reference design");
 foreach(var (mode,periodStudy) in new[]{("FullActiveMonth",baseline),("Printed",alternative)}) {
  var rk=periodStudy.AllowableReferenceTimebase!;var sk=periodStudy.AllowableSiteTimebase!;
  Check(rk.Months.Count==12 && sk.Months.Count==12 && rk.ClimateBasis==ClimateBasis.Reference && sk.ClimateBasis==ClimateBasis.Site && !rk.Months.Select(m=>m.OutdoorCelsius).SequenceEqual(sk.Months.Select(m=>m.OutdoorCelsius)) && rk.RetainPrintedHeatingFraction==(mode=="Printed") && sk.RetainPrintedHeatingFraction==rk.RetainPrintedHeatingFraction && rk.Months.Concat(sk.Months).All(m=>m.HeatingDays.HasValue && m.PrintedHeatingFraction.HasValue && m.AppliedHeatingFraction==(mode=="Printed"?m.PrintedHeatingFraction:m.HeatingDays>0?1d:0d)), $"{label}: {mode} consistent independent RK/SK timebase");
  foreach(var period in new[]{rk,sk})foreach(var m in period.Months)Console.WriteLine($"TIMEBASE,{label},{mode},{period.ClimateBasis},{m.Month},{m.OutdoorCelsius:R},{m.CalendarDays},{m.HeatingDays:R},{m.PrintedHeatingFraction:R},{m.AppliedHeatingFraction:R}");
  Console.WriteLine($"TIMEBASE_HEB,{label},{mode},{periodStudy.AllowableReference!.AnnualHebKilowattHours:R},{periodStudy.AllowableSite!.AnnualHebKilowattHours:R}");
 }
}
foreach(var (label,x) in new[]{("DistrictSecondary",districtSix),("PelletBuffer200",buf200),("PelletBuffer400",buf400)})foreach(var receipt in x.States){var v=receipt.ComparativeH5050!;Console.WriteLine($"SIX_STATE,{label},{v.Scenario},{receipt.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{x.AllowableDesignLtWattsPerKelvin:R},{x.AllowableCombinedPowerKilowatts:R}");}
var method=new H5056ActualReferenceMethod("REF7G negative controls");
Reject(()=>method.Resolve(installed with {GeneratorClassification=installed.GeneratorClassification! with {Fuel=H5056EnergyCarrier.DistrictHeat}}),"Mismatched physical fuel refused");
Reject(()=>method.Resolve(installed with {GeneratorClassification=installed.GeneratorClassification! with {ConstructionYear=null}}),"Missing physical construction year refused");
Reject(()=>method.Resolve(installed with {GeneratorClassification=installed.GeneratorClassification! with {NominalPowerKilowatts=12},Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:24)}),"Conflicting physical nominal ratings refused");
Reject(()=>method.Resolve(installed with {DhwTopology=installed.DhwTopology! with {LossInput=installed.DhwTopology!.LossInput with {HasCirculation=true}}}),"Unsupported DHW circulation topology refused");
Reject(()=>method.Resolve(installed with {DhwTopology=installed.DhwTopology! with {LossInput=installed.DhwTopology!.LossInput with {StorageType=H5056DhwStorageType.IndirectPost1994}}}),"Unsupported DHW storage topology refused");
var normalCalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(ordinary)).WithInput(1,true).WithInput(2,"MONTHLY");calculate.TestSolve(normalCalc);
Console.WriteLine("ORDINARY_AUTHORED_STATUS,"+normalCalc.Data.GetValueOrDefault(1)+"; "+normalCalc.Data.GetValueOrDefault(2));
Check(normalCalc.Data.GetValueOrDefault(10) is null,"Ordinary route does not emit HEB study");
var migrationCount=0;
void MigrationCheck(bool condition,string label){if(!condition)throw new InvalidOperationException("REF9 "+label);migrationCount++;Console.WriteLine("REF9 PASS "+label);}
var ordinaryRequest=(EawCalculationRequest)typeof(EnergyAssessmentWorker).GetMethod("PrepareNativeRequest",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[]{ordinary})!;
MigrationCheck(H5056InstalledPlantMigration.TryBind(ordinaryRequest,out var boundRequest),"ordinary installed gas automatically selected");
var autoReceipt=normalCalc.Data.GetValueOrDefault(7) as EawReferenceCompatibleResult;
var autoResult=(normalCalc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
MigrationCheck(autoReceipt is {StatutoryAdmission:false} && autoResult is {IsComplete:false,Status:"Partial",Scenarios.Count:6} && autoResult.Scenarios.All(x=>!x.IsComplete && x.RequirementChecks.Count==0),"ordinary Zone Manager through Calculate emits partial physical Result without statutory admission");
MigrationCheck(autoResult!.Scenarios.Single(x=>x.CoreScenario==autoReceipt!.ComparativeH5050!.Scenario).Metrics["HEB"].Values.SequenceEqual(autoReceipt!.MonthlyHebKilowattHours),"ordinary Result HEB equals migrated receipt");
foreach(var physical in new[]{installed,installed with {GeneratorClassification=installed.GeneratorClassification! with {NominalPowerKilowatts=12,AutomaticNominalPower=false},Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:12)},district,b200})
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
{
    var input=ordinaryRequest with {ClimateBasis=basis,HeatingDhwDefinitions=new[]{physical}};
    var migrated=H5056InstalledPlantMigration.Calculate(input)?.GetReferenceCompatibleResult();
    var explicitRun=new At2025EawCalculationOrchestrator().Calculate(input with {ActualReferenceMethod=new H5056ActualReferenceMethod("REF9 explicit control")});
    var control=explicitRun.GetReferenceCompatibleResult();
    MigrationCheck(migrated is not null && control is not null && migrated.MonthlyHebKilowattHours.SequenceEqual(control.MonthlyHebKilowattHours) && migrated.ComparativeH5050!.FinalEnergyDemand.ToArray().SequenceEqual(control.ComparativeH5050!.FinalEnergyDemand.ToArray()) && !migrated.StatutoryAdmission,"exact physical operator parity "+physical.GeneratorClassification!.Fuel+"/"+basis);
}
MigrationCheck(!H5056InstalledPlantMigration.TryBind(ordinaryRequest with {ActualReferenceMethod=new H5056ActualReferenceMethod("explicit")},out _),"explicit method is not replaced");
MigrationCheck(!H5056InstalledPlantMigration.TryBind(ordinaryRequest with {HeatingDhwDefinitions=new[]{installed with {GeneratorClassification=null}}},out _),"catalog-only definition does not trigger migration");
MigrationCheck(!H5056InstalledPlantMigration.TryBind(ordinaryRequest with {ExternalSystemEnergy=new H5050ExternalSystemEnergy(H5057FinalEnergyIntegrated:true)},out _),"external energy owner is not suppressed");

var disconnected=(EawZoneAssignmentPlan)Manager().Data[0]!;Check(disconnected.HebStudy is null && disconnected.ValueFingerprint==before.ValueFingerprint,"Disconnecting study restores original assignment fingerprint");
Reject(()=>Manager("not typed"),"Zone Manager rejects untyped study");
Reject(()=>new HebStudyAuthoringComponent().TestSolve(new GH_TestDataAccess().WithInput(0,"0").WithInput(1,"test")),"Numeric enum text refused");
Reject(()=>new HebStudyAuthoringComponent().TestSolve(new GH_TestDataAccess().WithInput(0,"HeatingComparison").WithInput(1,"test")),"Allowable benchmark required");
Reject(()=>new HebStudyAuthoringComponent().TestSolve(new GH_TestDataAccess().WithInput(0,"ActualSite").WithInput(1,"test").WithInput(6,-13d)),"Inapplicable RK design temperature rejected");
Reject(()=>new HebClimateClassesComponent().TestSolve(new GH_TestDataAccess().WithInput(0,"test").WithInput(1,"Reference").WithInput(2,new double[792])),"Invalid climate calendar rejected");
Reject(()=>new HebHeatPumpRatingsComponent().TestSolve(new GH_TestDataAccess().WithInput(0,"test").WithInput(1,8d)),"Missing explicit HP fields rejected");
var hours=Enumerable.Range(1,12).Select(m=>Enumerable.Range(0,66).Select(i=>i==30?DateTime.DaysInMonth(2025,m)*24d:0d).ToArray()).ToArray();
var rc=new H5056ComparisonClimateClasses("Synthetic common-year test",hours,ClimateBasis.Reference);
var frozen=(new EawHebStudy(EawHebStudyMode.ActualReference,"test",ReferenceClasses:rc)).Freeze();hours[0][30]=0;Check(frozen.ReferenceClasses!.Hours[0][30]==744,"Climate input detached from mutable source array");
Reject(()=>new EawHebStudy(EawHebStudyMode.ActualSite,"test",SiteClasses:frozen.ReferenceClasses).Freeze(),"Wrong climate basis rejected");
Console.WriteLine($"REF7J authoring checks PASS {count}/{count}");
var priorChecks=count;
H5056HeatingDhwDefinition PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind kind,double power=12,double cylinder=200)
{
 var physical=new H5056PhysicalHeatPumpServices("REF7K synthetic authored source",kind);
 return ownedGas with {
  PhysicalHeatPumpServices=physical,
  GeneratorClassification=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"PHYSICAL_HP_"+kind,null,power){ConstructionYear=2022,IndependentProductionGenerator=true,HeatPumpSourceSinkFamily=physical.Family},
  NativeGeneratorIdentity=new H5056NativeGeneratorIdentity("ownedSystem","ownedBoiler",installed.ZoneId,H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,true,true,"ZONE_MANAGER:REF7K typed source"),
  Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:power,HeatingFlowTemperatureCelsius:40,HeatingReturnTemperatureCelsius:30),
  HeatingDistributionAuthoring=district.HeatingDistributionAuthoring! with {DesignFlowTemperatureCelsius=40,DesignReturnTemperatureCelsius=30},
  DhwTopology=ownedGas.DhwTopology! with {LossInput=ownedGas.DhwTopology!.LossInput with {StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageVolumeLitres=cylinder}},
  StorageTopology=ownedGas.StorageTopology.Select(x=>x with {VolumeLitres=cylinder}).ToArray()
 };
}
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine})
{
 var hp=PhysicalHp(kind);
 Check(H5056ActualReferenceMethod.IsPhysicalHeatPump(hp),$"REF7K {kind}: explicit physical service contract");
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
 {
  var req=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7K independent physical source").ApplyTo(request with {HeatingDhwDefinitions=new[]{hp}});
  var run=new At2025EawCalculationOrchestrator().Calculate(req);
  var z=run.H5056HeatingDhw?.Zones.SingleOrDefault();
  if(run.Exception is not null || z is null) throw new InvalidOperationException($"REF7K {kind} {basis}: "+string.Join(" | ",run.Diagnostics.Select(x=>x.Code+":"+x.Message)),run.Exception);
  var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("Missing REF7K comparative result");
  var v=rec.ComparativeH5050!;
  var migrated=H5056InstalledPlantMigration.Calculate(ordinaryRequest with {ClimateBasis=basis,HeatingDhwDefinitions=new[]{hp}})?.GetReferenceCompatibleResult();
  MigrationCheck(migrated is not null && migrated.MonthlyHebKilowattHours.SequenceEqual(rec.MonthlyHebKilowattHours) && migrated.ComparativeH5050!.FinalEnergyDemand.ToArray().SequenceEqual(v.FinalEnergyDemand.ToArray()),"exact HP operator parity "+kind+"/"+basis);
  Check(v is {IsComplete:false} && !rec.StatutoryAdmission && v.Ledger.Flows.All(x=>x.Carrier==H5050EnergyCarrier.Electricity),$"REF7K {kind} {basis}: no borrowed carrier or statutory posting");
  Check(Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-rec.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6),$"REF7K {kind} {basis}: 12 monthly balances");
  var cells=z.ReferenceHeatPumpCrossClassCells??throw new InvalidOperationException("Missing REF7K cell evidence");
  Check(cells.Count>0 && cells.All(c=>c.Occupancy>=0 && c.Occupancy<=1 && c.HeatingHours+c.DhwHours<=c.CalendarHours+1e-9 && c.PhysicalHeatingSourceCelsius.HasValue && c.PhysicalDhwSourceCelsius.HasValue && c.PhysicalDhwPartLoad.HasValue),$"REF7K {kind} {basis}: common runtime and source evidence");
  Check(cells.All(c=>c.PhysicalHeatingSourceCelsius==hp.PhysicalHeatPumpServices!.SourceTemperature(c.DailyClass) && c.PhysicalDhwSourceCelsius==hp.PhysicalHeatPumpServices!.SourceTemperature(c.HourlyClass)),$"REF7K {kind} {basis}: source-specific class temperatures");
  Check(Enumerable.Range(1,12).All(m=>Math.Abs(cells.Where(c=>c.Month==m).Sum(c=>c.HeatingDrive)-z.Ledger.GenerationFinalEnergyElectricityHeating[m-1])<1e-6 && Math.Abs(cells.Where(c=>c.Month==m).Sum(c=>c.DhwDrive)-z.Ledger.GenerationFinalEnergyElectricityDhw[m-1])<1e-6),$"REF7K {kind} {basis}: independent monthly drive ledger");
  Console.WriteLine($"HP_ACTUAL,{kind},{basis},{rec.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{cells.Count},{z.Ledger.GenerationFinalEnergyElectricityHeating.AnnualSum:R},{z.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum:R}");
  foreach(var c in cells) Console.WriteLine("HP_CELL,"+kind+","+basis+","+System.Text.Json.JsonSerializer.Serialize(c));
 }
}
var typedHp=PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir);
Reject(()=>method.Resolve(typedHp with {PhysicalHeatPumpServices=typedHp.PhysicalHeatPumpServices! with {SourceKind=H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater}}),"REF7K mismatched source family refused");
Reject(()=>method.Resolve(typedHp with {StorageTopology=Array.Empty<H5056StorageTopologyDescriptor>()}),"REF7K missing physical storage refused");
Reject(()=>sixStudy.Prepare(request with {HeatingDhwDefinitions=new[]{typedHp}}),"REF7K unqualified six-state reference route stays closed");
Console.WriteLine($"REF7K additional checks PASS {count-priorChecks}/{count-priorChecks}");
Console.WriteLine($"REF9 migration checks {migrationCount}/{migrationCount}");
if(args.Contains("--ref9-only",StringComparer.Ordinal))return;
// REF9B: independent state routing from ordinary installed physical inputs.
var ref9bCount=0;
void Ref9BCheck(bool ok,string label){if(!ok)throw new InvalidOperationException("REF9B "+label);ref9bCount++;Console.WriteLine("REF9B PASS "+label);}
var sequence=new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.AllowableReferenceClimate,H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate,H5050ScenarioKind.AllowableSiteClimate};
var autoBenchmark=H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding;
var explicitOrdinary=(sixStudy with {Benchmark=autoBenchmark}).Calculate(ordinaryRequest);
Ref9BCheck(autoResult!.Scenarios.Select(x=>x.CoreScenario).SequenceEqual(sequence),"ordinary GH six distinct states in RK/SK order");
Ref9BCheck(autoResult.Scenarios.Zip(explicitOrdinary.States).All(x=>x.First.Metrics["HEB"].Values.SequenceEqual(x.Second.MonthlyHebKilowattHours) && x.First.Metrics["EEB"].Values.SequenceEqual(x.Second.ComparativeH5050!.FinalEnergyDemand.ToArray()) && x.First.Metrics["CO2eq"].Values.SequenceEqual(x.Second.ComparativeH5050!.CarbonDioxideEquivalentKilograms.ToArray())),"ordinary GH six-state monthly HEB/EEB/CO2 exact explicit control");
Ref9BCheck(autoResult.Scenarios.All(x=>new[]{"HWB","KB","HTEB"}.All(k=>x.Metrics.TryGetValue(k,out var v) && v.Values.Count==12 && v.Values.All(double.IsFinite))),"all six GH states expose separately computed thermal metrics");
Ref9BCheck(autoResult.Scenarios.All(x=>!x.Metrics.ContainsKey("fGEE") && !x.AutomaticCompliance && x.RequirementChecks.Count==0 && !x.IsComplete),"no invented statutory metrics");
var cachedPhysical=EnergyAssessmentWorker.Execute(ordinary,allowInstalledMigration:true);
Ref9BCheck(cachedPhysical.WasCacheHit && cachedPhysical.ReferenceCompatible is not null && cachedPhysical.HebStudy?.States.Count==6 && cachedPhysical.Result.Data!.Scenarios.Count==6,"ordinary native worker caches all six states and selected actual receipt");
Ref9BCheck(cachedPhysical.Result.Data!.Scenarios.Zip(autoResult.Scenarios).All(x=>x.First.Metrics["HEB"].Values.SequenceEqual(x.Second.Metrics["HEB"].Values)),"cache readback preserves all six monthly states exactly");
var legacyWorker=EnergyAssessmentWorker.Execute(ordinary);
Ref9BCheck(legacyWorker.ReferenceCompatible is null && !legacyWorker.WasCacheHit,"internal downstream worker route cannot reuse installed monthly cache");

var configurations=new (string Label,H5056HeatingDhwDefinition Definition)[]{("GasAuto",installed),("GasStored",ownedGas),("Pellet",pellet12),("PelletCondensing",pellet24),("PelletBuffer",b200),("District",district),("AirHP",PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir)),("WaterHP",PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater)),("BrineHP",PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine)),("BivalentHP",PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir) with {PhysicalHeatPumpServices=PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir).PhysicalHeatPumpServices! with {PartLoadPolicy=H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,SourceAuxiliary=new H5056PhysicalSourceAuxiliary("REF9B authored source",3,false,1,0.12),LogwoodBackup=new H5056PhysicalLogwoodBackup("ownedLogwood","ownedSystem",2008,8,-2,0.075,H5056BivalenceClassOwner.HeatPump,true)}})};
foreach(var (label,plant) in configurations)
foreach(var assessment in new[]{AssessmentType.NewBuilding,AssessmentType.MajorRenovation})
{
    var input=ordinaryRequest with {Project=ordinaryRequest.Project with {RegulatoryContext=ordinaryRequest.Project.RegulatoryContext with {AssessmentType=assessment}},HeatingDhwDefinitions=new[]{plant},ClimateBasis=ClimateBasis.Site};
    var benchmark=assessment==AssessmentType.NewBuilding?autoBenchmark:H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation;
    var controlStudy=sixStudy with {Benchmark=benchmark,RetainPrintedReferenceHeatingFraction=H5056ActualReferenceMethod.IsPhysicalHeatPump(plant)};
    var migrated=H5056InstalledPlantMigration.CalculateSixState(input)??throw new InvalidOperationException("REF9B missing route "+label);
    var control=controlStudy.Calculate(input);
    var tag=label+"/"+assessment;
    Ref9BCheck(migrated.Study.Benchmark==benchmark && migrated.SelectedActualRun.Request.ClimateBasis==ClimateBasis.Site && migrated.Study.States.Select(x=>x.ComparativeH5050!.Scenario).SequenceEqual(sequence),tag+" selected benchmark and six states");
    Ref9BCheck(migrated.Study.States.Zip(control.States).All(x=>x.First.MonthlyHebKilowattHours.SequenceEqual(x.Second.MonthlyHebKilowattHours) && x.First.ComparativeH5050!.FinalEnergyDemand.ToArray().SequenceEqual(x.Second.ComparativeH5050!.FinalEnergyDemand.ToArray()) && x.First.ComparativeH5050.PrimaryEnergyDemand.ToArray().SequenceEqual(x.Second.ComparativeH5050.PrimaryEnergyDemand.ToArray()) && x.First.ComparativeH5050.CarbonDioxideEquivalentKilograms.ToArray().SequenceEqual(x.Second.ComparativeH5050.CarbonDioxideEquivalentKilograms.ToArray())),tag+" exact six-state HEB/EEB/PEB/CO2 parity");
    Ref9BCheck(!migrated.Study.StatutoryAdmission && migrated.Study.States.All(x=>x.ComparativeH5050 is {IsComplete:false}) && migrated.Study.AllowableCombinedPowerKilowatts==control.AllowableCombinedPowerKilowatts && migrated.Study.AllowableDesignLtWattsPerKelvin==control.AllowableDesignLtWattsPerKelvin,tag+" fixed independent allowable rating; no statutory claim");
    var routed=new At2025EawCalculationOrchestrator().Calculate(input);
    var published=routed.H5050FinalEnergy;
    Ref9BCheck(routed.InstalledPhysicalSixStateExecution is not null && published is not null && published.Scenarios.Count==6 && !published.SourceSurfaceClosed && !published.H5050_2NumericallyAccepted && published.Requirements.Count==1 && routed.GetReferenceCompatibleResult()?.ClimateBasis==ClimateBasis.Site,tag+" REF11U automatic public orchestrator");
    Ref9BCheck(published!.Scenarios.All(x=>!x.IsComplete && control.States.Any(y=>y.ComparativeH5050!.Scenario==x.Scenario && x.HeatingEnergyDemand.ToArray().SequenceEqual(y.MonthlyHebKilowattHours) && x.FinalEnergyDemand.ToArray().SequenceEqual(y.ComparativeH5050.FinalEnergyDemand.ToArray()) && x.PrimaryEnergyDemand.ToArray().SequenceEqual(y.ComparativeH5050.PrimaryEnergyDemand.ToArray()) && x.CarbonDioxideEquivalentKilograms.ToArray().SequenceEqual(y.ComparativeH5050.CarbonDioxideEquivalentKilograms.ToArray()))),tag+" REF11U six independently computed states exact parity");
    var independent=published.Scenarios.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).ToArray();
    Ref9BCheck(independent.Length==2 && independent.All(x=>x.ReferenceRequirementBoundary?.IndependentPlant is {Status:"INDEPENDENT_LEDGER_SETTLED_NONSTATUTORY",ConditionalHeatingLedger:not null,Heb:not null} && !x.ReferenceRequirementBoundary.NormativeLimitAvailable),tag+" REF11W independent allowance receipt ownership");
    Ref9BCheck(independent.All(x=>Enumerable.Range(0,12).All(i=>Math.Abs(x.ReferenceRequirementBoundary!.IndependentPlant!.ConditionalHeatingLedger!.Flows.Sum(f=>f.EnergyKilowattHours[i])-x.HeatingEnergyDemand[i])<1e-6)),tag+" REF11W monthly independent heating ledger closure");
    var limit=published.Requirements.Single();
    var rk=independent.Single(x=>x.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
    Ref9BCheck(!limit.NormativeLimitAvailable && !limit.IsCompliant && !limit.FinalEnergyCompliant && !limit.PrimaryEnergyCompliant && limit.NormativeAllowableFinalEnergy is null && limit.AllowableFinalEnergyKilowattHoursPerSquareMetreYear==rk.FinalEnergyKilowattHoursPerSquareMetreYear && limit.AllowablePrimaryEnergyKilowattHoursPerSquareMetreYear==rk.PrimaryEnergyKilowattHoursPerSquareMetreYear && ReferenceEquals(limit.ReferenceRequirementBoundary,rk.ReferenceRequirementBoundary),tag+" REF11W common materializer RK provisional limit, no statutory admission");
    Console.WriteLine($"REF11W_PHYSICAL | {tag} | {independent.Length} | 24 | 1 | PASS");
    Console.WriteLine($"REF11U_AUTO_PHYSICAL | {tag} | 6 | PASS");
    foreach(var r in migrated.Study.States)Console.WriteLine($"REF9B_STATE,{label},{assessment},{r.ComparativeH5050!.Scenario},{r.AnnualHebKilowattHours:R},{r.ComparativeH5050.FinalEnergyDemand.AnnualSum:R},{r.ComparativeH5050.PrimaryEnergyDemand.AnnualSum:R},{r.ComparativeH5050.CarbonDioxideEquivalentKilograms.AnnualSum:R}");
}
Ref9BCheck(!H5056InstalledPlantMigration.TrySelectSixStateStudy(ordinaryRequest with {Project=ordinaryRequest.Project with {RegulatoryContext=ordinaryRequest.Project.RegulatoryContext with {AssessmentType=AssessmentType.ExistingBuilding}}},out _),"existing building retains actual-only route");
Ref9BCheck(!H5056InstalledPlantMigration.TrySelectSixStateStudy(ordinaryRequest with {Project=ordinaryRequest.Project with {RegulatoryContext=ordinaryRequest.Project.RegulatoryContext with {BuildingCategory=BuildingCategory.MultiFamilyHouse}}},out _),"unsupported MFH physical boundary not silently relabelled");
Ref9BCheck(!H5056InstalledPlantMigration.TrySelectSixStateStudy(ordinaryRequest with {ExternalSystemEnergy=new H5050ExternalSystemEnergy(H5057FinalEnergyIntegrated:true)},out _),"competing external energy remains excluded");
Console.WriteLine($"REF9B migration checks {ref9bCount}/{ref9bCount}");
if(args.Contains("--ref9d-only",StringComparer.Ordinal))
{
    var start=count;
    var zone=ordinary.CoreProject!.UseZones.Single();
    var equipment=new H5056InstalledPhysicalSelection(zone.Id,"REF9D typed port contract",
        H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.EfhGasCombination70_55),
        new H5056InstalledCatalogInputs("REF9D typed port source",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation));
    GH_TestDataAccess PhysicalPort(object input,object? competing=null){var da=new GH_TestDataAccess().WithInput(0,building).WithInput(6,input);if(competing is not null)da.WithInput(5,competing);manager.TestSolve(da);return da;}
    var attached=(EawZoneAssignmentPlan)PhysicalPort(equipment).Data[0]!;
    Check(attached.InstalledPhysicalSelection is not null && attached.HebStudy is null && attached.ValueFingerprint!=before.ValueFingerprint,"REF9D typed Zone Manager port transfers physical contract");
    Check(EawFingerprint.Of(attached.Systems)==EawFingerprint.Of(before.Systems),"REF9D existing physical system owner is not silently replaced");
    Reject(()=>PhysicalPort("not typed"),"REF9D untyped port refused");
    Reject(()=>PhysicalPort(equipment,study),"REF9D competing HEB study refused");
    var restored=(EawZoneAssignmentPlan)Manager().Data[0]!;
    Check(restored.InstalledPhysicalSelection is null && restored.ValueFingerprint==before.ValueFingerprint,"REF9D disconnect restores ordinary assignment");
    Console.WriteLine($"REF9D port checks {count-start}/{count-start}");
    return;
}
if(args.Contains("--ref9b-only",StringComparer.Ordinal))return;

var ref7lStart=count;
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine})
{
 var baseHp=PhysicalHp(kind);
 var declared=new H5056PhysicalSourceAuxiliary("REF7L synthetic nominal-point boundary",3,false,1,kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir?0.12:null);
 var hp=baseHp with {PhysicalHeatPumpServices=baseHp.PhysicalHeatPumpServices! with {PartLoadPolicy=H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,SourceAuxiliary=declared}};
 double expectedPower=kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir?0.12:kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater?0.54:0.45;
 Check(Math.Abs(declared.ResolvePower(kind)-expectedPower)<1e-12,"REF7L source power "+kind);
 Check((declared with {FractionOutsideCop=0}).ResolvePower(kind)==0,"REF7L COP-included power excluded "+kind);
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
 foreach(var state in new[]{EawReferenceCompatibleState.Actual,EawReferenceCompatibleState.ReferenceVentilation})
 {
  var req=new EawReferenceCompatibleSettings(state,basis,"REF7L declared physical source").ApplyTo(request with {HeatingDhwDefinitions=new[]{hp}});
  var run=new At2025EawCalculationOrchestrator().Calculate(req);
  var z=run.H5056HeatingDhw?.Zones.SingleOrDefault();
  if(run.Exception is not null || z is null)throw new InvalidOperationException($"REF7L {kind}/{basis}/{state}: "+string.Join(" | ",run.Diagnostics.Select(x=>x.Code+":"+x.Message)),run.Exception);
  var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7L missing receipt");var v=rec.ComparativeH5050!;
  var cells=z.ReferenceHeatPumpCrossClassCells!;
  Check(rec.State==state && !rec.StatutoryAdmission && !v.IsComplete && cells.All(c=>c.PhysicalDhwPartLoad==c.PartLoad),"REF7L shared Table44 row and state "+kind+"/"+basis+"/"+state);
  Check(Enumerable.Range(0,12).All(i=>Math.Abs(v.FinalEnergyDemand[i]-rec.MonthlyHebKilowattHours[i]-v.HouseholdOrOperationalElectricity[i])<1e-6),"REF7L monthly carrier balance");
  var d=z.AuxiliaryEnergy!;
  Check(d.Months.All(m=>Math.Abs(m.HeatPumpAuxiliaryKilowattHours-expectedPower*cells.Where(c=>c.Month==m.Month).Sum(c=>c.HeatingHours))<1e-8 && Math.Abs(m.PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours!.Value-expectedPower*cells.Where(c=>c.Month==m.Month).Sum(c=>c.DhwHours))<1e-8),"REF7L source runtime by service");
  Check(Enumerable.Range(0,12).All(i=>Math.Abs(z.Ledger.AuxiliaryEnergyHeating[i]+z.Ledger.AuxiliaryEnergyDhw[i]-d.TotalSection13Auxiliary[i])<1e-8),"REF7L auxiliary ledger no double posting");
  Console.WriteLine($"REF7L_STATE,{kind},{basis},{state},{rec.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{d.HeatPumpAuxiliary.AnnualSum:R},{d.Months.Sum(m=>m.PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours!.Value):R}");
  foreach(var m in d.Months)Console.WriteLine($"REF7L_AUX,{kind},{basis},{state},{m.Month},{m.HeatPumpActualRuntimeHours:R},{m.PhysicalHeatPumpDhwRuntimeHours:R},{m.HeatPumpSourcePumpPowerKilowatts:R},{m.HeatPumpAuxiliaryKilowattHours:R},{m.PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours:R}");
 }
}
Reject(()=>new H5056PhysicalSourceAuxiliary("test",3,false,1).ResolvePower(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir),"REF7L no air fan default");
Reject(()=>new H5056PhysicalSourceAuxiliary("test",3,false,1.1).ResolvePower(H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater),"REF7L invalid COP boundary");
Console.WriteLine($"REF7L additional checks PASS {count-ref7lStart}/{count-ref7lStart}");
var ref7mDesigns=new List<EawHebStudyResult>();
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine})
{
 var hp=PhysicalHp(kind);
 var studyHp=sixStudy with {RetainPrintedReferenceHeatingFraction=true};
 var x=studyHp.Calculate(request with {HeatingDhwDefinitions=new[]{hp}});
 ref7mDesigns.Add(x);
 Check(x.States.Count==6 && !x.StatutoryAdmission && x.States.All(r=>!r.StatutoryAdmission && r.ComparativeH5050 is {IsComplete:false}),"REF7M six comparative states "+kind);
 Check(x.States.Select(r=>r.ComparativeH5050!.Scenario).Distinct().Count()==6,"REF7M independent scenario identities "+kind);
 Check(x.States.All(r=>Enumerable.Range(0,12).All(i=>Math.Abs(r.ComparativeH5050!.FinalEnergyDemand[i]-r.MonthlyHebKilowattHours[i]-r.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"REF7M 72 monthly balances "+kind);
 foreach(var period in new[]{x.AllowableReferenceTimebase!,x.AllowableSiteTimebase!})
 {
   Check(period.Months.All(m=>m.IndependentBuildingHwbKilowattHours.HasValue && m.EquipmentHwbKilowattHours.HasValue && m.EquipmentBalanceBranch is not null && m.HeatingDays==(m.IndependentBuildingHwbKilowattHours>1e-12?m.CalendarDays:0) && m.PrintedHeatingFraction==m.AppliedHeatingFraction),"REF7M separated calendar and energy authority "+kind+"/"+period.ClimateBasis);
   foreach(var m in period.Months)Console.WriteLine($"REF7M_PERIOD,{kind},{period.ClimateBasis},{m.Month},{m.IndependentBuildingHwbKilowattHours:R},{m.EquipmentHwbKilowattHours:R},{m.EquipmentBalanceBranch},{m.HeatingDays:R},{m.PrintedHeatingFraction:R},{m.AppliedHeatingFraction:R}");
 }
 var sep=x.AllowableReferenceTimebase!.Months[8];
 Check(sep.IndependentBuildingHwbKilowattHours>0 && sep.EquipmentHwbKilowattHours==0 && sep.EquipmentBalanceBranch=="Eq76" && sep.HeatingDays==30 && sep.PrintedHeatingFraction>0,"REF7M September first divergence corrected without changing fH or Eq76 "+kind);
 foreach(var r in x.States){var v=r.ComparativeH5050!;Console.WriteLine($"REF7M_STATE,{kind},{v.Scenario},{r.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{x.AllowableDesignLtWattsPerKelvin:R},{x.AllowableCombinedPowerKilowatts:R}");}
}
var changedHp=PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,24,300);
var changedRef=(sixStudy with {RetainPrintedReferenceHeatingFraction=true}).Calculate(request with {HeatingDhwDefinitions=new[]{changedHp}});
foreach(var x in ref7mDesigns.Append(changedRef))
 Check(x.AllowableCombinedPowerKilowatts==ref7mDesigns[0].AllowableCombinedPowerKilowatts && x.AllowableDesignLtWattsPerKelvin==ref7mDesigns[0].AllowableDesignLtWattsPerKelvin &&
 x.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(ref7mDesigns[0].AllowableReference!.MonthlyHebKilowattHours) &&
 x.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(ref7mDesigns[0].AllowableSite!.MonthlyHebKilowattHours),"REF7M fixed reference independent of installed source, rating and cylinder");
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine}) {
 var hp=PhysicalHp(kind);
 var declared=new H5056PhysicalSourceAuxiliary("REF7L synthetic sensitivity",3,true,1,kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir?0.12:null);
 var expected=kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir?0.12:kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater?0.39:0.36;
 Check(Math.Abs(declared.ResolvePower(kind)-expected)<1e-12,"REF7L high efficiency source power "+kind);
 (double Heb,double H,double W,double Source) Evaluate(H5056PhysicalHeatPumpPartLoadPolicy pl,double fraction){
  var x=hp with {PhysicalHeatPumpServices=hp.PhysicalHeatPumpServices! with {PartLoadPolicy=pl,SourceAuxiliary=declared with {FractionOutsideCop=fraction}}};
  var req=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,ClimateBasis.Reference,"REF7L sensitivity").ApplyTo(request with {HeatingDhwDefinitions=new[]{x}});
  var run=new At2025EawCalculationOrchestrator().Calculate(req);var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7L sensitivity failed",run.Exception);
  var z=run.H5056HeatingDhw!.Zones.Single();var d=z.AuxiliaryEnergy!;
  return (rec.AnnualHebKilowattHours,z.Ledger.GenerationFinalEnergyElectricityHeating.AnnualSum,z.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum,d.HeatPumpAuxiliary.AnnualSum+d.Months.Sum(m=>m.PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours!.Value));
 }
 var full=Evaluate(H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,1);var zero=Evaluate(H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,0);var half=Evaluate(H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,0.5);var sep=Evaluate(H5056PhysicalHeatPumpPartLoadPolicy.ComparativeSeparateCylinder,1);
 Check(zero.Source==0 && Math.Abs(half.Source-full.Source/2)<1e-8 && Math.Abs(full.Heb-zero.Heb-full.Source)<1e-8 && Math.Abs(half.Heb-zero.Heb-half.Source)<1e-8,"REF7L integrated COP boundary exactly once "+kind);
 Check(Math.Abs(full.H-sep.H)<1e-8 && Math.Abs(full.Source-sep.Source)<1e-8 && Math.Abs(full.W-sep.W)>1e-6 && Math.Abs(full.Heb-sep.Heb-(full.W-sep.W))<1e-8,"REF7L isolate Table44 DHW row effect "+kind);
 Console.WriteLine($"REF7L_SENSITIVITY,{kind},{full.Heb:R},{zero.Heb:R},{half.Heb:R},{sep.Heb:R},{full.Source:R},{full.W:R},{sep.W:R}");
}

Console.WriteLine($"REF7L total additional checks PASS {count-ref7lStart}/{count-ref7lStart}");

var ref7mExtraStart=count;
// Compare the complete study with the REF7L explicit source auxiliary and shared Table44 policy.
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine})
{
 var baseHp=PhysicalHp(kind);
 var hp=baseHp with {PhysicalHeatPumpServices=baseHp.PhysicalHeatPumpServices! with {
    PartLoadPolicy=H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,
    SourceAuxiliary=new H5056PhysicalSourceAuxiliary("REF7M test declared nominal-point boundary",3,false,1,kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir?0.12:null)}};
 var studyHp=sixStudy with {RetainPrintedReferenceHeatingFraction=true};
 var target=request with {HeatingDhwDefinitions=new[]{hp}};
 var explicitStudy=studyHp.Calculate(target);
 Check(explicitStudy.States.Count==6 && explicitStudy.States.All(r=>!r.StatutoryAdmission && r.ComparativeH5050 is {IsComplete:false} &&
    Enumerable.Range(0,12).All(i=>Math.Abs(r.ComparativeH5050!.FinalEnergyDemand[i]-r.MonthlyHebKilowattHours[i]-r.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"REF7M full study with explicit REF7L source aux "+kind);
 Check(explicitStudy.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(ref7mDesigns[0].AllowableReference!.MonthlyHebKilowattHours) &&
   explicitStudy.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(ref7mDesigns[0].AllowableSite!.MonthlyHebKilowattHours),"REF7M installed auxiliary and part-load inputs do not leak into comparison reference "+kind);
 foreach(var r in explicitStudy.States){var v=r.ComparativeH5050!;Console.WriteLine($"REF7M_EXPLICIT_STATE,{kind},{v.Scenario},{r.AnnualHebKilowattHours:R},{v.FinalEnergyDemand.AnnualSum:R},{v.PrimaryEnergyDemand.AnnualSum:R},{v.CarbonDioxideEquivalentKilograms.AnnualSum:R},{explicitStudy.AllowableDesignLtWattsPerKelvin:R},{explicitStudy.AllowableCombinedPowerKilowatts:R}");}
}
var refRequest=(sixStudy with {RetainPrintedReferenceHeatingFraction=true}).Prepare(request with {HeatingDhwDefinitions=new[]{typedHp}}).Single(r=>r.ReferenceComparisonMethod is not null);
var referenceRun=new At2025EawCalculationOrchestrator().Calculate(refRequest);
var seedRun=new At2025EawCalculationOrchestrator().Calculate(refRequest with {ReferenceComparisonMethod=null,ActualReferenceMethod=null,HeatingDhwDefinitions=new[]{new H5056HeatingDhwDefinition(typedHp.ZoneId,H5056HeatingDhwPreset.EfhGroundwaterHeatPump,"REF7M rating verification building basis")}});
var refReceipt=referenceRun.ReferenceComparison??throw new InvalidOperationException("REF7M missing reference rating receipt",referenceRun.Exception);
var profileService=new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository());
var profileRef=seedRun.EffectiveProject.UseZones.Single().ResolveUsageProfile(profileService);
var areaRef=refReceipt.PreBalance.Zones.Single().ReferenceFloorAreaSquareMetres;
var ti=profileRef.HeatingSetpointCelsius;
var te=seedRun.Climate!.NormalOutdoorTemperatureCelsius;
var qtw=profileRef.DailyDhwHeatDemandWhPerSquareMetre;
var ltRef=refReceipt.DesignTransmissionWK!.Value;
var lvRef=refReceipt.DesignVentilationWK!.Value;
var heatRating=(ltRef+lvRef)*(ti-te)/1000d;
var waterRating=0.1*Math.Pow(areaRef/1000d*qtw/0.036,0.7);
Check(Math.Abs(refReceipt.HeatingPowerKw-heatRating)<1e-10 && Math.Abs(refReceipt.DhwPowerKw!.Value-waterRating)<1e-10 && Math.Abs(refReceipt.CombinedPowerKw-heatRating-waterRating)<1e-10,"REF7M separate arithmetic check of conditional Eq76/43/103 reference rating");
Console.WriteLine($"REF7M_RATING,{ltRef:R},{lvRef:R},{ti:R},{te:R},{areaRef:R},{qtw:R},{refReceipt.HeatingPowerKw:R},{refReceipt.DhwPowerKw:R},{refReceipt.CombinedPowerKw:R}");
Console.WriteLine($"REF7M extra checks PASS {count-ref7mExtraStart}/{count-ref7mExtraStart}");
var ref7nStart=count;
var inheritedStudy=sixStudy with {RetainPrintedReferenceHeatingFraction=true,HeatPumpRatingPolicy=H5050HeatPumpRatingPolicy.InheritDeclaredNominalThermalRating};
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine})
foreach(var power in new[]{12d,24d}) {
 var hp=PhysicalHp(kind,power);
 var req=request with {HeatingDhwDefinitions=new[]{hp}};
 var prepared=inheritedStudy.Prepare(req);
 Check(EawReferenceCompatibleSettings.FromRequest(prepared[2]).HeatPumpRatingPolicy==inheritedStudy.HeatPumpRatingPolicy,"REF7N policy request roundtrip");
 var inheritedResult=inheritedStudy.Calculate(req);
 Check(inheritedResult.States.Count==6 && !inheritedResult.StatutoryAdmission && inheritedResult.HeatPumpRatingPolicy==inheritedStudy.HeatPumpRatingPolicy,"REF7N six-state explicit inheritance");
 Check(inheritedResult.AllowableCombinedPowerKilowatts==power,"REF7N inherited installed rating");
 Check(inheritedResult.States.All(r=>Enumerable.Range(0,12).All(i=>Math.Abs(r.ComparativeH5050!.FinalEnergyDemand[i]-r.MonthlyHebKilowattHours[i]-r.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"REF7N monthly carrier balances");
 foreach(var r in inheritedResult.States)Console.WriteLine($"REF7N_STATE,{kind},{power:R},{r.ComparativeH5050!.Scenario},{r.AnnualHebKilowattHours:R},{inheritedResult.AllowableCombinedPowerKilowatts:R}");
}
Console.WriteLine($"REF7N additional checks PASS {count-ref7nStart}/{count-ref7nStart}; cumulative {count}/{count}");
var modStart=count;
foreach(var kind in new[]{H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater,H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine}) {
 var hp=PhysicalHp(kind);
 var service=hp.PhysicalHeatPumpServices! with {PartLoadPolicy=H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,SourceAuxiliary=new H5056PhysicalSourceAuxiliary("REF7N test boundary",3,false,1,kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir?0.12:null)};
 H5056HeatingDhwDefinition WithMode(H5056HeatPumpRuntimePolicy policy)=>hp with {PhysicalHeatPumpServices=service with {RuntimePolicy=policy}};
 var mod=WithMode(H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration);
 var noMod=WithMode(H5056HeatPumpRuntimePolicy.SourceExactNonModulating);
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site}) {
  var settings=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7N modulation comparison");
  var m=new At2025EawCalculationOrchestrator().Calculate(settings.ApplyTo(request with {HeatingDhwDefinitions=new[]{mod}}));
  var n=new At2025EawCalculationOrchestrator().Calculate(settings.ApplyTo(request with {HeatingDhwDefinitions=new[]{noMod}}));
  var mz=m.H5056HeatingDhw?.Zones.Single()??throw new InvalidOperationException("REF7N modulation failed",m.Exception);
  var nz=n.H5056HeatingDhw?.Zones.Single()??throw new InvalidOperationException("REF7N nonmodulation failed",n.Exception);
  var mc=mz.ReferenceHeatPumpCrossClassCells!;var nc=nz.ReferenceHeatPumpCrossClassCells!;
  Check(mc.Count==nc.Count && mc.Zip(nc).All(pair=>Math.Abs(pair.First.Heat-pair.Second.Heat)<1e-8 && Math.Abs(pair.First.Dhw-pair.Second.Dhw)<1e-8),"REF7N identical delivered heat per cell");
  Check(mc.Zip(nc).All(pair=>{var a=pair.First;var b=pair.Second;var degree=b.HeatingHours+b.DhwHours>0?Math.Clamp((b.HeatingHours+b.DhwHours)/b.CalendarHours,.5,1):1;return Math.Abs(a.PhysicalModulationDegree!.Value-degree)<1e-10 && Math.Abs(a.PhysicalModulationFactor!.Value-(1+.2*(1-degree)))<1e-10 && Math.Abs(a.HeatingHours*degree-b.HeatingHours)<1e-9 && Math.Abs(a.DhwHours*degree-b.DhwHours)<1e-9 && a.HeatingHours+a.DhwHours<=a.CalendarHours+1e-9;}),"REF7N modulation energy and shared runtime");
  Check(mc.All(c=>c.HeatingDrive>=0 && c.DhwDrive>=0) && mc.Any(c=>c.PhysicalModulationDegree<1),"REF7N nontrivial modulation");
  var p=service.SourceAuxiliary!.ResolvePower(kind);
  Check(mz.AuxiliaryEnergy!.Months.All(q=>Math.Abs(q.HeatPumpAuxiliaryKilowattHours-p*mc.Where(c=>c.Month==q.Month).Sum(c=>c.HeatingHours))<1e-8 && Math.Abs(q.PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours!.Value-p*mc.Where(c=>c.Month==q.Month).Sum(c=>c.DhwHours))<1e-8),"REF7N modulated source drive runtime");
  Console.WriteLine($"REF7N_MOD,{kind},{basis},{n.GetReferenceCompatibleResult()!.AnnualHebKilowattHours:R},{m.GetReferenceCompatibleResult()!.AnnualHebKilowattHours:R},{nc.Sum(c=>c.HeatingHours+c.DhwHours):R},{mc.Sum(c=>c.HeatingHours+c.DhwHours):R},{mc.Count}");
 }
 var modStudy=inheritedStudy.Calculate(request with {HeatingDhwDefinitions=new[]{mod}});
 Check(modStudy.States.Count==6 && !modStudy.StatutoryAdmission && modStudy.AllowableCombinedPowerKilowatts==12,"REF7N modulating six-state result");
 var controlStudy=inheritedStudy.Calculate(request with {HeatingDhwDefinitions=new[]{noMod}});
 Check(modStudy.AllowableReference!.MonthlyHebKilowattHours.SequenceEqual(controlStudy.AllowableReference!.MonthlyHebKilowattHours) && modStudy.AllowableSite!.MonthlyHebKilowattHours.SequenceEqual(controlStudy.AllowableSite!.MonthlyHebKilowattHours),"REF7N nonmodulating reference unaffected");
 foreach(var r in modStudy.States)Console.WriteLine($"REF7N_MOD_STATE,{kind},{r.ComparativeH5050!.Scenario},{r.AnnualHebKilowattHours:R}");
}
Reject(()=>typedHp.PhysicalHeatPumpServices!.ResolveSharedRuntime(10,10,12),"REF7N shared runtime overload rejected");
Console.WriteLine($"REF7N modulation checks PASS {count-modStart}/{count-modStart}; cumulative {count}/{count}");



var ref7oStart=count;
var baseBivalent=PhysicalHp(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir);
var sourceBivalent=baseBivalent.PhysicalHeatPumpServices! with {PartLoadPolicy=H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,
    SourceAuxiliary=new H5056PhysicalSourceAuxiliary("REF7O test external air drive",3,false,1,0.12)};
H5056HeatingDhwDefinition Bivalent(double cutoff,double power,H5056BivalenceClassOwner equality=H5056BivalenceClassOwner.HeatPump,double drive=0.075,bool reference=true)=>baseBivalent with {
    PhysicalHeatPumpServices=sourceBivalent with {LogwoodBackup=new H5056PhysicalLogwoodBackup("ownedLogwood","ownedSystem",2008,power,cutoff,drive,equality,reference)}};
foreach(var (cutoff,power,equality) in new[]{(-2d,8d,H5056BivalenceClassOwner.HeatPump),(2d,12d,H5056BivalenceClassOwner.AdditionalGenerator)})
{
 var physical=Bivalent(cutoff,power,equality);var secondary=physical.PhysicalHeatPumpServices!.LogwoodBackup!;
 Check(H5056ActualReferenceMethod.IsPhysicalHeatPump(physical),"REF7O independently owned backup contract");
 var req=request with {HeatingDhwDefinitions=new[]{physical}};
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
 {
  var run=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7O typed bivalent").ApplyTo(req));
  var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("REF7O actual failed: "+string.Join(";",run.Diagnostics.Select(x=>x.Message)),run.Exception);
  var bivalentResult=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7O comparative bivalentResult unavailable",run.Exception);
  var cells=z.ReferenceHeatPumpCrossClassCells!;var receipts=z.PhysicalBackupMonths!;var aux=z.AuxiliaryEnergy!;var l=z.Ledger;
  Check(cells.Count>0 && receipts.Count==12 && cells.All(c=>c.PhysicalSecondaryGeneratorId==secondary.GeneratorId && c.PhysicalSecondaryHeatKwh.HasValue),"REF7O explicit identity in each interval");
  Check(cells.All(c=>c.HeatingHours+c.DhwHours<=c.CalendarHours+1e-9 && (secondary.OwnsHeatingClass(c.DailyClass)?Math.Abs(c.Heat)<1e-9:Math.Abs(c.PhysicalSecondaryHeatKwh!.Value)<1e-9)),"REF7O alternative heating ownership; shared HP occupancy");
  Check(cells.All(c=>c.PhysicalSecondaryHeatKwh!.Value/secondary.NominalThermalKw<=c.CalendarHours+1e-9),"REF7O backup capacity in each cell");
  Check(cells.Sum(c=>c.Heat)>0 && cells.Sum(c=>c.Dhw)>0 && (cutoff==-2 && basis==ClimateBasis.Reference?cells.Sum(c=>c.PhysicalSecondaryHeatKwh!.Value)==0 && l.GenerationFinalEnergySolidBiogenicHeating.AnnualSum==0:cells.Sum(c=>c.PhysicalSecondaryHeatKwh!.Value)>0),"REF7O nontrivial dispatch or correctly idle backup at mild RK");
  Check(receipts.All(q=>q.RuntimeHours<=q.AvailableHours+1e-9 && q.DhwLoss==0 && q.WoodDhw==0),"REF7O backup heating-only losses and runtime");
  Check(Enumerable.Range(0,12).All(i=>{var c=cells.Where(x=>x.Month==i+1);var b=receipts[i];return Math.Abs(c.Sum(x=>x.Heat+x.PhysicalSecondaryHeatKwh!.Value)-z.RequiredHeatingGeneratorInletKilowattHours![i])<1e-7 && Math.Abs(c.Sum(x=>x.HeatingDrive)-l.GenerationFinalEnergyElectricityHeating[i])<1e-7 && Math.Abs(c.Sum(x=>x.DhwDrive)-l.GenerationFinalEnergyElectricityDhw[i])<1e-7 && Math.Abs(b.WoodHeating-l.GenerationFinalEnergySolidBiogenicHeating[i])<1e-7 && Math.Abs(b.HeatingLoss-l.HeatingGenerationLosses[i])<1e-7 && l.GenerationFinalEnergySolidBiogenicDhw[i]==0 && Math.Abs(aux.Months[i].HeatingBoilerAuxiliaryKilowattHours-b.RuntimeHours*secondary.ExternalDriveKw)<1e-7;}),"REF7O twelve monthly service and carrier balances");
  Check(!bivalentResult.StatutoryAdmission && bivalentResult.ComparativeH5050!.Ledger.Flows.All(f=>f.Carrier==H5050EnergyCarrier.Electricity || (f.Carrier==H5050EnergyCarrier.SolidBiogenic && f.Use==H5050EnergyUse.SpaceHeating)),"REF7O mixed carrier scope and nonstatutory bivalentResult");
  foreach(var b in receipts){var c=cells.Where(x=>x.Month==b.Month);Console.WriteLine($"REF7O_MONTH,{cutoff:R},{power:R},{basis},{b.Month},{c.Sum(x=>x.Heat):R},{c.Sum(x=>x.PhysicalSecondaryHeatKwh!.Value):R},{c.Sum(x=>x.Dhw):R},{b.AvailableHours:R},{b.RuntimeHours:R},{b.HeatingLoss:R},{b.WoodHeating:R},{c.Sum(x=>x.HeatingDrive):R},{c.Sum(x=>x.DhwDrive):R},{aux.Months[b.Month-1].HeatingBoilerAuxiliaryKilowattHours:R}");}
 }
 var bivalentStudyResult=inheritedStudy.Calculate(req);
 Check(bivalentStudyResult.States.Count==6 && !bivalentStudyResult.StatutoryAdmission && bivalentStudyResult.AllowableCombinedPowerKilowatts==12,"REF7O explicit monovalent reference bivalentStudyResult states");
 Check(bivalentStudyResult.States.All(r=>Enumerable.Range(0,12).All(i=>Math.Abs(r.ComparativeH5050!.FinalEnergyDemand[i]-r.MonthlyHebKilowattHours[i]-r.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"REF7O all bivalentStudyResult state carrier balances");
 Check(bivalentStudyResult.States.Where(r=>r.State==EawReferenceCompatibleState.Allowable).All(r=>r.ComparativeH5050!.Ledger.Flows.All(f=>f.Carrier==H5050EnergyCarrier.Electricity)),"REF7O declared monovalent reference has no borrowed backup");
 foreach(var state in bivalentStudyResult.States)Console.WriteLine($"REF7O_STATE,{cutoff:R},{power:R},{state.ComparativeH5050!.Scenario},{state.AnnualHebKilowattHours:R},{state.ComparativeH5050.FinalEnergyDemand.AnnualSum:R},{state.ComparativeH5050.PrimaryEnergyDemand.AnnualSum:R},{state.ComparativeH5050.CarbonDioxideEquivalentKilograms.AnnualSum:R}");
}
Reject(()=>method.Resolve(Bivalent(-2,8) with {PhysicalHeatPumpServices=sourceBivalent with {LogwoodBackup=new H5056PhysicalLogwoodBackup("ownedBoiler","ownedSystem",2008,8,-2,0,H5056BivalenceClassOwner.HeatPump,true)}}),"REF7O duplicate generator identity refused");
Reject(()=>method.Resolve(Bivalent(-2,8) with {PhysicalHeatPumpServices=sourceBivalent with {LogwoodBackup=new H5056PhysicalLogwoodBackup("ownedLogwood","otherSystem",2008,8,-2,0,H5056BivalenceClassOwner.HeatPump,true)}}),"REF7O foreign system refused");
Reject(()=>inheritedStudy.Prepare(request with {HeatingDhwDefinitions=new[]{Bivalent(-2,8,reference:false)}}),"REF7O missing explicit reference authority choice refused");
var undersized=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,ClimateBasis.Site,"REF7O insufficient backup").ApplyTo(request with {HeatingDhwDefinitions=new[]{Bivalent(2,0.01)}}));
Check(undersized.GetReferenceCompatibleResult() is null && (undersized.Exception is not null || undersized.Diagnostics.Any(x=>x.Code.Contains("H5056"))),"REF7O undersized backup refused");
Console.WriteLine($"REF7O checks PASS {count-ref7oStart}/{count-ref7oStart}; cumulative {count}/{count}");

var ref7pStart=count;
H5056HeatingDhwDefinition NewBivalent(H5056Section18FuelClass fuel,H5056Section18BoilerFamily family,int year,H5056PhysicalBivalentDispatch dispatch,double? buffer=null,double power=12,double cutoff=2)
{
 var b=new H5056PhysicalSecondaryBoiler("secondaryREF7P","ownedSystem",new(fuel,family,year,power),cutoff,0.075,H5056BivalenceClassOwner.HeatPump,true,dispatch,
    Modulating:family!=H5056Section18BoilerFamily.SolidHandFed,SharedBufferId:buffer.HasValue?"buffer":null,SharedBufferChargingKw:buffer.HasValue?12:null);
 var plant=baseBivalent with {PhysicalHeatPumpServices=sourceBivalent with {SecondaryBoiler=b}};
 return buffer is double v?WithBuffer(plant,v):plant;
}
var newCases=new[]{
 ("LogwoodParallel",NewBivalent(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,2008,H5056PhysicalBivalentDispatch.ParallelDegreeDays)),
 ("GasParallel",NewBivalent(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays)),
 ("PelletParallel",NewBivalent(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays)),
 ("PelletParallelBuffer200",NewBivalent(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays,200)),
 ("PelletParallelBuffer400",NewBivalent(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays,400)),
 ("GasAlternative",NewBivalent(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2022,H5056PhysicalBivalentDispatch.Alternative)),
 ("GasStandardParallel",NewBivalent(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays)),
 ("GasLowTemperatureParallel",NewBivalent(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.LowTemperature,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays)),
 ("PelletCondensingParallel",NewBivalent(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletCondensing,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays))
};
foreach(var (label,plant) in newCases)
{
 var secondary=plant.PhysicalHeatPumpServices!.SecondaryBoiler!;
 Check(H5056ActualReferenceMethod.IsPhysicalHeatPump(plant),"REF7P independently owned secondary "+label);
 var req=request with {HeatingDhwDefinitions=new[]{plant}};
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
 {
  var run=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7P physical secondary").ApplyTo(req));
  var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("REF7P failed "+label+": "+string.Join(";",run.Diagnostics.Select(x=>x.Message)),run.Exception);
  var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7P no result "+label,run.Exception);
  var cells=z.ReferenceHeatPumpCrossClassCells!;var receipts=z.PhysicalBackupMonths!;var aux=z.AuxiliaryEnergy!;var l=z.Ledger;
  var gas=secondary.Carrier==H5056EnergyCarrier.NaturalGas;
  Check(cells.Count>0 && receipts.Count==12 && cells.All(c=>c.PhysicalSecondaryGeneratorId==secondary.GeneratorId && c.PhysicalSecondaryHeatKwh.HasValue),"REF7P secondary identity");
  Check(cells.All(c=>c.HeatingHours+c.DhwHours<=c.CalendarHours+1e-9 && c.PhysicalSecondaryHeatKwh!.Value>=0 && c.PhysicalSecondaryHeatKwh.Value/secondary.NominalThermalKw<=c.CalendarHours+1e-9),"REF7P independent generator capacity and HP occupancy");
  Check(cells.All(c=>secondary.OwnsHeatingClass(c.DailyClass)||c.PhysicalSecondaryHeatKwh!.Value<1e-9),"REF7P no secondary above cutoff");
  Check(cells.Sum(c=>c.PhysicalSecondaryHeatKwh!.Value)>0 && cells.Sum(c=>c.Heat)>0 && cells.Sum(c=>c.Dhw)>0,"REF7P nontrivial dispatch");
  if(secondary.Dispatch==H5056PhysicalBivalentDispatch.ParallelDegreeDays)
  {
   Check(cells.Any(c=>c.PhysicalSecondaryHeatKwh>1e-9 && c.Heat>1e-9),"REF7P concurrent contributions within daily/hourly cell");
   var equivalentMonoRuntime=cells.Where(c=>c.Heat>0).Sum(c=>c.HeatingHours*(c.Heat+c.PhysicalSecondaryHeatKwh!.Value)/c.Heat);
   Check(equivalentMonoRuntime>cells.Sum(c=>c.HeatingHours),"REF7P comparative runtime differs from monovalent equivalent; no normative claim");
   Console.WriteLine($"REF7P_RUNTIME,{label},{basis},{cells.Sum(c=>c.HeatingHours):R},{equivalentMonoRuntime:R}");
   Check(Enumerable.Range(1,12).All(m=>{var mc=cells.Where(c=>c.Month==m).ToArray();var demand=mc.Sum(c=>c.Heat+c.PhysicalSecondaryHeatKwh!.Value);if(demand<=1e-9)return true;var hgt=mc.Sum(c=>Math.Max(0,20-c.DailyClass)*c.CalendarHours);var hgtBackup=mc.Sum(c=>Math.Max(0,secondary.BivalenceCelsius-c.DailyClass)*c.CalendarHours);return Math.Abs(mc.Sum(c=>c.PhysicalSecondaryHeatKwh!.Value)-demand*hgtBackup/hgt)<1e-7;}),"REF7P independent Eq156-159 degree-day allocation");
  }
  else Check(cells.All(c=>c.PhysicalSecondaryHeatKwh<1e-9||c.Heat<1e-9),"REF7P alternative dispatch exclusive");
  Check(receipts.All(q=>q.RuntimeHours<=q.AvailableHours+1e-9 && q.DhwLoss==0 && q.WoodDhw==0),"REF7P independent heating-only losses");
  Check(Enumerable.Range(0,12).All(i=>{var c=cells.Where(x=>x.Month==i+1);var b=receipts[i];return Math.Abs(c.Sum(x=>x.Heat+x.PhysicalSecondaryHeatKwh!.Value)-z.RequiredHeatingGeneratorInletKilowattHours![i])<1e-7 && Math.Abs(c.Sum(x=>x.HeatingDrive)-l.GenerationFinalEnergyElectricityHeating[i])<1e-7 && Math.Abs(c.Sum(x=>x.DhwDrive)-l.GenerationFinalEnergyElectricityDhw[i])<1e-7 && Math.Abs(b.WoodHeating-l.GenerationFinalEnergySolidBiogenicHeating[i])<1e-7 && Math.Abs(b.PhysicalGaseousHeating-l.GenerationFinalEnergyGaseousHeating[i])<1e-7 && Math.Abs(b.HeatingLoss-l.HeatingGenerationLosses[i])<1e-7 && l.GenerationFinalEnergySolidBiogenicDhw[i]==0 && l.GenerationFinalEnergyGaseousDhw[i]==0 && Math.Abs(aux.Months[i].HeatingBoilerAuxiliaryKilowattHours-b.RuntimeHours*secondary.ExternalDriveKw)<1e-7;}),"REF7P twelve monthly service and carrier balances");
  Check(!rec.StatutoryAdmission && rec.ComparativeH5050!.Ledger.Flows.All(f=>f.Carrier==H5050EnergyCarrier.Electricity || (f.Carrier==(gas?H5050EnergyCarrier.GaseousFossil:H5050EnergyCarrier.SolidBiogenic) && f.Use==H5050EnergyUse.SpaceHeating)),"REF7P correct heating-only carrier");
  Check(rec.ComparativeH5050!.Ledger.Flows.Where(f=>f.Carrier!=H5050EnergyCarrier.Electricity).All(f=>f.SourceId.Contains(secondary.GeneratorId)&&f.SourceId.Contains(secondary.Selector.BoilerFamily.ToString())&&f.SourceId.Contains("comparative")),"REF7P carrier provenance identifies actual secondary, not heat pump/preset");
  Check(rec.ComparativeH5050!.Ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater).All(f=>f.NativeGeneratorComponents.Count==1 && f.NativeGeneratorComponents[0].GeneratorId==(f.Carrier==H5050EnergyCarrier.Electricity?plant.NativeGeneratorIdentity!.GeneratorId:secondary.GeneratorId) && !f.NativeGeneratorComponents[0].H5056NormativeSourceClosed),"REF7P explicit non-additive primary and secondary lineage");
  Check(gas?l.GenerationFinalEnergyGaseousHeating.AnnualSum>0 && l.GenerationFinalEnergySolidBiogenicHeating.AnnualSum==0:l.GenerationFinalEnergySolidBiogenicHeating.AnnualSum>0 && l.GenerationFinalEnergyGaseousHeating.AnnualSum==0,"REF7P no borrowed fuel");
  if(secondary.SharedBufferId is not null)
  {
   Check(z.HeatingStorage?.VolumeLitres==plant.HeatingStorageAuthoring!.ExplicitVolumeLitres && z.HeatingStorage!.TotalMonthlyLosses.AnnualSum>0,"REF7P single physical buffer loss calculation");
   Check(Enumerable.Range(0,12).All(i=>Math.Abs(aux.HeatingStorageAuxiliary[i]-H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(80,z.RequiredHeatingGeneratorInletKilowattHours![i]/secondary.SharedBufferChargingKw!.Value))<1e-7),"REF7P one shared buffer pump Eq245/246");
   Check(receipts.All(q=>q.StorageBridgeMinutes==H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(z.HeatingStorage!.VolumeLitres,secondary.NominalThermalKw)),"REF7P actual buffer connected to secondary cycling");
  }
  foreach(var group in cells.GroupBy(c=>(c.Month,c.DailyClass)))Console.WriteLine($"REF7P_CLASS,{label},{basis},{group.Key.Month},{group.Key.DailyClass},{group.Sum(c=>c.CalendarHours):R},{group.Sum(c=>c.Heat):R},{group.Sum(c=>c.PhysicalSecondaryHeatKwh!.Value):R},{group.Sum(c=>c.HeatingHours):R}");
  foreach(var b in receipts){var c=cells.Where(x=>x.Month==b.Month);Console.WriteLine($"REF7P_MONTH,{label},{basis},{b.Month},{c.Sum(x=>x.Heat):R},{c.Sum(x=>x.PhysicalSecondaryHeatKwh!.Value):R},{c.Sum(x=>x.Dhw):R},{b.AvailableHours:R},{b.RuntimeHours:R},{b.HeatingLoss:R},{b.WoodHeating:R},{b.PhysicalGaseousHeating:R},{c.Sum(x=>x.HeatingDrive):R},{c.Sum(x=>x.DhwDrive):R},{aux.Months[b.Month-1].HeatingBoilerAuxiliaryKilowattHours:R},{z.HeatingStorage?.TotalMonthlyLosses[b.Month-1]??0:R},{aux.HeatingStorageAuxiliary[b.Month-1]:R}");}
 }
 var sixP=inheritedStudy.Calculate(req);
 Check(sixP.States.Count==6 && !sixP.StatutoryAdmission && sixP.AllowableCombinedPowerKilowatts==12,"REF7P six states and explicit monovalent reference");
 Check(sixP.States.All(r=>Enumerable.Range(0,12).All(i=>Math.Abs(r.ComparativeH5050!.FinalEnergyDemand[i]-r.MonthlyHebKilowattHours[i]-r.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"REF7P 72 monthly H5050 balances");
 Check(sixP.States.Where(r=>r.State==EawReferenceCompatibleState.Allowable).All(r=>r.ComparativeH5050!.Ledger.Flows.All(f=>f.Carrier==H5050EnergyCarrier.Electricity)),"REF7P allowable independent of secondary and buffer");
 foreach(var state in sixP.States)Console.WriteLine($"REF7P_STATE,{label},{state.ComparativeH5050!.Scenario},{state.AnnualHebKilowattHours:R},{state.ComparativeH5050.FinalEnergyDemand.AnnualSum:R},{state.ComparativeH5050.PrimaryEnergyDemand.AnnualSum:R},{state.ComparativeH5050.CarbonDioxideEquivalentKilograms.AnnualSum:R},{state.ComparativeH5050.Ledger.Flows.Where(f=>f.Carrier==H5050EnergyCarrier.Electricity).Sum(f=>f.EnergyKilowattHours.AnnualSum):R},{state.ComparativeH5050.Ledger.Flows.Where(f=>f.Carrier==H5050EnergyCarrier.GaseousFossil).Sum(f=>f.EnergyKilowattHours.AnnualSum):R},{state.ComparativeH5050.Ledger.Flows.Where(f=>f.Carrier==H5050EnergyCarrier.SolidBiogenic).Sum(f=>f.EnergyKilowattHours.AnnualSum):R}");
}
var bufferCase=newCases[3].Item2;var backupContract=bufferCase.PhysicalHeatPumpServices!.SecondaryBoiler!;
Reject(()=>method.Resolve(bufferCase with {PhysicalHeatPumpServices=bufferCase.PhysicalHeatPumpServices with {SecondaryBoiler=backupContract with {SharedBufferId="ownedCylinder"}}}),"REF7P incorrect shared buffer ID refused");
Reject(()=>method.Resolve(bufferCase with {PhysicalHeatPumpServices=bufferCase.PhysicalHeatPumpServices with {SecondaryBoiler=backupContract with {GeneratorId="buffer"}}}),"REF7P generator/storage alias refused");
Reject(()=>method.Resolve(bufferCase with {PhysicalHeatPumpServices=bufferCase.PhysicalHeatPumpServices with {LogwoodBackup=new H5056PhysicalLogwoodBackup("duplicate","ownedSystem",2008,8,2,0,H5056BivalenceClassOwner.HeatPump,true)}}),"REF7P competing secondary contracts refused");
Reject(()=>method.Resolve(bufferCase with {PhysicalHeatPumpServices=bufferCase.PhysicalHeatPumpServices with {SecondaryBoiler=backupContract with {Selector=new(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.PelletAutomatic,2022,12)}}}),"REF7P incompatible fuel and family refused");
Reject(()=>method.Resolve(bufferCase with {PhysicalHeatPumpServices=bufferCase.PhysicalHeatPumpServices with {SecondaryBoiler=backupContract with {ExactClassOwner=H5056BivalenceClassOwner.AdditionalGenerator}}}),"REF7P parallel boundary cannot be assigned to secondary");
var lowSecondary=NewBivalent(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays,power:0.01);
var refused=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,ClimateBasis.Site,"REF7P underpowered secondary").ApplyTo(request with {HeatingDhwDefinitions=new[]{lowSecondary}}));
Check(refused.GetReferenceCompatibleResult() is null && (refused.Exception is not null || refused.Diagnostics.Any(x=>x.Code.Contains("H5056"))),"REF7P undersized parallel secondary refused");
Console.WriteLine($"REF7P checks PASS {count-ref7pStart}/{count-ref7pStart}; cumulative {count}/{count}");

var ref7qStart=count;
foreach(var (label,oldPlant) in newCases.Where(x=>x.Item2.PhysicalHeatPumpServices!.SecondaryBoiler!.Dispatch==H5056PhysicalBivalentDispatch.ParallelDegreeDays))
{
 var oldServices=oldPlant.PhysicalHeatPumpServices!;
 var backup=oldServices.SecondaryBoiler! with {ParallelRuntimePolicy=H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration};
 var plant=oldPlant with {PhysicalHeatPumpServices=oldServices with {SecondaryBoiler=backup}};
 var req=request with {HeatingDhwDefinitions=new[]{plant}};
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
 {
  var run=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7Q preserved runtime").ApplyTo(req));
  var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("REF7Q failed "+label+": "+string.Join(";",run.Diagnostics.Select(x=>x.Message)),run.Exception);
  var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7Q result missing",run.Exception);
  var cells=z.ReferenceHeatPumpCrossClassCells!;var aux=z.AuxiliaryEnergy!;
  var mono=oldPlant with {PhysicalHeatPumpServices=oldServices with {SecondaryBoiler=null}};
  var monoRun=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7Q independently executed monovalent fixture").ApplyTo(request with {HeatingDhwDefinitions=new[]{mono}}));
  var monoZone=monoRun.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("REF7Q monovalent run failed",monoRun.Exception);
  var monoCells=monoZone.ReferenceHeatPumpCrossClassCells!.ToDictionary(c=>(c.Month,c.DailyClass,c.HourlyClass));
  Check(monoCells.Count==cells.Count && cells.All(c=>monoCells.TryGetValue((c.Month,c.DailyClass,c.HourlyClass),out var mc) && Math.Abs(c.HeatingHours-mc.HeatingHours)<1e-8 && Math.Abs(c.DhwHours-mc.DhwHours)<1e-8 && Math.Abs(c.Heat+c.PhysicalSecondaryHeatKwh!.Value-mc.Heat)<1e-8 && Math.Abs(c.Dhw-mc.Dhw)<1e-8),"REF7Q independent executed monovalent timebase and thermal parity");
  Console.WriteLine($"REF7Q_MONO,{label},{basis},{monoCells.Values.Sum(c=>c.HeatingHours):R},{cells.Sum(c=>c.HeatingHours):R},{monoCells.Values.Sum(c=>c.DhwHours):R},{cells.Sum(c=>c.DhwHours):R}");
  Check(cells.Count>0 && cells.All(c=>c.PhysicalParallelHeatingLoadFraction.HasValue && c.PhysicalParallelActualOccupancy.HasValue),"REF7Q explicit runtime and load fields");
  Check(cells.All(c=>c.HeatingHours+c.DhwHours<=c.CalendarHours+1e-9 && c.PhysicalParallelHeatingLoadFraction is >=0 and <=1.00000000001),"REF7Q physical occupancy and load bound");
  Check(cells.All(c=>Math.Abs(c.Occupancy-(c.HeatingHours*c.PhysicalParallelHeatingLoadFraction!.Value+c.DhwHours)/c.CalendarHours)<1e-10 && Math.Abs(c.PhysicalParallelActualOccupancy!.Value-(c.HeatingHours+c.DhwHours)/c.CalendarHours)<1e-10),"REF7Q actual occupancy distinct from effective utilization");
  Check(cells.Any(c=>c.PhysicalSecondaryHeatKwh>1e-9 && c.PhysicalParallelActualOccupancy>c.Occupancy),"REF7Q cold class reduced load with duration retained");
  Check(cells.All(c=>{if(c.HeatingHours==0)return Math.Abs(c.Heat+(c.PhysicalSecondaryHeatKwh??0))<1e-8; var cap=H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(oldServices.Family,12,c.CrossClassHeatingSinkCelsius!.Value,c.PhysicalHeatingSourceCelsius!.Value);return Math.Abs(c.HeatingHours-(c.Heat+c.PhysicalSecondaryHeatKwh!.Value)/cap)<1e-8;}),"REF7Q full monovalent heat / capacity per interval");
  Check(Enumerable.Range(0,12).All(i=>{var mc=cells.Where(c=>c.Month==i+1);return Math.Abs(mc.Sum(c=>c.Heat+c.PhysicalSecondaryHeatKwh!.Value)-z.RequiredHeatingGeneratorInletKilowattHours![i])<1e-7 && Math.Abs(mc.Sum(c=>c.Dhw)-(z.Ledger.GenerationFinalEnergyElectricityDhw[i]+z.Ledger.HeatPumpEnvironmentalYieldDhw[i]))<1e-7;}),"REF7Q heat and DHW demand conserved");
  Check(aux.Months.All(m=>Math.Abs(m.HeatPumpAuxiliaryKilowattHours-.12*cells.Where(c=>c.Month==m.Month).Sum(c=>c.HeatingHours))<1e-8 && Math.Abs(m.PhysicalHeatPumpDhwSourceAuxiliaryKilowattHours!.Value-.12*cells.Where(c=>c.Month==m.Month).Sum(c=>c.DhwHours))<1e-8),"REF7Q source drive uses physical runtime");
  Check(!rec.StatutoryAdmission,"REF7Q comparison only");
  foreach(var c in cells.Where(c=>c.HeatingHours>0))Console.WriteLine($"REF7Q_CELL,{label},{basis},{c.Month},{c.DailyClass},{c.HourlyClass},{c.CalendarHours:R},{c.HeatingHours:R},{c.DhwHours:R},{c.Heat:R},{c.PhysicalSecondaryHeatKwh:R},{c.PhysicalParallelHeatingLoadFraction:R},{c.Occupancy:R},{c.PhysicalParallelActualOccupancy:R},{H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(oldServices.Family,12,c.CrossClassHeatingSinkCelsius!.Value,c.PhysicalHeatingSourceCelsius!.Value):R}");
  Console.WriteLine($"REF7Q_RUNTIME,{label},{basis},{cells.Sum(c=>c.HeatingHours):R},{cells.Sum(c=>c.DhwHours):R},{rec.AnnualHebKilowattHours:R},{aux.HeatPumpAuxiliary.AnnualSum:R}");
 }
 var sixQ=inheritedStudy.Calculate(req);
 Check(sixQ.States.Count==6 && !sixQ.StatutoryAdmission,"REF7Q six comparative states");
 Check(sixQ.States.All(r=>Enumerable.Range(0,12).All(i=>Math.Abs(r.ComparativeH5050!.FinalEnergyDemand[i]-r.MonthlyHebKilowattHours[i]-r.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-6)),"REF7Q twelve monthly balances per state");
 foreach(var state in sixQ.States)Console.WriteLine($"REF7Q_STATE,{label},{state.ComparativeH5050!.Scenario},{state.AnnualHebKilowattHours:R},{state.ComparativeH5050.FinalEnergyDemand.AnnualSum:R},{state.ComparativeH5050.PrimaryEnergyDemand.AnnualSum:R},{state.ComparativeH5050.CarbonDioxideEquivalentKilograms.AnnualSum:R}");
}
Reject(()=> (backupContract with {Dispatch=H5056PhysicalBivalentDispatch.Alternative,ParallelRuntimePolicy=H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration}).Validate(),"REF7Q alternative cannot select parallel runtime");
Reject(()=> (bufferCase.PhysicalHeatPumpServices! with {SecondaryBoiler=backupContract with {ParallelRuntimePolicy=H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration},RuntimePolicy=H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration}).Validate(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater),"REF7Q unsupported modulating parallel runtime refused");
Console.WriteLine($"REF7Q checks PASS {count-ref7qStart}/{count-ref7qStart}; cumulative {count}/{count}");

var solarStart=count;
var solarPlant0=newCases[3].Item2; // HP + pellet secondary + shared heating buffer + separate DHW cylinder
var solarPlant=solarPlant0 with {PhysicalHeatPumpServices=solarPlant0.PhysicalHeatPumpServices! with {SecondaryBoiler=solarPlant0.PhysicalHeatPumpServices!.SecondaryBoiler! with {ParallelRuntimePolicy=H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration}}};
// Synthetic settled thermal receipts for handoff qualification only, not a weather/collector simulation.
H5056En15316Part43NativePosting.Posting SolarFixture(ClimateBasis basis,string store="SOLAR-SEPARATE-01",bool excess=false,bool recover=false)
{
 var rows=Enumerable.Range(0,12).SelectMany(i=>new[]{1,2}.Select(device=>{
  double h=device==1 && i is 0 or 1 ? (basis==ClimateBasis.Reference?5:7) : 0;
  double w=excess?10000:device==1?(basis==ClimateBasis.Reference?10:12):4;
  double loss=2,aux=.3;
  var source=new H5056En15316Part43UnifiedRenewables.RenewableMonth("SOLAR-DEVICE-"+device,i,H5056En15316Part43UnifiedRenewables.RenewableMethod.En15316Part43Method3,H5056En15316Part43UnifiedRenewables.EnergyBoundary.CollectorToStorageInlet,h+w+loss,aux,0,false,"SYNTHETIC_REF7Q_HANDOFF:"+basis,"SETTLED_SEPARATE_STORE","HEATING_AND_DHW_UNALLOCATED");
  return new H5056En15316Part43NativePosting.Settlement(source,solarPlant.ZoneId.Value,device==1?store:"SOLAR-SEPARATE-02","SYNTHETIC_REF7Q_STORE",h,w,loss,3,3,0,recover?.1:0,"DHW","SYNTHETIC_REF7Q_SERVICE");
 })).ToArray();
 return H5056En15316Part43NativePosting.Prepare(solarPlant.ZoneId.Value,rows);
}
var solarRk=SolarFixture(ClimateBasis.Reference);var solarSk=SolarFixture(ClimateBasis.Site);
var solarMap=new Dictionary<ClimateBasis,IReadOnlyDictionary<IVANCALC.Eaw.Core.Primitives.ZoneId,H5056En15316Part43NativePosting.Posting>>{
 [ClimateBasis.Reference]=new Dictionary<IVANCALC.Eaw.Core.Primitives.ZoneId,H5056En15316Part43NativePosting.Posting>{{solarPlant.ZoneId,solarRk}},
 [ClimateBasis.Site]=new Dictionary<IVANCALC.Eaw.Core.Primitives.ZoneId,H5056En15316Part43NativePosting.Posting>{{solarPlant.ZoneId,solarSk}}};
var solarBase=request with {HeatingDhwDefinitions=new[]{solarPlant}};
var solarReq=solarBase with {NativeSolarThermalPostingsByClimate=solarMap};
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
foreach(var state in new[]{EawReferenceCompatibleState.Actual,EawReferenceCompatibleState.ReferenceVentilation})
{
 var settings=new EawReferenceCompatibleSettings(state,basis,"REF7Q distinct settled solar store test");
 var baseline=new At2025EawCalculationOrchestrator().Calculate(settings.ApplyTo(solarBase));
 var run=new At2025EawCalculationOrchestrator().Calculate(settings.ApplyTo(solarReq));
 var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("REF7Q solar failed: "+string.Join(";",run.Diagnostics.Select(x=>x.Message)),run.Exception);
 var b=baseline.H5056HeatingDhw!.Zones.Single();var post=basis==ClimateBasis.Reference?solarRk:solarSk;
 var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7Q solar comparison result missing",run.Exception);
 Check(!rec.StatutoryAdmission && !rec.ComparativeH5050!.IsComplete,"REF7Q settled solar no statutory admission");
 Check(z.Ledger.SolarThermalYieldHeating.ToArray().SequenceEqual(post.HeatingKWh) && z.Ledger.SolarThermalYieldDhw.ToArray().SequenceEqual(post.DhwKWh),"REF7Q solar delivered once to declared services");
 Check(z.Ledger.HeatingStorageLosses.ToArray().SequenceEqual(b.Ledger.HeatingStorageLosses.ToArray()) && z.Ledger.DhwStorageLosses.ToArray().SequenceEqual(b.Ledger.DhwStorageLosses.ToArray()),"REF7Q retain independent backup/HP storage losses");
 Check(Enumerable.Range(0,12).All(i=>Math.Abs(z.RequiredHeatingGeneratorInletKilowattHours![i]+post.HeatingKWh[i]-b.RequiredHeatingGeneratorInletKilowattHours![i])<1e-7 && Math.Abs(z.FinalBalance!.ServiceBalanceMonths![i].RequiredDhw+post.DhwKWh[i]-b.FinalBalance!.ServiceBalanceMonths![i].RequiredDhw)<1e-7),"REF7Q delivered heat reduces residual heating and DHW exactly once");
 Check(Enumerable.Range(0,12).All(i=>Math.Abs(z.Ledger.AuxiliaryEnergyHeating[i]+z.Ledger.AuxiliaryEnergyDhw[i]-z.AuxiliaryEnergy!.TotalSection13Auxiliary[i]-post.HeatingAuxiliaryKWh[i]-post.DhwAuxiliaryKWh[i])<1e-7),"REF7Q solar loop auxiliary counted once outside national diagnostic subtotal");
 Check(Enumerable.Range(0,12).All(i=>Math.Abs(rec.ComparativeH5050!.FinalEnergyDemand[i]-rec.MonthlyHebKilowattHours[i]-rec.ComparativeH5050.HouseholdOrOperationalElectricity[i])<1e-7),"REF7Q solar multicarrier H5050 monthly balance");
 for(int i=0;i<12;i++) Console.WriteLine($"REF7Q_SOLAR_MONTH,{basis},{state},{i+1},{post.HeatingKWh[i]:R},{post.DhwKWh[i]:R},{post.DhwAuxiliaryKWh[i]:R},{b.RequiredHeatingGeneratorInletKilowattHours![i]:R},{z.RequiredHeatingGeneratorInletKilowattHours![i]:R},{b.FinalBalance!.ServiceBalanceMonths![i].RequiredDhw:R},{z.FinalBalance!.ServiceBalanceMonths![i].RequiredDhw:R},{rec.MonthlyHebKilowattHours[i]:R}");
 Console.WriteLine($"REF7Q_SOLAR_STATE,{basis},{state},{baseline.GetReferenceCompatibleResult()!.AnnualHebKilowattHours:R},{rec.AnnualHebKilowattHours:R},{rec.ComparativeH5050!.FinalEnergyDemand.AnnualSum:R},{rec.ComparativeH5050.PrimaryEnergyDemand.AnnualSum:R},{rec.ComparativeH5050.CarbonDioxideEquivalentKilograms.AnnualSum:R}");
}
Reject(()=>H5056PhysicalSolarIntegration.ValidateSeparateStorage(solarPlant,SolarFixture(ClimateBasis.Reference,"buffer")),"REF7Q refuse independent solar settlement of existing shared buffer");
Reject(()=>H5056PhysicalSolarIntegration.ValidateSeparateStorage(solarPlant,SolarFixture(ClimateBasis.Reference,"ownedCylinder")),"REF7Q refuse duplicate DHW storage ownership");
Reject(()=>H5056PhysicalSolarIntegration.ValidateSeparateStorage(solarPlant,SolarFixture(ClimateBasis.Reference,recover:true)),"REF7Q coupled solar recovery not silently assumed");
Reject(()=>H5056PhysicalSolarIntegration.ValidateSeparateStorage(solarPlant,H5056En15316Part43NativePosting.Prepare(solarPlant.ZoneId.Value,solarRk.Settlements.Select((r,i)=>i==0?r with {StorageOwnerId="SWITCHED-STORE"}:r))),"REF7Q stable annual solar store identity required");
Reject(()=>H5056PhysicalSolarIntegration.ValidateSeparateStorage(solarPlant,solarRk with {DhwKWh=Enumerable.Repeat(0d,12).ToArray()}),"REF7Q tampered solar delivered vectors refused");
Reject(()=>inheritedStudy.Prepare(solarReq),"REF7Q solar allowable selection remains fail-closed");
var copiedSolar=solarMap.ToDictionary(x=>x.Key,x=>x.Value);copiedSolar[ClimateBasis.Site]=copiedSolar[ClimateBasis.Reference];
Reject(()=>new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,ClimateBasis.Site,"REF7Q copied climate").ApplyTo(solarReq with {NativeSolarThermalPostingsByClimate=copiedSolar}),"REF7Q reused climate receipt refused");
var overSolar=solarMap.ToDictionary(x=>x.Key,x=>x.Value);overSolar[ClimateBasis.Reference]=new Dictionary<IVANCALC.Eaw.Core.Primitives.ZoneId,H5056En15316Part43NativePosting.Posting>{{solarPlant.ZoneId,SolarFixture(ClimateBasis.Reference,excess:true)}};
var overRun=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,ClimateBasis.Reference,"REF7Q solar overdelivery").ApplyTo(solarReq with {NativeSolarThermalPostingsByClimate=overSolar}));
Check(overRun.GetReferenceCompatibleResult() is null,"REF7Q excessive settled solar delivery refused");
Console.WriteLine($"REF7Q solar checks PASS {count-solarStart}/{count-solarStart}; cumulative {count}/{count}");

var ref7rStart=count;
// Horizontal solar preheat: explicit fixture product coefficients; actual monthly B8110-5 RK/SK weather.
// This is not a certified product or a source-approved F-chart parameter set.
var sc=IVANCALC.Epb.Core.TechnicalSystems.En15316Part43FrozenContractValidator.Freeze(new(
 "REF7R-COL",IVANCALC.Epb.Core.TechnicalSystems.En15316Part43SourceKind.SolarThermal,
 IVANCALC.Epb.Core.TechnicalSystems.En15316Part43Method.SolarThermalMonthly,"REF7R-HORIZONTAL-TEST",1.0,
 "PRODUCT:REF7R_EXPLICIT_TEST_COEFFICIENTS","MONTHLY:B8110-5",solarPlant.ZoneId.Value,"DHW","REF7R-SOLAR-PREHEAT",
 Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:REF7R_TEST"));
var product=new IVANCALC.Epb.Core.TechnicalSystems.En15316Part43Numerical.SolarMethod2MonthlyInputs(sc,
 1,0,1.0,100,100,0,1,20,65,16,55,5,4.53,.92,.94,.78,270,.95,1,-.13,-.04,.02,.002,-.0001,720,20,100,0,0);
var executions=new Dictionary<ClimateBasis,H5056PhysicalSolarIntegration.MonthlyDhwExecution>();
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
{
 var baseline=new At2025EawCalculationOrchestrator().Calculate(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7R baseline").ApplyTo(solarBase));
 var demand=baseline.H5056HeatingDhw!.Zones.Single().FinalBalance!.ServiceBalanceMonths!.Select(x=>x.RequiredDhw).ToArray();
 var cl=baseline.Climate!;
 var exec=H5056PhysicalSolarIntegration.ExecuteSeparateMonthlyDhw(solarPlant,cl,2025,product,demand,Enumerable.Repeat(10d,12).ToArray(),45,Enumerable.Repeat(100d,12).ToArray(),"FIXTURE:explicit horizontal collector");
 executions.Add(basis,exec);
 Check(exec.Climate==basis && exec.Result.Months.Count==12 && exec.Posting.Settlements.Count==12,"REF7R physical monthly collector execution");
 Check(exec.Result.AnnualSolarContributionKWh>0 && exec.Posting.HeatingKWh.Sum()==0,"REF7R DHW service ownership");
 Check(Enumerable.Range(0,12).All(m=>Math.Abs(exec.Inputs[m].CollectorIrradianceWPerM2*exec.Inputs[m].MonthHours/1000-cl.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[m])<1e-8 && exec.Inputs[m].OutsideAirTemperatureC==cl.MonthlyOutdoorTemperatureCelsius[m]),"REF7R exact climate monthly handoff");
 Check(Enumerable.Range(0,12).All(m=>Math.Abs(exec.Result.Months[m].SolarUsefulHeatKWh+exec.Result.Months[m].BackupHeatKWh-demand[m])<1e-8),"REF7R solar/backup thermal balance");
 Check(Math.Abs(exec.Posting.DhwAuxiliaryKWh.Sum()-24)<1e-8,"REF7R authored pump schedule once");
 for(int m=0;m<12;m++){var x=exec.Result.Months[m];Console.WriteLine($"REF7R_M2_MONTH,{basis},{m+1},{exec.Inputs[m].MonthHours:R},{cl.MonthlyOutdoorTemperatureCelsius[m]:R},{cl.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[m]:R},{demand[m]:R},{x.X:R},{x.Y:R},{x.TemporarySolarKWh:R},{x.SolarStorageLossKWh:R},{x.SolarUsefulHeatKWh:R},{x.BackupHeatKWh:R},{x.PumpAuxiliaryKWh:R}");}
 Reject(()=>H5056PhysicalSolarIntegration.ExecuteSeparateMonthlyDhw(solarPlant,cl,2025,product with {BackupStorageLossKWh=1},demand,Enumerable.Repeat(10d,12).ToArray(),45,Enumerable.Repeat(100d,12).ToArray(),"FIXTURE:horizontal"),"REF7R reject duplicate backup losses");
 Reject(()=>H5056PhysicalSolarIntegration.ExecuteSeparateMonthlyDhw(solarPlant,cl,2025,product,demand,Enumerable.Repeat(10d,12).ToArray(),45,Enumerable.Repeat(800d,12).ToArray(),"FIXTURE:horizontal"),"REF7R reject pump exceeding calendar");
}
var realSolarMap=executions.ToDictionary(x=>x.Key,x=>(IReadOnlyDictionary<IVANCALC.Eaw.Core.Primitives.ZoneId,H5056En15316Part43NativePosting.Posting>)new Dictionary<IVANCALC.Eaw.Core.Primitives.ZoneId,H5056En15316Part43NativePosting.Posting>{{solarPlant.ZoneId,x.Value.Posting}});
var realSolarReq=solarBase with {NativeSolarThermalPostingsByClimate=realSolarMap};
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
foreach(var state in new[]{EawReferenceCompatibleState.Actual,EawReferenceCompatibleState.ReferenceVentilation})
{
 var settings=new EawReferenceCompatibleSettings(state,basis,"REF7R computed monthly collector");
 var baseline=new At2025EawCalculationOrchestrator().Calculate(settings.ApplyTo(solarBase));
 var run=new At2025EawCalculationOrchestrator().Calculate(settings.ApplyTo(realSolarReq));
 var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("REF7R solar failed "+string.Join(";",run.Diagnostics.Select(x=>x.Message)),run.Exception);
 var b=baseline.H5056HeatingDhw!.Zones.Single();var post=executions[basis].Posting;
 var rec=run.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF7R missing comparison",run.Exception);
 Check(!rec.StatutoryAdmission && !rec.ComparativeH5050!.IsComplete,"REF7R no statutory admission");
 Check(z.Ledger.SolarThermalYieldDhw.ToArray().SequenceEqual(post.DhwKWh),"REF7R computed solar credited exactly once");
 Check(z.Ledger.DhwStorageLosses.ToArray().SequenceEqual(b.Ledger.DhwStorageLosses.ToArray()),"REF7R distinct backup cylinder loss retained");
 Check(Enumerable.Range(0,12).All(m=>Math.Abs(z.FinalBalance!.ServiceBalanceMonths![m].RequiredDhw+post.DhwKWh[m]-b.FinalBalance!.ServiceBalanceMonths![m].RequiredDhw)<1e-7),"REF7R residual DHW closure");
 Check(Enumerable.Range(0,12).All(m=>Math.Abs(rec.ComparativeH5050!.FinalEnergyDemand[m]-rec.MonthlyHebKilowattHours[m]-rec.ComparativeH5050.HouseholdOrOperationalElectricity[m])<1e-7),"REF7R H5050 monthly closure");
 Check(Enumerable.Range(0,12).All(m=>Math.Abs(z.Ledger.AuxiliaryEnergyHeating[m]+z.Ledger.AuxiliaryEnergyDhw[m]-z.AuxiliaryEnergy!.TotalSection13Auxiliary[m]-post.DhwAuxiliaryKWh[m])<1e-7),"REF7R solar auxiliary once");
 Console.WriteLine($"REF7R_M2_STATE,{basis},{state},{baseline.GetReferenceCompatibleResult()!.AnnualHebKilowattHours:R},{rec.AnnualHebKilowattHours:R},{rec.ComparativeH5050!.FinalEnergyDemand.AnnualSum:R},{rec.ComparativeH5050.PrimaryEnergyDemand.AnnualSum:R},{rec.ComparativeH5050.CarbonDioxideEquivalentKilograms.AnnualSum:R}");
}
Reject(()=>inheritedStudy.Prepare(realSolarReq),"REF7R reference solar remains blocked without authority");
Console.WriteLine($"REF7R solar checks PASS {count-ref7rStart}/{count-ref7rStart}; cumulative {count}/{count}");

// REF7V: derive the tank outlet boundary from a freshly executed installed building.
var ref7vStart=count;
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
{
 var reqV=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7V executed boundary").ApplyTo(solarBase);
 var ids=solarPlant.StorageTopology.Select(x=>x.PhysicalStorageId).ToArray();
 var v=UnifiedStorageLedgerRuntime.MaterializeBuildingServiceBoundary(reqV,2025,"REF7V-COMMON",ids);
 var baseline=new At2025EawCalculationOrchestrator().Calculate(reqV).H5056HeatingDhw!.Zones.Single();
 var trace=baseline.FinalBalance!.ServiceBalanceMonths!;
 Check(v.Boundary.ZoneId==solarPlant.ZoneId.Value&&v.Boundary.ClimateBasis==(basis==ClimateBasis.Reference?"REFERENCE":"SITE")&&v.Boundary.PhysicalStorageId=="REF7V-COMMON","REF7V climate and zone ownership");
 Check(v.ReplacedStorageIds.ToHashSet().SetEquals(ids),"REF7V exact replaced tank set");
 for(int i=0;i<12;i++){
  var m=v.Boundary.Months[i];
  Check(Math.Abs(v.OriginalHeatingDutyKwh[i]-trace[i].RequiredHeating)<1e-7&&Math.Abs(v.OriginalDhwDutyKwh[i]-trace[i].RequiredDhw)<1e-7,"REF7V executed pre-generation equation replay");
  Check(Math.Abs(v.RemovedHeatingStorageLossKwh[i]-baseline.Ledger.HeatingStorageLosses[i])<1e-8&&Math.Abs(v.RemovedDhwStorageLossKwh[i]-baseline.Ledger.DhwStorageLosses[i])<1e-8,"REF7V storage terms replaced exactly once");
  Check(Math.Abs(m.OtherRecoverableHeatingKwh+m.OtherRecoverableDhwKwh+v.RemovedStorageRecoveryKwh[i]-baseline.FinalBalance.RecoverableHeatingLossesKilowattHours[i]-trace[i].FinalDhwRecovery)<1e-7,"REF7V recovery owner");
  Console.WriteLine($"REF7V_BOUNDARY,{basis},{i+1},{m.TransferTimesHeatingFractionKwh:R},{m.BaseGainsTimesHeatingFractionKwh:R},{m.NumericalParameter:R},{v.OriginalHeatingDutyKwh[i]:R},{v.OriginalDhwDutyKwh[i]:R},{v.RemovedHeatingStorageLossKwh[i]:R},{v.RemovedDhwStorageLossKwh[i]:R},{v.RemovedStorageRecoveryKwh[i]:R},{m.OtherRecoverableHeatingKwh:R},{m.OtherRecoverableDhwKwh:R},{m.UsefulDhwKwh:R}");
 }
 Reject(()=>UnifiedStorageLedgerRuntime.MaterializeBuildingServiceBoundary(reqV,2025,"REF7V-COMMON",ids.Take(1).ToArray()),"REF7V partial replacement refused");
 Reject(()=>UnifiedStorageLedgerRuntime.MaterializeBuildingServiceBoundary(reqV,2024,"REF7V-COMMON",ids),"REF7V incompatible leap calendar refused");
}
Console.WriteLine($"REF7V materialized boundary PASS {count-ref7vStart}/{count-ref7vStart}");

// REF7V integrated actual monthly building boundary + explicitly controlled charging purposes.
var integratedStart=count;
var ref7wTests=new List<Action>();
var ref7xTests=new List<Action>();
var ref7yTests=new List<Action>();
var gasPlant0=NewBivalent(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2022,H5056PhysicalBivalentDispatch.ParallelDegreeDays,200);
var gasServices=gasPlant0.PhysicalHeatPumpServices!;
var gasPlant=gasPlant0 with {PhysicalHeatPumpServices=gasServices with {
 SourceAuxiliary=new H5056PhysicalSourceAuxiliary(gasServices.SourceId,3,false,0,0),
 SecondaryBoiler=gasServices.SecondaryBoiler! with {ExternalDriveKw=0}}};
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site}){
 var reqV=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,basis,"REF7V integrated actual boundary").ApplyTo(request with{HeatingDhwDefinitions=new[]{gasPlant}});
 var ids=gasPlant.StorageTopology.Select(x=>x.PhysicalStorageId).ToArray();
 var tankId="REF7V-GAS-HP-SHARED";
 var mat=UnifiedStorageLedgerRuntime.MaterializeBuildingServiceBoundary(reqV,2025,tankId,ids);
 var hpId=gasPlant.NativeGeneratorIdentity!.GeneratorId;var boilerId=gasPlant.PhysicalHeatPumpServices!.SecondaryBoiler!.GeneratorId;
 var tank=new En15316Part5StorageRuntime.Definition(tankId,En15316Part5StorageRuntime.Model.HomogeneousB,1000,1,.00116,2,1,1,20,55,80,new[]{1000d},"TEST:shared vessel");
 var hourly=new List<UnifiedStorageLedgerRuntime.HourInput>();
 var commands=new List<UnifiedStorageLedgerRuntime.HourlyChargingPurpose>();
 var cal=mat.HeatPumpCalendar!;var startDate=new DateTime(2025,1,1);
 for(int h=0;h<8760;h++){
  var day=startDate.AddHours(h);var active=cal[day.Month-1].HeatingDays>0;
  var hpMode=active&&day.Hour is >=8 and <16?En15316Part5StorageRuntime.ServiceType.Heating:En15316Part5StorageRuntime.ServiceType.Dhw;
  var backup=active&&day.Hour is >=16 and <22;
  var sourceH=new En15316Part5StorageRuntime.Source(hpId,En15316Part5StorageRuntime.SourceType.Other,backup?0:4,65,12,0,null,0,0,true,"TEST:HP charge command");
  var sourceB=new En15316Part5StorageRuntime.Source(boilerId,En15316Part5StorageRuntime.SourceType.Backup,backup?4:0,80,12,0,null,0,0,true,"TEST:boiler heating command");
  var heating=new En15316Part5StorageRuntime.Demand(En15316Part5StorageRuntime.ServiceType.Heating,1,35,25,12,0,null,"TEST:uniform profile weight H");
  var hot=new En15316Part5StorageRuntime.Demand(En15316Part5StorageRuntime.ServiceType.Dhw,1,45,10,12,0,null,"TEST:uniform profile weight DHW");
  hourly.Add(new(new(1,new[]{sourceH,sourceB},new[]{heating,hot},true,.5,0),Array.Empty<UnifiedStorageLedgerRuntime.CarrierReceipt>()));
  commands.Add(new(h,hpId,hpMode,"TEST:explicit exclusive HP charge mode"));
  commands.Add(new(h,boilerId,En15316Part5StorageRuntime.ServiceType.Heating,"TEST:explicit heating-only boiler charge mode"));
 }
 var plantPlan=new UnifiedStorageLedgerRuntime.Plan(2025,gasPlant.ZoneId.Value,mat.Boundary.ClimateBasis,tank,new(new[]{55d}),hourly,"",65,"TEST:shared comparison topology");
 H5056NationalStorageConversionPlan Equipment(UnifiedStorageLedgerRuntime.MaterializedBoundary b,IReadOnlyList<UnifiedStorageLedgerRuntime.ChargingDuty> duties){
  var h=b.HeatPumpCalendar!.Select(c=>{var q=duties.Single(x=>x.Month==c.Month&&x.GeneratorId==hpId);return new H5056SharedStorageGeneratorConversion.HeatPumpMonth(q.HeatingChargeKwh+q.DhwChargeKwh,q.HeatingChargeKwh,q.DhwChargeKwh,c.HeatingDays,55,55,c.Classes);}).ToArray();
  var w=b.HeatPumpCalendar!.Select(c=>{var q=duties.Single(x=>x.Month==c.Month&&x.GeneratorId==boilerId);return new H5056SharedStorageGeneratorConversion.BoilerMonth(q.HeatingChargeKwh+q.DhwChargeKwh,q.HeatingChargeKwh,q.DhwChargeKwh,c.HeatingDays,0,55,c.OutdoorMeanC,45);}).ToArray();
  var hp=new H5056SharedStorageGeneratorConversion.HeatPumpInput(hpId,tankId,2025,gasPlant.PhysicalHeatPumpServices! with {SecondaryBoiler=null},12,b.HeatPumpQualityFactor!.Value,20,1000,true,"TEST:exclusive charge commands; independently declared tank sink",h);
  var boiler=new H5056SharedStorageGeneratorConversion.BoilerInput(boilerId,tankId,2025,gasPlant.PhysicalHeatPumpServices!.SecondaryBoiler!.Selector,true,H5056BoilerPlacement.Conditioned,1000,3,100,21,20,55,24,1.11,"TEST:heating-only charge commands",w);
  return new(hp,boiler,0);
 }
 var integrated=UnifiedStorageLedgerRuntime.RunFromBuildingWithChargingPurpose(reqV,plantPlan,ids,commands,Equipment);
 var e=integrated.Coupled.Settlement.Evidence;var ch=integrated.ChargingDuties;
 Check(!integrated.NationalPostingAdmitted&&e.RequiresCoupledNationalAuthority&&integrated.Coupled.Balance.Iterations>1,"REF7V integrated comparison only");
 Check(ch.Where(x=>x.GeneratorId==hpId).Sum(x=>x.HeatingChargeKwh)>0&&ch.Where(x=>x.GeneratorId==hpId).Sum(x=>x.DhwChargeKwh)>0&&ch.Where(x=>x.GeneratorId==boilerId).Sum(x=>x.HeatingChargeKwh)>0,"REF7V explicit three active charge modes");
 Check(ch.Where(x=>x.GeneratorId==boilerId).All(x=>x.DhwChargeKwh==0),"REF7V no fictitious secondary DHW charging");
 var hp=H5056SharedStorageGeneratorConversion.ConvertHeatPump(integrated.Coupled.Settlement.ConversionPlan.HeatPump);var boiler=H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(integrated.Coupled.Settlement.ConversionPlan.Boiler);
 for(int i=0;i<12;i++){
  var m=e.Months[i];var c=integrated.Coupled.Balance.Months[i];
  Check(Math.Abs(m.HeatingDeliveredKwh-c.HeatingRequestedKwh)<1e-6&&Math.Abs(m.DhwDeliveredKwh-c.DhwRequestedKwh)<1e-6,"REF7V integrated service duty delivery");
  Check(Math.Abs(ch.Where(x=>x.Month==i+1).Sum(x=>x.HeatingChargeKwh+x.DhwChargeKwh)-m.NonSolarAcceptedKwh)<1e-7,"REF7V exclusive command sums from accepted heat");
  Check(Math.Abs(m.GeneratorCarrierInputsKwh.Values.Sum()+hp[i].EnvironmentalHeatKwh-m.HeatingDeliveredKwh-m.DhwDeliveredKwh-m.StorageLossKwh-(m.FinalStorageKwh-m.InitialStorageKwh)-boiler[i].HeatingLossKwh-boiler[i].DhwLossKwh)<1e-7,"REF7V integrated carrier thermal first law");
  Console.WriteLine($"REF7V_INTEGRATED,{basis},{i+1},{mat.OriginalHeatingDutyKwh[i]:R},{mat.OriginalDhwDutyKwh[i]:R},{m.HeatingDeliveredKwh:R},{m.DhwDeliveredKwh:R},{m.RecoverableStorageLossKwh:R},{hp[i].HeatingChargeKwh:R},{hp[i].DhwChargeKwh:R},{boiler[i].HeatingChargeKwh:R},{m.GeneratorCarrierInputsKwh["Electricity"]:R},{m.GeneratorCarrierInputsKwh["GaseousFuel"]:R},{hp[i].EnvironmentalHeatKwh:R},{boiler[i].HeatingLossKwh+boiler[i].DhwLossKwh:R},{m.StorageLossKwh:R},{m.FinalStorageKwh-m.InitialStorageKwh:R}");
 }
 Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithChargingPurpose(reqV,plantPlan,ids,commands.Append(commands[0]).ToArray(),Equipment),"REF7V duplicate charge purpose refused");
 Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithChargingPurpose(reqV,plantPlan,ids,Array.Empty<UnifiedStorageLedgerRuntime.HourlyChargingPurpose>(),Equipment),"REF7V missing accepted charge purpose refused");
 Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithChargingPurpose(reqV,plantPlan,ids,commands,(b,q)=>{var r=Equipment(b,q);return r with{HeatPump=r.HeatPump with{Months=r.HeatPump.Months.Select((x,i)=>i==0?x with{HeatingChargeKwh=x.HeatingChargeKwh+1}:x).ToArray()}};}),"REF7V changed duty rejected");
 Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithChargingPurpose(reqV,plantPlan,ids,commands,(b,q)=>{var r=Equipment(b,q);return r with{Boiler=r.Boiler with{Months=r.Boiler.Months.Select((x,i)=>x with{UsageDays=DateTime.DaysInMonth(2025,i+1)}).ToArray()}};}),"REF7V heating-only boiler must not inherit DHW calendar");
 var noRecovery=UnifiedStorageLedgerRuntime.RunFromBuildingWithChargingPurpose(reqV,plantPlan with{Hours=hourly.Select(x=>x with{StorageRequest=x.StorageRequest with{RoomLossFraction=0}}).ToArray()},ids,commands,Equipment);
 Reject(()=>noRecovery.Coupled.Settlement.Evidence.RequireNationalPostingBoundary(basis),"REF7V zero recovery still comparative only");
 Console.WriteLine($"REF7V_INTEGRATED_SUMMARY,{basis},{integrated.Coupled.Balance.Iterations},{integrated.Coupled.Balance.ThermalTransactions},{integrated.Coupled.Balance.MaximumRecoveryResidualKwh:R},{integrated.Coupled.Balance.MaximumDemandResidualKwh:R}");
 ref7wTests.Add(()=>{
  var automaticHours=hourly.Select((x,h)=>{var d=startDate.AddHours(h);var active=cal[d.Month-1].HeatingDays>0;var dhw=d.Hour<6;
   return x with{StorageRequest=x.StorageRequest with{Sources=x.StorageRequest.Sources.Select(src=>src.DeviceId==hpId?
    src with{OfferedKwh=dhw?4:.15,PumpPowerKw=.12,PumpDeviceId="REF7W-HP-charge-pump"}:
    src with{OfferedKwh=active&&!dhw?4:0,PumpPowerKw=.075,PumpDeviceId="REF7W-boiler-charge-pump"}).ToArray(),
    Demands=x.StorageRequest.Demands.Select(p=>p with{RequiredKwh=p.Service==En15316Part5StorageRuntime.ServiceType.Dhw?(dhw?1:0):(!dhw?1:0)}).ToArray()}};
  }).ToArray();
  var automaticPlan=plantPlan with{Hours=automaticHours};
  var control=new UnifiedStorageLedgerRuntime.ServiceControl(48,50,"TEST:thermostatic service targets and authored source availability");
  var result=UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,control,Equipment);
  var ev=result.Coupled.Settlement.Evidence;
  var audits=result.ControlAudit??throw new InvalidOperationException("REF7W missing controller audit");
  Check(audits.All(x=>x.AcceptedHeatKwh>0&&double.IsFinite(x.ChargeWeightedInitialTankC)&&x.ChargeWeightedInitialTankC<x.ChargeWeightedSupplyC),"REF7W measured charge temperature audit");
  foreach(var a in audits){
   Check(a.PumpDeviceId==(a.GeneratorId==hpId?"REF7W-HP-charge-pump":"REF7W-boiler-charge-pump")&&Math.Abs(a.AcceptedHeatKwh-a.EquivalentFullPowerHours*12)<1e-7,"REF7W exclusive pump identity and equivalent runtime");
   Console.WriteLine($"REF7W_CHARGE_AUDIT,{basis},{a.Month},{a.GeneratorId},{a.Purpose},{a.PumpDeviceId},{a.AcceptedHeatKwh:R},{a.EquivalentFullPowerHours:R},{a.ChargingPumpKwh:R},{a.ChargeWeightedInitialTankC:R},{a.ChargeWeightedSupplyC:R}");
  }
  Check(!result.NationalPostingAdmitted&&ev.RequiresCoupledNationalAuthority,"REF7W remains comparative");
  Check(result.ChargingDuties.Where(x=>x.GeneratorId==hpId).Sum(x=>x.HeatingChargeKwh)>0&&result.ChargingDuties.Where(x=>x.GeneratorId==hpId).Sum(x=>x.DhwChargeKwh)>0&&result.ChargingDuties.Where(x=>x.GeneratorId==boilerId).Sum(x=>x.HeatingChargeKwh)>0,"REF7W all three automatic charge modes");
  for(int m=0;m<12;m++){
   var e=ev.Months[m];var h=result.ChargingDuties.Single(x=>x.Month==m+1&&x.GeneratorId==hpId);var b=result.ChargingDuties.Single(x=>x.Month==m+1&&x.GeneratorId==boilerId);
   Check(b.DhwChargeKwh==0,"REF7W heating-only backup");
   Check(Math.Abs(h.HeatingChargeKwh+h.DhwChargeKwh+b.HeatingChargeKwh-e.NonSolarAcceptedKwh)<1e-7,"REF7W duty closure");
   Check(Math.Abs(e.PumpElectricKwh-(.12*(h.HeatingChargeKwh+h.DhwChargeKwh)+.075*b.HeatingChargeKwh)/12)<1e-7,"REF7W separate charging pump ownership");
   Check(e.UnmetHeatingKwh<1e-6&&e.UnmetDhwKwh<1e-6,"REF7W full service delivery");
   Console.WriteLine($"REF7W_CONTROLLED,{basis},{m+1},{h.HeatingChargeKwh:R},{h.DhwChargeKwh:R},{b.HeatingChargeKwh:R},{e.PumpElectricKwh:R},{e.HeatingDeliveredKwh:R},{e.DhwDeliveredKwh:R},{e.StorageLossKwh:R},{e.RecoverableStorageLossKwh:R},{e.GeneratorCarrierInputsKwh["Electricity"]:R},{e.GeneratorCarrierInputsKwh["GaseousFuel"]:R},{e.FinalStorageKwh-e.InitialStorageKwh:R}");
  }
  Reject(()=>ev.RequireNationalPostingBoundary(basis),"REF7W strict posting refused");
  Reject(()=>UnifiedStorageLedgerRuntime.ResolveServiceCharge(tank,new(new[]{45d}),automaticHours[0].StorageRequest,hpId,boilerId,control with{DhwTargetC=40}),"REF7W target below service temperature refused");
  Reject(()=>UnifiedStorageLedgerRuntime.ResolveServiceCharge(tank,new(new[]{45d}),automaticHours[0].StorageRequest with{AuxiliaryRecoveredToMediumFraction=.5},hpId,boilerId,control),"REF7W unreconciled auxiliary recovery refused");
  var sample=automaticHours[0].StorageRequest;
  var both=sample with{Demands=sample.Demands.Select(p=>p with{RequiredKwh=2}).ToArray(),Sources=sample.Sources.Select(p=>p with{OfferedKwh=p.DeviceId==hpId?.1:4}).ToArray()};
  var low=UnifiedStorageLedgerRuntime.ResolveServiceCharge(tank,new(new[]{40d}),both,hpId,boilerId,control);
  Check(low.HeatPumpPurpose==En15316Part5StorageRuntime.ServiceType.Dhw&&!low.BoilerHeating,"REF7W DHW priority and no backup substitution for deficient DHW");
  var idle=UnifiedStorageLedgerRuntime.ResolveServiceCharge(tank,new(new[]{40d}),sample with{Demands=sample.Demands.Select(p=>p with{RequiredKwh=0}).ToArray()},hpId,boilerId,control);
  Check(idle.HeatPumpPurpose is null&&!idle.BoilerHeating&&idle.Request.Sources.All(x=>x.OfferedKwh==0&&x.PumpOperatingHours==0),"REF7W no phantom heat or pump operation without demand");
  Reject(()=>UnifiedStorageLedgerRuntime.ResolveServiceCharge(tank,new(new[]{45d}),sample with{Sources=sample.Sources.Select(p=>p with{PumpDeviceId=hpId}).ToArray()},hpId,boilerId,control),"REF7W pump generator alias rejected");
  Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan with{Hours=automaticHours.Select(x=>x with{StorageRequest=x.StorageRequest with{Sources=x.StorageRequest.Sources.Select(p=>p with{MaximumPowerKw=99}).ToArray()}}).ToArray()},ids,control,Equipment),"REF7W oversized port rejected");
  Console.WriteLine($"REF7W_CONTROLLED_SUMMARY,{basis},{result.Coupled.Balance.Iterations},{result.Coupled.Balance.ThermalTransactions},{result.Coupled.Balance.MaximumRecoveryResidualKwh:R},{result.Coupled.Balance.MaximumDemandResidualKwh:R}");
  var drivenServices=gasPlant.PhysicalHeatPumpServices! with {SourceAuxiliary=new H5056PhysicalSourceAuxiliary(gasPlant.PhysicalHeatPumpServices!.SourceId,3,false,.75,.16)};
  var drivenReq=reqV with{HeatingDhwDefinitions=new[]{gasPlant with{PhysicalHeatPumpServices=drivenServices}}};
  H5056NationalStorageConversionPlan DrivenEquipment(UnifiedStorageLedgerRuntime.MaterializedBoundary b,IReadOnlyList<UnifiedStorageLedgerRuntime.ChargingDuty> duties){var e=Equipment(b,duties);return e with{HeatPump=e.HeatPump with{Services=drivenServices with{SecondaryBoiler=null}}};}
  var driven=UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(drivenReq,automaticPlan,ids,control with{ExternalAirDriveOutsideBuildingAndTank=true},DrivenEquipment);
  var srcDrive=driven.Coupled.Settlement.ExternalSourceDrive??throw new InvalidOperationException("REF7W external drive ledger missing");
  var drivenHp=H5056SharedStorageGeneratorConversion.ConvertHeatPump(driven.Coupled.Settlement.ConversionPlan.HeatPump);
  var drivenBoiler=H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(driven.Coupled.Settlement.ConversionPlan.Boiler);
  Check(srcDrive.Count==12&&srcDrive.Sum(x=>x.HeatingSourceDriveKwh+x.DhwSourceDriveKwh)>0,"REF7W independent external source drive ledger");
  for(int m=0;m<12;m++){
   var d=srcDrive[m];var e=driven.Coupled.Settlement.Evidence.Months[m];var hp=drivenHp[m];var b=drivenBoiler[m];
   Check(d.SourceId==drivenServices.SourceId&&Math.Abs(d.HeatingSourceDriveKwh+d.DhwSourceDriveKwh-.12*hp.Intervals.Sum(x=>x.HeatingHours+x.DhwHours))<1e-7,"REF7W external fan declared power and H/DHW runtime");
   Check(Math.Abs(e.GeneratorCarrierInputsKwh["Electricity"]-d.HeatingCompressorKwh-d.DhwCompressorKwh-d.HeatingSourceDriveKwh-d.DhwSourceDriveKwh)<1e-7,"REF7W external fan counted once in HP electricity");
   Check(Math.Abs(e.PumpElectricKwh-driven.ControlAudit!.Where(x=>x.Month==m+1).Sum(x=>x.ChargingPumpKwh))<1e-7,"REF7W source drive not in charging pump ledger");
   Check(Math.Abs(d.HeatingCompressorKwh+d.DhwCompressorKwh+hp.EnvironmentalHeatKwh+b.FuelKwh-b.HeatingLossKwh-b.DhwLossKwh-e.HeatingDeliveredKwh-e.DhwDeliveredKwh-e.StorageLossKwh-e.FinalStorageKwh+e.InitialStorageKwh)<1e-7,"REF7W drive outside thermal boundary");
   Console.WriteLine($"REF7W_EXTERNAL_DRIVE,{basis},{m+1},{d.HeatingCompressorKwh:R},{d.DhwCompressorKwh:R},{d.HeatingSourceDriveKwh:R},{d.DhwSourceDriveKwh:R},{e.PumpElectricKwh:R},{e.GeneratorCarrierInputsKwh["Electricity"]:R},{hp.EnvironmentalHeatKwh:R},{b.FuelKwh:R},{b.HeatingLossKwh+b.DhwLossKwh:R},{e.HeatingDeliveredKwh:R},{e.DhwDeliveredKwh:R},{e.StorageLossKwh:R},{e.FinalStorageKwh-e.InitialStorageKwh:R}");
  }
  Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(drivenReq,automaticPlan,ids,control,DrivenEquipment),"REF7W undeclared external drive rejected");
  Reject(()=>driven.Coupled.Settlement.Evidence.RequireNationalPostingBoundary(basis),"REF7W source drive does not authorize statutory posting");
  ref7yTests.Add(()=>{
   var v=UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,control with{UseSourceResolvedNationalBoundary=true},Equipment);
   Check(!v.NationalPostingAdmitted,"REF7Y source-resolved boundaries not statutory");
   var conv=v.Coupled.Settlement.ConversionPlan;
   var receipts=H5056SharedStorageGeneratorConversion.ConvertHeatPump(conv.HeatPump);
   var bs=H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(conv.Boiler);
   for(int m=0;m<12;m++){
    var s=v.Materialization.NativeSinkBoundary![m];var a=v.NationalAuxiliaryAudit![m];var c=conv.HeatPump.Months[m];var e=v.Coupled.Settlement.Evidence.Months[m];
    Check(c.DhwSinkC==45&&c.HeatingSinkC==s.CircuitFlowC&&conv.Boiler.Months[m].HeatingCircuitC==s.CircuitMeanC,"REF7Y distinct circuit and Table16 sinks");
    Check(receipts[m].Intervals.All(x=>x.CrossClassDhwSinkCelsius==45&&(x.Heat==0||Math.Abs(x.CrossClassHeatingSinkCelsius!.Value-s.GeneratorFlowByDailyClass[x.DailyClass])<1e-10)),"REF7Y class flow temperatures consumed");
    Check(a.ExcludedRoomGainKwh==0&&v.Coupled.Balance.Months[m].HeatingPumpRoomGainKwh==0&&v.Coupled.Balance.Months[m].DhwPumpRoomGainKwh==0,"REF7Y Eq19 excludes auxiliary room gains");
    Check(Math.Abs(a.CommittedChargingPumpKwh-e.PumpElectricKwh)<1e-7&&Math.Abs(a.RetainedDhwEq38CreditKwh-.5*(v.Materialization.Boundary.Months[m].DhwDistributionAuxiliaryKwh+v.Materialization.Boundary.Months[m].DhwExchangerAuxiliaryKwh))<1e-7,"REF7Y independent Eq38 and charging pump ledgers");
    Check(Math.Abs(receipts[m].HeatingDriveKwh+receipts[m].DhwDriveKwh+receipts[m].EnvironmentalHeatKwh+bs[m].FuelKwh-bs[m].HeatingLossKwh-bs[m].DhwLossKwh-e.HeatingDeliveredKwh-e.DhwDeliveredKwh-e.StorageLossKwh-e.FinalStorageKwh+e.InitialStorageKwh)<1e-7,"REF7Y conversion balance");
    Console.WriteLine($"REF7Y_NATIVE,{basis},{m+1},{s.CircuitFlowC:R},{s.CircuitMeanC:R},{s.DhwSinkC:R},{s.GeneratorFlowByDailyClass.Values.Min():R},{s.GeneratorFlowByDailyClass.Values.Max():R},{receipts[m].HeatingDriveKwh:R},{receipts[m].DhwDriveKwh:R},{bs[m].FuelKwh:R},{a.RetainedDistributionAndEmissionKwh:R},{a.RetainedDhwEq38CreditKwh:R},{a.ReplacedLegacyStoragePumpKwh:R},{a.CommittedChargingPumpKwh:R},{a.UnsettledLegacyGenerationAndSourceAuxiliaryKwh:R}");
   }
   Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,control with{UseSourceResolvedNationalBoundary=true,ChargingPumpRoomRecoveryFraction=.5,TemperatureAndRecoveryEvidence="TEST"},Equipment),"REF7Y nonnormative room recovery refused");
  });
  ref7xTests.Add(()=>{
   var temperatureControl=control with{UseCommittedMeanWaterTemperature=true,TemperatureAndRecoveryEvidence="TEST:mean charging water proxy, not condensing temperature"};
   var temp=UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,temperatureControl,Equipment);
   var recoveryControl=temperatureControl with{ChargingPumpRoomRecoveryFraction=.5,TemperatureAndRecoveryEvidence="TEST:50% pump electricity dissipates to conditioned room; no medium recovery"};
   var recovered=UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,recoveryControl,Equipment);
   Check(temp.Coupled.Balance.Months.Select(x=>x.HeatingRequestedKwh).SequenceEqual(result.Coupled.Balance.Months.Select(x=>x.HeatingRequestedKwh)),"REF7X temperature-only preserves physical trajectory");
   Check(recovered.Coupled.Balance.Months.Sum(x=>x.HeatingRequestedKwh)<temp.Coupled.Balance.Months.Sum(x=>x.HeatingRequestedKwh),"REF7X pump room gain reduces heating demand");
   foreach(var (label,v,frac) in new[]{("temperature",temp,0d),("recovery",recovered,.5)}){
    var ta=v.TemperatureAudit??throw new InvalidOperationException("REF7X missing temperature evidence");
    var conv=v.Coupled.Settlement.ConversionPlan;
    var hps=H5056SharedStorageGeneratorConversion.ConvertHeatPump(conv.HeatPump);
    var boilers=H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(conv.Boiler);
    Check(ta.Count>0&&ta.All(x=>x.MeanChargingWaterC<=x.MeanSupplyC&&x.AcceptedHeatKwh>0&&double.IsFinite(x.MeanChargingWaterC)),"REF7X accepted heat temperature audit");
    foreach(var a in ta){
     var m=a.Month-1;var hpMonth=conv.HeatPump.Months[m];var boilerMonth=conv.Boiler.Months[m];
     var sink=a.GeneratorId==hpId?(a.Purpose==En15316Part5StorageRuntime.ServiceType.Heating?hpMonth.HeatingSinkC:hpMonth.DhwSinkC):boilerMonth.HeatingCircuitC;
     Check(Math.Abs(sink-a.MeanChargingWaterC)<1e-10,"REF7X actual temperature passed to national conversion");
     var pump=v.ControlAudit!.Single(x=>x.Month==a.Month&&x.GeneratorId==a.GeneratorId&&x.Purpose==a.Purpose);
     Check(Math.Abs(a.PumpRoomGainKwh-frac*pump.ChargingPumpKwh)<1e-9,"REF7X recovery belongs to committed pump electricity");
     Console.WriteLine($"REF7X_TEMP,{basis},{label},{a.Month},{a.GeneratorId},{a.Purpose},{a.AcceptedHeatKwh:R},{a.MeanChargingWaterC:R},{a.MeanSupplyC:R},{sink:R},{pump.ChargingPumpKwh:R},{a.PumpRoomGainKwh:R}");
    }
    for(int m=0;m<12;m++){
     var e=v.Coupled.Settlement.Evidence.Months[m];var b=v.Coupled.Balance.Months[m];var h=hps[m];var f=boilers[m];
     Check(Math.Abs(b.HeatingPumpRoomGainKwh+b.DhwPumpRoomGainKwh-frac*e.PumpElectricKwh)<1e-8,"REF7X all pump room heat assigned once");
     Check(Math.Abs(ta.Where(x=>x.Month==m+1&&x.Purpose==En15316Part5StorageRuntime.ServiceType.Heating).Sum(x=>x.PumpRoomGainKwh)-b.HeatingPumpRoomGainKwh)<1e-8&&Math.Abs(ta.Where(x=>x.Month==m+1&&x.Purpose==En15316Part5StorageRuntime.ServiceType.Dhw).Sum(x=>x.PumpRoomGainKwh)-b.DhwPumpRoomGainKwh)<1e-8,"REF7X independent H and DHW pump room gains");
     Check(Math.Abs(h.HeatingDriveKwh+h.DhwDriveKwh+h.EnvironmentalHeatKwh+f.FuelKwh-f.HeatingLossKwh-f.DhwLossKwh-e.HeatingDeliveredKwh-e.DhwDeliveredKwh-e.StorageLossKwh-e.FinalStorageKwh+e.InitialStorageKwh)<1e-7,"REF7X physical first law excludes room gains from tank");
     Check(e.UnmetHeatingKwh<1e-6&&e.UnmetDhwKwh<1e-6,"REF7X full service duty");
     Console.WriteLine($"REF7X_MONTH,{basis},{label},{m+1},{h.HeatingChargeKwh:R},{h.DhwChargeKwh:R},{f.HeatingChargeKwh:R},{h.HeatingDriveKwh:R},{h.DhwDriveKwh:R},{h.EnvironmentalHeatKwh:R},{f.FuelKwh:R},{f.HeatingLossKwh+f.DhwLossKwh:R},{e.PumpElectricKwh:R},{b.HeatingPumpRoomGainKwh:R},{b.DhwPumpRoomGainKwh:R},{e.HeatingDeliveredKwh:R},{e.DhwDeliveredKwh:R},{e.StorageLossKwh:R},{e.RecoverableStorageLossKwh:R},{e.FinalStorageKwh-e.InitialStorageKwh:R}");
    }
    Check(!v.NationalPostingAdmitted&&v.Coupled.Balance.MaximumRecoveryResidualKwh<=1e-6&&v.Coupled.Balance.MaximumDemandResidualKwh<=1e-6,"REF7X converged but not statutory");
    Reject(()=>v.Coupled.Settlement.Evidence.RequireNationalPostingBoundary(basis),"REF7X strict gate retained");
    Console.WriteLine($"REF7X_SUMMARY,{basis},{label},{v.Coupled.Balance.Iterations},{v.Coupled.Balance.ThermalTransactions},{v.Coupled.Balance.MaximumRecoveryResidualKwh:R},{v.Coupled.Balance.MaximumDemandResidualKwh:R}");
   }
   Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,temperatureControl with{TemperatureAndRecoveryEvidence=null},Equipment),"REF7X missing authority rejected");
   Reject(()=>UnifiedStorageLedgerRuntime.RunFromBuildingWithServiceControl(reqV,automaticPlan,ids,recoveryControl with{ChargingPumpRoomRecoveryFraction=1.1},Equipment),"REF7X recovery above unity rejected");
  });


 });

}
Console.WriteLine($"REF7V integrated command checks PASS {count-integratedStart}/{count-integratedStart}");
var ref7wStart=count;foreach(var runW in ref7wTests)runW();
Console.WriteLine($"REF7W controlled charging checks PASS {count-ref7wStart}/{count-ref7wStart}");
var ref7xStart=count;foreach(var runX in ref7xTests)runX();
Console.WriteLine($"REF7X temperature and room recovery checks PASS {count-ref7xStart}/{count-ref7xStart}");

var ref7xSolarStart=count;
var pumpX=new Dictionary<ClimateBasis,IReadOnlyList<double>>{{ClimateBasis.Reference,Enumerable.Repeat(100d,12).ToArray()},{ClimateBasis.Site,Enumerable.Repeat(100d,12).ToArray()}};
var solarX=H5050SeparateSolarReferenceComparison.Execute(inheritedStudy,solarBase,2025,product,Enumerable.Repeat(10d,12).ToArray(),45,pumpX,"FIXTURE:independent separate horizontal DHW solar preheat inheritance candidate; not statutory");
Check(solarX.Count==2&&solarX[0].Climate==ClimateBasis.Reference&&solarX[1].Climate==ClimateBasis.Site&&solarX.All(x=>!x.StatutoryAdmission),"REF7X separate solar candidates only");
Check(solarX[0].ReferenceRatingKw==solarX[1].ReferenceRatingKw,"REF7X fixed reference rating across climate");
foreach(var x in solarX)
{
 var actual=executions[x.Climate];
 Check(x.Collector.Result.AnnualSolarContributionKWh>0&&x.Collector.Posting.HeatingKWh.Sum()==0,"REF7X independent DHW collector positive");
 for(int m=0;m<12;m++)
 {
  var i=x.Collector.Inputs[m];var r=x.Collector.Result.Months[m];
  Check(i.HeatUseKWh==x.AllowableDhwLoadKwh[m]&&Math.Abs(r.SolarUsefulHeatKWh+r.BackupHeatKWh-i.HeatUseKWh)<1e-8,"REF7X allowable load/solar closure");
  Check(i.OutsideAirTemperatureC==actual.Inputs[m].OutsideAirTemperatureC&&i.CollectorIrradianceWPerM2==actual.Inputs[m].CollectorIrradianceWPerM2,"REF7X independent climate handoff");
  Check(Math.Abs(r.PumpAuxiliaryKWh-2)<1e-8&&r.RecoverableLossKWh==0,"REF7X separate solar auxiliary ownership");
  Console.WriteLine($"REF7X_SOLAR,{x.Climate},{m+1},{x.ReferenceRatingKw:R},{i.HeatUseKWh:R},{actual.Inputs[m].HeatUseKWh:R},{r.SolarUsefulHeatKWh:R},{r.BackupHeatKWh:R},{r.PumpAuxiliaryKWh:R},{r.SolarStorageLossKWh:R},{i.CollectorIrradianceWPerM2*i.MonthHours/1000:R}");
 }
}
Reject(()=>H5050SeparateSolarReferenceComparison.Execute(inheritedStudy,realSolarReq,2025,product,Enumerable.Repeat(10d,12).ToArray(),45,pumpX,"FIXTURE"),"REF7X preposted Real solar refused");
Reject(()=>inheritedStudy.Prepare(realSolarReq),"REF7X full solar Zul posting still fail-closed");
Console.WriteLine($"REF7X separate solar checks PASS {count-ref7xSolarStart}/{count-ref7xSolarStart}");
var ref7yStart=count;
var postedY=H5050SeparateSolarReferenceComparison.Execute(inheritedStudy,solarBase,2025,product,Enumerable.Repeat(10d,12).ToArray(),45,pumpX,"FIXTURE:separate reference preheat comparison",postSeparateReferenceComparison:true);
foreach(var x in postedY){
 var p=x.PostedComparison??throw new InvalidOperationException("REF7Y missing posted comparison");
 var z=p.Heating.Zones.Single();var l=z.Ledger;
 Check(!p.StatutoryAdmission&&!p.Scenario.IsComplete,"REF7Y statutory admission stays closed");
 for(int m=0;m<12;m++){
  var q=z.FinalBalance!.ServiceBalanceMonths![m];var s=x.Collector.Result.Months[m];
  Check(Math.Abs(q.RequiredDhw+s.SolarUsefulHeatKWh-x.AllowableDhwLoadKwh[m])<1e-7,"REF7Y separate solar duty once");
  Check(Math.Abs(l.SolarThermalYieldDhw[m]-s.SolarUsefulHeatKWh)<1e-8&&l.SolarThermalYieldHeating[m]==0,"REF7Y solar DHW owner");
  Check(Math.Abs(l.GenerationFinalEnergyElectricityDhw[m]+l.HeatPumpEnvironmentalYieldDhw[m]-q.RequiredDhw)<1e-7,"REF7Y DHW HP conversion closure");
  Console.WriteLine($"REF7Y_SOLAR,{x.Climate},{m+1},{x.AllowableDhwLoadKwh[m]:R},{s.SolarUsefulHeatKWh:R},{q.RequiredDhw:R},{l.GenerationFinalEnergyElectricityDhw[m]:R},{l.HeatPumpEnvironmentalYieldDhw[m]:R},{l.AuxiliaryEnergyDhw[m]:R},{z.HeatingEnergyDemandKilowattHours[m]:R},{p.Scenario.FinalEnergyDemand[m]:R}");
 }
}
Console.WriteLine($"REF7Y posted solar checks PASS {count-ref7yStart}/{count-ref7yStart}");
var ref7yNativeStart=count;
foreach(var test in ref7yTests)test();
Reject(()=> (H5056ExecutionContext.Production with{DiagnosticSeparateSolarReference=true}).Validate(),"REF7Y production solar overlay prohibited");
Console.WriteLine($"REF7Y source-resolved boundary checks PASS {count-ref7yNativeStart}/{count-ref7yNativeStart}");


static BuildingModelSnapshot BuildModel()
{
    return new BuildingModelSnapshot
    {
        ModelId = "STAGE_H_ONE_ZONE",
        GroundElevationM = 0,
        IsValid = true,
        Buildings = new[] { new BuildingRecord { BuildingId = "B", GeometryRevision = "G", VolumeM3 = 300, ZoneIds = new[] { "Z1" } } },
        Storeys = new[] { new StoreyRecord { StoreyId = "S", BuildingId = "B", LevelIndex = 0, BottomElevationM = 0, TopElevationM = 3, ZoneIds = new[] { "Z1" } } },
        Zones = new[] { new ZoneRecord { ZoneId = "Z1", BuildingId = "B", StoreyId = "S", GeometryRevision = "ZG", LevelIndex = 0, ComponentIndex = 0, ExternalKey = "Office 01", VolumeM3 = 300, FloorAreaM2 = 100 } },
        Boundaries = new[]
        {
            new BoundaryRecord
            {
                BoundaryId = "EXT-S", BuildingId = "B", StoreyId = "S", ZoneId = "Z1", GeometryRevision = "EXT-S-G",
                Role = BoundaryRole.Wall, Condition = BoundaryConditionKind.Outdoors, ThermalTreatment = ThermalBoundaryTreatment.External,
                GrossAreaM2 = 60, NetOpaqueAreaM2 = 60, TiltDegrees = 90, AzimuthDegrees = 180, MinimumElevationM = 0, MaximumElevationM = 3,
            }
        },
        SurfaceElements = Array.Empty<SurfaceElementRecord>(),
        Openings = Array.Empty<OpeningRecord>(),
        Validation = Array.Empty<ValidationMessage>()
    };
}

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


