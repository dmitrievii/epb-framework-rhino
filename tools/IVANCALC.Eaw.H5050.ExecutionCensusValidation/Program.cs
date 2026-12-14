#if REF9S_GH
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
#endif
using IVANCALC.Eaw.Core.Calculation;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

const string release = "WP23-R7H6-E5D3";
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root,"artifacts","phase3.31-3.33-renewables-fuel-cell","full-census");
Directory.CreateDirectory(outDir);
var oraclePath = Path.Combine(root,"validation","AT2025_IMMUTABLE_ORACLE","H5050_2_2025","oracle.json");
using var oracle = JsonDocument.Parse(File.ReadAllText(oraclePath));
var resultSets = oracle.RootElement.GetProperty("resultSets").EnumerateArray().ToDictionary(x=>x.GetProperty("combination").GetString()!,x=>x.Clone(),StringComparer.Ordinal);
var historical = args.Contains("--oracle-2025", StringComparer.Ordinal);
var oracleEdition = historical ? "2025-10-15" : "2026-11-01";
if (!historical)
{
    using var correction=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","H5050_2_2026","corrigendum.json")));
    var c=correction.RootElement;
    var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(oraclePath))).ToLowerInvariant();
    if(hash!=c.GetProperty("baseOracleSha256").GetString() || c.GetProperty("table").GetInt32()!=126 || c.GetProperty("quantity").GetString()!="EEBRK" || c.GetProperty("combination").GetString()!="35-with-storage-and-solar-mandate" || c.GetProperty("oldValue").GetDouble()!=22.77 || c.GetProperty("newValue").GetDouble()!=21.35 || !c.GetProperty("validationOnly").GetBoolean()) throw new InvalidOperationException("E5D3 incorrect corrigendum or base fingerprint");
    var key="35-with-storage-and-solar-mandate";
    var edited=System.Text.Json.Nodes.JsonNode.Parse(resultSets[key].GetRawText())!;
    var cert=edited["tables"]!["certificate"]!;
    if(cert["tableNumber"]!.GetValue<int>()!=126) throw new InvalidOperationException("Wrong certificate table");
    var cell=cert["metrics"]!.AsArray().Single(m=>m!["quantity"]!.GetValue<string>()=="EEBRK")!;
    if(cell["value"]!.GetValue<double>()!=22.77) throw new InvalidOperationException("Stale correction target");
    cell["value"]=21.35;
    using var revised=JsonDocument.Parse(edited.ToJsonString());resultSets[key]=revised.RootElement.Clone();
}
Console.WriteLine($"VALIDATION_ORACLE | H5050-2:{oracleEdition}");
var cases = BuildCases();
if(args.Contains("--ref12h38-t59",StringComparer.Ordinal)||args.Contains("--ref12h37-t59",StringComparer.Ordinal)||args.Contains("--ref12h4-t59",StringComparer.Ordinal)||args.Contains("--ref12h5-t59",StringComparer.Ordinal)||args.Contains("--ref12h6-t59",StringComparer.Ordinal))
{
    var c=cases.Single(x=>x.Id=="fuel-cell");var p=LoadProject(root,c.Fixture);var z=p.UseZones.Single();
    var d=new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.EfhHydrogenFuelCell,"T59 AP physical compatibility test");
    var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var equipment=new H5050T59ApSelection.EquipmentInput(192,153.60000000000002,8,.2,1.11,24,1.11,0,107.52000000000001,20,30.720000000000006,230.40000000000003,65,.046592,"AP output-derived witness, original T59-AP complete audit; not physical rating");
    var sel=new H5050T59ApSelection(z.Id,"AP project 2289 declared local compatibility convention",equipment,-13.4){ApReportedGasAccountingSource="AP project 2289 EAW carrier records GAS/STROM, AnlageArt 1/3; REF11P recovered carrier.json"};
    // Independently recovered physical topology, no annual AP output used as an input.
    var row=new H5056DhwLossInput(H5056DhwFittingType.TwoHandle,H5056DhwAccountingType.Individual,H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,false,H5056DhwBranchMaterial.Plastic,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,H5056DhwStorageType.IndirectHeatPumpPost1994,false,false,true,H5056PipeLocation.Unconditioned,1,null,true,false,"AP 2289/2760 DHW reference record (state not assigned)") {DistributionLengthMetres=8.9968,RiserLengthMetres=7.68,BranchLengthMetres=30.72,StorageVolumeLitres=384};
    var data=JsonSerializer.Deserialize<Dictionary<string,double[][]>>(File.ReadAllText(Path.Combine(root,"validation","REF7C","comparison_climate.json")))!;
    var plant=new H5050T59ReferencePlantCandidate("AP 2289/2760 equipment records AnlageArt 2; state not assigned","Unassigned","reference-cell","reference-dhw-hp",6.17523916027345,.2,55,45,14.8728,15.36,107.52,2.32603158007471,row,H5056HeatPumpConstructionPeriod.From2023To2024,H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration,
        new H5056ComparisonClimateClasses("REF7C archived hourly RK classes, independent T59 provenance unconfirmed",data["RK"],ClimateBasis.Reference),new H5056ComparisonClimateClasses("REF7C archived hourly SK classes, independent T59 provenance unconfirmed",data["SK"],ClimateBasis.Site));
    var rating=H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.2);
    var generator=new H5056ChpPhysicalDispatch.Equipment("test-hydrogen-cell","Synthetic integration only",1.2,rating,null,1.18,.025,.04);
    H5050InstalledChpSelection.ClimateSchedule Schedule(ClimateBasis basis,double hours)=>new(basis,2025,"Synthetic controller "+basis,Enumerable.Range(1,12).Select(m=>new H5056ChpPhysicalDispatch.Schedule(24*DateTime.DaysInMonth(2025,m),hours,0,10,1.2*hours*.8,1.2*hours*.2,0)).ToArray());
    var chp=new H5050InstalledChpSelection(z.Id,"Synthetic distinct physical schedule, not AP measurement",generator,Schedule(ClimateBasis.Reference,100),Schedule(ClimateBasis.Site,130));
    var solver=new At2025EawCalculationOrchestrator();var baseline=solver.Calculate(request with {InstalledT59ApSelection=sel});
    if(args.Contains("--ref12h38-t59",StringComparer.Ordinal)||args.Contains("--ref12h37-t59",StringComparer.Ordinal)){
        var physical=new H5050T59ActualPhysicalGeneration("Synthetic explicit equipment integration", "Synthetic CHP-first monthly controller",new("actual-cell","Synthetic Table68 efficiency",1.6,H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.6),null,1.11,.025,.04),new("actual-backup","Synthetic backup rating",24,1.11,1.01,1.077,.007,20,.045),true,"actual-distribution","actual-electric-dhw",.03);
        EawOrchestrationResult RunActual(H5050T59ActualPhysicalGeneration gen,ClimateBasis basis=ClimateBasis.Reference)=>solver.Calculate(request with {ClimateBasis=basis,InstalledT59ApSelection=sel with {ActualPhysicalGeneration=gen}});
        var r=RunActual(physical);var rc=r.InstalledT59ApCompatibility!;var b=baseline.InstalledT59ApCompatibility!;
        if(JsonSerializer.Serialize(rc.Actual)!=JsonSerializer.Serialize(b.Actual)||JsonSerializer.Serialize(rc.ApReportedAccounting)!=JsonSerializer.Serialize(b.ApReportedAccounting)||JsonSerializer.Serialize(r.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy)||rc.StatutoryAdmission||rc.WholeBuildingSettlement)throw new Exception("REF12H37 historical or national changes");
        var cl=rc.ActualPhysicalGeneration!;
        if(cl.Count!=2||cl.Any(x=>x.Months.Count!=12||!x.MonthlyHeatCoverageComplete||x.StatutoryAdmission||x.WholeBuildingSettlement))throw new Exception("REF12H37 monthly heat coverage");
        foreach(var m in cl.SelectMany(c=>c.Months))if(Math.Abs(m.Heating.HeatBalanceResidual)>1e-8||Math.Abs(m.Heating.Chp.BalanceResidual)>1e-8||Math.Abs(m.GasHhv-m.Heating.BackupHeat-m.Heating.BackupConversionLoss)>1e-8||m.Heating.BackupRuntimeHours>m.Heating.HeatingHours+1e-8)throw new Exception("REF12H37 balance");
        var missing=RunActual(physical with {Backup=null}).InstalledT59ApCompatibility!.ActualPhysicalGeneration!;
        var shortBackup=RunActual(physical with {Backup=physical.Backup! with {ThermalRatingKw=.1}}).InstalledT59ApCompatibility!.ActualPhysicalGeneration!;
        if(missing.Any(c=>c.MonthlyHeatCoverageComplete||c.Months.Any(m=>m.GasHhv!=0))||shortBackup.Any(c=>c.MonthlyHeatCoverageComplete))throw new Exception("REF12H37 missing load concealed");
        var reverse=RunActual(physical,ClimateBasis.Site).InstalledT59ApCompatibility!.ActualPhysicalGeneration!;
        if(JsonSerializer.Serialize(cl)!=JsonSerializer.Serialize(reverse))throw new Exception("REF12H37 climate order");
        int reject=0;
        void Fail(H5050T59ApSelection bad){try{_=solver.Calculate(request with {InstalledT59ApSelection=bad});}catch(InvalidOperationException){reject++;return;}throw new Exception("REF12H37 accepted invalid physical input");}
        var explicitInput=sel with {ActualPhysicalGeneration=physical};
        Fail(explicitInput with {SeparatePhysicalChp=chp});
        Fail(explicitInput with {ActualPhysicalGeneration=physical with {SourceId=sel.SourceId}});
        Fail(explicitInput with {ActualPhysicalGeneration=physical with {Chp=physical.Chp with {NominalThermalKilowatts=2}}});
        Fail(explicitInput with {ActualPhysicalGeneration=physical with {DhwOwnerId=physical.Chp.GeneratorId}});
        if(args.Contains("--ref12h38-t59",StringComparer.Ordinal)){
            var declared=physical with {MonthlyCarrierSettlementSource="Engineering test: explicit no-storage monthly H5056 section 16 allocation",Backup=physical.Backup! with {SourceId="AP 2289 actual boiler 0x2120e500; ambient 20 declared",Eta100=.903802112417116,Eta30=.853802112417116,TestStandbyFraction=.018,AuxiliaryKw=.164},DistributionPumpKilowatts=.055673600000000004};
            var whole=RunActual(declared);var w=whole.InstalledT59ApCompatibility!;
            var t59Inventory=whole.SixStateProduction;
            if(t59Inventory.States.Count!=6 || t59Inventory.States.Count(x=>x.PhysicalCandidate is not null)!=2 || t59Inventory.States.Any(x=>x.PublishedEnergy is not null)||t59Inventory.AllSixSourceClosed)throw new Exception("H39 T59 physical candidate promoted");
            File.WriteAllText(Path.Combine(outDir,"ref12h39-t59-actual-inventory.json"),JsonSerializer.Serialize(t59Inventory,new JsonSerializerOptions{WriteIndented=true}));
            var settlements=w.ActualPhysicalGeneration!.Select(x=>x.MonthlyCarrierSettlement!).ToArray();
            if(settlements.Length!=2||settlements.Any(x=>x is null||!x.MonthlyHeatCoverageComplete||!x.MonthlyCarrierArithmeticClosed||x.StatutoryAdmission||x.HourlyCoincidenceVerified||x.CandidateIndicators.IsComplete))throw new Exception("REF12H38 settlement boundary");
            foreach(var m in settlements.SelectMany(x=>x.Months))if(Math.Abs(m.ElectricityBalanceResidual)>1e-8||m.MonthlyGridImport<0||m.MonthlyGridExport<0||m.MonthlyGridImport>m.GridImportUpperBound+1e-8||m.MonthlyGridExport>m.GridExportUpperBound+1e-8)throw new Exception("REF12H38 bus identity");
            if(JsonSerializer.Serialize(w.Actual)!=JsonSerializer.Serialize(b.Actual)||JsonSerializer.Serialize(w.ApReportedAccounting)!=JsonSerializer.Serialize(b.ApReportedAccounting)||JsonSerializer.Serialize(whole.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy))throw new Exception("REF12H38 historical/national changed");
            var rev=RunActual(declared,ClimateBasis.Site).InstalledT59ApCompatibility!.ActualPhysicalGeneration!;
            if(JsonSerializer.Serialize(w.ActualPhysicalGeneration)!=JsonSerializer.Serialize(rev))throw new Exception("REF12H38 climate order");
            var deficit=RunActual(declared with {Backup=null}).InstalledT59ApCompatibility!.ActualPhysicalGeneration!;
            if(deficit.Any(x=>x.MonthlyCarrierSettlement is not {} a||a.MonthlyHeatCoverageComplete||a.CandidateIndicators.IsComplete||a.Months.Any(m=>m.GasHhv!=0)))throw new Exception("REF12H38 deficit concealed");
            Fail(sel with {ActualPhysicalGeneration=declared with {MonthlyCarrierSettlementSource=sel.SourceId}});
            Fail(sel with {ActualPhysicalGeneration=declared with {MonthlyCarrierSettlementSource=" "}});
            File.WriteAllText(Path.Combine(outDir,"ref12h38-t59.json"),JsonSerializer.Serialize(new{Receipt=w,MissingBackup=deficit,HistoricalUnchanged=true,NationalUnchanged=true,ReverseParity=true,InputAuthority="Mixed AP equipment and explicit synthetic CHP/controller assumptions; not AP parity",Rejected=reject},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine("REF12H38 PASS: 24 monthly carrier ledgers, 24 missing-backup months, 6 invalid inputs rejected; no statutory admission.");
        }
        File.WriteAllText(Path.Combine(outDir,"ref12h37-t59.json"),JsonSerializer.Serialize(new{Receipt=rc,MissingBackup=missing,UndersizedBackup=shortBackup,ActualUnchanged=true,NationalUnchanged=true,ReverseParity=true,PhysicalInputsSynthetic=true,Rejected=reject},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("REF12H37 T59 PASS: 24 monthly physical balances, 48 missing/undersized backup months, 4 invalid inputs rejected, AP and national unchanged; synthetic equipment/controller, no statutory admission.");
        return;
    }
    var input=sel with {ReferencePlantCandidates=new[]{plant},SeparatePhysicalChp=chp};
    var run=solver.Calculate(request with {InstalledT59ApSelection=input});var receipt=run.InstalledT59ApCompatibility!;var previous=baseline.InstalledT59ApCompatibility!;
    if(JsonSerializer.Serialize(receipt.Actual)!=JsonSerializer.Serialize(previous.Actual)||JsonSerializer.Serialize(receipt.ApReportedAccounting)!=JsonSerializer.Serialize(previous.ApReportedAccounting)||JsonSerializer.Serialize(run.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy))throw new Exception("REF12H4 changed actual reporting/national ledger");
    var components=receipt.ReferenceComponents!.Single();if(components.CompleteHeatingBalance||components.CompleteCarrierSettlement||components.StatutoryAdmission||components.Climates.Count!=2||receipt.CompleteSixStateSettlement||receipt.StatutoryAdmission)throw new Exception("REF12H4 invalid admission");
    foreach(var m in components.Climates.SelectMany(x=>x.Months)){
        if(Math.Abs(m.RequiredBeforeAuxiliary-m.Useful-m.Emission-m.Distribution-m.Storage)>1e-8)throw new Exception("REF12H4 DHW heat allocation");
        if(m.DriveCandidate.HasValue && Math.Abs(m.DriveCandidate.Value+m.EnvironmentalCandidate!.Value-m.RequiredBeforeAuxiliary)>1e-8)throw new Exception("REF12H4 HP allocation");
    }
    if(receipt.SeparatePhysicalChp!.Climates.SelectMany(x=>x.Months).Any(m=>Math.Abs(m.Physical.BalanceResidual)>1e-8)||receipt.Actual.SelectMany(x=>x.Months).Any(m=>m.HydrogenImport.HasValue||m.ChpGeneratedElectricity.HasValue))throw new Exception("REF12H4 carrier separation");
    int rejected=0;
    void Reject(H5050T59ApSelection bad,string label){try{_=solver.Calculate(request with {InstalledT59ApSelection=bad});}catch(InvalidOperationException){rejected++;Console.WriteLine("REF12H4 reject "+label);return;}throw new Exception("REF12H4 accepted "+label);}
    Reject(input with {ReferencePlantCandidates=new[]{plant,plant}},"duplicate state/owners");
    Reject(input with {ReferencePlantCandidates=new[]{plant with {DhwOwnerId=plant.HeatingOwnerId}}},"shared owner");
    Reject(input with {ReferencePlantCandidates=new[]{plant with {SiteClasses=null}}},"missing climate classes");
    Reject(input with {ReferencePlantCandidates=new[]{plant with {DhwLossInput=row with {StorageVolumeLitres=null}}}},"missing storage volume");
    Reject(input with {ReferencePlantCandidates=new[]{plant with {ReferenceClasses=plant.SiteClasses}}},"wrong climate");
    var result=new {Receipt=receipt,ActualUnchanged=true,NationalUnchanged=true,Rejected=rejected,IndependentReferenceCandidate=true,PhysicalScheduleSynthetic=true};
    File.WriteAllText(Path.Combine(outDir,"ref12h4-t59.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"REF12H4 PASS: 24 DHW heat balances, {components.Climates.SelectMany(x=>x.Months).Count(x=>x.DriveCandidate.HasValue)} HP candidate conversions, 24 separate CHP balances, {rejected} rejections. No six-state admission.");
    if(args.Contains("--ref12h5-t59",StringComparer.Ordinal)||args.Contains("--ref12h6-t59",StringComparer.Ordinal)){
        // LT16 annual joins support this candidate assignment; not a claim that the active AP index is decoded.
        var zul=plant with {StateAuthority="Zul",ReferenceHeatingNetwork=H5050T59ReferencePlantCandidate.HeatingNetworkAuthority.OibPre2025Radiator,SourceId="AP LT16 recovered reference topology; candidate Zul assignment",AllowableBenchmark=H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,DhwChargingRatingKw=plant.ChpBaseRatingKw,ConversionAuthority=H5050T59ReferencePlantCandidate.DhwConversionAuthority.OibReferenceNoDhwModulationCredit};
        var zrun=solver.Calculate(request with {InstalledT59ApSelection=sel with {ReferencePlantCandidates=new[]{zul}}});
        var zr=zrun.InstalledT59ApCompatibility??throw new Exception("REF12H5 missing receipt");
        var zc=zr.ReferenceComponents!.Single();
        var hr=zc.Climates[0].Heating!;var hs=zc.Climates[1].Heating!;
        if(hr.TransmissionWK!=hs.TransmissionWK || hr.Months.Count!=12||hs.Months.Count!=12||hr.VentilationWK!=hs.VentilationWK||hr.StateAuthority!="Zul")throw new Exception("REF12H5 LT16 RK/SK ownership");
        if(zc.Climates.SelectMany(x=>x.Months).Any(x=>!x.StorageChargingAuxiliary.HasValue||x.StorageChargingAuxiliary<0))throw new Exception("REF12H5 auxiliary missing");
        if(JsonSerializer.Serialize(zr.Actual)!=JsonSerializer.Serialize(previous.Actual)||JsonSerializer.Serialize(zr.ApReportedAccounting)!=JsonSerializer.Serialize(previous.ApReportedAccounting)||JsonSerializer.Serialize(zrun.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy)||zr.CompleteSixStateSettlement||zr.StatutoryAdmission)throw new Exception("REF12H5 changed actual or admitted incomplete state");
        // Separate synthetic Ref input; not evidence of the AP Ref plant.
        var synthetic=plant with {StateAuthority="Ref",ReferenceHeatingNetwork=H5050T59ReferencePlantCandidate.HeatingNetworkAuthority.OibPre2025Radiator,SourceId="Synthetic separately authored Ref network",HeatingOwnerId="synthetic-ref-heating",DhwOwnerId="synthetic-ref-dhw",ChpBaseRatingKw=5.1,HeatingDistributionMetres=12.0,ReferenceClasses=null,SiteClasses=null,DhwChargingRatingKw=5.1};
        var both=solver.Calculate(request with {InstalledT59ApSelection=sel with {ReferencePlantCandidates=new[]{synthetic,zul}}}).InstalledT59ApCompatibility!;
        var rc=both.ReferenceComponents!.Single(x=>x.Plant.StateAuthority=="Ref");
        if(rc.Climates.Any(x=>x.Heating is null||x.Heating.TransmissionWK==hr.TransmissionWK||x.Months.Any(m=>m.DriveCandidate.HasValue)))throw new Exception("REF12H5 independent Ref boundary");
        Reject(input with {ReferencePlantCandidates=new[]{zul with {AllowableBenchmark=null}}},"Zul without benchmark");
        Reject(input with {ReferencePlantCandidates=new[]{synthetic with {AllowableBenchmark=zul.AllowableBenchmark}}},"Ref with Zul benchmark");
        Reject(input with {ReferencePlantCandidates=new[]{zul with {DhwChargingRatingKw=0}}},"invalid charging rating");
        File.WriteAllText(Path.Combine(outDir,"ref12h5-t59.json"),JsonSerializer.Serialize(new{Receipt=zr,SyntheticReference=rc,ActualUnchanged=true,NationalUnchanged=true,Rejected=rejected},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"REF12H5 PASS: independent Zul RK/SK LT={hr.TransmissionWK:R}, LV={hr.VentilationWK:R}; HWB={hr.Months.Sum(x=>x.BuildingHwb):R}/{hs.Months.Sum(x=>x.BuildingHwb):R}; DHW charging={zc.Climates[0].Months.Sum(x=>x.StorageChargingAuxiliary):R}; synthetic Ref separated; no carrier admission.");
        if(args.Contains("--ref12h6-t59",StringComparer.Ordinal)){
            // AP reference record supplies full-load efficiency and nominal share but no physical fuel or backup rating.
            // Synthetic physical declarations exercise the existing CHP and boiler operators; never AP output values.
            H5050T59ReferenceGeneration Generation(H5050T59ReferencePlantCandidate p,double? backup){
                var thermalKw=p.ChpBaseRatingKw*p.ChpShare;
                var full=H5056ChpSourceSemantics.Table68FuelCellFullLoad(thermalKw);
                var e=new H5056ChpPhysicalDispatch.Equipment(p.HeatingOwnerId,"Synthetic full-load physical rating, Table68 efficiency",thermalKw,full,null,1.18,.025,.04);
                var b=backup is double kw?new H5050T59ReferenceGeneration.BackupEquipment(p.HeatingOwnerId+"-backup","Synthetic declared gas backup rating; OIB reference coefficients",kw,1.11,1.01,1.077,.007,20,.045):null;
                return new("Synthetic independent generator contract "+p.StateAuthority,"Synthetic monthly CHP-first full-load controller "+p.StateAuthority,H5050EnergyCarrier.Hydrogen,e,b,true);
            }
            var physicalZul=zul with {PhysicalGeneration=Generation(zul,6),PublishDhwIntervals=true};
            // Same known DHW topology for integration test only, but independent reference equipment/owners and declared climate arrays.
            var physicalRef=synthetic with {ReferenceClasses=new H5056ComparisonClimateClasses("Synthetic independent Ref RK declaration of archived classes",data["RK"].Select(x=>x.ToArray()).ToArray(),ClimateBasis.Reference),SiteClasses=new H5056ComparisonClimateClasses("Synthetic independent Ref SK declaration of archived classes",data["SK"].Select(x=>x.ToArray()).ToArray(),ClimateBasis.Site),ConversionAuthority=H5050T59ReferencePlantCandidate.DhwConversionAuthority.OibReferenceNoDhwModulationCredit,PublishDhwIntervals=true};
            physicalRef=physicalRef with {PhysicalGeneration=Generation(physicalRef,8)};
            var run6=solver.Calculate(request with {InstalledT59ApSelection=sel with {ReferencePlantCandidates=new[]{physicalRef,physicalZul}}});
            var receipt6=run6.InstalledT59ApCompatibility!;
            var t59Inventory=run6.SixStateProduction;
            if(t59Inventory.States.Count(x=>x.Status=="COMPONENTS_ONLY")!=4 || t59Inventory.States.Any(x=>x.PublishedEnergy is not null))throw new Exception("H39 independent T59 component state classification");
            File.WriteAllText(Path.Combine(outDir,"ref12h39-t59-ref-zul-inventory.json"),JsonSerializer.Serialize(t59Inventory,new JsonSerializerOptions{WriteIndented=true}));
            var complete=receipt6.ReferenceComponents!.SelectMany(x=>x.Climates).ToArray();
            if(complete.Length!=4||complete.Any(x=>x.Generation is null||!x.Generation.MonthlyHeatCoverageComplete||x.Generation.StatutoryAdmission))throw new Exception("REF12H6 physical monthly coverage");
            foreach(var cl in complete)foreach(var m in cl.Generation!.Months){
                if(Math.Abs(m.HeatBalanceResidual)>1e-8||Math.Abs(m.Chp.BalanceResidual)>1e-8||Math.Abs(m.BackupGasHhv-m.BackupHeat-m.BackupConversionLoss)>1e-8||m.BackupRuntimeHours>m.HeatingHours+1e-8||m.UnservedHeat>1e-8)throw new Exception("REF12H6 physical energy closure");
            }
            foreach(var m in complete.SelectMany(c=>c.Months)){
                if(m.Intervals is null||Math.Abs(m.Intervals.Sum(i=>i.RequiredHeat)-m.RequiredBeforeAuxiliary)>1e-8||Math.Abs(m.Intervals.Sum(i=>i.Drive)-m.DriveCandidate!.Value)>1e-8||Math.Abs(m.Intervals.Sum(i=>i.EnvironmentalHeat)-m.EnvironmentalCandidate!.Value)>1e-8||m.Intervals.Any(i=>i.RuntimeHours>i.Hours+1e-8))throw new Exception("REF12H6 interval trace closure");
            }
            if(JsonSerializer.Serialize(receipt6.Actual)!=JsonSerializer.Serialize(previous.Actual)||JsonSerializer.Serialize(receipt6.ApReportedAccounting)!=JsonSerializer.Serialize(previous.ApReportedAccounting)||JsonSerializer.Serialize(run6.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy)||receipt6.CompleteSixStateSettlement||receipt6.StatutoryAdmission)throw new Exception("REF12H6 historical results changed or false admission");
            var missing=physicalZul with {PhysicalGeneration=Generation(physicalZul,null)};
            var shortPlant=physicalZul with {PhysicalGeneration=Generation(physicalZul,.1)};
            H5050T59ReferencePlantCandidate.Receipt Execute(H5050T59ReferencePlantCandidate plant)=>solver.Calculate(request with {InstalledT59ApSelection=sel with {ReferencePlantCandidates=new[]{plant}}}).InstalledT59ApCompatibility!.ReferenceComponents!.Single();
            var missingResult=Execute(missing);var shortResult=Execute(shortPlant);
            if(missingResult.Climates.Any(x=>x.Generation!.MonthlyHeatCoverageComplete||x.Generation.Months.Any(m=>m.BackupHeat!=0||m.BackupGasHhv!=0))||shortResult.Climates.Any(x=>x.Generation!.MonthlyHeatCoverageComplete))throw new Exception("REF12H6 missing/undersized backup was concealed");
            foreach(var cl in missingResult.Climates)if(Math.Abs(cl.Generation!.Months.Sum(m=>m.UnservedHeat)-cl.Heating!.Months.Sum(m=>Math.Max(0,m.RequiredHeating-m.ChpAvailableHeatUpperBound)))>1e-8)throw new Exception("REF12H6 uncovered load ownership");
            Reject(input with {ReferencePlantCandidates=new[]{physicalZul with {PhysicalGeneration=physicalZul.PhysicalGeneration! with {Backup=physicalZul.PhysicalGeneration!.Backup! with {ThermalRatingKw=0}}}}},"REF12H6 zero backup rating");
            Reject(input with {ReferencePlantCandidates=new[]{physicalZul with {PhysicalGeneration=physicalZul.PhysicalGeneration! with {Chp=physicalZul.PhysicalGeneration!.Chp with {NominalThermalKilowatts=10}}}}},"REF12H6 CHP rating mismatch");
            Reject(input with {ReferencePlantCandidates=new[]{physicalZul with {PhysicalGeneration=physicalZul.PhysicalGeneration! with {ChpCarrier=H5050EnergyCarrier.Electricity}}}},"REF12H6 invalid fuel");
            Reject(input with {ReferencePlantCandidates=new[]{physicalZul with {PhysicalGeneration=physicalZul.PhysicalGeneration! with {Backup=physicalZul.PhysicalGeneration!.Backup! with {OwnerId=physicalZul.DhwOwnerId}}}}},"REF12H6 backup owner conflict");
            Reject(input with {ReferencePlantCandidates=new[]{physicalRef,physicalZul with {PhysicalGeneration=physicalZul.PhysicalGeneration! with {Backup=physicalZul.PhysicalGeneration!.Backup! with {OwnerId=physicalRef.PhysicalGeneration!.Backup!.OwnerId}}}}},"REF12H6 duplicate cross-state backup owner");
            File.WriteAllText(Path.Combine(outDir,"ref12h6-t59.json"),JsonSerializer.Serialize(new{Receipt=receipt6,MissingBackup=missingResult,UndersizedBackup=shortResult,ActualUnchanged=true,NationalUnchanged=true,PhysicalInputsSynthetic=true,Rejected=rejected},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine("REF12H6 PASS: 48 physical reference monthly balances with adequate declared backup; 48 missing/undersized backup months, DHW interval traces, no AP or statutory admission.");
            // H39: use the same validated actual and reference operators in a single ordinary Calculate.
            var actualPhysical=new H5050T59ActualPhysicalGeneration("Synthetic explicit equipment integration", "Synthetic CHP-first monthly controller",new("actual-cell","Synthetic Table68 efficiency",1.6,H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.6),null,1.11,.025,.04),new("actual-backup","AP 2289 actual boiler 0x2120e500; ambient 20 declared",24,1.11,.903802112417116,.853802112417116,.018,20,.164),true,"actual-distribution","actual-electric-dhw",.055673600000000004){MonthlyCarrierSettlementSource="Engineering test: explicit no-storage monthly H5056 section 16 allocation"};
            var refSettlement=physicalRef with {MonthlyCarrierSelection=new("Synthetic independently declared Ref monthly settlement","ref-distribution-pump",.04)};
            var zulSettlement=physicalZul with {MonthlyCarrierSelection=new("Synthetic independently declared Zul monthly settlement","zul-distribution-pump",.035)};
            var sixInput=sel with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement},ActualPhysicalGeneration=actualPhysical};
            EawOrchestrationResult RunSix(H5050T59ApSelection selection,ClimateBasis basis=ClimateBasis.Reference)=>solver.Calculate(request with {ClimateBasis=basis,InstalledT59ApSelection=selection});
            var sixRun=RunSix(sixInput);var sixReceipt=sixRun.InstalledT59ApCompatibility!;var sixInventory=sixRun.SixStateProduction;
            var refLedgers=sixReceipt.ReferenceComponents!.SelectMany(x=>x.Climates).Select(x=>x.MonthlyCarrierSettlement!).ToArray();
            var actualLedgers=sixReceipt.ActualPhysicalGeneration!.Select(x=>x.MonthlyCarrierSettlement!).ToArray();
            var allLedgers=actualLedgers.Concat(refLedgers).ToArray();
            if(allLedgers.Length!=6||allLedgers.Any(x=>x is null||x.Months.Count!=12||!x.MonthlyHeatCoverageComplete||!x.MonthlyCarrierArithmeticClosed||x.StatutoryAdmission||x.HourlyCoincidenceVerified||x.CandidateIndicators.IsComplete)||sixInventory.States.Any(x=>x.Status!="PHYSICAL_CANDIDATE"||x.PublishedEnergy is not null||x.PhysicalCandidate is null)||sixInventory.AllSixSourceClosed)throw new Exception("REF12H39 six candidate carrier states invalid");
            foreach(var l in allLedgers)foreach(var m in l.Months){if(Math.Abs(m.ElectricityBalanceResidual)>1e-8||Math.Abs(l.CandidateIndicators.FinalEnergyDemand[m.MonthNumber-1]-m.HydrogenHhv-m.GasHhv-m.MonthlyGridImport)>1e-8||Math.Abs(m.GrossElectricityDemand-m.DhwElectricity-m.DhwChargingAuxiliary-m.DistributionAuxiliary-m.BackupAuxiliary-m.ChpAuxiliary-m.HouseholdElectricity)>1e-8)throw new Exception("REF12H39 monthly carrier ownership");}
            foreach(var c0 in sixReceipt.ReferenceComponents!)foreach(var cl0 in c0.Climates)foreach(var m in cl0.MonthlyCarrierSettlement!.Months){var w0=cl0.Months[m.MonthNumber-1];if(Math.Abs(m.DhwElectricity-w0.DriveCandidate!.Value)>1e-8||Math.Abs(m.DhwChargingAuxiliary-w0.StorageChargingAuxiliary!.Value)>1e-8)throw new Exception("REF12H39 DHW ownership");}
            var reversedSix=RunSix(sixInput,ClimateBasis.Site).SixStateProduction;
            var actualOnly=RunSix(sixInput with {ReferencePlantCandidates=null}).InstalledT59ApCompatibility!;
            if(JsonSerializer.Serialize(sixInventory)!=JsonSerializer.Serialize(reversedSix)||JsonSerializer.Serialize(sixReceipt.ActualPhysicalGeneration)!=JsonSerializer.Serialize(actualOnly.ActualPhysicalGeneration)||JsonSerializer.Serialize(sixReceipt.ApReportedAccounting)!=JsonSerializer.Serialize(receipt6.ApReportedAccounting)||JsonSerializer.Serialize(sixRun.H5050FinalEnergy)!=JsonSerializer.Serialize(run6.H5050FinalEnergy))throw new Exception("REF12H39 state order or historical changed");
            foreach(var original in receipt6.ReferenceComponents!)foreach(var cl0 in original.Climates){var current=sixReceipt.ReferenceComponents!.Single(x=>x.Plant.StateAuthority==original.Plant.StateAuthority).Climates.Single(x=>x.Basis==cl0.Basis);if(JsonSerializer.Serialize(current with {MonthlyCarrierSettlement=null})!=JsonSerializer.Serialize(cl0))throw new Exception("REF12H39 reference upstream changed");}
            var noBackup=RunSix(sixInput with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement with {PhysicalGeneration=zulSettlement.PhysicalGeneration! with {Backup=null}}}}).InstalledT59ApCompatibility!.ReferenceComponents!.Single(x=>x.Plant.StateAuthority=="Zul");
            if(noBackup.Climates.Any(x=>x.MonthlyCarrierSettlement is not {} a||a.MonthlyHeatCoverageComplete||a.CandidateIndicators.IsComplete||a.Months.Any(m=>m.GasHhv!=0)))throw new Exception("REF12H39 deficit concealed");
            var h39Rejected=0;void H39Reject(H5050T59ApSelection bad){try{_=RunSix(bad);}catch(InvalidOperationException){h39Rejected++;return;}throw new Exception("REF12H39 accepted invalid independent settlement");}
            H39Reject(sixInput with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement with {MonthlyCarrierSelection=zulSettlement.MonthlyCarrierSelection! with {DistributionOwnerId=refSettlement.MonthlyCarrierSelection!.DistributionOwnerId}}}});
            H39Reject(sixInput with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement with {MonthlyCarrierSelection=zulSettlement.MonthlyCarrierSelection! with {SourceId=sel.SourceId}}}});
            H39Reject(sixInput with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement with {ReferenceClasses=null}}});
            H39Reject(sixInput with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement with {MonthlyCarrierSelection=zulSettlement.MonthlyCarrierSelection! with {DistributionOwnerId=actualPhysical.DistributionOwnerId}}}});
            H39Reject(sixInput with {ReferencePlantCandidates=new[]{refSettlement,zulSettlement with {MonthlyCarrierSelection=zulSettlement.MonthlyCarrierSelection! with {DistributionPumpKilowatts=-1}}}});
            File.WriteAllText(Path.Combine(outDir,"ref12h39-t59-six-candidates.json"),JsonSerializer.Serialize(new{Receipt=sixReceipt,Inventory=sixInventory,NoBackup=noBackup,ReverseParity=true,ActualUnchanged=true,UpstreamReferenceUnchanged=true,Rejected=h39Rejected,Authority="Explicit engineering inputs, not AP or statutory reference-plant parity"},new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(Path.Combine(outDir,"t59-six-candidate-equipment.json"),JsonSerializer.Serialize(new{t59Ap=sixInput},new JsonSerializerOptions{WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase}));
            Console.WriteLine("REF12H39 PASS: 6 independently owned T59 candidate carrier states, 72 monthly balances, 24 missing-backup months, 5 invalid inputs rejected; no statutory admission.");
        }
    }
    return;
}

