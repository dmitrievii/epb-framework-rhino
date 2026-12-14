using Ivancalc.Epb.En15193;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

int passed=0;
void Check(bool condition,string name){if(!condition)throw new Exception("FAIL " + name);Console.WriteLine("PASS " + name);passed++;}
void Reject(Action action,string name){
    try{action();}catch(ArgumentException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}
    throw new Exception("Expected fail-closed: "+name);
}
var zoneId=new ZoneId("Z1");
var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
var inputs=Enumerable.Range(0,8760).Select(i=>new LightingHourInput("Z1","CIRCUIT-01","MODEL:FACTORS",
    start.AddHours(i),1.0,500,1.0,1.0,1.0,.5,0,20,0,0,.8,.3,.6)).ToArray();
var results=EpbLightingBridge.CalculateHours(inputs);
var sources=new EawEn15193NationalMethodSources("MODEL:ANNUAL_METHOD1_2025",
    "NORM:EN15193_2021_ANNEX_A_REVIEWED","MODEL:DAYLIGHT_DETAILS_QUALIFIED",
    "MODEL:OCCUPANCY_CONTROL_QUALIFIED","MODEL:STANDBY_QUALIFIED","MODEL:UTC_STANDARD_YEAR");
var months=Enumerable.Range(0,8760).ToDictionary(i=>start.AddHours(i),i=>start.AddHours(i).Month);
var eligible=LightingProcedures.SelectMethod("method1","detailed_design",detailedLightingSystemDataAvailable:true);
var quality=LightingEvidence.AssessQualityControl("method1",2365.2,
    calculationOrMeasurementMethodDocumented:true,
    partialFactorTolerancesDocumented:true,derivationAssumptionsDocumented:true);
H5059DetailedEn15193Evidence Freeze(IReadOnlyList<LightingHourResult> data,
    EawEn15193NationalMethodSources? src=null,
    IReadOnlyDictionary<DateTimeOffset,int>? map=null,
    LightingMethodEligibility? eligibility=null,
    SoftwareEvidenceGate? qualityGate=null) =>
    EawEn15193NationalEvidenceFactory.FreezeMethod1(zoneId,data,80,120,
        src??sources,map??months,eligibility??eligible,qualityGate??quality);
var actual=Freeze(results);
Check(actual.CompleteCalendarHours==8760,"source-exact 8760h");
Check(Math.Abs(actual.AnnualLightingEnergyKilowattHours-2365.2)<1e-6,"electrical result includes standby once");
Check(Math.Abs(actual.EnLeniKilowattHoursPerSquareMetreYear-actual.AnnualLightingEnergyKilowattHours/80)<1e-10,"EN LENI uses useful area");
Check(Math.Abs(actual.AnnualLightingEnergyKilowattHours/120-actual.EnLeniKilowattHoursPerSquareMetreYear)>1.0,"Austrian BGF and EN useful area differ");
Check(Math.Abs(actual.MonthlyEnergyKilowattHours.AnnualSum-actual.AnnualLightingEnergyKilowattHours)<1e-7,"12 months conserve annual electricity");
Check(actual.MonthlyEnergyKilowattHours.January>actual.MonthlyEnergyKilowattHours.February,"native months preserve real calendar, not generic usage-day allocation");
Reject(()=>Freeze(results.Take(8759).ToArray()),"missing annual hour");
Reject(()=>Freeze(results.Take(8759).Append(results[8758]).ToArray()),"duplicate owned hour");
Reject(()=>Freeze(results,sources with{DaylightSourceId="RESEARCH:SIA_RELATIVE_TAUV"}),"research-only daylight source");
Reject(()=>Freeze(results,sources with{NationalChoiceSourceId=""}),"missing Annex A source");
Reject(()=>Freeze(results,sources with{CalendarSourceId="UNVERIFIED:year"}),"unverified calendar");
Reject(()=>Freeze(
    results.Select((x,i)=>i==0?x with{FactorQualification=EawEn15193HourlyFlux.DynamicQualification}:x).ToArray()),
    "research dynamic controller cannot certify Annex F.9");
Reject(()=>Freeze(
    results.Select((x,i)=>i==0?x with{MethodId="EN15193-METHOD2-QUICK"}:x).ToArray()),
    "EN Method 2 not H5059 full-detail alternative");
Reject(()=>Freeze(
    results.Select((x,i)=>i==0?x with{TotalElectricalEnergyKwh=1234}:x).ToArray()),
    "working and standby must balance total electrical energy");
Reject(()=>Freeze(
    results.Select((x,i)=>i==0?x with{ZoneId="Z2"}:x).ToArray()),
    "cross-zone electricity");
Reject(()=>Freeze(results,map:new Dictionary<DateTimeOffset,int>()),"missing explicit national calendar month mapping");
Reject(()=>Freeze(results,eligibility:LightingProcedures.SelectMethod("method2","concept")),"Method 2 eligibility cannot qualify Austrian detailed route");
Reject(()=>Freeze(results,qualityGate:LightingEvidence.AssessQualityControl("method1",2365.2,
    calculationOrMeasurementMethodDocumented:true,partialFactorTolerancesDocumented:false,derivationAssumptionsDocumented:true)),
    "incomplete EN Method1 quality gate");
Console.WriteLine($"WP01.4 NORMATIVE PRIORITY FACTORY PASS: {passed} cases");
