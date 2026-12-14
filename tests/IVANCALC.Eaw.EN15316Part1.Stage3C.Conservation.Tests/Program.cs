using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Core.Provenance;
using Audit=IVANCALC.Eaw.Grasshopper.Runtime.En15316C4ConservationAuditRuntime;
using Physical=IVANCALC.Eaw.Grasshopper.Runtime.HourlyGenerationProductionRuntime;

int n=0;
void Check(bool condition,string name){n++; if(!condition)throw new Exception($"STAGE3C FAILED {n}: {name}");}
void Near(double a,double b,string name)=>Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))),name);
void Reject(Action action,string code){bool found=false;try{action();}catch(InvalidOperationException e){found=e.Message.Contains("3C-"+code,StringComparison.Ordinal);}Check(found,"independent tamper fail-closed "+code);}
EawFrozenEn15316C4Emission Eq()=>new(10,50,20,1.3,1.163,90,.8,"DIRECT","POWER_PER_ZONE_IDENTICAL","ON_OFF","PASSPORT");
EawResolvedHourlyHeatingCircuit Circuit()=>new(20,-12,16,60,50,1.3,0,5,"ZONE_MANAGER");
EawUniversalGenerationPlant Plant(double power=20)=>new(new[]{new EawUniversalGenerator("boiler",H5056GeneratorKind.Boiler,
    H5056EnergyCarrier.NaturalGas,power,power,power,null,null,0.9,null,null,null,null,true,false,"TEST")},
    new EawUniversalGenerationControl("Single","boiler",null,null,null),"TEST");
EawResolvedHourlyStorage Store(double temp=67,double maxDischarge=25,double ua=0)=>new(
    new PhysicalStorageRuntime.Definition(1000,1,0.001163,ua,15,20,85,20,maxDischarge,"TANK"),
    temp,70,80,EawResolvedHourlyStorage.IdealDirectSeries,"ZONE_MANAGER");
EawFrozenEn15316C4Emission StorageEq()=>Eq() with {Network=new EawFrozenC4HydraulicNetwork(
    Array.AsReadOnly(new[]{new EawC4DeclaredBranch("A",10,15)}),
    EawFrozenC4HydraulicNetwork.OutletMixer,"ZONE_MANAGER")
    {DistributionPlacement=EawFrozenC4HydraulicNetwork.ReturnOnly}};
static EpbThermalBalanceHourlyResult Hr(params double[] loads)=>new(loads,
    Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(20d,loads.Length).ToArray(),
    Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(0d,loads.Length).ToArray(),1,loads.Length-1);
static EpbThermalBalanceZoneResult Zone(string id,EpbThermalBalanceHourlyResult hr)=>new(id,
    Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m==1?2:0,0,null,null,null,null,null,null,null,null,null,null)).ToArray(),2,0,Hourly:hr);
var weather=new[]{new Physical.WeatherStep(1,0),new Physical.WeatherStep(1,-12),
    new Physical.WeatherStep(1,10),new Physical.WeatherStep(1,-12)};
var thermal=new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"4h","ISO52016",
    new[]{Zone("A",Hr(90000,850,0,1200))},2.05,0,
    Array.Empty<string>(),Array.Empty<EpbSourceReference>());
