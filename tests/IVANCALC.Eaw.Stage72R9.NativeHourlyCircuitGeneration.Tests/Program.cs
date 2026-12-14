using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using R9=IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator;
using R8=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver;
using R7=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicAdapter;
using R6=IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
int tests=0,fail=0;
void Test(string n,Action a){tests++;try{a();Console.WriteLine("PASS "+n);}catch(Exception e){fail++;Console.WriteLine("FAIL "+n+": "+e);}}
void True(bool x,string? msg=null){if(!x)throw new Exception(msg??"expected true");}
void Reject(string n,Action a,string message)=>Test(n,()=>{try{a();}catch(InvalidOperationException e)when(e.Message.Contains(message,StringComparison.Ordinal)){return;}throw new Exception("expected "+message);});
const string topo="FROZEN:R9:PROJECT";
const string flowEvidence="ZONE_MANAGER:EXPLICIT_DESIGN_DELTA_T";
R6.FrozenPump Pump(bool cooling=false)=>cooling
    ? new("COOL","HYDRAULIC_PUMP:COOL","SYS-B",new[]{"COOL-LINE"},
        new[]{R6.Service.Cooling},"ZONE-2",.0001,10000,.02,"FLUID",
        "H5058/COOL/PHYSICAL","ZONE_MANAGER:COOL",topo,"ZONE_MANAGER:R9")
    : new("P1","HYDRAULIC_PUMP:P1","SYS-A",new[]{"HEAT","DHW"},
        new[]{R6.Service.Heating,R6.Service.Dhw},"ZONE-1",.0001,10000,.02,"FLUID",
        "H5056/P1/PHYSICAL","ZONE_MANAGER:P1",topo,"ZONE_MANAGER:R9");
R8.PumpControl Control(bool cooling=false)=>new(cooling?"COOL":"P1",10,
    cooling?"H5058:VERIFIED_FACTOR":"H5056:VERIFIED_FACTOR",
    "HYDRAULIC_NETWORK:EXPLICIT_QUADRATIC_RESISTANCE","FLUID",
    "VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED",topo);
R8.CircuitControl[] Circuits(bool cooling=false)=>cooling
    ? new[]{new R8.CircuitControl("COOL","COOL-LINE",10,1000,4200,flowEvidence)}
    : new[]{new R8.CircuitControl("P1","HEAT",10,1000,4200,flowEvidence),
            new R8.CircuitControl("P1","DHW",10,1000,4200,flowEvidence)};
R9.PumpRouting Routing(bool cooling=false)=>cooling
    ? new("COOL","HYDRAULIC_NETWORK:SINGLE_LINE",null)
    : new("P1","HYDRAULIC_NETWORK:VERIFIED_FULLY_MIXED_HEADER:P1",null);
R9.SourceYear Year(ClimateBasis climate,int year=2026,bool cooling=false,double factor=1)
{
    var n=DateTime.IsLeapYear(year)?8784:8760;
    var rows=new List<R9.OriginalCircuitHour>(n*(cooling?1:2));
    for(int h=0;h<n;h++)
    {
        double f=h%7==0?0:factor;
        if(!cooling)
        {
            rows.Add(new(h,"HEAT",P.Service.Heating,"ZONE-1","ZONE-1",2*f,.1*f,.02*f,
                "NATIVE_HOURLY:ISO52016_HEATING_EMITTER_DISTRIBUTION"));
            rows.Add(new(h,"DHW",P.Service.Dhw,"ZONE-2","ZONE-1",2*f,.1*f,.01*f,
                "NATIVE_HOURLY:DHW_DRAW_DISTRIBUTION"));
        }
        else rows.Add(new(h,"COOL-LINE",P.Service.Cooling,"ZONE-2","ZONE-2",4*f,.2*f,.01*f,
            "NATIVE_HOURLY:COOLING_EMITTER_DISTRIBUTION"));
    }
    return new(year,climate,topo,rows);
}
Dictionary<ClimateBasis,R9.SourceYear> Years(int year=2026,bool cooling=false,double factor=1)=>new(){
    {ClimateBasis.Site,Year(ClimateBasis.Site,year,cooling,factor)},
    {ClimateBasis.Reference,Year(ClimateBasis.Reference,year,cooling,factor)}
};
R9.Output Produce(int year=2026,bool cooling=false)=>R9.Generate(new[]{Pump(cooling)},new[]{Control(cooling)},
    Circuits(cooling),new[]{Routing(cooling)},Years(year,cooling));
