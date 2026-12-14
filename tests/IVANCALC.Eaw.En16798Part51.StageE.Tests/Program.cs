using System.Text.Json;
using IVANCALC.Eaw.BuildingIntegration;
using A = IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy;
using V = IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;

static void Check(bool ok,string message)
{
    if(!ok)throw new InvalidOperationException("FAIL: "+message);
}
static void MustReject(Action f,string message)
{
    try {f();} catch(ArgumentException) { return; } catch(InvalidOperationException) {return;}
    throw new InvalidOperationException("FAIL: expected HOLD: "+message);
}
var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"python_oracle.json")));
int passed=0;
foreach(var row in json.RootElement.EnumerateArray())
{
    var eq=row.GetProperty("equation").GetString();
    var a=row.GetProperty("args").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
    var expected=row.GetProperty("expected").GetDouble();
    double computed=eq switch
    {
        "72"=>A.FanElectricKwh(a[0],a[1],a[2],a[3],a[4],a[5],a[6]),
        "73"=>A.FanEfficiency(a[0],a[1]),
        "76"=>A.GroundExchangeKwh(a[0],a[1],a[2],a[3],a[4],a[5],a[6]),
        "78"=>A.HeatingWithoutRecoveryKwh(a[0],a[1],a[2],a[3],a[4],a[5],a[6]),
        "79"=>A.RecirculationKwh(a[0],a[1],a[2],a[3],a[4],a[5],a[6]),
        "80"=>A.CoolingCoilKwh(a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7],a[8]),
        "83"=>A.HumidificationWaterKg(a[0],a[1],a[2],a[3],a[4]),
        "84"=>A.HeatingCoilKwh(a[0],a[1],a[2],a[3],a[4],a[5],a[6]),
        "87"=>A.AuxiliaryKwh(a[0],a[1],a[2]),
        _=>throw new Exception("missing equation")
    };
    Check(double.IsFinite(computed)&&Math.Abs(computed-expected)<=1e-11*Math.Max(1,Math.Abs(expected)),"Python–C# eq "+eq);
    passed++;
}

static V.Receipt In(string id,V.PathCategory category,double v,double m)
    =>new(id,category,v,m,"MODEL:PHYSICAL_FLOW");
static En16798Part7Iso52016Coupling.HourBoundary Physical(string zone,string scenario,int h)
{
    var receipts=new []{In("SUP",V.PathCategory.MechanicalSupply,1000,1200),
        In("EXT",V.PathCategory.MechanicalExtract,-900,-1080),
        In("LEAK",V.PathCategory.Leakage,-100,-120)};
    var flow=new V.Result(zone,scenario,h,0,0,1,receipts,1000,900,0,100,1200,1200,"EN16798-7:ACTUAL");
    return new En16798Part7Iso52016Coupling.HourBoundary(flow,18,0,1005,335,0,335,18,"EN16798-7");
}
static A.HourInput Input(string zone,string scenario,int hour,string ahuId="AHU1",string source="MODEL:AHU1")
    =>new(zone,scenario,hour,ahuId,source,1.2,.000279,500,400,.6,.65,
        25,15,18,0,.010,.008,.012,.680,.1,.05,.01,18);