var direct=Physical.ProjectSystem("DIRECT",Plant(),new[]{"A"},thermal,weather,60,Circuit(),null,Eq());
var storage=Physical.ProjectSystem("STORAGE",Plant(),new[]{"A"},thermal,weather,60,Circuit(),Store(),StorageEq());
var d=Audit.Audit(direct);
var s=Audit.Audit(storage);
Check(d.Hours.Count==3,"direct test warmup excluded");
Check(direct.C4ConservationAudit is not null,"Stage3C sealed into DIRECT Calculate plant");
Check(storage.C4ConservationAudit is not null,"Stage3C sealed into STORAGE Calculate plant");
Check(s.Hours.Count==3,"storage test warmup excluded");
Check(d.VerifiedHours==3,"direct valid room flow");
Check(s.VerifiedHours==3,"storage valid room flow");
Near(d.GeneratorHeatKwh,direct.DeliveredHeatingKilowattHours,"direct source summary");
Near(s.GeneratorHeatKwh,storage.DeliveredHeatingKilowattHours,"storage source summary");
Near(s.KnownVerifiedRoomKwh,storage.VerifiedC4RoomHeatKilowattHours!.Value,"room summary");
Check(d.VerifiedRoomKwh.HasValue&&s.VerifiedRoomKwh.HasValue,"verified annual attribution");
Check(s.UnknownThermalOutputKwh==0,"verified case no unknown heat");
Check(s.Hours.All(h=>h.StorageResidualKwh.HasValue),"storage residual per hour");
Check(d.Hours.All(h=>h.StorageResidualKwh is null),"direct no phantom tank");
Check(d.Hours[1].RequestedRoomKwh==0,"off hour present and audited");
Near(s.GeneratorHeatKwh,s.Hours.Sum(x=>x.ActualCircuitDischargeKwh!.Value+x.AmbientExchangeKwh!.Value+
    x.DeltaStoredEnergyKwh!.Value),"independent annual first law");
