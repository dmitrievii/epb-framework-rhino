using IVANCALC.Epb.Core.TechnicalSystems;
var total=0;
void Close(double actual,double expected,string label,double rtol=1e-11)
{
    if (!double.IsFinite(actual)||Math.Abs(actual-expected)>rtol*Math.Max(1,Math.Abs(expected)))
        throw new Exception($"FAIL {label}: {actual:R} != {expected:R}");
    total++;Console.WriteLine("PASS "+label);
}
void Check(bool yes,string label){if(!yes)throw new Exception("FAIL "+label);total++;Console.WriteLine("PASS "+label);}
void Reject(Action f,string code){try{f();throw new Exception("FAIL no rejection "+code);}catch(Exception ex) when (ex is ArgumentException or InvalidOperationException){Check(!ex.Message.StartsWith("FAIL no rejection",StringComparison.Ordinal),code);}}
En15316Part43FrozenContract NewContract(En15316Part43Method method,double area=20)
{
    var pv=(int)method>=4;
    return En15316Part43FrozenContractValidator.Freeze(new(
        pv?"PV-01":"SOL-01",pv?En15316Part43SourceKind.Photovoltaic:En15316Part43SourceKind.SolarThermal,
        method,pv?"RHINO:pv-01":"RHINO:collector-01",area,"PRODUCT:EN43/TEST-EXACT","HOURLY:ISO52010/EPW",
        pv?"ELECTRIC-BUS":"HEAT-BUS",pv?"BUILDING_ELECTRICITY":"DHW",
        pv?null:"EN15316-5:TANK-01",Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:EN43_METHOD"));
}
// Numerical values evaluated independently with the user's audited Python v0.8 package.
Close(En15316Part43Numerical.PvPeakPowerKW(.2,40),8,"PV (64/67/69) peak power");
Close(En15316Part43Numerical.PvPlaneIrradiationKWhM2(1000,1.1),1100,"PV (63/66) plane irradiation");
Close(En15316Part43Numerical.PvElectricityKWh(1150,8,.82,1),7544,"PV (62) annual");
Close(En15316Part43Numerical.PvElectricityKWh(97,8,.82,1),636.32,"PV (65) monthly");
Close(En15316Part43Numerical.PvElectricityKWh(.35,8,.82,1),2.296,"PV (68) hourly");
foreach(var (method,n,radiation) in new[]{(En15316Part43Method.PvAnnual,1,1150d),(En15316Part43Method.PvMonthly,12,97d),(En15316Part43Method.PvHourly,8760,.35)})
{
    var s=NewContract(method,40);
    var r=En15316Part43Numerical.CalculatePv(new(s,Enumerable.Repeat(radiation,n).ToArray(),8,.82,1,"PRODUCT:PV-PERFORMANCE-FACTOR"));
    Close(r.AnnualElectricityKWh,n*radiation*8*.82,"PV "+method+" full series");
    Check(r.ElectricityKWh.Count==n && r.AuxiliaryElectricityKWh==0 && r.ThermalOutputKWh==0 && r.PostingBoundary.Contains("NO_H5056"),"PV "+method+" ownership");
}
var leap=En15316Part43Numerical.CalculatePv(new(NewContract(En15316Part43Method.PvHourly,40),
    Enumerable.Repeat(0.25,8784).ToArray(),8,.8,1,"PRODUCT:PV-PERFORMANCE-FACTOR"));
Close(leap.AnnualElectricityKWh,8784*1.6,"PV leap year 8784 hours");
Reject(()=>En15316Part43Numerical.CalculatePv(new(NewContract(En15316Part43Method.PvMonthly),new double[11],8,.8,1,"PRODUCT:FOO")),"Reject PV wrong month count");
Reject(()=>En15316Part43Numerical.CalculatePv(new(NewContract(En15316Part43Method.PvAnnual),new double[1],8,.8,1,"H5056_DEFAULT")),"Reject PV inferred performance");
Reject(()=>En15316Part43Numerical.PvElectricityKWh(100,8,.8,0),"Reject PV reference irradiance zero");
Close(En15316Part43Numerical.WaterHeatingReferenceTempC(60,10,5),11.6+1.18*60+3.86*10-1.32*5,"Solar (20)");
Close(En15316Part43Numerical.SpaceHeatingReferenceTempC(35),81.25,"Solar (27)");
Close(En15316Part43Numerical.HemisphericalIAM(.9,.8),.72,"Solar (13a)");
Close(En15316Part43Numerical.CollectorLoopH(3.8,.012,5,20),4.53,"Solar (34)");
Close(En15316Part43Numerical.StorageCapacityCorrection(20,260),1.5498136362402761,"Solar (29)");
Close(En15316Part43Numerical.XFactor(20,4.53,.92,55,5,1.5498136362402761,720,1800),2.58360132415799,"Solar (33)");
Close(En15316Part43Numerical.YFactor(20,.94,.78,.92,270,720,1800),1.45701504,"Solar (35)");
Close(En15316Part43Numerical.SolarStorageLossKWh(4,260,350,20,65,1,16,720),104.832,"Solar (38) exact factor ordering");
Close(En15316Part43Numerical.FirstSolarEstimateKWh(.95,1,-.13,-.04,.02,.002,-.0001,2.58360132415799,1.45701504,1800),2007.869502612699,"Solar (36)");
Close(En15316Part43Numerical.SolarOutputKWh(2007.869502612699,104.832,1800),1800,"Solar (39) cap");
Close(En15316Part43Numerical.PumpAuxiliaryKWh(45,140),6.3,"Solar (44) units");
Close(En15316Part43Numerical.MonthlyPumpHours(2000,300,6000),100,"Solar (45)");
Close(En15316Part43Numerical.ReducedBackupLossKWh(100,.79),100,"Solar (48) lower branch");
Close(En15316Part43Numerical.ReducedBackupLossKWh(100,.8),20,"Solar (48) upper branch");
Close(En15316Part43Numerical.TestResultInterpolate(60,40,80,10,30),20,"Solar Method 1 (3)");
Close(En15316Part43Numerical.TestSolarStorageLoss(100,1000,60,20,.5),23.802015426804086,"Solar Method 1 (8)");
var mr=En15316Part43Numerical.CalculateSolarMethod2(new(
    NewContract(En15316Part43Method.SolarThermalMonthly),1800,1800,20,350,260,0,4,20,65,16,55,5,
    4.53,.92,.94,.78,270,.95,1,-.13,-.04,.02,.002,-.0001,720,45,140,.8,.1));
var solarMonth=new En15316Part43Numerical.SolarMethod2MonthlyInputs(
    NewContract(En15316Part43Method.SolarThermalMonthly),1800,1800,20,350,260,0,4,20,65,16,55,5,
    4.53,.92,.94,.78,270,.95,1,-.13,-.04,.02,.002,-.0001,720,45,140,.8,.1);
var solarYear=En15316Part43Numerical.CalculateSolarMethod2Year(Enumerable.Repeat(solarMonth,12).ToArray());
Close(solarYear.AnnualSolarContributionKWh,21600,"Method 2 year aggregation");
Close(solarYear.AnnualAuxiliaryElectricityKWh,75.6,"Method 2 annual pump");
Check(solarYear.Months.Count==12 && solarYear.PostingBoundary.Contains("NO_H5056"),"Method 2 year posting gate");
Reject(()=>En15316Part43Numerical.CalculateSolarMethod2Year(Enumerable.Repeat(solarMonth,11).ToArray()),"Method 2 11 months rejected");
Close(mr.X,2.58360132415799,"Solar Method 2 X full");
Close(mr.Y,1.45701504,"Solar Method 2 Y full");
Close(mr.TemporarySolarKWh,2007.869502612699,"Solar Method 2 temporary full");
Close(mr.SolarStorageLossKWh,104.832,"Solar Method 2 loss full");
Close(mr.SolarUsefulHeatKWh,1800,"Solar Method 2 contribution full");
Close(mr.PumpAuxiliaryKWh,6.3,"Solar Method 2 pump full");
Check(mr.PostingBoundary.Contains("NO_H5056"),"Solar Method 2 no duplicate posting");
Reject(()=>En15316Part43Numerical.CalculateSolarMethod2(new(
    NewContract(En15316Part43Method.SolarThermalMonthly),0,0,20,350,260,0,4,20,65,16,55,5,
    4.53,.92,.94,.78,270,.95,1,-.13,-.04,.02,.002,-.0001,720,45,140,.8,.1)),"Reject zero use, no silent Eq.33 divide");
var testCase=new En15316Part43SolarTestMethod1.Input(
    NewContract(En15316Part43Method.SolarThermalSystemTest),true,1000,400,250,720,300,8760,
    400,550,900,150,60,20,false,.04,.4,50,75);
var testResult=En15316Part43SolarTestMethod1.Calculate(testCase);
Close(testResult.DistributionFactor,250d*720/(300*8760),"Method 1 source distribution Eq2");
Close(testResult.BackupContributionKWh,1000-testResult.DistributionFactor*400,"Method 1 backup Eq4");
Close(testResult.SolarFraction,testResult.DistributionFactor*.4,"Method 1 solar fraction Eq7");
Check(testResult.PostingBoundary.Contains("NO_H5056"),"Method 1 isolated source ledger");
Reject(()=>En15316Part43SolarTestMethod1.Calculate(testCase with {AnnualTestSolarContributionKWh=200000}),"Method 1 rejects over-generation");
var in3=new En15316Part43HourlySolar.Input(NewContract(En15316Part43Method.SolarThermalHourlyCollectorStorage,4),
    "HS",20,10,500,2,2,.75,.95,3.5,.01,.05,4186,40,5,8,30,.5,1);
int callbackCalls=0;
var out3=En15316Part43HourlySolar.Calculate(in3,req=>
{
    Check(req.IterationNumber==callbackCalls && req.IsFinal==(callbackCalls==3),"M3 storage sequence "+callbackCalls);
    callbackCalls++;
    return new(35,30,Math.Min(req.RequestedHeatKWh,.5));
});
Check(out3.Iterations.Count==4,"M3 4 calls");
Close(out3.Iterations[0].AverageCollectorTemperatureC,31.911132345914954,"M3 initial T Eq51");
Close(out3.Iterations[0].NextAverageCollectorTemperatureC,32.397876683140616,"M3 revised T Eq58");
Close(out3.FinalLoopHeatOutputKWh,.9928003737056268,"M3 collector loop Eq57");
Close(out3.FinalLoopOutputRequestKWh,.5,"M3 capped final request, preceding within-hour acceptance");
Close(out3.FinalStorageAcceptedKWh,.5,"M3 source-owned accepted heat");
Close(out3.RecoverableLossKWh,.09897444334128915,"M3 recoverable loss Eq61");
Close(out3.AuxiliaryElectricityKWh,.005,"M3 controller aux Eq59");
Check(out3.PostingBoundary.Contains("NO_H5056"),"M3 not double-posted");
var night=En15316Part43HourlySolar.Calculate(in3 with {PlaneIrradianceWm2=0},req=>new(35,30,0));
Close(night.FinalLoopHeatOutputKWh,0,"M3 night yields no heat");
Close(night.AuxiliaryElectricityKWh,.045,"M3 night source branch Eq60");
var afterNight=En15316Part43HourlySolar.Calculate(in3 with{PreviousHourAcceptedHeatKWh=0},req=>new(35,30,Math.Min(req.RequestedHeatKWh,.5)));
Check(afterNight.FinalStorageAcceptedKWh>0,"M3 following morning recovers after night zero");
Close(afterNight.FinalLoopOutputRequestKWh,.5,"M3 in-hour rather than previous-calendar-hour cap");
Reject(()=>En15316Part43HourlySolar.Calculate(in3,req=>new(35,30,req.RequestedHeatKWh+1)),"M3 rejects nonconservative storage feedback");
Console.WriteLine($"EN15316-4-3 Stage 6C.2 tests PASS={total}");
