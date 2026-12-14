using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using R8=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver;
using R7=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicAdapter;
using R6=IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

int total=0,fail=0;
void Run(string name,Action action){total++;try{action();Console.WriteLine("PASS "+name);}catch(Exception e){fail++;Console.WriteLine("FAIL "+name+": "+e);}}
void Assert(bool condition,string msg="assertion failed"){if(!condition)throw new Exception(msg);}
void Reject(string name,Action action,string code)=>Run(name,()=>{try{action();}catch(InvalidOperationException ex) when(ex.Message.Contains(code,StringComparison.Ordinal)){return;}throw new Exception("expected "+code);});
const string topology="FROZEN:R8:SYSTEM:1";
const string evidence="ZONE_MANAGER:PHYSICAL:PUMP-1";
R6.FrozenPump Pump()=>new("PUMP-1","HYDRAULIC_PUMP:PUMP-1","SYS-A",
    new[]{"HEAT","DHW"},new[]{R6.Service.Heating,R6.Service.Dhw},"ZONE-1",
    .0001,10000,.02,"FLUID","H5056/PUMP-1/PHYSICAL",evidence,topology,"ZONE_MANAGER:R8:DEVICE");
R8.PumpControl Control()=>new("PUMP-1",10,"H5056:RESOLVED_EFFORT:REFERENCE",
    "HYDRAULIC_NETWORK:CALIBRATED_EQUIVALENT_K","FLUID",
    "VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED",topology);
R8.CircuitControl[] Physics()=>new[]{
    new R8.CircuitControl("PUMP-1","HEAT",10,1000,4200,"ZONE_MANAGER:CIRCUIT_HEAT"),
    new R8.CircuitControl("PUMP-1","DHW",10,1000,4200,"ZONE_MANAGER:CIRCUIT_DHW")};
P.Plan Plan(ClimateBasis climate,int year=2026,bool mismatch=false,double demandFactor=1)
{
    var n=DateTime.IsLeapYear(year)?8784:8760;
    var rows=new List<P.Hour>(n*2);
    for(var h=0;h<n;h++)
    {
        double factor=h%4==0?0:demandFactor;
        var hydraulic=.001*factor*factor*factor; // calibrated K and total flow=0.0001*factor
        var electric=hydraulic*10;
        var a=electric*.5;
        var b=electric*.5;
        if(mismatch&&h==1)a=.012;
        rows.Add(new P.Hour(h,"HEAT",P.Service.Heating,"ZONE-1","ZONE-1","PUMP-1",
            2.095*factor-a+0.005*factor,2.0*factor,.1*factor,.02*factor,0,
            a,0,"NATIVE_HOURLY:THERMAL:HEAT"));
        rows.Add(new P.Hour(h,"DHW",P.Service.Dhw,"ZONE-1","ZONE-1","PUMP-1",
            2.095*factor-b+0.005*factor,2.0*factor,.1*factor,.02*factor,0,
            b,0,"NATIVE_HOURLY:THERMAL:DHW"));
    }
    return new P.Plan(year,climate,topology,rows);
}
// Source thermal first law requires input + pumpHeat = useful + distribution
// and total duty=4.2 kWh for flow .0001 m³/s.
Dictionary<ClimateBasis,P.Plan> Plans(int year=2026,bool mismatch=false,double factor=1)=>new()
    {{ClimateBasis.Site,Plan(ClimateBasis.Site,year,mismatch,factor)},
     {ClimateBasis.Reference,Plan(ClimateBasis.Reference,year,false,factor)}};
