using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Core.Provenance;

int count=0;
void Check(bool x,string name){count++; if(!x)throw new Exception($"EN15316-STAGE3B {count} FAILED: {name}");}
void Near(double a,double b,string name)=>Check(double.IsFinite(a)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Abs(b)),name);
void Reject(Action run,string code)
{
    bool rejected=false;
    try{run();}catch(InvalidOperationException e){rejected=e.Message.Contains(code,StringComparison.Ordinal);}
    Check(rejected,"fail-closed "+code);
}
EawFrozenEn15316C4Emission Equipment(string scope="POWER_PER_ZONE_IDENTICAL",string hydraulic="DIRECT")=>
    new(10,50,20,1.3,1.16,90,.8,hydraulic,scope,"ON_OFF","ZONE_MANAGER:STAGE3B_TEST");
EawResolvedHourlyHeatingCircuit Circuit(double? ua=0,double flow=60)=>
    new(20,-12,16,flow,flow-10,1.3,ua,ua.HasValue?0:null,"FROZEN_ZONE_MANAGER_CIRCUIT");
EawUniversalGenerationPlant Plant(double kw)=>new(
    new[]{new EawUniversalGenerator("g",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
        kw,kw,kw,null,null,.9,null,null,null,null,true,false,"TEST_MANUFACTURER_LIMIT")},
    new EawUniversalGenerationControl("Single","g",null,null,null),"FROZEN_GENERATOR");
var c=Circuit(0);var e=Equipment();
var p=En15316C4HourlyCouplingRuntime.Prepare(e,c,new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1)},-12,1);
Check(p.ZoneEmissions.Count==1,"C4 source plan only one emitter");
Check(p.GeneratorThermalRequestKwh>0,"positive heat dispatched");
Check(p.PotentialDeliveredRoomHeatKwh>0,"nonzero physical emission");
Near(p.GeneratorThermalRequestKwh,p.PotentialDeliveredRoomHeatKwh,"zero UA source equals emission");
Near(p.RequestedRoomHeatKwh,p.PotentialDeliveredRoomHeatKwh+p.PotentialUnmetRoomHeatKwh,"room demand closure");
Near(p.ZoneEmissions[0].Emission.FirstLawResidualKwh,0,"original Stage2 source water conservation");
Check(p.MaximumSimultaneousSourceOnPowerKw>=p.GeneratorThermalRequestKwh,"ON power exceeds mean energy rate when cycling");
var verified=En15316C4HourlyCouplingRuntime.Finish(p,p.GeneratorThermalRequestKwh,true);
Check(verified.Verified,"source passed instantaneous probe and full energy dispatch");
Near(verified.VerifiedDeliveredRoomHeatKwh!.Value,p.PotentialDeliveredRoomHeatKwh,"verified source-to-room delivery");
Near(verified.FirstLawResidualKwh!.Value,0,"generator to room + distribution closure");
var impossible=En15316C4HourlyCouplingRuntime.Finish(p,0,false);
Check(!impossible.Verified&&impossible.VerifiedDeliveredRoomHeatKwh is null,"instantaneous failure has NO fake delivered heat");
Check(impossible.Status=="C4_UNRESOLVED_INSTANTANEOUS_SOURCE","capacity failure explicit");
var shortfall=En15316C4HourlyCouplingRuntime.Finish(p,.5*p.GeneratorThermalRequestKwh,true);
Check(!shortfall.Verified&&shortfall.VerifiedUnmetRoomHeatKwh is null,"source shortfall cannot infer emitter actual flow temperature");
var lossy=En15316C4HourlyCouplingRuntime.Prepare(e,Circuit(30),new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1)},-12,1);
Check(lossy.NonRecoverableDistributionLossKwh>0,"physical ON duration external pipe loss positive");
Near(lossy.GeneratorThermalRequestKwh,lossy.PotentialDeliveredRoomHeatKwh+lossy.NonRecoverableDistributionLossKwh,"distribution ownership once");
Near(lossy.NonRecoverableDistributionLossKwh,lossy.DistributionLossOnPowerKw*lossy.ZoneEmissions[0].Emission.ActualOnHours,"no full-hour standby UA extrapolation");
Near(En15316C4HourlyCouplingRuntime.Finish(lossy,lossy.GeneratorThermalRequestKwh,true).FirstLawResidualKwh!.Value,0,"lossy system first law");
var off=En15316C4HourlyCouplingRuntime.Prepare(e,Circuit(30),new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",0)},-12,1);
Near(off.GeneratorThermalRequestKwh,0,"no artificial source heat with no demand");
Near(off.NonRecoverableDistributionLossKwh,0,"no standby loss guessed when OFF");
Check(En15316C4HourlyCouplingRuntime.Finish(off,0,true).Status=="C4_OFF_NO_DEMAND","explicit C4 OFF hour");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(e,Circuit(null),new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1)},-12,1),"3B-003");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(Equipment("SYSTEM_GROUP_TOTAL"),c,
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1),new En15316C4HourlyCouplingRuntime.ZoneDemand("Z2",1)},-12,1),"3B-002");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(e,Circuit(30),
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1),new En15316C4HourlyCouplingRuntime.ZoneDemand("Z2",1)},-12,1),"3B-004");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(Equipment(hydraulic:"MIXING_VALVE"),Circuit(30),
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1)},-12,1),"3B-004");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(e,Circuit(0,100),
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1)},-12,1),"3B-005");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(e,c,
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1),new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",2)},-12,1),"3B-001");
var many=En15316C4HourlyCouplingRuntime.Prepare(e,c,
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1),new En15316C4HourlyCouplingRuntime.ZoneDemand("Z2",.5)},-12,1);
Check(many.ZoneEmissions.Count==2,"identical per-zone hardware obeys explicit capacity scope");
Near(many.RequestedRoomHeatKwh,1.5,"zone load summed exactly once");
Near(many.GeneratorThermalRequestKwh,many.PotentialDeliveredRoomHeatKwh,"multi-zone zero-loss energy boundary");
Check(many.MaximumSimultaneousSourceOnPowerKw >= many.ZoneEmissions.Max(x=>x.Emission.EmissionOnPowerKw),"simultaneous source capacity conservatively tested");

