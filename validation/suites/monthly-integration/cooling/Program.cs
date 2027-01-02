using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;

const string note="M01 operator-level declared inputs; not ordinary Calculate or statutory evidence";
var ids=Enumerable.Range(1,4).Select(i=>new ZoneId("Z"+i)).ToArray();
var zero=MonthlyValues<EnergyKWh>.Zero;
MonthlyValues<T> V<T>(double value) where T : struct, IMonthlyUnit =>new(Enumerable.Repeat(value,12));
var q=V<EnergyKWh>(100);var fan=V<EnergyKWh>(4);var f=V<DimensionlessFraction>(2);var time=V<TimeConstantHours>(10);
var climate=default(ClimateBasis);
var use=new UsageProfileId("OFFICE");
var zones=ids.Select(z=>new EawUseZone(z,z.Value,use,50,150,ConstructionMassClass.Medium,null,true,true)).ToArray();
var project=new EawProject(new SchemaVersion("1"),new ProjectId("M01-C-OPERATOR"),null!,new("AT","ST",default,"2025",new DateOnly(2025,10,1),AssessmentType.NewBuilding,BuildingCategory.NonResidentialBuilding),null!,new("B",200,600,80,1),zones,null,null,null,null,null,null,null);
var dz=ids.Select(z=>new ZoneMonthlyDemandResult(z,climate,zero,V<EnergyKWh>(10),zero,V<EnergyKWh>(200),time,time,f,f,f,f,f,f,f,zero,q,0,1200,new string[12],new string[12])).ToArray();
var demand=new MonthlyDemandResult(BuildingCategory.NonResidentialBuilding,climate,CoolingDemandBalancePolicy.Iso52016Reconciled,Equation95ZeroPolicy.RejectUndefined,zero,V<EnergyKWh>(400),0,4800,dz,null!);
// Explicit synthetic upstream DHW receipt: installed service, zero recoverable losses.
// The real M01 heating-only route requires the physical H5056 receipt from H/Master.
var dhw=new H5056DhwPreBalanceResult(ids.Select(z=>new H5056ZonePreBalanceResult(z,use,default,50,40,V<EnergyKWh>(10),zero,null!,note)).ToArray(),[]);
var owners=Enumerable.Range(0,2).Select(i=>new H5057OwnerMonthlyHandoff.Owner("AHU-"+(i==0?"A":"B"),null,"CHILLER",
    ids.Skip(i*2).Take(2).Select(z=>new H5057OwnerMonthlyHandoff.Branch(z.Value,"VENT-"+z.Value,zero,fan,zero,V<EnergyKWh>(125),zero,null,false,[note])).ToArray())).ToArray();
var handoff=new H5057OwnerMonthlyHandoff.Receipt(climate,owners);
var rlt=new H5057RltResult(ids.Select(z=>new H5057ZoneResult(z,new VentilationId("VENT-"+z.Value),H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,MonthlyValues<AirChangeRatePerHour>.Zero,MonthlyValues<AirChangeRatePerHour>.Zero,zero,zero,zero,zero,zero,zero,false,note)).ToArray(),[],[],false,false);
var kind=H5058CoolingSystemKind.WaterCooledCentralCompression;
H5058CoolingDefinition Definition(string id,ZoneId[] zoneIds,double eer=3,double kw=20)=>new(zoneIds,kind,note,
    GenerationEnergyEfficiencyRatio:eer,AuxiliaryFraction:0,PartLoadFactor:1,HeatRejectionKind:H5058HeatRejectionKind.Dry,
    HeatRejectionPartLoadFactor:1,CoolingTopology:H5058CoolingTopology.RltOnly,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,
    NominalCoolingCapacityKilowatts:kw,GeneratorMachines:[new(id,kw,kind,DeclaredEnergyEfficiencyRatio:eer,UseNormativeDefaults:false)],
    CoolingOperatingTimeKind:H5058CoolingOperatingTimeKind.YearRound,
    RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ContinuousThrottleAuthority04,H5058PumpComponent.CentralAirCooler,
        DeclaredNominalElectricalPowerKilowatts:0.2,DeclaredDesignPressurePascal:20000,DeclaredDesignVolumeFlowCubicMetresPerSecond:0.001));