if(args.Contains("--ref12h2-t59",StringComparer.Ordinal))
{
    var c=cases.Single(x=>x.Id=="fuel-cell");var p=LoadProject(root,c.Fixture);var z=p.UseZones.Single();
    var d=new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.EfhHydrogenFuelCell,"T59 AP physical compatibility test");
    var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var equipment=new H5050T59ApSelection.EquipmentInput(192,153.60000000000002,8,.2,1.11,24,1.11,0,107.52000000000001,20,30.720000000000006,230.40000000000003,65,.046592,"AP output-derived witness, original T59-AP complete audit; not physical rating");
    var sel=new H5050T59ApSelection(z.Id,"AP project 2289 declared local compatibility convention",equipment,-13.4);
    var solver=new At2025EawCalculationOrchestrator();var baseline=solver.Calculate(request);
    var run=solver.Calculate(request with {InstalledT59ApSelection=sel});var receipt=run.InstalledT59ApCompatibility??throw new Exception("missing T59 receipt");
    if(receipt.StatutoryAdmission||receipt.WholeBuildingSettlement||receipt.CompleteSixStateSettlement||receipt.Actual.Count!=2||receipt.Actual.Any(x=>x.Months.Count!=12||x.Months.Any(m=>m.CompleteCarrierSettlement||m.HydrogenImport.HasValue||m.ChpGeneratedElectricity.HasValue||Math.Abs(m.CandidateHeb-m.BackupGasCandidate-m.UnallocatedHeatingSubtotal-m.DirectElectricDhw-m.CandidateAuxiliaryElectricity)>1e-8)))throw new Exception("T59 carrier hold/closure failure");
    if(JsonSerializer.Serialize(run.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy)||run.H5050FinalEnergy?.SourceSurfaceClosed==true)throw new Exception("T59 unexpected national change");
    var noWitness=solver.Calculate(request with {InstalledT59ApSelection=sel with {Equipment=equipment with {ApWitnessAuxiliaryPowerKilowatts=null,ApWitnessSource=null}}}).InstalledT59ApCompatibility!;
    if(noWitness.Actual.SelectMany(x=>x.Months).Any(x=>x.WitnessHeb.HasValue||x.WitnessAuxiliaryElectricity.HasValue)||!noWitness.Actual.SelectMany(x=>x.Months).Select(x=>x.CandidateHeb).SequenceEqual(receipt.Actual.SelectMany(x=>x.Months).Select(x=>x.CandidateHeb)))throw new Exception("T59 witness isolation failure");
    int rejected=0;
    void Reject(H5050T59ApSelection input,string label){try{_=solver.Calculate(request with {InstalledT59ApSelection=input});}catch(InvalidOperationException){rejected++;Console.WriteLine("REF12H2 reject "+label);return;}throw new Exception("accepted invalid "+label);}
    Reject(sel with {SourceId=""},"missing source");Reject(sel with {Equipment=equipment with {ApWitnessSource=null}},"unproven witness");Reject(sel with {Equipment=equipment with {ChpShare=1.1}},"invalid CHP share");Reject(sel with {Equipment=equipment with {DhwStorageTemperatureCelsius=55}},"unsupported storage topology");Reject(sel with {Equipment=equipment with {GrossFloorAreaSquareMetres=191}},"floor area mismatch");Reject(sel with {SiteDesignTemperatureCelsius=double.NaN},"invalid design temperature");
    File.WriteAllText(Path.Combine(outDir,"ref12h2-t59.json"),JsonSerializer.Serialize(new{Receipt=receipt,NationalUnchanged=true,Rejected=rejected,NoWitnessIsolated=true,Diagnostics=run.Diagnostics.Select(x=>x.Code)},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"REF12H2: 24 monthly compatibility balances; {rejected} rejections; no normative carrier admission");return;
}

if(args.Contains("--ref12g-chp",StringComparer.Ordinal))
{
    // Synthetic controller schedules exercise the existing physical kernel, NOT T59/AP parity.
    var c=cases.Single(x=>x.Id=="fuel-cell");var p=LoadProject(root,c.Fixture);var z=p.UseZones.Single();
    var d=new H5056HeatingDhwDefinition(z.Id,c.Preset!.Value,"T59 fixture; retained legacy source hold");
    var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var rating=H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.2);
    var equipment=new H5056ChpPhysicalDispatch.Equipment("test-hydrogen-cell","Table68 full-load; synthetic standby/aux/rating assumptions for integration",1.2,rating,null,1.18,.025,.04);
    H5050InstalledChpSelection.ClimateSchedule Schedule(ClimateBasis basis,double hours)=>new(basis,2025,"Synthetic controller "+basis,Enumerable.Range(1,12).Select(m=>new H5056ChpPhysicalDispatch.Schedule(24*DateTime.DaysInMonth(2025,m),hours,0,10,1.2*hours*.8,1.2*hours*.2,0)).ToArray());
    var chp=new H5050InstalledChpSelection(z.Id,"Synthetic equipment-only execution, NOT T59 numerical qualification",equipment,Schedule(ClimateBasis.Reference,100),Schedule(ClimateBasis.Site,130));
    var solver=new At2025EawCalculationOrchestrator();var baseline=solver.Calculate(request);
    var run=solver.Calculate(request with {InstalledChpSelection=chp});var receipt=run.InstalledChpDispatch??throw new Exception("Missing CHP receipt");
    if(receipt.StatutoryAdmission||receipt.WholeBuildingSettlement||receipt.Climates.Count!=2||receipt.Climates.Any(x=>x.Months.Count!=12||x.Months.Any(m=>Math.Abs(m.Physical.BalanceResidual)>1e-8||m.Physical.StatutoryAdmission)))throw new Exception("REF12G physical balance");
    if(JsonSerializer.Serialize(run.H5050FinalEnergy)!=JsonSerializer.Serialize(baseline.H5050FinalEnergy)||run.H5050FinalEnergy?.SourceSurfaceClosed==true)throw new Exception("REF12G unexpected national change");
    if(receipt.Climates[0].Months.Sum(m=>m.Physical.GrossElectricityKilowattHours)==receipt.Climates[1].Months.Sum(m=>m.Physical.GrossElectricityKilowattHours))throw new Exception("REF12G climate scheduling not independent");
    int rejected=0;
    void Reject(H5050InstalledChpSelection invalid,string name)
    {
        try{_=solver.Calculate(request with {InstalledChpSelection=invalid});}
        catch(InvalidOperationException){rejected++;Console.WriteLine("REF12G reject "+name);return;}
        catch(ArgumentException){rejected++;Console.WriteLine("REF12G reject "+name);return;}
        throw new Exception("REF12G accepted invalid "+name);
    }
    Reject(chp with {Site=chp.Reference},"reused climate");
    Reject(chp with {Site=chp.Site with {SourceId=chp.Reference.SourceId}},"duplicate provenance");
    Reject(chp with {Site=chp.Site with {Months=chp.Site.Months.Take(11).ToArray()}},"missing month");
    H5050InstalledChpSelection.ClimateSchedule Edit(Func<H5056ChpPhysicalDispatch.Schedule,H5056ChpPhysicalDispatch.Schedule> edit)=>chp.Site with {Months=chp.Site.Months.Select((m,i)=>i==0?edit(m):m).ToArray()};
    Reject(chp with {Site=Edit(m=>m with {CalendarHours=1})},"calendar");
    Reject(chp with {Site=Edit(m=>m with {FullHours=1000})},"runtime");
    Reject(chp with {Site=Edit(m=>m with {HalfHours=1})},"missing half-load rating");
    Reject(chp with {Site=Edit(m=>m with {HeatingKilowattHours=0})},"heat allocation");
    Reject(chp with {SourceId=""},"missing equipment source");
    File.WriteAllText(Path.Combine(outDir,"ref12g-chp.json"),JsonSerializer.Serialize(new{Synthetic=true,T59Parity=false,Rejected=rejected,Receipt=receipt,NationalUnchanged=true,NationalAvailable=run.H5050FinalEnergy is not null,LegacyHold=run.Diagnostics.Where(x=>x.Code.Contains("H5056")||x.Code.Contains("CHP")).ToArray()},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"REF12G CHP PASS 24 monthly balances, {rejected} negative checks, T59 not qualified");return;
}