Test("8760h both climates: 2 branches per pump; no circuit electricity posting",()=>{
    var x=Produce();True(x.Complete);True(x.Plans.Count==2&&x.HydraulicOperatingPoints.Count==17520);
    var plan=x.Plans[ClimateBasis.Site];True(plan.Circuits.Count==2*8760);
    True(plan.Circuits.All(p=>p.PumpElectricKwh==0));
    var a=plan.Circuits.First(x=>x.HourIndex==1);
    True(Math.Abs(a.PumpHeatToFluidKwh-.005)<1e-9);
    True(Math.Abs(a.SourceThermalKwh-2.095)<1e-9);
    True(plan.IndependentIsoZoneHours is null);
    // R7 → R6 creates one physical kWh receipt per pump and hour.
    var r7=R7.Produce(new[]{Pump()},x.HydraulicOperatingPoints,x.Plans);
    True(r7.Complete && r7.Sources.Count==17520);
    var r6=R6.Bind(new[]{Pump()},r7.Sources,x.Plans,null);
    True(r6.SourceHourlyClosure&&!r6.NativeH5050PumpClosure);
    var p=r6.SourceDrivenPlans[ClimateBasis.Site];
    True(p.PhysicalPumpHours!.Count==8760);
    var verified=P.Audit(p);
    True(verified.IndependentlyReceiptedPhysicalPumps&&!verified.IndependentlyVerifiedIsoFeedback);
    True(!verified.NationalH505xPosted);
    True(verified.PhysicalPumpMonths.All(x=>x.SharedAcrossServices));
});
Test("8784 leap year, exact year for both climates",()=>{
    var x=Produce(2028);True(x.Complete&&x.HydraulicOperatingPoints.Count==17568);
});
Test("cooling thermal source includes pump heat; no phantom heating",()=>{
    var x=Produce(cooling:true);True(x.Complete);
    var a=x.Plans[ClimateBasis.Site].Circuits.First(x=>x.HourIndex==1);
    True(a.Service==P.Service.Cooling);
    True(Math.Abs(a.PumpHeatToFluidKwh-.01)<1e-8);
    True(Math.Abs(a.SourceThermalKwh-4.21)<1e-9);
});
Test("quarter duty yields physical cubic electric reduction",()=>{
    var x=R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},Years(factor:.25));
    var a=x.HydraulicOperatingPoints.First(x=>x.OperatingHours>0);
    True(Math.Abs(a.PressurePa-625)<1e-7);
    True(Math.Abs(a.HeatToFluidKwh-.01*.015625)<1e-9);
});
Test("absence of actual SITE + REFERENCE hourly inputs returns HOLD",()=>{
    var x=R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},
        new Dictionary<ClimateBasis,R9.SourceYear>());
    True(!x.Complete&&x.Blockers.Contains("NATIVE_SITE_AND_REFERENCE_HOURLY_THERMAL_SOURCES_MISSING"));
});
Test("absence of physical topology returns HOLD",()=>{
    var x=R9.Generate(Array.Empty<R6.FrozenPump>(),new[]{Control()},Circuits(),
        new[]{Routing()},Years());True(!x.Complete&&x.Blockers.Contains("PHYSICAL_PUMP_ROSTER_MISSING"));
});
Reject("shared pump without independently verified hydraulic mixing",()=>R9.Generate(
    new[]{Pump()},new[]{Control()},Circuits(),
    new[]{Routing() with {CommonHeaderEvidence="INFERRED:FLOW_SHARE"}},Years()),"SHARED_PUMP_HEADER_MIXING_NOT_PROVEN");