var def=Definition("CHILLER",ids);
var checks=0;
void Check(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("PASS "+s);checks++;}
bool Near(double a,double b)=>Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
void Reject(Action a,string label){try{a();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Expected rejection: "+label);}
// Declared building transfer duty of 20 kW and pump input of 0.2 kW.
// Eq. (34), (36), (51), (55), (57) and Table 16 reduce independently to
// 0.2 * (0.85 * duty/20 + 0.15 * hours) for a balanced regulated circuit.
var transferPump=new H5058PumpCircuitDefinition(H5058PumpComponent.WaterWaterHeatExchanger,
    H5058PumpValveKind.ContinuousThrottleAuthority04,H5058PumpComponent.CoolingCeilingOrConvector,
    DeclaredNominalElectricalPowerKilowatts:.2,DeclaredDesignPressurePascal:20000,
    DeclaredDesignVolumeFlowCubicMetresPerSecond:.001,SourceNote:"Declared engineering transfer duty and pump nameplate")
    {DistrictTransferDesignCoolingKilowatts=20};
var districtDef=new H5058CoolingDefinition(ids,H5058CoolingSystemKind.DistrictCooling,note,
    FinalEnergyCarrier:H5050EnergyCarrier.DistrictCoolingUnrated,UseNormativeGenerationDefaults:true,
    CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.CoolingCeiling16_18,
    NominalCoolingCapacityKilowatts:20,GeneratorMachines:[new("TRANSFER",20,H5058CoolingSystemKind.DistrictCooling)],
    CoolingOperatingTimeKind:H5058CoolingOperatingTimeKind.YearRound,StaticPumpCircuit:transferPump)
    {CapacityResolutionMode=H5058CoolingCapacityResolutionMode.Declared};
var districtCalculator=new H5058CoolingCalculator();
var districtTransfer=districtCalculator.CalculateSharedDistrictInlet(project,districtDef,demand,dhw);
var districtFinal=districtTransfer.Auxiliary!.Final;
Check(districtTransfer.Generation.Machines.Single().EnergyEfficiencyRatio is null &&
    districtFinal.MonthlyStaticPumpElectricity.AnnualSum>0 && !districtTransfer.SourceInputsClosed,
    "district transfer uses declared building duty without a local machine EER or national carrier admission");
for(int m=0;m<12;m++)
{
    var days=new[]{31,28,31,30,31,30,31,31,30,31,30,31}[m];
    var load=districtTransfer.Branches.Sum(b=>b.Ledger.StaticGeneratorUsefulCooling[m]);
    var pump=load==0?0:.2*(.85*load/20+.15*days*24);
    Check(Near(districtFinal.MonthlyDistrictCoolingEnergy[m],1.04*load) &&
        Near(districtFinal.MonthlyStaticPumpElectricity[m],pump) &&
        Near(districtFinal.MonthlyCoolingEnergyDemand[m],1.04*load+pump),
        "district Eq25 purchase and one building-side Eq61 pump in month "+(m+1));
}
Check(districtCalculator.CalculateSharedDistrictInlet(project,districtDef with
    {StaticPumpCircuit=transferPump with {DistrictTransferDesignCoolingKilowatts=null}},demand,dhw).Auxiliary is null,
    "district transfer without the independent design duty stays held");
Reject(()=>districtCalculator.CalculateSharedDistrictInlet(project,districtDef with
    {StaticPumpCircuit=transferPump with {DistrictTransferDesignCoolingKilowatts=.001}},demand,dhw),
    "district transfer demand above the declared building-side capacity stays held");
var seasonalDefinition = districtDef with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.SeasonalShutdown};
var seasonalTransfer = districtCalculator.CalculateSharedDistrictInlet(project,seasonalDefinition,demand,dhw);
var seasonalPump = seasonalTransfer.Auxiliary!.Pumps.StaticCircuit;
Check(seasonalPump.AnnualPumpElectricityKilowattHours>0 && !seasonalTransfer.SourceInputsClosed,
    "common seasonal district pump executes without authorizing supplier conversion");
for (int m=0;m<12;m++)
{
    var hours = 24*seasonalTransfer.Branches[0].Ledger.CoolingDays[m];
    var load = seasonalTransfer.Branches.Sum(b=>b.Ledger.StaticGeneratorUsefulCooling[m]);
    Check(Near(seasonalPump.MonthlyOperatingHours[m],hours) &&
        Near(seasonalPump.MonthlyPumpElectricity[m],load==0?0:.2*(.85*load/20+.15*hours)) &&
        Near(seasonalTransfer.Auxiliary.Final.MonthlyDistrictCoolingEnergy[m],1.04*load),
        "Table 15 seasonal hours and single district pump, month "+(m+1));
}
var shared=H5058MonthlyOwnerCooling.Calculate(project,[def],demand,rlt,handoff,dhw).Single().Value;
var final=shared.Auxiliary!.Final;
Check(shared.Branches.Count==4&&shared.Generation.Machines.Count==1&&shared.GeneratorId=="CHILLER","one physical machine for four branches/two AHUs");
Check(!shared.SourceInputsClosed&&final.MonthlyCompressionMachineElectricity.AnnualSum>0&&final.MonthlyRltPumpElectricity.AnnualSum>0&&final.MonthlyHeatRejectionElectricity.AnnualSum>0,"positive real operator values; nonposting");
for(int m=0;m<12;m++){
    var load=shared.Branches.Sum(x=>x.Ledger.TotalGeneratorUsefulCooling[m]);
    Check(Near(final.MonthlyCompressionMachineElectricity[m],load/3),"declared EER energy balance month "+(m+1));
    Check(Near(final.MonthlyAirTransportCoolingElectricity[m],16)&&final.MonthlyStaticPumpElectricity[m]==0&&final.MonthlyRoomFanElectricity[m]==0,"fan allocation / no static service month "+(m+1));
}
// Independent arithmetic targets from the existing Eq.1, 9–18 and declared EER:
Check(shared.Branches.All(x=>x.Ledger.RltGeneratorUsefulCooling.ToArray().All(v=>Near(v,143.75))),"branch thermal balance: 125 useful + 12.5 emission + 6.25 distribution");
Check(Near(shared.Generation.AnnualTotalGeneratorUsefulCoolingKilowattHours,6900),"annual common generator inlet 6900 kWh");
Check(Near(final.MonthlyCompressionMachineElectricity.AnnualSum,2300),"annual declared-rating compression 2300 kWh");
// A separate catalog-backed probe. These selectors are new fixture choices,
// not assertions about the authored M01 machine. Table 7 gives EER=3.0;
// Table 9 row II, RLT+WRG, constant dry gives PLV=1.27, fR=0.08.
var catalogDef=def with {UseNormativeGenerationDefaults=true,
    GeneratorMachines=[new("CHILLER",20,kind,H5058Refrigerant.R407C,H5058CompressorKind.PistonScroll,
        H5058CoolingWaterTemperaturePair.C40_45,H5058ChilledWaterTemperaturePair.C6_0,
        PartLoadControlKind:H5058PartLoadControlKind.PistonScrollMultistageII,
        CoolingWaterOperation:H5058CoolingWaterOperationKind.ConstantDry,RltHeatRecoveryPresent:true)]};
var catalog=H5058MonthlyOwnerCooling.Calculate(project,[catalogDef],demand,rlt,handoff,dhw).Single().Value;
var catMachine=catalog.Generation.Machines.Single();
// Printed Eq. (5)-(8) has a zero-period winter month and an active summer
// month. Eq. (9)/(10) must not apply a VAV receipt to an invented winter period.
var calendarDemand=dz[0] with {HeatTransferCooling=new MonthlyValues<EnergyKWh>(
    Enumerable.Range(1,12).Select(m=>m is >=5 and <=9 ? 10d : 400d))};
var vavDemand=demand with {Zones=[calendarDemand],CoolingDemand=calendarDemand.CoolingDemand,
    AnnualCoolingDemandKilowattHours=calendarDemand.AnnualCoolingDemandKilowattHours};
var vavProject=project with {UseZones=[zones[0]]};
var vav=rlt with {Zones=[rlt.Zones[0] with {SystemKind=H5057SystemKind.VariableVolumeProcess,
    UsefulCoolingConditioning=V<EnergyKWh>(40)}]};
foreach(var definition in new[]{catalogDef,catalogDef with {CoolingTopology=H5058CoolingTopology.CombinedRltAndStatic,
    StaticCoolingSystem=H5058StaticCoolingSystemKind.ChilledWater6_12,StaticPumpCircuit=def.RltPumpCircuit}})
{
    var tested=definition with {ZoneIds=[ids[0]],CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled};
    var result=new H5058CoolingCalculator().Calculate(vavProject,[tested],vavDemand,vav,allowConditionalCalendar:true);
    var allocation=H5058CoolingAllocationReceipt.Create(result.Zones.Single());
    var inactive=allocation.Months[0];var active=allocation.Months[6];
    Check(inactive.CoolingDays==0 && inactive.RltRoom==0 && inactive.StaticUseful==0 &&
        Near(inactive.Unallocated,inactive.CorrectedDemand) && active.CoolingDays>0 && Near(active.RltRoom,40) &&
        Near(active.CorrectedDemand,active.RltRoom+active.StaticUseful+active.Unallocated) &&
        result.Diagnostics.Any(d=>d.Code=="EAW-H5058-VAV-CALENDAR-HOLD") && !result.SourceSurfaceClosed,
        "VAV period cannot be expanded downstream; active-month allocation conserves demand: "+definition.CoolingTopology);
}
Check(catMachine.EnergyEfficiencyRatio is 3.0&&Near(catMachine.PartLoadFactor,1.27)&&catMachine.HeatRejectionPartLoadFactor is 0.08,"existing Table 7/9 selectors applied");
Check(Near(catMachine.AnnualFinalEnergyKilowattHours,6900/(3*1.27))&&!catalog.SourceInputsClosed,"catalog annual generation balance; nonposting");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[catalogDef with {GeneratorMachines=[catalogDef.GeneratorMachines![0] with {CoolingWaterOperation=H5058CoolingWaterOperationKind.Unspecified}]}],demand,rlt,handoff,dhw),"missing normative selector rejected");
var split=handoff with {Owners=[owners[0] with {CoolingGeneratorId="A"},owners[1] with {CoolingGeneratorId="B"}]};
var a=Definition("A",ids[..2]);var b=Definition("B",ids[2..]);
var independent=H5058MonthlyOwnerCooling.Calculate(project,[a,b],demand,rlt,split,dhw);
var changed=H5058MonthlyOwnerCooling.Calculate(project,[Definition("A",ids[..2],6),b],demand,rlt,split,dhw);
Check(independent.Count==2&&Near(independent["A"].Generation.MonthlyGenerationFinalEnergy.AnnualSum,2*changed["A"].Generation.MonthlyGenerationFinalEnergy.AnnualSum)&&
    independent["B"].Generation.MonthlyGenerationFinalEnergy.ToArray().SequenceEqual(changed["B"].Generation.MonthlyGenerationFinalEnergy.ToArray()),"independent machine EER perturbation isolated");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[def],demand,rlt,handoff,null),"missing DHW authority rejected");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[def],demand,rlt,handoff with {Owners=[owners[0],owners[0]]},dhw),"duplicate AHU rejected");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[def],demand,rlt,handoff with {Owners=[owners[0] with {CoolingGeneratorId="MISSING"},owners[1]]},dhw),"unresolved physical machine rejected");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[def],demand,rlt,handoff with {Owners=[owners[0] with {Branches=[owners[0].Branches[0] with {UsefulCooling=null},owners[0].Branches[1]]},owners[1]]},dhw),"missing cooling vector rejected");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[Definition("CHILLER",ids,3,0.01)],demand,rlt,handoff,dhw),"capacity shortfall rejected");
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[def with {StaticCoolingSystem=H5058StaticCoolingSystemKind.FanCoil8_14}],demand,rlt,handoff,dhw),"invented static system rejected");
// One generator owner may serve one or several branches in the same model.
var unequalOwners=handoff with {Owners=[owners[0] with {CoolingGeneratorId="ONE",Branches=[owners[0].Branches[0]]},
    owners[1] with {CoolingGeneratorId="THREE",Branches=[owners[0].Branches[1],..owners[1].Branches]}]};
