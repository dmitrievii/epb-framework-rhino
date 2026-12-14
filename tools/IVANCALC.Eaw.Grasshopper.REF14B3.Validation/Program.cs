using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
var root=args[0];var snapshots=args[1];var output=args[2];Directory.CreateDirectory(output);
var o=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter()}};
int checks=0;void Check(bool b,string msg){if(!b)throw new Exception(msg);checks++;Console.WriteLine("PASS "+msg);}void Reject(Action a,string msg){try{a();}catch(ArgumentException){Check(true,msg);return;}catch(InvalidOperationException){Check(true,msg);return;}throw new Exception("Not rejected: "+msg);}
EawZoneAssignmentPlan Plan(string zid,string profile)=>new("test","test",false){Rows=new[]{new EawZoneAssignmentRow(zid,"Zone","B",0,"",profile,"","","","","","","","","")}};
EawCalculationRequest Request(JsonElement raw,string fixture,IReadOnlyList<H5056HeatingDhwDefinition>? defs=null){var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects",fixture,"heating-3.json")));project=project with{RegulatoryContext=project.RegulatoryContext with{AssessmentType=AssessmentType.NewBuilding},Location=raw.GetProperty("Project").GetProperty("Location").Deserialize<ClimateLocation>(o)!};return new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),defs,EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with{InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours},rltDefinitions:raw.GetProperty("RltDefinitions").Deserialize<H5057RltDefinition[]>(o));}
double[] Metrics(H5050ScenarioResult? s)=>s is null?Array.Empty<double>():new[]{s.HeatingEnergyDemand,s.CoolingEnergyDemand,s.LightingEnergyDemand,s.HouseholdOrOperationalElectricity,s.FinalEnergyDemand,s.PrimaryEnergyDemand,s.PrimaryEnergyNonRenewable,s.PrimaryEnergyRenewable,s.CarbonDioxideEquivalentKilograms}.SelectMany(x=>x.ToArray()).ToArray();
if(args.Contains("--graph-census"))
{
 var rows=new List<object>();int bound=0,ordinary=0;
 foreach(var path in Directory.GetFiles(snapshots,"*.json").OrderBy(x=>x,StringComparer.Ordinal))
 {
  var id=Path.GetFileNameWithoutExtension(path);using var doc=JsonDocument.Parse(File.ReadAllText(path));var raw=doc.RootElement;
  string? text=null;EawZoneAssignmentPlan? plan=null;
  if(raw.TryGetProperty("InstalledPhysicalSelection",out var v)&&v.ValueKind!=JsonValueKind.Null)
  {
   var local=v.Deserialize<H5056InstalledPhysicalSelection>(o)!;text=InstalledEquipmentAuthoring.Serialize(local);plan=Plan(local.ZoneId.Value,local.Equipment.UsageProfileId);
   Check(EawFingerprint.Of(PhysicalGraphExecution.Attach(plan,text))==EawFingerprint.Of(PhysicalAuthoringRuntime.Attach(plan,local)),id+" local attachment parity");
  }
  else if(raw.TryGetProperty("InstalledT59ApSelection",out v)&&v.ValueKind!=JsonValueKind.Null)
  {
   var t=v.Deserialize<H5050T59ApSelection>(o)!;text=T59AuthoringRuntime.Serialize(t);plan=Plan(t.ZoneId.Value,"WG_1_2");
   Check(EawFingerprint.Of(PhysicalGraphExecution.Attach(plan,text))==EawFingerprint.Of(T59AuthoringRuntime.Attach(plan,t)),id+" AP attachment parity");
  }
  if(text is null||plan is null){ordinary++;rows.Add(new{Snapshot=id,Route="Ordinary or separate compatibility route; not a monthly graph census",Nodes=0,Links=0});continue;}
  var graph=PhysicalGraphExecution.Describe(PhysicalGraphExecution.Attach(plan,text));
  Check(graph.Nodes.Count>0&&graph.Nodes.Select(n=>n.Id).Distinct().Count()==graph.Nodes.Count&&graph.Links.All(l=>graph.Nodes.Any(n=>n.Id==l.NodeId)),id+" valid graph links");
  using var contract=JsonDocument.Parse(text);
  bool HasPath(string pointer){var e=contract.RootElement;foreach(var k in pointer.Split('/').Skip(1)){if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty(k,out var next))return false;e=next;}return true;}
  Check(graph.Nodes.All(n=>HasPath(n.PropertyPath)),id+" graph property paths resolve to source");
  bound++;rows.Add(new{Snapshot=id,Route=graph.ExecutionRoute.ToString(),Nodes=graph.Nodes.Count,Links=graph.Links.Count});File.WriteAllText(Path.Combine(output,id+"-graph.json"),JsonSerializer.Serialize(graph));
 }
 File.WriteAllText(Path.Combine(output,"graph-census.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"GRAPH CENSUS {bound} typed snapshots; {ordinary} separate routes; {checks} checks");return;
}
foreach(var (id,fixture) in new[]{("20","B8110_6_2_MFH_V2_1"),("26","B8110_6_2_MFH_V2_2")}){
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(snapshots,id+"--base.json")));var raw=doc.RootElement;var original=raw.GetProperty("InstalledPhysicalSelection").Deserialize<H5056InstalledPhysicalSelection>(o)!;
 var draft=new GasAbsorptionDraft{Source=original.SourceId,DesignOutdoorTemperatureCelsius=original.ClimateAndAssessment.SiteDesignOutdoorTemperatureCelsius,NominalThermalKilowatts=original.Overrides!.NominalHeatingPowerKilowatts,LocalDhwCylinderCount=original.DhwTopology!.LossInput.LocalStorageUnitCount};var plan=Plan(original.ZoneId.Value,"WG_10_PLUS");
 var text=draft.Build(plan);var saved=InstalledEquipmentAuthoring.Parse(text);Check(saved.Materialize().Preset==original.Materialize().Preset,id+" technology");Check(saved.Equipment==original.Freeze().Equipment,id+" physical base");Check(InstalledEquipmentAuthoring.Serialize(saved)==text,id+" serialization");Check(MonthlyEquipmentAuthoring.Attach(plan,text).InstalledPhysicalSelection!=null,id+" assignment");var graph=PhysicalGraphExecution.Describe(PhysicalGraphExecution.Attach(plan,text));Check(graph.ExecutionRoute==PhysicalGraphExecution.Route.LocalPhysical&&graph.Nodes.Count(n=>n.Kind=="Generator")==1&&graph.Links.Count(l=>l.Role=="Shared generator")==1,id+" absorption common generator graph");File.WriteAllText(Path.Combine(output,id+"-graph.json"),JsonSerializer.Serialize(graph));
 var req=Request(raw,fixture);var solver=new At2025EawCalculationOrchestrator();var a=solver.Calculate(req with{InstalledPhysicalSelection=original}).SixStateProduction;var b=solver.Calculate(req with{InstalledPhysicalSelection=saved}).SixStateProduction;
 Check(a.States.Select(x=>(x.Scenario,x.Status)).SequenceEqual(b.States.Select(x=>(x.Scenario,x.Status))),id+" status");int n=0;foreach(var state in a.States){var v=b.States.Single(s=>s.Scenario==state.Scenario);foreach(var (x,y) in new[]{(state.PublishedEnergy,v.PublishedEnergy),(state.OverCapacityAccountingCandidate,v.OverCapacityAccountingCandidate)}){var m=Metrics(x);Check(m.SequenceEqual(Metrics(y)),id+" "+state.Scenario+" energy parity");n+=m.Length;}Check((state.HebOnly??Array.Empty<double>()).SequenceEqual(v.HebOnly??Array.Empty<double>()),id+" "+state.Scenario+" HEB-only parity");}Console.WriteLine($"EXACT {id} {n} monthly values");
 foreach(var (field,value) in new[]{("/dhwTopology/lossInput/localStorageUnitCount","40")}){
     Check(BuildingEquipmentAuthoring.Fields(text).Single(f=>f.Path==field).Editable,id+" editable "+field);var changed=InstalledEquipmentAuthoring.Parse(BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{field,value}}));var c=solver.Calculate(req with{InstalledPhysicalSelection=changed}).SixStateProduction;
     Check(!Metrics(c.States.Single(s=>s.Scenario==H5050ScenarioKind.RealReferenceClimate).PublishedEnergy).SequenceEqual(Metrics(b.States.Single(s=>s.Scenario==H5050ScenarioKind.RealReferenceClimate).PublishedEnergy)),id+" changed Actual RK "+field);
 }
 Reject(()=>BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{"/dhwTopology/lossInput/localStorageUnitCount","0"}}),id+" invalid cylinder edit");
 File.WriteAllText(Path.Combine(output,id+"-authored.json"),text);File.WriteAllText(Path.Combine(output,id+"-receipt.json"),JsonSerializer.Serialize(b));Reject(()=>draft.Build(Plan(original.ZoneId.Value,"WG_1_2")),id+" wrong profile");draft.LocalDhwCylinderCount=0;Reject(()=>draft.Build(plan),id+" zero cylinders");
}
{
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(snapshots,"fuel-cell--ap-and-physical-candidates.json")));var raw=doc.RootElement;var original=raw.GetProperty("InstalledT59ApSelection").Deserialize<H5050T59ApSelection>(o)!;var e=original.Equipment;
 var draft=new FuelCellDraft{Source=original.SourceId,DesignOutdoorTemperatureCelsius=original.SiteDesignTemperatureCelsius,GrossFloorAreaSquareMetres=e.GrossFloorAreaSquareMetres,NetFloorAreaSquareMetres=e.NetFloorAreaSquareMetres,ChpBasePowerKilowatts=e.ChpBasePowerKilowatts,ChpShare=e.ChpShare,ChpHigherLowerRatio=e.ChpHigherLowerRatio,BackupPowerKilowatts=e.BackupPowerKilowatts,BackupHigherLowerRatio=e.BackupHigherLowerRatio,HeatingBranchMetres=e.HeatingBranchMetres,HeatingBranchDiameterMillimetres=e.HeatingBranchDiameterMillimetres,DhwBranchMetres=e.DhwBranchMetres,DhwStorageLitres=e.DhwStorageLitres,ApWitnessAuxiliaryPowerKilowatts=e.ApWitnessAuxiliaryPowerKilowatts,ApWitnessSource=e.ApWitnessSource!,ApReportedGasAccountingSource=original.ApReportedGasAccountingSource!};var plan=Plan(original.ZoneId.Value,"WG_1_2");var text=draft.Build(plan);var saved=T59AuthoringRuntime.Parse(text);Check(saved==original with{ReferencePlantCandidates=null,ActualPhysicalGeneration=null,SeparatePhysicalChp=null},"T59 exact AP declaration (no physical candidates fabricated)");Check(T59AuthoringRuntime.Serialize(saved)==text,"T59 serialization");Check(MonthlyEquipmentAuthoring.Attach(plan,text).InstalledT59ApSelection==saved,"T59 assignment");var graph=PhysicalGraphExecution.Describe(PhysicalGraphExecution.Attach(plan,text));Check(graph.ExecutionRoute==PhysicalGraphExecution.Route.ApCompatibility&&graph.Nodes.Count(n=>n.Kind=="Generator")==3&&graph.Links.Any(l=>l.Role=="Independent DHW"),"T59 three roles, AP authority retained");File.WriteAllText(Path.Combine(output,"T59-graph.json"),JsonSerializer.Serialize(graph));
 var req=Request(raw,"B8110_6_2_EFH_V2",new[]{T59AuthoringRuntime.Definition(saved)});var solver=new At2025EawCalculationOrchestrator();var a=solver.Calculate(req with{InstalledT59ApSelection=original}).InstalledT59ApCompatibility!;var b=solver.Calculate(req with{InstalledT59ApSelection=saved}).InstalledT59ApCompatibility!;Check(JsonSerializer.Serialize(a.Actual)==JsonSerializer.Serialize(b.Actual),"T59 24 actual months exact");Check(JsonSerializer.Serialize(a.ApReportedAccounting)==JsonSerializer.Serialize(b.ApReportedAccounting),"T59 AP carrier accounting exact");Check(!b.StatutoryAdmission&&!b.CompleteSixStateSettlement&&b.ActualPhysicalGeneration==null,"T59 separate physical candidates not fabricated");File.WriteAllText(Path.Combine(output,"T59-authored.json"),text);draft.ApWitnessAuxiliaryPowerKilowatts=null;Reject(()=>draft.Build(plan),"T59 missing witness rejected");
}
{
 var rkFile=Path.Combine(output,"synthetic-rk.csv");var skFile=Path.Combine(output,"synthetic-sk.csv");void Write(string path,double offset){using var w=new StreamWriter(path);w.WriteLine("month;day;hour;temperature_C");for(int m=1;m<=12;m++)for(int d=1;d<=DateTime.DaysInMonth(2025,m);d++)for(int h=0;h<24;h++)w.WriteLine($"{m};{d};{h};{(-0.2+offset).ToString("R",CultureInfo.InvariantCulture)}");}Write(rkFile,0);Write(skFile,1);
 var rk=ClimateAuthority.Read(rkFile,"Synthetic test RK",ClimateBasis.Reference,ClimateAuthority.Format.HourlyStandardTime);var sk=ClimateAuthority.Read(skFile,"Synthetic test SK",ClimateBasis.Site,ClimateAuthority.Format.HourlyStandardTime);ClimateAuthority.RequireIndependent(rk,sk);Check(rk.Hours.Sum(r=>r.Sum())==8760&&sk.Hours.Sum(r=>r.Sum())==8760,"8760 hours conserved independently");Check(rk.Hours[0][29]==744&&sk.Hours[1][30]==672,"negative temperature lower edge and February count");Check(rk.SourceId.Contains("SHA256="),"source digest retained");var same=ClimateAuthority.Read(rkFile,"Renamed source",ClimateBasis.Site,ClimateAuthority.Format.HourlyStandardTime);Reject(()=>ClimateAuthority.RequireIndependent(rk,same),"same chronology rejected");Reject(()=>ClimateAuthority.RequireIndependent(sk,rk),"wrong basis rejected");File.AppendAllText(skFile,"1;1;0;0\n");Reject(()=>ClimateAuthority.Read(skFile,"Extra",ClimateBasis.Site,ClimateAuthority.Format.HourlyStandardTime),"extra hour rejected");Write(skFile,100);Reject(()=>ClimateAuthority.Read(skFile,"Out of range",ClimateBasis.Site,ClimateAuthority.Format.HourlyStandardTime),"out-of-range rejected without clipping");Write(skFile,1);var lines=File.ReadAllLines(skFile);File.WriteAllLines(skFile,lines.SkipLast(1));Reject(()=>ClimateAuthority.Read(skFile,"Missing hour",ClimateBasis.Site,ClimateAuthority.Format.HourlyStandardTime),"missing hour rejected");
}
Console.WriteLine("REF14B3 CHECKS "+checks);
