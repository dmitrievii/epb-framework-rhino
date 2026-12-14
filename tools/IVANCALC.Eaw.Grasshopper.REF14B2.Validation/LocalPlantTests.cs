using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.SolarGains;

internal static class LocalPlantTests
{
    public static void Run(string root,string output,string snapshots)
    {
        var o=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter()}};
        int checks=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS LOCAL: "+name);}
        var cases=new[]{("32--base",LocalPlantDraft.Topology.GroundwaterHeatPump),("33--base",LocalPlantDraft.Topology.AirHeatPumpWithLogBoiler),("34--base",LocalPlantDraft.Topology.SolarWoodchip),("35-without-storage--base",LocalPlantDraft.Topology.ElectricWithPv),("35-with-storage--base",LocalPlantDraft.Topology.ElectricWithPvAndStorage),("35-with-storage-and-solar-mandate--ap-pv",LocalPlantDraft.Topology.ElectricWithPvAndSolarMandate),("35-monthly-conversion-factors--ap-monthly",LocalPlantDraft.Topology.ElectricWithPvAndSolarMandate)};
        var rows=new List<object>();Directory.CreateDirectory(output);
        foreach(var (id,kind) in cases)
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(snapshots,id+".json")));var raw=doc.RootElement;
            var original=raw.GetProperty("InstalledPhysicalSelection").Deserialize<H5056InstalledPhysicalSelection>(o)!;var c=original.ClimateAndAssessment;var hp=c.LocalHeatPumpEquipment;var p=original.PvPartition;var battery=c.DeclaredElectricalStorage;
            var draft=new LocalPlantDraft{Technology=kind,Source="Manual typed plant declaration",DesignOutdoorTemperatureCelsius=c.SiteDesignOutdoorTemperatureCelsius,HeatPumpKilowatts=hp?.NominalHeatPumpKilowatts,FanKilowatts=hp?.FanPowerKilowatts,HeatingBufferLitres=hp?.HeatingBufferLitres>0?hp.HeatingBufferLitres:null,DhwCylinderLitres=hp?.DhwStorageLitres>0?hp.DhwStorageLitres:null,BackupBoilerKilowatts=hp?.BackupBoilerKilowatts>0?hp.BackupBoilerKilowatts:null,SolargebotKilowatts=p?.SolargebotPeakPowerKilowatts,CompensationPvKilowatts=p?.CompensationPeakPowerKilowatts,BatteryUsableKilowattHours=battery?.UsableCapacityKilowattHours,BatteryMaximumChargeKilowatts=battery?.MaximumChargePowerKilowatts};
            // Exercise the file parser with the actual independent source declarations (fixture values only in test).
            H5056ComparisonClimateClasses? Classes(H5056ComparisonClimateClasses? cl){if(cl==null)return null;var path=Path.Combine(output,id+"-"+cl.Basis+".csv");File.WriteAllLines(path,cl.Hours.Select(row=>string.Join(";",row.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)))));return LocalPlantDraft.ReadClasses(path,cl.SourceId,cl.Basis!.Value);}
            var rk=Classes(c.ReferenceTemperatureClasses);var sk=Classes(c.SiteTemperatureClasses);
            if(original.Equipment.MonthlyConversionFactors)draft.ConversionBasis=LocalPlantDraft.ElectricityConversion.MonthlyAp2025;
            if(kind!=LocalPlantDraft.Topology.ElectricWithPvAndSolarMandate){draft.ConversionBasis=LocalPlantDraft.ElectricityConversion.MonthlyAp2025;try{_=draft.Build(original.ZoneId,rk,sk);throw new Exception("Unexpected monthly acceptance");}catch(ArgumentException){Check(true,id+" incompatible monthly mode rejected");}draft.ConversionBasis=LocalPlantDraft.ElectricityConversion.Annual;}
            if(rk!=null){draft.ReferenceClassesFile=Path.Combine(output,id+"-"+rk.Basis+".csv");draft.ReferenceClassesSource=rk.SourceId;}
            if(sk!=null){draft.SiteClassesFile=Path.Combine(output,id+"-"+sk.Basis+".csv");draft.SiteClassesSource=sk.SourceId;}
            var draftPlan=new EawZoneAssignmentPlan("test","test",false){Rows=new[]{new EawZoneAssignmentRow(original.ZoneId.Value,"Zone","B",0,"",original.Equipment.UsageProfileId,"","","","","","","","","")}};
            var text=draft.Build(draftPlan);var saved=InstalledEquipmentAuthoring.Parse(text);
            Check(saved.ZoneId==original.ZoneId,id+" public draft plan owner");
            Check(saved.Materialize().Preset==original.Materialize().Preset,id+" physical route");
            if(original.Equipment.MonthlyConversionFactors){Check(H5050MonthlyConversionFactorCatalog.IsAp2025Electricity(saved.ClimateAndAssessment.ElectricityMonthlyFactors),id+" explicit AP profile retained");draft.ConversionBasis=LocalPlantDraft.ElectricityConversion.MonthlyAnnualFallback;var fallback=InstalledEquipmentAuthoring.Parse(draft.Build(original.ZoneId,rk,sk));Check(fallback.Equipment.MonthlyConversionFactors&&fallback.ClimateAndAssessment.ElectricityMonthlyFactors==null,id+" fallback stays source-open");}
            Check(saved.Equipment==original.Freeze().Equipment,id+" source characteristics unchanged");
            Check(InstalledEquipmentAuthoring.Serialize(saved)==text,id+" serialized owner");
            var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_EFH_V2","heating-3.json")));
            project=project with{RegulatoryContext=project.RegulatoryContext with{AssessmentType=AssessmentType.NewBuilding},Location=raw.GetProperty("Project").GetProperty("Location").Deserialize<ClimateLocation>(o)!};
            var request=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),null,EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with{InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours},rltDefinitions:raw.GetProperty("RltDefinitions").Deserialize<H5057RltDefinition[]>(o));
            var parent=new At2025EawCalculationOrchestrator().Calculate(request with{InstalledPhysicalSelection=original}).SixStateProduction;
            var actual=new At2025EawCalculationOrchestrator().Calculate(request with{InstalledPhysicalSelection=saved}).SixStateProduction;
            double[] Metrics(H5050ScenarioResult? s)=>s is null?Array.Empty<double>():new[]{s.HeatingEnergyDemand,s.CoolingEnergyDemand,s.LightingEnergyDemand,s.HouseholdOrOperationalElectricity,s.FinalEnergyDemand,s.PrimaryEnergyDemand,s.PrimaryEnergyNonRenewable,s.PrimaryEnergyRenewable,s.CarbonDioxideEquivalentKilograms}.SelectMany(x=>x.ToArray()).ToArray();
            Check(parent.States.Select(x=>(x.Scenario,x.Status)).SequenceEqual(actual.States.Select(x=>(x.Scenario,x.Status))),id+" status inventory unchanged");
            int values=0;foreach(var s in parent.States){var a=actual.States.Single(x=>x.Scenario==s.Scenario);foreach(var (x,y) in new[]{(s.PublishedEnergy,a.PublishedEnergy),(s.OverCapacityAccountingCandidate,a.OverCapacityAccountingCandidate)}){var m=Metrics(x);Check(m.SequenceEqual(Metrics(y)),id+" "+s.Scenario+" published/diagnostic monthly parity");values+=m.Length;}Check((s.HebOnly??Array.Empty<double>()).SequenceEqual(a.HebOnly??Array.Empty<double>()),id+" "+s.Scenario+" HEB-only parity");}
            var plan=new EawZoneAssignmentPlan("test","test",false){Rows=new[]{new EawZoneAssignmentRow(saved.ZoneId.Value,"Zone","B",0,"",saved.Equipment.UsageProfileId,"","","","","","","","","")}};
            var attached=PhysicalGraphExecution.Attach(plan,text);var graph=PhysicalGraphExecution.Describe(attached);
            Check(graph.ExecutionRoute==PhysicalGraphExecution.Route.LocalPhysical&&graph.Nodes.Count>0&&graph.Links.All(l=>graph.Nodes.Any(n=>n.Id==l.NodeId)),id+" canonical graph links");
            Check(EawFingerprint.Of(attached)==EawFingerprint.Of(PhysicalAuthoringRuntime.Attach(plan,saved)),id+" adapter and existing attachment parity");
            File.WriteAllText(Path.Combine(output,id+"-graph.json"),JsonSerializer.Serialize(graph,new JsonSerializerOptions{WriteIndented=true}));
            if(kind==LocalPlantDraft.Topology.AirHeatPumpWithLogBoiler)Check(graph.Nodes.Count(n=>n.Kind=="Generator")==2&&graph.Nodes.Any(n=>n.Kind=="Plant"),id+" two generator roles, one coupled plant");
            if(kind==LocalPlantDraft.Topology.GroundwaterHeatPump)Check(graph.Nodes.Count(n=>n.Kind=="Generator")==2&&graph.Links.Any(l=>l.Role=="Independent generator"),id+" independent electric DHW generator");
            if(saved.ClimateAndAssessment.LocalHeatPumpEquipment is {} hpRated)
            {
                void Reject(Action a,string label){try{a();}catch(ArgumentException){Check(true,label);return;}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Not rejected: "+label);}
                Reject(()=>BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{PhysicalPropertyBinding.HpRoot+"nominalHeatPumpKilowatts","0"}}),id+" zero heat-pump capacity rejected");
                Reject(()=>BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{"/overrides/nominalHeatingPowerKilowatts","99"}}),id+" duplicate rating mirror is read-only");
                Reject(()=>PhysicalGraphExecution.Attach(plan,text,saved),id+" competing saved and connected input rejected");
                var overrides=new List<(string Path,double Value)>{("nominalHeatPumpKilowatts",hpRated.NominalHeatPumpKilowatts*1.1),("fanPowerKilowatts",hpRated.FanPowerKilowatts*1.5)};
                if(kind==LocalPlantDraft.Topology.AirHeatPumpWithLogBoiler)overrides.AddRange(new[]{("backupBoilerKilowatts",hpRated.BackupBoilerKilowatts*1.25),("heatingBufferLitres",hpRated.HeatingBufferLitres*1.25),("dhwStorageLitres",hpRated.DhwStorageLitres*1.25)});
                foreach(var (name,value) in overrides)
                {
                    var path=PhysicalPropertyBinding.HpRoot+name;
                    Check(BuildingEquipmentAuthoring.Fields(text).Single(f=>f.Path==path).Editable,id+" editability "+name);
                    var editedText=BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{path,value.ToString("R",System.Globalization.CultureInfo.InvariantCulture)}});
                    var edited=PhysicalGraphExecution.Attach(plan,editedText).InstalledPhysicalSelection!;
                    var eq=edited.ClimateAndAssessment.LocalHeatPumpEquipment!;
                    Check(edited.Overrides?.NominalHeatingPowerKilowatts==eq.NominalHeatPumpKilowatts&&(kind!=LocalPlantDraft.Topology.AirHeatPumpWithLogBoiler||edited.HeatingStorage?.ExplicitVolumeLitres==eq.HeatingBufferLitres&&edited.DhwTopology?.LossInput.StorageVolumeLitres==eq.DhwStorageLitres),id+" atomic mirrors "+name);
                    var changed=new At2025EawCalculationOrchestrator().Calculate(request with{InstalledPhysicalSelection=edited}).SixStateProduction;
                    var before=actual.States.Single(s=>s.Scenario==H5050ScenarioKind.RealReferenceClimate).PublishedEnergy;
                    var after=changed.States.Single(s=>s.Scenario==H5050ScenarioKind.RealReferenceClimate).PublishedEnergy;
                    Check(after is not null&&before is not null&&!Metrics(before).SequenceEqual(Metrics(after)),id+" Actual sensitivity "+name);
                }
            }
            rows.Add(new{Case=id,States=actual.States.Select(s=>new{s.Scenario,s.Status}),ComparedMonthlyValues=values});File.WriteAllText(Path.Combine(output,id+"-saved.json"),text);
            Console.WriteLine("LOCAL REPLAY "+id+" "+values+" exact monthly values");
        }
        File.WriteAllText(Path.Combine(output,"local-results.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("REF14B2 LOCAL CHECKS "+checks);
    }
}