var unequal=H5058MonthlyOwnerCooling.Calculate(project,[Definition("ONE",ids[..1]),Definition("THREE",ids[1..])],demand,rlt,unequalOwners,dhw);
Check(unequal.Count==2&&unequal["ONE"].Branches.Count==1&&unequal["THREE"].Branches.Count==3&&
    Near(unequal.Values.Sum(x=>x.Generation.MonthlyGenerationFinalEnergy.AnnualSum),shared.Generation.MonthlyGenerationFinalEnergy.AnnualSum),
    "same owner execution supports one and three branches without artificial minimum zone count");
Check(Near(unequal["ONE"].Auxiliary!.Final.MonthlyAirTransportCoolingElectricity[0],4)&&
    Near(unequal["THREE"].Auxiliary!.Final.MonthlyAirTransportCoolingElectricity[0],12),
    "unequal owner fan allocation remains physical");
// Combined hydronic RLT/static demand: preserve both inlets and execute one compressor.
var mixedOwners=handoff with {Owners=owners.Select(owner=>owner with {Branches=owner.Branches.Select(branch=>
    branch with{UsefulCooling=V<EnergyKWh>(40)}).ToArray()}).ToArray()};
var mixedDef=def with {CoolingTopology=H5058CoolingTopology.CombinedRltAndStatic,
    StaticCoolingSystem=H5058StaticCoolingSystemKind.FanCoil8_14,
    StaticPumpCircuit=new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ContinuousThrottleAuthority04,
        H5058PumpComponent.CoolingCeilingOrConvector,DeclaredNominalElectricalPowerKilowatts:.2,
        DeclaredDesignPressurePascal:20000,DeclaredDesignVolumeFlowCubicMetresPerSecond:.001)};
