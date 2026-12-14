using IVANCALC.Eaw.Grasshopper.Runtime;
using S=IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime;
int count=0;
void Check(bool b,string what){count++;if(!b)throw new Exception($"C4 PHYSICAL FAILED: {what}");}
void Near(double a,double b,string what,double tol=1e-8) =>
    Check(double.IsFinite(a) && double.IsFinite(b) && Math.Abs(a-b)<=tol*Math.Max(1,Math.Abs(b)),what+ $": {a:R} != {b:R}");
void Reject(Func<S.Result> call,string what)
{
    bool rejected=false;
    try{call();}catch(Exception e)when(e is ArgumentException or InvalidOperationException){rejected=true;}
    Check(rejected,what);
}
S.Inputs Baseline(double q=5,double source=80,bool mix=false) =>new(q,1,1,20,source,10,50,20,1.3,1.16,90,.8,mix);
var nominal=S.Execute(Baseline());
Near(nominal.NominalFlowM3PerHour,10d/(1.16*20),"nominal flow");
Near(nominal.EmissionOnPowerKw,10,"rated power and calibrated LMTD");
Near(nominal.WaterSideOnPowerKw,10,"water-side=room-side");
Near(nominal.EmitterReturnTemperatureC,60,"nominal return");
Near(nominal.ActualOnHours,.5,"ON time");
Near(nominal.UnmetRoomHeatKwh,0,"zero unmet");
Near(nominal.DeliveredRoomHeatKwh,5,"delivered=needed");
Near(nominal.DutyFraction,.5,"duty");
Near(nominal.RelativeOnPower,1,"relative instantaneous");
Near(nominal.MeanRelativePower,.5,"relative average");
Near(nominal.UpstreamOnFlowM3PerHour,nominal.NominalFlowM3PerHour,"unmixed flow");
Near(nominal.RecirculatedOnFlowM3PerHour,0,"no recirculation");
Near(nominal.FirstLawResidualKwh,0,"first law");
Check(nominal.MinimumRequiredEmitterFlowTemperatureC is > 20 and < 80,"minimum supply found");
var mix=S.Execute(Baseline(mix:true));
Near(mix.ActualOnHours,.8,"mix targets 80% of available ON window",5e-8);
Near(mix.DeliveredRoomHeatKwh,5,"mix delivers");
Near(mix.FirstLawResidualKwh,0,"mix enthalpy conserved");
Check(mix.EmitterFlowTemperatureC<80&&mix.EmitterFlowTemperatureC>mix.EmitterReturnTemperatureC,"mix cools source");
Check(mix.UpstreamOnFlowM3PerHour<mix.NominalFlowM3PerHour,"source flow reduced by recirculation");
Near(mix.UpstreamOnFlowM3PerHour+mix.RecirculatedOnFlowM3PerHour,mix.NominalFlowM3PerHour,"mix mass balance");
Near(mix.NominalFlowM3PerHour*1.16*(mix.EmitterFlowTemperatureC-mix.EmitterReturnTemperatureC),
    mix.UpstreamOnFlowM3PerHour*1.16*(80-mix.EmitterReturnTemperatureC),"mix enthalpy rate");
