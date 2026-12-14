using System.Reflection;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

internal static class Ref12h3T59Probe
{
    public static void Run(string root,string output)
    {
        var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_EFH_V2","heating-3.json")));
        if(!p.Location.CadastralCommunityNumber.HasValue){var loc=new At2025ClimateDataRepository().FindLocationsByName(p.Location.Municipality).Single(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);p=p with{Location=p.Location with{CadastralCommunityNumber=loc.CadastralCommunityNumber}};}
        var z=p.UseZones.Single();var zid=z.Id.Value;
        var equipment=new H5050T59ApSelection.EquipmentInput(192,153.60000000000002,8,.2,1.11,24,1.11,0,107.52000000000001,20,30.720000000000006,230.40000000000003,65,.046592,"AP output-derived witness, original T59-AP complete audit; not physical rating");
        var sel=new H5050T59ApSelection(z.Id,"AP project 2289 declared local compatibility convention",equipment,-13.4);
        var snapshot=new BuildingModelSnapshot{ModelId="REF12H3-PORT",IsValid=true,
            Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=z.ConditionedGrossVolumeCubicMetres,ZoneIds=new[]{zid}}},
            Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{zid}}},
            Zones=new[]{new ZoneRecord{ZoneId=zid,BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,ExternalKey=z.Name,VolumeM3=z.ConditionedGrossVolumeCubicMetres,FloorAreaM2=z.ConditionedGrossFloorAreaSquareMetres}},
            Boundaries=new[]{new BoundaryRecord{BoundaryId="PORT-ONLY",BuildingId="B",StoreyId="S",ZoneId=zid,GeometryRevision="BG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}}};
        var manager=new ZoneManagerComponent();
        EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,snapshot);manager.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
        void Edit(string name,params object[] values)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,values);
        _=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","NOT_INSTALLED");Edit("SetSystemService","Ventilation","NATURAL");_=Solve();
        var contract=T59AuthoringRuntime.Serialize(sel);var fields=EquipmentFieldEditor.Read(contract);contract=EquipmentFieldEditor.Apply(contract,fields.ToDictionary(f=>f.Path,f=>f.Value));
        Edit("SetInstalledMonthlyEquipment",contract);var plan=Solve();
        if(plan.InstalledT59ApSelection!=sel||plan.InstalledPhysicalSelection is not null)throw new Exception("Zone Manager source not preserved");
        var model=new EawModel("T59 fixture","REF12H3-model",false){CoreProject=p,ClimateBasis=ClimateBasis.Reference,AuthoringRoute="AT_NORMATIVE",ThermalBridgeMethod=ThermalBridgeCalculationMethod.TemporaryPercentageDefault};
        model=model with{RegulatoryPartitions=new[]{new EawRegulatoryPartition("REF12H3","Residential",p.RegulatoryContext.BuildingCategory,new[]{zid},p,model.OpaqueSolarInputs,model.LightingDefinitions,model.HeatingDhwDefinitions,model.RltDefinitions,model.CoolingDefinitions)}};
        var bound=T59AuthoringRuntime.Bind(model,plan);
        var daCalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(bound)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(daCalc);
        var result=(daCalc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        if(result is not {Status:"Partial",Scenarios.Count:2,T59ApCompatibility:{},T59CarrierOwnership:{Count:2}}||result.IsComplete||result.SourceClosure.IsClosed||result.Scenarios.Any(s=>s.AutomaticCompliance||s.IsComplete||s.CarrierLedger.Count!=0||s.RequirementChecks.Count!=0||s.Metrics.Count!=1||!s.Metrics.ContainsKey("HEB")))throw new Exception("GH T59 partial result invalid: "+daCalc.Data.GetValueOrDefault(1)+" "+string.Join(";",result?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
        var receipt=result.T59ApCompatibility;var carrier=result.T59CarrierOwnership;
        foreach(var c in carrier)foreach(var m in c.Months){if(m.IsComplete||m.HydrogenImport.HasValue||m.GrossChpElectricity.HasValue||Math.Abs(m.CompatibilityHeb-m.BackupGasCandidate-m.DhwElectricity-m.AuxiliaryElectricity-m.UnallocatedCompatibilityHeating)>1e-8)throw new Exception("carrier ownership invalid");}
        var cached=EnergyAssessmentWorker.Execute(bound,allowInstalledMigration:true);if(!cached.WasCacheHit||cached.Result.Data?.T59ApCompatibility is null)throw new Exception("T59 cache miss");
        int rejected=0;void Reject(Action a){try{a();}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or JsonException){rejected++;return;}throw new Exception("invalid T59 accepted");}
        Reject(()=>T59AuthoringRuntime.Parse(contract.Replace("\"chpShare\": 0.2","\"chpShare\": 1.2")));
        Reject(()=>T59AuthoringRuntime.Attach(plan,sel));
        Reject(()=>T59AuthoringRuntime.Bind(model with{HeatingDhwDefinitions=new[]{T59AuthoringRuntime.Definition(sel)}},plan));
        Reject(()=>T59AuthoringRuntime.RequireModel(bound with{RegulatoryPartitions=new[]{bound.RegulatoryPartitions.Single() with{HeatingDhwDefinitions=Array.Empty<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingDhwDefinition>()}}}));
        Reject(()=>T59AuthoringRuntime.Parse(contract.Replace("\"chpShare\": 0.2","\"chpShare\": 0.2, \"chpShare\": 0.2")));
        Reject(()=>T59AuthoringRuntime.Parse(contract.Replace("\"backupPumpAreaSquareMetres\": 0,", "")));
        var changed=bound with{InstalledT59ApSelection=sel with{Equipment=equipment with{ApWitnessAuxiliaryPowerKilowatts=null,ApWitnessSource=null}}};
        var other=EnergyAssessmentWorker.Execute(changed,allowInstalledMigration:true);if(other.WasCacheHit||other.Result.Data?.T59ApCompatibility?.Actual.SelectMany(c=>c.Months).Any(m=>m.WitnessHeb.HasValue)!=false)throw new Exception("T59 cache or no-witness isolation invalid");
        var apSel=sel with{ApReportedGasAccountingSource="AP project 2289 EAW carrier records GAS/STROM, AnlageArt 1/3; REF11P recovered carrier.json"};
        Edit("SetInstalledMonthlyEquipment",T59AuthoringRuntime.Serialize(apSel));var apBound=T59AuthoringRuntime.Bind(model,Solve());
        var apRun=EnergyAssessmentWorker.Execute(apBound,allowInstalledMigration:true);var apResult=apRun.Result.Data;
        if(apResult is not {Status:"Partial",Scenarios.Count:2,T59ApCompatibility.ApReportedAccounting:{Count:2}}||apResult.IsComplete||apResult.SourceClosure.IsClosed||apResult.Scenarios.Any(a=>a.IsComplete||a.AutomaticCompliance||a.CarrierLedger.Count!=4||!a.Metrics.ContainsKey("EEB")||a.RequirementChecks.Count!=0))throw new Exception("AP reporting settlement missing or over-admitted: "+string.Join(";",apResult?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
        var ordinaryActual=apResult.SixStateProduction!.GetEngineeringActual();
        if(ordinaryActual.Count!=2||ordinaryActual.Any(x=>x.Authority!=H5050SixStateProductionReceipt.ActualAuthority.ApReporting||x.Energy.IsComplete||
            !x.Energy.FinalEnergyDemand.ToArray().SequenceEqual(apResult.Scenarios.Single(y=>y.CoreScenario==x.Scenario).Metrics["EEB"].Values)))throw new Exception("REF13A common AP engineering Actual projection failed");
        var req=new EawCalculationRequest(p,ClimateBasis.Reference,null,null,null,bound.HeatingDhwDefinitions,EawCalculationPolicies.Production(model.ThermalBridgeMethod))
            {InstalledT59ApSelection=apSel,InstalledCatalogInputs=new H5056InstalledCatalogInputs("Competing test owner",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,null)};
        bool exclusive=false;try{_=new At2025EawCalculationOrchestrator().Calculate(req);}catch(InvalidOperationException ex) when(ex.Message.Contains("REF13A: competing installed plant authorities")){exclusive=true;}
        if(!exclusive)throw new Exception("REF13A competing request owners not rejected");
        Console.WriteLine("REF13A T59: common AP Actual RK/SK and competing-owner rejection PASS");
        Reject(()=>T59AuthoringRuntime.Serialize(apSel with{Equipment=equipment with{ApWitnessAuxiliaryPowerKilowatts=null,ApWitnessSource=null}}));
        var explicitPhysical=new H5050T59ActualPhysicalGeneration("H38 GH declared engineering equipment", "H38 GH declared monthly CHP-first controller",
            new("actual-cell","Table68 rating; standby and auxiliary declared for integration test",1.6,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.6),null,1.11,.025,.04),
            new("actual-backup","AP 2289 actual boiler; ambient 20 declared",24,1.11,.903802112417116,.853802112417116,.018,20,.164),true,"actual-distribution","actual-electric-dhw",.055673600000000004)
            {MonthlyCarrierSettlementSource="GH engineering test: H5056 section 16 monthly no-storage"};
        var physicalSel=apSel with{ActualPhysicalGeneration=explicitPhysical};
        var physicalText=T59AuthoringRuntime.Serialize(physicalSel);
        var physicalFields=EquipmentFieldEditor.Read(physicalText);physicalText=EquipmentFieldEditor.Apply(physicalText,physicalFields.ToDictionary(f=>f.Path,f=>f.Value));
        Edit("SetInstalledMonthlyEquipment",physicalText);var physicalBound=T59AuthoringRuntime.Bind(model,Solve());
        var physicalRun=EnergyAssessmentWorker.Execute(physicalBound,allowInstalledMigration:true);var physicalResult=physicalRun.Result.Data;
        if(physicalRun.WasCacheHit||physicalResult is not {Status:"Partial",Scenarios.Count:2,T59ApCompatibility.ActualPhysicalGeneration:{Count:2}}||physicalResult.IsComplete||physicalResult.SourceClosure.IsClosed||physicalResult.Scenarios.Any(a=>a.IsComplete||a.AutomaticCompliance)||JsonSerializer.Serialize(physicalResult.T59ApCompatibility.ApReportedAccounting)!=JsonSerializer.Serialize(apResult.T59ApCompatibility.ApReportedAccounting))throw new Exception("REF12H38 GH settlement isolation");
        var physicalClimates=physicalResult.T59ApCompatibility.ActualPhysicalGeneration!;
        if(physicalClimates.Any(c=>c.MonthlyCarrierSettlement is not {} a||a.Months.Count!=12||!a.MonthlyCarrierArithmeticClosed||a.StatutoryAdmission||a.CandidateIndicators.IsComplete))throw new Exception("REF12H38 GH monthly candidate propagation");
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref12h38-zone-actual-carriers.json"),JsonSerializer.Serialize(physicalClimates,new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(output,"t59-actual-monthly-carrier-equipment.json"),physicalText);
        Console.WriteLine("REF12H38 Zone Manager: explicit monthly carrier candidate propagated in both climates, historical AP and statutory boundary unchanged.");
        var sixPath=Path.Combine(root,"validation","REF12H39","t59-six-candidate-equipment.json");
        if(File.Exists(sixPath))
        {
            var sixSel=T59AuthoringRuntime.Parse(File.ReadAllText(sixPath));
            var sixText=T59AuthoringRuntime.Serialize(sixSel);var sixFields=EquipmentFieldEditor.Read(sixText);sixText=EquipmentFieldEditor.Apply(sixText,sixFields.ToDictionary(f=>f.Path,f=>f.Value));
            Edit("SetInstalledMonthlyEquipment",sixText);var sixBound=T59AuthoringRuntime.Bind(model,Solve());
            var sixRun=EnergyAssessmentWorker.Execute(sixBound,allowInstalledMigration:true);var sixResult=sixRun.Result.Data;
            if(sixRun.WasCacheHit||sixResult is not {Status:"Partial",Scenarios.Count:2,SixStateProduction:{States.Count:6},T59ApCompatibility.ReferenceComponents:{Count:2}}||sixResult.IsComplete||sixResult.SourceClosure.IsClosed||sixResult.Scenarios.Any(a=>a.IsComplete||a.AutomaticCompliance)||sixResult.SixStateProduction.AllSixSourceClosed||sixResult.SixStateProduction.States.Any(a=>a.PhysicalCandidate is null||a.PublishedEnergy is not null)||JsonSerializer.Serialize(sixResult.T59ApCompatibility.ApReportedAccounting)!=JsonSerializer.Serialize(apResult.T59ApCompatibility.ApReportedAccounting))throw new Exception("REF12H39 GH six-state isolation");
            var sixLedgers=sixResult.T59ApCompatibility.ActualPhysicalGeneration!.Select(c=>c.MonthlyCarrierSettlement!).Concat(sixResult.T59ApCompatibility.ReferenceComponents!.SelectMany(x=>x.Climates).Select(c=>c.MonthlyCarrierSettlement!)).ToArray();
            if(sixLedgers.Length!=6||sixLedgers.Any(c=>c is null||c.Months.Count!=12||!c.MonthlyHeatCoverageComplete||c.StatutoryAdmission))throw new Exception("REF12H39 GH six-state carrier propagation");
            Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref12h39-zone-six-candidates.json"),JsonSerializer.Serialize(sixResult.SixStateProduction,new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine("REF12H39 Zone Manager: six distinct physical carrier candidates, 72 monthly balances, typed six-state result, legacy AP unchanged.");
        }
        var componentPath=Path.Combine(root,"validation","REF12H4","t59-reference-component-equipment.json");
        if(File.Exists(componentPath)){
            var componentSel=T59AuthoringRuntime.Parse(File.ReadAllText(componentPath));
            var componentContract=T59AuthoringRuntime.Serialize(componentSel);
            Edit("SetInstalledMonthlyEquipment",componentContract);var componentPlan=Solve();
            var componentBound=T59AuthoringRuntime.Bind(model,componentPlan);
            var componentRun=EnergyAssessmentWorker.Execute(componentBound,allowInstalledMigration:true);var componentResult=componentRun.Result.Data;
            if(componentRun.WasCacheHit||componentResult is not {Status:"Partial",Scenarios.Count:2,T59ApCompatibility.ReferenceComponents:{Count:1}}||componentResult.IsComplete||componentResult.SourceClosure.IsClosed||componentResult.T59ApCompatibility.ReferenceComponents!.Single().Climates.SelectMany(x=>x.Months).Any(m=>m.DriveCandidate.HasValue)||JsonSerializer.Serialize(componentResult.T59ApCompatibility.ApReportedAccounting)!=JsonSerializer.Serialize(apResult.T59ApCompatibility.ApReportedAccounting))throw new Exception("REF12H4 GH component propagation or AP isolation failed");
            Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref12h4-zone-reference.json"),JsonSerializer.Serialize(componentResult.T59ApCompatibility.ReferenceComponents,new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine("REF12H4 Zone Manager reference component: separate owner, 24 monthly heat balances, no unsupported HP conversion, Actual AP unchanged.");
        }
        var lt16Path=Path.Combine(root,"validation","REF12H5","t59-lt16-equipment.json");
        if(File.Exists(lt16Path)){
            var lt16=T59AuthoringRuntime.Parse(File.ReadAllText(lt16Path));
            var text=T59AuthoringRuntime.Serialize(lt16);
            var ltFields=EquipmentFieldEditor.Read(text);text=EquipmentFieldEditor.Apply(text,ltFields.ToDictionary(f=>f.Path,f=>f.Value));
            Edit("SetInstalledMonthlyEquipment",text);var ltBound=T59AuthoringRuntime.Bind(model,Solve());
            var ltRun=EnergyAssessmentWorker.Execute(ltBound,allowInstalledMigration:true);var ltResult=ltRun.Result.Data;
            if(ltRun.WasCacheHit||ltResult is not {Status:"Partial",Scenarios.Count:2,T59ApCompatibility.ReferenceComponents:{Count:1}}||ltResult.IsComplete||ltResult.SourceClosure.IsClosed||JsonSerializer.Serialize(ltResult.T59ApCompatibility.ApReportedAccounting)!=JsonSerializer.Serialize(apResult.T59ApCompatibility.ApReportedAccounting))throw new Exception("REF12H5 GH isolation failed");
            var cc=ltResult.T59ApCompatibility.ReferenceComponents!.Single();
            if(cc.Climates.Count!=2||cc.Climates.Any(c=>c.Heating?.Months.Count!=12||c.Months.Any(m=>m.DriveCandidate.HasValue||!m.StorageChargingAuxiliary.HasValue)))throw new Exception("REF12H5 GH incomplete thermal/auxiliary binding");
            Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref12h5-zone-reference.json"),JsonSerializer.Serialize(cc,new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine("REF12H5 Zone Manager: independent LT16 heating and charging auxiliary, no unsupported HP conversion, Actual AP unchanged.");
            var plant=lt16.ReferencePlantCandidates!.Single();
            var power=plant.ChpBaseRatingKw*plant.ChpShare;
            var full=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpSourceSemantics.Table68FuelCellFullLoad(power);
            var physical=new H5050T59ReferenceGeneration("Synthetic GH generator authority","Synthetic CHP-first monthly controller",IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyCarrier.Hydrogen,
                new(plant.HeatingOwnerId,"Synthetic GH physical CHP rating",power,full,null,1.18,.025,.04),new(plant.HeatingOwnerId+"-backup","Synthetic GH gas backup",6,1.11,1.01,1.077,.007,20,.045),true);
            var generationSel=lt16 with{ReferencePlantCandidates=new[]{plant with{PhysicalGeneration=physical}}};
            var genText=T59AuthoringRuntime.Serialize(generationSel);var genFields=EquipmentFieldEditor.Read(genText);genText=EquipmentFieldEditor.Apply(genText,genFields.ToDictionary(f=>f.Path,f=>f.Value));
            Edit("SetInstalledMonthlyEquipment",genText);var genBound=T59AuthoringRuntime.Bind(model,Solve());
            var genRun=EnergyAssessmentWorker.Execute(genBound,allowInstalledMigration:true);var genResult=genRun.Result.Data;
            if(genRun.WasCacheHit||genResult is not {Status:"Partial",Scenarios.Count:2,T59ApCompatibility.ReferenceComponents:{Count:1}}||genResult.IsComplete||genResult.SourceClosure.IsClosed||JsonSerializer.Serialize(genResult.T59ApCompatibility.ApReportedAccounting)!=JsonSerializer.Serialize(apResult.T59ApCompatibility.ApReportedAccounting))throw new Exception("REF12H6 GH isolation failed");
            var gen=genResult.T59ApCompatibility.ReferenceComponents!.Single();
            if(gen.Climates.Count!=2||gen.Climates.Any(c=>c.Generation is null||!c.Generation.MonthlyHeatCoverageComplete||c.Generation.Months.Any(m=>Math.Abs(m.HeatBalanceResidual)>1e-8||Math.Abs(m.Chp.BalanceResidual)>1e-8)||c.Months.Any(m=>m.DriveCandidate.HasValue)))throw new Exception("REF12H6 GH independent generation binding");
            int originalRejected=rejected;
            Reject(()=>T59AuthoringRuntime.Serialize(generationSel with{ReferencePlantCandidates=new[]{plant with{PhysicalGeneration=physical with{Backup=physical.Backup! with{ThermalRatingKw=0}}}}}));
            rejected=originalRejected;
            File.WriteAllText(Path.Combine(output,"ref12h6-zone-generation.json"),JsonSerializer.Serialize(gen,new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(Path.Combine(output,"t59-reference-physical-generation-equipment.json"),genText);
            Console.WriteLine("REF12H6 Zone Manager: 24 monthly CHP/backup balances, preserved AP Actual, no HP drive without classes or statutory admission.");
        }
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref12h3-ap-accounting.json"),JsonSerializer.Serialize(apResult.T59ApCompatibility.ApReportedAccounting,new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(output,"t59-ap-accounting-equipment.json"),T59AuthoringRuntime.Serialize(apSel));
File.WriteAllText(Path.Combine(output,"ref12h3-zone.json"),JsonSerializer.Serialize(new{Receipt=receipt,Carrier=carrier,Fields=fields.Count,Rejected=rejected,Annual=receipt.Actual.Select(c=>new{c.Basis,HEB=c.Months.Sum(m=>m.WitnessHeb??m.CandidateHeb)}),Cache=true,NoWitnessIsolated=true},new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(output,"t59-equipment.json"),contract);
        Console.WriteLine($"REF12H3 Zone Manager saved authoring, field roundtrip {fields.Count}, binding, Calculate, 24 carrier rows, cache, {rejected} rejections PASS");
    }
}
