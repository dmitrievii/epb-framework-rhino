using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Serialization;
var root=args[0];var opts=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter()}};
int pass=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);pass++;Console.WriteLine("PASS "+label);}
void Reject(Action act,string label){try{act();}catch(ArgumentException){Check(true,label);return;}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Not rejected: "+label);}
foreach(var id in new[]{5,21}){
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation/fixtures/monthly/inputs",id+"--base.json")));var e=doc.RootElement;
 var s=e.GetProperty("Project").Deserialize<EawProject>(opts)!;var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects",s.Building.Name,"heating-3.json"))) with {Location=s.Location,RegulatoryContext=s.RegulatoryContext,UseZones=s.UseZones,VentilationDefinitions=s.VentilationDefinitions,AirTightnessDefinitions=s.AirTightnessDefinitions};
 var (snapshot,_,_2)=EnvelopeIntegration.Build(p);var manager=new ZoneManagerComponent();
 EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,snapshot);manager.TestSolve(da);return da.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan??throw new Exception("No plan");}
 void Edit(string n,params object?[] v)=>typeof(ZoneManagerComponent).GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,v);
 _=Solve();Edit("ActivateSet","Default");Edit("SetProfile",p.UseZones.Single().UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","NOT_INSTALLED");
 var expected=e.GetProperty("RltDefinitions").Deserialize<H5057RltDefinition[]>(opts)!;
 EnvelopeIntegration.AuthorVentilation(manager,p,expected);var plan=Solve();var sys=plan.Systems!;var v=sys.Ventilation.Single().CoreVentilation!;var d=sys.Rlt.Single().Data!;var def=sys.ZoneManagerFinalDefinitions!.Rlt.Single();
 Check(v.HeatRecoveryDuctCorrectionFactor==.8&&v.NightVentilationAvailable&&def.ResidentialMechanicalNightVentilation==false,"thermal and mechanical night separation "+id);
 Check(def.SfpUsageClass==expected.Single().SfpUsageClass&&def.DailyRltHoursOverride==24&&def.UseNormativeDefaultSfp,"correct fan class and runtime "+id);
 Check(EquipmentInputProjection.FanSfp(d,true)==(id==5?750:1250)&&EquipmentInputProjection.FanSfp(d,false)==(id==5?750:1250),"catalog SFP projection "+id);
 Reject(()=>ResidentialFanBinding.Apply(d,v with{MechanicalVentilatedVolumeFraction=.5},def),"partial coverage refused "+id);
 Reject(()=>ResidentialFanBinding.Apply(d with{Conditioning=H5057ConditioningKind.Heating},v,def),"process equipment refused "+id);
 Reject(()=>ResidentialFanBinding.Apply(d with{SupplySpecificFanPower=900},v,def),"competing fan values refused "+id);
 Reject(()=>ResidentialFanBinding.Apply(d,v with{Mode=VentilationMode.Natural},def),"natural ventilation refused "+id);
 Check(ReferenceEquals(ResidentialFanBinding.Apply(d with{FanDefinitionMode="NORMATIVE_SFP"},v,def),def),"legacy mode unchanged "+id);
 if(id==5)Reject(()=>ResidentialFanBinding.ValidateUsage(d with{FanDefinitionMode=ResidentialFanBinding.Central},p.UseZones),"central MFH class refused for EFH");
 Edit("SetVentilationDuctCorrection",(object?)null);var reset=Solve();Check(reset.Systems!.Ventilation.Single().CoreVentilation!.HeatRecoveryDuctCorrectionFactor==1,"duct Auto restored "+id);Edit("SetVentilationDuctCorrection",.8);var restored=Solve();Check(restored.ValueFingerprint==plan.ValueFingerprint,"duct override exact fingerprint restored "+id);
}
var draft=new NormativeVentilationDraft{SystemTypeId=NormativeVentilationDraft.SystemTypeIdChoice.MECHANICAL_AIR_RENEWAL,HeatRecoveryDuctCorrectionFactor=1.1};Reject(()=>draft.Build("declared"),"invalid duct fraction refused");draft.HeatRecoveryDuctCorrectionFactor=double.NaN;Reject(()=>draft.Build("declared"),"nonfinite duct fraction refused");draft.SystemTypeId=NormativeVentilationDraft.SystemTypeIdChoice.NATURAL;draft.HeatRecoveryDuctCorrectionFactor=.8;Reject(()=>draft.Build("declared"),"natural ventilation duct override refused");
Console.WriteLine($"SUMMARY {pass}/{pass} PASS");