var mixedCooling=H5058MonthlyOwnerCooling.Calculate(project,[mixedDef],demand,rlt,mixedOwners,dhw).Single().Value;
Check(mixedCooling.Generation.Machines.Count==1&&mixedCooling.Branches.All(x=>x.Ledger.StaticGeneratorUsefulCooling.AnnualSum>0&&x.Ledger.RltGeneratorUsefulCooling.AnnualSum>0),
    "combined air and static cooling use one physical generator owner");
for(int m=0;m<12;m++){
    var load=mixedCooling.Branches.Sum(x=>x.Ledger.TotalGeneratorUsefulCooling[m]);
    Check(Near(mixedCooling.Auxiliary!.Final.MonthlyCompressionMachineElectricity[m],load/3)&&
        Near(mixedCooling.Auxiliary.Final.MonthlyAirTransportCoolingElectricity[m],16),
        "combined hydronic service machine and fan balance month "+(m+1));
}
Reject(()=>H5058MonthlyOwnerCooling.Calculate(project,[mixedDef with {StaticPumpCircuit=null}],demand,rlt,mixedOwners,dhw),
    "combined hydronic network requires actual static pump ownership");
// Explicit Eq61 service ownership is arithmetic, never promotion of a diagnostic receipt.
var catalogFinal=catalog.Auxiliary!.Final;
var serviceSplit=H5058CoolingCalculator.SplitRltOnly(catalogFinal);
for(int m=0;m<12;m++){
    Check(Near(serviceSplit.CoolingElectricity[m],catalogFinal.MonthlyCompressionMachineElectricity[m]+
        catalogFinal.MonthlyHeatRejectionElectricity[m]+catalogFinal.MonthlyRltPumpElectricity[m]),"RLT compressor/rejection/pump cooling service month "+(m+1));
    Check(Near(serviceSplit.VentilationElectricity[m],16)&&Near(serviceSplit.CoolingElectricity[m]+
        serviceSplit.VentilationElectricity[m],catalogFinal.MonthlyCoolingEnergyDemand[m]),"cooling-period fan classified once as ventilation month "+(m+1));
}
Check(!catalog.SourceInputsClosed&&!catalogFinal.SourceInputsClosed,"service decomposition does not promote diagnostic");
Reject(()=>H5058CoolingCalculator.SplitRltOnly(catalogFinal with {MonthlyStaticPumpElectricity=fan}),"competing static pump rejected");
Reject(()=>H5058CoolingCalculator.SplitRltOnly(catalogFinal with {MonthlyCoolingEnergyDemand=zero}),"nonconservative service decomposition rejected");
Reject(()=>new H5058CoolingCalculator().CalculateCommonRltSource(project,catalogDef,demand,rlt,
    new H5056HeatingDhwResult(dhw,[],[])),"source-open synthetic H5057/H5056 cannot enter live common calculation");