if(args.Contains("--ref12a-ap-gas",StringComparer.Ordinal) || args.Contains("--ref12b-case2",StringComparer.Ordinal))
{
    // Test fixture only. AP record is independent physical input, oracle is read ONLY after solving.
    var c=cases.Single(x=>x.Id=="2");
    var p=LoadProject(root,c.Fixture); var z=p.UseZones.Single();
    var baseRows=H5056PhysicalOperatorResolution.DescribeLegacyOperator(c.Preset!.Value);
    var source=new H5056InstalledCatalogInputs("AP 2266 design input; H5050 V1 major renovation benchmark",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,-13.4);
    var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),Array.Empty<H5056HeatingDhwDefinition>(),EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours});
    var output=new List<object>();
    H5050Result? Trial(string label,H5056InstalledPhysicalSelection selection,bool reject=false)
    {
        H5050Result? result=null; string? hold=null;
        try
        {
            var def=selection.Materialize();
            var run=new At2025EawCalculationOrchestrator().Calculate(request with {HeatingDhwDefinitions=new[]{def},InstalledCatalogInputs=selection.ClimateAndAssessment});
            result=run.H5050FinalEnergy;
            if(result is null || run.Exception is not null) throw new InvalidOperationException("Missing H5050 result: "+run.Exception?.Message);
            output.Add(new{Label=label,Definition=def,Result=result,Exception=run.Exception?.Message,Diagnostics=run.Diagnostics});
        }
        catch(Exception ex){hold=ex.ToString();output.Add(new{Label=label,Error=hold});}
        if(reject){if(hold is null || result is not null)throw new InvalidOperationException("REF12A expected rejection: "+label);Console.WriteLine("REF12A negative control PASS: "+label);return null;}
        if(hold is not null || result is null || result.Scenarios.Count!=6 || result.SourceSurfaceClosed || result.H5050_2NumericallyAccepted)throw new InvalidOperationException("REF12A valid physical comparison failed: "+label+" "+hold);
        Console.WriteLine($"REF12A {label}: {result.Scenarios.Count} states, strict={result.SourceSurfaceClosed&&result.H5050_2NumericallyAccepted}");return result;
    }
    using var input=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","REF12A","ap2266-inputs.json")));
    var h=input.RootElement.GetProperty("heating");var w=input.RootElement.GetProperty("dhw");
    double N(JsonElement j,string key)=>j.GetProperty(key).GetDouble();
    string T(JsonElement j,string key)=>j.GetProperty(key).GetString()!;
    if(T(h,"KesselTxt")!="Ohne Kleinspeicher" || T(h,"RH_ModulierendTxt")!="modulierend" || T(h,"Abg_SysTempTxt")!="Heizkörper ( 70 °C / 55 °C )" || T(h,"EnergTrägerTxt")!="Kombitherme, Gas- Durchlauferhitzer" || T(w,"Speicher_ArtTxt")!="Kein Warmwasserspeicher" || T(w,"ZirkulationTxt")!="Ohne Zirkulation" || N(h,"P_H_KN")!=N(w,"P_HE_KN"))throw new InvalidOperationException("REF12A unrecognized AP input topology");
    var selection=new H5056InstalledPhysicalSelection(z.Id,"AP2266 combined gas instantaneous; base normative rows",baseRows,source);
    var baseline=Trial("NormativePhysicalRows",selection)!;
    var dhw=baseRows.Dhw! with {DistributionInsulation=H5056PipeInsulationRatio.None,RiserInsulation=H5056PipeInsulationRatio.None,DistributionAndRiserApplicable=false,DistributionLengthMetres=N(w,"lengthVertLeit"),RiserLengthMetres=N(w,"lengthSteigLeit"),BranchLengthMetres=N(w,"lengthStichLeit"),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="AP2266 actual DHW record"};
    var authored=selection with {SourceId="AP2266 recovered actual heating/DHW fields",Equipment=baseRows with {Generation=baseRows.Generation! with {NominalPowerPerSystemKilowatts=N(h,"P_H_KN")}},HeatingDistribution=new H5056HeatingDistributionAuthoringDefinition(DistributionLocation:H5056PipeLocation.Unconditioned,RiserLocation:H5056PipeLocation.Unconditioned,DistributionInsulation:H5056PipeInsulationRatio.None,RiserInsulation:H5056PipeInsulationRatio.None,BranchInsulation:H5056PipeInsulationRatio.None,DistributionFittingsInsulated:false,RiserFittingsInsulated:false,BranchFittingsInsulated:false,DistributionLengthMetres:N(h,"lengthVertLeit"),RiserLengthMetres:N(h,"lengthSteigLeit"),BranchLengthMetres:N(h,"lengthAnbLeit"),DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55,SourceId:"AP2266 actual heating record"),DhwTopology=new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"physical-gas-combi","AP2266 actual DHW record")};
    var ap=Trial("APDeclaredPhysicalFields",authored)!;
    if(args.Contains("--ref12b-case2",StringComparer.Ordinal))
    {
        // REF12A passed a catalog benchmark independently of the project assessment.
        // REF12B explicitly selects the building assessment on the project itself.
        var project=p with {RegulatoryContext=p.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}};
        var physical=request with {Project=project, HeatingDhwDefinitions=new[]{authored.Materialize()},
            SiteDesignTemperature=new EawSiteDesignTemperature(-13.4,project.Location.CadastralCommunityNumber!.Value,project.Location.ElevationMetres,"case 2 declared site design temperature (same as REF12A)")};
        if(physical.InstalledCatalogInputs is not null || physical.ActualReferenceMethod is not null || physical.ReferenceComparisonMethod is not null)throw new InvalidOperationException("REF12B invalid user entry");
        var solver=new At2025EawCalculationOrchestrator();
        var run=solver.Calculate(physical);
        var result=run.H5050FinalEnergy??throw new InvalidOperationException("REF12B missing ordinary result: "+run.Exception);
        var execution=run.InstalledCatalogExecution??throw new InvalidOperationException("REF12B automatic operator not activated");
        if(result.Scenarios.Count!=6 || result.SourceSurfaceClosed || result.H5050_2NumericallyAccepted || result.Requirements.Count!=1 || result.Requirements.Single().NormativeLimitAvailable)throw new InvalidOperationException("REF12B result status invalid");
        if(result.ValidatedProduction is not {ExecutedStates.Count:6,StrictSourceHolds.Count:5} ||
            baseline.ValidatedProduction is not null || ap.ValidatedProduction is not null ||
            !run.Diagnostics.Any(d=>d.Code=="REF12D_VALIDATED_PRODUCTION"))
            throw new InvalidOperationException("REF12D automatic admission / explicit comparative isolation failed");
        Console.WriteLine("REF12D: authored automatic route admitted; 2 explicit comparative controls not admitted; strict source flags unchanged.");
        // REF12C: both independently executed reference plants must disclose the
        // actual (reconciled, not printed-source-closed) heating timebase and topology.
        foreach(var allowableState in result.Scenarios.Where(s=>s.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))
        {
            var topologyReceipt=allowableState.ReferenceRequirementBoundary?.IndependentPlant?.ExecutedTopology;
            if(topologyReceipt is null || !topologyReceipt.DefinedTopologyMatches || !topologyReceipt.InheritedCirculationMatches ||
               !topologyReceipt.HeatingDaysSourceClosed || topologyReceipt.HeatingFractionSourceClosed ||
               topologyReceipt.AppliedHeatingFractions.Count!=12 || topologyReceipt.AppliedHeatingDays.Count!=12 ||
               topologyReceipt.AppliedHeatingFractions.Any(f=>f is not (0 or 1)))
                throw new InvalidOperationException("REF12C invalid executed topology/period receipt: "+allowableState.Scenario);
        }
        Console.WriteLine("REF12C: 2/2 executed reference topology and reconciled timebase receipts; no statutory promotion.");
        var metricNames=new[]{"HEB","EEB","PEB","PEB_nonrenewable","PEB_renewable","CO2"};
        var checks=new List<object>();
        foreach(var state in result.Scenarios)
        {
            var old=ap.Scenarios.Single(x=>x.Scenario==state.Scenario);
            var pairs=new[]{(old.HeatingEnergyDemand,state.HeatingEnergyDemand),(old.FinalEnergyDemand,state.FinalEnergyDemand),(old.PrimaryEnergyDemand,state.PrimaryEnergyDemand),(old.PrimaryEnergyNonRenewable,state.PrimaryEnergyNonRenewable),(old.PrimaryEnergyRenewable,state.PrimaryEnergyRenewable)};
            for(int i=0;i<12;i++){
                for(int j=0;j<pairs.Length;j++)checks.Add(new{state.Scenario,Month=i+1,Metric=metricNames[j],Previous=pairs[j].Item1[i],Automatic=pairs[j].Item2[i],Delta=pairs[j].Item2[i]-pairs[j].Item1[i]});
                checks.Add(new{state.Scenario,Month=i+1,Metric=metricNames[5],Previous=old.CarbonDioxideEquivalentKilograms[i],Automatic=state.CarbonDioxideEquivalentKilograms[i],Delta=state.CarbonDioxideEquivalentKilograms[i]-old.CarbonDioxideEquivalentKilograms[i]});
            }
        }
        // Source-period comparison on the exact already executed state, not a new H5056 solution.
        var periodChecks=new List<object>();
        void Period(string state,H5056HeatingPeriodResult printed,H5056HeatingPeriodResult applied)
        {
            var a=printed.Zones.Single().Months;var b=applied.Zones.Single().Months;
            for(int i=0;i<12;i++)periodChecks.Add(new{State=state,Month=i+1,Printed=a[i].HeatingFraction,Applied=b[i].HeatingFraction,PrintedDays=a[i].HeatingDays,AppliedDays=b[i].HeatingDays,PrintedBranch=a[i].HeatingFractionBranch,AppliedBranch=b[i].HeatingFractionBranch});
        }
        foreach(var state in execution.EnumerateStates().Where(x=>x.Run is not null))
        {
            var sr=state.Run!;var printed=new H5056HeatingPeriodCalculator().Calculate(sr.EffectiveProject,sr.H5056DhwPreBalance,sr.MonthlyDemand!,sr.Climate!);
            Period(state.Kind.ToString(),printed,sr.H5056HeatingPeriods!);
        }
        var rr=execution.ReferenceRun!;var reference=rr.ReferenceComparison!;
        Period("AllowableReferenceClimate",new H5056HeatingPeriodCalculator().Calculate(rr.EffectiveProject,reference.PreBalance,reference.Demand,rr.Climate!),reference.Heating.HeatingPeriods!);
        // Guard against accidentally carrying an AP design temperature to another site.
        bool wrongSiteRejected=false;
        try{_=solver.Calculate(physical with {SiteDesignTemperature=physical.SiteDesignTemperature! with {ElevationMetres=project.Location.ElevationMetres+1}});}
        catch(InvalidOperationException ex)when(ex.Message.Contains("REF12B: declared site NAT")){wrongSiteRejected=true;}
        if(!wrongSiteRejected)throw new InvalidOperationException("REF12B incorrect NAT owner not rejected");
        // Verify that a different assessment is not silently assigned the old benchmark.
        var newBuild=solver.Calculate(physical with {Project=project with {RegulatoryContext=project.RegulatoryContext with {AssessmentType=AssessmentType.NewBuilding}}});
        var newRequirement=newBuild.H5050FinalEnergy?.Requirements.Single()??throw new InvalidOperationException("REF12B new-building automatic result missing");
        if(newRequirement.Measure==result.Requirements.Single().Measure)throw new InvalidOperationException("REF12B benchmark did not follow project");
        if(newBuild.H5050FinalEnergy!.ValidatedProduction is null || newRequirement.NormativeLimitAvailable)
            throw new InvalidOperationException("REF12D new-building scoped admission failed");
        var actualServices=new[]{execution.ActualRun,execution.OtherClimate!.ActualRun}.Select(r=>new {Ledger=r.H5056HeatingDhw!.Zones.Single().Ledger}).ToArray();
        File.WriteAllText(Path.Combine(outDir,"ref12b-case2.json"),JsonSerializer.Serialize(new{Result=result,ActualServices=actualServices,Checks=checks,Periods=periodChecks,WrongSiteRejected=wrongSiteRejected,NewBuildingRequirement=newRequirement,ReferenceReadiness=reference.Heating.Zones.Single().Readiness,ActualReadiness=run.H5056HeatingDhw!.Zones.Single().Readiness,ReferenceDefinition=reference.Definition,DeclaredSiteNat=physical.SiteDesignTemperature,Assessment=project.RegulatoryContext.AssessmentType},new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
        Console.WriteLine($"REF12B: automatic physical input {result.Scenarios.Count}/6; comparisons={checks.Count}; period checks={periodChecks.Count}; source admission remains false.");
        return;
    }

    // Reject topology outside the existing local operator; never discard positive authored lengths.
    Trial("NonzeroHeatingMain",authored with {HeatingDistribution=authored.HeatingDistribution! with {DistributionLengthMetres=1}},true);
    Trial("UnknownHeatingRiser",authored with {HeatingDistribution=authored.HeatingDistribution! with {RiserLengthMetres=null}},true);
    Trial("NonzeroDhwMain",authored with {DhwTopology=authored.DhwTopology! with {LossInput=dhw with {DistributionLengthMetres=1}}},true);
    Trial("DhwCirculation",authored with {DhwTopology=authored.DhwTopology! with {LossInput=dhw with {HasCirculation=true}}},true);
    Trial("UnsupportedRating",authored with {Equipment=authored.Equipment with {Generation=authored.Equipment.Generation! with {NominalPowerPerSystemKilowatts=25}}},true);
    File.WriteAllText(Path.Combine(outDir,"ref12a-ap-gas.json"),JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
    return;
}
if(args.Contains("--ref11r-pv-battery",StringComparer.Ordinal))
{
    var c=cases.Single(x=>x.Id=="35-with-storage");
    var baseline=ExecuteResidential(root,c);
    var national=baseline.H5050FinalEnergy??throw new InvalidOperationException("Missing ordinary H5050 baseline: "+baseline.Exception?.Message);
    var battery=new BatteryContract("AP-storage-2280-test","building",15,0,2.5,2.5,0.95,0.95,"AP recovered capacity/charge only; other parameters synthetic test assumptions, NOT AP");
    var inputs=new List<HourlyBusInput>();var buses=new List<ElectricalBusEvidence>();
    foreach(var k in new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})
    {
        var a=national.Scenarios.Single(x=>x.Scenario==k).OnSiteElectricityAllocation!;
        var pv=new List<double>();var demand=new List<double>();
        for(int m=0;m<12;m++)
        {
            int days=DateTime.DaysInMonth(2025,m+1);
            for(int d=0;d<days;d++)for(int h=0;h<24;h++)
            {
                // Artificial chronological test pattern only. Never used in production.
                pv.Add(h>=10&&h<14?a.PhotovoltaicGrossGeneration[m]/(days*4):0);
                demand.Add(a.BuildingElectricityDemand[m]/(days*24));
            }
        }
        var device=new DeviceHourlyReceipt("PV-test",ElectricalBusTechnology.Photovoltaic,"test-"+k,"SYNTHETIC TEST ONLY",HourlyElectricalDispatch.Digest(pv),pv);
        inputs.Add(new(k,"bus-test",2025,demand,"SYNTHETIC TEST ONLY",HourlyElectricalDispatch.Digest(demand),new[]{device},battery,HourlyElectricalDispatch.Policy,"SYNTHETIC TEST ONLY"));
        buses.Add(new(k,"bus-test",new[]{device.DeviceId},Array.Empty<string>(),null,"SYNTHETIC TEST ONLY"));
    }
    var run=new At2025EawCalculationOrchestrator().Calculate(baseline.Request with {NativeElectricalBusEvidence=buses,NativeHourlyElectricalBusEvidence=inputs});
    if(run.Exception is not null||run.HourlyWindPvChpElectricalDispatch.Count!=2||run.H5050FinalEnergy is null)throw new InvalidOperationException("REF11R ordinary route failed: "+run.Exception?.Message);
    if(JsonSerializer.Serialize(national)!=JsonSerializer.Serialize(run.H5050FinalEnergy))throw new InvalidOperationException("REF11R altered statutory ledger");
    var receipts=new List<object>();
    foreach(var x in run.HourlyWindPvChpElectricalDispatch)
    {
        if(x.Hours.Count!=8760||!x.DeviceMonthlyLedgerReconciled||x.H5050WindCreditAuthorized||x.Months.Sum(m=>m.Charge)<=0||x.Months.Sum(m=>m.Discharge)<=0||x.Hours.Any(h=>h.StoredKilowattHours>15+1e-8||h.BatteryChargeAcKilowattHours>2.5+1e-8||h.BatteryDischargeAcKilowattHours>2.5+1e-8))throw new InvalidOperationException("REF11R invalid dispatch");
        receipts.Add(new{x.Scenario,Hours=x.Hours.Count,x.DeviceMonthlyLedgerReconciled,StatutoryUnchanged=true,x.Months,x.InitialBatteryKilowattHours,x.FinalBatteryKilowattHours,MaxSoc=x.Hours.Max(h=>h.StoredKilowattHours),MaxCharge=x.Hours.Max(h=>h.BatteryChargeAcKilowattHours),MaxDischarge=x.Hours.Max(h=>h.BatteryDischargeAcKilowattHours)});
    }
    int rejected=0;
    void Reject(Action f){try{f();}catch(InvalidOperationException){rejected++;return;}throw new InvalidOperationException("REF11R expected rejection");}
    Reject(()=>H5050NativePvBatteryDispatch.Calculate(national,buses,inputs.Take(1).ToArray()));
    Reject(()=>H5050NativePvBatteryDispatch.Calculate(national,buses,new[]{inputs[0],inputs[1] with {Battery=battery with {CapacityKilowattHours=16}}}));
    Reject(()=>H5050NativePvBatteryDispatch.Calculate(national,buses,new[]{inputs[0] with {DemandSeriesSha256="invalid"},inputs[1]}));
    Reject(()=>H5050NativePvBatteryDispatch.Calculate(national,buses,new[]{inputs[0] with {Battery=null},inputs[1] with {Battery=null}}));
    var changed=inputs[0].DemandKilowattHours.ToArray();changed[0]+=10;
    Reject(()=>H5050NativePvBatteryDispatch.Calculate(national,buses,new[]{inputs[0] with {DemandKilowattHours=changed,DemandSeriesSha256=HourlyElectricalDispatch.Digest(changed)},inputs[1]}));
    File.WriteAllText(Path.Combine(outDir,"ref11r-pv-battery.json"),JsonSerializer.Serialize(new{SyntheticHourlyInputs=true,ApCapacityKwh=15,ApChargeKw=2.5,AssumedDischargeKw=2.5,AssumedEfficiency=0.95,AssumedInitialSoc=0,Rejected=rejected,Results=receipts},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine("REF11R ordinary PV battery dispatch: 2 actual climates + 5 negative controls; synthetic test only; national result unchanged");return;
}

if(args.Contains("--ref11i-actual",StringComparer.Ordinal) || args.Contains("--ref12f-office",StringComparer.Ordinal))
{
    // Validation-only reconstruction of H5050's six NWG RLT/cooling fixtures using physical AP input evidence.
    // No target vectors are supplied to the solver. The original source-closed route stays unchanged.
    var ref11iRows=new List<object>();
    var physicalOffice=args.Contains("--ref12f-office",StringComparer.Ordinal);
    var mechanicalRefRows=new List<object>();
    var nwgAllowableRows=new List<object>();
    var nwgUnifiedRows=new List<object>();
    var h13Rows=new List<object>();
    var officeRows=new List<object>();
    var h15Rows=new List<object>();
    EawCalculationRequest AirInput(EawCalculationRequest req)=>H5050InstalledAirServiceSelection.FromAuthoredRequest(req with {EnableApEquivalentRltCoolingComparison=false,EnableApEquivalentH5050Settlement=false},"Existing AP-compatible physical air-service convention");
    foreach(var c in cases.Where(x=>x.ExecutionKind is ExecutionKind.NwgVentilation or ExecutionKind.NwgCooling))
    {
        var r=BuildNwgRequest(root,c,c.H5057Variant,c.H5058Variant);
        var physical=r.Project with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty,
            VentilationDefinitions=r.Project.VentilationDefinitions.Select(v=>v with {GroundHeatExchangerEfficiencyCooling=-v.GroundHeatExchangerEfficiencyHeating}).ToArray()};
        var d=r.HeatingDhwDefinitions.Single();
        var dhw=H5056DhwLossCatalog.Resolve(d.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="REF11I retains independent pre2025 pipe comparison hypothesis"};
        var req=r with {Project=physical,PreBalanceTransfers=EawPreBalanceTransfers.FromCurrentProjectContracts(physical,null,null),
            Policies=r.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours},
            HeatingDhwDefinitions=new[]{d with {DhwTopology=new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"REF11I-FW-"+d.ZoneId.Value,"Independent comparison hypothesis")}},
            RltDefinitions=r.RltDefinitions.Select(x=>x with {GroundHeatExchangerCoolingEfficiency=-x.GroundHeatExchangerHeatingEfficiency,
                UseLoadResolvedKvsCharacteristics=x.SystemKind==H5057SystemKind.ConstantVolumeProcess,
                UseCatalogSiteClimateConversion=x.SystemKind==H5057SystemKind.ConstantVolumeProcess,
                AirHeating=x.Conditioning==H5057ConditioningKind.None?null:new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,
                    SourceInputsClosed:true,SourceNote:"AP independent variant physical evidence: indirect RH Anlage 1, indoor ducts and emission; default transfer efficiency")}).ToArray(),
            EnableApEquivalentRltCoolingComparison=true,EnableApEquivalentH5050Settlement=true};
        if(args.Contains("--ref12g-office",StringComparer.Ordinal) && c.Id=="36")
        {
            // Synthetic changed physical inputs; no claim of normative Ref/Zul parameters.
            var actual=AirInput(req);var air=actual.InstalledAirServiceSelection!;
            var referenceProject=physical with {VentilationDefinitions=physical.VentilationDefinitions.Select(v=>v with {HeatRecoveryTemperatureEfficiency=.65}).ToArray()};
            var allowableProject=referenceProject with {OpaqueElements=referenceProject.OpaqueElements.Select(o=>o with {ThermalTransmittanceWattsPerSquareMetreKelvin=o.ThermalTransmittanceWattsPerSquareMetreKelvin*.9}).ToArray()};
            H5050ComparativePlantDefinition Plant(string source,EawProject project)=>new(source,project,req.HeatingDhwDefinitions,req.RltDefinitions,req.CoolingDefinitions,req.LightingDefinitions,req.OpaqueSolarInputs);
            var reference=Plant("Synthetic Ref physical plant",referenceProject);var allowable=Plant("Synthetic Zul physical plant",allowableProject);
            var solver=new At2025EawCalculationOrchestrator();
            var result=solver.Calculate(actual with {InstalledAirServiceSelection=air with {ReferencePlant=reference,AllowablePlant=allowable}});
            var receipt=result.ApEquivalentH5050Settlement??throw new Exception("Missing independent service settlement");
            if(!receipt.SixComparativeLedgersCalculated||receipt.StatutoryAdmission||receipt.CompleteSixStateSettlement||result.H5050FinalEnergy?.Scenarios.Count!=6||result.H5050FinalEnergy.SourceSurfaceClosed||receipt.States.Any(x=>x.StatutoryAdmission||x.CompleteBuildingSettlement))
                throw new Exception("REF12G synthetic office state hold: "+string.Join(" | ",receipt.States.Select(x=>x.Scenario+": "+string.Join(";",x.Blockers))));
            var states=receipt.States;int rejected=0;
            void Reject(H5050InstalledAirServiceSelection invalid,string name){try{_=solver.Calculate(actual with {InstalledAirServiceSelection=invalid});}catch(InvalidOperationException){rejected++;Console.WriteLine("REF12G office reject "+name);return;}throw new Exception("REF12G office accepted "+name);}
            Reject(air with {ReferencePlant=reference with {Project=physical}},"actual project reuse");
            Reject(air with {ReferencePlant=reference,AllowablePlant=allowable with {SourceId=reference.SourceId}},"duplicate source");
            Reject(air with {ReferencePlant=reference,AllowablePlant=allowable with {Project=reference.Project}},"duplicate project");
            var broken=solver.Calculate(actual with {InstalledAirServiceSelection=air with {AllowablePlant=allowable,ReferencePlant=reference with {Project=reference.Project with {OpaqueElements=reference.Project.OpaqueElements.Select(o=>o with {AreaSquareMetres=o.AreaSquareMetres*1.01}).ToArray()}}}});
            // The invalid input belongs to Ref only. Independently authored valid Zul
            // must remain executable; holding both plants would violate isolation.
            var brokenStates=broken.ApEquivalentH5050Settlement!.States;
            var invalidRef=brokenStates.Where(x=>x.Scenario is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate).ToArray();
            var validZul=brokenStates.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).ToArray();
            if(invalidRef.Length!=2 || invalidRef.Any(x=>x.Status!="REFERENCE_PLANT_HOLD" || x.Ledger is not null || x.ComparativeLedgerIndicators is not null) ||
                validZul.Length!=2 || validZul.Any(x=>x.ComparativeLedgerIndicators is null || x.StatutoryAdmission))throw new Exception("REF12H13 invalid reference geometry isolation failed");
            var isolationJsonOptions=new JsonSerializerOptions{NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
            // Compare all physical annual/monthly quantities and carrier ownership, not
            // per-run StateIdentity/provenance strings of independently materialized runs.
            foreach(var x in validZul)
            {
                var v=x.ComparativeLedgerIndicators!;var prior=states.Single(s=>s.Scenario==x.Scenario).ComparativeLedgerIndicators!;
                if(!v.FinalEnergyDemand.ToArray().SequenceEqual(prior.FinalEnergyDemand.ToArray()) || !v.PrimaryEnergyDemand.ToArray().SequenceEqual(prior.PrimaryEnergyDemand.ToArray()) || !v.CarbonDioxideEquivalentKilograms.ToArray().SequenceEqual(prior.CarbonDioxideEquivalentKilograms.ToArray()) ||
                    JsonSerializer.Serialize(v.Ledger.Flows,isolationJsonOptions)!=JsonSerializer.Serialize(prior.Ledger.Flows,isolationJsonOptions))throw new Exception("REF12H13 independent valid Zul energy changed");
            }
            File.WriteAllText(Path.Combine(outDir,"ref12g-office-independent.json"),JsonSerializer.Serialize(new{Synthetic=true,Rejected=rejected,ChangedGeometryHold=true,InvalidReferenceStatesHeld=2,ValidAllowableStatesUnchanged=2,States=states},new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
            Console.WriteLine("REF12G office synthetic six-state PASS; no statutory or normative fixture claim");
        }
        try
        {
            var authored=physicalOffice?AirInput(req):req;
            if(physicalOffice) authored=authored with {InstalledAirServiceSelection=authored.InstalledAirServiceSelection! with {NwgAllowableHeatingBenchmark=H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation}};
            var run=new At2025EawCalculationOrchestrator().Calculate(authored);
            if(physicalOffice && officeRows.Count==0)
            {
                void Reject(EawCalculationRequest invalid,string label)
                {
                    try { _=new At2025EawCalculationOrchestrator().Calculate(invalid); } catch(InvalidOperationException) {Console.WriteLine("REF12F_NEGATIVE | "+label+" PASS");return;}
                    throw new Exception("REF12F negative accepted: "+label);
                }
                Reject(authored with {EnableApEquivalentH5050Settlement=true},"competing comparison owner");
                Reject(authored with {InstalledAirServiceSelection=authored.InstalledAirServiceSelection! with {NwgAllowableHeatingBenchmark=(H5050AllowableHwbDiagnostic.DesignBenchmark)999}},"invalid NWG benchmark");
                Reject(authored with {RltDefinitions=req.RltDefinitions,CoolingDefinitions=req.CoolingDefinitions},"duplicate service owner");
                Reject(authored with {InstalledAirServiceSelection=authored.InstalledAirServiceSelection! with {SourceId=""}},"missing source");
                Reject(authored with {InstalledAirServiceSelection=authored.InstalledAirServiceSelection! with {RltDefinitions=Array.Empty<H5057RltDefinition>(),CoolingDefinitions=Array.Empty<H5058CoolingDefinition>()}},"empty equipment");
            }
            if(args.Contains("--ref11r-rlt",StringComparer.Ordinal) && c.Id=="41")
            {
                var detail=new List<object>();
                foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
                {
                    var physicalRun=new At2025EawCalculationOrchestrator().Calculate(req with {ClimateBasis=climate,EnableApEquivalentH5050Settlement=false});
                    var z=physicalRun.ApEquivalentRltCoolingComparison?.Cooling?.Zones.Single()??throw new InvalidOperationException("Missing cooling component trace");
                    // AP project 2327, records 0x231bd480 / 0x231be580:
                    // RLT_WärmeübertragerVerbrTxt = kein Wärmeübertrager am Verbraucher.
                    // All other pump selectors remain the same. No expected energy is used.
                    var apDefs=req.CoolingDefinitions.Select(d=>d with {RltPumpCircuit=d.RltPumpCircuit! with {ConsumerHeatExchanger=H5058PumpComponent.None,SourceNote="AP project 2327 physical pump record: no consumer heat exchanger"}}).ToArray();
                    var apRun=new At2025EawCalculationOrchestrator().Calculate(req with {ClimateBasis=climate,CoolingDefinitions=apDefs,EnableApEquivalentH5050Settlement=false});
                    var ap=apRun.ApEquivalentRltCoolingComparison?.Cooling?.Zones.Single()??throw new InvalidOperationException("Missing AP physical pump trace");
                    detail.Add(new{Climate=climate.ToString(),z.Eq1To18,z.Eq19To25,z.Eq26To31,z.Eq32To60,z.Eq61To64,ApConfiguration=new{ap.Eq1To18,ap.Eq19To25,ap.Eq26To31,ap.Eq32To60,ap.Eq61To64}});
                }
                File.WriteAllText(Path.Combine(outDir,"ref11r-rlt-components.json"),JsonSerializer.Serialize(detail,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
            }
            if((physicalOffice||args.Contains("--ref11s-rlt",StringComparer.Ordinal)) && c.Id=="41")
            {
                // Independent AP equipment configuration, not a normative fixture change.
                var apDefs=req.CoolingDefinitions.Select(d=>d with {RltPumpCircuit=d.RltPumpCircuit! with {ConsumerHeatExchanger=H5058PumpComponent.None,SourceNote="AP project 2327: no consumer heat exchanger"}}).ToArray();
                var apRequest=req with {CoolingDefinitions=apDefs};
                var apRun=new At2025EawCalculationOrchestrator().Calculate(physicalOffice?AirInput(apRequest):apRequest);
                var apStates=apRun.ApEquivalentH5050Settlement!.States.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).ToArray();
                if(apStates.Length!=2 || apRun.H5050FinalEnergy is not null || apStates.Any(x=>x.StatutoryAdmission || x.CompleteBuildingSettlement || x.ComparativeLedgerIndicators is not null || x.SettledEquipmentIndicators is not {IsComplete:false} || x.CoolingAllocation is not {UnallocatedKilowattHours:>0} || x.ComparativeHeating is null))
                    throw new InvalidOperationException("REF11S RLT-only settled equipment admission failed");
                File.WriteAllText(Path.Combine(outDir,"ref11s-rlt-settled-equipment.json"),JsonSerializer.Serialize(apStates,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                Console.WriteLine("REF11S: two AP-configured RLT-only equipment ledgers; complete/statutory results withheld");
            }
            if(physicalOffice)
            {
                var receipt=run.ApEquivalentH5050Settlement!.NwgAllowableHeating??throw new InvalidOperationException("REF12H11 missing allowable heating receipt");
                if(receipt.CompleteAirServiceSettlement)throw new InvalidOperationException("REF12H11 partial ledger admission leak");
                var expectedLimit=req.CoolingDefinitions.Count==0?0:req.CoolingDefinitions.Single().SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab?99.75:19.95;
                if(receipt.AnnualReferenceCoolingLimit is not {} limit || Math.Abs(limit.SpecificAnnualLimit-expectedLimit)>1e-8)throw new InvalidOperationException("REF12H11 Eq82 annual limit mismatch");
                var rk=receipt.ReferenceClimate;var sk=receipt.SiteClimate;
                if(rk is not null && sk is not null)
                {
                    foreach(var q in new[]{rk,sk})
                    {
                        if(q.Scenario.IsComplete||q.StatutoryAdmission||q.CarrierLedger.Flows.Any(f=>f.IsExport || f.Use is H5050EnergyUse.Cooling or H5050EnergyUse.Ventilation or H5050EnergyUse.Humidification))throw new InvalidOperationException("REF12H11 incorrect partial carrier ownership");
                        for(int m=0;m<12;m++) if(Math.Abs(q.CarrierLedger.Flows.Sum(f=>f.EnergyKilowattHours[m])-q.Scenario.FinalEnergyDemand[m])>1e-6)throw new InvalidOperationException("REF12H11 monthly carrier mismatch");
                    }
                }
                var unified=run.ApEquivalentH5050Settlement.NwgUnifiedAllowable??throw new InvalidOperationException("REF12H12 missing unified receipt");
                var zulStates=run.ApEquivalentH5050Settlement.States.Where(s=>s.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).ToArray();
                if(unified.StatutoryAdmission || zulStates.Any(s=>s.StatutoryAdmission || s.CompleteBuildingSettlement || s.ComparativeLedgerIndicators is {IsComplete:true}))throw new InvalidOperationException("REF12H12 statutory admission leak");
                foreach(var state in zulStates.Where(s=>s.ComparativeLedgerIndicators is not null))
                {
                    var v=state.ComparativeLedgerIndicators!;
                    for(int m=0;m<12;m++)
                    {
                        if(Math.Abs(v.Ledger.Flows.Where(f=>!f.IsExport && f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m])-v.FinalEnergyDemand[m])>1e-6)throw new InvalidOperationException("REF12H12 monthly EEB closure");
                        if(Math.Abs(v.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[m])-(state.HeatingFan?[m]??0)-(state.CoolingFan?[m]??0))>1e-6)throw new InvalidOperationException("REF12H12 fan ownership");
                    }
                }
                if(unified.AnnualReferenceRequirement is {} annual && (annual.StatutoryAdmission || Math.Abs(annual.AnnualAllowableEeb-annual.HeatingIncludingHeatingFan-annual.AnnualCoolingLimit-annual.LightingBenchmarkComponent-annual.OperationalElectricity)>1e-8))throw new InvalidOperationException("REF12H12 Eq84 annual closure");
                if(args.Contains("--ref12h13",StringComparer.Ordinal))
                {
                    var solver=new At2025EawCalculationOrchestrator();
                    var auto=solver.Calculate(AirInput(req));
                    var ar=auto.ApEquivalentH5050Settlement??throw new InvalidOperationException("REF12H13 automatic settlement missing");
                    if(args.Contains("--ref12h15",StringComparer.Ordinal))
                    {
                        var physicalRequest=req with {EnableApEquivalentRltCoolingComparison=false,EnableApEquivalentH5050Settlement=false};
                        if(!H5050InstalledAirServiceSelection.CanAutoBind(physicalRequest))throw new InvalidOperationException("REF12H15 physical dispatch ineligible");
                        var actual=solver.Calculate(physicalRequest);
                        var receiptAuto=actual.ApEquivalentH5050Settlement??throw new InvalidOperationException("REF12H15 automatic receipt missing: "+actual.Exception?.Message);
                        var json=new JsonSerializerOptions{NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
                        var parity=ar.States.All(st=>{
                            var other=receiptAuto.States.Single(x=>x.Scenario==st.Scenario);
                            return JsonSerializer.Serialize(st.ComparativeLedgerIndicators,json)==JsonSerializer.Serialize(other.ComparativeLedgerIndicators,json) &&
                                   JsonSerializer.Serialize(st.SettledEquipmentIndicators,json)==JsonSerializer.Serialize(other.SettledEquipmentIndicators,json) &&
                                   JsonSerializer.Serialize(st.UsefulHeatingDemand,json)==JsonSerializer.Serialize(other.UsefulHeatingDemand,json) &&
                                   JsonSerializer.Serialize(st.UsefulCoolingDemand,json)==JsonSerializer.Serialize(other.UsefulCoolingDemand,json);
                        });
                        var limitParity=JsonSerializer.Serialize(ar.NwgUnifiedAllowable?.AnnualReferenceRequirement,json)==JsonSerializer.Serialize(receiptAuto.NwgUnifiedAllowable?.AnnualReferenceRequirement,json);
                        if(!parity||!limitParity||receiptAuto.StatutoryAdmission||actual.H5050FinalEnergy?.SourceSurfaceClosed==true)throw new InvalidOperationException("REF12H15 automatic physical calculation parity/admission mismatch");
                        h15Rows.Add(new {c.Id,ExactStateParity=parity,ExactEq84Parity=limitParity,Published=receiptAuto.States.Count(x=>x.ComparativeLedgerIndicators is not null),EquipmentOnly=receiptAuto.States.Count(x=>x.SettledEquipmentIndicators is not null),StatutoryAdmission=receiptAuto.StatutoryAdmission});
                        File.WriteAllText(Path.Combine(outDir,"ref12h15-auto-office.json"),JsonSerializer.Serialize(h15Rows,new JsonSerializerOptions{WriteIndented=true}));
                        Console.WriteLine($"REF12H15 | {c.Id} | automatic physical parity PASS");
                    }

                    var expected=req.Project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding?H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding:H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation;
                    if(ar.NwgAllowableHeating?.Benchmark!=expected || ar.NwgUnifiedAllowable?.AnnualReferenceRequirement is not {StatutoryAdmission:false} || ar.StatutoryAdmission || ar.CompleteSixStateSettlement)
                        throw new InvalidOperationException("REF12H13 assessment binding or admission mismatch");
                    if(ar.NwgUnifiedAllowable.ReferenceClimate?.Definition!=ar.NwgUnifiedAllowable.SiteClimate?.Definition)throw new InvalidOperationException("REF12H13 fixed RK plant mismatch");
                    foreach(var state in zulStates.Where(x=>x.CoolingAllocation is {UnallocatedKilowattHours:>1e-8}))
                    {
                        if(req.CoolingDefinitions.Single().CoolingTopology==H5058CoolingTopology.RltOnly && (state.SettledEquipmentIndicators is not {IsComplete:false} || state.ComparativeLedgerIndicators is not null))throw new InvalidOperationException("REF12H13 RLT-only Zul equipment publication mismatch");
                    }
                    var options=new JsonSerializerOptions{NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
                    var previous=run.ApEquivalentH5050Settlement!.States.Where(x=>x.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)).ToArray();
                    foreach(var state in previous)
                    {
                        var actual=ar.States.Single(x=>x.Scenario==state.Scenario);
                        if(JsonSerializer.Serialize(actual.ComparativeLedgerIndicators,options)!=JsonSerializer.Serialize(state.ComparativeLedgerIndicators,options) || JsonSerializer.Serialize(actual.SettledEquipmentIndicators,options)!=JsonSerializer.Serialize(state.SettledEquipmentIndicators,options))throw new InvalidOperationException("REF12H13 assessment binding changed Actual/Ref energy");
                    }
                    bool? renovationCheck=null;
                    if(h13Rows.Count==0)
                    {
                        var renovation=req with {Project=req.Project with {RegulatoryContext=req.Project.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}}};
                        var rr=solver.Calculate(AirInput(renovation)).ApEquivalentH5050Settlement;
                        if(rr?.NwgAllowableHeating?.Benchmark!=H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation || rr.NwgUnifiedAllowable?.AnnualReferenceRequirement is not {StatutoryAdmission:false})throw new InvalidOperationException("REF12H13 automatic renovation binding mismatch");
                        renovationCheck=true;
                    }
                    h13Rows.Add(new {c.Id,Assessment=req.Project.RegulatoryContext.AssessmentType.ToString(),Benchmark=expected.ToString(),ActualRefUnchanged=true,RenovationBindingCheck=renovationCheck,Auto=ar.NwgUnifiedAllowable,States=ar.States.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate),LegacyStates=zulStates.Where(x=>x.SettledEquipmentIndicators is not null)});
                    File.WriteAllText(Path.Combine(outDir,"ref12h13-assessment-binding.json"),JsonSerializer.Serialize(h13Rows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                    Console.WriteLine($"REF12H13 | {c.Id} | {expected} | auto comparative {ar.States.Count(x=>x.ComparativeLedgerIndicators is not null)} | settled equipment {ar.States.Count(x=>x.SettledEquipmentIndicators is not null)}");
                }
                nwgUnifiedRows.Add(new {c.Id,Receipt=unified,States=zulStates});
                File.WriteAllText(Path.Combine(outDir,"ref12h12-nwg-unified.json"),JsonSerializer.Serialize(nwgUnifiedRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                Console.WriteLine($"REF12H12 | {c.Id} | RK={unified.ReferenceClimate is not null} SK={unified.SiteClimate is not null} Eq84={unified.AnnualReferenceRequirement is not null} published={zulStates.Count(s=>s.ComparativeLedgerIndicators is not null)} | {string.Join(";",unified.Holds)}");
                nwgAllowableRows.Add(new {c.Id,Receipt=receipt});
                File.WriteAllText(Path.Combine(outDir,"ref12h11-nwg-allowable-heating.json"),JsonSerializer.Serialize(nwgAllowableRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                Console.WriteLine($"REF12H11 NWG heating | {c.Id} | RK={rk is not null} SK={sk is not null} | {string.Join(";",receipt.Holds)}");
            }
            var eligible=run.ApEquivalentH5050Settlement!.States.Where(x=>x.ComparativeLedgerIndicators is not null).Select(x=>x.ComparativeLedgerIndicators!).OrderBy(x=>x.Scenario).ToArray();
            var published=run.H5050FinalEnergy;
            if(eligible.Length==0?published is not null:published is null||published.SourceSurfaceClosed||published.H5050_2NumericallyAccepted||
                published.Requirements.Count!=0||!published.Scenarios.SequenceEqual(eligible)||published.Scenarios.Any(x=>x.IsComplete))
                throw new InvalidOperationException("REF11T AP common publication/admission mismatch");
            if(physicalOffice && req.RltDefinitions.Count>0)
            {
                var refs=run.ApEquivalentH5050Settlement!.States.Where(s=>s.Scenario is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate).ToArray();
                if(refs.Any(s=>s.ComparativeLedgerIndicators is not null && s.MechanicalReference is not {Eq9TracePresent:true}))throw new InvalidOperationException("REF12H10 missing mechanical reference proof");
                mechanicalRefRows.Add(new {c.Id,States=refs.Select(s=>new {s.Scenario,s.MechanicalReference,s.HeatingFan,s.CoolingFan,s.CoolingAllocation,s.IndicatorHold,s.Blockers,Published=s.ComparativeLedgerIndicators is not null,EquipmentOnly=s.SettledEquipmentIndicators is not null})});
                File.WriteAllText(Path.Combine(outDir,"ref12h10-mechanical-ref.json"),JsonSerializer.Serialize(mechanicalRefRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
            }
            if(physicalOffice)officeRows.Add(new {c.Id,Status="EXECUTED",States=eligible,PartialEquipmentStates=run.ApEquivalentH5050Settlement!.States.Count(s=>s.SettledEquipmentIndicators is not null),Strict=false,
                Holds=run.ApEquivalentH5050Settlement!.States.Where(s=>s.ComparativeLedgerIndicators is null).Select(s=>new{s.Scenario,s.Blockers}).ToArray()});
            Console.WriteLine($"REF11T_AP_PUBLICATION | {c.Id} | {eligible.Length} independent energy states | nonstatutory PASS");
            foreach(var state in run.ApEquivalentH5050Settlement!.States.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate))
            {
                if(state.StatutoryAdmission||state.CompleteBuildingSettlement)throw new InvalidOperationException("Comparative state promoted");
                if(!physical.UseZones.Single().IsCooled && state.UsefulCoolingDemand?.AnnualSum>1e-8)throw new InvalidOperationException("Invented cooling load");
                var target=ResolveTarget(resultSets[c.OracleCombination],state.Scenario==H5050ScenarioKind.RealReferenceClimate?"reference":"site");
                var a=state.ComparativeLedgerIndicators;
                var actual=a is null?null:new Metrics(a.FinalEnergyKilowattHoursPerSquareMetreYear,a.PrimaryEnergyKilowattHoursPerSquareMetreYear,a.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,a.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,a.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
                double? max=actual is null?null:new[]{actual.Eeb-target.Eeb,actual.Peb-target.Peb,actual.NonRen-target.NonRen,actual.Ren-target.Ren,actual.Co2-target.Co2}.Max(Math.Abs);
                ref11iRows.Add(new {c.Id,IsCooled=physical.UseZones.Single().IsCooled,State=state,Actual=actual,Target=target,MaxMetricDelta=max,NumericMatch=max.HasValue&&max.Value<=0.011});
                Console.WriteLine($"REF11I_ACTUAL | {c.Id} | {state.Scenario} | {state.Status} | Heating={state.ComparativeHeating is not null} | {string.Join(";",state.Blockers)}");
            }
        }
        catch(InvalidOperationException e){ref11iRows.Add(new {c.Id,Error=e.Message});if(physicalOffice)officeRows.Add(new {c.Id,Status="HELD",Error=e.Message});Console.WriteLine($"REF11I_ACTUAL_HOLD | {c.Id} | {e.Message}");}
    }
    File.WriteAllText(Path.Combine(outDir,"ref11i-h5050-actual.json"),JsonSerializer.Serialize(ref11iRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
    if(physicalOffice)File.WriteAllText(Path.Combine(outDir,"ref12f-office.json"),JsonSerializer.Serialize(officeRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
    return;
}
if(args.Contains("--ref11c-night",StringComparer.Ordinal))
{
    var results=new List<object>();
    foreach(var c in cases.Where(x=>x.Id is "37" or "41"))
    foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var req=BuildNwgRequest(root,c,c.H5057Variant,c.H5058Variant) with {ClimateBasis=basis,CoupledNightCalendar=H5057NightCalendarMode.ComparativeBoundedProse};
        var run=new At2025EawCalculationOrchestrator().Calculate(req);
        var receipt=run.NightCalendarCoupling??throw new InvalidOperationException("Missing coupled night receipt.");
        if(run.EffectiveProject.UseZones.Single().IsCooled!=req.Project.UseZones.Single().IsCooled)throw new InvalidOperationException("Actual cooling service changed.");
        if(c.Id=="37" && (run.MonthlyDemand?.AnnualCoolingDemandKilowattHours!=0||run.Request.CoolingDefinitions.Count!=0))throw new InvalidOperationException("Invented cooling service.");
        if(c.Id=="37"&&(run.H5050FinalEnergy is not null||run.H5057Rlt?.SourceSurfaceClosed==true))throw new InvalidOperationException("Source-open calendar promoted.");
        if(c.Id=="37"&&!receipt.Converged&&receipt.AppliedDays is not null)throw new InvalidOperationException("Nonconvergent calendar applied.");
        if(c.Id=="41"&&receipt.State!="VVS_REQUIRES_INDEPENDENT_FLOW_AND_CHARACTERISTICS")throw new InvalidOperationException("VVS boundary changed.");
        results.Add(new{c.Id,Climate=basis.ToString(),Receipt=receipt,ActualCooling=run.MonthlyDemand?.AnnualCoolingDemandKilowattHours,SourceClosed=run.H5057Rlt?.SourceSurfaceClosed,FanCooling=run.H5057Rlt?.FanFinalEnergyCooling.ToArray(),H5050Available=run.H5050FinalEnergy is not null,Error=run.Exception?.Message});
        Console.WriteLine($"REF11C {c.Id} {basis}: {receipt.State}, iterations={receipt.Iterations.Count}, H5050={run.H5050FinalEnergy is not null}");
    }
    File.WriteAllText(Path.Combine(outDir,"ref11c-night.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
    return;
}
if (args.Contains("--b12m-ventilation", StringComparer.Ordinal))
{
    RunB12M(root,outDir,cases);
    return;
}
if (args.Contains("--ref9v-services", StringComparer.Ordinal))
{
    RunRef9V(root,outDir,cases);
    return;
}
if (args.Contains("--ref9u-services", StringComparer.Ordinal))
{
    RunRef9S(root,outDir,cases,resultSets,true,true);
    return;
}
if (args.Contains("--ref9t-services", StringComparer.Ordinal))
{
    RunRef9S(root,outDir,cases,resultSets,true);
    return;
}
if (args.Contains("--ref9s-services", StringComparer.Ordinal))
{
    RunRef9S(root,outDir,cases,resultSets);
    return;
}
if (args.Contains("--ref12e-physical-batch", StringComparer.Ordinal) || args.Contains("--ref12f-physical-batch", StringComparer.Ordinal))
{
    // Test-only resume filter; never reaches equipment/operator selection in Calculate.
    var selected=cases;
    if(args.Contains("--ref12h14-resume-pv",StringComparer.Ordinal)) selected=cases.Where(x=>x.Id is "35-with-storage" or "35-with-storage-and-solar-mandate" or "35-monthly-conversion-factors").ToList();
    if(args.Contains("--ref12h36-pv",StringComparer.Ordinal)) selected=cases.Where(x=>x.Id is "35-with-storage-and-solar-mandate" or "35-monthly-conversion-factors").ToList();
    if(args.Contains("--ref12h36-controls",StringComparer.Ordinal)) selected=cases.Where(x=>x.Id is "4" or "35-without-storage" or "35-with-storage").OrderBy(x=>x.Id=="4"?1:0).ToList();
    RunRef9Q(root,outDir,selected,resultSets,physicalBatch:true,physicalStorage:args.Contains("--ref12f-physical-batch",StringComparer.Ordinal),h36:args.Contains("--ref12h36-pv",StringComparer.Ordinal),argsH37:args.Contains("--ref12h37-ap",StringComparer.Ordinal));
    return;
}
if (args.Contains("--ref11k-catalog", StringComparer.Ordinal))
{
    RunRef9Q(root,outDir,cases,resultSets,false,true);
    return;
}
if (args.Contains("--ref9q-production-bridge", StringComparer.Ordinal))
{
    RunRef9Q(root,outDir,cases,resultSets,args.Contains("--ref9s-pv-contract",StringComparer.Ordinal));
    return;
}
var rows = new List<CensusRow>();
var branchRows = new List<BranchRow>();
var fixtureReceipts = new List<object>();
var ref11jStates = new List<object>();
var ref11mCooling = new List<object>();
var ref12dWiring = new List<object>();
var ref12dCensus = args.Contains("--ref12d-census", StringComparer.Ordinal);
var targetLookupHits = ScanProductionTargets(root).Length;
var auditedCarrierIds = new HashSet<string>(new[] { "11", "12", "17", "23", "20", "26", "32", "33", "34", "35-without-storage", "35-with-storage", "35-with-storage-and-solar-mandate", "35-monthly-conversion-factors", "fuel-cell" }, StringComparer.Ordinal);
Console.WriteLine($"REGISTRY | cases={cases.Count}; oracle={resultSets.Count}; targetLookupHits={targetLookupHits}");

foreach (var c in cases)
{
    var started = DateTimeOffset.UtcNow;
    try
    {
        var run = ref12dCensus && c.Id=="2" ? ExecuteRef12DCase2(root,c) : c.ExecutionKind switch
        {
            ExecutionKind.Residential => ExecuteResidential(root,c),
            ExecutionKind.NwgHeatingOnly => ExecuteNwg(root,c,0,null),
            ExecutionKind.NwgVentilation => ExecuteNwg(root,c,c.H5057Variant,null),
            ExecutionKind.NwgCooling => ExecuteNwg(root,c,c.H5057Variant,c.H5058Variant),
            _ => throw new ArgumentOutOfRangeException()
        };
        var h = run.H5050FinalEnergy;
        ref12dWiring.Add(new{c.Id,Source="44-case fixture",States=h?.Scenarios.Count??0,
            ValidatedProduction=h?.ValidatedProduction,StrictSourceClosed=h?.SourceSurfaceClosed??false,
            StrictNumericallyAccepted=h?.H5050_2NumericallyAccepted??false,Error=run.Exception?.Message});
        foreach(var kind in Enum.GetValues<H5050ScenarioKind>())
        {
            var state=h?.Scenarios.SingleOrDefault(x=>x.Scenario==kind);
            var plant=state?.ReferenceRequirementBoundary?.IndependentPlant;
            if(state is not null && state.SystemFlowMetrics.TryGetValue("SYS.COOLING.UNALLOCATED",out var uncovered))
            {
                var f=state.SystemFlowMetrics;
                var q=f["SYS.COOLING.CORRECTED"];var rlt=f["SYS.COOLING.RLT_ROOM_USEFUL"];var st=f["SYS.COOLING.STATIC_USEFUL"];
                var excess=f["SYS.COOLING.EXCESS_RLT"];var inside=f["SYS.COOLING.UNALLOCATED_IN_PERIOD"];var outside=f["SYS.COOLING.UNALLOCATED_OUTSIDE_PERIOD"];
                if(Enumerable.Range(0,12).Any(m=>Math.Abs(q[m]+excess[m]-rlt[m]-st[m]-uncovered[m])>1e-6 || Math.Abs(inside[m]+outside[m]-uncovered[m])>1e-6) || (uncovered.AnnualSum>1e-8 && state.IsComplete))
                    throw new InvalidOperationException("REF11M production cooling coverage identity/admission failed.");
                ref11mCooling.Add(new{c.Id,Scenario=kind.ToString(),state.IsComplete,Corrected=q.ToArray(),Rlt=rlt.ToArray(),Static=st.ToArray(),Unallocated=uncovered.ToArray(),InPeriod=inside.ToArray(),OutsidePeriod=outside.ToArray(),Excess=excess.ToArray()});
            }
            ref11jStates.Add(new{c.Id,Scenario=kind.ToString(),Materialized=state is not null,SourceClosed=state?.IsComplete??false,
                EEB=state?.FinalEnergyKilowattHoursPerSquareMetreYear,PEB=state?.PrimaryEnergyKilowattHoursPerSquareMetreYear,CO2=state?.CarbonDioxideEquivalentKilogramsPerSquareMetreYear,
                Note=state?.CompletenessNote??run.Exception?.Message??"No scenario result",IndependentPlantStatus=plant?.Status,
                IndependentHeatingLedger=plant?.ConditionalHeatingLedger,IndependentHeatingHeb=plant?.Heb,IndependentHeatingLedgerHold=plant?.ConditionalHeatingLedgerHold});
        }
        if(h is not null) foreach(var scenario in h.Scenarios.Where(x=>x.ReferenceRequirementBoundary?.IndependentPlant is not null))
            Console.WriteLine("REF6C_RECEIPT,"+JsonSerializer.Serialize(new{c.Id,Scenario=scenario.Scenario.ToString(),Receipt=scenario.ReferenceRequirementBoundary!.IndependentPlant}));
        if (c.Preset is H5056HeatingDhwPreset.EfhWorstCase or H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler && h is not null)
        {
            var zone=run.H5056HeatingDhw!.Zones.Single();
            var balance=zone.FinalBalance ?? throw new InvalidOperationException("Missing mixed final service balance");
            var heatingCarrier=c.Preset==H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler?H5050EnergyCarrier.GaseousFossil:H5050EnergyCarrier.SolidBiogenic;
            var flows=h.RealReferenceClimate!.Ledger.Flows;
            for(int i=0;i<12;i++)
            {
                var hf=flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating && f.Carrier==heatingCarrier).Sum(f=>f.EnergyKilowattHours[i]);
                var df=flows.Where(f=>f.Use==H5050EnergyUse.DomesticHotWater && f.Carrier==H5050EnergyCarrier.Electricity).Sum(f=>f.EnergyKilowattHours[i]);
                if(Math.Abs(hf-balance.HeatingComponentKilowattHours[i])>1e-6 || Math.Abs(df-balance.DhwComponentKilowattHours[i])>1e-6) throw new InvalidOperationException($"Mixed service posting mismatch month {i+1}: {hf} / {df}");
            }
            Console.WriteLine($"E5D3 MIXED SERVICE PASS | {c.Id} | 12 months | {heatingCarrier} heating, electricity DHW");
        }

        var scenarios = h?.Scenarios.Count ?? 0;
        var complete = h?.Scenarios.Count(x=>x.IsComplete) ?? 0;
        var sixStates = h is not null && scenarios==6 && Enum.GetValues<H5050ScenarioKind>().All(k=>h.Scenarios.Any(x=>x.Scenario==k));
        var status = h is null ? "BLOCKED_NO_H5050_RESULT" : sixStates ? (complete==6 ? "EXECUTED_COMPLETE" : "EXECUTED_PARTIAL") : "EXECUTED_INCOMPLETE_SCENARIO_SET";
        var incompleteNotes = h is null ? Array.Empty<string>() : h.Scenarios.Where(x=>!x.IsComplete).Select(x=>$"{x.Scenario}:{x.CompletenessNote}").ToArray();
        var strict = status=="EXECUTED_COMPLETE" && sixStates;
        var maxDelta = 0.0;
        if (h is not null)
        {
            foreach (var climate in new[]{"reference","site"})
            {
                var s = climate=="reference" ? h.RealReferenceClimate : h.RealSiteClimate;
                if (s is null) { strict=false; continue; }
                var t = ResolveTarget(resultSets[c.OracleCombination], climate);
                var a = new Metrics(s.FinalEnergyKilowattHoursPerSquareMetreYear,s.PrimaryEnergyKilowattHoursPerSquareMetreYear,s.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,s.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,s.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
                var d = new Metrics(a.Eeb-t.Eeb,a.Peb-t.Peb,a.NonRen-t.NonRen,a.Ren-t.Ren,a.Co2-t.Co2);
                var m = new[]{d.Eeb,d.Peb,d.NonRen,d.Ren,d.Co2}.Max(Math.Abs); maxDelta=Math.Max(maxDelta,m); strict &= s.IsComplete && double.IsFinite(m) && m<=0.011;
                CarrierRoute? branchCarrierRoute = null;
                if (c.ExecutionKind == ExecutionKind.Residential && auditedCarrierIds.Contains(c.Id))
                {
                    var branchRun = climate == "reference" ? run : ExecuteResidential(root, c, ClimateBasis.Site);
                    var branchZone = branchRun.H5056HeatingDhw?.Zones.SingleOrDefault();
                    branchCarrierRoute = branchZone is null ? null : BuildCarrierRoute(branchRun, branchZone);
                    if (c.Id is "11" or "12" or "17" or "23" or "35-without-storage" or "35-with-storage" or "35-with-storage-and-solar-mandate" or "35-monthly-conversion-factors")
                    {
                        if (branchZone is null) throw new InvalidOperationException("B12B missing service result for fixture receipt");
                        fixtureReceipts.Add(new { c.Id, Climate=climate,
                            BuildingDwellingCount=branchRun.EffectiveProject.Building.NumberOfDwellingUnits,
                            AnnexD=branchZone.AnnexDAggregation,
                            Heating=branchZone.FinalBalance!.HeatingComponentKilowattHours.ToArray(),
                            Dhw=branchZone.FinalBalance.DhwComponentKilowattHours.ToArray(),
                            AuxHeating=branchZone.Ledger.AuxiliaryEnergyHeating.ToArray(),
                            AuxDhw=branchZone.Ledger.AuxiliaryEnergyDhw.ToArray(),
                            Heb=branchZone.HeatingEnergyDemandKilowattHours.ToArray(),
                            ActualH5050Flows=s.Ledger.Flows.Select(f=>new {Use=f.Use.ToString(),Carrier=f.Carrier.ToString(),Energy=f.EnergyKilowattHours.ToArray()}).ToArray() });
                    }

                }
                branchRows.Add(new(c.Id,climate,status,s.IsComplete,a,t,d,m,c.BlockerCategory,c.BlockerId,c.NextPhase,branchCarrierRoute));
            }
        }
        else strict=false;
        var h5056Zone = run.H5056HeatingDhw?.Zones.SingleOrDefault();
        var carrierRoute = h5056Zone is null ? null : BuildCarrierRoute(run, h5056Zone);
        var blockerOpen = status!="EXECUTED_COMPLETE" || !strict; // Historical registry annotation is provenance, not a second release gate.
        var observedCategory = status.StartsWith("BLOCKED",StringComparison.Ordinal) ? "OBSERVED_EXECUTION_HOLD" : status!="EXECUTED_COMPLETE" ? "OBSERVED_SOURCE_HOLD" : !strict ? "OBSERVED_NUMERICAL_MISMATCH" : "NONE";
        var observedDetail = string.Join(" | ",new[]{run.Exception?.Message,string.Join(" | ",run.Diagnostics.Where(d=>d.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).Select(d=>$"{d.Code}:{d.Message}")),string.Join(" | ",incompleteNotes)}.Where(s=>!string.IsNullOrWhiteSpace(s)));
        if(string.IsNullOrWhiteSpace(observedDetail)) observedDetail = c.BlockerDetail;
        rows.Add(new(c.ResultSet,c.Id,c.Family,c.Description,c.Fixture,c.Preset?.ToString(),c.H5057Variant,c.H5058Variant,status,scenarios,complete,strict,maxDelta,blockerOpen,observedCategory,c.BlockerId,observedDetail,c.NextPhase,run.Stage,run.Exception?.GetType().Name,run.Exception?.Message,incompleteNotes,(DateTimeOffset.UtcNow-started).TotalSeconds,H5050HeatingSourceAdmission.Evaluate(run.H5056HeatingDhw).IsClosed,h5056Zone?.ExecutionProfileId,carrierRoute));
        Console.WriteLine($"{status} | {c.Id} | scenarios={scenarios}; complete={complete}; blocker={observedCategory}; maxDelta={maxDelta:G10}");
    }
    catch(Exception ex)
    {
        if(ref12dWiring.Count==rows.Count)ref12dWiring.Add(new{c.Id,Source="44-case fixture",States=0,Error=ex.Message});
        if(ref11jStates.Count==rows.Count*6)
            foreach(var kind in Enum.GetValues<H5050ScenarioKind>()) ref11jStates.Add(new{c.Id,Scenario=kind.ToString(),Materialized=false,SourceClosed=false,Note=ex.Message});
        rows.Add(new(c.ResultSet,c.Id,c.Family,c.Description,c.Fixture,c.Preset?.ToString(),c.H5057Variant,c.H5058Variant,"BLOCKED_EXCEPTION",0,0,false,0,true,c.BlockerCategory=="NONE"?"OPEN_EXECUTION_EXCEPTION":c.BlockerCategory,c.BlockerId,c.BlockerDetail,c.NextPhase,null,ex.GetType().Name,ex.Message,Array.Empty<string>(),(DateTimeOffset.UtcNow-started).TotalSeconds,false,null,null));
        Console.WriteLine($"BLOCKED_EXCEPTION | {c.Id} | {ex.GetType().Name}: {ex.Message}");
    }
}

if(ref12dCensus)File.WriteAllText(Path.Combine(outDir,"ref12d-wiring.json"),JsonSerializer.Serialize(ref12dWiring,new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(Path.Combine(outDir,"ref11m-cooling-allocation.json"),JsonSerializer.Serialize(ref11mCooling,new JsonSerializerOptions{WriteIndented=true}));
if(ref11jStates.Count!=44*6) throw new InvalidOperationException("REF11J expected 264 individually classified state slots.");
File.WriteAllText(Path.Combine(outDir,"ref11j-264-states.json"),JsonSerializer.Serialize(ref11jStates,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
File.WriteAllText(Path.Combine(outDir,"B12B_FIXTURE_RECEIPTS.json"),JsonSerializer.Serialize(fixtureReceipts,new JsonSerializerOptions{WriteIndented=true}));
var summary = new CensusSummary(
    Registered: rows.Count,
    ExecutedComplete: rows.Count(x=>x.ExecutionStatus=="EXECUTED_COMPLETE"),
    ExecutedPartial: rows.Count(x=>x.ExecutionStatus=="EXECUTED_PARTIAL"||x.ExecutionStatus=="EXECUTED_INCOMPLETE_SCENARIO_SET"),
    Blocked: rows.Count(x=>x.ExecutionStatus.StartsWith("BLOCKED",StringComparison.Ordinal)),
    StrictAccepted: rows.Count(x=>x.StrictPart2Accepted),
    OpenBlockers: rows.Count(x=>x.BlockerOpen),
    ProductionTargetLookupHits: targetLookupHits,
    ScenariosMaterialized: rows.Sum(x=>x.ScenarioCount),
    CompleteScenarios: rows.Sum(x=>x.CompleteScenarioCount));
var passed = rows.Count==44 && rows.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==44 && resultSets.Count==44 && targetLookupHits==0 && summary.ExecutedComplete==44 && summary.Blocked==0 && summary.ScenariosMaterialized==264 && summary.CompleteScenarios==264 && summary.OpenBlockers==0 && summary.StrictAccepted==44 && rows.All(x=>x.ExecutionStatus!="UNCLASSIFIED");
var report = new CensusReport("1.1",release,oracleEdition,DateTimeOffset.UtcNow,passed,rows,branchRows,summary);
var opts = new JsonSerializerOptions{WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull};
File.WriteAllText(Path.Combine(outDir,"h5050-phase3.33-execution-census.json"),JsonSerializer.Serialize(report,opts),new UTF8Encoding(false));
WriteCaseCsv(Path.Combine(outDir,"h5050-phase3.33-case-census.csv"),rows);
WriteBlockerCsv(Path.Combine(outDir,"h5050-phase3.33-blocker-matrix.csv"),rows);
WriteBranchCsv(Path.Combine(outDir,"h5050-phase3.33-branch-comparison.csv"),branchRows);
WriteReport(Path.Combine(outDir,"H5050_PHASE3_33_EXECUTION_CENSUS.md"),report);
File.WriteAllText(Path.Combine(outDir,"FORMAL_PHASE3_33_H5050_EXECUTION_CENSUS_PASS.json"),JsonSerializer.Serialize(new{schemaVersion="1.1",release,oracleEdition,passed,summary,claimBoundary="E5D3 gate requires complete six-state source closure and strict agreement of five metrics in both real-climate branches. It is not complete statutory validation of all certificate cells."},opts),new UTF8Encoding(false));
Console.WriteLine($"SUMMARY | registered={summary.Registered}; complete={summary.ExecutedComplete}; partial={summary.ExecutedPartial}; blocked={summary.Blocked}; strict={summary.StrictAccepted}; openBlockers={summary.OpenBlockers}; scenarios={summary.ScenariosMaterialized}; targetLookupHits={summary.ProductionTargetLookupHits}");
if(!passed) Environment.ExitCode=1;

static List<CensusCase> BuildCases()
{
    var l=new List<CensusCase>();
    void R(int rs,string id,string family,string desc,string fixture,H5056HeatingDhwPreset preset,string blocker,string bid,string detail,string next)=>l.Add(new(rs,id,id,family,desc,ExecutionKind.Residential,fixture,preset,0,null,blocker,bid,detail,next));
    R(1,"1","EFH","EFH V1 + pellet low-temperature boiler","B8110_6_2_EFH_V1",H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,"NONE","H50-P328-H56-001","Executable preset, but this exact H 5050 combination was outside the released 13-case H 5056/H 5050 gate.","Phase 3.28 H5056 remaining residential cases");
    R(2,"2","EFH","EFH V1 + gas combination boiler","B8110_6_2_EFH_V1",H5056HeatingDhwPreset.EfhGasCombination70_55,"NONE","H50-P328-H56-002","Executable preset; exact V1/A2 combination not previously audited.","Phase 3.28");
    R(3,"3","EFH","EFH V1 + district heating","B8110_6_2_EFH_V1",H5056HeatingDhwPreset.EfhDistrictHeating70_55,"NONE","H50-P328-H56-003","Executable preset; exact V1/A3 combination not previously audited.","Phase 3.28");
    R(4,"4","EFH","EFH V1 + worst-case system","B8110_6_2_EFH_V1",H5056HeatingDhwPreset.EfhWorstCase,"NONE","H50-P328-H56-004","Executable worst-case preset; source-exact carrier and final-energy split not independently released.","Phase 3.28");
    R(5,"5","EFH","EFH V2 + pellet low-temperature boiler","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,"NONE","H50-P328-H56-005","Executable preset; exact V2/A1 combination not previously audited.","Phase 3.28");
    R(6,"6","EFH","EFH V2 + gas combination boiler","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhGasCombination70_55,"NONE","CLOSED-P326-06","Released in Phase 3.26.","none");
    R(7,"7","EFH","EFH V2 + district heating","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhDistrictHeating70_55,"NONE","CLOSED-P326-07","Released in Phase 3.26.","none");
    var mfh=new[]{
      (8,"9","B8110_6_2_MFH_V1",H5056HeatingDhwPreset.MfhPelletCondensing70_55,"NONE"),(9,"10","B8110_6_2_MFH_V1",H5056HeatingDhwPreset.MfhDistrictHeating,"NONE"),(10,"11","B8110_6_2_MFH_V1",H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler,"NONE"),(11,"12","B8110_6_2_MFH_V1",H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler,"NONE"),(12,"13","B8110_6_2_MFH_V1",H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,"NONE"),(13,"14","B8110_6_2_MFH_V1",H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,"NONE"),
      (14,"15","B8110_6_2_MFH_V2_1",H5056HeatingDhwPreset.MfhPelletCondensing70_55,"NONE"),(15,"16","B8110_6_2_MFH_V2_1",H5056HeatingDhwPreset.MfhDistrictHeating,"NONE"),(16,"17","B8110_6_2_MFH_V2_1",H5056HeatingDhwPreset.MfhGasCombinationPost1994,"NONE"),(17,"18","B8110_6_2_MFH_V2_1",H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,"NONE"),(18,"19","B8110_6_2_MFH_V2_1",H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,"NONE"),(19,"20","B8110_6_2_MFH_V2_1",H5056HeatingDhwPreset.MfhGasHeatPump,"NONE"),
      (20,"21","B8110_6_2_MFH_V2_2",H5056HeatingDhwPreset.MfhPelletCondensing70_55,"NONE"),(21,"22","B8110_6_2_MFH_V2_2",H5056HeatingDhwPreset.MfhDistrictHeating,"NONE"),(22,"23","B8110_6_2_MFH_V2_2",H5056HeatingDhwPreset.MfhGasCombinationPost1994,"NONE"),(23,"24","B8110_6_2_MFH_V2_2",H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,"NONE"),(24,"25","B8110_6_2_MFH_V2_2",H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,"NONE"),(25,"26","B8110_6_2_MFH_V2_2",H5056HeatingDhwPreset.MfhGasHeatPump,"NONE"),
      (26,"27","B8110_6_2_MFH_V2_3",H5056HeatingDhwPreset.MfhPelletCondensing70_55,"NONE"),(27,"28","B8110_6_2_MFH_V2_3",H5056HeatingDhwPreset.MfhDistrictHeating,"NONE"),(28,"29","B8110_6_2_MFH_V2_3",H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,"NONE")};
    foreach(var x in mfh){var cat=x.Item5;var p329=x.Item2 is "20" or "26";var bid=cat=="NONE"?(p329?$"CLOSED-P329-{x.Item2}":$"CLOSED-P328-{x.Item2}"):$"H50-P328-{x.Item2}";var detail=cat=="NONE"?(p329?"Gas-absorption heat-pump generation, environmental yield and gaseous carrier split source-closed in Phase 3.29.":"Conventional combination source/execution surface closed in Phase 3.28."):"Executable fixture/preset exists, but the special technology route is not in a released source-exact profile.";R(x.Item1,x.Item2,"MFH",$"MFH combination {x.Item2}",x.Item3,x.Item4,cat,bid,detail,cat=="NONE"?"none":"Phase 3.29+");}
    l.Add(new(29,"30","30","NWG","NWG V1 heated only",ExecutionKind.NwgHeatingOnly,"B8110_6_2_NWG_V1",H5056HeatingDhwPreset.NwgDistrictHeating60_35,0,null,"NONE","H50-P328-NWG-30","Executable heating-only NWG branch; exact H5050 result set not previously released.","Phase 3.28"));
    l.Add(new(30,"31","31","NWG","NWG V2 heated only",ExecutionKind.NwgHeatingOnly,"B8110_6_2_NWG_V2",H5056HeatingDhwPreset.NwgDistrictHeating60_35,0,null,"NONE","H50-P328-NWG-31","Executable NWG V2 branch; exact non-residential partial-month route requires dedicated audit.","Phase 3.28"));
    l.Add(new(31,"36","36","NWG","NWG V1 + H5057 variant 1",ExecutionKind.NwgVentilation,"B8110_6_2_NWG_V1",H5056HeatingDhwPreset.NwgDistrictHeating60_35,1,null,"NONE","CLOSED-P330-36","Dual integrated replay completed. H 5057 production and frozen Part-2 system vectors are discriminated without target injection; remaining annual H 5050 residual is classified downstream in the H 5056 district-heat/Part-2 snapshot boundary.","none"));
    l.Add(new(32,"37","37","NWG","NWG V1 + H5057 variant 2",ExecutionKind.NwgVentilation,"B8110_6_2_NWG_V1",H5056HeatingDhwPreset.NwgDistrictHeating60_35,2,null,"NONE","CLOSED-P330-37","Dual integrated replay completed. Electric steam humidification follows H 5056 Eq. (259)/Table 62 and BefEB is excluded from EEB while retained in PEB/CO2. Remaining annual residual is classified to the H 5056 district-heat/Part-2 snapshot boundary.","none"));
    for(int v=1;v<=4;v++) l.Add(new(32+v,(39+v).ToString(),(39+v).ToString(),"NWG",$"NWG V1 + H5058 variant {v}",ExecutionKind.NwgCooling,"B8110_6_2_NWG_V1",H5056HeatingDhwPreset.NwgDistrictHeating60_35,v is 2?4:v is 3?3:0,v,v switch{1=>"H5058_EQ17_EQ18_AND_PERIOD_CONFLICT",2=>"H5058_RLT_ONLY_TOPOLOGY_SOURCE_GAP",3=>"H5058_UPSTREAM_AND_AUXILIARY_SNAPSHOT",_=>"H5058_OPERATING_PUMP_CARRIER_SOURCE_GAP"},$"H50-P328-NWG-{39+v}","Released H5058 branch with documented Part1/Part2/source-gap residual.","none"));
    R(37,"32","EFH_HEAT_PUMP","EFH V2 + groundwater water/water heat pump","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhGroundwaterHeatPump,"NONE","CLOSED-P329-32","H 5056-1 Tables 41-45 groundwater W10/W35 route and electricity/environmental carrier split source-closed in Phase 3.29.","none");
    R(38,"33","EFH_BIVALENT_HP_LOG_BOILER","EFH V2 + bivalent air/water HP and log boiler","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,"NONE","CLOSED-P329-33","H 5056-1 Eq.(146)-(151) bivalent-alternative split and electricity/solid-biogenic carrier allocation source-closed in Phase 3.29.","none");
    R(39,"34","EFH_SOLAR_THERMAL_WOOD_CHIPS","EFH V2 + solar thermal and wood-chip boiler","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"NONE","CLOSED-P331-34","H 5056-1 Eq. (160)-(177), Tables 47-51 and Table 67 are materialized with heating-first allocation and the mixed-storage 20% heating-period cap. The 0.20 W/(m K) collector-pipe row remains an explicit named interpretation because H 5056-2 Table 49 does not print a dedicated insulation row.","none");
    R(40,"35-without-storage","EFH_PV","EFH V2 + PV without battery","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhPvDirectElectric,"NONE","CLOSED-P332-PV-01","H 5056-1 Eq. (197)-(222) S45 unventilated 5.00 kW PV generation and H 5050 carrier-ledger transfer are implemented; PV does not alter H 5056 HEB.","none");
    R(41,"35-with-storage","EFH_PV","EFH V2 + PV and battery","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhPvDirectElectricBattery,"NONE","CLOSED-P332-PV-02","PV generation/transfer is implemented. H 5056-2 states only that storage is present and supplies no capacity, efficiency or dispatch data; the battery effect remains a classified source dependency and no parameters are invented.","none");
    R(42,"35-with-storage-and-solar-mandate","EFH_PV","EFH V2 + PV/battery/Solargebot","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate,"NONE","CLOSED-P332-PV-03","The 6.44 kW Solargebot PV sizing, monthly gross generation and H 5050 transfer are typed. Battery dispatch remains the same explicit source dependency.","none");
    R(43,"35-monthly-conversion-factors","EFH_PV","EFH V2 + PV/battery/Solargebot/monthly factors","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion,"NONE","CLOSED-P332-PV-04","The H 5050 monthly-factor resolver is wired and isolated. Neither H 5050-1 nor the supplied OIB factor table provides twelve monthly rows, so the resolver reports a source-open annual-row fallback and does not fit H 5050-2 targets.","none");
    R(44,"fuel-cell","EFH_FUEL_CELL","EFH V2 + hydrogen fuel cell","B8110_6_2_EFH_V2",H5056HeatingDhwPreset.EfhHydrogenFuelCell,"NONE","CLOSED-P333-FC-01","H 5056-1 Table 68/Eq. (328),(330),(332) split hydrogen fuel input, natural-gas backup and CHP electricity yield; H 5050 keeps hydrogen as its own carrier with 1/0/1 and zero-CO2 factors.","none");
    return l;
}

static void RunRef9V(string root,string outDir,List<CensusCase> cases)
{
    var rows=new List<object>(); int checks=0;
    void Check(bool ok,string name){if(!ok)throw new InvalidOperationException("REF9V: "+name);checks++;Console.WriteLine("REF9V_PASS | "+name);}
    var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
    var calc=new H5057RltCalculator();
    var input=new H5056InstalledCatalogInputs("REF9V explicit physical comparison",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,SiteDesignOutdoorTemperatureCelsius:-13.4){IncludeComparativeEnergy=true,IncludeActualOnlyServices=true};
    EawCalculationRequest Prepare(string id,ClimateBasis climate)
    {
        var c=cases.Single(x=>x.Id==id);
        var r=BuildNwgRequest(root,c,c.H5057Variant,c.H5058Variant) with {ClimateBasis=climate};
        var def=r.HeatingDhwDefinitions.Single();
        var row=H5056DhwLossCatalog.Resolve(def.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Explicit historical insulation comparison input; era unspecified in table"};
        def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"NWG-FW-"+def.ZoneId.Value,row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,SourceId:row.Source)};
        var project=r.Project with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
        return r with {Project=project,PreBalanceTransfers=EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),HeatingDhwDefinitions=new[]{def},Policies=r.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours}};
    }
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var r=Prepare("36",climate);
        var project=r.Project with {VentilationDefinitions=r.Project.VentilationDefinitions.Select(v=>v with{NightVentilationAvailable=true}).ToArray()};
        double[] days=new double[12];days[6]=5;
        var d=r.RltDefinitions.Single() with {UseDeclaredNightBuildingTransfer=true,MonthlyNightVentilationDays=days,NightVentilationAirChangePerHourOverride=1.5,DailyNightVentilationHoursOverride=4,SourceNote="REF9V synthetic controlled disjoint night schedule; not Eq5 source"};
        var pre=calc.CalculatePreBalance(project,new[]{d},profiles);
        var ordinary=calc.CalculatePreBalance(project,new[]{d with {MonthlyNightVentilationDays=new double[12]}},profiles);
        var a=pre.Zones.Single(); var b=ordinary.Zones.Single();
        Check(a.HeatingAirChangeRates.ToArray().SequenceEqual(b.HeatingAirChangeRates.ToArray()),climate+" night heating unchanged");
        Check(Math.Abs(a.CoolingAirChangeRates[6]-b.CoolingAirChangeRates[6]-1.5*4*5/(24*31))<1e-12 && Enumerable.Range(0,12).Where(i=>i!=6).All(i=>a.CoolingAirChangeRates[i]==b.CoolingAirChangeRates[i]),climate+" weighted additive night airflow");
        Check(Math.Abs(pre.AirChangeTransfers.Single().CoolingAirChangeRates[6]-a.CoolingAirChangeRates[6])<1e-12,climate+" B8110 transfer exact");
        bool reject=false;try{calc.CalculatePreBalance(project,new[]{d with{DailyNightVentilationHoursOverride=9}},profiles);}catch(InvalidOperationException){reject=true;}Check(reject,climate+" invalid duration rejected");
        reject=false;try{calc.CalculatePreBalance(project,new[]{d},profiles,ordinary.AirChangeTransfers);}catch(InvalidOperationException){reject=true;}Check(reject,climate+" competing owner rejected");
        r=r with {Project=project,RltDefinitions=new[]{d},PreBalanceTransfers=EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null)};
        try{
            var run=H5056InstalledCatalogMigration.CalculateActualServices(r,input);var rz=run.H5057Rlt!.Zones.Single();
            Check(!rz.SourceInputsClosed && rz.CoverageNote.Contains("NIGHT_CALENDAR_EQ5_NOT_RECONCILED"),climate+" synthetic calendar not admitted");
#if REF9S_GH
            Ref9sGh(r,input,run.H5050FinalEnergy!.Scenarios.Single()); Check(true,climate+" night Calculate publication");
#endif
            rows.Add(new{kind="night",Climate=climate.ToString(),Normal=b.CoolingAirChangeRates.ToArray(),Total=a.CoolingAirChangeRates.ToArray(),SourceClosed=rz.SourceInputsClosed,Note=rz.CoverageNote});
        }catch(Exception e){Console.WriteLine("REF9V_NIGHT_HOLD | "+climate+" | "+e.Message);rows.Add(new{kind="night",Climate=climate.ToString(),Reason=e.ToString()});}
        var site=Prepare("42",climate);
        var sd=site.RltDefinitions.Single() with {UseCatalogSiteClimateConversion=true,AirHeating=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"REF9V synthetic indirect hydronic coil, not source-exact case42")};
        site=site with {RltDefinitions=new[]{sd}};
        try{
            var sr=H5056InstalledCatalogMigration.CalculateActualServices(site,input);var z=sr.H5057Rlt!.Zones.Single();
            Check(z.SourceInputsClosed,climate+" RLT characteristic authority");
            if(climate==ClimateBasis.Site){Check(z.SiteCharacteristicCandidates.Count==12,climate+" all site months");Check(z.SiteCharacteristicCandidates.Select(x=>x.SiteHeatingEnergy!.Value).SequenceEqual(z.UsefulHeatingConditioning.ToArray()) && z.SiteCharacteristicCandidates.Select(x=>x.SiteCoolingEnergy!.Value).SequenceEqual(z.UsefulCoolingConditioning.ToArray()) && z.SiteCharacteristicCandidates.Select(x=>x.SiteSteamEnergy).SequenceEqual(z.UsefulHumidification.ToArray()),climate+" converted characteristics actually posted");}
#if REF9S_GH
            Ref9sGh(site,input,sr.H5050FinalEnergy!.Scenarios.Single()); Check(true,climate+" coil Calculate publication");
#endif
            rows.Add(new{kind="coil",Climate=climate.ToString(),SourceClosed=z.SourceInputsClosed,Heat=z.UsefulHeatingConditioning.ToArray(),Cool=z.UsefulCoolingConditioning.ToArray(),Steam=z.UsefulHumidification.ToArray(),Candidates=z.SiteCharacteristicCandidates,HEB=sr.H5050FinalEnergy!.Scenarios.Single().HeatingEnergyDemand.AnnualSum,KEB=sr.H5050FinalEnergy!.Scenarios.Single().CoolingEnergyDemand.AnnualSum});
        }catch(Exception e){Console.WriteLine("REF9V_COIL_HOLD | "+climate+" | "+e.Message);rows.Add(new{kind="coil",Climate=climate.ToString(),Reason=e.ToString()});}
    }
    File.WriteAllText(Path.Combine(outDir,"ref9v-services.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("REF9V_CHECKS | "+checks);
}

static void RunRef9S(string root,string outDir,List<CensusCase> cases,Dictionary<string,JsonElement> targets,bool ref9t=false,bool ref9u=false)
{
    var results=new List<object>();
    if(ref9u) RunRef9UKernelChecks();
    if(ref9t)
    {
        double[] calendar={31,28,31,30,31,30,31,31,30,31,30,31};
        var q=calendar.Select((x,i)=>i is 5 or 6?100d:0).ToArray();
        var available=calendar.Select((x,i)=>i is 5 or 6?x:0).ToArray();
        var good=H5057NightCalendarBoundary.Resolve(q,available,calendar);
        if(good.State!="CALENDAR_ADMISSIBLE_REQUIRES_COUPLED_PREBALANCE"||Math.Abs(good.CandidateDays!.Sum()-55)>1e-10)throw new Exception("REF9T valid Eq5 candidate failed");
        H5057NightCalendarBoundary.ValidateDeclared(good.CandidateDays!,available,calendar);
        var shortDays=available.Select(x=>Math.Min(10,x)).ToArray();
        if(H5057NightCalendarBoundary.Resolve(q,shortDays,calendar).State!="EQ5_EXCEEDS_AVAILABLE_DAYS")throw new Exception("REF9T invalid candidate admitted");
        try{H5057NightCalendarBoundary.ValidateDeclared(good.CandidateDays!,shortDays,calendar);throw new Exception("REF9T invalid declared schedule admitted");}catch(InvalidOperationException){}
        q[3]=50;
        if(H5057NightCalendarBoundary.Resolve(q,available,calendar).State!="PRINTED_AND_ELIGIBLE_DENOMINATORS_DIFFER"||H5057NightCalendarBoundary.Resolve(new double[12],available,calendar).State!="NO_ELIGIBLE_COOLING_DEMAND")throw new Exception("REF9T unresolved denominator accepted");
        Console.WriteLine("REF9T_RLT_CALENDAR_PASS | 5 checks");
    }
    foreach(var c in cases.Where(x=>x.ExecutionKind is ExecutionKind.NwgVentilation or ExecutionKind.NwgCooling || x.Id=="fuel-cell"))
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        try
        {
            if(c.ExecutionKind==ExecutionKind.Residential)throw new InvalidOperationException("T59 compatible pre-balance/operator absent; no invented fuel-cell result");
            var request=BuildNwgRequest(root,c,c.H5057Variant,c.H5058Variant) with {ClimateBasis=climate};
            var def=request.HeatingDhwDefinitions.Single();
            var row=H5056DhwLossCatalog.Resolve(def.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Explicit historical insulation comparison input; era unspecified in table"};
            def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"NWG-FW-"+def.ZoneId.Value,row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,SourceId:row.Source)};
            var project=request.Project with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
            request=request with {Project=project,PreBalanceTransfers=EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),HeatingDhwDefinitions=new[]{def},Policies=request.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours}};
            var input=new H5056InstalledCatalogInputs("REF9S declared NWG equipment comparison",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,SiteDesignOutdoorTemperatureCelsius:-13.4){IncludeComparativeEnergy=true,IncludeActualOnlyServices=true};
            if(ref9t && c.Id=="43")
            {
                // The original fixture has a different carrier, and does not declare physical ownership.
                // Do not change the oracle fixture; exercise a separate explicit synthetic common-source plant.
                try { H5056InstalledCatalogMigration.CalculateActualServices(request,input); throw new Exception("REF9T conflicting carrier/owner accepted"); }
                catch(InvalidOperationException) { Console.WriteLine($"REF9T_ORIGINAL_43_HOLD | {climate}"); }
                var cd=request.CoolingDefinitions.Single() with {FinalEnergyCarrier=H5050EnergyCarrier.DistrictHeatChp,AnnexBSharedHeatGeneratorId=def.DhwTopology!.GeneratorPhysicalId,SourceNote="Synthetic shared CHP district heat ownership, not source-exact case 43"};
                var synthetic=request with {CoolingDefinitions=new[]{cd}};
                foreach(var invalid in new[]{cd with {AnnexBSharedHeatGeneratorId=null},cd with {AnnexBSharedHeatGeneratorId="OTHER-PLANT"},cd with {FinalEnergyCarrier=H5050EnergyCarrier.DistrictHeatRenewable}})
                {
                    try{H5056InstalledCatalogMigration.CalculateActualServices(request with {CoolingDefinitions=new[]{invalid}},input);throw new Exception("REF9T invalid source/owner accepted");}
                    catch(InvalidOperationException){}
                }
                Console.WriteLine($"REF9T_OWNER_GUARDS_PASS | {climate} | 3 checks");
                var sr=H5056InstalledCatalogMigration.CalculateActualServices(synthetic,input);
                var sa=sr.H5050FinalEnergy!.Scenarios.Single();
                var f=sr.H5056AnnexBAbsorptionFeedback?.Zones.Single();
                var cr=sr.H5058Cooling!.Zones.Single();
                var alloc=H5058CoolingAllocationReceipt.Create(cr);
                if(f is null)
                {
                    if(cr.CoolingFinalEnergy.AnnualSum!=0 || sa.CoolingEnergyDemand.AnnualSum!=0 || alloc.UnallocatedKilowattHours<=0 || cr.SourceInputsClosed || sa.IsComplete) throw new Exception("REF9U zero-period Annex B guard failure");
#if REF9S_GH
                    Ref9sGh(synthetic,input,sa);
#endif
                    Console.WriteLine("REF9U_ZERO_LOAD_ANNEXB_PASS,"+JsonSerializer.Serialize(new{Climate=climate.ToString(),KEB=sa.CoolingEnergyDemand.AnnualSum,Unallocated=alloc.UnallocatedKilowattHours,SourceClosed=cr.SourceInputsClosed}));
                    results.Add(new{c.Id,Climate=climate.ToString(),Status="HOLD",Reason="Original case 43 unresolved; corrected period has no allocated cooling in synthetic comparison",StatutoryAdmission=false});
                    continue;
                }
                for(int m=0;m<12;m++)
                {
                    var provision=f.H5058AbsorptionMachineHeat[m]*H5056AnnexBAbsorptionFeedbackCalculator.DistributionAndHeatExchangerFactor;
                    if(Math.Abs(provision-f.HeatProvisionIncludingDistributionAndHeatExchanger[m])>1e-7||
                        Math.Abs(f.AdjustedAbsorptionHeatForCoolingDemand[m]-provision-f.CoolingAttributedIncrementalGenerationLoss[m])>1e-7||
                        Math.Abs(f.CoolingAttributedIncrementalGenerationLoss[m]-(f.HeatingGenerationLossWithAbsorptionProvision[m]-f.BaselineHeatingGenerationLoss[m]))>1e-7)
                        throw new Exception("REF9T month-level Annex B closure failure");
                }
                try{H5056AnnexBAbsorptionFeedbackCalculator.BuildAdditionalGenerationHeat(sr.H5058Cooling);throw new Exception("REF9T duplicate Annex B accepted");}catch(InvalidOperationException){}
                if(f.SourceInputsClosed || sa.IsComplete || f.H5058AbsorptionMachineHeat.AnnualSum<=0 ||
                    Math.Abs(f.AdjustedAbsorptionHeatForCoolingDemand.AnnualSum-f.HeatProvisionIncludingDistributionAndHeatExchanger.AnnualSum-f.CoolingAttributedIncrementalGenerationLoss.AnnualSum)>1e-7 ||
                    !sa.HeatingEnergyDemand.ToArray().SequenceEqual(sr.H5056HeatingDhw!.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray()) ||
                    sa.Ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Cooling && x.Carrier==H5050EnergyCarrier.DistrictHeatChp).Sum(x=>x.EnergyKilowattHours.AnnualSum)!=f.AdjustedAbsorptionHeatForCoolingDemand.AnnualSum)
                    throw new InvalidOperationException("REF9T absorption settlement mismatch");
#if REF9S_GH
                Ref9sGh(synthetic,input,sa);
#endif
                Console.WriteLine("REF9T_ABSORPTION_PASS,"+JsonSerializer.Serialize(new{Climate=climate.ToString(),Machine=f.H5058AbsorptionMachineHeat.AnnualSum,Provision=f.HeatProvisionIncludingDistributionAndHeatExchanger.AnnualSum,Increment=f.CoolingAttributedIncrementalGenerationLoss.AnnualSum,Adjusted=f.AdjustedAbsorptionHeatForCoolingDemand.AnnualSum,HEB=sa.HeatingEnergyDemand.AnnualSum,KEB=sa.CoolingEnergyDemand.AnnualSum,Unallocated=alloc.UnallocatedKilowattHours,SourceClosed=f.SourceInputsClosed,StatutoryAdmission=false,Allocation=alloc.Months}));
                results.Add(new{c.Id,Climate=climate.ToString(),Status="HOLD",Reason="Original case 43 carrier/owner unresolved; separate synthetic Annex B test only",StatutoryAdmission=false});
                Console.WriteLine($"REF9T_MONTHLY_FEEDBACK_PASS | {climate} | 12 months and duplicate rejection");
                continue;
            }
            var run=H5056InstalledCatalogMigration.CalculateActualServices(request,input);
            var a=run.H5050FinalEnergy!.Scenarios.Single();
            var metrics=new Metrics(a.FinalEnergyKilowattHoursPerSquareMetreYear,a.PrimaryEnergyKilowattHoursPerSquareMetreYear,a.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,a.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,a.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
            var target=ResolveTarget(targets[c.OracleCombination],climate==ClimateBasis.Reference?"reference":"site");
            var max=new[]{metrics.Eeb-target.Eeb,metrics.Peb-target.Peb,metrics.NonRen-target.NonRen,metrics.Ren-target.Ren,metrics.Co2-target.Co2}.Max(Math.Abs);
            results.Add(new{c.Id,Climate=climate.ToString(),Status="COMPARATIVE",Actual=metrics,Target=target,MaxDelta=max,NumericMatch=max<=.011,HEB=a.HeatingEnergyDemand.ToArray(),KEB=a.CoolingEnergyDemand.ToArray(),EEB=a.FinalEnergyDemand.ToArray(),PEB=a.PrimaryEnergyDemand.ToArray(),Flows=a.Ledger.Flows.Select(f=>new{Use=f.Use.ToString(),Carrier=f.Carrier.ToString(),Energy=f.EnergyKilowattHours.ToArray()}),Diagnostics=run.Diagnostics.Select(d=>new{d.Code,d.Message}),StatutoryAdmission=false});
            Console.WriteLine($"REF9S_SERVICES | {c.Id} | {climate} | {max:R}");
            if(ref9t && run.H5058Cooling is {} co) foreach(var cz in co.Zones)
                {
                    Console.WriteLine("REF9T_ALLOCATION,"+JsonSerializer.Serialize(new{c.Id,Climate=climate.ToString(),Receipt=H5058CoolingAllocationReceipt.Create(cz)}));
                    if(ref9u && cz.Eq1To18 is {} l) Console.WriteLine("REF9U_PERIOD,"+JsonSerializer.Serialize(new{c.Id,Climate=climate.ToString(),Raw=l.RawCoolingDemand.ToArray(),Gains=l.ModifiedCoolingGains.ToArray(),Losses=l.CoolingLosses.ToArray(),A=l.CoolingNumericalParameter.ToArray(),Days=l.CoolingDays.ToArray(),Fractions=l.CoolingPeriodFraction.ToArray(),SourceClosed=cz.SourceInputsClosed}));
                }
#if REF9S_GH
            try { Ref9sGh(request,input,a); Console.WriteLine($"REF9S_GH_PASS | {c.Id} | {climate}"); }
            catch(Exception e) { Console.WriteLine($"REF9S_GH_FAIL | {c.Id} | {climate} | {e}"); }
#endif
        }
        catch(Exception e){results.Add(new{c.Id,Climate=climate.ToString(),Status="HOLD",Reason=e.ToString(),StatutoryAdmission=false});Console.WriteLine($"REF9S_HOLD | {c.Id} | {climate} | {e.Message}");}
    }
    File.WriteAllText(Path.Combine(outDir,ref9u?"ref9u-services.json":ref9t?"ref9t-services.json":"ref9s-services.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
}

static void RunRef9UKernelChecks()
{
    var a=Enumerable.Repeat(4d,12).ToArray();
    double[] Calc(double[] x)=>H5058EquationKernel.CoolingPeriodFractionsFromInverseGamma(x,a);
    double[] Fill(double x)=>Enumerable.Repeat(x,12).ToArray();
    void Check(bool ok,string name){if(!ok)throw new Exception("REF9U kernel "+name);Console.WriteLine("REF9U_KERNEL_PASS | "+name);}
    Check(Calc(Fill(1)).All(x=>x==0),"reciprocal threshold outside");
    Check(Calc(Fill(.5)).All(x=>x==1),"reciprocal threshold inside");
    var e=Fill(1);e[0]=.2;e[1]=1;e[2]=1.8;
    Check(Math.Abs(Calc(e)[1]-.25)<1e-12,"Eq6 partial period");
    e[1]=.6;e[2]=1.4;
    Check(Math.Abs(Calc(e)[1]-.75)<1e-12,"Eq7 partial period");
    e[1]=-.1;var replaced=(double[])e.Clone();replaced[1]=1.4;
    Check(Calc(e).SequenceEqual(Calc(replaced)),"forward substitution not nearest");
    e=Fill(1);e[11]=-.3;e[0]=-.2;e[1]=.4;replaced=(double[])e.Clone();replaced[11]=replaced[0]=.4;
    Check(Calc(e).SequenceEqual(Calc(replaced)),"forward cyclic consecutive negative");
    Check(Calc(e).SequenceEqual(H5058EquationKernel.CoolingPeriodFractionsFromEq8Inputs(Fill(100),e.Select(x=>x*100).ToArray(),a)),"signed Eq8 handoff");
    bool rejected=false;try{Calc(Fill(-1));}catch(ArgumentException){rejected=true;}Check(rejected,"no positive substitution month rejected");
}

#if REF9S_GH
static void Ref9sGh(EawCalculationRequest request,H5056InstalledCatalogInputs input,H5050ScenarioResult expected)
{
    var model=new EawModel("REF9S NWG service fixture",Guid.NewGuid().ToString("N"),false){CoreProject=request.Project,ClimateBasis=request.ClimateBasis,AuthoringRoute="AT_NORMATIVE",HeatingDhwDefinitions=request.HeatingDhwDefinitions,RltDefinitions=request.RltDefinitions,CoolingDefinitions=request.CoolingDefinitions,LightingDefinitions=request.LightingDefinitions,OpaqueSolarInputs=request.OpaqueSolarInputs,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod};
    model=Ref9cCatalogAuthoringRuntime.Bind(model,Ref9cCatalogAuthoringRuntime.Attach(new EawZoneAssignmentPlan("REF9S physical service plan",model.ValueFingerprint,false),input));
    var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");
    new EawCalculateCompleteComponent().TestSolve(da);
    var data=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
    if(data is not {Status:"Partial",Scenarios.Count:1}||data.IsComplete||data.Scenarios.Any(s=>s.IsComplete||s.AutomaticCompliance||s.RequirementChecks.Count!=0))throw new InvalidOperationException("REF9S GH result missing: "+string.Join(";",data?.Diagnostics.Select(d=>d.Message)??Array.Empty<string>()));
    var a=data.Scenarios.Single();
    foreach(var item in new[]{("HEB",expected.HeatingEnergyDemand.ToArray()),("KEB",expected.CoolingEnergyDemand.ToArray()),("EEB",expected.FinalEnergyDemand.ToArray()),("PEB",expected.PrimaryEnergyDemand.ToArray()),("HWB",expected.BuildingDemandState!.RawHeatingDemand.ToArray()),("KB",expected.BuildingDemandState!.RawCoolingDemand.ToArray())})
        if(!a.Metrics.TryGetValue(item.Item1,out var m)||m.Values.Count!=12||m.Values.Zip(item.Item2,(x,y)=>Math.Abs(x-y)).Max()>1e-8)throw new InvalidOperationException("REF9S GH metric mismatch "+item.Item1);
}
#endif

static void RunRef9Q(string root,string outDir,List<CensusCase> cases,Dictionary<string,JsonElement> targets,bool testPv=false,bool ref11k=false,bool physicalBatch=false,bool physicalStorage=false,bool h36=false,bool argsH37=false)
{
    var physicalRows=new List<object>();
    var sixStateInventory=new List<object>();
    var h40RefThermalRows=new List<object>();
    var h36Rows=new List<object>();
    var actualPairRows=new List<object>();
    var capacityHeldRows=new List<object>();
    var physicalRatingTrials=new List<object>();
    var physicalStorageTrials=new List<object>();
    var sixStateRows=new List<object>();
    var partialStateRows=new List<object>();
    var ratingTrials=new List<object>();
    var apPvTrials=new List<object>();
    var localRefRows=new List<object>();
    var mixedRows=new List<object>();
    var apStorageTrials=new List<object>();
    var siteThermalHolds=new List<object>();
    var result=new List<object>(); var attempted=0; var calculated=0; var comparisons=0; var numericMatches=0;
    foreach(var c in cases)
    {
        if(c.ExecutionKind is not (ExecutionKind.Residential or ExecutionKind.NwgHeatingOnly)) {result.Add(new{c.Id,Status="OUTSIDE_SCOPE",Reason="Nonresidential cooling/RLT integrated boundary not migrated"});continue;}
        var p=LoadProject(root,c.Fixture); var z=p.UseZones.Single();
        var def=H5056FixtureEquipment.Materialize(new H5056HeatingDhwDefinition(z.Id,c.Preset!.Value,"H5050 source equipment"));
        // The same declared physical rows from the existing migration. No expected
        // H5050 or H5056 value is supplied to the production calculation.
        var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
        if(c.ExecutionKind==ExecutionKind.NwgHeatingOnly){
            var v1=c.Fixture.EndsWith("_V1",StringComparison.Ordinal);
            var light=new H5059LightingDefinition(z.Id,v1?H5059LightingMethod.Benchmark:H5059LightingMethod.FastTrack,1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
                v1?H5059OccupancyControl.ManualOnOff:H5059OccupancyControl.AutoOnDimmed,v1?H5059ConstantLightSystem.NonDimmable:H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,!v1,null,null,"B8110-6-2 NWG raw H5059 fixture input");
            p=p with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty,UseZones=p.UseZones.Select(x=>x with {IsCooled=false}).ToArray()};
            request=request with {Project=p,LightingDefinitions=new[]{new EawLightingSystemDefinition(light,1.0,"B8110 Table 11 standard room load")}};
        }
        if(!H5050CatalogComparisonEnergy.Supports(request)){result.Add(new{c.Id,Status="OUTSIDE_SCOPE",Reason="No admitted compatible residential carrier settlement"});continue;}
        attempted++;
        // Existing H5056 comparison input convention. V1/V2 benchmark belongs to
        // the validation source building, not the oracle result or technology ID.
        var benchmark=c.Fixture.EndsWith("_V1",StringComparison.Ordinal)?H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation:H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding;
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var profile=z.ResolveUsageProfile(profiles);
        var fans=p.VentilationDefinitions.Where(x=>x.Mode==VentilationMode.Mechanical).Select(x=>new H5057RltDefinition(x.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"Fixture ordinary LE, comparison input",SourceInputsClosed:true,SourceNote:"H5057 residential default SFP, heating-only LE comparison",SfpUsageClass:p.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse?H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily:H5057SfpUsageClass.CentralMultiFamily,UseNormativeDefaultSfp:true,DailyRltHoursOverride:H5056ActualReferenceMethod.IsInfrared(def)||H5056ActualReferenceMethod.UsesIndependentBaseCalendar(def)?24:profile.DailyRltHours??profile.DailyUsageHours){ResidentialMechanicalNightVentilation=false}).ToArray();
        if(H5056ActualReferenceMethod.IsTertiary(def)&&!H5056ActualReferenceMethod.IsTwoPipe(def))
        {
            var row=H5056DhwLossCatalog.Resolve(def.Preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Declared local tertiary comparison topology"};
            def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"LOCAL-TERTIARY",row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:row.Source)};
        }
        if(H5056HeatingGenerationCatalog.TryResolve(def.Preset,out var gen)&&gen.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary)
        {
            var row=H5056DhwLossCatalog.Resolve(def.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Explicit historical insulation comparison input; era unspecified in table"};
            def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"REF7-FW-"+z.Id.Value,"Declared comparison input, not confirmed installation era"),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,SourceId:row.Source)};
        }
        H5056LocalHeatPumpEquipment? hpEquipment=null;
        var hp=H5056ActualReferenceMethod.IsElectricalHeatPump(def);
        var local=H5056ActualReferenceMethod.UsesLocalServiceCalendar(def);
        if(local)
        {
            var gw=def.Preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
            var solar=H5056ActualReferenceMethod.IsSolarWoodchip(def);
            var row=H5056DhwLossCatalog.Resolve(def.Preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Existing REF7 source-compatible local service topology"};
            def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,gw?H5056DhwGeneratorConnection.IndependentDirectElectric:H5056DhwGeneratorConnection.SharedHeatingGenerator,"LOCAL-SERVICE",row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:row.Source)};
            if(!gw)def=def with {HeatingDistributionAuthoring=def.HeatingDistributionAuthoring! with {BranchInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025},HeatingStorageAuthoring=solar?new H5056HeatingStorageAuthoringDefinition(HasSolarRegister:true,SolarRegisterConnectionsInsulated:true,SourceId:"Explicit solar register comparison input"):new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:200,Location:H5056PipeLocation.Conditioned,TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,SourceId:"Explicit boiler-buffer comparison input"){PhysicalStorageId="LOCAL-HEATING-BUFFER"}};
            if(hp)
            {
                hpEquipment=new H5056LocalHeatPumpEquipment("Declared Table45/47 comparison ratings and ventilation input",gw?12:8,gw?0:200,gw?0:384,gw?0:8,192*2.6*.8*.28*1500/3600/1000);
                def=def with {Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:hpEquipment.NominalHeatPumpKilowatts)};
                if(!gw)def=def with {DhwTopology=def.DhwTopology! with {LossInput=def.DhwTopology!.LossInput with {StorageVolumeLitres=hpEquipment.DhwStorageLitres}},HeatingStorageAuthoring=def.HeatingStorageAuthoring! with {ExplicitVolumeLitres=hpEquipment.HeatingBufferLitres}};
            }
        }
        if(H5056ActualReferenceMethod.IsGasAbsorption(def))
        {
            var row=H5056DhwLossCatalog.Resolve(def.Preset) with {LocalStorageUnitCount=36, StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,DistributionAndRiserApplicable=false,StorageLocation=H5056PipeLocation.Unconditioned,GrossFloorAreaPerSystemSquareMetres=null,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Declared central gas HP/local storage comparison configuration; source open"};
            def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"GAS-CENTRAL",row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:row.Source),Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:220)};
        }
        if(def.Preset==H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler || (physicalBatch && def.Preset==H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler) || H5056ActualReferenceMethod.IsInfrared(def))
        {
            var row=H5056DhwLossCatalog.Resolve(def.Preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Declared local-only DHW comparison topology; source open"};
            def=def with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.IndependentDirectElectric,"LOCAL-DHW-"+z.Id.Value,row.Source)};
        }
        if(H5056ActualReferenceMethod.IsRoom(def))def=def with {ReconcilePositiveH5050DemandWithZeroHeatingFraction=true};
        H5056ComparisonClimateClasses Classes(ClimateBasis basis)
        {
            var data=JsonSerializer.Deserialize<Dictionary<string,double[][]>>(File.ReadAllText(Path.Combine(root,"validation","REF7C","comparison_climate.json")))!;
            var key=basis==ClimateBasis.Site?"SK":"RK";
            return new H5056ComparisonClimateClasses("Archived AP hourly frequency, "+key+"; not independent Annex C",data[key],basis);
        }
        request=request with {HeatingDhwDefinitions=new[]{def},RltDefinitions=local?Array.Empty<H5057RltDefinition>():fans,Policies=request.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours}};
        if(physicalBatch)
        {
            try
            {
                var source=new H5056InstalledCatalogInputs("REF9Q source-compatible declared equipment",benchmark,-13.4,
                    ReferenceTemperatureClasses:hp||H5050ReferenceComparisonMethod.NeedsClimateClasses(def)?Classes(ClimateBasis.Reference):null,
                    SiteTemperatureClasses:hp||H5050ReferenceComparisonMethod.NeedsClimateClasses(def)?Classes(ClimateBasis.Site):null,LocalHeatPumpEquipment:hpEquipment);
                var selection=new H5056InstalledPhysicalSelection(z.Id,def.SourceId,H5056PhysicalOperatorResolution.DescribeLegacyOperator(def.Preset),source,
                    def.Overrides,def.DwellingUnitContext,def.DhwTopology,def.HeatingDistributionAuthoring,def.HeatingStorageAuthoring,def.PhotovoltaicPeakPowerPartition);
                var project=request.Project with {RegulatoryContext=request.Project.RegulatoryContext with {AssessmentType=benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation?AssessmentType.MajorRenovation:AssessmentType.NewBuilding}};
                var authored=request with {Project=project,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>(),InstalledPhysicalSelection=selection};
                var run=new At2025EawCalculationOrchestrator().Calculate(authored);
                var execution=run.InstalledCatalogExecution??throw new InvalidOperationException("Missing physical execution receipt");
                var inventory=run.SixStateProduction;
                if(inventory.States.Count!=6 || inventory.States.Select(x=>x.Scenario).Distinct().Count()!=6 || inventory.AllSixSourceClosed || inventory.States.Any(x=>x.PublishedEnergy is null&&x.Holds.Count==0))throw new InvalidOperationException("H39 invalid unified state inventory");
                sixStateInventory.Add(new{c.Id,Receipt=inventory});
                File.WriteAllText(Path.Combine(outDir,"ref12h39-six-state-inventory.json"),JsonSerializer.Serialize(sixStateInventory,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                var statesPhysical=execution.EnumerateStates().Where(x=>x.Result.ComparativeH5050 is not null).Select(x=>x.Result.ComparativeH5050!).ToArray();
                foreach(var e in execution.EnumerateStates().Where(x=>x.Kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate))
                {
                    var zref=e.Run?.MonthlyDemand?.Zones.SingleOrDefault();
                    if(zref is not null)h40RefThermalRows.Add(new {c.Id,Scenario=e.Kind,Heating=zref.HeatingDemand.ToArray(),Loss=zref.HeatTransferHeating.ToArray(),Gains=zref.HeatGainsHeating.ToArray(),A=zref.NumericalParameterHeating.ToArray()});
                }
                File.WriteAllText(Path.Combine(outDir,"ref12h40-ref-thermal-inventory.json"),JsonSerializer.Serialize(h40RefThermalRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                if(run.H5050FinalEnergy is {} energy && (energy.SourceSurfaceClosed||energy.H5050_2NumericallyAccepted||energy.Requirements.Any(x=>x.NormativeLimitAvailable||x.IsCompliant)))throw new InvalidOperationException("REF12E false statutory admission");
                var batch=run.H5050FinalEnergy?.BatchValidatedProduction;
                if(batch is not null && (statesPhysical.Length!=6||batch.ExecutedStates.Count!=6||batch.StrictSourceHolds.Count==0))throw new InvalidOperationException("REF12E inconsistent batch receipt");
                // Compare targets only AFTER the ordinary Calculate invocation.
                var actualChecks=statesPhysical.Where(s=>s.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).Select(s=>new {
                    s.Scenario,Target=ResolveTarget(targets[c.OracleCombination],s.Scenario==H5050ScenarioKind.RealReferenceClimate?"reference":"site"),
                    Value=new Metrics(s.FinalEnergyKilowattHoursPerSquareMetreYear,s.PrimaryEnergyKilowattHoursPerSquareMetreYear,s.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,s.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,s.CarbonDioxideEquivalentKilogramsPerSquareMetreYear)}).ToArray();
                if(def.Preset==H5056HeatingDhwPreset.EfhWorstCase && (argsH37 || run.H5050FinalEnergy?.ActualPairValidatedProduction is not null))
                {
                    var receipt=run.H5050FinalEnergy?.ActualPairValidatedProduction;
                    if(receipt is null)throw new Exception("H37 AP-equivalent admission absent: "+string.Join(";",execution.EnumerateStates().Where(x=>x.Run!=null).Select(x=>x.Kind+":"+string.Join(",",x.Run!.H5056HeatingDhw?.Zones.Single().Readiness.OpenFindings??Array.Empty<string>()))));
                    var solver=new At2025EawCalculationOrchestrator();
                    var reverse=solver.Calculate(authored with {ClimateBasis=ClimateBasis.Site});
                    var defaultPolicy=solver.Calculate(authored with {Policies=authored.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours}});
                    bool explicitRejected=false;
                    try { explicitRejected=solver.Calculate(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {IncludeComparativeEnergy=true,IncludeAllClimateStates=true}}}).H5050FinalEnergy?.ActualPairValidatedProduction is null; } catch(InvalidOperationException){explicitRejected=true;}
                    var actual=statesPhysical.Where(s=>s.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).ToArray();
                    bool Equal(EawOrchestrationResult other)=>other.H5050FinalEnergy?.ActualPairValidatedProduction is not null && actual.All(x=>other.H5050FinalEnergy.Scenarios.Single(y=>y.Scenario==x.Scenario).FinalEnergyDemand.ToArray().SequenceEqual(x.FinalEnergyDemand.ToArray()));
                    if(!Equal(reverse)||!Equal(defaultPolicy)||!explicitRejected)throw new Exception("H37 AP-equivalent reverse/default/comparison control");
                    File.WriteAllText(Path.Combine(outDir,"ref12h37-ap-equivalent.json"),JsonSerializer.Serialize(new{Receipt=receipt,Actual=actual,ReverseParity=true,DefaultPolicyParity=true,ExplicitComparisonRejected=true},new JsonSerializerOptions{WriteIndented=true}));
                    Console.WriteLine("REF12H37 AP-equivalent engineering admission PASS");
                }
                if(H5056ActualReferenceMethod.IsRoom(def))
                {
                    var entries=execution.EnumerateStates().Where(x=>x.Kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate).ToArray();
                    var proof=entries.Select(x=>new {x.Kind,IndependentRun=x.Run is not null && !ReferenceEquals(x.Run,execution.ActualRun) && !ReferenceEquals(x.Run,execution.OtherActualOnly?.ActualRun),
                        Eq9Trace=x.Run?.Ventilation?.Trace.Entries.Any(e=>e.StepId=="H5050_EQ9_REFERENCE_VENTILATION")??false,
                        x.Result.ComparativeH5050}).ToArray();
                    if(entries.Length!=2||proof.Any(x=>!x.IndependentRun||!x.Eq9Trace||x.ComparativeH5050 is null))throw new Exception("REF12H9 missing independent local reference trace");
                    var mixed=execution.ReferenceRun?.ReferenceComparison?.MixedServiceComparison??throw new Exception("REF12H9 missing existing mixed RK receipt");
                    localRefRows.Add(new {c.Id,Proof=proof,AllowableRk=new {Heating=mixed.HeatingComponent,Dhw=mixed.DhwComponent,OverCapacityCells=mixed.ClimateIntervals.Cells.Count(x=>x.OverCapacity),MaximumFC=mixed.ClimateIntervals.Cells.Max(x=>x.FC),DiagnosticOnly=true}});
                    File.WriteAllText(Path.Combine(outDir,"ref12h9-local-ref.json"),JsonSerializer.Serialize(localRefRows,new JsonSerializerOptions{WriteIndented=true}));
                    var rkMixed=statesPhysical.SingleOrDefault(v=>v.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
                    var skMixed=statesPhysical.SingleOrDefault(v=>v.Scenario==H5050ScenarioKind.AllowableSiteClimate);
                    if(mixed.ClimateIntervals.Cells.Any(v=>v.OverCapacity) && rkMixed is not null)throw new Exception("REF12H10 mixed overload published");
                    if(rkMixed is not null && !rkMixed.HeatingEnergyDemand.ToArray().SequenceEqual(mixed.HeatingEnergyDemand))throw new Exception("REF12H10 mixed HEB regression");
                    if(source.SiteTemperatureClasses is not null && skMixed is null && !run.Diagnostics.Any(d=>d.Code=="REF12H10_MIXED_ZUL_SK_HOLD"))throw new Exception("REF12H40 independent mixed SK attempt missing");
                    var rkState=inventory.States.Single(x=>x.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
                    var skState=inventory.States.Single(x=>x.Scenario==H5050ScenarioKind.AllowableSiteClimate);
                    if(mixed.ClimateIntervals.Cells.Any(v=>v.OverCapacity) && (rkState.OverCapacityAccountingCandidate is not {IsComplete:false} || rkState.PublishedEnergy is not null || rkState.MixedCapacity is null || !rkState.OverCapacityAccountingCandidate.HeatingEnergyDemand.ToArray().SequenceEqual(mixed.HeatingEnergyDemand)))throw new Exception("REF12H40 missing isolated RK accounting");
                    if(skState.OverCapacityAccountingCandidate is not null)throw new Exception("REF12H40 unqualified SK accounting candidate");
                    if(skState.MixedCapacity is not null && (skState.ZulSiteCapacityAuthority is not {ObservedOverCapacityIntervals:>0,MaximumObservedLoadFactor:>1,LocalSiteDesignCandidateKw:null} || skState.PublishedEnergy is not null || skState.ZulSiteCapacityAuthority.FixedRkRatingKw!=skState.MixedCapacity.DeclaredRatingKw))throw new Exception("REF12H41 missing mixed site rating authority");
                    mixedRows.Add(new {c.Id,SourceSk=source.SiteTemperatureClasses?.SourceId,FixedRkHeatingPower=execution.ReferenceRun!.ReferenceComparison!.CombinedPowerKw,FixedRkDhwHeatPumpPower=mixed.DhwBenchmark.CombinedPowerKw,RkOverCapacity=mixed.ClimateIntervals.Cells.Count(v=>v.OverCapacity),Rk=rkMixed,Sk=skMixed,SkHolds=run.Diagnostics.Where(d=>d.Code=="REF12H10_MIXED_ZUL_SK_HOLD").Select(d=>d.Message).ToArray()});
                    File.WriteAllText(Path.Combine(outDir,"ref12h10-mixed-zul.json"),JsonSerializer.Serialize(mixedRows,new JsonSerializerOptions{WriteIndented=true}));
                }
                var actualPair=run.H5050FinalEnergy?.ActualPairValidatedProduction;
                if(actualPair is not null && !actualPair.StrictSourceHolds.Contains("H5050_AP_EQUIVALENT_EEB_TABLE_DISCREPANCY"))
                {
                    if(batch is not null||statesPhysical.Length is not (2 or 4)||actualPair.ExecutedStates.Count!=2||actualPair.StrictSourceHolds.Count==0||
                        actualChecks.Any(x=>new[]{(x.Value.Eeb,x.Target.Eeb),(x.Value.Peb,x.Target.Peb),(x.Value.NonRen,x.Target.NonRen),(x.Value.Ren,x.Target.Ren),(x.Value.Co2,x.Target.Co2)}.Any(v=>Math.Abs(v.Item1-v.Item2)>.00501)))
                        throw new Exception("REF12H7 invalid Actual pair admission or oracle mismatch");
                    var explicitComparison=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {IncludeComparativeEnergy=true}}});
                    if(explicitComparison.H5050FinalEnergy?.ActualPairValidatedProduction is not null)throw new Exception("REF12H7 explicit comparison admitted");
                    var otherBasis=new At2025EawCalculationOrchestrator().Calculate(authored with {ClimateBasis=ClimateBasis.Site});
                    if(otherBasis.H5050FinalEnergy?.ActualPairValidatedProduction is not {} reverse||!reverse.ExecutedStates.SequenceEqual(actualPair.ExecutedStates)||
                        otherBasis.H5050FinalEnergy.Scenarios.Any(v=>!v.FinalEnergyDemand.ToArray().SequenceEqual(statesPhysical.Single(x=>x.Scenario==v.Scenario).FinalEnergyDemand.ToArray())))throw new Exception("REF12H7 reverse climate mismatch");
                    var defaultPolicy=new At2025EawCalculationOrchestrator().Calculate(authored with {Policies=authored.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours}});
                    if(defaultPolicy.H5050FinalEnergy?.ActualPairValidatedProduction is null||defaultPolicy.H5050FinalEnergy.Scenarios.Any(v=>!v.FinalEnergyDemand.ToArray().SequenceEqual(statesPhysical.Single(x=>x.Scenario==v.Scenario).FinalEnergyDemand.ToArray())))throw new Exception("REF12H7 default production policy did not activate qualified route");
                    var implicitTopology=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=selection with {DhwTopology=null}});
                    if(implicitTopology.H5050FinalEnergy?.ActualPairValidatedProduction is not null)throw new Exception("REF12H7 implicit DHW owner admitted");
                    actualPairRows.Add(new {c.Id,Receipt=actualPair,ActualChecks=actualChecks,ExplicitComparisonRejected=true,ReverseClimateParity=true,DefaultPolicyParity=true,ImplicitOwnerNotAdmitted=true});
                }
                File.WriteAllText(Path.Combine(outDir,"ref12h7-actual-pairs.json"),JsonSerializer.Serialize(actualPairRows,new JsonSerializerOptions{WriteIndented=true}));
                if(execution.AllowableSiteCapacityHold is not null)
                {
                    var admission=run.H5050FinalEnergy?.CapacityHeldActualValidatedProduction;
                    var matched=actualChecks.All(x=>new[]{(x.Value.Eeb,x.Target.Eeb),(x.Value.Peb,x.Target.Peb),(x.Value.NonRen,x.Target.NonRen),(x.Value.Ren,x.Target.Ren),(x.Value.Co2,x.Target.Co2)}.All(v=>Math.Abs(v.Item1-v.Item2)<=.00501));
                    if(admission is not null)
                    {
                        if(!matched||statesPhysical.Length!=5||!admission.ExecutedStates.SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})||batch is not null)throw new Exception("REF12H8 Actual admission mismatch");
                        var reversed=new At2025EawCalculationOrchestrator().Calculate(authored with {ClimateBasis=ClimateBasis.Site});
                        if(reversed.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is null||reversed.H5050FinalEnergy.Scenarios.Any(v=>!v.FinalEnergyDemand.ToArray().SequenceEqual(statesPhysical.Single(x=>x.Scenario==v.Scenario).FinalEnergyDemand.ToArray())))throw new Exception("REF12H8 reverse climate parity");
                        var defaultPolicy=new At2025EawCalculationOrchestrator().Calculate(authored with {Policies=authored.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours}});
                        if(defaultPolicy.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is null||defaultPolicy.H5050FinalEnergy.Scenarios.Any(v=>!v.FinalEnergyDemand.ToArray().SequenceEqual(statesPhysical.Single(x=>x.Scenario==v.Scenario).FinalEnergyDemand.ToArray())))throw new Exception("REF12H8 default route parity");
                        var explicitComparison=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {IncludeComparativeEnergy=true,IncludeAllClimateStates=true}}});
                        if(explicitComparison.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is not null)throw new Exception("REF12H8 explicit comparison admitted");
                        bool implicitOwnerBlocked=false;
                        try { var invalidOwner=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=selection with {DhwTopology=null}}); implicitOwnerBlocked=invalidOwner.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is null; } catch(InvalidOperationException){implicitOwnerBlocked=true;}
                        if(!implicitOwnerBlocked)throw new Exception("REF12H8 implicit DHW owner admitted");
                    }
                    var siteState=inventory.States.Single(x=>x.Scenario==H5050ScenarioKind.AllowableSiteClimate);
                    if(execution.AllowableSiteThermalHold is {} thermal && (siteState.ZulSiteCapacityAuthority is not {ObservedOverCapacityIntervals:null,MaximumObservedLoadFactor:null,FirstFailure:not null} || siteState.PublishedEnergy is not null || siteState.ZulSiteCapacityAuthority.FixedRkRatingKw!=thermal.FrozenReferenceRatingKw || siteState.ZulSiteCapacityAuthority.LocalSiteDesignCandidateKw!=thermal.LocalDesignCandidateKw))throw new Exception("REF12H41 missing site rating authority");
                    capacityHeldRows.Add(new {c.Id,Admission=admission,ActualMetricsMatch=matched,ActualOpenFindings=execution.EnumerateStates().Where(x=>x.Kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).Select(x=>x.Run?.H5056HeatingDhw?.Zones.Single().Readiness.OpenFindings).ToArray(),PhysicalInput=selection,Hold=execution.AllowableSiteCapacityHold,Thermal=execution.AllowableSiteThermalHold,ReverseAndDefaultParity=admission is not null,ExplicitComparisonIsolated=admission is not null,ImplicitDhwOwnerRejected=admission is not null});
                    // Previously documented conditional installed rating, not a normative default.
                    if(hpEquipment is {} eq)
                    {
                        var declared=new H5050DeclaredReferenceHeatPumpRating(eq.NominalHeatPumpKilowatts,"REF11N conditional installed rating; "+eq.SourceId+"; air/water rating-point equivalence not proven");
                        var trial=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {DeclaredReferenceHeatPumpRating=declared}}});
                        var te=trial.InstalledCatalogExecution??throw new Exception("REF12H8 rating trial missing execution");
                        var ts=trial.H5050FinalEnergy??throw new Exception("REF12H8 missing conditional carrier result");
                        if(ts.Scenarios.Count!=6||ts.SourceSurfaceClosed||ts.H5050_2NumericallyAccepted||ts.BatchValidatedProduction is not null||ts.CapacityHeldActualValidatedProduction is not null||te.AllowableSiteCapacityHold is not null||te.AllowableSite is null||te.ReferenceRun?.ReferenceComparison?.DeclaredReferenceHeatPumpRating!=declared||te.ReferenceRun?.ReferenceComparison?.CombinedPowerKw!=declared.NominalThermalKilowatts||ts.Scenarios.Where(v=>v.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)).Any(v=>!v.FinalEnergyDemand.ToArray().SequenceEqual(statesPhysical.Single(x=>x.Scenario==v.Scenario).FinalEnergyDemand.ToArray())))throw new Exception("REF12H8 conditional rating trial isolation");
                        physicalRatingTrials.Add(new {c.Id,Rating=declared,States=ts.Scenarios,StatutoryAdmission=false,ActualAndRefUnchanged=true});
                    }
                    File.WriteAllText(Path.Combine(outDir,"ref12h8-capacity-held.json"),JsonSerializer.Serialize(capacityHeldRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                    File.WriteAllText(Path.Combine(outDir,"ref12h8-conditional-ratings.json"),JsonSerializer.Serialize(physicalRatingTrials,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                    Console.WriteLine($"REF12H8 | {c.Id} | actual match={matched} | actual admission={admission is not null}");
                }
                physicalRows.Add(new {c.Id,Status="EXECUTED",Scope=selection.Equipment.GeneratorKind.ToString(),States=statesPhysical,Validated=run.H5050FinalEnergy?.ValidatedProduction is not null,BatchValidatedProduction=batch,Hold=execution.AllowableSiteCapacityHold,ActualChecks=actualChecks});
                if(h36)
                {
                    // Test-only AP physical input, separate from normative 6.44 kWp fixture.
                    using var ap=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","REF11P","ap_pv_inputs.json")));
                    var a=ap.RootElement.GetProperty(c.Id);
                    var partition=new H5056PhotovoltaicPeakPowerPartition(a.GetProperty("solargebotKwp").GetDouble(),a.GetProperty("baseKwp").GetDouble(),0);
                    using var storageEvidence=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","REF11Q","ap_storage_inputs.json")));
                    var b=storageEvidence.RootElement.GetProperty(c.Id);
                    var battery=new H5050DeclaredElectricalStorage(b.GetProperty("capacityKwh").GetDouble(),b.GetProperty("chargeKw").GetDouble(),b.GetProperty("source").GetString()!);
                    var apSelection=selection with {PvPartition=partition,ClimateAndAssessment=source with {DeclaredElectricalStorage=battery}};
                    var apRequest=authored with {InstalledPhysicalSelection=apSelection};
                    var solver=new At2025EawCalculationOrchestrator();
                    var apRun=solver.Calculate(apRequest);
                    H5050ScenarioResult[] Actual(EawOrchestrationResult r)=>r.InstalledCatalogExecution!.EnumerateStates().Where(x=>x.Kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).Select(x=>x.Result.ComparativeH5050!).OrderBy(x=>x.Scenario).ToArray();
                    var av=Actual(apRun);
                    var mandateAdmission=apRun.H5050FinalEnergy?.CapacityHeldActualValidatedProduction;
                    var annualMandate=def.Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate;
                    if((mandateAdmission is not null)!=annualMandate)throw new Exception("H36 annual mandate admission scope");
                    if(annualMandate)
                    {
                        if(run.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is not null)throw new Exception("H36 unresolved partition admitted");
                        var reversed=solver.Calculate(apRequest with {ClimateBasis=ClimateBasis.Site});
                        if(reversed.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is null||Actual(reversed).Zip(av,(a1,a2)=>a1.Scenario==a2.Scenario&&a1.FinalEnergyDemand.ToArray().SequenceEqual(a2.FinalEnergyDemand.ToArray())).Any(x=>!x))throw new Exception("H36 reversed climate admission");
                        var noBattery=solver.Calculate(apRequest with {InstalledPhysicalSelection=apSelection with {ClimateAndAssessment=apSelection.ClimateAndAssessment with {DeclaredElectricalStorage=null}}});
                        if(noBattery.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is not null)throw new Exception("H36 missing storage owner admitted");
                        var explicitCompare=solver.Calculate(apRequest with {InstalledPhysicalSelection=apSelection with {ClimateAndAssessment=apSelection.ClimateAndAssessment with {IncludeComparativeEnergy=true,IncludeAllClimateStates=true}}});
                        if(explicitCompare.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is not null)throw new Exception("H36 explicit comparison admitted");
                    }
                    if(annualMandate && av.Any(x=>{var t=ResolveTarget(targets[c.OracleCombination],x.Scenario==H5050ScenarioKind.RealReferenceClimate?"reference":"site");return new[]{x.FinalEnergyKilowattHoursPerSquareMetreYear-t.Eeb,x.PrimaryEnergyKilowattHoursPerSquareMetreYear-t.Peb,x.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear-t.NonRen,x.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear-t.Ren,x.CarbonDioxideEquivalentKilogramsPerSquareMetreYear-t.Co2}.Any(v=>Math.Abs(v)>.00501);}))throw new Exception("H36 annual mandate numeric parity");
                    if(av.Length!=2||av.Any(x=>x.IsComplete||x.PhotovoltaicAllocation is not {ElectricalStoragePresent:true,BatteryDispatchSourceClosed:false})||apRun.H5050FinalEnergy is not {SourceSurfaceClosed:false,H5050_2NumericallyAccepted:false})throw new Exception("H36 AP physical PV contract");
                    foreach(var x in av)if(!x.HeatingEnergyDemand.ToArray().SequenceEqual(statesPhysical.Single(v=>v.Scenario==x.Scenario).HeatingEnergyDemand.ToArray()))throw new Exception("H36 PV changed HEB");
                    var rows=Enumerable.Range(0,12).Select(i=>new H5050ConversionFactors(1.2+i*.02,.2+i*.02,1,50+i,"H36 synthetic independent test only")).ToArray();
                    var h36Profile=new H5050ConversionFactorProfile(H5050EnergyCarrier.Electricity,rows,"H36 synthetic independent test only");
                    var factSelection=apSelection with {ClimateAndAssessment=apSelection.ClimateAndAssessment with {ElectricityMonthlyFactors=h36Profile}};
                    var factorRun=solver.Calculate(apRequest with {InstalledPhysicalSelection=factSelection});
                    if(factorRun.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is not null)throw new Exception("H36 synthetic monthly factors admitted");
                    var fv=Actual(factorRun);
                    if(fv.Length!=2)throw new Exception("H36 ordinary monthly factor route did not execute both climates");
                    foreach(var x in fv){
                        var old=av.Single(v=>v.Scenario==x.Scenario);
                        if(x.IsComplete||!x.FinalEnergyDemand.ToArray().SequenceEqual(old.FinalEnergyDemand.ToArray())||!x.HeatingEnergyDemand.ToArray().SequenceEqual(old.HeatingEnergyDemand.ToArray()))throw new Exception("H36 factor route changed physical energy");
                        for(int m=0;m<12;m++)if(Math.Abs(x.PrimaryEnergyDemand[m]-x.FinalEnergyDemand[m]*rows[m].PrimaryTotal)>1e-6||Math.Abs(x.PrimaryEnergyNonRenewable[m]-x.FinalEnergyDemand[m]*rows[m].PrimaryNonRenewable)>1e-6||Math.Abs(x.PrimaryEnergyRenewable[m]-x.FinalEnergyDemand[m]*rows[m].PrimaryRenewable)>1e-6||Math.Abs(x.CarbonDioxideEquivalentKilograms[m]-x.FinalEnergyDemand[m]*rows[m].CarbonDioxideEquivalentGramsPerKilowattHour/1000)>1e-6)throw new Exception("H36 monthly factor identity");
                    }
                    bool rejected=false;
                    try{_=solver.Calculate(apRequest with {InstalledPhysicalSelection=factSelection with {ClimateAndAssessment=factSelection.ClimateAndAssessment with {ElectricityMonthlyFactors=h36Profile with {MonthlyFactors=rows.Take(11).ToArray()}}}});}catch(InvalidOperationException){rejected=true;}
                    if(!rejected)throw new Exception("H36 11-row profile accepted");
                    bool legacyRejected=false;
                    try{_=solver.Calculate(apRequest with {InstalledPhysicalSelection=factSelection with {ClimateAndAssessment=factSelection.ClimateAndAssessment with {LegacyHebOnly=true,DeclaredElectricalStorage=null}}});}catch(InvalidOperationException){legacyRejected=true;}
                    if(!legacyRejected)throw new Exception("H36 HEB-only factor owner accepted");
                    if(argsH37 && !annualMandate)
                    {
                        var apProfile=H5050MonthlyConversionFactorCatalog.ResolveAp2025Electricity();
                        var monthlySelection=apSelection with {ClimateAndAssessment=apSelection.ClimateAndAssessment with {ElectricityMonthlyFactors=apProfile}};
                        var monthlyRequest=apRequest with {InstalledPhysicalSelection=monthlySelection};
                        var monthlyRun=solver.Calculate(monthlyRequest);
                        File.WriteAllText(Path.Combine(outDir,"ref12h39-monthly-pv-inventory.json"),JsonSerializer.Serialize(new{c.Id,Receipt=monthlyRun.SixStateProduction},new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                        var mv=Actual(monthlyRun);
                        var admitted=monthlyRun.H5050FinalEnergy?.CapacityHeldActualValidatedProduction;
                        if(admitted is null||!admitted.StrictSourceHolds.Contains("H5050_AP_MONTHLY_CONVERSION_AUTHORITY_ONLY")||mv.Length!=2)throw new Exception("H37 recovered monthly profile admission absent");
                        foreach(var x in mv){
                            var old=av.Single(v=>v.Scenario==x.Scenario);
                            if(x.IsComplete||!x.FinalEnergyDemand.ToArray().SequenceEqual(old.FinalEnergyDemand.ToArray())||!x.HeatingEnergyDemand.ToArray().SequenceEqual(old.HeatingEnergyDemand.ToArray()))throw new Exception("H37 profile altered physical energy");
                            for(int m=0;m<12;m++){var f=apProfile.MonthlyFactors[m];if(Math.Abs(x.PrimaryEnergyDemand[m]-x.FinalEnergyDemand[m]*f.PrimaryTotal)>1e-6||Math.Abs(x.PrimaryEnergyNonRenewable[m]-x.FinalEnergyDemand[m]*f.PrimaryNonRenewable)>1e-6||Math.Abs(x.PrimaryEnergyRenewable[m]-x.FinalEnergyDemand[m]*f.PrimaryRenewable)>1e-6||Math.Abs(x.CarbonDioxideEquivalentKilograms[m]-x.FinalEnergyDemand[m]*f.CarbonDioxideEquivalentGramsPerKilowattHour/1000)>1e-6)throw new Exception("H37 recovered monthly factor identity");}
                            var target=ResolveTarget(targets[c.OracleCombination],x.Scenario==H5050ScenarioKind.RealReferenceClimate?"reference":"site");
                            if(new[]{x.PrimaryEnergyKilowattHoursPerSquareMetreYear-target.Peb,x.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear-target.NonRen,x.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear-target.Ren,x.CarbonDioxideEquivalentKilogramsPerSquareMetreYear-target.Co2}.Any(v=>Math.Abs(v)>.00501))throw new Exception("H37 source factor oracle discrepancy");
                        }
                        var reversed=solver.Calculate(monthlyRequest with {ClimateBasis=ClimateBasis.Site});
                        if(reversed.H5050FinalEnergy?.CapacityHeldActualValidatedProduction is null||!Actual(reversed).Zip(mv,(x,y)=>x.Scenario==y.Scenario&&x.PrimaryEnergyDemand.ToArray().SequenceEqual(y.PrimaryEnergyDemand.ToArray())).All(v=>v))throw new Exception("H37 reverse monthly parity");
                        File.WriteAllText(Path.Combine(outDir,"ref12h37-ap-monthly.json"),JsonSerializer.Serialize(new{Profile=apProfile,Admission=admitted,Actual=mv,Identities=96,ReverseParity=true,StatutoryAdmission=false},new JsonSerializerOptions{WriteIndented=true}));
                        Console.WriteLine("REF12H37 AP monthly source factors and Actual pair PASS");
                    }
                    File.WriteAllText(Path.Combine(outDir,"ref12h39-pv-"+c.Id+"-inventory.json"),JsonSerializer.Serialize(new{c.Id,Receipt=solver.Calculate(apRequest).SixStateProduction},new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                    h36Rows.Add(new{c.Id,Partition=partition,Battery=battery,Admission=mandateAdmission,Actual=av,SyntheticMonthlyFactors=h36Profile,MonthlyFactorActual=fv,NegativeRejected=rejected,LegacyHebOnlyRejected=legacyRejected,ReverseClimateAndOwnershipControls=annualMandate,StatutoryAdmission=false});
                    File.WriteAllText(Path.Combine(outDir,"ref12h36-ap-pv.json"),JsonSerializer.Serialize(h36Rows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
                    Console.WriteLine("REF12H36 AP PV / synthetic monthly settlement PASS | "+c.Id);
                }

                if(physicalRows.Count==1)
                {
                    var orch=new At2025EawCalculationOrchestrator();
                    void Reject(EawCalculationRequest invalid,string label)
                    {
                        try { _=orch.Calculate(invalid); } catch(InvalidOperationException) {Console.WriteLine("REF12E_NEGATIVE | "+label+" PASS");return;}
                        throw new Exception("REF12E negative accepted: "+label);
                    }
                    Reject(authored with {InstalledCatalogInputs=source},"dual input owner");
                    Reject(authored with {InstalledPhysicalSelection=selection with {ZoneId=new ZoneId("wrong-zone")}},"wrong zone");
                    Reject(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {DesignBenchmark=benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation?H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding:H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation}}},"wrong benchmark");
                    Reject(authored with {HeatingDhwDefinitions=new[]{def}},"conflicting owner");
                    var explicitComparison=orch.Calculate(authored with {InstalledPhysicalSelection=null,HeatingDhwDefinitions=new[]{selection.Materialize()},InstalledCatalogInputs=source with {IncludeComparativeEnergy=true,IncludeAllClimateStates=true}});
                    if(explicitComparison.H5050FinalEnergy?.BatchValidatedProduction is not null)throw new Exception("REF12E explicit comparison admitted");
                    var explicitTyped=orch.Calculate(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {IncludeComparativeEnergy=true,IncludeAllClimateStates=true}}});
                    if(explicitTyped.H5050FinalEnergy?.BatchValidatedProduction is not null)throw new Exception("REF12E explicitly comparative typed selection admitted");
                    Console.WriteLine("REF12E_NEGATIVE | explicit comparative catalog and typed routes isolated PASS");
                }
                if(physicalStorage && selection.Equipment.Services.HasFlag(H5056SystemFeature.Photovoltaics))
                {
                    using var storageEvidence=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","REF11Q","ap_storage_inputs.json")));
                    if(storageEvidence.RootElement.TryGetProperty(c.Id,out var b))
                    {
                        var storage=new H5050DeclaredElectricalStorage(b.GetProperty("capacityKwh").GetDouble(),b.GetProperty("chargeKw").GetDouble(),b.GetProperty("source").GetString()!);
                        var withBattery=selection with {ClimateAndAssessment=source with {DeclaredElectricalStorage=storage}};
                        var trial=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=withBattery});
                        var tr=trial.InstalledCatalogExecution??throw new InvalidOperationException("REF12F storage physical execution missing");
                        var posted=tr.EnumerateStates().Where(x=>x.Result.ComparativeH5050 is not null).Select(x=>x.Result.ComparativeH5050!).ToArray();
                        if(tr.DeclaredElectricalStorage!=storage || posted.Length!=statesPhysical.Length ||
                            !posted.Zip(statesPhysical,(a,b)=>a.Scenario==b.Scenario && a.HeatingEnergyDemand.ToArray().SequenceEqual(b.HeatingEnergyDemand.ToArray()) && a.FinalEnergyDemand.ToArray().SequenceEqual(b.FinalEnergyDemand.ToArray())).All(x=>x) ||
                            posted.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate).Any(x=>x.PhotovoltaicAllocation is not {ElectricalStoragePresent:true,BatteryDispatchSourceClosed:false}) ||
                            trial.H5050FinalEnergy is not {SourceSurfaceClosed:false,H5050_2NumericallyAccepted:false,BatchValidatedProduction:null})
                            throw new InvalidOperationException("REF12F storage receipt or energy changed");
                        physicalStorageTrials.Add(new {c.Id,Storage=storage,States=posted.Length,SameEnergy=true,DispatchClosed=false,StatutoryAdmission=false});
                    }
                    else
                    {
                        bool rejected=false;
                        try { _=new At2025EawCalculationOrchestrator().Calculate(authored with {InstalledPhysicalSelection=selection with {ClimateAndAssessment=source with {DeclaredElectricalStorage=new H5050DeclaredElectricalStorage(15,2.5,"negative control")}}}); }
                        catch(InvalidOperationException e) when(e.Message.Contains("declared storage requires installed PV/storage topology")) {rejected=true;}
                        if(!rejected)throw new InvalidOperationException("REF12F storage-free system accepted storage declaration");
                        physicalStorageTrials.Add(new {c.Id,NoStorageRejected=true,StatutoryAdmission=false});
                    }
                    File.WriteAllText(Path.Combine(outDir,"ref12f-physical-storage.json"),JsonSerializer.Serialize(physicalStorageTrials,new JsonSerializerOptions{WriteIndented=true}));
                    Console.WriteLine("REF12F_STORAGE | "+c.Id+" | PASS");
                }
                Console.WriteLine($"REF12E | {c.Id} | {statesPhysical.Length} energy states | {selection.Equipment.GeneratorKind}");
            }
            catch(Exception e) when(e is InvalidOperationException or ArgumentException or NotSupportedException)
            {physicalRows.Add(new {c.Id,Status="HELD",Error=e.Message});Console.WriteLine($"REF12E | {c.Id} | HELD | {e.Message}");}
            File.WriteAllText(Path.Combine(outDir,"ref12e-physical-batch.json"),JsonSerializer.Serialize(physicalRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
            continue;
        }
        var states=new List<object>(); var failures=new List<string>(); double[]? zul=null; bool zulEnergy=false;
        foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
        {
            try
            {
                // -13.4 C is the already declared H5056 source fixture site design input.
                var source=new H5056InstalledCatalogInputs("REF9Q source-compatible declared equipment",benchmark,SiteDesignOutdoorTemperatureCelsius:-13.4,
                    ReferenceTemperatureClasses:hp||H5050ReferenceComparisonMethod.NeedsClimateClasses(def)?Classes(ClimateBasis.Reference):null,
                    SiteTemperatureClasses:hp||H5050ReferenceComparisonMethod.IsHeatPumpReference(def.Preset)?Classes(ClimateBasis.Site):null,LocalHeatPumpEquipment:hpEquipment){IncludeComparativeEnergy=true};
                var settings=source with {IncludeReferenceVentilation=H5050CatalogComparisonEnergy.SupportsReferenceVentilation(request)};
                var run=ref11k ? new At2025EawCalculationOrchestrator().Calculate(request with {ClimateBasis=climate,InstalledCatalogInputs=settings}).InstalledCatalogExecution
                    ?? throw new InvalidOperationException("Missing common Calculate installed catalog receipt")
                    : H5056InstalledCatalogMigration.Calculate(request with {ClimateBasis=climate},settings);
                if(ref11k)
                {
                    var published=run.ActualRun.H5050FinalEnergy;
                    var eligible=run.EnumerateStates().Select(x=>x.Result.ComparativeH5050).OfType<H5050ScenarioResult>().OrderBy(x=>x.Scenario).ToArray();
                    if(eligible.Length==0?published is not null:published is null||published.SourceSurfaceClosed||published.H5050_2NumericallyAccepted||
                        published.Requirements.Any(r=>r.NormativeLimitAvailable||r.IsCompliant)||!published.Scenarios.SequenceEqual(eligible)||published.Scenarios.Any(x=>x.IsComplete))
                        throw new InvalidOperationException("REF11T actual/HEB-only publication mismatch");
                    Console.WriteLine($"REF11T_SINGLE_PUBLICATION | {c.Id} | {climate} | {eligible.Length} independent energy states | nonstatutory PASS");
                }
                if(ref11k && climate==ClimateBasis.Reference)
                {
                    if(comparisons==0)
                    {
                        var orch=new At2025EawCalculationOrchestrator();
                        var conflict=false;
                        try { orch.Calculate(request with {InstalledCatalogInputs=settings,EnableApEquivalentRltCoolingComparison=true}); }
                        catch(InvalidOperationException e) when(e.Message.StartsWith("Installed catalog comparison requires exclusive source ownership")) { conflict=true; }
                        if(!conflict) throw new InvalidOperationException("REF11K conflicting operator accepted");
                        var cancelled=false;
                        try { orch.Calculate(request with {InstalledCatalogInputs=settings},new System.Threading.CancellationToken(true)); }
                        catch(OperationCanceledException) { cancelled=true; }
                        if(!cancelled) throw new InvalidOperationException("REF11K cancelled operator accepted");
                        Console.WriteLine("REF11K_GUARDS | exclusive ownership PASS; cancellation PASS");
                        var legacy=orch.Calculate(request with {InstalledCatalogInputs=source with {IncludeComparativeEnergy=false,LegacyHebOnly=true}});
                        if(legacy.InstalledCatalogExecution is not {} historical || historical.OtherClimate is not null || legacy.H5050FinalEnergy is not null || !historical.Actual.MonthlyHebKilowattHours.SequenceEqual(run.Actual.MonthlyHebKilowattHours))
                            throw new InvalidOperationException("REF11U explicit legacy HEB compatibility failed");
                        var legacyConflict=false;
                        try { (source with {LegacyHebOnly=true}).Freeze(); } catch(InvalidOperationException) {legacyConflict=true;}
                        if(!legacyConflict)throw new InvalidOperationException("REF11U conflicting legacy request accepted");
                        Console.WriteLine("REF11U_LEGACY | compatibility and exclusive mode PASS");

                    }
                    var ledgerStates=new Dictionary<H5050ScenarioKind,H5050ScenarioResult>();
                    string? hold=null;
                    if(settings.IncludeReferenceVentilation)
                    {
                        try
                        {
                            var six=new At2025EawCalculationOrchestrator().Calculate(request with {ClimateBasis=ClimateBasis.Reference,InstalledCatalogInputs=settings with {IncludeAllClimateStates=true,IncludeReferenceVentilation=false}}).InstalledCatalogExecution
                                ?? throw new InvalidOperationException("Missing common Calculate six-state receipt");
                            var second=six.OtherClimate??throw new InvalidOperationException("Missing independent other climate");
                            var published=six.ActualRun.H5050FinalEnergy??throw new InvalidOperationException("REF11T missing common H5050 output");
                            var expected=six.EnumerateStates().Select(x=>x.Result.ComparativeH5050!).OrderBy(x=>x.Scenario).ToArray();
                            if(published.SourceSurfaceClosed||published.H5050_2NumericallyAccepted||published.Requirements.Any(r=>r.NormativeLimitAvailable||r.IsCompliant)||
                                !published.Scenarios.SequenceEqual(expected)||published.Scenarios.Any(x=>x.IsComplete)||
                                six.ActualRun.GetReferenceCompatibleResult()!=six.Actual)
                                throw new InvalidOperationException("REF11T invalid common publication");
                            Console.WriteLine($"REF11T_COMMON_PUBLICATION | {c.Id} | {published.Scenarios.Count} independent energy states | nonstatutory PASS");
                            var automatic=new At2025EawCalculationOrchestrator().Calculate(request with {ClimateBasis=ClimateBasis.Reference,InstalledCatalogInputs=source with {IncludeComparativeEnergy=false}});
                            var automaticPublished=automatic.H5050FinalEnergy??throw new InvalidOperationException("REF11U automatic energy missing");
                            var comparisonOptions=new JsonSerializerOptions{NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
                            if(JsonSerializer.Serialize(automaticPublished.Scenarios,comparisonOptions)!=JsonSerializer.Serialize(published.Scenarios,comparisonOptions)||automaticPublished.SourceSurfaceClosed||automaticPublished.H5050_2NumericallyAccepted||JsonSerializer.Serialize(automaticPublished.Requirements,comparisonOptions)!=JsonSerializer.Serialize(published.Requirements,comparisonOptions)||automatic.InstalledCatalogExecution?.AllowableSiteCapacityHold!=six.AllowableSiteCapacityHold)
                                throw new InvalidOperationException("REF11U automatic catalog parity failed");
                            Console.WriteLine($"REF11U_AUTO_CATALOG | {c.Id} | {automaticPublished.Scenarios.Count} | PASS");
                            var allowable=published.Scenarios.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).ToArray();
                            foreach(var state in allowable)
                            {
                                var plant=state.ReferenceRequirementBoundary?.IndependentPlant;
                                var rows=state.Ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary).ToArray();
                                if(plant is null || plant.NormativeAdmission || state.ReferenceRequirementBoundary!.NormativeLimitAvailable || plant.ConditionalHeatingLedger is null || !rows.SequenceEqual(plant.ConditionalHeatingLedger.Flows) || !state.HeatingEnergyDemand.ToArray().SequenceEqual(plant.Heb!) || Enumerable.Range(0,12).Any(m=>Math.Abs(rows.Sum(f=>f.EnergyKilowattHours[m])-state.HeatingEnergyDemand[m])>1e-6))throw new InvalidOperationException("REF11V independent ownership mismatch");
                            }
                            var rk=allowable.Single(x=>x.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
                            var eligibleLimit=c.ExecutionKind==ExecutionKind.Residential && request.ExternalMonthlyConversionFactors.Count==0 && !published.Scenarios.Any(x=>x.PhotovoltaicAllocation is not null || x.Ledger.Flows.Any(f=>f.IsExport || f.Use is H5050EnergyUse.OnSiteGeneration or H5050EnergyUse.Export or H5050EnergyUse.PhotovoltaicTechnicalGeneration));
                            if(published.Requirements.Count!=(eligibleLimit?1:0))throw new InvalidOperationException("REF11V provisional limit count");
                            foreach(var r in published.Requirements)
                                if(r.NormativeLimitAvailable || r.NormativeAllowableFinalEnergy is not null || r.NormativeAllowablePrimaryEnergy is not null || r.IsCompliant || r.FinalEnergyCompliant || r.HeatingDemandCompliant || r.PrimaryEnergyCompliant || r.ExternalCoolingDemandCompliant || r.ReferenceRequirementBoundary!=rk.ReferenceRequirementBoundary || r.AllowableFinalEnergyKilowattHoursPerSquareMetreYear!=rk.FinalEnergyKilowattHoursPerSquareMetreYear || r.AllowablePrimaryEnergyKilowattHoursPerSquareMetreYear!=rk.PrimaryEnergyKilowattHoursPerSquareMetreYear)throw new InvalidOperationException("REF11V provisional limit mismatch");
                            Console.WriteLine($"REF11V_LEDGER | {c.Id} | {allowable.Length} | {published.Requirements.Count} | PASS");


                            if(six.AllowableSiteCapacityHold is {} capacity)
                            {
                                if(six.AllowableSite is not null || !six.ActualRun.Diagnostics.Any(d=>d.Code=="REF11P_ZUL_SK_CAPACITY_HOLD"))throw new InvalidOperationException("REF11P invalid capacity hold");
                                hold=capacity;
                                var thermal=six.AllowableSiteThermalHold??throw new InvalidOperationException("REF11R missing blocked thermal state");
                                siteThermalHolds.Add(new {c.Id,Capacity=capacity,Thermal=thermal,StatutoryAdmission=false});
                            }
                            foreach(var entry in six.EnumerateStates())
                            {
                                var s=entry.Result;
                                var energy=s.ComparativeH5050??throw new InvalidOperationException("Missing independent carrier ledger");
                                if(entry.Kind!=energy.Scenario)throw new InvalidOperationException("REF11Q shared state identity mismatch");
                                if(energy.IsComplete||s!.StatutoryAdmission||!energy.HeatingEnergyDemand.ToArray().SequenceEqual(s.MonthlyHebKilowattHours)||energy.Ledger.Flows.Any(f=>f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)))
                                    throw new InvalidOperationException("Invalid comparative state receipt");
                                ledgerStates.Add(energy.Scenario,energy);
                            }
                            if(ledgerStates.Count!=(hold is null?6:5) || (hold is not null && ledgerStates.ContainsKey(H5050ScenarioKind.AllowableSiteClimate)))throw new InvalidOperationException("Incorrect independent carrier settlement");
                            if(request.RltDefinitions.Count!=0)
                            {
                                foreach(var independent in new[]{six,second})
                                {
                                    var refRun=independent.ReferenceVentilationRun??throw new InvalidOperationException("Missing independently calculated LE reference run");
                                    var refResult=independent.ReferenceVentilation?.ComparativeH5050??throw new InvalidOperationException("Missing LE reference ledger");
                                    var refFans=refRun.H5057Rlt?.FanFinalEnergyHeating??throw new InvalidOperationException("Missing LE reference fan energy");
                                    if(refFans.AnnualSum<=0 || Enumerable.Range(0,12).Any(m=>Math.Abs(refResult.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[m])-refFans[m])>1e-8))
                                        throw new InvalidOperationException("REF11L independent LE fan ownership mismatch");
                                }
                                foreach(var zState in new[]{six.Allowable.ComparativeH5050!,six.AllowableSite?.ComparativeH5050}.OfType<H5050ScenarioResult>())
                                    if(zState.Ledger.Flows.Any(f=>f.Use==H5050EnergyUse.Ventilation&&f.EnergyKilowattHours.AnnualSum>1e-8))throw new InvalidOperationException("REF11L installed fan leaked into Zul");
                                Console.WriteLine("REF11L_FAN_OWNER | "+c.Id+" | independent LE Ref RK/SK and separate Zul PASS");
                            }

                            foreach(var e in new[]{six.Actual.ComparativeH5050!,six.Allowable.ComparativeH5050!})
                            {
                                var previous=e.Scenario==H5050ScenarioKind.RealReferenceClimate?run.Actual.ComparativeH5050!:run.Allowable.ComparativeH5050!;
                                if(!e.FinalEnergyDemand.ToArray().SequenceEqual(previous.FinalEnergyDemand.ToArray()))throw new InvalidOperationException("Six-state changed independently computed RK result");
                            }
                        }
                        catch(InvalidOperationException e){ledgerStates.Clear();hold=e.Message;}
                        catch(ArgumentException e){ledgerStates.Clear();hold=e.Message;}
                    }
                    else hold="Reference ventilation/allowable catalog scope not supported for this physical topology";
                    sixStateRows.Add(new {c.Id,Hold=hold,StatutoryAdmission=false,States=ledgerStates.Values.ToArray()});
                    // Separate, opt-in conditional test of the existing declared installed rating.
                    // No inference from failure, energy target, or case ID. The cross-family
                    // reference rating point remains unqualified; do not promote default results.
                    if(hpEquipment is {} eq && H5050ReferenceComparisonMethod.IsHeatPumpReference(def.Preset))
                    {
                        var declared=new H5050DeclaredReferenceHeatPumpRating(eq.NominalHeatPumpKilowatts,
                            "Conditional validation only: installed rating from "+eq.SourceId+"; equivalent air/water Table 43 point not independently established");
                        try
                        {
                            var options=settings with {IncludeAllClimateStates=true,DeclaredReferenceHeatPumpRating=declared};
                            var trial=new At2025EawCalculationOrchestrator().Calculate(request with {ClimateBasis=ClimateBasis.Reference,InstalledCatalogInputs=options}).InstalledCatalogExecution
                                ??throw new InvalidOperationException("Missing REF11N opt-in receipt");
                            var second=trial.OtherClimate??throw new InvalidOperationException("Missing site receipt");
                            var fixedRk=trial.ReferenceRun?.ReferenceComparison??throw new InvalidOperationException("Missing reference plant receipt");
                            if(fixedRk.DeclaredReferenceHeatPumpRating!=declared||fixedRk.CombinedPowerKw!=declared.NominalThermalKilowatts)
                                throw new InvalidOperationException("REF11N reference rating provenance lost");
                            var all=new[]{trial.Actual,trial.ReferenceVentilation,trial.Allowable,second.Actual,second.ReferenceVentilation,trial.AllowableSite};
                            if(all.Any(x=>x is null||x.StatutoryAdmission||x.ComparativeH5050 is not {IsComplete:false})||all.Select(x=>x!.ComparativeH5050!.Scenario).Distinct().Count()!=6)
                                throw new InvalidOperationException("REF11N conditional state/admission identity");
                            if(!trial.Actual.MonthlyHebKilowattHours.SequenceEqual(run.Actual.MonthlyHebKilowattHours)||!trial.ReferenceVentilation!.MonthlyHebKilowattHours.SequenceEqual(run.ReferenceVentilation!.MonthlyHebKilowattHours))
                                throw new InvalidOperationException("REF11N rating leaked into Actual or Ref");
                            var skBaseline=H5056InstalledCatalogMigration.Calculate(request with {ClimateBasis=ClimateBasis.Site},settings);
                            if(!second.Actual.MonthlyHebKilowattHours.SequenceEqual(skBaseline.Actual.MonthlyHebKilowattHours)||!second.ReferenceVentilation!.MonthlyHebKilowattHours.SequenceEqual(skBaseline.ReferenceVentilation!.MonthlyHebKilowattHours))
                                throw new InvalidOperationException("REF11N rating leaked into SK Actual or Ref");
                            ratingTrials.Add(new {c.Id,Rating=declared,DefaultRkKw=run.ReferenceRun!.ReferenceComparison!.CombinedPowerKw,Complete=true,StatutoryAdmission=false,States=all.Select(x=>x!.ComparativeH5050!).ToArray()});
                            Console.WriteLine($"REF11N_DECLARED_RATING | {c.Id} | {declared.NominalThermalKilowatts:R} kW | conditional six-state PASS");
                        }
                        catch(InvalidOperationException e){ratingTrials.Add(new {c.Id,Rating=declared,DefaultRkKw=run.ReferenceRun!.ReferenceComparison!.CombinedPowerKw,Complete=false,StatutoryAdmission=false,Hold=e.Message});Console.WriteLine($"REF11N_DECLARED_RATING | {c.Id} | HOLD | {e.Message}");}
                    }
                }
                if(run.ReferenceVentilation is {} rv) {
                    var refScenario=rv.ComparativeH5050??throw new InvalidOperationException("REF9R missing Ref energy");
                    if(refScenario.IsComplete||rv.StatutoryAdmission||rv.State!=EawReferenceCompatibleState.ReferenceVentilation||rv.ClimateBasis!=climate)throw new InvalidOperationException("REF9R Ref identity");
                    Console.WriteLine("REF9R_REF,"+JsonSerializer.Serialize(new{c.Id,Climate=climate.ToString(),HEB=rv.MonthlyHebKilowattHours,EEB=refScenario.FinalEnergyDemand.ToArray(),PEB=refScenario.PrimaryEnergyDemand.ToArray()}));
                }
                if(ref11k && H5056ActualReferenceMethod.IsInfrared(def) && H5056HeatingDhwCatalog.Metadata(def.Preset).Features.HasFlag(H5056SystemFeature.Photovoltaics)) // AP fixture comparison, never production case selection
                {
                    var fixturePath=Path.Combine(root,"validation","REF11P","ap_pv_inputs.json");
                    if(File.Exists(fixturePath))
                    {
                        using var ap=JsonDocument.Parse(File.ReadAllText(fixturePath));
                        if(ap.RootElement.TryGetProperty(c.Id,out var input))
                        {
                            // Explicit physical classification: Solargebot row distinguished from base
                            // PV; Komp vs Opt remains a declared comparison assumption, not AP authority.
                            var partition=new H5056PhotovoltaicPeakPowerPartition(input.GetProperty("solargebotKwp").GetDouble(),input.GetProperty("baseKwp").GetDouble(),0);
                            try
                            {
                                var trialRequest=request with {ClimateBasis=climate,HeatingDhwDefinitions=new[]{def with {PhotovoltaicPeakPowerPartition=partition}},InstalledCatalogInputs=settings};
                                var trial=new At2025EawCalculationOrchestrator().Calculate(trialRequest).InstalledCatalogExecution??throw new InvalidOperationException("REF11P missing PV comparative receipt");
                                var energy=trial.Actual.ComparativeH5050??throw new InvalidOperationException("REF11P missing PV ledger");
                                if(energy.IsComplete||trial.Actual.StatutoryAdmission||!trial.Actual.MonthlyHebKilowattHours.SequenceEqual(run.Actual.MonthlyHebKilowattHours))throw new InvalidOperationException("REF11P PV HEB/admission changed");
                                var pv=energy.PhotovoltaicAllocation??throw new InvalidOperationException("REF11P missing PV allocation");
                                apPvTrials.Add(new {c.Id,Climate=climate.ToString(),Partition=partition,HEB=energy.HeatingEnergyDemand.ToArray(),EEB=energy.FinalEnergyDemand.ToArray(),PV=pv,StatutoryAdmission=false});
                            }
                            catch(InvalidOperationException e){apPvTrials.Add(new {c.Id,Climate=climate.ToString(),Hold=e.Message,StatutoryAdmission=false});}
                        }
                    }
                }
                if(ref11k && H5056ActualReferenceMethod.IsInfrared(def) && H5056HeatingDhwCatalog.Metadata(def.Preset).Features.HasFlag(H5056SystemFeature.Photovoltaics))
                {
                    var fixture=Path.Combine(root,"validation","REF11Q","ap_storage_inputs.json");
                    using var ap=JsonDocument.Parse(File.ReadAllText(fixture));
                    if(ap.RootElement.TryGetProperty(c.Id,out var b))
                    {
                        var storage=new H5050DeclaredElectricalStorage(b.GetProperty("capacityKwh").GetDouble(),b.GetProperty("chargeKw").GetDouble(),b.GetProperty("source").GetString()!);
                        var trial=new At2025EawCalculationOrchestrator().Calculate(request with {ClimateBasis=climate,InstalledCatalogInputs=settings with {DeclaredElectricalStorage=storage}}).InstalledCatalogExecution??throw new InvalidOperationException("REF11Q missing storage declaration receipt");
                        var st=trial.Actual.ComparativeH5050!;
                        if(trial.DeclaredElectricalStorage!=storage || st.IsComplete||st.PhotovoltaicAllocation is not {ElectricalStoragePresent:true,BatteryDispatchSourceClosed:false} ||
                            !st.HeatingEnergyDemand.ToArray().SequenceEqual(run.Actual.MonthlyHebKilowattHours)||!st.FinalEnergyDemand.ToArray().SequenceEqual(run.Actual.ComparativeH5050!.FinalEnergyDemand.ToArray())||
                            trial.EnumerateStates().Any(x=>x.Result.StatutoryAdmission||x.Result.ComparativeH5050?.IsComplete==true))
                            throw new InvalidOperationException("REF11Q storage declaration changed numerical/admission boundary");
                        apStorageTrials.Add(new {c.Id,Climate=climate.ToString(),Storage=storage,SameHebAndEeb=true,DispatchClosed=false,StatutoryAdmission=false});
                    }
                    else
                    {
                        var rejected=false;
                        try { _=new At2025EawCalculationOrchestrator().Calculate(request with {ClimateBasis=climate,InstalledCatalogInputs=settings with {DeclaredElectricalStorage=new H5050DeclaredElectricalStorage(15,2.5,"negative control")}}); }
                        catch(InvalidOperationException e) when(e.Message.StartsWith("REF11Q: declared storage requires installed PV/storage topology")) {rejected=true;}
                        if(!rejected)throw new InvalidOperationException("REF11Q no-storage topology accepted battery declaration");
                        apStorageTrials.Add(new {c.Id,Climate=climate.ToString(),NoStorageRejected=true,StatutoryAdmission=false});
                    }
                }
                if(testPv && def.Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion)
                {
                    var explicitRequest=request with {ClimateBasis=climate,HeatingDhwDefinitions=new[]{def with {PhotovoltaicPeakPowerPartition=new H5056PhotovoltaicPeakPowerPartition(1.44,4,1)}}};
                    var rows=Enumerable.Range(0,12).Select(i=>new H5050ConversionFactors(1.2+i*.02,.2+i*.02,1,50+i,"Synthetic REF9S test only")).ToArray();
                    var testProfile=new H5050ConversionFactorProfile(H5050EnergyCarrier.Electricity,rows,"Synthetic REF9S test only, not statutory factors");
                    var withFactors=source with {ElectricityMonthlyFactors=testProfile};
                    var frozen=withFactors.Freeze();
                    var old=rows[0]; rows[0]=rows[1];
                    if(frozen.ElectricityMonthlyFactors![0]!=old)throw new InvalidOperationException("REF9S testProfile freeze failed");
                    rows[0]=old;
                    try { (source with {ElectricityMonthlyFactors=testProfile with {MonthlyFactors=rows.Take(11).ToArray()}}).Freeze(); throw new InvalidOperationException("REF9S 11 rows accepted"); } catch(InvalidOperationException e) when(e.InnerException is ArgumentException){}
                    var annual=H5056InstalledCatalogMigration.Calculate(explicitRequest,source).Actual.ComparativeH5050!;
                    var monthly=H5056InstalledCatalogMigration.Calculate(explicitRequest,frozen).Actual.ComparativeH5050!;
                    if(monthly.IsComplete||monthly.PhotovoltaicAllocation is null||!monthly.FinalEnergyDemand.ToArray().SequenceEqual(annual.FinalEnergyDemand.ToArray())||!monthly.HeatingEnergyDemand.ToArray().SequenceEqual(annual.HeatingEnergyDemand.ToArray())||Math.Abs(monthly.PrimaryEnergyDemand.AnnualSum-annual.PrimaryEnergyDemand.AnnualSum)<1e-6)throw new InvalidOperationException("REF9S PV testProfile independence failed");
                    for(int i=0;i<12;i++)if(Math.Abs(monthly.PrimaryEnergyDemand[i]-monthly.FinalEnergyDemand[i]*rows[i].PrimaryTotal)>1e-6||Math.Abs(monthly.CarbonDioxideEquivalentKilograms[i]-monthly.FinalEnergyDemand[i]*rows[i].CarbonDioxideEquivalentGramsPerKilowattHour/1000)>1e-6)throw new InvalidOperationException("REF9S monthly conversion mismatch");
                    Console.WriteLine("REF9S_PV_PASS,"+JsonSerializer.Serialize(new{Climate=climate.ToString(),AnnualPEB=annual.PrimaryEnergyDemand.AnnualSum,MonthlyPEB=monthly.PrimaryEnergyDemand.AnnualSum,EEB=monthly.FinalEnergyDemand.AnnualSum,HEB=monthly.HeatingEnergyDemand.AnnualSum,Source=testProfile.Source,Partition=new[]{1.44,4d,1d}}));
                }
                var a=run.Actual.ComparativeH5050!; var refEnergy=run.Allowable.ComparativeH5050;
                if(ref11k && settings.IncludeReferenceVentilation)
                {
                    var partial=new[]{a,run.ReferenceVentilation?.ComparativeH5050,climate==ClimateBasis.Reference?refEnergy:null}.Where(x=>x is not null).ToArray();
                    if(partial.Any(x=>x!.IsComplete))throw new InvalidOperationException("REF11M comparative admission leak");
                    partialStateRows.Add(new {c.Id,Climate=climate.ToString(),States=partial});
                }
                if(a.IsComplete||refEnergy?.IsComplete==true||run.Actual.StatutoryAdmission||run.Allowable.StatutoryAdmission)throw new InvalidOperationException("Comparative admission leak");
                var target=ResolveTarget(targets[c.OracleCombination],climate==ClimateBasis.Reference?"reference":"site");
                var actual=new Metrics(a.FinalEnergyKilowattHoursPerSquareMetreYear,a.PrimaryEnergyKilowattHoursPerSquareMetreYear,a.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,a.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,a.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
                var max=new[]{actual.Eeb-target.Eeb,actual.Peb-target.Peb,actual.NonRen-target.NonRen,actual.Ren-target.Ren,actual.Co2-target.Co2}.Max(Math.Abs);
                if(zul is null)zul=run.Allowable.MonthlyHebKilowattHours.ToArray();else if(!zul.SequenceEqual(run.Allowable.MonthlyHebKilowattHours))throw new InvalidOperationException("Zul RK changed with selected actual climate");
                comparisons++; if(max<=0.011)numericMatches++; zulEnergy=refEnergy is not null;
                states.Add(new{ZulEnergyAvailable=zulEnergy,Climate=climate.ToString(),HEB=run.Actual.MonthlyHebKilowattHours,Actual=actual,Target=target,MaxMetricDelta=max,NumericMatch=max<=0.011,ZulRK=run.Allowable.MonthlyHebKilowattHours,ZulEEB=refEnergy?.FinalEnergyDemand.ToArray(),Ledger=a.Ledger.Flows.Select(f=>new{Carrier=f.Carrier.ToString(),Use=f.Use.ToString(),Energy=f.EnergyKilowattHours.ToArray()}).ToArray()});
                Console.WriteLine($"REF9Q_BRIDGE | {c.Id} | {climate} | HEB={a.HeatingEnergyDemand.AnnualSum:R} | maxDelta={max:R}");
            }
            catch(Exception e){failures.Add(climate+": "+e.Message);Console.WriteLine($"REF9Q_HOLD | {c.Id} | {climate} | {e.Message}");}
        }
        if(states.Count==2&&failures.Count==0)calculated++;
        result.Add(new{c.Id,Status=states.Count==2&&failures.Count==0?(zulEnergy?"COMPARATIVE_REAL_RK_SK_AND_ZUL_RK":"COMPARATIVE_REAL_RK_SK_AND_ZUL_RK_HEB_ONLY"):"BLOCKED_OR_PARTIAL",States=states,Failures=failures,StatutoryAdmission=false});
    }
    if(physicalBatch){Console.WriteLine($"REF12E completed {physicalRows.Count} source-compatible attempts; strict qualification not claimed.");return;}
    if(ref11k)File.WriteAllText(Path.Combine(outDir,"ref11r-lt16-site-thermal-holds.json"),JsonSerializer.Serialize(siteThermalHolds,new JsonSerializerOptions{WriteIndented=true}));
    if(ref11k)File.WriteAllText(Path.Combine(outDir,"ref11q-ap-storage-trials.json"),JsonSerializer.Serialize(apStorageTrials,new JsonSerializerOptions{WriteIndented=true}));
    if(ref11k)File.WriteAllText(Path.Combine(outDir,"ref11p-ap-pv-trials.json"),JsonSerializer.Serialize(apPvTrials,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
    if(ref11k)File.WriteAllText(Path.Combine(outDir,"ref11n-declared-rating-trials.json"),JsonSerializer.Serialize(ratingTrials,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
    if(ref11k)File.WriteAllText(Path.Combine(outDir,"ref11m-executed-partial-states.json"),JsonSerializer.Serialize(partialStateRows,new JsonSerializerOptions{WriteIndented=true}));
    if(ref11k)File.WriteAllText(Path.Combine(outDir,"ref11k-independent-six-states.json"),JsonSerializer.Serialize(sixStateRows,new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals}));
    var report=new{Registered=cases.Count,Attempted=attempted,CalculatedBothClimates=calculated,ActualClimateComparisons=comparisons,ActualClimateNumericMatches=numericMatches,FullSixStateStatutoryQualification=0,Results=result};
    File.WriteAllText(Path.Combine(outDir,"ref9q-production-bridge.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"REF9Q_SUMMARY | registered={cases.Count}; attempted={attempted}; calculated={calculated}; comparisons={comparisons}; numericMatches={numericMatches}; statutory=0");
    // Comparative bridge is not a successful 44-case normative admission.
    Environment.ExitCode=1;
}

// Validation-only fixture: independently recovered AP input; no expected energy enters production.
static EawOrchestrationResult ExecuteRef12DCase2(string root,CensusCase c)
{
    var p=LoadProject(root,c.Fixture);p=p with {RegulatoryContext=p.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}};
    var z=p.UseZones.Single();var baseRows=H5056PhysicalOperatorResolution.DescribeLegacyOperator(c.Preset!.Value);
    using var input=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","REF12A","ap2266-inputs.json")));
    var h=input.RootElement.GetProperty("heating");var w=input.RootElement.GetProperty("dhw");
    double N(JsonElement j,string key)=>j.GetProperty(key).GetDouble();
    var dhw=baseRows.Dhw! with {DistributionInsulation=H5056PipeInsulationRatio.None,RiserInsulation=H5056PipeInsulationRatio.None,DistributionAndRiserApplicable=false,DistributionLengthMetres=N(w,"lengthVertLeit"),RiserLengthMetres=N(w,"lengthSteigLeit"),BranchLengthMetres=N(w,"lengthStichLeit"),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="AP2266 actual DHW record"};
    var selection=new H5056InstalledPhysicalSelection(z.Id,"AP2266 recovered actual heating/DHW fields",baseRows with {Generation=baseRows.Generation! with {NominalPowerPerSystemKilowatts=N(h,"P_H_KN")}},new H5056InstalledCatalogInputs("AP 2266 design input",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,-13.4))
    {HeatingDistribution=new H5056HeatingDistributionAuthoringDefinition(DistributionLocation:H5056PipeLocation.Unconditioned,RiserLocation:H5056PipeLocation.Unconditioned,DistributionInsulation:H5056PipeInsulationRatio.None,RiserInsulation:H5056PipeInsulationRatio.None,BranchInsulation:H5056PipeInsulationRatio.None,DistributionFittingsInsulated:false,RiserFittingsInsulated:false,BranchFittingsInsulated:false,DistributionLengthMetres:N(h,"lengthVertLeit"),RiserLengthMetres:N(h,"lengthSteigLeit"),BranchLengthMetres:N(h,"lengthAnbLeit"),DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55,SourceId:"AP2266 actual heating record"),DhwTopology=new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"physical-gas-combi","AP2266 actual DHW record")};
    var req=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{selection.Materialize()},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours})
    {SiteDesignTemperature=new EawSiteDesignTemperature(-13.4,p.Location.CadastralCommunityNumber!.Value,p.Location.ElevationMetres,"case 2 declared site design temperature (same as REF12A)")};
    return new At2025EawCalculationOrchestrator().Calculate(req);
}
static EawOrchestrationResult ExecuteResidential(string root,CensusCase c,ClimateBasis climateBasis=ClimateBasis.Reference){var p=LoadProject(root,c.Fixture);var z=p.UseZones.Single();var req=new EawCalculationRequest(p,climateBasis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{H5056FixtureEquipment.Materialize(new H5056HeatingDhwDefinition(z.Id,c.Preset!.Value,$"H5050 census {c.Id}"))},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with { InternalGainTimeBasis = Environment.GetEnvironmentVariable("E5D5A_CALENDAR_GAINS") == "1" ? MonthlyTimeBasisPolicy.CalendarMonthHours : At2025MonthlyTimeBasis.InternalGainsProduction });return new At2025EawCalculationOrchestrator().Calculate(req);}
static EawOrchestrationResult ExecuteNwg(string root,CensusCase c,int rltVariant,int? coolingVariant) =>
    new At2025EawCalculationOrchestrator().Calculate(BuildNwgRequest(root,c,rltVariant,coolingVariant));
