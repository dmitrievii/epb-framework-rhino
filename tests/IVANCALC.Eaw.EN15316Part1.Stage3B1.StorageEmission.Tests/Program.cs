using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Core.Provenance;

int n=0;
void Check(bool condition,string label){n++;if(!condition)throw new Exception($"Stage 3B.1 TEST FAILED #{n}: {label}");}
void Near(double a,double b,string label,double rel=1e-8)=>Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=rel*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))),label);
void Reject(Action a,string code){bool hit=false;try{a();}catch(InvalidOperationException ex){hit=ex.Message.Contains(code,StringComparison.Ordinal);}Check(hit,"fail closed "+code);}
EawFrozenEn15316C4Emission Equip(string scope="POWER_PER_ZONE_IDENTICAL",double kw=10,string hydraulics="DIRECT")=>
    new(kw,50,20,1.3,1.163,90,0.8,hydraulics,scope,"ON_OFF","PASSPORT");
EawResolvedHourlyHeatingCircuit Circuit(double? ua=0,double flow=60)=>new(20,-12,16,flow,flow-10,1.3,ua,ua.HasValue?5:null,"STATIC_ZONE_MANAGER");
EawUniversalGenerationPlant Plant(double kw)=>new(new[]{new EawUniversalGenerator("boiler",H5056GeneratorKind.Boiler,
    H5056EnergyCarrier.NaturalGas,kw,kw,kw,null,null,0.9,null,null,null,null,true,false,"TEST")},
    new EawUniversalGenerationControl("Single","boiler",null,null,null),"TEST");
EawResolvedHourlyStorage Store(double initial=65,double tankMaxDischarge=25,double chargeTarget=70,double ua=0)=>new(
    new PhysicalStorageRuntime.Definition(1000,1,0.001163,ua,15,20,85,20,tankMaxDischarge,"TANK"),
    initial,chargeTarget,80,EawResolvedHourlyStorage.IdealDirectSeries,"ZONE_MANAGER");
var load=new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("A",1)};
var network=EawFrozenC4HydraulicNetwork.FromAuthoring("A|10|0",EawFrozenC4HydraulicNetwork.OutletMixer,"ZONE_MANAGER")
    with { DistributionPlacement=EawFrozenC4HydraulicNetwork.ReturnOnly };
var eq=Equip() with {Network=network};
var c=Circuit();
var plan=En15316C4HourlyCouplingRuntime.Prepare(eq,c,load,-12,1);
var initial=new PhysicalStorageRuntime.State(65);
var step=En15316C4StorageCouplingRuntime.Step(Plant(20),Store(),initial,null,eq,plan,1,-12,5);
Check(step.Emission.Verified,"storage with enough ON power and quality verified");
Reject(()=>En15316C4StorageCouplingRuntime.Step(Plant(20),Store(),initial,null,
    Equip() with {WaterVolumetricHeatCapacityKwhPerM3K=1.16,Network=network},plan,1,-12,5),"3B1-029");
Check(step.Emission.Status=="C4_STORAGE_VERIFIED","storage status correct");
Check(step.Emission.ThermalSource=="HOMOGENEOUS_STORAGE","no generator-only attribution");
Near(step.Emission.VerifiedDeliveredRoomHeatKwh!.Value,plan.PotentialDeliveredRoomHeatKwh,"room delivery");
Near(step.Emission.VerifiedUnmetRoomHeatKwh!.Value,plan.PotentialUnmetRoomHeatKwh,"emitter unmet");
Near(step.StorageEnergyResidualKwh,0,"source tank conservation");
Near(step.Emission.FirstLawResidualKwh!.Value,0,"source tank pipe room first law");
Check(step.TankOutletLowerBoundC>=plan.SourceFlowTemperatureC,"outlet temperature quality supported");
Check(step.Emission.StorageHotMixingFractions is {Count:1} && step.Emission.StorageHotMixingFractions[0]>0 && step.Emission.StorageHotMixingFractions[0]<=1,"mixing valve hot fraction physical");
Near(step.StoragePreDischargeTemperatureC-step.StoragePostDischargeTemperatureC,
    step.Storage.Tank.DeliveredUsefulKilowattHours/Store().Physical.CapacityKwhPerKelvin,"temperature drop from delivered energy");