Check(s.Hours.All(x=>x.GeneratorDemandKwh>=0&&x.CarrierInputKwh>=0),"physical source measurements");
var result=new Physical.Projection("STAGE3C_TEST",Array.AsReadOnly(new[]{direct,storage}),Array.Empty<string>(),"TEST");
var both=Audit.Audit(result);
Check(both.Plants.Count==2,"projection audit covers all C4 plants");
Check(result.PhysicalC4ConservationAudit is {Plants.Count:2},"Calculate projection exposes read-only Stage3C QA");
Near(both.GeneratorHeatKwh,d.GeneratorHeatKwh+s.GeneratorHeatKwh,"cross-plant source aggregation");
Near(both.CarrierInputKwh,d.CarrierInputKwh+s.CarrierInputKwh,"cross-plant carrier aggregation");
Check(both.UnresolvedHours==0,"fully verified synthetic hours");
Check(both.FullyVerifiedRoomKwh.HasValue,"full building room heat only when every hour checked");
// Negative/failure cases: one intentionally malformed field each, no energy re-dispatch.
var row=d.Hours[0];
var sr=s.Hours[0];
var d0=direct.C4EmissionHours!.ToArray();
var s0=storage.C4EmissionHours!.ToArray();
var dHours=direct.Hours.ToArray();
var sHours=storage.Hours.ToArray();
Physical.PlantRun DirectC4(En15316C4HourlyCouplingRuntime.Hour altered)
{var arr=d0.ToArray();arr[0]=altered;return direct with {C4EmissionHours=arr};}
Physical.PlantRun StorageC4(En15316C4HourlyCouplingRuntime.Hour altered)
{var arr=s0.ToArray();arr[0]=altered;return storage with {C4EmissionHours=arr};}
Reject(()=>Audit.Audit(direct with {C4EmissionHours=d0.Take(2).ToArray()}),"002");
Reject(()=>Audit.Audit(direct with {ZoneIds=new[]{"A","A"}}),"003");
Reject(()=>Audit.Audit(DirectC4(d0[0] with {ActualGeneratorThermalOutputKwh=d0[0].ActualGeneratorThermalOutputKwh+1})),"006");
Reject(()=>Audit.Audit(DirectC4(d0[0] with {RequestedRoomHeatKwh=d0[0].RequestedRoomHeatKwh+.1})),"007");
Reject(()=>Audit.Audit(DirectC4(d0[0] with {PotentialDeliveredRoomHeatKwh=d0[0].PotentialDeliveredRoomHeatKwh+.1})),"008");
Reject(()=>Audit.Audit(DirectC4(d0[0] with {GeneratorThermalRequestKwh=d0[0].GeneratorThermalRequestKwh+.25})),"010");
Reject(()=>Audit.Audit(DirectC4(d0[0] with {ThermalSource="HOMOGENEOUS_STORAGE"})),"011");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StorageEnergyChangeKwh=s0[0].StorageEnergyChangeKwh!.Value+.5})),"019");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StorageAmbientExchangeKwh=s0[0].StorageAmbientExchangeKwh!.Value+.5})),"020");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StoragePhysicalBalanceResidualKwh=1})),"022");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StorageOutletTemperatureFloorC=123})),"026");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StorageHotMixingFractions=null})),"045");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StorageHotMixingFractions=new[]{2.0}})),"047");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {StorageHotMixingFractions=new[]{double.NaN}})),"046");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {VerifiedDeliveredRoomHeatKwh=null})),"028");
Reject(()=>Audit.Audit(StorageC4(s0[0] with {VerifiedDeliveredRoomHeatKwh=123})),"029");
Reject(()=>Audit.Audit(DirectC4(d0[0] with {FirstLawResidualKwh=.2})),"033");
Reject(()=>Audit.Audit(direct with {DeliveredHeatingKilowattHours=direct.DeliveredHeatingKilowattHours+1}),"037");
Reject(()=>Audit.Audit(storage with {GeneratorCarrierInputKilowattHours=storage.GeneratorCarrierInputKilowattHours+1}),"038");
Reject(()=>Audit.Audit(direct with {IdealHeatingNeedKilowattHours=direct.IdealHeatingNeedKilowattHours+1}),"039");
Reject(()=>Audit.Audit(storage with {UnmetHeatingKilowattHours=storage.UnmetHeatingKilowattHours+1}),"040");
Reject(()=>Audit.Audit(storage with {NonRecoverableDistributionLossKilowattHours=storage.NonRecoverableDistributionLossKilowattHours+1}),"041");
// Fail-closed ON-power: its planned request remains visible, while physically
// attempted withdrawal may be zero. Stage3C Part1 must accept the actual ledger.
var blocked=Physical.ProjectSystem("BLOCKED",Plant(),new[]{"A"},thermal,weather,60,Circuit(),Store(maxDischarge:0.05),StorageEq());
var blockedAudit=Audit.Audit(blocked);
Check(blockedAudit.UnresolvedHours>0,"insufficient ON power unresolved");
Check(blocked.C4ConservationAudit is {UnresolvedHours:>0},"blocked Calculate plant emits unresolved Stage3C report");
Check(blockedAudit.VerifiedRoomKwh is null,"unknown annual room energy stays nullable");
Check(blockedAudit.Hours.Any(h=>h.PlannedCircuitHeatKwh>h.ActualCircuitRequestKwh),"plan versus attempted request separated");
Check(blockedAudit.Hours.Where(h=>!h.DeliveryVerified).All(h=>h.VerifiedRoomKwh is null),"unresolved hour null");
Near(blockedAudit.UnknownThermalOutputKwh,0,"blocked ON power no phantom tank discharge");
var blockedProjection=new Physical.Projection("UNRESOLVED",new[]{blocked},Array.Empty<string>(),"TEST");
var part1=En15316Part1Runtime.FromExistingHourly(blockedProjection);
Check(part1.UnresolvedDeliveryHours>0,"Stage1 ledger reads blocked step without false rejection");
Check(part1.MissingDistributionHours>0,"unknown loss not silently marked 0");
var b0=blocked.C4EmissionHours!.ToArray();
var idx=Array.FindIndex(b0,h=>!h.Verified);
var falseVerified=b0.ToArray();falseVerified[idx]=falseVerified[idx] with {VerifiedDeliveredRoomHeatKwh=0};
Reject(()=>Audit.Audit(blocked with {C4EmissionHours=falseVerified}),"034");
var badCurve=blocked.HeatingCircuitHours!.ToArray();badCurve[idx]=badCurve[idx] with {GeneratorHeatingRequestKilowattHours=999};
Reject(()=>Audit.Audit(blocked with {HeatingCircuitHours=badCurve}),"035");
// Direct generator power probe rejected: the PLANNED C.4 demand is not an
// actual dispatched request. Verify the auditor and Part1 reader both distinguish.
var weakDirect=Physical.ProjectSystem("DIRECT_UNDERPOWERED",Plant(.02),new[]{"A"},
    thermal,weather,60,Circuit(),null,Eq());
