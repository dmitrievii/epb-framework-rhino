using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

var root=FindRoot();
var options=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
var corpus=JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(root,"validation","H5056_2_2025","full","h5056-2-numerical-closure-corpus.json")),options)!;
var all=new List<object>();
foreach(var c in corpus.Cases.Where(x=>x.UpstreamStatus=="READY_REAL_RK").Take(10))
{
 var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.FixtureId,$"heating-{c.B8110HeatingCaseNumber}.json")));
 var zone=project.UseZones.Single(); var preset=Enum.Parse<H5056HeatingDhwPreset>(c.Preset);
 var req=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{new H5056HeatingDhwDefinition(zone.Id,preset,"diag")},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
 var calc=new At2025EawCalculationOrchestrator().Calculate(req);
 if(calc.H5056HeatingDhw is null || calc.H5056HeatingDhw.Zones.Count==0)
 {
   all.Add(new {c.Id,c.Preset,Blocked=true,Diagnostics=calc.Diagnostics.Select(x=>new{x.Code,x.Severity,x.Message})});
   continue;
 }
 var r=calc.H5056HeatingDhw.Zones.Single(); var b=calc.MonthlyDemand!.Zones.Single(); var p=r.HeatingPeriod!; var f=r.FinalBalance!; var g=r.HeatingGeneration!; var pre=calc.H5056DhwPreBalance!.Zones.Single(); var d=r.DhwLosses!;
 var rows=Enumerable.Range(0,12).Select(i=>new { Month=i+1,Target=c.ExpectedMonthlyHEBKWh[i],Actual=r.HeatingEnergyDemandKilowattHours[i],Delta=r.HeatingEnergyDemandKilowattHours[i]-c.ExpectedMonthlyHEBKWh[i],Ql=b.HeatTransferHeating[i],QgInjected=b.HeatGainsHeating[i],Qh=b.HeatingDemand[i],a=b.NumericalParameterHeating[i],PreQTWbeh=pre.RecoverableDhwLossesKilowattHours[i],ExactQTWbeh=d.RecoverableLosses[i],dHeiz=p.Months[i].HeatingDays,fH=f.HeatingPeriodFractions[i],etaHT=f.UtilizationFactors[i],QHWA=r.Ledger.HeatingEmissionLosses[i],QHWV=r.Ledger.HeatingDistributionLosses[i],QHWB=r.Ledger.HeatingGenerationLosses[i],QTW_WA=r.Ledger.DhwEmissionLosses[i],QTW_WV=r.Ledger.DhwDistributionLosses[i],QTW_WS=r.Ledger.DhwStorageLosses[i],QTW_WB=r.Ledger.DhwGenerationLosses[i],AuxH=r.Ledger.AuxiliaryEnergyHeating[i],AuxTW=r.Ledger.AuxiliaryEnergyDhw[i],QHEB_H=f.HeatingComponentKilowattHours[i],QHEB_TW=f.DhwComponentKilowattHours[i],Gen=g.Months[i]}).ToArray();
 all.Add(new {c.Id,c.Preset,c.ExpectedAnnualSpecificHEBKWhM2a,Rows=rows,MaxAbsDelta=rows.Max(x=>Math.Abs(x.Delta)),AnnualDelta=rows.Sum(x=>x.Delta),Diagnostics=calc.Diagnostics.Where(x=>x.Code.Contains("H5056-PERIOD")).Select(x=>new{x.Code,x.Severity,x.Message})});
}
Console.WriteLine(JsonSerializer.Serialize(all,options));
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new Exception();}
record Corpus(Tolerance Tolerances, ClosureCase[] Cases); record Tolerance(double MonthlyDisplayAbsoluteKWh,double AnnualSpecificDisplayKWhPerM2a); record ClosureCase(string Id,string FixtureId,string Preset,double GrossFloorAreaM2,double[] ExpectedMonthlyHEBKWh,double ExpectedAnnualSpecificHEBKWhM2a,string UpstreamStatus,int? B8110HeatingCaseNumber);
