using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
public static class ReportCheck {
 public static void Check(GH_TestDataAccess calculate,string id,string output){
  var result=calculate.Data.GetValueOrDefault(0) as EawResultGoo ?? throw new Exception("Missing Calculate result "+id);
  var data=result.Value.Data??throw new Exception("Missing result data");
  var six=data.SixStateProduction??throw new Exception("Missing receipt");
  void Assert(bool b,string msg){if(!b)throw new Exception(id+": "+msg);}
  Assert(six.AllSixPublished && six.States.Count==6,"six-state publication");
  var da=new GH_TestDataAccess().WithInput(0,result);new H5050ProductionReportComponent().TestSolve(da);
  var report=da.Data.GetValueOrDefault(0) as H5050ProductionReporting.Report??throw new Exception("Missing H5050 Results report "+id);
  Assert(report.States.Count==6 && report.RkRequirement==six.RkRequirement && report.RkRequirement!=null,"report states/requirement");
  foreach(var st in six.States){
   var row=report.States.Single(r=>r.State==H5050ProductionReporting.Label(st.Scenario));var e=st.PublishedEnergy!;
   bool Near(double? a,double b)=>a.HasValue&&double.IsFinite(a.Value)&&Math.Abs(a.Value-b)<=1e-8*Math.Max(1,Math.Abs(b));
   Assert(row.MethodologyAdmission==st.MethodologyAdmission&&row.SourceClosed==st.SourceClosed&&!row.AutomaticCompliance,"admission flags "+row.State);
   Assert(Near(row.Eeb,e.FinalEnergyKilowattHoursPerSquareMetreYear)&&Near(row.Peb,e.PrimaryEnergyKilowattHoursPerSquareMetreYear)&&Near(row.Heb,e.HeatingDemandKilowattHoursPerSquareMetreYear)&&Near(row.Pebnr,e.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear)&&Near(row.Pebr,e.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear)&&Near(row.Co2eq,e.CarbonDioxideEquivalentKilogramsPerSquareMetreYear),"energy projection "+row.State);
  }
  var states=da.Data.GetValueOrDefault(1) as string;var requirements=da.Data.GetValueOrDefault(2) as string;
  Assert(states==H5050ProductionReporting.StateCsv(report)&&requirements==H5050ProductionReporting.RequirementCsv(report),"CSV outputs");
  Assert(states!.Contains("methodology_admission")&&requirements!.Contains("engineering_eeb_kwh_m2a"),"scope columns");
  var dir=Path.Combine(output,"reports");Directory.CreateDirectory(dir);
  File.WriteAllText(Path.Combine(dir,id+".json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
  File.WriteAllText(Path.Combine(dir,id+"-states.csv"),states);File.WriteAllText(Path.Combine(dir,id+"-requirements.csv"),requirements);
  Console.WriteLine("RESULTS PASS "+id);
 }
}