var weakDirectAudit=Audit.Audit(weakDirect);
Check(weakDirectAudit.UnresolvedHours>0,"direct generator ON power shortage recognized");
Check(weakDirectAudit.VerifiedRoomKwh is null,"direct annual room heat stays unknown");
Check(weakDirectAudit.Hours.Any(h=>h.PlannedCircuitHeatKwh>h.ActualCircuitRequestKwh),
    "direct planned versus committed demand separated");
Near(weakDirectAudit.GeneratorHeatKwh,0,"uncommitted ON-power probe not counted as generated energy");
Check(En15316Part1Runtime.FromExistingHourly(new Physical.Projection("UNRESOLVED",
    new[]{weakDirect},Array.Empty<string>(),"TEST")).UnresolvedDeliveryHours>0,
    "Part1 reads unserved direct source and retains unknown zone delivery");
// Signed environmental exchange must survive *the full C.4 storage series*,
// not merely the isolated tank kernel. Test both hot ambient input and normal loss.
var ambientHotStore=Store() with {Physical=Store().Physical with {AmbientTemperatureCelsius=80,
    StandbyUaWattsPerKelvin=50}};
var signedSeries=Physical.ProjectSystem("SIGNED_AMBIENT",Plant(),new[]{"A"},thermal,
    weather,60,Circuit(),ambientHotStore,StorageEq());
var signedAudit=Audit.Audit(signedSeries);
Check(signedAudit.Hours.Any(h=>h.AmbientExchangeKwh<0),"hot ambient enters storage as negative loss");
Near(signedAudit.GeneratorHeatKwh,signedAudit.Hours.Sum(h=>h.ActualCircuitDischargeKwh!.Value+
    h.AmbientExchangeKwh!.Value+h.DeltaStoredEnergyKwh!.Value),"signed annual C4 storage first law");
// Synthetic direct + storage project reproducible through Calculate's typed system ownership.
var part1Direct=En15316Part1Runtime.FromExistingHourly(result);
Check(part1Direct.Hours.Count==6,"Stage1 reads committed mixed C4 direct+storage without re-dispatch");
Near(part1Direct.TotalGeneratorThermalOutputKwh,both.GeneratorHeatKwh,"Stage1 and Stage3C generator totals equal");
// Positive ambient-to-tank gain (signed environmental exchange, not clipped to 0).
var warmer=new PhysicalStorageRuntime.Definition(1000,1,.001163,50,80,20,90,10,10,"WARM_AMBIENT");
var warmStep=PhysicalStorageRuntime.Step(warmer,new(40),new(1,0,0,85,50));
Check(warmStep.AmbientExchangeKilowattHours<0,"signed ambient heat inflow preserved");
Near(warmStep.AcceptedChargeKilowattHours-warmStep.DeliveredUsefulKilowattHours-
    warmStep.AmbientExchangeKilowattHours,warmStep.DeltaStoredEnergyKilowattHours,"signed conservation");
Console.WriteLine($"EN15316-1 Stage3C integrated independent conservation PASS: {n}/{n}");
Console.WriteLine($"AUDIT DIRECT generator={d.GeneratorHeatKwh:F6} room={d.VerifiedRoomKwh:F6} carrier={d.CarrierInputKwh:F6}");
Console.WriteLine($"AUDIT STORAGE generator={s.GeneratorHeatKwh:F6} room={s.VerifiedRoomKwh:F6} discharge={s.ActualCircuitDischargeKwh:F6}");
Console.WriteLine($"AUDIT BLOCKED unresolved={blockedAudit.UnresolvedHours} unknown room energy=NULL, unknown discharge={blockedAudit.UnknownThermalOutputKwh:F6}");