static EpbThermalBalanceHourlyResult Hr(params double[] loads)=>new(
    loads,Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(20d,loads.Length).ToArray(),
    Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(0d,loads.Length).ToArray(),1,loads.Length-1);
static EpbThermalBalanceZoneResult Zone(string id,EpbThermalBalanceHourlyResult hr)=>new(
    id,Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m==1?2:0,0,null,null,null,null,null,null,null,null,null,null)).ToArray(),2,0,Hourly:hr);
var thermal=new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"3h","ISO52016",
    new[]{Zone("Z",Hr(90000,1000,1000))},2,0,Array.Empty<string>(),Array.Empty<EpbSourceReference>());
thermal.Validate();
var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,0),
    new HourlyGenerationProductionRuntime.WeatherStep(1,-12),new HourlyGenerationProductionRuntime.WeatherStep(1,-12)};
var run=HourlyGenerationProductionRuntime.ProjectSystem("Sys",Plant(30),new[]{"Z"},thermal,weather,60,c,null,e);
Check(run.C4EmissionHours is {Count:2},"real hourly Production dispatch includes C4");
Check(run.C4EmissionHours!.All(x=>x.Verified),"source capacity sufficient => both hours verified");
Near(run.VerifiedC4RoomHeatKilowattHours!.Value,run.C4EmissionHours!.Sum(x=>x.VerifiedDeliveredRoomHeatKwh!.Value),"plant room heat projection");
Near(run.DeliveredHeatingKilowattHours,run.VerifiedC4RoomHeatKilowattHours!.Value,"zero-UA source heat equals room heat");
Check(run.Hours.Count==2,"warmup hour excluded");
Check(run.Hours.All(x=>x.ByGenerator.Sum(y=>y.DhwHeatKilowattHours)==0),"DHW never synthesized in heating C4");
Near(run.GeneratorHeatingRequestKilowattHours,run.Hours.Sum(x=>x.HeatingDemandKilowattHours),"generator request from C4, not ideal zone wish");
var unserved=HourlyGenerationProductionRuntime.ProjectSystem("Sys",Plant(.02),new[]{"Z"},thermal,weather,60,c,null,e);
Check(unserved.C4EmissionHours!.All(x=>!x.Verified),"insufficient ON plant blocks physically unverified output");
Near(unserved.DeliveredHeatingKilowattHours,0,"blocked model does not claim generated energy");
Check(unserved.C4EmissionHours!.All(x=>x.VerifiedDeliveredRoomHeatKwh is null),"source deficit not silently interpreted as zero comfort deficit");
var mix=Equipment(hydraulic:"MIXING_VALVE");
var mixedPlan=En15316C4HourlyCouplingRuntime.Prepare(mix,c,
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",1)},-12,1);
Check(mixedPlan.ZoneEmissions[0].Emission.RecirculatedOnFlowM3PerHour>0,"mixing source recirculation physically resolved");
Near(mixedPlan.ZoneEmissions[0].Emission.WaterExtractedKwh,mixedPlan.PotentialDeliveredRoomHeatKwh,
    "mixer source enthalpy equals room heat");
Check(mixedPlan.ZoneEmissions[0].Emission.DutyFraction <=1,"mixing ON window bounded");
// A source may have enough AVERAGE energy for the hour but too little ON power.
var scarceOnSource=Plant((mixedPlan.MaximumSimultaneousSourceOnPowerKw+
    mixedPlan.GeneratorThermalRequestKwh)/2);
Check(mixedPlan.MaximumSimultaneousSourceOnPowerKw>mixedPlan.GeneratorThermalRequestKwh,
    "short ON-period has larger instantaneous requirement than hourly energy average");
var againstPeak=HourlyGenerationProductionRuntime.ProjectSystem("PEAK_LIMIT",scarceOnSource,
    new[]{"Z"},thermal,weather,60,c,null,mix);
Check(againstPeak.UnresolvedC4Hours>0,"source peak limit blocks false room delivery even if average energy could fit");
var overloaded=En15316C4HourlyCouplingRuntime.Prepare(e,c,
    new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("Z",50)},-12,1);