Check(Near(catalog.Auxiliary!.HeatRejectionAndRoomFans.AnnualCoolingOperatingHours,8760),"explicit operator fixture YearRound calendar (not M01 operating authority)");
// Use the actual installed OFFICE catalog and existing H5056 prebalance operator.
// The separate NWG service fixture is deliberately NOT the unmaterialized R1 shared DHW plant.
var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
var office=zones[0].ResolveUsageProfile(profiles);
Check(office.Id==use&&office.DailyRltHours==14&&Near(office.MonthlyUsageDays.AnnualSum,269),
    "OFFICE authoritative normative RLT usage calendar");
Check(Near(office.DailyDhwHeatDemandWhPerSquareMetre,9),"OFFICE positive normative DHW authority");
var preCalc=new H5056HeatingDhwCalculator();
var actualPre=new H5056DhwPreBalanceResult(zones.Select(z=>preCalc.CalculateZonePreBalance(z,
    z.ResolveUsageProfile(profiles),40,new H5056HeatingDhwDefinition(z.Id,
        H5056HeatingDhwPreset.NwgDistrictHeating60_35,"distinct existing NWG DHW operator fixture"))).ToArray(),[]);
Check(actualPre.IsCalculated&&Near(actualPre.AnnualUsefulDhwHeatDemandKilowattHours,4*50*9*269/1000.0)&&
    actualPre.AnnualRecoverableDhwLossesKilowattHours>0,"actual H5056 OFFICE useful DHW and recovery calculated");