Check(step.Emission.StorageEnergyChangeKwh.HasValue,"stored energy delta surfaced");
Check(step.Storage.Generator.ByGenerator.Count==1,"one committed charge dispatch");
var storeNoPeak=Store(tankMaxDischarge:0.1);
var pBlock=En15316C4StorageCouplingRuntime.Step(Plant(20),storeNoPeak,initial,null,eq,plan,1,-12,5);
Check(!pBlock.Emission.Verified && pBlock.Emission.Status=="C4_UNRESOLVED_STORAGE_ON_POWER","hourly kWh cannot replace ON discharge power");
Check(pBlock.Emission.VerifiedDeliveredRoomHeatKwh is null,"no fictitious room delivery at insufficient ON power");
Near(pBlock.Storage.Tank.DeliveredUsefulKilowattHours,0,"failed peak check causes no unvalidated circuit withdrawal");
Near(pBlock.StorageEnergyResidualKwh,0,"storage ledger still conservative on failed peak");
var poor=En15316C4StorageCouplingRuntime.Step(Plant(.01),Store(initial:55,chargeTarget:60),new(55),null,eq,plan,1,-12,5);
Check(!poor.Emission.Verified,"insufficient temperature or service is not called physically delivered");
Check(poor.Emission.VerifiedDeliveredRoomHeatKwh is null,"unknown means null not zero");
Check(poor.Emission.Status.StartsWith("C4_UNRESOLVED_STORAGE",StringComparison.Ordinal),"storage uncertainty explicit");
Near(poor.StorageEnergyResidualKwh,0,"poor tank still balanced");
Reject(()=>En15316C4StorageCouplingRuntime.Step(Plant(20),Store(),initial,null,Equip(),plan,1,-12,5),"3B1-021");
Reject(()=>En15316C4StorageCouplingRuntime.Step(Plant(20),Store(),initial,null,
    Equip(hydraulics:"MIXING_VALVE") with {Network=network},plan,1,-12,5),"3B1-022");
Reject(()=>En15316C4StorageCouplingRuntime.Step(Plant(20),Store(),initial,null,eq,plan,1,-12,double.NaN),"3B1-028");
// Exact zone-power allocation; without it SYSTEM_GROUP_TOTAL stays blocked.
var multi=new EawFrozenC4HydraulicNetwork(Array.AsReadOnly(new[]{
    new EawC4DeclaredBranch("A",7,20),new EawC4DeclaredBranch("B",3,15)}),
    EawFrozenC4HydraulicNetwork.OutletMixer,"ZONE_MANAGER")
    {DistributionPlacement=EawFrozenC4HydraulicNetwork.ReturnOnly};
var two=Equip("SYSTEM_GROUP_TOTAL") with {Network=multi};
var loads=new[]{new En15316C4HourlyCouplingRuntime.ZoneDemand("A",0.6),
    new En15316C4HourlyCouplingRuntime.ZoneDemand("B",0.3)};
var mp=En15316C4HourlyCouplingRuntime.Prepare(two,c,loads,-12,1);
Check(mp.ZoneEmissions.Count==2,"two independent branches");
Near(mp.ZoneEmissions[0].Emission.DeliveredRoomHeatKwh+mp.ZoneEmissions[0].Emission.UnmetRoomHeatKwh+
    mp.ZoneEmissions[1].Emission.DeliveredRoomHeatKwh+mp.ZoneEmissions[1].Emission.UnmetRoomHeatKwh,.9,"zone loads preserved");
Check(mp.NonRecoverableDistributionLossKwh>0,"return-only explicit pipe losses active");
Check(mp.DistributionLossOnPowerKw>0,"pipe peak accounted");
Near(mp.GeneratorThermalRequestKwh,mp.PotentialDeliveredRoomHeatKwh+mp.NonRecoverableDistributionLossKwh,"branch conservation");
Check(mp.MaximumSimultaneousSourceOnPowerKw>=mp.DistributionLossOnPowerKw,"pipe peak in source demand");
var mstep=En15316C4StorageCouplingRuntime.Step(Plant(20),Store(initial:67),new(67),null,two,mp,1,-12,5);
Check(mstep.Emission.Verified,"multi-zone tank/return pipe/c4 closed");
Near(mstep.Emission.FirstLawResidualKwh!.Value,0,"multi zone source to rooms residual");
Check(mstep.Emission.StorageHotMixingFractions is {Count:2},"each hot mixing fraction computed individually");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(two,c,
    new[]{loads[0]},-12,1),"3B1-012");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(two with {NominalEmitterPowerKw=11},c,loads,-12,1),"3B1-013");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(two with {Network=multi with {DistributionPlacement="UNDECLARED"}},c,loads,-12,1),"3B1-016");