var none=S.Execute(Baseline(q:0));
Near(none.DeliveredRoomHeatKwh,0,"zero demand");Check(none.ActualOnHours==0,"off when no demand");
var blocked=S.Execute(Baseline(source:15));
Near(blocked.UnmetRoomHeatKwh,5,"unavailable source no heating");
Check(blocked.RequiredOnHours is null,"no fake operating time when unavailable");
Check(double.IsFinite(blocked.FirstLawResidualKwh),"finite residual when unavailable");
var unavailable=S.Execute(Baseline() with {AvailableOnHours=0});
Near(unavailable.UnmetRoomHeatKwh,5,"schedule off");
var overload=S.Execute(Baseline(q:25));
Near(overload.DeliveredRoomHeatKwh,10,"full ON at nominal power");
Near(overload.UnmetRoomHeatKwh,15,"no artificial capacity expansion");
Check(overload.MinimumRequiredEmitterFlowTemperatureC is null,"requested design supply impossible");
Reject(()=>S.Execute(Baseline(source:100)),"oversupply requires mixing");
var oversupplyMixed=S.Execute(Baseline(source:100,mix:true));
Near(oversupplyMixed.DeliveredRoomHeatKwh,5,"source 100 with mix acceptable");
Check(oversupplyMixed.EmitterFlowTemperatureC<90,"mix limits emitter temperature");
Reject(()=>S.Execute(Baseline() with {NominalWaterDeltaK=100}),"invalid nominal return water");
Reject(()=>S.Execute(Baseline() with {WaterVolumetricHeatCapacityKwhPerM3K=0}),"zero water capacity");
Reject(()=>S.Execute(Baseline() with {EmitterExponent=double.NaN}),"nonfinite exponent");
Reject(()=>S.Execute(Baseline() with {StepHours=0}),"zero time interval");
Reject(()=>S.Execute(Baseline() with {AvailableOnHours=2}),"invalid available ON time");
Reject(()=>S.Execute(Baseline() with {DesiredOnDutyFraction=0}),"invalid duty");
Reject(()=>S.Execute(Baseline() with {NominalEmitterPowerKw=-1}),"invalid nominal power");
Reject(()=>S.Execute(Baseline() with {RequiredRoomHeatKwh=-1}),"cooling not allowed in heating-only model");
Reject(()=>S.Execute(Baseline() with {MaximumEmitterFlowTemperatureC=19}),"unphysical emitter limit");
Near(S.LogMeanWaterToRoomDeltaK(70,70,20),50,"LMTD equal differences");
Near(S.LogMeanWaterToRoomDeltaK(70,20,20),0,"LMTD cold return limit");
Reject(()=>{S.LogMeanWaterToRoomDeltaK(50,55,20);return nominal;},"invalid temperature ordering");
// cross-check rated steady state for arbitrary emitters, without using the original conflicting equations
for(int n=0;n<100;n++)
{
    var rnd=new Random(999+n);
    var ratedPower=1+rnd.NextDouble()*25;
    var mean=20+rnd.NextDouble()*50;
    var dW=2+rnd.NextDouble()*Math.Min(35,1.5*mean);
    var room=17+rnd.NextDouble()*8;
    var source=room+mean+dW/2;
    var p=new S.Inputs(ratedPower*.4,1,1,room,source,ratedPower,mean,dW,
        1+rnd.NextDouble()*.5,1+rnd.NextDouble()*.4,source+5,.8,false);
    var r=S.Execute(p);
    Near(r.EmissionOnPowerKw,ratedPower,"variable-rated power",1e-8);
    Near(r.EmitterReturnTemperatureC,room+mean-dW/2,"variable-rated return",1e-8);
    Near(r.DeliveredRoomHeatKwh,ratedPower*.4,"variable-rated delivered",1e-8);
    Near(r.FirstLawResidualKwh,0,"variable-rated first law",1e-8);
    Near(r.ActualOnHours,.4,"variable-rated ON fraction",1e-8);
}
// randomized series including mixing, capacity deficits, arbitrary step lengths and upper temp
var rng=new Random(153160104);
for(int i=0;i<250;i++)
{
    var room=15+rng.NextDouble()*12;
    var mean=25+rng.NextDouble()*40;
    var dW=5+rng.NextDouble()*Math.Min(25,1.8*mean);
    var upper=room+mean+dW/2+10;
    var source=room+rng.NextDouble()* (upper-room);
    var step=.25+rng.NextDouble()*3;
    var avail=step*rng.NextDouble();
    var q=1e-4 + rng.NextDouble()*30;
    var rated=1+rng.NextDouble()*20;
    var p=new S.Inputs(q,step,avail,room,source,rated,mean,dW,1+rng.NextDouble()*.5,
        1+rng.NextDouble()*.4,upper,.2+.8*rng.NextDouble(),rng.Next(2)==0);
    var r=S.Execute(p);
    Check(r.DeliveredRoomHeatKwh>=0&&r.DeliveredRoomHeatKwh<=q+1e-8,"delivered bounds");
    Near(r.DeliveredRoomHeatKwh+r.UnmetRoomHeatKwh,q,"request balance");
    Near(r.FirstLawResidualKwh,0,"strict energy ownership");
    Check(r.ActualOnHours<=avail+1e-10&&r.ActualOnHours>=0,"available time bounded");
    Check(r.EmitterFlowTemperatureC<=upper+1e-8,"emitter temperature limited");
    Near(r.UpstreamOnFlowM3PerHour+r.RecirculatedOnFlowM3PerHour,
        r.ActualOnHours==0?0:r.NominalFlowM3PerHour,"on-flow mass conserved",1e-8);
    if(r.ActualOnHours>0)
    {
        Check(r.EmitterFlowTemperatureC>=r.EmitterReturnTemperatureC,"supply >= return");
        Check(r.EmitterReturnTemperatureC>=room-1e-10,"return >= room");
        Near(r.WaterExtractedKwh,r.DeliveredRoomHeatKwh,"water emitter first law");
    }
}
// public service boundary uses exactly the same solver, not a second branch
var forwarded=En15316Part1Runtime.ResolveIntermittentEmitter(Baseline());
Near(forwarded.DeliveredRoomHeatKwh,nominal.DeliveredRoomHeatKwh,"StageG forwards to single physical kernel");
Console.WriteLine($"EN15316-1 Annex C.4 physical-only {count}/{count} PASS");