var actualCatalogDef=catalogDef with {RltHumidityRequirement=H5058HumidityRequirement.WithTolerance,
    RltPumpCircuit=new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)};
var actualCatalog=H5058MonthlyOwnerCooling.Calculate(project,[actualCatalogDef],demand,rlt,handoff,actualPre).Single().Value;
var actualPump=actualCatalog.Auxiliary!.Pumps.RltCircuit;
Check(actualPump.DesignPressurePascal>0&&actualPump.DesignVolumeFlowCubicMetresPerSecond>0&&
    actualPump.AnnualPumpElectricityKilowattHours>0&&!actualPump.UsedDeclaredNominalElectricalPower,
    "common pump calculated from normative physical component selectors without invented measured values");
foreach(var row in actualCatalog.Branches){
    var pre=actualPre.Zones.Single(z=>z.ZoneId==row.ZoneId);
    for(int m=0;m<12;m++)Check(Near(row.Ledger.RecoverableDhwGains[m],pre.RecoverableDhwLossesKilowattHours[m])&&
        Near(row.Ledger.ModifiedCoolingGains[m],row.Ledger.RawCoolingGains[m]+pre.RecoverableDhwLossesKilowattHours[m]),
        "actual DHW prebalance carried into Eq8 "+row.ZoneId.Value+"/"+(m+1));
}
Check(!actualCatalog.SourceInputsClosed,"actual normative upstream DHW probe remains nonposting without real shared air/plant");
// R2 physical input contract: one real owner row (fixture ID is not a production ID).
var r2=actualCatalogDef with {RltPumpCircuit=null,IndependentPumps=[new("R2-FIXTURE-COMMON-PUMP",null,actualCatalogDef.RltPumpCircuit!)]};
H5058CommonRltLiveBoundary.ValidateR2CoolingDefinition(r2);
Check(H5058CoolingCalculator.ResolveCommonRltPump(r2).Id=="R2-FIXTURE-COMMON-PUMP","R2 approved physical selectors and one common pump owner");
Reject(()=>H5058CommonRltLiveBoundary.ValidateR2CoolingDefinition(r2 with {CoolingOperatingTimeKind=H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled}),"R2 nonauthored Table15 calendar rejected");
Reject(()=>H5058CommonRltLiveBoundary.ValidateR2CoolingDefinition(r2 with {RltHumidityRequirement=H5058HumidityRequirement.None}),"R2 dry OFFICE substitution rejected");
Reject(()=>H5058CommonRltLiveBoundary.ValidateR2CoolingDefinition(r2 with {DeclaredMonthlyRatedEer=3}),"R2 DX rating override rejected");
Reject(()=>H5058CommonRltLiveBoundary.ValidateR2CoolingDefinition(r2 with {GeneratorMachines=[r2.GeneratorMachines![0] with {Refrigerant=H5058Refrigerant.Unspecified}]}),"R2 unsupported refrigerant rejected");
Reject(()=>H5058CoolingCalculator.ResolveCommonRltPump(r2 with {IndependentPumps=null}),"unowned common pump rejected");
Reject(()=>H5058CoolingCalculator.ResolveCommonRltPump(r2 with {IndependentPumps=[r2.IndependentPumps![0],r2.IndependentPumps[0]]}),"duplicate common pump rejected");
Reject(()=>H5058CoolingCalculator.ResolveCommonRltPump(r2 with {RltPumpCircuit=actualCatalogDef.RltPumpCircuit}),"competing aggregate pump rejected");
Reject(()=>H5058CoolingCalculator.ResolveCommonRltPump(r2 with {IndependentPumps=[r2.IndependentPumps![0] with {ZoneId=ids[0]}]}),"zone pump cannot claim common physical owner");
Reject(()=>H5058CoolingCalculator.ResolveCommonRltPump(r2 with {IndependentPumps=[r2.IndependentPumps![0] with {Id="CHILLER"}]}),"generator ID cannot be invented as pump ID");
var heatingFan=V<EnergyKWh>(7);
var prior=new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,heatingFan,"H5056 fixture heating-period fan");
H5058CommonRltLiveBoundary.VerifyPriorCarrierRows([prior],heatingFan);
Check(true,"H5056 prior heating fan preserved");
var summer=new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,serviceSplit.VentilationElectricity,"H5057 fixture cooling-period fan");
Reject(()=>H5058CommonRltLiveBoundary.VerifyPriorCarrierRows([prior,summer],heatingFan),"duplicate summer fan rejected");
Reject(()=>H5058CommonRltLiveBoundary.VerifyPriorCarrierRows([prior,summer with {Use=H5050EnergyUse.Cooling}],heatingFan),"competing cooling row rejected");
Reject(()=>H5058CommonRltLiveBoundary.VerifyPriorCarrierRows([prior with {NativeAuxiliaryComponents=H5050NativeAuxiliaryProvenance.SingleAggregate("H5057","Z1","COOLING_AIR_TRANSPORT","VENTILATION",heatingFan,"incorrect prior fan provenance")}],heatingFan),"summer fan disguised as heating-period row rejected");
// R2-specific numerical prebalance, not the previous NWG district loss topology.
// Explicit fixture fitting/accounting selection: single-lever + individual accounting.
// H5056 prebalance calculates useful demand and recoverable losses from physical inputs.
var r2Loss=new H5056DhwLossInput(H5056DhwFittingType.SingleLever,H5056DhwAccountingType.Individual,
    H5056PipeLocation.NotApplicable,H5056PipeInsulationRatio.ThreeThirds,true,
    H5056PipeLocation.NotApplicable,H5056PipeInsulationRatio.ThreeThirds,true,false,
    H5056DhwBranchMaterial.Copper,H5056DhwUsageCategory.OfficeRestaurantEducationRetail,H5056DhwStorageType.None,
    false,false,true,H5056PipeLocation.NotApplicable,1,null,false,false,"R2 explicit point-of-use fixture",
    DistributionAndRiserApplicable:false)
    {ProjectDeclaredAndValidated=true,DistributionLengthMetres=0,RiserLengthMetres=0,BranchLengthMetres=0,
     CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,StorageVolumeLitres=0};
