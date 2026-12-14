using System.Reflection;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

internal static class Ref13bSharedEditorTests
{
    public static void Run(EawCalculationRequest request,EawOrchestrationResult expected)=>Run(request,expected,false);
    public static void Run(EawCalculationRequest request,EawOrchestrationResult expected,bool ref14b)
    {
        int count=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);Console.WriteLine("PASS REF13B: "+name);count++;}
        void Reject(Action action,string name){try{action();}catch(Exception e) when(e is ArgumentException or InvalidOperationException or JsonException or TargetInvocationException){Check(true,name);return;}throw new InvalidOperationException("Accepted invalid source: "+name);}
        var plan=request.SharedMonthlyPlan! with{HeatingPumpHours=Array.Empty<double>(),HeatingPumpRating=new("G",12,"synthetic heating service rating"),FuelCarrier=H5056EnergyCarrier.NaturalGas,HigherToLowerHeatingValueFactor=0,CalculateBothActualClimates=true,IncludeReferenceVentilation=true,UseZoneBasedReferenceTopology=true};
        var project=request.Project with{Location=new ClimateLocation("Aalfang",null,547,ClimateRegion.North,7201)};
        var text=MonthlyEquipmentAuthoring.SerializeShared(plan);
        var fields=EquipmentFieldEditor.Read(text);
        Check(EawFingerprint.Of(MonthlyEquipmentAuthoring.ParseShared(text))==EawFingerprint.Of(plan.Freeze()),"lossless typed shared equipment round trip");
        Check(EquipmentFieldEditor.Apply(text,fields.ToDictionary(f=>f.Path,f=>f.Value))==text,"unchanged grouped field editor round trip");
        Check(fields.Where(f=>f.Path.StartsWith("/sharedMonthly/owner/")).All(f=>f.ReadOnly),"canonical ownership graph read-only");
        Check(fields.Any(f=>EquipmentFieldEditor.Group(f.Path)=="Zone emitters")&&fields.Any(f=>EquipmentFieldEditor.Group(f.Path)=="Building · generation"),"separate zone and building editor groups");
        Reject(()=>EquipmentFieldEditor.Apply(text,new Dictionary<string,string>{{"/sharedMonthly/buildingId","WRONG"}}),"immutable building owner");
        Reject(()=>MonthlyEquipmentAuthoring.ParseShared(text.Insert(1,"\"caseId\":\"T59\",")),"no fixture ID selector");
        Reject(()=>MonthlyEquipmentAuthoring.ParseShared(text.Replace("\"buildingId\": \"B\",","\"buildingId\": \"B\",\"buildingId\": \"B\",")),"duplicate fields rejected");
        var snapshot=new BuildingModelSnapshot{ModelId="REF13B-SHARED",IsValid=true,
            Buildings=new[]{new BuildingRecord{BuildingId=plan.BuildingId,GeometryRevision="G",VolumeM3=project.UseZones.Sum(z=>z.ConditionedGrossVolumeCubicMetres),ZoneIds=project.UseZones.Select(z=>z.Id.Value).ToArray()}},
            Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId=plan.BuildingId,LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=project.UseZones.Select(z=>z.Id.Value).ToArray()}},
            Zones=project.UseZones.Select((z,i)=>new ZoneRecord{ZoneId=z.Id.Value,BuildingId=plan.BuildingId,StoreyId="S",GeometryRevision="ZG"+i,LevelIndex=0,ComponentIndex=i,ExternalKey=z.Name,VolumeM3=z.ConditionedGrossVolumeCubicMetres,FloorAreaM2=z.ConditionedGrossFloorAreaSquareMetres}).ToArray(),
            Boundaries=project.UseZones.Select(z=>new BoundaryRecord{BoundaryId="PORT-"+z.Id.Value,BuildingId=plan.BuildingId,StoreyId="S",ZoneId=z.Id.Value,GeometryRevision="BG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray()};
        var manager=new ZoneManagerComponent();
        EawZoneAssignmentPlan Solve(ZoneManagerComponent m,H5056SharedMonthlyPlan? external=null,bool? automatic=null){var da=new GH_TestDataAccess().WithInput(0,snapshot);if(external is not null)da.WithInput(7,external);if(automatic.HasValue)da.WithInput(8,automatic.Value);m.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
        object? Edit(ZoneManagerComponent m,string method,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(m,args);
        void Configure(ZoneManagerComponent m){_=Solve(m);Edit(m,"ActivateSet","Default");Edit(m,"SetProfile",project.UseZones[0].UsageProfileId.Value);Edit(m,"SetMode","Systems");Edit(m,"ActivateSet","Default");Edit(m,"SetSystemService","Heating","NOT_INSTALLED");Edit(m,"SetSystemService","Cooling","NOT_INSTALLED");Edit(m,"SetSystemService","Ventilation","NATURAL");_=Solve(m);}
        Configure(manager);
        var unbound=Solve(manager);Check(unbound.BuildingOwnershipView is {ZoneEmitters.Count:0,BuildingEquipment.Count:0,Circuits.Count:0,Findings.Count:0},"ordinary unowned graph is empty");
        var conflicting=unbound with{BuildingOwnershipView=plan.Owner with{CanonicalSchemaVersion="conflicting"}};Reject(()=>SharedAuthoringRuntime.Attach(conflicting,plan),"non-empty conflicting graph rejected");
        var port=Solve(manager,plan);Check(port.SharedMonthlyPlan is not null,"existing external shared plant port");_=Solve(manager);
        Edit(manager,"SetInstalledMonthlyEquipment",text);var local=Solve(manager);
        Check(EawFingerprint.Of(local.SharedMonthlyPlan)==EawFingerprint.Of(port.SharedMonthlyPlan),"saved and external identical typed shared owner");
        Check(local.InstalledPhysicalSelection is null&&local.InstalledT59ApSelection is null,"no duplicate local heating owner");
        Check(EawFingerprint.Of(local.BuildingOwnershipView)==EawFingerprint.Of(local.SharedMonthlyPlan!.Owner),"shared plant is the canonical building ownership view");
        Reject(()=>Solve(manager,plan),"saved plus external shared owner refused");
        Reject(()=>Edit(manager,"SetInstalledMonthlyEquipment",text.Replace("\"buildingId\": \"B\"","\"buildingId\": \"WRONG\"")),"wrong building roster refused");
        Check(EawFingerprint.Of(Solve(manager).SharedMonthlyPlan)==EawFingerprint.Of(plan.Freeze()),"failed edit leaves saved owner unchanged");
        var chunk=new GH_Chunk();Edit(manager,"WriteMonthlyEquipment",chunk);Check(chunk.GetString("REF10BInstalledMonthlyEquipment")==text,"document equipment field saved under existing key");var reopened=new ZoneManagerComponent();Configure(reopened);Edit(reopened,"ReadMonthlyEquipment",chunk);Check((string?)Edit(reopened,"InstalledMonthlyEquipmentEditSeed")==text,"document equipment field loaded");
        var persisted=Solve(reopened);
        var canonical=CanonicalEquipment.Resolve(persisted);
        Check(canonical.MonthlyRoute==PhysicalGraphExecution.Route.SharedPhysical&&canonical.Assets.Count(a=>a.Kind=="Generator")==1&&canonical.Findings.Count==0,"REF15B1 shared canonical owner and zone connections");
        Check(CanonicalEquipment.DeclarationFingerprint(CanonicalEquipment.Resolve(local))==CanonicalEquipment.DeclarationFingerprint(canonical),"REF15B1 shared declaration fingerprint round trip");
Check(EawFingerprint.Of(persisted.SharedMonthlyPlan)==EawFingerprint.Of(plan.Freeze()),"shared contract survives document round trip");
        Check(Solve(reopened,automatic:false).SharedMonthlyPlan is {UseZoneBasedReferenceTopology:false},"explicit reference topology control retained");
        var model=new EawModel("REF13B synthetic shared plant","ref13b-shared",false){CoreProject=project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE"};
        var fromPort=SharedAuthoringRuntime.Bind(model,port);var fromSaved=CanonicalEquipment.BindMonthly(model,persisted);
        EawCalculationResultData? Calculate(EawModel m){var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(m)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);return (da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;}
        var expectedResult=Calculate(fromPort);var actual=Calculate(fromSaved);
        Check(actual is {Scenarios.Count:6,SharedAllowableDesign.FullReferenceEnergyAvailable:true}&&expectedResult is {Scenarios.Count:6},"ordinary Calculate six independent shared balances");
        Check(actual!.Scenarios.Zip(expectedResult!.Scenarios).All(pair=>pair.First.Metrics.All(kv=>pair.Second.Metrics[kv.Key].Values.SequenceEqual(kv.Value.Values))),"all published monthly metrics identical to external owner");
        var field="/sharedMonthly/generator/nominalPowerPerSystemKilowatts";
        var changed=EquipmentFieldEditor.Apply(text,new Dictionary<string,string>{{field,"36"}});Edit(reopened,"SetInstalledMonthlyEquipment",changed);
        var edited=Calculate(SharedAuthoringRuntime.Bind(model,Solve(reopened)));
        Check(edited is {Scenarios.Count:6}&&!edited.WasCacheHit&&edited.CalculationFingerprint!=actual.CalculationFingerprint,"building generator rating edit invalidates cache");
        Check(!edited!.Scenarios[0].Metrics["HEB"].Values.SequenceEqual(actual.Scenarios[0].Metrics["HEB"].Values),"edited generator affects Actual HEB");
        Check(edited.SharedAllowableDesign!.ReferenceEnergy!.Energy.Heb.ToArray().SequenceEqual(actual.SharedAllowableDesign!.ReferenceEnergy!.Energy.Heb.ToArray()),"independent Zul rating remains unchanged");
        Edit(reopened,"SetInstalledMonthlyEquipment",(object?)null);Check(Solve(reopened).SharedMonthlyPlan is null,"clear restores unowned monthly plan");
        if(ref14b){
            var fresh=new ZoneManagerComponent();Configure(fresh);var blank=Solve(fresh);
            var p=plan.Physical;
            var created=BuildingEquipmentAuthoring.CreateShared(blank,plan.Generator,plan.Auxiliary,p.HeatingNetwork,p.DhwNetwork,p.MainLengthMetres,p.RiserLengthMetres,12,plan.Emissions,p.HeatingCircuit,p.DhwCircuit,p.DhwStorage,"synthetic declared shared plant");
            Edit(fresh,"SaveBuildingEquipment",created);var saved=Solve(fresh);
            Check(saved.SharedMonthlyPlan is not null&&saved.BuildingOwnershipView!.BuildingEquipment.Count==5,"REF14B generated one plant, generator, two circuits and cylinder");
            var graph=PhysicalGraphExecution.Describe(saved);
            Check(graph.ExecutionRoute==PhysicalGraphExecution.Route.SharedPhysical&&graph.Nodes.Count(n=>n.Kind=="Generator")==1&&graph.Links.Count(l=>l.Role=="Generator")==4,"REF14B4 graph has one shared generator for both zone services");
            Check(EawFingerprint.Of(PhysicalGraphExecution.Bind(model,saved))==EawFingerprint.Of(SharedAuthoringRuntime.Bind(model,saved)),"REF14B4 shared dispatch preserves model fingerprint");
            var generated=Calculate(SharedAuthoringRuntime.Bind(model,saved));
            Check(generated is {SixStateProduction.AllSixPublished:true},"REF14B generated shared graph executes six states");
            Check(generated!.Scenarios.Zip(actual.Scenarios).All(pair=>pair.First.Metrics.All(kv=>pair.Second.Metrics[kv.Key].Values.SequenceEqual(kv.Value.Values))),"REF14B generated physical graph preserves all monthly metrics");
            var edits=new Dictionary<string,string>{{field,"36"}};var newText=BuildingEquipmentAuthoring.Apply(created,edits);Edit(fresh,"SaveBuildingEquipment",newText);
            var changedResult=Calculate(SharedAuthoringRuntime.Bind(model,Solve(fresh)))!;
            Check(!changedResult.Scenarios[0].Metrics["HEB"].Values.SequenceEqual(generated.Scenarios[0].Metrics["HEB"].Values),"REF14B edited common generator changes HEB");
            Reject(()=>BuildingEquipmentAuthoring.Apply(created,new Dictionary<string,string>{{"/sharedMonthly/physical/mainLengthMetres","-1"}}),"REF14B invalid pipe length refused");
            Reject(()=>BuildingEquipmentAuthoring.Apply(created,new Dictionary<string,string>{{"/sharedMonthly/buildingId","wrong"}}),"REF14B owner identity protected");
            foreach(var technology in Enum.GetValues<SharedPlantDraft.Boiler>()){
                var draft=new SharedPlantDraft(technology){CombinedRating=24,HeatingRating=12,HeatingMain=p.MainLengthMetres,HeatingRiser=p.RiserLengthMetres,DhwMain=p.DhwNetwork.DistributionLengthMetres,DhwRiser=p.DhwNetwork.RiserLengthMetres,Circulation=p.DhwNetwork.HasCirculation,CirculationMain=p.DhwNetwork.CirculationDistributionLengthMetres,CirculationRiser=p.DhwNetwork.CirculationRiserLengthMetres,CylinderVolume=p.DhwNetwork.StorageVolumeLitres,HeatingMainLocation=p.HeatingNetwork.DistributionLocation,HeatingRiserLocation=p.HeatingNetwork.RiserLocation,DhwMainLocation=p.DhwNetwork.DistributionLocation,DhwRiserLocation=p.DhwNetwork.RiserLocation,CylinderLocation=p.DhwNetwork.StorageLocation,Source="synthetic declared draft"};
                var draftText=draft.Build(blank,p.HeatingCircuit,p.DhwCircuit,p.DhwStorage);
                var m=new ZoneManagerComponent();Configure(m);Edit(m,"SaveBuildingEquipment",draftText);
                var draftResult=Calculate(SharedAuthoringRuntime.Bind(model,Solve(m)))!;
                Check(draftResult.SixStateProduction is {AllSixPublished:true},"REF14B physical draft form calculation: "+technology);
                foreach(var (path,value) in new[]{("/sharedMonthly/physical/mainLengthMetres","40"),("/sharedMonthly/physical/riserLengthMetres","20"),("/sharedMonthly/physical/dhwNetwork/storageVolumeLitres","500"),("/sharedMonthly/heatingPumpRating/kilowatts","15"),("/sharedMonthly/physical/dhwNetwork/distributionLengthMetres","40"),("/sharedMonthly/physical/dhwNetwork/riserLengthMetres","25"),("/sharedMonthly/physical/heatingNetwork/designFlowTemperatureCelsius",(draft.Supply+5).ToString("R",System.Globalization.CultureInfo.InvariantCulture)),("/sharedMonthly/physical/heatingNetwork/designReturnTemperatureCelsius",(draft.Return-5).ToString("R",System.Globalization.CultureInfo.InvariantCulture))}){
                    var edit=BuildingEquipmentAuthoring.Apply(draftText,new Dictionary<string,string>{{path,value}});
                    var editedPlan=MonthlyEquipmentAuthoring.ParseShared(edit);var hc=editedPlan.Owner.Circuits.Single(c=>c.Services==IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService.SpaceHeating);
                    if(path.Contains("TemperatureCelsius"))Check(hc.DesignSupplyCelsius==editedPlan.Physical.HeatingNetwork.DesignFlowTemperatureCelsius&&hc.DesignReturnCelsius==editedPlan.Physical.HeatingNetwork.DesignReturnTemperatureCelsius,"REF14B4 synchronized circuit temperature: "+technology+" "+path);
                    Edit(m,"SaveBuildingEquipment",edit);var result=Calculate(SharedAuthoringRuntime.Bind(model,Solve(m)))!;
                    Check(result.SixStateProduction is {AllSixPublished:true}&&result.Scenarios[0].Metrics["HEB"].Values.Zip(draftResult.Scenarios[0].Metrics["HEB"].Values).Any(x=>x.First!=x.Second),"REF14B physical override changes Actual HEB: "+technology+" "+path);
                }
            }

        }
        Console.WriteLine($"REF13B FINAL {count}/{count} PASS");
        count=0;
        var defaultText=MonthlyEquipmentAuthoring.SerializeShared(plan with{UseZoneBasedReferenceTopology=false});
        Edit(reopened,"SetInstalledMonthlyEquipment",defaultText);
        var auto=Solve(reopened);
        Check(auto.SharedMonthlyPlan is {UseZoneBasedReferenceTopology:true,ReferencePipeAllocation:null},"REF13C ordinary saved paired equipment automatically materializes topology");
        var autoResult=Calculate(SharedAuthoringRuntime.Bind(model,auto))!;
        Check(autoResult.SixStateProduction is {AllSixPublished:true,AllSixSourceClosed:false,States.Count:6},"REF13C six-state shared receipt");
        Check(autoResult.Scenarios.Zip(actual.Scenarios).All(pair=>pair.First.Metrics.All(kv=>pair.Second.Metrics[kv.Key].Values.SequenceEqual(kv.Value.Values))),"REF13C default topology identical to prior explicit topology");
        Check(autoResult.SixStateProduction!.States.All(st=>st.PublishedEnergy is {} e && autoResult.Scenarios.Single(s=>s.CoreScenario==st.Scenario).Metrics["EEB"].Values.SequenceEqual(e.FinalEnergyDemand.ToArray())),"REF13C six-state receipt equals ordinary Calculate metrics");
        var requirement=autoResult.SixStateProduction.RkRequirement!;
        var zul=autoResult.SixStateProduction.States.Single(s=>s.Scenario==H5050ScenarioKind.AllowableReferenceClimate).PublishedEnergy!;
        Check(requirement is {NormativeLimitAvailable:false,FgeeApplicable:false,Basis:H5050ScenarioKind.AllowableReferenceClimate} && requirement.AllowableEeb==zul.FinalEnergyKilowattHoursPerSquareMetreYear && requirement.AllowablePeb==zul.PrimaryEnergyKilowattHoursPerSquareMetreYear,"REF13C RK requirement bound to independent Zul ledger only");
        Check(requirement.AllowableHwb==autoResult.SharedAllowableDesign!.Iteration.TargetAnnualHeatingDemand,"REF13C RK HWB target provenance");
        var blocked=Calculate(SharedAuthoringRuntime.Bind(model,Solve(reopened,automatic:false)))!;
        Check(blocked.SixStateProduction is {AllSixPublished:false,RkRequirement:{AllowableEeb:null,AllowablePeb:null,NormativeLimitAvailable:false}} && blocked.SixStateProduction.States.Count(s=>s.Status=="HOLD")==2,"REF13C explicit manual topology absence retains HOLD without zero energy");
        Check(blocked.Scenarios.Where(s=>s.CoreScenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).All(s=>!s.Metrics.ContainsKey("EEB")&&!s.AutomaticCompliance),"REF13C missing energy not published");
        var direct=H5050SharedProductionExecution.Calculate(request with{Project=project,SharedMonthlyPlan=auto.SharedMonthlyPlan});
        Check(direct.SixState.States.All(st=>st.PublishedEnergy!.FinalEnergyDemand.ToArray().SequenceEqual(autoResult.SixStateProduction.States.Single(s=>s.Scenario==st.Scenario).PublishedEnergy!.FinalEnergyDemand.ToArray())),"REF13C orchestration and Calculate exact six-state EEB parity");
        var manual=plan with{UseZoneBasedReferenceTopology=false,ReferencePipeAllocation=autoResult.SharedAllowableDesign.ResolvedPipeAllocation};
        Check(!MonthlyEquipmentAuthoring.ResolveSavedSharedReferenceDefaults(manual).UseZoneBasedReferenceTopology,"REF13C manual allocation remains authoritative");
        Check(!MonthlyEquipmentAuthoring.ResolveSavedSharedReferenceDefaults(plan with{UseZoneBasedReferenceTopology=false,IncludeAllowableDesign=false}).UseZoneBasedReferenceTopology,"REF13C explicit allowable opt-out retained");
        Console.WriteLine($"REF13C FINAL {count}/{count} PASS");
        count=0;
        var report=H5050ProductionReporting.Build(autoResult)!;
        Check(report.States.Select(r=>r.State).SequenceEqual(new[]{"Actual RK","Actual SK","Ref RK","Ref SK","Zul RK","Zul SK"}),"REF13D stable six-state reporting order");
        Check(report.States.All(r=>r.Eeb.HasValue&&!r.AutomaticCompliance)&&report.RkRequirement==requirement,"REF13D reporting uses independent energy and requirement without admission");
        Check(report.States.Zip(H5050ProductionReporting.Order).All(x=>x.First.Eeb==autoResult.SixStateProduction!.States.Single(st=>st.Scenario==x.Second).PublishedEnergy!.FinalEnergyKilowattHoursPerSquareMetreYear),"REF13D annual EEB matches source");
        EawResultGoo ResultGoo(EawCalculationResultData d)=>new(new EawResult("REF13D","fixture",false){Data=d});
        var reportDa=new GH_TestDataAccess().WithInput(0,ResultGoo(autoResult));new H5050ProductionReportComponent().TestSolve(reportDa);
        Check(reportDa.Data[0] is H5050ProductionReporting.Report rr && rr.States.Count==6 && ((string)reportDa.Data[1]!).Contains("Zul SK"),"REF13D ordinary report component");
        var br=H5050ProductionReporting.Build(blocked)!;
        Check(br.States.Where(r=>r.State.StartsWith("Zul")).All(r=>r.Eeb is null&&r.Peb is null&&!r.AutomaticCompliance),"REF13D missing energy remains null");
        Check(br.RkRequirement is {AllowableEeb:null,AllowablePeb:null},"REF13D thermal-only requirement preserved");
        var select=new GH_TestDataAccess().WithInput(0,ResultGoo(blocked)).WithInput(1,"Allowable_SK");new EawResultScenarioSelectorComponent().TestSolve(select);
        var sg=(select.Data[0] as EawScenarioResultGoo)!.Value;
        Check(sg.Data is not null && !sg.Data.Metrics.ContainsKey("EEB"),"REF13D selector exposes only genuine blocked-state metrics");
        var sum=new GH_TestDataAccess().WithInput(0,new EawScenarioResultGoo(sg));new EawResultSummaryComponent().TestSolve(sum);
        Check(!sum.Data.ContainsKey(9)&&!sum.Data.ContainsKey(10),"REF13D summary omits unavailable EEB/PEB outputs");
        var mon=new GH_TestDataAccess().WithInput(0,new EawScenarioResultGoo(sg)).WithInput(1,"EEB");new EawResultMonthlyComponent().TestSolve(mon);
        Check(!mon.Data.ContainsKey(1)&&!mon.Data.ContainsKey(2),"REF13D monthly reader does not invent zero series");
        var comp=new GH_TestDataAccess().WithInput(0,ResultGoo(blocked));new EawResultComplianceComponent().TestSolve(comp);
        Check(comp.Data.TryGetValue(1,out var compliant)&&compliant is false,"REF13D compliance remains blocked");
        var act=autoResult.SixStateProduction!.States.Single(st=>st.Scenario==H5050ScenarioKind.RealReferenceClimate);
        // Exercise AP accounting and physical candidate simultaneously, with legacy name
        // and no matching raw scenario row. This is a reporting fixture, not T59 physics.
        var apEnergy=act.PublishedEnergy!;
        var ap=act with{PublishedEnergy=null,ApReporting=apEnergy,PhysicalCandidate=apEnergy,Status="PHYSICAL_CANDIDATE"};
        var candidateData=autoResult with{SixStateProduction=autoResult.SixStateProduction with{States=autoResult.SixStateProduction.States.Select(s=>s.Scenario==act.Scenario?ap:s).ToArray()},Scenarios=autoResult.Scenarios.Where(s=>s.CoreScenario!=act.Scenario).ToArray()};
        var apReport=H5050ProductionReporting.Build(candidateData)!;
        Check(apReport.States[0].Status=="AP_REPORTING_ONLY"&&apReport.States[0].Eeb==apEnergy.FinalEnergyKilowattHoursPerSquareMetreYear&&apReport.SeparateCandidates.Single().Status=="PHYSICAL_CANDIDATE","REF13D AP report separated from physical candidate");
        var equipment=ap with{ApReporting=null,PhysicalCandidate=null,EquipmentOnly=apEnergy,Status="EQUIPMENT_ONLY"};
        var equipmentData=candidateData with{SixStateProduction=candidateData.SixStateProduction! with{States=candidateData.SixStateProduction!.States.Select(s=>s.Scenario==act.Scenario?equipment:s).ToArray()}};
        Check(H5050ProductionReporting.Build(equipmentData)!.States[0] is {Status:"EQUIPMENT_ONLY",Eeb:not null,AutomaticCompliance:false},"REF13D equipment-only ledger not silently held or promoted");
        var onlyCandidate=ap with{ApReporting=null};
        var onlyData=candidateData with{SixStateProduction=candidateData.SixStateProduction! with{States=candidateData.SixStateProduction!.States.Select(s=>s.Scenario==act.Scenario?onlyCandidate:s).ToArray()}};
        Check(H5050ProductionReporting.Build(onlyData)!.States[0].Eeb is null,"REF13D physical candidate not substituted for ordinary Actual");
        var renamed=autoResult with{Scenarios=autoResult.Scenarios.Select(s=>s with{ScenarioId="Legacy "+s.CoreScenario}).ToArray()};
        Check(H5050ProductionReporting.Select(renamed,H5050ScenarioKind.RealReferenceClimate)?.Metrics["EEB"].Values.SequenceEqual(apEnergy.FinalEnergyDemand.ToArray())==true,"REF13D typed identity independent of legacy scenario label");
        // Directly inspect the actual export entry points, not only the CSV builder.
        var dir=Path.Combine(Path.GetTempPath(),"ref13d-report-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try{
            var exporter=typeof(EnergyAssessmentWorker).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.EawResultExporter")!;
            var export=exporter.GetMethod("Export",BindingFlags.Public|BindingFlags.Static)!;
            var files=(IReadOnlyList<string>)export.Invoke(null,new object?[]{blocked,IVANCALC.Eaw.Grasshopper.Enums.ExportFormat.Csv,dir,true,null,null,null,null,false})!;
            Check(files.Count==6&&File.ReadAllText(Path.Combine(dir,"h5050-six-state-report.csv")).TrimStart('\uFEFF')==H5050ProductionReporting.StateCsv(br),"REF13D CSV export contains source-scope report");
            var reportPath=Path.Combine(dir,"report.json");
            _=export.Invoke(null,new object?[]{blocked,IVANCALC.Eaw.Grasshopper.Enums.ExportFormat.PdfReportData,reportPath,true,null,null,null,null,false});
            using var json=JsonDocument.Parse(File.ReadAllText(reportPath));
            Check(json.RootElement.GetProperty("h5050ProductionReport").GetProperty("states").GetArrayLength()==6,"REF13D report data export contains six states");
            var zipPath=Path.Combine(dir,"evidence.zip");
            _=export.Invoke(null,new object?[]{blocked,IVANCALC.Eaw.Grasshopper.Enums.ExportFormat.ZipEvidenceBundle,zipPath,true,null,null,null,null,false});
            using var zip=System.IO.Compression.ZipFile.OpenRead(zipPath);
            Check(zip.GetEntry("h5050-six-state-report.csv") is not null&&zip.GetEntry("h5050-rk-requirement.csv") is not null,"REF13D ZIP report files present");
            var target=Environment.GetEnvironmentVariable("REF13D_EVIDENCE");if(!string.IsNullOrWhiteSpace(target)){Directory.CreateDirectory(target);foreach(var f in Directory.GetFiles(dir))File.Copy(f,Path.Combine(target,Path.GetFileName(f)),true);}
        }finally{Directory.Delete(dir,true);}
        Console.WriteLine($"REF13D FINAL {count}/{count} PASS");
    }
}