Reject(()=>En15316C4HourlyCouplingRuntime.Prepare(two,Circuit(1),loads,-12,1),"3B1-010");
Reject(()=>EawFrozenC4HydraulicNetwork.FromAuthoring("A|7|2;A|3|3",null,"ZONE_MANAGER"),"3B1-003");
Reject(()=>EawFrozenC4HydraulicNetwork.FromAuthoring("A|NaN|2",null,"ZONE_MANAGER"),"3B1-003");
Reject(()=>EawFrozenC4HydraulicNetwork.FromAuthoring("A|7",null,"ZONE_MANAGER"),"3B1-004");
// Test freeze vs later user edits: immutable/read-only snapshots, no hidden defaults.
var authored=new EawEn15316C4EmissionAuthoring("ON_OFF",10,50,20,1.3,1.163,90,.8,"DIRECT",
    "SYSTEM_GROUP_TOTAL","ZONE_MANAGER")
{
    BranchDefinition="A|7|20;B|3|15",
    StorageOutletControl=EawFrozenC4HydraulicNetwork.OutletMixer,
    DistributionPlacement=EawFrozenC4HydraulicNetwork.ReturnOnly
};
var frozen=authored.Freeze(20)!;
Check(frozen.Network is {Branches.Count:2},"Zone Manager frozen branches survive");
Check(frozen.Network!.Branches is not List<EawC4DeclaredBranch>,"frozen branch list cannot be cast to mutable list");
Check(frozen.Network.StorageOutletControl==EawFrozenC4HydraulicNetwork.OutletMixer,"frozen mixer location");
Check(frozen.Network.DistributionPlacement==EawFrozenC4HydraulicNetwork.ReturnOnly,"frozen pipe placement");
var altered=authored with {BranchDefinition="A|8|20;B|2|15"};
Near(frozen.Network.Branches[0].RatedEmitterPowerKw,7,"freeze does not mutate on authoring edit");
Near(altered.Freeze(20)!.Network!.Branches[0].RatedEmitterPowerKw,8,"changed editor yields distinct snapshot");
// Calculate-facing annual project path; warmup excluded.
static EpbThermalBalanceHourlyResult Hr(params double[] loads)=>new(loads,
    Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(20d,loads.Length).ToArray(),
    Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(0d,loads.Length).ToArray(),1,loads.Length-1);
static EpbThermalBalanceZoneResult Zone(string id,EpbThermalBalanceHourlyResult hr)=>new(id,
    Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m==1?2:0,0,null,null,null,null,null,null,null,null,null,null)).ToArray(),2,0,Hourly:hr);
var thermal=new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"3h","ISO52016",
    new[]{Zone("A",Hr(90000,600,650)),Zone("B",Hr(90000,300,350))},4,0,
    Array.Empty<string>(),Array.Empty<EpbSourceReference>());
thermal.Validate();
var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,0),
    new HourlyGenerationProductionRuntime.WeatherStep(1,-12),
    new HourlyGenerationProductionRuntime.WeatherStep(1,-12)};
var project=HourlyGenerationProductionRuntime.ProjectSystem("STORAGE-C4",Plant(20),
    new[]{"A","B"},thermal,weather,60,c,Store(initial:67),two);
Check(project.HasStorage,"project-level storage included");
Check(project.C4EmissionHours is {Count:2},"project-level C4 included");
Check(project.C4EmissionHours!.All(x=>x.Verified),"all calculated hours verified");
Check(project.StorageHours is {Count:2},"no duplicate tank dispatch");
Near(project.StorageHours!.Sum(x=>x.Generator.ByGenerator.Sum(y=>y.HeatingHeatKilowattHours)),
    project.DeliveredHeatingKilowattHours,"generation counted once");
Near(project.VerifiedC4RoomHeatKilowattHours!.Value,
    project.C4EmissionHours!.Sum(x=>x.VerifiedDeliveredRoomHeatKwh!.Value),"C4 user-facing projection sums room delivery");
var item=new EawHeatEmissionData(new[]{new ZoneId("A"),new ZoneId("B")},"Radiator","Control",60,50,
    Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),true,"TEST"){FrozenEn15316C4Emission=two};
var hd=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,20,false,"BOILER",null,null,null,null,null,null,null,null,
    new H5056SystemOverrides(),true,"TEST");
