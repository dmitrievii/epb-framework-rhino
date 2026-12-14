using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13790;

var pass=0;
void Req(bool x,string n){if(!x)throw new Exception("FAIL: "+n);pass++;}
void Near(double a,double b,double t,string n){if(!double.IsFinite(a)||Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a:R} vs {b:R}");pass++;}
void Throws<T>(Action a,string n) where T:Exception{try{a();}catch(T){pass++;return;}throw new Exception("FAIL expected "+typeof(T).Name+": "+n);}

Req(Iso13790Standard.Descriptor.Id=="ISO_13790_2008","id");
Req(Iso13790Standard.PrimaryStandardPdfReconciled,"primary pdf reconciled");
Req(Iso13790Standard.PrimaryStandardPdfSha256=="7d5e89990dd6e8d42673053eb9280d4ea131e26dd05c91e1f5570997f972feb8","primary pdf sha");
Req(Iso13790Standard.Source("12.2").EvidenceStatus==EpbSourceEvidenceStatus.Normative,"primary normative evidence");
Req(Iso13790Standard.PrimarySourceGate.Contains("ISO13790_SRC_001"),"primary source gate classified issue");
Req(Iso13790NormativeCoverage.FrozenAuditEquationRows==153,"frozen equations 153");
Req(Iso13790NormativeCoverage.FrozenAuditTableRows==35,"frozen tables 35");
Req(Iso13790NormativeCoverage.FrozenAuditUnresolvedRows==0,"frozen unresolved zero");
Req(Iso13790ValidationClaims.FrozenPythonTestsPassed==169,"frozen tests 169");
Req(Iso13790NormativeCoverage.PrimaryPdfEquationReferencesMatched==153,"primary PDF equations 153");
Req(Iso13790NormativeCoverage.PrimaryPdfTableReferencesMatched==35,"primary PDF tables 35");
Req(Iso13790NormativeCoverage.PrimaryPdfEquationPageMismatches==0 && Iso13790NormativeCoverage.PrimaryPdfTablePageMismatches==0,"primary PDF page map exact");
Req(Iso13790ValidationClaims.PrimaryPdfReconciliationPass,"primary PDF gate pass");
Req(!Iso13790ValidationClaims.SourceIssueEq71Eq72OfficialCorrigendumClaimed,"no invented corrigendum");
Req(Iso13790SourceIssues.Eq71Eq72Id=="ISO13790-SRC-001","source issue id");
Req(!Iso13790ValidationClaims.LegacyFiveR1CIsAt2025CertificationRoute,"legacy not AT2025");

Near(Iso13790LegacyData.Eq1AreaWeightedHeatingSetpoint(new[]{20d,22d},new[]{30d,10d}),20.5,1e-12,"Eq1 area weighted");
Near(Iso13790LegacyData.Eq9InternalSurfaceAirConductance(3.45,100),345,1e-12,"Eq9 H_is");
Req(Iso13790LegacyData.Table9Heating["monthly"]==new Iso13790LegacyData.UtilizationReference(1,15),"Table9 monthly");
Req(Iso13790LegacyData.Table12DynamicDefaults.Count==5,"Table12 classes");

// Common-domain discrimination: legacy monthly utilization-factor core must numerically coincide with ISO 52016 parent kernel.
var heatTransfers=new[]{60d,100d,180d};
var gainRatios=new[]{.6d,1d,1.5d};
var capacities=new[]{4_000_000d,8_000_000d,16_000_000d};
foreach(var qht in heatTransfers) foreach(var ratio in gainRatios) foreach(var cm in capacities)
{
    var qgn=qht*ratio;
    var input=new Iso13790MonthlyLegacyInput(qht,qgn,qht,qgn,cm,80,20);
    var c=Iso13790Iso52016Reconciliation.CompareCommonContinuousMonthlyCore(input,1e-10);
    Req(c.WithinTolerance,$"common monthly qht={qht} ratio={ratio} cm={cm}");
    Near(c.HeatingDelta,0,1e-10,"heating delta");
    Near(c.CoolingDelta,0,1e-10,"cooling delta");
}
Throws<NotSupportedException>(()=>Iso13790Iso52016Reconciliation.CompareCommonContinuousMonthlyCore(new(100,20,100,20,8_000_000,80,20)),"changed zero-demand branch classified");
Throws<InvalidOperationException>(()=>Iso13790Iso52016Reconciliation.CompareCommonContinuousMonthlyCore(new(100,40,100,40,8_000_000,80,20,.9,1)),"intermittency excluded from common-core claim");

Near(Iso13790FiveR1C.Eq63MassExternalCoefficient(100,500),125,1e-12,"Eq63");
Near(Iso13790FiveR1C.Eq64MassSurfaceCoefficient(9.1,100),910,1e-12,"Eq64");
Near(Iso13790FiveR1C.EqC1PhiIa(200),100,1e-12,"C1");
Near(Iso13790FiveR1C.EqC12ThetaOperative(20,22),21.4,1e-12,"C12");
Near(Iso13790FiveR1C.EqC8HTr3(0,500),0,1e-12,"C8 zero Htr2 continuous limit");
var zeroBranchNet=new Iso13790FiveR1CNetwork(50,225,125,8_250_000,0,100,0,775,1137.5,Iso13790FiveR1C.Eq63MassExternalCoefficient(100,1137.5));
var zeroBranchHour=new Iso13790FiveR1CHourInput(1,5,5,200,0,20,26,5000,-5000);
var zeroBranch=Iso13790FiveR1C.CalculateActualLoadOneHour(zeroBranchNet,zeroBranchHour,20);
Req(double.IsFinite(zeroBranch.AppliedLoadW)&&double.IsFinite(zeroBranch.AirC),"5R1C zero ventilation/window branch finite");
Near(Iso13790MonthlyLegacyKernel.Eq71HeatingWithUnoccupied(100,20,.25),80,1e-12,"Eq71 prose-defined linear interpolation");
Near(Iso13790MonthlyLegacyKernel.Eq72CoolingWithUnoccupied(40,8,.25),32,1e-12,"Eq72 prose-defined linear interpolation");

var net=new Iso13790FiveR1CNetwork(50,225,125,8_250_000,50,100,60,775,1137.5,120);
var rows=Enumerable.Range(0,24).Select(i=>new Iso13790FiveR1CHourInput((i/2)%12+1,5,5,200,100,20,26,5000,-5000)).ToArray();
var one=Iso13790FiveR1C.CalculateActualLoadOneHour(net,rows[0],20);
Req(double.IsFinite(one.AppliedLoadW)&&double.IsFinite(one.AirC),"5R1C one-hour finite");
var sim=Iso13790FiveR1C.Simulate(net,rows,20);
Req(sim.Hours.Count==24,"5R1C 24h");
Near(sim.HeatingKWh,sim.MonthlyHeatingKWh.Sum(),1e-12,"5R1C heating aggregation");
Near(sim.CoolingKWh,sim.MonthlyCoolingKWh.Sum(),1e-12,"5R1C cooling aggregation");
var facade=Iso13790ThermalBalanceFacade.CalculateLegacyFiveR1C(new("ZT-LEGACY",net,rows,20));
Req(facade.Method==EpbThermalBalanceMethod.Legacy5R1C,"facade method");
Req(facade.ProfileId=="ISO13790_LEGACY","facade profile");
Req(facade.Zones[0].Months.Count==12,"facade 12 months");
Req(facade.Diagnostics.Any(x=>x.Contains("PRIMARY_SOURCE_RECONCILED")),"facade provenance diagnostic");
Near(facade.AnnualHeatingNeedKilowattHours,sim.HeatingKWh,1e-12,"facade heating parity");

Console.WriteLine($"ISO 13790 PHASE 7.15 PRIMARY-PDF-RECONCILED TESTS PASS: {pass} checks");