// corrected physical source thermal per service: useful=2.0, pipe=.1 => source=2.1-pumpHeat
Dictionary<ClimateBasis,P.Plan> ValidPlans(int year=2026,bool mismatch=false,double factor=1)
{
    var x=Plans(year,mismatch,factor);
    foreach(var c in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        x[c]=x[c] with {Circuits=x[c].Circuits.Select(h=>h with
            {SourceThermalKwh=h.TerminalUsefulKwh+h.DistributionExchangeKwh-h.PumpHeatToFluidKwh}).ToArray()};
    return x;
}
R8.Output Produce(Dictionary<ClimateBasis,P.Plan>? p=null)=>R8.Solve(new[]{Pump()},new[]{Control()},Physics(),p??ValidPlans());
Run("source-derived SITE/REFERENCE 8760 points, pump shared between Heating and DHW",()=>{
    var o=Produce();Assert(o.Complete && o.Points.Count==2*8760);
    Assert(o.Points.Count(x=>x.OperatingHours==0)>0);
    var active=o.Points.First(x=>x.OperatingHours>0);
    Assert(Math.Abs(active.VolumeFlowM3s-.0001)<1e-11);
    Assert(Math.Abs(active.PressurePa-10000)<1e-5);
    Assert(Math.Abs(active.HeatToFluidKwh-.01)<1e-8);
    Assert(Math.Abs(active.HeatToZoneKwh)<1e-8);
    var p=ValidPlans();var r7=R7.Produce(new[]{Pump()},o.Points,p);
    Assert(r7.Complete&&r7.Sources.Count==2*8760);
    var r6=R6.Bind(new[]{Pump()},r7.Sources,p,null);
    Assert(r6.SourceHourlyClosure && r6.SourceDrivenPlans[ClimateBasis.Site].PhysicalPumpHours!.Count==8760);
    Assert(!r6.NativeH5050PumpClosure);
});
Run("2028 leap-year 8784 exact complete hours for both climates",()=>{
    var o=Produce(ValidPlans(2028));Assert(o.Complete && o.Points.Count==2*8784);
});
Run("quarter-load network pressure reduces quadratically and electricity cubically",()=>{
    var o=Produce(ValidPlans(factor:.25));var x=o.Points.First(p=>p.OperatingHours>0);
    Assert(Math.Abs(x.VolumeFlowM3s-.000025)<1e-11);
    Assert(Math.Abs(x.PressurePa-625)<1e-6);
    Assert(Math.Abs(x.HeatToFluidKwh-.01*.015625)<1e-10);
});
Run("missing hourly thermal source is an explicit HOLD, no manufactured kWh",()=>{
    var o=R8.Solve(new[]{Pump()},new[]{Control()},Physics(),new Dictionary<ClimateBasis,P.Plan>());
    Assert(!o.Complete&&o.Points.Count==0&&o.Blockers.Contains("NATIVE_TWO_CLIMATE_HOURLY_THERMAL_CIRCUITS_MISSING"));
});
Run("missing frozen national expenditure factor blocks instead of inserting default",()=>{
    var o=R8.Solve(new[]{Pump()},Array.Empty<R8.PumpControl>(),Physics(),ValidPlans());
    Assert(!o.Complete&&o.Blockers.Contains("FROZEN_HYDRAULIC_NETWORK_CONTROLS_MISSING"));
});
Run("missing frozen circuit physics blocks instead of guessing water properties",()=>{
    var o=R8.Solve(new[]{Pump()},new[]{Control()},Array.Empty<R8.CircuitControl>(),ValidPlans());
    Assert(!o.Complete&&o.Blockers.Contains("FROZEN_CIRCUIT_THERMOPHYSICAL_INPUTS_MISSING"));
});
Reject("thermal pump feedback cannot be ignored",()=>Produce(ValidPlans(mismatch:true)),"NATIVE_THERMAL_PUMP_FEEDBACK_NOT_CLOSED");
Reject("wrong topology on controls",()=>R8.Validate(new[]{Pump()},new[]{Control() with {FrozenTopologyEvidence="other"}},Physics()),"CONTROL_TOPOLOGY_MISMATCH");
Reject("invented national factor provenance",()=>R8.Validate(new[]{Pump()},new[]{Control() with {NormativeCoefficientEvidence="ASSUMED"}},Physics()),"NORMATIVE_FACTOR_SOURCE_UNVERIFIED");
Reject("unsupported hourly control cannot be substituted",()=>R8.Validate(new[]{Pump()},new[]{Control() with {ControlEvidence="ON_OFF"}},Physics()),"UNSUPPORTED_CONTROL_LAW");
Reject("zero delta T is invalid",()=>R8.Validate(new[]{Pump()},new[]{Control()},Physics().Select(x=>x with {DesignDeltaTemperatureK=0}).ToArray()),"CIRCUIT_THERMOPHYSICAL_SOURCE_INVALID");
Reject("duplicate physical circuit data",()=>R8.Validate(new[]{Pump()},new[]{Control()},new[]{Physics()[0],Physics()[0]}),"DUPLICATE_CIRCUIT_CONTROL");
Reject("duplicate physical pump control",()=>R8.Validate(new[]{Pump()},new[]{Control(),Control()},Physics()),"DUPLICATE_PUMP_CONTROL");
Reject("exceeds rated flow",()=>Produce(ValidPlans(factor:1.5)),"DESIGN_FLOW_EXCEEDED");
Reject("temperature unknown not converted from arbitrary monthly kWh",()=>R8.Validate(new[]{Pump()},new[]{Control()},Physics().Select(x=>x with {DesignDeltaTemperatureK=double.NaN}).ToArray()),"CIRCUIT_THERMOPHYSICAL_SOURCE_INVALID");
Reject("motor heat destination inconsistent with hardware",()=>R8.Validate(new[]{Pump()},new[]{Control() with {MotorLossDestination="ZONE"}},Physics()),"MOTOR_LOSS_LOCATION_INCONSISTENT");
Reject("absent circuit hourly entry",()=>Produce(ValidPlans().ToDictionary(x=>x.Key,x=>x.Value with {Circuits=x.Value.Circuits.Skip(1).ToArray()})),"NATIVE_CIRCUIT_YEAR_INCOMPLETE");
Reject("duplicate native source hour",()=>Produce(ValidPlans().ToDictionary(x=>x.Key,x=>x.Value with {Circuits=x.Value.Circuits.Skip(1).Append(x.Value.Circuits[1]).ToArray()})),"DUPLICATE_HOURLY_CIRCUIT");
Console.WriteLine($"Stage72R8: {total-fail}/{total} PASS; failures={fail}");Environment.Exit(fail==0?0:1);