var r2DhwDefs=zones.Select(z=>new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.NwgDistrictHeating60_35,
    "R2 local electric prebalance fixture (NWG profile family, not district heat dispatch)")
    {DhwTopology=new(r2Loss,H5056DhwGeneratorConnection.IndependentDirectElectric,"R2-FIXTURE-DHW-"+z.Id.Value,"R2 fixture physical ID")}).ToArray();
var r2Pre=preCalc.CalculatePreBalance(project,r2DhwDefs,profiles);
Check(r2Pre.IsCalculated&&r2Pre.Zones.Count==4&&Near(r2Pre.AnnualUsefulDhwHeatDemandKilowattHours,484.2),
    "R2 four distinct point-of-use OFFICE DHW prebalances, positive demand");
var climateService=new At2025ClimateService(new At2025ClimateDataRepository());
var rk=climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Reference,null,null));
var sk=climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Site,67612,750));
Check(rk.Basis==ClimateBasis.Reference&&sk.Basis==ClimateBasis.Site&&
    !rk.MonthlyOutdoorTemperatureCelsius.ToArray().SequenceEqual(sk.MonthlyOutdoorTemperatureCelsius.ToArray()),
    "actual independent normative RK and SK climate packages resolved");
var r2Losses=new[]{rk,sk}.Select(c=>new {Climate=c.Basis,Loss=H5056DhwLossCalculator.Calculate(
    H5056HeatingDhwPreset.NwgDistrictHeating60_35,r2Loss,50,40,office.MonthlyUsageDays.ToArray(),
    office.DailyHeatingHours,c.MonthlyOutdoorTemperatureCelsius.ToArray(),office.HeatingSetpointCelsius)}).ToArray();
