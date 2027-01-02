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
var source=new EpbSourceReference("REF18D_HF4_CLEAN", "1", EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture,Note:"Synthetic geometry only; no physical equipment evidence injected");
var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0);
new ClimateComponent().TestSolve(climateDa);
var climate=climateDa.Data[0]!;
var historical=new List<object>();var receipts=new List<object>();var targeted=new List<string>();var nwg=new List<object>();
void Check(bool ok,string label){if(!ok)throw new Exception(label);targeted.Add(label);Console.WriteLine("HF3 PASS "+label);}
bool Near(double x,double y)=>Math.Abs(x-y)<1e-7;
bool SameLedger(H5050ScenarioResult a,H5050ScenarioResult b)=>JsonSerializer.Serialize(a.Ledger.Flows)==JsonSerializer.Serialize(b.Ledger.Flows)&&a.HeatingEnergyDemand.ToArray().SequenceEqual(b.HeatingEnergyDemand.ToArray())&&a.FinalEnergyDemand.ToArray().SequenceEqual(b.FinalEnergyDemand.ToArray())&&a.PrimaryEnergyDemand.ToArray().SequenceEqual(b.PrimaryEnergyDemand.ToArray());
var workspace=typeof(ZoneManagerComponent).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.BuildingWorkspace")!;
object? Ui(string name,params object?[] values)=>workspace.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,values);
var presetRows=((System.Collections.IEnumerable)Ui("Presets")!).Cast<object>().ToArray();
string Prop(object x,string key)=>(string)x.GetType().GetProperty(key)!.GetValue(x)!;
Check(presetRows.Length>20&&presetRows.Select(p=>Prop(p,"Label")).Distinct().Count()==presetRows.Length,"UI flat unique technical preset labels");
Check(presetRows.All(p=>PhysicalSystemUiCatalog.EmissionOptions(Prop(p,"Service"),Prop(p,"Technology")).Any(o=>o.Enabled&&o.Id==Prop(p,"Emission"))),"UI all exposed emitter choices are supported by existing catalog");
var ahu=new NormativeVentilationDraft();
int AirCount()=>((System.Collections.IEnumerable)Ui("AirPath",ahu,false,false)!).Cast<object>().Count();
Check(AirCount()==0,"UI natural ventilation has no mechanical airflow diagram");
ahu.SystemTypeId=NormativeVentilationDraft.SystemTypeIdChoice.MECHANICAL_AIR_RENEWAL;ahu.HeatRecoveryMode=NormativeVentilationDraft.HeatRecoveryModeChoice.SENSIBLE;
Check(AirCount()==2,"UI heat recovery and supply fan only");
ahu.HourlySections.Enabled=true;ahu.HourlySections.Cooling=AhuPhysicalSectionsDraft.CoolingKind.Wet;ahu.HourlySections.Humidification=AhuPhysicalSectionsDraft.HumidifierKind.ElectricSteam;
Check(AirCount()==4,"UI enabled wet coil and steam humidifier in schematic");
ahu.HeatRecoveryMode=NormativeVentilationDraft.HeatRecoveryModeChoice.NONE;ahu.HourlySections.Cooling=AhuPhysicalSectionsDraft.CoolingKind.None;ahu.HourlySections.Humidification=AhuPhysicalSectionsDraft.HumidifierKind.None;
Check(AirCount()==1,"UI inactive sections disappear from schematic");
var fiveZoneDistrict = args.Contains("--five-zone-district", StringComparer.Ordinal);
foreach(var n in fiveZoneDistrict ? new[]{5} : new[]{1,2,9})
foreach(var profile in fiveZoneDistrict ? new[]{args.Contains("--heating-only", StringComparer.Ordinal) ? "WG_1_2" : "UNTOUCHED"} : new[]{"UNTOUCHED","WG_1_2","SEPARATE_BUILDINGS","GAS_CONDENSING_BOILER","DIRECT_ELECTRIC"})
{
    var ids=Enumerable.Range(1,n).Select(i=>$"Z{i}").ToArray();
    string Bid(string id)=>profile=="SEPARATE_BUILDINGS"?"B-"+id:"B";
    string Sid(string id)=>profile=="SEPARATE_BUILDINGS"?"S-"+id:"S";
    var building=new BuildingModelSnapshot{ModelId=$"CLEAN-{profile}-{n}",GroundElevationM=0,IsValid=true,
      Buildings=ids.GroupBy(Bid).Select(g=>new BuildingRecord{BuildingId=g.Key,GeometryRevision="G-"+g.Key,VolumeM3=g.Count()*300,ZoneIds=g.ToArray()}).ToArray(),
      Storeys=ids.GroupBy(Sid).Select(g=>new StoreyRecord{StoreyId=g.Key,BuildingId=Bid(g.First()),LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=g.ToArray()}).ToArray(),
      Zones=ids.Select((id,i)=>new ZoneRecord{ZoneId=id,BuildingId=Bid(id),StoreyId=Sid(id),GeometryRevision="ZG-"+id,LevelIndex=0,ComponentIndex=i,ExternalKey=id,VolumeM3=fiveZoneDistrict ? 240+30*i : 300,FloorAreaM2=fiveZoneDistrict ? 80+10*i : 100}).ToArray(),
      Boundaries=ids.Select(id=>new BoundaryRecord{BoundaryId="EXT-"+id,BuildingId=Bid(id),StoreyId=Sid(id),ZoneId=id,GeometryRevision="EXT-G-"+id,Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray(),
      SurfaceElements=Array.Empty<SurfaceElementRecord>(),Openings=Array.Empty<OpeningRecord>(),Validation=Array.Empty<ValidationMessage>()};
    var construction=BuildConstruction(building,source);
    var manager=new ZoneManagerComponent();
    var districtPv = fiveZoneDistrict && args.Contains("--district-pv",StringComparer.Ordinal);
    object? pvOutput=null;
    if(districtPv)
    {
        var pvInput=new GH_TestDataAccess().WithInput(1,12d).WithInput(2,"MONOCRYSTALLINE_SILICON")
            .WithInput(3,"ROOF_MOUNTED").WithInput(4,30d).WithInput(5,180d);
        new PhotovoltaicComponent().TestSolve(pvInput);
        pvOutput=pvInput.Data.GetValueOrDefault(0)??throw new InvalidOperationException("PV authoring failed");
    }
    EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,building);if(pvOutput is not null)da.WithInput(2,new[]{pvOutput});manager.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
    var plan=Solve();
    var individualCircuitHold=fiveZoneDistrict&&args.Contains("--individual-circuit-hold");
    var zoneEdit=args.Contains("--individual-gain")?("InternalGainsH",4.5d):
        args.Contains("--individual-cooling")?("CoolingSetpoint",25d):
        args.Contains("--individual-ventilation")?("HygienicAch",0.48d):
        individualCircuitHold?("HeatingSetpoint",21d):(string.Empty,0d);
    if(fiveZoneDistrict&&zoneEdit.Item1.Length!=0)
    {
        var editor=typeof(ZoneManagerComponent);
        object? EditZoneProfile(string name,params object?[] values)=>
            editor.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,values);
        var before=plan.ValueFingerprint;
        EditZoneProfile("EditZoneFunctionalProperty","Z1",zoneEdit.Item1,zoneEdit.Item2);
        plan=Solve();
        Check(plan.ValueFingerprint!=before&&plan.IndoorConditionsByZoneId["Z1"].ProfileOverrides is {HasAny:true}&&
            plan.IndoorConditionsByZoneId["Z2"].ProfileOverrides is not {HasAny:true},
            "Individual engineering override reaches one zone and changes the assignment fingerprint");
    }
    if(fiveZoneDistrict && (args.Contains("--office") || args.Contains("--usage-override")))
    {
        var editor=typeof(ZoneManagerComponent);
        object? EditProfile(string name,params object?[] values)=>
            editor.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,values);
        EditProfile("ActivateSet","Default");
        if(args.Contains("--office")) EditProfile("SetProfile","OFFICE");
        if(args.Contains("--usage-override"))
        {
            object?[] edit=["HeatingSetpoint",21d,null];
            Check((bool)EditProfile("TrySetFunctionalProfileOverride",edit)!,
                "Common heating setpoint override authored through Zone Manager");
        }
        plan=Solve();
        if(args.Contains("--office"))
            Check(plan.Rows.All(z=>z.UseProfileId=="OFFICE"),"Office profile reaches all five zones");
        if(args.Contains("--usage-override"))
            Check(plan.IndoorConditionsByZoneId.Values.All(z=>z.ProfileOverrides?.HeatingSetpointCelsius==21),
                "Setpoint override reaches all five zones");
    }
    if(profile!="UNTOUCHED"&&profile!="SEPARATE_BUILDINGS"){
      void Edit(string name,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,args);
      Edit("ActivateSet","Default");Edit("SetProfile","WG_1_2");Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Cooling","NOT_INSTALLED");if(profile!="WG_1_2")Edit("SetSystemService","Heating",profile);plan=Solve();
    }
    var beforeUi=JsonSerializer.Serialize(plan);
    foreach(var section in new[]{"Generation","Distribution","Storage","AHU","Renewables"}) _=Ui("Summary",plan,section,"");
    Check(JsonSerializer.Serialize(plan)==beforeUi,$"UI read-only building overview {n} {profile}");
    if(n==1&&profile=="WG_1_2"){
      var probe=new ZoneManagerComponent();var probeDa=new GH_TestDataAccess().WithInput(0,building);probe.TestSolve(probeDa);
      void EditProbe(string name,params object[] values)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(probe,values);
      EditProbe("ActivateSet","Default");EditProbe("SetProfile","WG_1_2");EditProbe("SetMode","Systems");EditProbe("ActivateSet","Default");EditProbe("SetSystemService","Cooling","NOT_INSTALLED");probe.TestSolve(new GH_TestDataAccess().WithInput(0,building));
      EditProbe("ApplyPhysicalSystemPreset","Heating","GAS_CONDENSING_BOILER","RADIATOR");var probeAfter=new GH_TestDataAccess().WithInput(0,building);probe.TestSolve(probeAfter);var pp=(EawZoneAssignmentPlan)probeAfter.Data[0]!;
      Check(!pp.IsPlaceholder&&pp.Systems!.Heating.Count>0&&pp.Systems.Cooling.Count==0,"UI preset application uses existing managed Zone Manager and retains cooling state");
      var md=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,pp);new EpbModelComponent().TestSolve(md);var pr=new GH_TestDataAccess().WithInput(0,md.Data[0]!).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(pr);Check((pr.Data[0] as EawResultGoo)?.Value.Data?.SixStateProduction?.AllSixPublished==true,"UI applied gas radiator preset publishes six states");
    }
    var modelDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,plan);
    new EpbModelComponent().TestSolve(modelDa);
    var model=modelDa.Data.GetValueOrDefault(0) as EawModelGoo;
    var modelDiag=(modelDa.Data.GetValueOrDefault(2) as EawDiagnosticsGoo)?.Value.Entries;
    if(model is null) throw new Exception("D2 disabled execution model missing");
    var disabledDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,false).WithInput(2,"MONTHLY");
    new EawCalculateCompleteComponent().TestSolve(disabledDa);
    var disabled=(disabledDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
    if(disabled is null || disabled.Status!="NotRun" || disabled.IsComplete || disabled.SixStateProduction is not null || disabled.ThermalBalance is not null)
        throw new Exception($"D2 disabled execution violated for {profile}/{n}");
    Console.WriteLine($"D2 RUN_DISABLED PASS {profile}/{n}");
    var calcDa=new GH_TestDataAccess();
    if(model is not null) {calcDa.WithInput(0,model).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(calcDa);}
    var data=(calcDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
    if (fiveZoneDistrict)
    {
        if(districtPv) Check(model!.Value.PhotovoltaicDefinitions.Count==1,"PV survives Zone Manager and EPB Model before Calculate");
        Console.WriteLine(JsonSerializer.Serialize(data?.Diagnostics.Where(d=>d.Severity=="Error"||d.Code.EndsWith("ZUL_HOLD",StringComparison.Ordinal))));
        Console.WriteLine(JsonSerializer.Serialize(data?.SixStateProduction?.States.Select(s=>new{s.Scenario,s.Status,s.MonthlyResultAdmitted})));
        if(individualCircuitHold)
        {
            Check(data is not null&&data.SixStateProduction?.AllSixPublished!=true&&
                data.Diagnostics.Any(d=>d.Message.Contains("independently resolved common calendar",StringComparison.Ordinal)),
                "Different zone setpoints hold shared district publication at the common operating authority boundary");
            return;
        }
        var physical = model!.Value;
        try
        {
            var boundary = H5056OrdinarySharedDistrictBoundary.Resolve(physical.CoreProject!, physical.HeatingDhwDefinitions);
            Console.WriteLine(JsonSerializer.Serialize(boundary.Zones.Select(zone => new
            {
                zone.ZoneId, zone.GrossArea, zone.ReferenceArea,
                HeatingBranchMetres = zone.HeatingBranch.LengthMetres, zone.DhwBranchMetres,
            })));
        }
        catch (InvalidOperationException failure)
        {
            Console.WriteLine(failure.Message);
        }
        foreach (var state in data?.SixStateProduction?.States.Where(s=>s.MonthlyResultAdmitted) ?? [])
        {
            var energy = state.PublishedEnergy!;
            var residual = Enumerable.Range(0,12).Max(m =>
                Math.Abs(energy.FinalEnergyDemand[m]-energy.Ledger.Flows.Where(f=>!f.IsExport).Sum(f=>f.EnergyKilowattHours[m])));
            Check(residual<=1e-6, $"Five zones {state.Scenario}: final carrier balance");
            Console.WriteLine(JsonSerializer.Serialize(new{state.Scenario, HEB=energy.HeatingEnergyDemand.ToArray(),
                KEB=energy.CoolingEnergyDemand.ToArray(), residual}));
        }
        Check(data?.SixStateProduction?.AllSixPublished == true, "Five unequal default zones must publish six ordinary monthly states");
        if(districtPv)
        {
            var states=data!.SixStateProduction!.States;
            Check(states.Count(s=>s.PublishedEnergy!.Ledger.Flows.Any(f=>f.Use==H5050EnergyUse.PhotovoltaicTechnicalGeneration&&f.EnergyKilowattHours.AnnualSum>0))==4,
                "Installed PV posts once per installed-plant state and is excluded from independent Allowable");
        }
        return;
    }
    // Re-author every baseline through the whole-system preset entry point, then
    // compare the actual ordinary Calculate ledgers, not a copied fixture.
    var bundleManager=new ZoneManagerComponent();
    EawZoneAssignmentPlan BundleSolve(ZoneManagerComponent component){var da=new GH_TestDataAccess().WithInput(0,building);component.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
    void BundleEdit(ZoneManagerComponent component,string method,params object[] values)=>typeof(ZoneManagerComponent).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(component,values);
    var bundleInitial=BundleSolve(bundleManager);
    if(profile is not ("UNTOUCHED" or "SEPARATE_BUILDINGS")){BundleEdit(bundleManager,"ActivateSet","Default");BundleEdit(bundleManager,"SetProfile","WG_1_2");bundleInitial=BundleSolve(bundleManager);}
    var bundleId=profile switch {"UNTOUCHED" or "SEPARATE_BUILDINGS"=>"DISTRICT_DX","WG_1_2"=>"DISTRICT_NO_COOLING","GAS_CONDENSING_BOILER"=>"GAS_NO_COOLING",_=>"ELECTRIC_NO_COOLING"};
    BundleEdit(bundleManager,"ApplyPhysicalSystemConfiguration",bundleId);
    var bundlePlan=BundleSolve(bundleManager);
    Check(!bundlePlan.IsPlaceholder&&bundlePlan.OrdinaryDistrictEvidence is null&&bundlePlan.Rows.Select(x=>x.UseProfileId).SequenceEqual(plan.Rows.Select(x=>x.UseProfileId)),$"Whole preset {profile}/{n}: ordinary defaults, unchanged functional profiles, no special evidence");
    var bundleMd=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,bundlePlan);new EpbModelComponent().TestSolve(bundleMd);
    var bundleCd=new GH_TestDataAccess().WithInput(0,bundleMd.Data[0]!).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(bundleCd);
    var bundleResult=(bundleCd.Data[0] as EawResultGoo)?.Value.Data?.SixStateProduction;
    Check(bundleResult?.AllSixPublished==true&&data?.SixStateProduction?.AllSixPublished==true&&bundleResult.States.All(x=>x.PublishedEnergy is not null&&SameLedger(x.PublishedEnergy,data.SixStateProduction.States.Single(y=>y.Scenario==x.Scenario).PublishedEnergy!)),$"Whole preset {profile}/{n}: all six exact monthly energy ledgers match ordinary workflow");
    if(n==1&&profile=="WG_1_2"){
      var beforeInvalid=JsonSerializer.Serialize(bundlePlan);bool unknown=false;
      try{BundleEdit(bundleManager,"ApplyPhysicalSystemConfiguration","UNKNOWN");}catch(TargetInvocationException ex) when(ex.InnerException is ArgumentException){unknown=true;}
      Check(unknown&&JsonSerializer.Serialize(BundleSolve(bundleManager))==beforeInvalid,"Unknown whole preset rejected without changing model");
      BundleEdit(bundleManager,"SetMode","Systems");BundleEdit(bundleManager,"ActivateSet","Default");BundleEdit(bundleManager,"SetDhwDimension","DhwDistributionLength",17d);
      var edited=BundleSolve(bundleManager);var beforeEdit=JsonSerializer.Serialize(edited);bool blocked=false;
      try{BundleEdit(bundleManager,"ApplyPhysicalSystemConfiguration","GAS_NO_COOLING");}catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){blocked=true;}
      Check(blocked&&JsonSerializer.Serialize(BundleSolve(bundleManager))==beforeEdit,"Whole preset protects manual DHW length override");
    }

    object Capture(EawResultGoo value) {var observed=value.Value.Data;return new {n,profile,plan.IsPlaceholder,Profiles=plan.Rows.Select(x=>x.UseProfileId).Distinct(),Heating=plan.Systems?.Heating.Select(h=>new{h.Data!.Generator.PhysicalOwnerId,h.Data.Generator.CombinedDhw,h.Data.Generator.RatedPowerKilowatts,Presets=h.Data.CoreDefinitions.Select(d=>d.Preset.ToString()).Distinct(),Storage=h.Data.CoreDefinitions.Select(d=>d.StorageTopology.Count).Distinct(),h.Data.Generator.GeneratorKind}),Cooling=plan.Systems?.Cooling.Count,Dhw=plan.Systems?.Dhw.Count,ExplicitEvidence=plan.OrdinaryDistrictEvidence is not null,Model=model is not null,ModelDiagnostics=modelDiag,Definitions=model?.Value.HeatingDhwDefinitions.Select(d=>new{Zone=d.ZoneId.Value,Owner=d.DhwTopology?.GeneratorPhysicalId,NativeOwner=d.NativeGeneratorIdentity?.GeneratorId,Preset=d.Preset.ToString()}),CalculationStatus=observed?.Status.ToString(),Complete=observed?.IsComplete,States=observed?.SixStateProduction?.States.Count,AllSix=observed?.SixStateProduction?.AllSixPublished,Diagnostics=observed?.Diagnostics,Energy=observed?.SixStateProduction?.States.Select(x=>new{x.Scenario,x.PlantAuthority,x.Status,x.MonthlyResultAdmitted,x.SourceClosed,HEB=x.PublishedEnergy?.HeatingEnergyDemand.AnnualSum,EEB=x.PublishedEnergy?.FinalEnergyDemand.AnnualSum,PEB=x.PublishedEnergy?.PrimaryEnergyDemand.AnnualSum,Ledger=x.PublishedEnergy?.Ledger.Flows})}; }
    var receipt=Capture((EawResultGoo)calcDa.Data[0]!);
    receipts.Add(receipt);Console.WriteLine(JsonSerializer.Serialize(receipt));
    if(data?.SixStateProduction is not {AllSixPublished:true} current)
        throw new Exception("Missing ordinary ledger");
    if(current.NationalAssessment is not null)
    {
        if(current.Route!="Native")throw new Exception("Historical provider owns ordinary Calculate");
        var independentRun=EnergyAssessmentWorker.CalculateNationalMonthly(model!.Value);
        var independentStates=independentRun.SixStateProduction;
        if(!independentStates.AllSixPublished||independentStates.Route!="Native"||
           current.States.Any(s=>!SameLedger(s.PublishedEnergy!,independentStates.States.Single(y=>y.Scenario==s.Scenario).PublishedEnergy!)))
            throw new Exception("Component output differs from direct national execution");
        var comparisonResult=EnergyAssessmentWorker.ReplayHistoricalComparison(model.Value).Result;
        var oracle=comparisonResult.Data;
        if(oracle?.SixStateProduction is not {AllSixPublished:true,NationalAssessment:null} replay||
           replay.Route is not ("InstalledCatalog" or "AirServices" or "T59"))
            throw new Exception("Missing independent frozen comparison");
        var snapshot=Capture(new EawResultGoo(comparisonResult));
        historical.Add(snapshot);
        Console.WriteLine($"INDEPENDENT_REPLAY {n} {profile} {replay.Route} -> {current.Route}");
    }
    else historical.Add(receipt);
    if(profile=="UNTOUCHED"&&n>1)
    {
      var m=model!.Value;
      File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[0])!, $"hotel-{n}-inputs.json"),JsonSerializer.Serialize(new{m.HeatingDhwDefinitions,m.CoolingDefinitions,m.LightingDefinitions,Zones=m.CoreProject!.UseZones,Category=m.CoreProject!.RegulatoryContext},new JsonSerializerOptions{WriteIndented=true}));
      var req=new EawCalculationRequest(m.CoreProject!,m.ClimateBasis,m.OpaqueSolarInputs,null,m.LightingDefinitions,m.HeatingDhwDefinitions,EawCalculationPolicies.Production(m.ThermalBridgeMethod),12,null,m.RltDefinitions,m.CoolingDefinitions,null,m.CalculationClimateOverride,m.MonthlyEnergyNeedOverride);
      var phys=H5056OrdinarySharedDistrictSettlement.PhysicalEvidence.MaterializeSymmetricDefault(req.Project,req.HeatingDhwDefinitions);
      Check(phys is not null&&phys.AutomaticSymmetricDefault&&phys.HeatingExchangerRatingKw==0,$"{n} HOTEL: existing symmetric whole-building boundary materialized");
      var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
      var engine=new At2025EawCalculationOrchestrator();
      var prod=engine.Calculate(req);
      Check(plan.OrdinaryDistrictEvidence is null&&m.OrdinaryDistrictEvidence is null&&data!.SixStateProduction!.AllSixPublished&&prod.SixStateProduction.AllSixPublished,$"{n} HOTEL ordinary no explicit boundary and six states");
      Check(!prod.SixStateProduction.AllSixSourceClosed&&prod.Diagnostics.Any(d=>d.Code=="REF18D_HF3_SYMMETRIC_DEFAULT"),$"{n} HOTEL comparative assumption and source-open status retained");
      var installed=prod.OrdinaryDistrictStates!;
      Check(installed.Count==4&&installed.All(x=>x.Settlement.Generation.SystemUnitCount==1&&x.SharedCooling is {Generation.Machines.Count:1}&&x.SharedCooling.Branches.Count==n),$"{n} HOTEL four independent installed states with one heating and cooling owner");
      var machines=installed.Select(x=>x.SharedCooling!.Generation.Machines.Single()).ToArray();
      Check(machines.Select(x=>x.Id).Distinct().Count()==1&&machines.All(x=>Near(x.NominalCoolingCapacityKilowatts,machines[0].NominalCoolingCapacityKilowatts)),$"{n} HOTEL one installed Annex A rating across four states");
      var zul=prod.OrdinaryDistrictAllowable!;
      Check(zul.FullReferenceEnergyAvailable&&zul.CategoryCirculation&&zul.Dimensions.StorageLitres>0&&zul.HeatingPowerKilowatts>0&&zul.DhwPowerKilowatts>0,$"{n} HOTEL independently sized reference heating/DHW storage and circulation");
      Check(new[]{zul.ReferenceEnergy!,zul.SiteEnergy!}.All(x=>x.SharedCooling is {Generation.Machines.Count:1}&&Near(x.SharedCooling.Generation.Machines.Single().NominalCoolingCapacityKilowatts,machines[0].NominalCoolingCapacityKilowatts)),$"{n} HOTEL explicit installed-capacity reference DX comparator");
      Check(prod.SixStateProduction.States.All(x=>x.PublishedEnergy is not null&&Enumerable.Range(0,12).All(i=>Near(x.PublishedEnergy.FinalEnergyDemand[i],x.PublishedEnergy.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[i]))&&Near(x.PublishedEnergy.PrimaryEnergyDemand[i],x.PublishedEnergy.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal)))),$"{n} HOTEL six states exact monthly carrier EEB/PEB conservation");
      Check(prod.SixStateProduction.States.All(x=>x.PublishedEnergy is not null&&data!.SixStateProduction!.States.Any(y=>y.Scenario==x.Scenario&&y.PublishedEnergy is not null&&SameLedger(x.PublishedEnergy,y.PublishedEnergy))),$"{n} HOTEL direct ordinary and component ledgers identical");
      var selectedHotel=engine.Calculate(req with{ClimateBasis=IVANCALC.Eaw.Core.Model.ClimateBasis.Site});
      Check(selectedHotel.SixStateProduction.AllSixPublished&&selectedHotel.SixStateProduction.States.All(x=>SameLedger(x.PublishedEnergy!,prod.SixStateProduction.States.Single(y=>y.Scenario==x.Scenario).PublishedEnergy!)),$"{n} HOTEL selected climate does not change independent results");
      File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[0])!, $"hotel-{n}-production.json"),JsonSerializer.Serialize(new{prod.OrdinaryDistrictStates,prod.OrdinaryDistrictAllowable,prod.Diagnostics},new JsonSerializerOptions{WriteIndented=true}));
      foreach(var basis in new[]{IVANCALC.Eaw.Core.Model.ClimateBasis.Reference,IVANCALC.Eaw.Core.Model.ClimateBasis.Site})
      {
        // B8110-only qualification, using existing external prebalance transfer mechanism;
        // this is not a new production owner or a published H5050 state.
        var thermal=engine.CalculateMonthlyBasis(req with{ClimateBasis=basis,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>(),StopAfterBuildingDemandStage=11});
        Check(thermal.Exception is null&&thermal.Climate is not null&&thermal.MonthlyDemand is not null,$"{n} HOTEL {basis}: ordinary thermal basis");
        var prepared=H5056OrdinarySharedDistrictSettlement.Prepare(req.Project,req.HeatingDhwDefinitions,profiles,thermal.Climate!,phys!);
        var b=prepared.Dhw.Boundary;
        Check(b.HeatingMain.Location==H5056PipeLocation.Unconditioned&&b.HeatingRiser.Location==H5056PipeLocation.Conditioned,$"{n} HOTEL {basis}: correct main/riser locations");
        Check(Enumerable.Range(0,12).All(i=>Near(prepared.Transfer.Zones.Sum(z=>z.RecoverableDhwLossesKilowattHours[i]),prepared.Dhw.Common.RecoverableLosses[i])),$"{n} HOTEL {basis}: exact common DHW recovery conservation");
        var ext=new ExternalBalanceTransfers(prepared.Transfer.Zones.Select(z=>new ZoneExternalBalanceTransfer(z.ZoneId,z.RecoverableDhwLossesKilowattHours,MonthlyValues<EnergyKWh>.Zero,z.SourceId)).ToArray());
        var withRecovery=engine.CalculateMonthlyBasis(req with{ClimateBasis=basis,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>(),StopAfterBuildingDemandStage=11,PreBalanceTransfers=req.PreBalanceTransfers with{ExternalBalanceTransfers=ext}});
        Check(withRecovery.Exception is null&&withRecovery.MonthlyDemand is not null&&withRecovery.H5059Lighting is {IsCalculated:true},$"{n} HOTEL {basis}: DHW feedback with native lighting preserved");
        var periods=new H5056HeatingPeriodCalculator().Calculate(withRecovery.EffectiveProject,prepared.Transfer,withRecovery.MonthlyDemand!,withRecovery.Climate!);
        var ti=withRecovery.Transmission!.Zones.Select(z=>new H5056OrdinarySharedDistrictSettlement.ThermalInput(z.ZoneId,z.TotalTransmissionConductanceHeatingWattsPerKelvin,withRecovery.Ventilation!.Zones.Single(v=>v.ZoneId==z.ZoneId).TotalConductanceHeating)).ToArray();
        var settled=H5056OrdinarySharedDistrictSettlement.Complete(prepared,periods,ti);
        Check(settled.Generation.SystemUnitCount==1&&settled.Months.Count==12,$"{n} HOTEL {basis}: one common generator, 12 months");
        Check(Enumerable.Range(0,12).All(i=>Near(settled.Months[i].MainLoss+settled.Months[i].RiserLoss,settled.Zones.Where(z=>z.Month==i+1).Sum(z=>z.CommonDistribution))&&Near(settled.Zones.Where(z=>z.Month==i+1).Sum(z=>z.HeatingRecovery-z.Emission-z.LocalDistribution),settled.Months[i].RiserLoss)),$"{n} HOTEL {basis}: unconditioned main excluded from recovery and total loss conserved");
        var caps=new H5058AnnexACapacityResolver().Resolve(withRecovery.EffectiveProject,req.CoolingDefinitions,withRecovery.Transmission!,withRecovery.Ventilation!,withRecovery.ThermalStorage!,withRecovery.H5059Lighting,profiles);
        var cold=new H5058CoolingCalculator().CalculateDiagnostic(withRecovery.EffectiveProject,caps.ResolvedDefinitions,withRecovery.MonthlyDemand!,null,prepared.Transfer);
        Check(cold.Diagnostics.Any(x=>x.Code=="EAW-H5058-E5D5B-HOLD"),$"{n} HOTEL {basis}: cooling diagnostic not admitted as production");
        var d=caps.ResolvedDefinitions.Single();
        var owner=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(cooling:req.CoolingDefinitions).Model.GeneratorUnits.Single().Id;
        var declared=d with{CapacityResolutionMode=H5058CoolingCapacityResolutionMode.Declared,GeneratorMachines=new[]{new H5058GeneratorMachineDefinition(owner,d.NominalCoolingCapacityKilowatts,d.SystemKind)}};
        var dx=new H5058CoolingCalculator().CalculateSharedDxComparison(withRecovery.EffectiveProject,declared,withRecovery.MonthlyDemand!,prepared.Transfer);
        Check(dx.GeneratorId==owner&&dx.Generation.Machines.Count==1&&dx.Branches.Count==n,$"{n} HOTEL {basis}: one common DX compressor, exact branch roster");
        Check(dx.PeriodChecks.All(x=>Math.Abs(x.UnallocatedKwh)<1e-7)&&dx.CapacityChecks.All(x=>x.MinimumShortfallKwh<1e-7),$"{n} HOTEL {basis}: comparative allocation and capacity conservation");
        Check(dx.Auxiliary is not null&&!dx.SourceInputsClosed&&dx.Auxiliary.RoomFans.Count==n,$"{n} HOTEL {basis}: common auxiliary receipt, nonposting");
        var f=dx.Auxiliary!.Final;
        Check(Enumerable.Range(0,12).All(i=>Near(f.MonthlyCoolingEnergyDemand[i],f.MonthlyCompressionMachineElectricity[i]+f.MonthlyRoomFanElectricity[i])&&Near(f.MonthlyRoomFanElectricity[i],dx.Auxiliary.RoomFans.Sum(x=>x.Electricity[i]))),$"{n} HOTEL {basis}: exact common compressor and room fan energy closure");
        Check(Near(dx.Generation.AnnualTotalGeneratorUsefulCoolingKilowattHours,dx.Branches.Sum(x=>x.Ledger.TotalGeneratorUsefulCooling.AnnualSum)),$"{n} HOTEL {basis}: summed useful cooling exactly once");
        bool reject=false;try{new H5058CoolingCalculator().CalculateSharedDxComparison(withRecovery.EffectiveProject,declared with{ZoneIds=declared.ZoneIds.Select(x=>declared.ZoneIds[0]).ToArray()},withRecovery.MonthlyDemand!,prepared.Transfer);}catch(ArgumentException){reject=true;}
        Check(reject,$"{n} HOTEL {basis}: duplicate branch roster rejected");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[0])!, $"hotel-{n}-{basis}-shared-dx.json"),JsonSerializer.Serialize(dx,new JsonSerializerOptions{WriteIndented=true}));
        nwg.Add(new{n,basis,Main=b.HeatingMain.LengthMetres,Riser=b.HeatingRiser.LengthMetres,HeatingBranches=b.Zones.Sum(z=>z.HeatingBranch.LengthMetres),Dhw=b.DhwLengths,HEB=settled.Months.Sum(z=>z.Heb),DhwRecoverable=prepared.Dhw.Common.RecoverableLosses.AnnualSum,HeatingMainLoss=settled.Months.Sum(z=>z.MainLoss),HeatingRiserLoss=settled.Months.Sum(z=>z.RiserLoss),CoolingCapacity=caps.ResolvedDefinitions.Select(d=>new{d.ZoneIds,d.NominalCoolingCapacityKilowatts}),CoolingDiagnostics=cold.Diagnostics, CoolingCapacityDiagnostics=caps.Diagnostics, CoolingComponentTotal=cold.TotalFinalEnergy.AnnualSum, Published=false});
      }

    }
    if(profile=="WG_1_2"&&n>1)
    {
        var m=model!.Value;var req=new EawCalculationRequest(m.CoreProject!,m.ClimateBasis,m.OpaqueSolarInputs,null,m.LightingDefinitions,m.HeatingDhwDefinitions,EawCalculationPolicies.Production(m.ThermalBridgeMethod),12,null,m.RltDefinitions,m.CoolingDefinitions,null,m.CalculationClimateOverride,m.MonthlyEnergyNeedOverride);
        var engine=new At2025EawCalculationOrchestrator();var r=engine.Calculate(req);
        Check(plan.OrdinaryDistrictEvidence is null&&m.OrdinaryDistrictEvidence is null&&data!.SixStateProduction!.AllSixPublished,$"{n} zones ordinary authoring no explicit boundary and six states");
        Check(r.SixStateProduction.AllSixPublished&&!r.SixStateProduction.AllSixSourceClosed&&r.Diagnostics.Any(d=>d.Code=="REF18D_HF3_SYMMETRIC_DEFAULT"),$"{n} zones automatic route explicit comparative warning");
        var ev=r.Request.OrdinaryDistrictEvidence!;var physical=ev.Physical;
        Check(physical.AutomaticSymmetricDefault&&physical.HeatingExchangerRatingKw==0&&physical.Destinations.Count==n&&Near(physical.Destinations.Sum(x=>x.DhwFraction),1)&&Near(physical.Destinations.Sum(x=>x.HeatingMainFraction),1)&&Near(physical.Destinations.Sum(x=>x.HeatingRiserFraction),1),$"{n} zones conservative equivalent destinations and no fabricated rating");
        var q=r.OrdinaryDistrictStates!;
        Check(q.Count==4&&q.All(x=>x.Settlement.GeneratorId=="ZONE_MANAGER:DISTRICT:DEFAULT:B"&&x.Settlement.Generation.SystemUnitCount==1&&x.Settlement.Months.Count==12&&x.Settlement.Zones.Count==12*n),$"{n} zones one generator each installed state, complete month roster");
        Check(q.All(x=>x.Settlement.Pump.Count==12&&x.Settlement.Pump.All(p=>p.Basis==H5056HydronicRuntimeBasis.BuildingDesignEquivalentUnqualified&&!p.ExceedsCalendar)),$"{n} zones existing Eq76 equivalent timebase, no calendar clipping");
        Check(q.All(x=>Enumerable.Range(0,12).All(i=>Near(x.Settlement.Months[i].MainLoss+x.Settlement.Months[i].RiserLoss,x.Settlement.Zones.Where(z=>z.Month==i+1).Sum(z=>z.CommonDistribution))&&Near(x.Settlement.Months[i].Heb,x.Energy.HeatingEnergyDemand[i])&&Near(x.Energy.FinalEnergyDemand[i],x.Energy.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[i])))),$"{n} zones 48 monthly common-pipe and service/carrier conservation checks");
        Check(r.SixStateProduction.States.All(x=>x.PublishedEnergy is not null&&data!.SixStateProduction!.States.Any(y=>y.Scenario==x.Scenario&&y.PublishedEnergy is not null&&SameLedger(x.PublishedEnergy,y.PublishedEnergy))),$"{n} zones direct ordinary and complete component ledgers identical");
        var explicitPhysical=new H5056OrdinarySharedDistrictSettlement.PhysicalEvidence(physical.GeneratorId,"explicit synthetic test nameplate and destinations",physical.Destinations,100);
        var explicitRun=engine.Calculate(req with{OrdinaryDistrictEvidence=new(explicitPhysical,ev.Carrier)});
        Check(explicitRun.SixStateProduction.AllSixPublished&&explicitRun.OrdinaryDistrictStates!.All(s=>s.Settlement.Pump.All(p=>p.Basis==H5056HydronicRuntimeBasis.ExchangerEq80IndependentRatingConditional))&&!explicitRun.Diagnostics.Any(d=>d.Code=="REF18D_HF3_SYMMETRIC_DEFAULT"),$"{n} zones explicit evidence overrides automatic default and preserves Eq80 basis");
        Check(explicitRun.SixStateProduction.States.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).All(x=>SameLedger(x.PublishedEnergy!,r.SixStateProduction.States.Single(y=>y.Scenario==x.Scenario).PublishedEnergy!)),$"{n} zones independent Zul ledgers unchanged by installed rating authority");
        var altered=req.HeatingDhwDefinitions.Select((x,i)=>i==0?x with{HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:17,SourceId:"explicit physical override")}:x).ToArray();
        Check(H5056OrdinarySharedDistrictSettlement.PhysicalEvidence.MaterializeSymmetricDefault(req.Project,altered) is null,$"{n} zones explicit network overrides not auto-replaced");
        var rejectedDefault=engine.Calculate(req with{HeatingDhwDefinitions=altered});
        var admission=rejectedDefault.Diagnostics.SingleOrDefault(d=>d.Code=="EAW-H5056-DISTRICT-ADMISSION");
        Check(admission is not null&&admission.Message.Contains("nondefault distribution/emitters",StringComparison.Ordinal)
            &&!rejectedDefault.SixStateProduction.AllSixPublished,$"{n} zones rejected shared network reports first boundary predicate and stays held");
        var zones=req.Project.UseZones.Select((x,i)=>i==0?x with{ConditionedGrossVolumeCubicMetres=x.ConditionedGrossVolumeCubicMetres+1}:x).ToArray();
        Check(H5056OrdinarySharedDistrictSettlement.PhysicalEvidence.MaterializeSymmetricDefault(req.Project with{UseZones=zones},req.HeatingDhwDefinitions) is {AggregateCircuitOperation:true},$"{n} zones asymmetric zone model uses aggregate circuit");
        var reorder=H5056OrdinarySharedDistrictSettlement.PhysicalEvidence.MaterializeSymmetricDefault(req.Project,req.HeatingDhwDefinitions.Reverse().ToArray());
        Check(reorder is not null&&reorder.Destinations.SequenceEqual(physical.Destinations),$"{n} zones order-invariant automatic materialization");
        var forged=physical with{Destinations=physical.Destinations.Reverse().ToArray()};
        var rejected=engine.Calculate(req with{OrdinaryDistrictEvidence=ev with{Physical=forged}});
        Check(!rejected.SixStateProduction.AllSixPublished&&rejected.Exception is not null,$"{n} zones stale automatic evidence rejected");
        var selected=engine.Calculate(req with{ClimateBasis=IVANCALC.Eaw.Core.Model.ClimateBasis.Site});
        Check(selected.SixStateProduction.AllSixPublished&&selected.SixStateProduction.States.All(x=>SameLedger(x.PublishedEnergy!,r.SixStateProduction.States.Single(y=>y.Scenario==x.Scenario).PublishedEnergy!)),$"{n} zones selected climate does not change independent results");
    }

}
File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[0])!, "nwg-component.json"),JsonSerializer.Serialize(nwg,new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[0])!,"comparison-final.json"),JsonSerializer.Serialize(historical,new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(args[0],JsonSerializer.Serialize(receipts,new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(args[1],JsonSerializer.Serialize(new{Count=targeted.Count,Assertions=targeted},new JsonSerializerOptions{WriteIndented=true}));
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