foreach(var n in new[]{8760,8784})foreach(var scenario in new[]{"SITE","REFERENCE"})
{
    var inputs=Enumerable.Range(0,n).Select(h=>Input("Z1",scenario,h)).ToArray();
    var physical=Enumerable.Range(0,n).Select(h=>Physical("Z1",scenario,h)).ToArray();
    var receipt=A.Evaluate(inputs[0],physical[0],1);
    Check(receipt.FanElectricKwh>0&&receipt.CoolingCoilRemovedKwh>0&&receipt.HeatingCoilRequiredKwh>0,"positive mechanical physical energies");
    Check(Math.Abs(receipt.MechanicalSupplyM3H-1000)<1e-12,"uncontrolled flow never converted to fan supply");
    var result=A.AuditYear(new Dictionary<string,IReadOnlyList<A.HourInput>>{{"Z1",inputs}},
        new Dictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>>{{"Z1",physical}},
        Enumerable.Repeat(1d,n).ToArray());
    Check(Math.Abs(result.FanKwh-n*receipt.FanElectricKwh)<1e-7,"annual fan closure");
    Check(result.PhysicalDevices==1 && result.NationalPostingStatus.StartsWith("HOLD"),"no automatic H5050 posting");
    passed+=4;
}
MustReject(()=>A.Evaluate(Input("Z1","SITE",0),Physical("Z1","REFERENCE",0),1),"cross-climate");passed++;
MustReject(()=>A.Evaluate(Input("Z1","SITE",1),Physical("Z1","SITE",0),1),"hour lineage");passed++;
MustReject(()=>A.Evaluate(Input("Z1","SITE",0,source:"UNKNOWN"),Physical("Z1","SITE",0),1),"non-source");passed++;
MustReject(()=>A.FanElectricKwh(100,100,300,300,0,.6,1),"invalid eta");passed++;
MustReject(()=>A.Evaluate(Input("Z1","SITE",0) with {MechanicalSupplyTemperatureC=19},Physical("Z1","SITE",0),1),"supply temperature inconsistent with ISO");passed++;
MustReject(()=>A.AuditYear(new Dictionary<string,IReadOnlyList<A.HourInput>>{{"Z1",new[]{Input("Z1","SITE",0)}}},
    new Dictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>>{{"Z1",new[]{Physical("Z1","SITE",0)}}},
    new[]{1d,1d}),"missing hour");passed++;
MustReject(()=>A.AuditYear(new Dictionary<string,IReadOnlyList<A.HourInput>>{
        {"Z1",new[]{Input("Z1","SITE",0)}},{"Z2",new[]{Input("Z2","SITE",0)}}},
    new Dictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>>{
        {"Z1",new[]{Physical("Z1","SITE",0)}},{"Z2",new[]{Physical("Z2","SITE",0)}}},
    new[]{1d}),"shared multi-zone physical fan double count");passed++;
// Independently sourced per-device national component comparison, never a new H5050 posting.
var first24=Enumerable.Range(0,24).Select(i=>A.Evaluate(Input("Z1","SITE",i),Physical("Z1","SITE",i),1)).ToArray();
var months=Enumerable.Range(0,24).Select(i=>i<12?1:2).ToArray();
var m1=first24.Take(12).Sum(x=>x.FanElectricKwh);
var m2=first24.Skip(12).Sum(x=>x.FanElectricKwh);
var nat=new[]{new A.NationalFanMonth("AHU1","H5057:NATIVE_AHU1","H5050:AHU1_FAN",1,m1,m1),
    new A.NationalFanMonth("AHU1","H5057:NATIVE_AHU1","H5050:AHU1_FAN",2,m2,m2)};
var comp=A.ReconcileNationalFanMonths(first24,months,nat);
Check(comp.MatchedDeviceMonths==2&&comp.Status.Contains("NO_SECOND_POSTING"),"native device month evidence reconciliation");passed++;
MustReject(()=>A.ReconcileNationalFanMonths(first24,months,new[]{nat[0],nat[1] with {H5050PostedFanKwh=m2+1}}),"national H5050 kWh mismatch");passed++;
MustReject(()=>A.ReconcileNationalFanMonths(first24,months,new[]{nat[0],nat[1] with {H5050ComponentId="H5050:CHANGED"}}),"H5050 identity must be stable over months");passed++;
MustReject(()=>A.AuditYear(new Dictionary<string,IReadOnlyList<A.HourInput>>{{"Z1",new[]{Input("Z1","SITE",0),Input("Z1","REFERENCE",1)}}},
    new Dictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>>{{"Z1",new[]{Physical("Z1","SITE",0),Physical("Z1","REFERENCE",1)}}},
    new[]{1d,1d}),"mixed climate scenario");passed++;
Console.WriteLine($"EN16798-5-1 Stage E: {passed}/{passed} PASS; independent Python vectors = {json.RootElement.GetArrayLength()}; paired annual/leap scenarios PASS; national posting HOLD by design");