Check(overloaded.PotentialUnmetRoomHeatKwh>0,"emitter output upper bound leads to explicit unmet room demand");
Check(overloaded.PotentialDeliveredRoomHeatKwh<overloaded.RequestedRoomHeatKwh,"no fictitious radiator oversizing");
var overloadedResult=En15316C4HourlyCouplingRuntime.Finish(overloaded,overloaded.GeneratorThermalRequestKwh,true);
Check(overloadedResult.Status=="C4_VERIFIED_WITH_EMITTER_UNMET","emitter saturation distinguished from generator shortage");
Near(overloadedResult.VerifiedUnmetRoomHeatKwh!.Value,
    overloaded.RequestedRoomHeatKwh-overloadedResult.VerifiedDeliveredRoomHeatKwh!.Value,
    "unmet saturation energy accounted at zone boundary");
var annual=new HourlyGenerationProductionRuntime.Projection("C4",new[]{run},Array.Empty<string>(),"TEST");
var part1=En15316Part1Runtime.FromExistingHourly(annual);
Check(part1.Hours.Count==2,"part1 consumes same generator source result, not second execution");
Check(part1.Hours.All(x=>x.DeliveryQualityStatus.StartsWith("C4_VERIFIED",StringComparison.Ordinal)),"Part1 quality includes verified C4");
Near(part1.TotalGeneratorThermalOutputKwh,run.DeliveredHeatingKilowattHours,"generator provenance from single dispatch");
Near(part1.MaxAbsoluteResidualKwh,0,"part1 first law remains closed");
var entry=new EawHeatEmissionData(new[]{new ZoneId("Z")},"Radiator","Control",60,50,
    Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),true,"TEST"){FrozenEn15316C4Emission=e};
var h=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,30,false,"BOILER",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"TEST");
var data=new EawHeatingSystemData(new[]{new ZoneId("Z")},entry,null,null,h,null,
    Array.Empty<H5056HeatingDhwDefinition>(),default,true,"TEST")
    {ResolvedGenerationPlant=Plant(30),ResolvedHourlyHeatingCircuit=c};
var system=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=data}}};
var integrated=HourlyGenerationProductionRuntime.Execute(system,thermal,weather);
Check(integrated.PhysicalC4HourCount==2,"Stage-C calculate-facing route discovers frozen c4");
Check(integrated.UnresolvedPhysicalC4HourCount==0,"calculate-facing verified hours");
Near(integrated.VerifiedC4RoomHeatKilowattHours,run.VerifiedC4RoomHeatKilowattHours!.Value,"calculate-facing result parity");
var legacyData=data with {Emission=entry with {FrozenEn15316C4Emission=null}};
var legacy=HourlyGenerationProductionRuntime.Execute(system with {
    Heating=new[]{new EawHeatingSystem {Data=legacyData}}},thermal,weather);
Check(legacy.PhysicalC4HourCount==0,"C4 OFF leaves original generator/circuit pathway active");
Check(legacy.Plants.Count==1,"legacy independent heating not suppressed");
var blockedData=data with {ResolvedHourlyHeatingCircuit=null};
var blocked=HourlyGenerationProductionRuntime.Execute(system with {
    Heating=new[]{new EawHeatingSystem {Data=blockedData}}},thermal,weather);
Check(blocked.PhysicalC4HourCount==0&&blocked.Status=="NotExecutable","no implicit circuit for frozen C4");
Check(blocked.Diagnostics.Any(x=>x.Contains("3B-012",StringComparison.Ordinal)),"missing circuit reported as exact blocker");
Console.WriteLine($"EN15316-1 Stage3B Hourly Physical Coupling PASS: {count}/{count}");