foreach(var x in r2Losses){
    Check(x.Loss.SourceClosed&&x.Loss.DistributionLosses.AnnualSum==0&&x.Loss.StorageLosses.AnnualSum==0&&
        x.Loss.EmissionLosses.AnnualSum>0,"R2 no distribution/storage loss; explicit local fitting recovery "+x.Climate);
    for(int m=0;m<12;m++)Check(r2Pre.Zones.All(z=>Near(z.RecoverableDhwLossesKilowattHours[m],x.Loss.RecoverableLosses[m])),
        "R2 local DHW gain is source-exact in "+x.Climate+"/"+(m+1));
}
var r2Electric=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>r2Pre.Zones.Sum(z=>{
    var required=z.UsefulDhwHeatDemandKilowattHours[m]+r2Losses[0].Loss.EmissionLosses[m];
    return required+H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(required);
})));
Check(r2Electric.AnnualSum>484.2&&Enumerable.Range(0,12).All(m=>r2Electric[m]<=4*3.5*office.MonthlyUsageDays[m]*office.DailyHeatingHours),
    "R2 direct-electric Eq54 local service energy/capacity operator probe");
var r2Operator=H5058MonthlyOwnerCooling.Calculate(project,[actualCatalogDef],demand,rlt,handoff,r2Pre).Single().Value;
var r2Final=r2Operator.Auxiliary!.Final;
var r2Split=H5058CoolingCalculator.SplitRltOnly(r2Final);
Check(r2Operator.Generation.Machines.Count==1&&r2Operator.Branches.Count==4&&
    r2Operator.Generation.Machines[0].EnergyEfficiencyRatio==3&&
    Near(r2Operator.Generation.Machines[0].PartLoadFactor,1.27),"R2 common catalog machine executes once");
for(int m=0;m<12;m++){
    Check(r2Operator.Branches.All(b=>Near(b.Ledger.RecoverableDhwGains[m],r2Pre.Zones.Single(z=>z.ZoneId==b.ZoneId).RecoverableDhwLossesKilowattHours[m])),
        "R2 actual point-of-use recovery in H5058 Eq8 month "+(m+1));
    Check(Near(r2Final.MonthlyCompressionMachineElectricity[m],r2Operator.Branches.Sum(b=>b.Ledger.TotalGeneratorUsefulCooling[m])/(3*1.27))&&
        Near(r2Split.CoolingElectricity[m]+r2Split.VentilationElectricity[m],r2Final.MonthlyCoolingEnergyDemand[m]),
        "R2 common compressor and Eq61 balance month "+(m+1));
}
Check(!r2Operator.SourceInputsClosed&&!r2Final.SourceInputsClosed,"R2 operator remains nonposting until real common steam and heating receipts");
Directory.CreateDirectory(args[1]);
File.WriteAllText(Path.Combine(args[1],"cooling-owner-evidence.json"),JsonSerializer.Serialize(new{Scope=note,Checks=checks,Inputs=new{demand,definitions=new[]{def,catalogDef},handoff,dhw},Shared=shared,Catalog=catalog,ServiceSplit=serviceSplit,NormativeOfficeProbe=new{Profile=office,PreBalance=actualPre,Result=actualCatalog},R2PhysicalInput=r2,R2NumericalProbe=new{EvidenceScope="Normative climate and local electric DHW operators; declared B8110 and air vectors, not ordinary M01",Climate=new[]{rk,sk},DhwDefinitions=r2DhwDefs,PreBalance=r2Pre,Losses=r2Losses,Electricity=r2Electric,Cooling=r2Operator,ServiceSplit=r2Split},Independent=independent,Perturbed=changed},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Cooling operator suite: {checks} checks passed.");