var buildingData=new EawHeatingSystemData(new[]{new ZoneId("A"),new ZoneId("B")},item,null,null,hd,null,
    Array.Empty<H5056HeatingDhwDefinition>(),default,true,"TEST")
    {ResolvedGenerationPlant=Plant(20),ResolvedHourlyHeatingCircuit=c,ResolvedHourlyStorage=Store(initial:67)};
var building=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=buildingData}}};
var integration=HourlyGenerationProductionRuntime.Execute(building,thermal,weather);
Check(integration.PhysicalC4HourCount==2,"Calculate route storage + C4 triggered");
Check(integration.UnresolvedPhysicalC4HourCount==0,"Calculate verified not silent fallback");
Check(integration.Plants[0].StorageHours is {Count:2},"Calculate reuses same one tank series");
// Tank-in-tank/combined DHW is a separate dynamic priority controller and must NEVER
// route a frozen C4 request into the older combined storage engine automatically.
var combinedStore=Store() with {
    Topology=EawResolvedHourlyStorage.TankInTankDirect,
    TankInTank=new TankInTankRuntime.InnerTank(150,1,0.001163,10,55,"DHW_INNER")
};
var blockedCombined=HourlyGenerationProductionRuntime.Execute(building with {
    Heating=new[]{new EawHeatingSystem{Data=buildingData with {ResolvedHourlyStorage=combinedStore}}}
},thermal,weather);
Check(blockedCombined.PhysicalC4HourCount==0,"C4 tank-in-tank cannot slip into combined DHW dispatch");
Check(blockedCombined.Diagnostics.Any(x=>x.Contains("3B1-020",StringComparison.Ordinal)),"tank-in-tank precise blocker diagnostic");
// Part1 reads the same storage/gen hours, not a second dispatch.
var part1=En15316Part1Runtime.FromExistingHourly(integration);
Check(part1.Hours.Count==2,"Part1 aligned tank and emitter time grid");
Check(part1.UnresolvedDeliveryHours==0,"storage verified recognized by Part1 quality gate");
Near(part1.MaxAbsoluteResidualKwh,0,"Part1 storage first law");
Near(part1.TotalGeneratorThermalOutputKwh,integration.GeneratorHeatingKilowattHours,"Part1 no double generation");
// Existing uncoupled Storage and legacy C4 pathways unchanged.
var legacyC4=HourlyGenerationProductionRuntime.ProjectSystem("LEGACY-C4",Plant(20),
    new[]{"A"},new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"3h","ISO52016",
        new[]{Zone("A",Hr(90000,600,650))},2,0,Array.Empty<string>(),Array.Empty<EpbSourceReference>()),
    weather,60,c,null,Equip());
Check(legacyC4.C4EmissionHours is {Count:2} && legacyC4.StorageHours is null,"Stage 3B storage-free works");
var legacyStore=HourlyGenerationProductionRuntime.ProjectSystem("LEGACY-STORAGE",Plant(20),
    new[]{"A"},new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"3h","ISO52016",
        new[]{Zone("A",Hr(90000,600,650))},2,0,Array.Empty<string>(),Array.Empty<EpbSourceReference>()),
    weather,60,c,Store(),null);
Check(legacyStore.HasStorage && legacyStore.C4EmissionHours is null,"legacy storage remains independent");
Console.WriteLine($"EN15316-1 Stage3B.1 Storage-Distribution-Emission PASS: {n}/{n}");
Console.WriteLine($"SINGLE: generator={step.Storage.GeneratorHeatKilowattHours:F6} kWh; room={step.Emission.VerifiedDeliveredRoomHeatKwh:F6} kWh; storage ΔE={step.Storage.Tank.DeltaStoredEnergyKilowattHours:F6} kWh; ambient={step.Storage.Tank.AmbientExchangeKilowattHours:F6} kWh; outlet floor={step.TankOutletLowerBoundC:F6} °C");
Console.WriteLine($"TWO_BRANCHES: generator={mstep.Storage.GeneratorHeatKilowattHours:F6} kWh; room={mstep.Emission.VerifiedDeliveredRoomHeatKwh:F6} kWh; distribution={mp.NonRecoverableDistributionLossKwh:F6} kWh; storage ΔE={mstep.Storage.Tank.DeltaStoredEnergyKilowattHours:F6} kWh; ambient={mstep.Storage.Tank.AmbientExchangeKilowattHours:F6} kWh; outlet floor={mstep.TankOutletLowerBoundC:F6} °C");