static EawCalculationRequest BuildNwgRequest(string root,CensusCase c,int rltVariant,int? coolingVariant)
{
    var loaded = LoadProject(root,c.Fixture);
    var p = loaded with
    {
        AirTightnessDefinitions = loaded.AirTightnessDefinitions
            .Select(x=>x with{AirChangeRateAt50PascalPerHour=0.60})
            .ToArray(),
        // Phase 4.1 safety contract: an H 5058 definition requires an actively cooled
        // B 8110 zone; heating/RLT-only census fixtures must not synthesize useful cooling.
        UseZones = loaded.UseZones.Select(x=>x with{IsCooled=coolingVariant.HasValue}).ToArray()
    };
    H5057RltDefinition[] rlt=Array.Empty<H5057RltDefinition>();
    if(rltVariant>0)
    {
        var m=MaterializeH5057Project(p,rltVariant);
        p=m.Project;
        // Preserve the service contract after H 5057 fixture materialization.
        p=p with{UseZones=p.UseZones.Select(x=>x with{IsCooled=coolingVariant.HasValue}).ToArray()};
        rlt=new[]{m.Definition};
    }
    else if(coolingVariant.HasValue)
    {
        p=MaterializeNaturalNightVentilationProject(p);
        p=p with{UseZones=p.UseZones.Select(x=>x with{IsCooled=true}).ToArray()};
    }
    var z=p.UseZones.Single();
    var light=new EawLightingSystemDefinition(new H5059LightingDefinition(z.Id,H5059LightingMethod.Benchmark,1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false,null,null,"H5059 office benchmark"),1.0,"NWG lighting");
    var cool=coolingVariant.HasValue?new[]{MaterializeH5058Definition(coolingVariant.Value,z.Id)}:Array.Empty<H5058CoolingDefinition>();
    var req=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),new[]{light},new[]{new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.NwgDistrictHeating60_35,$"H5050 census {c.Id}")},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with { InternalGainTimeBasis = Environment.GetEnvironmentVariable("E5D5A_CALENDAR_GAINS") == "1" ? MonthlyTimeBasisPolicy.CalendarMonthHours : At2025MonthlyTimeBasis.InternalGainsProduction },rltDefinitions:rlt,coolingDefinitions:cool);
    return req;
}
static void RunB12M(string root,string outDir,List<CensusCase> cases)
{
    // New validation route only; do not modify any default census source gate.
    var rows=new List<object>(); var schedules=new List<object>(); var postRows=new List<object>(); var fanBounds=new List<object>();
    var checks=0;
    void Require(bool ok,string name){if(!ok)throw new InvalidOperationException(name);checks++;}
    var cal=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
    var q=cal.Select((x,m)=>m is 5 or 6?100.0:0).ToArray();
    var good=B12MNightSchedule.Resolve(q,cal);Require(good.CalendarAdmissible&&Math.Abs(good.NightDays!.Sum()-55)<1e-10,"Eq5 conservation");
    Require(!B12MNightSchedule.Resolve(q,cal.Select(x=>10.0).ToArray()).CalendarAdmissible,"Eq5 overrun not clipped");
    Require(B12MNightSchedule.Resolve(new double[12],cal).NightDays is null,"Eq5 zero denominator");
    try{B12MNightSchedule.Resolve(q,new double[11]);throw new InvalidOperationException("Malformed accepted");}catch(ArgumentException){checks++;}
    foreach(var c in cases.Where(x=>x.Id is "36" or "37" or "41" or "42"))
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var request=BuildNwgRequest(root,c,c.H5057Variant,c.H5058Variant) with {ClimateBasis=climate};
        var orchestrator=new At2025EawCalculationOrchestrator();
        EawOrchestrationResult Run(EawCalculationRequest r,string mode)
        {
            var x=orchestrator.Calculate(r);var z=x.H5057Rlt?.Zones.SingleOrDefault();var p=x.H5057Rlt?.OperatingPeriods.SingleOrDefault();var m=x.MonthlyDemand?.Zones.SingleOrDefault();var hz=x.H5056HeatingDhw?.Zones.SingleOrDefault();
            var scenario=climate==ClimateBasis.Reference?x.H5050FinalEnergy?.RealReferenceClimate:x.H5050FinalEnergy?.RealSiteClimate;
            rows.Add(new {id=c.Id,variant=c.H5057Variant,climate=climate.ToString(),mode,stage=x.Stage,exception=x.Exception?.Message,diagnostics=x.Diagnostics.Select(d=>new{d.Code,d.Message}),rltSource=z?.SourceInputsClosed,rltNote=z?.CoverageNote,period=p,area=r.Project.UseZones.Single().ConditionedGrossFloorAreaSquareMetres,cooled=r.Project.UseZones.Single().IsCooled,heating=m?.HeatingDemand.ToArray(),cooling=m?.CoolingDemand.ToArray(),fanH=z?.FanFinalEnergyHeating.ToArray(),fanC=z?.FanFinalEnergyCooling.ToArray(),coilH=z?.UsefulHeatingConditioning.ToArray(),coilC=z?.UsefulCoolingConditioning.ToArray(),steam=z?.UsefulHumidification.ToArray(),correction=z?.AirHeatingDemandCorrection.ToArray(),flow=z?.HeatingOperatingVolumeFlowCubicMetresPerHour,hours=z?.DailyRltRuntimeHours,usage=z?.MonthlyUsageDays,volume=z?.EffectiveAirVolumeCubicMetres,fan=z?.MonthlyFanReceipts,site=z?.SiteCharacteristicCandidates,heb=hz?.HeatingEnergyDemandKilowattHours.ToArray(),auxH=hz?.Ledger.AuxiliaryEnergyHeating.ToArray(),fanPosted=hz?.Ledger.VentilationFanAuxiliaryElectricity.ToArray(),humidPosted=hz?.Ledger.HumidificationFinalEnergy.ToArray(),airHeating=hz?.AirHeating,scenario= scenario is null?null:new{scenario.IsComplete,scenario.CompletenessNote,scenario.FinalEnergyKilowattHoursPerSquareMetreYear,scenario.PrimaryEnergyKilowattHoursPerSquareMetreYear,flows=scenario.Ledger.Flows.Select(f=>new{use=f.Use.ToString(),carrier=f.Carrier.ToString(),energy=f.EnergyKilowattHours.ToArray()})}});
            Console.WriteLine($"B12M {c.Id} {climate} {mode} | RLT={z?.SourceInputsClosed} H5056={hz is not null} H5050={scenario is not null}");
            return x;
        }
        var baseline=Run(request,"baseline");
        var d=request.RltDefinitions.Single();
        var sourcePeriod=baseline.H5056HeatingPeriods?.Zones.SingleOrDefault();
        var baseRlt=baseline.H5057Rlt?.Zones.SingleOrDefault();
        var period=baseline.H5057Rlt?.OperatingPeriods.SingleOrDefault();
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var profile=request.Project.UseZones.Single().ResolveUsageProfile(profiles);
        if(sourcePeriod is not null && period is not null && baseRlt is not null && sourcePeriod.Months.All(x=>x.HeatingDays.HasValue&&x.HeatingFraction.HasValue) && baseline.MonthlyDemand is not null && baseline.Climate is not null)
        {
            // Competing diagnostic only: a zero H5056 Eq60-63 fraction vetoes an otherwise active month.
            // It is not asserted as the printed Eq59 heating-month definition.
            var days=sourcePeriod.Months.Select(m=>m.HeatingFraction!.Value<=1e-12?0:m.HeatingDays!.Value).ToArray();
            var schedule=new H5057OperatingPeriodSchedule(request.Project.UseZones.Single().Id,cal,profile.MonthlyUsageDays.ToArray(),days,true,"B12M isolated fH-zero veto counterfactual, not Eq59 admission").Validate();
            var calc=new H5057RltCalculator();
            var pre=calc.CalculatePreBalance(baseline.EffectiveProject,new[]{d},profiles);
            var post=calc.CompletePostBalance(baseline.EffectiveProject,new[]{d},pre,baseline.MonthlyDemand,baseline.Climate,profiles,new[]{schedule}).Zones.Single();
            postRows.Add(new{id=c.Id,variant=c.H5057Variant,climate=climate.ToString(),heatingDays=sourcePeriod.MonthlyHeatingDays,heatingFractions=sourcePeriod.MonthlyHeatingFractions,alternativeDays=days,fanH=post.FanFinalEnergyHeating.ToArray(),fanC=post.FanFinalEnergyCooling.ToArray(),coilH=post.UsefulHeatingConditioning.ToArray(),coilC=post.UsefulCoolingConditioning.ToArray(),steam=post.UsefulHumidification.ToArray(),status="POSTBALANCE_ONLY_NO_DOWNSTREAM_POSTING"});
        }

        if(c.Id=="42")
        {
            // §11.4 defaults with an explicitly conditional inside-zone indirect air-heating topology.
            // Table 1 of H5057-2 does not declare heating duct topology; this is not a source-admission claim.
            var air=d with{AirHeating=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"B12M conditional indoor hydronic coil; not independently declared by validation source")};
            Run(request with{RltDefinitions=new[]{air}},"indirect-topology-counterfactual");
        }
        if(c.Id is "37" or "41")
        {
            var seed=baseline;
            if(c.Id=="37")
            {
                // Cooling potential only: no H5058 definition or cooling-energy posting is supplied.
                var potential=request.Project with{UseZones=request.Project.UseZones.Select(x=>x with{IsCooled=true}).ToArray()};
                seed=Run(request with{Project=potential},"cooling-potential-only");
            }
            var m=seed.MonthlyDemand?.Zones.SingleOrDefault();var p=seed.H5057Rlt?.OperatingPeriods.SingleOrDefault();
            if(m is null||p is null||p.Months.Any(x=>!x.RltCoolingDays.HasValue)){schedules.Add(new{id=c.Id,climate=climate.ToString(),state="MISSING_UPSTREAM_PERIOD_OR_DEMAND"});continue;}
            var receipt=B12MNightSchedule.Resolve(m.CoolingDemand.ToArray(),p.Months.Select(x=>x.RltCoolingDays!.Value).ToArray());
            schedules.Add(new{id=c.Id,climate=climate.ToString(),receipt});
            if(receipt.CalendarAdmissible)Run(request with{RltDefinitions=new[]{d with{MonthlyNightVentilationDays=receipt.NightDays}}},"eq5-night-calendar");
            if(c.Id=="37" && sourcePeriod is not null && baseRlt is not null)
            {
                // H5057 Table1 declares no 40,000 m3/h maximum for V2. Eq41 derives KVS design from profile.
                var v=baseRlt.EffectiveAirVolumeCubicMetres;
                var process=profile.RltAirChangePerHour??profile.HygienicAirChangePerHour;
                var nightAch=profile.NightAirChangePerHour??throw new InvalidOperationException("Missing night ACH");
                var nightHours=profile.DailyNightVentilationHours??throw new InvalidOperationException("Missing night hours");
                var supply=H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,true,false)!.Value;
                var extract=H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,true,true)!.Value;
                var design=Math.Max(process,nightAch)*v;
                var power=H5057EquationKernel.Eq36To37FanPowerKilowatts(design,supply+extract);
                var qcool=m.CoolingDemand.ToArray();
                var altDays=sourcePeriod.Months.Select(x=>x.HeatingFraction!.Value<=1e-12?0:x.HeatingDays!.Value).ToArray();
                foreach(var (periodMode,hd) in new[]{("inherited",sourcePeriod.MonthlyHeatingDays!.ToArray()),("fraction-zero-veto",altDays)})
                {
                    var cd=cal.Select((x,i)=>x-hd[i]).ToArray();
                    var eq5=B12MNightSchedule.Resolve(qcool,cd);
                    // Additional explicit counterfactuals for Eq5 printed all-year sum vs prose and available-day limit.
                    foreach(var (nightMode,den,budget) in new[]{("eligible-55",eq5.EligibleCoolingDemand,55.0),("annual-55",qcool.Sum(),55.0),("eligible-available-budget",eq5.EligibleCoolingDemand,Math.Min(55,cd.Sum()))})
                    {
                        if(den<=0)continue;
                        var nd=cal.Select((x,i)=>cd[i]>0?budget*qcool[i]/den:0).ToArray();
                        var valid=nd.Where((x,i)=>x>cd[i]+1e-9).Any()==false;
                        var fh=cal.Select((x,i)=>power*baseRlt.DailyRltRuntimeHours[i]*baseRlt.MonthlyUsageDays[i]*hd[i]/x).ToArray();
                        var fc=cal.Select((x,i)=>power*(baseRlt.DailyRltRuntimeHours[i]*baseRlt.MonthlyUsageDays[i]*cd[i]/x+nightHours*nd[i])).ToArray();
                        var fcHyg=cal.Select((x,i)=>H5057EquationKernel.Eq36To37FanPowerKilowatts(v*profile.HygienicAirChangePerHour,supply+extract)*baseRlt.DailyRltRuntimeHours[i]*baseRlt.MonthlyUsageDays[i]*cd[i]/x+power*nightHours*nd[i]).ToArray();
                        fanBounds.Add(new{id=c.Id,climate=climate.ToString(),periodMode,nightMode,design,volume=v,process,nightAch,nightHours,supply,extract,power,heatingDays=hd,coolingDays=cd,qcool,den,budget,nightDays=nd,valid,usage=baseRlt.MonthlyUsageDays,hours=baseRlt.DailyRltRuntimeHours,hygienicAch=profile.HygienicAirChangePerHour,fanH=fh,fanC=fc,fanCHygiene=fcHyg});
                    }
                }
            }
        }
    }
    var options=new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
    File.WriteAllText(Path.Combine(outDir,"B12M_COMPILED.json"),JsonSerializer.Serialize(rows,options));
    File.WriteAllText(Path.Combine(outDir,"B12M_NIGHT.json"),JsonSerializer.Serialize(schedules,options));
    File.WriteAllText(Path.Combine(outDir,"B12M_POSTBALANCE.json"),JsonSerializer.Serialize(postRows,options));
    File.WriteAllText(Path.Combine(outDir,"B12M_FAN_BOUNDARIES.json"),JsonSerializer.Serialize(fanBounds,options));
    File.WriteAllText(Path.Combine(outDir,"B12M_ASSERTIONS.txt"),$"{checks} PASS; validation-only; no admission\n");
}
static EawProject LoadProject(string root,string fixture){var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",fixture,"heating-3.json")));if(p.Location.CadastralCommunityNumber.HasValue)return p;var repo=new At2025ClimateDataRepository();var m=repo.FindLocationsByName(p.Location.Municipality).Where(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres).ToArray();if(m.Length!=1)throw new InvalidOperationException($"Location resolution matches={m.Length}");return p with{Location=p.Location with{CadastralCommunityNumber=m[0].CadastralCommunityNumber}};}
static (EawProject Project,H5057RltDefinition Definition) MaterializeH5057Project(EawProject p,int variant){var v=p.VentilationDefinitions.Single();var heat=variant switch{2=>0.50,3=>0.67,4=>0.73,_=>0.0};var project=p with{VentilationDefinitions=new[]{v with{Mode=VentilationMode.Mechanical,MechanicalAirFlowCubicMetresPerHour=variant==4?40000.0:null,HeatRecoveryTemperatureEfficiency=heat,HeatRecoveryMoistureEfficiency=variant==4?0.50:0.0,GroundHeatExchangerEfficiencyHeating=variant==2?0.15:0.0,GroundHeatExchangerEfficiencyCooling=0.0,NightVentilationAvailable=variant is 2 or 4,SummerBypassAvailable=false,MechanicalVentilatedVolumeFraction=1.0}}};var d=variant switch{1=>new H5057RltDefinition(v.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"H5057 V1",SourceInputsClosed:true,SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true),2=>new H5057RltDefinition(v.Id,H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.Heating,"H5057 V2",SourceInputsClosed:true,Humidifier:new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true),HeatRecoveryKind:H5057HeatRecoveryKind.Heat,HeatRecoveryFraction:0.50,GroundHeatExchangerHeatingEfficiency:0.15,SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true),3=>new H5057RltDefinition(v.Id,H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,"H5057 V3",SourceInputsClosed:true,Humidifier:new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.RecirculatingSpray,H5057EvaporativeControlKind.SpeedControlled,6.0,SourceInputsClosed:true),HeatRecoveryKind:H5057HeatRecoveryKind.Heat,HeatRecoveryFraction:0.67,SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true),4=>new H5057RltDefinition(v.Id,H5057SystemKind.VariableVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,"H5057 V4",MaximumVolumeFlowCubicMetresPerHour:40000,SourceInputsClosed:true,Humidifier:new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true),HeatRecoveryKind:H5057HeatRecoveryKind.HeatAndMoisture,HeatRecoveryFraction:0.73,MoistureRecoveryFraction:0.50,SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true),_=>throw new ArgumentOutOfRangeException()};return(project,d);}
static EawProject MaterializeNaturalNightVentilationProject(EawProject p){var v=p.VentilationDefinitions.Single();return p with{VentilationDefinitions=new[]{v with{Mode=VentilationMode.Natural,HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null,GroundHeatExchangerEfficiencyHeating=0,GroundHeatExchangerEfficiencyCooling=0,NightVentilationAvailable=true,SummerBypassAvailable=false,MechanicalVentilatedVolumeFraction=0}}};}
static H5058CoolingDefinition MaterializeH5058Definition(int v,ZoneId z)=>v switch{1=>new(new[]{z},H5058CoolingSystemKind.AirCooledRoomCompression,"V1",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,RoomUnitKind:H5058RoomUnitKind.MultiSplit,PartLoadControlKind:H5058PartLoadControlKind.OnOffSingleZoneD,RoomFanKind:H5058RoomFanKind.ChilledWaterFanCoil6C,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,NominalCoolingCapacityKilowatts:200,BuildingUse:H5058BuildingUseKind.Office),2=>new(new[]{z},H5058CoolingSystemKind.WaterCooledCentralCompression,"V2",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,Refrigerant:H5058Refrigerant.R717,CompressorKind:H5058CompressorKind.Screw,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.ScrewSlideSingleStageV,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,CoolingTopology:H5058CoolingTopology.RltOnly,AirDistributionKind:H5058AirDistributionKind.InsideConditionedInsulated,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,RltDistributionLocation:H5058DistributionLocation.InsideBuilding,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,BuildingUse:H5058BuildingUseKind.Office,RltHeatRecoveryPresent:true,RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)),3=>new(new[]{z},H5058CoolingSystemKind.RltPlusFanCoilCompression,"V3",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,Refrigerant:H5058Refrigerant.R407C,CompressorKind:H5058CompressorKind.PistonScroll,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C40_45,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.PistonScrollMultistageII,HeatRejectionKind:H5058HeatRejectionKind.Dry,CoolingTopology:H5058CoolingTopology.CombinedRltAndStatic,AirDistributionKind:H5058AirDistributionKind.InsideConditionedInsulated,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,RltDistributionLocation:H5058DistributionLocation.InsideBuilding,StaticCoolingSystem:H5058StaticCoolingSystemKind.ChilledWater6_12,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableDry,BuildingUse:H5058BuildingUseKind.Office,RltHeatRecoveryPresent:true,StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CoolingCeilingOrConvector),RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)),4=>new(new[]{z},H5058CoolingSystemKind.AbsorptionActivatedSlab,"V4",FinalEnergyCarrier:H5050EnergyCarrier.DistrictHeatRenewable,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C14_8,PartLoadControlKind:H5058PartLoadControlKind.LibrAbsorptionVII,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.ActivatedSlab18_20,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,BuildingUse:H5058BuildingUseKind.Office,AbsorptionHeatingMediumInletTemperature:H5058HeatingMediumInletTemperature.C80,StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.None)),_=>throw new ArgumentOutOfRangeException()};
static CarrierRoute BuildCarrierRoute(EawOrchestrationResult run,H5056ZoneHeatingDhwSystemResult zone)
{
    var l=zone.Ledger;
    var explicitMonthly=Enumerable.Range(0,12).Select(i=>
        l.GenerationFinalEnergyElectricityHeating[i]+l.GenerationFinalEnergyElectricityDhw[i]
        +l.GenerationFinalEnergyGaseousHeating[i]+l.GenerationFinalEnergyGaseousDhw[i]
        +l.GenerationFinalEnergySolidBiogenicHeating[i]+l.GenerationFinalEnergySolidBiogenicDhw[i]
        +l.GenerationFinalEnergyHydrogenHeating[i]+l.GenerationFinalEnergyHydrogenDhw[i]).ToArray();
    var aux=Enumerable.Range(0,12).Select(i=>l.AuxiliaryEnergyHeating[i]+l.AuxiliaryEnergyDhw[i]).ToArray();
    var identity=Enumerable.Range(0,12).Max(i=>Math.Abs(explicitMonthly[i]-Math.Max(0.0,zone.HeatingEnergyDemandKilowattHours[i]-aux[i])));
    var area=run.EffectiveProject.UseZones.Sum(x=>x.ConditionedGrossFloorAreaSquareMetres);
    return new(
        l.GenerationFinalEnergyElectricityHeating.AnnualSum,l.GenerationFinalEnergyElectricityDhw.AnnualSum,
        l.GenerationFinalEnergyGaseousHeating.AnnualSum,l.GenerationFinalEnergyGaseousDhw.AnnualSum,
        l.GenerationFinalEnergySolidBiogenicHeating.AnnualSum,l.GenerationFinalEnergySolidBiogenicDhw.AnnualSum,
        l.GenerationFinalEnergyHydrogenHeating.AnnualSum,l.GenerationFinalEnergyHydrogenDhw.AnnualSum,
        l.HeatPumpEnvironmentalYieldHeating.AnnualSum,l.HeatPumpEnvironmentalYieldDhw.AnnualSum,
        l.AuxiliaryEnergyHeating.AnnualSum,l.AuxiliaryEnergyDhw.AnnualSum,
        l.PhotovoltaicGrossYield.AnnualSum,l.ChpElectricalYield.AnnualSum,
        zone.AnnualHeatingEnergyDemandKilowattHours,area>0?zone.AnnualHeatingEnergyDemandKilowattHours/area:0.0,
        identity,zone.CoverageNote);
}
static Metrics ResolveTarget(JsonElement rs,string climate){var t=rs.GetProperty("tables").GetProperty(climate);var rows=t.GetProperty("rows");var cert=rs.GetProperty("tables").GetProperty("certificate").GetProperty("metrics").EnumerateArray();var q=climate=="reference"?"EEBRK":"EEBSK";return new(cert.First(x=>x.GetProperty("quantity").GetString()==q).GetProperty("value").GetDouble(),rows.GetProperty("PEB_total").GetProperty("EEB").GetDouble(),rows.GetProperty("PEB_nonrenewable").GetProperty("EEB").GetDouble(),rows.GetProperty("PEB_renewable").GetProperty("EEB").GetDouble(),rows.GetProperty("CO2eq").GetProperty("EEB").GetDouble());}
static string[] ScanProductionTargets(string root){var tokens=new[]{"validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025","h5050-2-numerical-closure-corpus","PEBn.ern.,SK","PEBern.,SK"};return new[]{Path.Combine(root,"src","IVANCALC.Eaw.Normative.At2025","Standards","AT","OENORM_H_5050_1_2025"),Path.Combine(root,"src","IVANCALC.Eaw.Orchestration")}.SelectMany(x=>Directory.EnumerateFiles(x,"*.cs",SearchOption.AllDirectories)).Where(x=>tokens.Any(t=>File.ReadAllText(x).Contains(t,StringComparison.OrdinalIgnoreCase))).Select(x=>Path.GetRelativePath(root,x)).ToArray();}
static void WriteCaseCsv(string p,IReadOnlyList<CensusRow> r){var b=new StringBuilder("ResultSet,Id,Family,Description,ExecutionStatus,ScenarioCount,CompleteScenarioCount,StrictPart2Accepted,MaxMetricDelta,BlockerOpen,BlockerCategory,BlockerId,NextPhase,H5056SourceClosed,H5056ExecutionProfileId,ElectricityHeating,ElectricityDhw,GaseousHeating,GaseousDhw,SolidBiogenicHeating,SolidBiogenicDhw,HydrogenHeating,HydrogenDhw,EnvironmentalHeating,EnvironmentalDhw,AuxiliaryHeating,AuxiliaryDhw,PhotovoltaicGrossYield,ChpElectricalYield,CarrierIdentityMaxDelta,ExceptionType,ExceptionMessage,IncompleteScenarioNotes\n");foreach(var x in r){var c=x.CarrierRoute;b.AppendLine(string.Join(',',x.ResultSet,Csv(x.Id),Csv(x.Family),Csv(x.Description),Csv(x.ExecutionStatus),x.ScenarioCount,x.CompleteScenarioCount,x.StrictPart2Accepted.ToString().ToLowerInvariant(),R(x.MaxMetricDelta),x.BlockerOpen.ToString().ToLowerInvariant(),Csv(x.BlockerCategory),Csv(x.BlockerId),Csv(x.NextPhase),x.H5056SourceClosed.ToString().ToLowerInvariant(),Csv(x.H5056ExecutionProfileId??""),R(c?.ElectricityHeating??0),R(c?.ElectricityDhw??0),R(c?.GaseousHeating??0),R(c?.GaseousDhw??0),R(c?.SolidBiogenicHeating??0),R(c?.SolidBiogenicDhw??0),R(c?.HydrogenHeating??0),R(c?.HydrogenDhw??0),R(c?.EnvironmentalHeating??0),R(c?.EnvironmentalDhw??0),R(c?.AuxiliaryHeating??0),R(c?.AuxiliaryDhw??0),R(c?.PhotovoltaicGrossYield??0),R(c?.ChpElectricalYield??0),R(c?.CarrierIdentityMaxDelta??0),Csv(x.ExceptionType??""),Csv(x.ExceptionMessage??""),Csv(string.Join(" | ",x.IncompleteScenarioNotes))));}File.WriteAllText(p,b.ToString(),new UTF8Encoding(false));}
static void WriteBlockerCsv(string p,IReadOnlyList<CensusRow> r){var b=new StringBuilder("Id,Family,BlockerCategory,BlockerId,BlockerDetail,ExecutionStatus,NextPhase\n");foreach(var x in r)b.AppendLine(string.Join(',',Csv(x.Id),Csv(x.Family),Csv(x.BlockerCategory),Csv(x.BlockerId),Csv(x.BlockerDetail),Csv(x.ExecutionStatus),Csv(x.NextPhase)));File.WriteAllText(p,b.ToString(),new UTF8Encoding(false));}
static void WriteBranchCsv(string p,IReadOnlyList<BranchRow> r){var b=new StringBuilder("Id,Climate,ExecutionStatus,Complete,ActualEEB,TargetEEB,DeltaEEB,ActualPEB,TargetPEB,DeltaPEB,ActualNonRen,TargetNonRen,DeltaNonRen,ActualRen,TargetRen,DeltaRen,ActualCO2,TargetCO2,DeltaCO2,MaxDelta,BlockerCategory,BlockerId,NextPhase,ElectricityHeating,ElectricityDhw,GaseousHeating,GaseousDhw,SolidBiogenicHeating,SolidBiogenicDhw,HydrogenHeating,HydrogenDhw,EnvironmentalHeating,EnvironmentalDhw,AuxiliaryHeating,AuxiliaryDhw,PhotovoltaicGrossYield,ChpElectricalYield,CarrierIdentityMaxDelta,CarrierCoverageNote\n");foreach(var x in r){var c=x.CarrierRoute;b.AppendLine(string.Join(',',Csv(x.Id),x.Climate,Csv(x.ExecutionStatus),x.Complete.ToString().ToLowerInvariant(),R(x.Actual.Eeb),R(x.Target.Eeb),R(x.Delta.Eeb),R(x.Actual.Peb),R(x.Target.Peb),R(x.Delta.Peb),R(x.Actual.NonRen),R(x.Target.NonRen),R(x.Delta.NonRen),R(x.Actual.Ren),R(x.Target.Ren),R(x.Delta.Ren),R(x.Actual.Co2),R(x.Target.Co2),R(x.Delta.Co2),R(x.MaxDelta),Csv(x.BlockerCategory),Csv(x.BlockerId),Csv(x.NextPhase),R(c?.ElectricityHeating??0),R(c?.ElectricityDhw??0),R(c?.GaseousHeating??0),R(c?.GaseousDhw??0),R(c?.SolidBiogenicHeating??0),R(c?.SolidBiogenicDhw??0),R(c?.HydrogenHeating??0),R(c?.HydrogenDhw??0),R(c?.EnvironmentalHeating??0),R(c?.EnvironmentalDhw??0),R(c?.AuxiliaryHeating??0),R(c?.AuxiliaryDhw??0),R(c?.PhotovoltaicGrossYield??0),R(c?.ChpElectricalYield??0),R(c?.CarrierIdentityMaxDelta??0),Csv(c?.CoverageNote??"")));}File.WriteAllText(p,b.ToString(),new UTF8Encoding(false));}
static void WriteReport(string p,CensusReport r){var b=new StringBuilder();b.AppendLine("# Phase 3.33 — full 44-case H 5050 execution census\n");b.AppendLine($"Release: **{r.Release}**; oracle: **{r.OracleEdition}**\n");b.AppendLine("## Formal census\n");b.AppendLine($"- registered: `{r.Summary.Registered}/44`;\n- executed complete: `{r.Summary.ExecutedComplete}`;\n- executed partial: `{r.Summary.ExecutedPartial}`;\n- blocked by exception/no result: `{r.Summary.Blocked}`;\n- six-state scenarios materialized: `{r.Summary.ScenariosMaterialized}`;\n- strict H 5050-2 accepted: `{r.Summary.StrictAccepted}/44`;\n- cases with open blocker: `{r.Summary.OpenBlockers}`;\n- production target lookups: `{r.Summary.ProductionTargetLookupHits}`.\n");b.AppendLine("| RS | ID | Family | Execution | 6-state | H5056 source | Strict | Blocker | Next |\n|---:|---|---|---|---:|---:|---:|---|---|");foreach(var x in r.Cases.OrderBy(x=>x.ResultSet))b.AppendLine($"| {x.ResultSet} | `{x.Id}` | {x.Family} | `{x.ExecutionStatus}` | {x.CompleteScenarioCount}/6 | {(x.H5056SourceClosed?"yes":"no")} | {(x.StrictPart2Accepted?"yes":"no")} | `{x.BlockerCategory}` | {x.NextPhase} |");b.AppendLine("\nThe census is an execution/blocker inventory. Phase 3.31 closes the source-transcribed solar-thermal/wood-chip route, Phase 3.32 wires all four PV/Solargebot variants and isolates the battery/monthly-factor source dependencies, and Phase 3.33 closes hydrogen/natural-gas/CHP carrier allocation. The observed blocker categories are computed from this run. The gate covers five indicators in each real-climate branch, not all certificate cells. H 5050-2 targets are not used in production.");File.WriteAllText(p,b.ToString(),new UTF8Encoding(false));}
static string Csv(string s)=>"\""+s.Replace("\"","\"\"")+"\"";static string R(double x)=>x.ToString("R",CultureInfo.InvariantCulture);static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
enum ExecutionKind{Residential,NwgHeatingOnly,NwgVentilation,NwgCooling}
sealed record CensusCase(int ResultSet,string Id,string OracleCombination,string Family,string Description,ExecutionKind ExecutionKind,string Fixture,H5056HeatingDhwPreset? Preset,int H5057Variant,int? H5058Variant,string BlockerCategory,string BlockerId,string BlockerDetail,string NextPhase);
sealed record Metrics(double Eeb,double Peb,double NonRen,double Ren,double Co2);
sealed record CensusRow(int ResultSet,string Id,string Family,string Description,string Fixture,string? Preset,int H5057Variant,int? H5058Variant,string ExecutionStatus,int ScenarioCount,int CompleteScenarioCount,bool StrictPart2Accepted,double MaxMetricDelta,bool BlockerOpen,string BlockerCategory,string BlockerId,string BlockerDetail,string NextPhase,string? OrchestrationStage,string? ExceptionType,string? ExceptionMessage,IReadOnlyList<string> IncompleteScenarioNotes,double DurationSeconds,bool H5056SourceClosed,string? H5056ExecutionProfileId,CarrierRoute? CarrierRoute);
sealed record CarrierRoute(double ElectricityHeating,double ElectricityDhw,double GaseousHeating,double GaseousDhw,double SolidBiogenicHeating,double SolidBiogenicDhw,double HydrogenHeating,double HydrogenDhw,double EnvironmentalHeating,double EnvironmentalDhw,double AuxiliaryHeating,double AuxiliaryDhw,double PhotovoltaicGrossYield,double ChpElectricalYield,double AnnualHeatingEnergyDemand,double SpecificHeatingEnergyDemand,double CarrierIdentityMaxDelta,string CoverageNote);
sealed record BranchRow(string Id,string Climate,string ExecutionStatus,bool Complete,Metrics Actual,Metrics Target,Metrics Delta,double MaxDelta,string BlockerCategory,string BlockerId,string NextPhase,CarrierRoute? CarrierRoute);
sealed record CensusSummary(int Registered,int ExecutedComplete,int ExecutedPartial,int Blocked,int StrictAccepted,int OpenBlockers,int ProductionTargetLookupHits,int ScenariosMaterialized,int CompleteScenarios);
sealed record CensusReport(string SchemaVersion,string Release,string OracleEdition,DateTimeOffset GeneratedUtc,bool Passed,IReadOnlyList<CensusRow> Cases,IReadOnlyList<BranchRow> Branches,CensusSummary Summary);
