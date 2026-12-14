using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using D=IVANCALC.Eaw.Grasshopper.Runtime.ConventionalPlantDraft;
var root=args[0];var output=args[1];Directory.CreateDirectory(output);Directory.CreateDirectory(Path.Combine(output,"receipts"));
var opts=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,WriteIndented=true,Converters={new JsonStringEnumConverter()}};
var outopts=new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
T Get<T>(JsonElement e,string key)=>e.GetProperty(key).Deserialize<T>(opts)!;
int drafts=0,saved=0,calculated=0,failed=0,persisted=0,guards=0;
foreach(var id in new[]{1,2,3,4,5,6,7,9,10,11,12,13,14,15,16,17,18,19,21,22,23,24,25,27,28,29,30,31}){
 try{
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation/fixtures/monthly/inputs",id+"--base.json")));var input=doc.RootElement;
 var summary=Get<EawProject>(input,"Project");var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects",summary.Building.Name,"heating-3.json"))) with {Location=summary.Location,RegulatoryContext=summary.RegulatoryContext,UseZones=summary.UseZones,VentilationDefinitions=summary.VentilationDefinitions,AirTightnessDefinitions=summary.AirTightnessDefinitions}; if(summary.Building.Name.Contains("NWG"))p=p with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};var z=p.UseZones.Single();var zid=z.Id.Value;
 var expected=Get<H5056InstalledPhysicalSelection>(input,"InstalledPhysicalSelection");
 var manager=new ZoneManagerComponent();
 var (snapshot,construction,declarations)=EnvelopeIntegration.Build(p);
 EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,snapshot);manager.TestSolve(da);return da.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan??throw new Exception("No assignment plan");}
 void Edit(string n,params object?[] v)=>typeof(ZoneManagerComponent).GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,v);
 _=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","NOT_INSTALLED");Edit("SetSystemService","Ventilation","NATURAL");var plan=Solve();
 var tech=D.Choices(plan).Single(t=>D.Characteristics(t).Normalize()==expected.Equipment.Normalize());
 var h=expected.HeatingDistribution;var w=expected.DhwTopology;var a=expected.ClimateAndAssessment;var dw=expected.DwellingUnitContext;
 var draft=new D{EquipmentTechnology=tech,Source="Declared conventional equipment",AssessmentBenchmark=a.DesignBenchmark,DesignOutdoorTemperatureCelsius=a.SiteDesignOutdoorTemperatureCelsius,DwellingUnits=dw?.ActualDwellingUnits,AllowVirtualDwellingCount=dw?.AllowVirtualUnitCountWhenActualMissing??true,VirtualDwellingAreaSquareMetres=dw?.VirtualUnitReferenceAreaSquareMetres??125,HeatingMainInsulation=h?.DistributionInsulation,HeatingRiserInsulation=h?.RiserInsulation,HeatingMainLengthMetres=h?.DistributionLengthMetres,HeatingRiserLengthMetres=h?.RiserLengthMetres,DomesticHotWaterOwner=w==null?D.DhwOwner.Base:w.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator?D.DhwOwner.SharedGenerator:D.DhwOwner.IndependentElectric,DhwMainInsulation=w?.LossInput.DistributionInsulation,DhwRiserInsulation=w?.LossInput.RiserInsulation,DhwMainAndRiserApplicable=w?.LossInput.DistributionAndRiserApplicable};
 string Classes(H5056ComparisonClimateClasses c,string label){var f=Path.Combine(output,id+"-"+label+".csv");File.WriteAllLines(f,c.Hours.Select(row=>string.Join(";",row.Select(v=>v.ToString("R",CultureInfo.InvariantCulture)))));return f;}
 if(a.ReferenceTemperatureClasses is {} rk){draft.ReferenceClassesFile=Classes(rk,"RK");draft.ReferenceClassesSource=rk.SourceId;}
 if(a.SiteTemperatureClasses is {} sk){draft.SiteClassesFile=Classes(sk,"SK");draft.SiteClassesSource=sk.SourceId;}
 void Reject(Action act,string label){try{act();}catch(ArgumentException){guards++;Console.WriteLine("GUARD PASS "+label);return;}catch(InvalidOperationException){guards++;Console.WriteLine("GUARD PASS "+label);return;}throw new Exception("Guard did not reject "+label);}
 if(id==1){var source=draft.Source;draft.Source="";Reject(()=>draft.Build(plan),"missing provenance");draft.Source=source;var t=draft.EquipmentTechnology;draft.EquipmentTechnology=D.Technology.DistrictSecondaryOffice;Reject(()=>draft.Build(plan),"incompatible profile");draft.EquipmentTechnology=t;var own=draft.DomesticHotWaterOwner;var ap=draft.DhwMainAndRiserApplicable;draft.DomesticHotWaterOwner=D.DhwOwner.Base;draft.DhwMainAndRiserApplicable=true;Reject(()=>draft.Build(plan),"DHW override without owner");draft.DomesticHotWaterOwner=own;draft.DhwMainAndRiserApplicable=ap;}
 if(id==4){var rkf=draft.ReferenceClassesFile;var skf=draft.SiteClassesFile;draft.ReferenceClassesFile="";draft.SiteClassesFile="";Reject(()=>draft.Build(plan),"missing independent classes");draft.ReferenceClassesFile=rkf;draft.SiteClassesFile=skf;}
 var text=draft.Build(plan);var actual=InstalledEquipmentAuthoring.Parse(text);
 if(actual.Equipment.Normalize()!=expected.Equipment.Normalize())throw new Exception("Base physical rows differ");
 if(actual.DwellingUnitContext!=expected.DwellingUnitContext || (actual.HeatingDistribution is {} ah?ah with{SourceId=""}:null) != (expected.HeatingDistribution is {} eh?eh with{SourceId=""}:null)) throw new Exception("Physical authoring differs");
 if((actual.DhwTopology is null)!=(w is null)||w!=null&&(actual.DhwTopology!.GeneratorConnection!=w.GeneratorConnection || actual.DhwTopology.LossInput with{Source=""}!=w.LossInput with{Source=""}))throw new Exception("DHW ownership differs");
 drafts++;Console.WriteLine($"DRAFT PASS {id} {tech}");
 Edit("SaveBuildingEquipment",text);plan=Solve();if(plan.InstalledPhysicalSelection is not {} selection||selection.Equipment.Normalize()!=expected.Equipment.Normalize())throw new Exception("Saved owner differs");saved++;Console.WriteLine($"SAVE PASS {id}");
 var chunk=new GH_Chunk();Edit("WriteMonthlyEquipment",chunk);manager=new ZoneManagerComponent();_=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","NOT_INSTALLED");Edit("SetSystemService","Ventilation","NATURAL");_=Solve();Edit("ReadMonthlyEquipment",chunk);plan=Solve();if(plan.InstalledPhysicalSelection is not {} restored||InstalledEquipmentAuthoring.Serialize(restored)!=InstalledEquipmentAuthoring.Serialize(selection))throw new Exception("Physical owner persistence differs");persisted++;Console.WriteLine($"PERSIST PASS {id}");
 EnvelopeIntegration.AuthorVentilation(manager,p,Get<H5057RltDefinition[]>(input,"RltDefinitions"));EnvelopeIntegration.AuthorLighting(manager,Get<EawLightingSystemDefinition[]>(input,"LightingDefinitions"));plan=Solve();
 Probe.Check(plan,id.ToString(),output);
 var resolved=EnvelopeIntegration.Resolve(p,snapshot,construction,declarations,plan);Console.WriteLine("EPB MODEL PASS "+id);
 EnvelopeIntegration.Direct(id.ToString()+"--base",resolved,output);
 var reconstructed=EnvelopeIntegration.WithResolvedEnvelope(p,resolved);
 var model=PhysicalAuthoringRuntime.Bind(new EawModel("REF14F2 resolved envelope, frozen non-envelope context",plan.ValueFingerprint,false){CoreProject=reconstructed,ClimateBasis=Get<ClimateBasis>(input,"ClimateBasis"),AuthoringRoute="AT_NORMATIVE",ThermalBridgeMethod=Get<ThermalBridgeCalculationMethod>(input.GetProperty("Policies"),"ThermalBridgeMethod"),RltDefinitions=Get<H5057RltDefinition[]>(input,"RltDefinitions"),CoolingDefinitions=Get<H5058CoolingDefinition[]>(input,"CoolingDefinitions"),LightingDefinitions=Get<EawLightingSystemDefinition[]>(input,"LightingDefinitions")},plan);
 if(id==31)EnvelopeIntegration.AuditInputs(id.ToString(),resolved,model,output);
 var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);
 var data=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
 if(data?.SixStateProduction is not {} receipt)throw new Exception("Calculate no six-state receipt: "+data?.Status+" "+string.Join(";",data?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
 File.WriteAllText(Path.Combine(output,"receipts",id+"--base.receipt.json"),JsonSerializer.Serialize(new{Case=id,Receipt=receipt,Status=data.Status},outopts));
 calculated++;Console.WriteLine($"CALCULATE RECEIPT {id} {receipt.Route} states={receipt.States.Count}");
 }catch(Exception ex){failed++;Console.WriteLine($"FAIL {id}: {ex}");}
}
Console.WriteLine($"SUMMARY drafts={drafts} saved={saved} calculate={calculated} persisted={persisted} guards={guards} failures={failed}");return failed==0?0:1;