Reject("missing hourly row fails, not interpolated",()=>{
    var src=Years();src[ClimateBasis.Site]=src[ClimateBasis.Site] with
        {Hours=src[ClimateBasis.Site].Hours.Skip(1).ToArray()};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},src);
},"SOURCE_HOURLY_CIRCUITS_INCOMPLETE");
Reject("duplicate circuit hour fails",()=>{
    var src=Years();var hours=src[ClimateBasis.Site].Hours;
    src[ClimateBasis.Site]=src[ClimateBasis.Site] with
        {Hours=hours.Skip(1).Append(hours[1]).ToArray()};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},src);
},"SOURCE_HOURLY_CIRCUIT_DUPLICATE");
Reject("negative independent source heat rejected",()=>{
    var src=Years();src[ClimateBasis.Site]=src[ClimateBasis.Site] with
        {Hours=src[ClimateBasis.Site].Hours.Select((h,i)=>i==0?h with {TerminalUsefulKwh=-.1}:h).ToArray()};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},src);
},"INVALID_INDEPENDENT_HOURLY_THERMAL_SOURCE");
Reject("aggregate monthly H505x provenance rejected",()=>{
    var src=Years();src[ClimateBasis.Site]=src[ClimateBasis.Site] with
        {Hours=src[ClimateBasis.Site].Hours.Select((h,i)=>i==0?h with {IndependentHourlySourceEvidence="H5056:MONTHLY_TOTAL"}:h).ToArray()};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},src);
},"INVALID_INDEPENDENT_HOURLY_THERMAL_SOURCE");
Reject("topology mutation between hours rejected",()=>{
    var src=Years();src[ClimateBasis.Site]=src[ClimateBasis.Site] with
        {Hours=src[ClimateBasis.Site].Hours.Select((h,i)=>i==2?h with {TerminalZoneId="ZONE-NEW"}:h).ToArray()};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},src);
},"SOURCE_HOURLY_TOPOLOGY_CHANGED");
Reject("flow greater than frozen rated design rejected",()=>R9.Generate(new[]{Pump()},new[]{Control()},
    Circuits(),new[]{Routing()},Years(factor:2)),"PUMP_DESIGN_FLOW_EXCEEDED");
Reject("wrong hydraulic source pump linkage rejected",()=>R9.Generate(new[]{Pump()},
    new[]{Control()},new[]{Circuits()[0] with {PumpId="UNKNOWN"},Circuits()[1]},
    new[]{Routing()},Years()),"CIRCUIT_PUMP_LINK_MISMATCH");
Reject("R9 source-side ISO source proof cannot impersonate R10 re-execution",()=>{
    var orig=Years();
    orig[ClimateBasis.Site]=orig[ClimateBasis.Site] with {IndependentlySolvedIsoZoneHours=new[]{
        new P.IsoZoneHour(0,"ZONE-1",999,"ISO52016:POST_PUMP_FEEDBACK:FAKE")}};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},orig);
},"ISO_SOURCE_SIDE_PROOF_FORBIDDEN_USE_R10_EXECUTOR");
Test("heating+dhw shared pump and independent cooling pump in same climate years",()=>{
    var original=Years();var cooling=Years(cooling:true);
    foreach(var c in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        original[c]=original[c] with {Hours=original[c].Hours.Concat(cooling[c].Hours).ToArray()};
    var o=R9.Generate(new[]{Pump(),Pump(true)},new[]{Control(),Control(true)},
        Circuits().Concat(Circuits(true)).ToArray(),new[]{Routing(),Routing(true)},original);
    True(o.Complete&&o.Plans[ClimateBasis.Site].Circuits.Count==3*8760);
    True(o.HydraulicOperatingPoints.Count==4*8760);
    var r7=R7.Produce(new[]{Pump(),Pump(true)},o.HydraulicOperatingPoints,o.Plans);
    var r6=R6.Bind(new[]{Pump(),Pump(true)},r7.Sources,o.Plans,null);
    True(r6.SourceHourlyClosure);
    var physical=r6.SourceDrivenPlans[ClimateBasis.Site].PhysicalPumpHours!;
    True(physical.Count==2*8760);
    True(physical.Any(x=>x.PumpId=="COOL" && x.ElectricKwh>0));
    True(physical.Any(x=>x.PumpId=="P1" && x.ElectricKwh>0));
});
Reject("ISO fake source without post-pump feedback provenance rejected",()=>{
    var x=Years();
    x[ClimateBasis.Site]=x[ClimateBasis.Site] with {IndependentlySolvedIsoZoneHours=new[]{
        new P.IsoZoneHour(0,"ZONE-1",0,"ISO52016:BASELINE")}};
    R9.Generate(new[]{Pump()},new[]{Control()},Circuits(),new[]{Routing()},x);
},"ISO_SOURCE_SIDE_PROOF_FORBIDDEN_USE_R10_EXECUTOR");
Console.WriteLine($"Stage72R9: {tests-fail}/{tests} PASS; failures={fail}");
Environment.Exit(fail==0?0:1);
