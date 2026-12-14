using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
public static class T59ProjectionCheck {
 public static void Check(EawCalculationResultData? data,string id,string path){
  if(id!="fuel-cell--full-physical")return;
  if(data?.SixStateProduction is not {AllSixPublished:true,AllSixSourceClosed:false} six || data.T59ApCompatibility is not {} owner || data.Scenarios.Count!=6 || data.IsComplete || data.Diagnostics.Any(x=>x.Code=="EAW-H5056-PRE-051"))throw new Exception("T59 full declared production ledger missing or legacy preset leaked");
  var benchmark=owner.AllowableRkBenchmark??throw new Exception("T59 missing independent thermal benchmark");
  var req=six.RkRequirement??throw new Exception("T59 missing requirement boundary");
  var zul=six.States.Single(s=>s.Scenario==IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ScenarioKind.AllowableReferenceClimate).PublishedEnergy!;
  if(req.AllowableHwb!=benchmark.TargetHwb || req.AllowableEeb.HasValue || req.AllowablePeb.HasValue || req.NormativeLimitAvailable || req.EngineeringAllowableEeb!=zul.FinalEnergyKilowattHoursPerSquareMetreYear || req.EngineeringAllowablePeb!=zul.PrimaryEnergyKilowattHoursPerSquareMetreYear)throw new Exception("T59 incorrect official/engineering requirement separation");
  foreach(var st in six.States){
   if(!st.MonthlyResultAdmitted||st.MethodologyAdmission!="DECLARED_PHYSICAL_ENGINEERING"||st.SourceClosed)throw new Exception("T59 incorrect methodology admission");
   var v=H5050ProductionReporting.Select(data,st.Scenario);
   if(v is null||v.AutomaticCompliance||v.IsComplete||st.PublishedEnergy is null||!v.Metrics["EEB"].Values.SequenceEqual(st.PublishedEnergy.FinalEnergyDemand.ToArray())||v.Metrics.ContainsKey("HWB"))throw new Exception("T59 incorrect projection "+st.Scenario);
  }
  var method=typeof(H5050T59MonthlyCarrierSettlement).GetMethod("CompletePhysicalStates",BindingFlags.NonPublic|BindingFlags.Static)!;
  bool Reject(H5050T59ApSelection.Receipt x)=>method.Invoke(null,new object[]{x}) is null;
  var a=owner.ActualPhysicalGeneration!.ToArray();var ledger=a[0].MonthlyCarrierSettlement!;var rows=ledger.Months.ToArray();rows[0]=rows[0] with{UnservedHeat=1};a[0]=a[0] with{MonthlyCarrierSettlement=ledger with{Months=rows}};
  if(!Reject(owner with{ActualPhysicalGeneration=null})||!Reject(owner with{ReferenceComponents=null})||!Reject(owner with{ActualPhysicalGeneration=a}))throw new Exception("T59 incomplete/unserved ledger admitted");
  rows[0]=ledger.Months[0] with{ElectricityBalanceResidual=1};if(!Reject(owner with{ActualPhysicalGeneration=a}))throw new Exception("T59 nonconservative ledger admitted");
  var report=H5050ProductionReporting.Build(data)!;
  if(report.RkRequirement!=req||report.States.Any(s=>s.MethodologyAdmission!="DECLARED_PHYSICAL_ENGINEERING"||s.AutomaticCompliance))throw new Exception("T59 report lost admission distinction");
  var csv=H5050ProductionReporting.RequirementCsv(report);if(!csv.Contains("engineering_eeb_kwh_m2a")||!csv.Contains(H5050ProductionReporting.Format(req.EngineeringAllowableEeb)))throw new Exception("T59 CSV engineering boundary missing");
  File.WriteAllText(path,JsonSerializer.Serialize(new{data.Status,data.Scenarios,Report=report,RejectedGuards=4},new JsonSerializerOptions{WriteIndented=true}));
 }
}
