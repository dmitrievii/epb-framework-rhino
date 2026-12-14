using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

public static class Ref9iSharedMonthlyTests
{
    public static void Run(bool ref9j=false,bool ref9k=false,bool ref9l=false,Action<EawCalculationRequest,EawOrchestrationResult>? workerTest=null)
    {
        var n=0;
        void Check(bool v,string name) { if(!v) throw new Exception(name); Console.WriteLine("PASS REF9I: "+name); n++; }
        void Hold(Action f,string name) { bool held=false; try{f();}catch(InvalidOperationException e){held=e.Message.StartsWith("REF9I-HOLD:");} Check(held,name); }
        static MonthlyValues<EnergyKWh> M(double x)=>new(Enumerable.Repeat(x,12));
        var a=new ZoneId("Z1"); var b=new ZoneId("Z2");
        var both=EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater;
        var ids=new[]{a.Value,b.Value};
        EawBuildingEquipmentView E(string id,string kind,EawTechnicalService service)=>new(id,kind,service,new[]{"P"},ids,"synthetic topology") { BuildingId="B" };
        var equipment=new[]{E("P","Plant",both),E("G","Generator",both),E("H","DistributionCircuit",EawTechnicalService.SpaceHeating),E("D","DistributionCircuit",EawTechnicalService.DomesticHotWater),E("S","Storage",EawTechnicalService.DomesticHotWater)};
        var emitters=ids.SelectMany(z=>new[]{new EawZoneEmitterView(z,EawTechnicalService.SpaceHeating,z+"H",new[]{"H"},new[]{"G"},Array.Empty<string>(),new[]{"P"},EawResolvedPathState.Complete),new EawZoneEmitterView(z,EawTechnicalService.DomesticHotWater,z+"D",new[]{"D"},new[]{"G"},new[]{"S"},new[]{"P"},EawResolvedPathState.Complete)}).ToArray();
        var ownership=new EawBuildingOwnershipView("test",emitters,equipment,Array.Empty<EawCircuitView>(),Array.Empty<EawOwnershipFinding>());
        var g=new H5056HeatingGenerationInput(H5056HeatingGenerationRoute.CombinedBoiler,1,24,true,H5056BoilerPlacement.Conditioned,H5056BoilerFuel.Gas,89,1,84,1,1.8,0,0,true,false,H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16,"synthetic operator control");
        var aux=new H5056AuxiliaryEnergyInput(1,true,false,false,true,true,false,false,H5056AuxiliaryBurnerFanType.GasOrOil,H5056AuxiliaryBiomassFeedType.None,H5056AuxiliaryComponentAge.From2004,false,"synthetic auxiliary control");
        var days=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
        var t=new H5056SharedMonthlyBoiler.Timebase(days,days,20,Enumerable.Repeat(50d,12).ToArray(),Enumerable.Repeat(5d,12).ToArray(),Enumerable.Repeat(45d,12).ToArray(),160,100,20,55,300,1.11,"synthetic monthly boundary");
        var loads=new[]{new H5056SharedMonthlyBoiler.ZoneLoad(a,M(600),M(120)),new H5056SharedMonthlyBoiler.ZoneLoad(b,M(400),M(80))};
        H5056SharedMonthlyBoiler.CommonComponent C(string id,H5056SharedMonthlyBoiler.Service s,double l,double e)=>new(id,id,s,"synthetic component ledger",M(l),M(e),new[]{new H5056SharedMonthlyBoiler.ZoneComponentAllocation(a,M(l/2),M(e/2)),new H5056SharedMonthlyBoiler.ZoneComponentAllocation(b,M(l/2),M(e/2))});
        var common=new[]{C("H",H5056SharedMonthlyBoiler.Service.Heating,20,6),C("D",H5056SharedMonthlyBoiler.Service.Dhw,10,4),C("S",H5056SharedMonthlyBoiler.Service.Dhw,14,2)};
        H5056SharedMonthlyBoiler.Result Solve(H5056SharedMonthlyBoiler.ZoneLoad[] l,H5056SharedMonthlyBoiler.CommonComponent[] c,EawBuildingOwnershipView? own=null,ClimateBasis basis=ClimateBasis.Reference)=>H5056SharedMonthlyBoiler.Calculate(own??ownership,"B","P","G",basis,g,aux,t,l,c);
        var result=Solve(loads,common);
        var direct=H5056HeatingGenerationCalculator.Calculate(g,M(1020).ToArray(),M(224).ToArray(),M(1020).ToArray(),days,days,20,t.CircuitMeanCelsius.ToArray(),t.OutdoorCelsius.ToArray(),160,100,20,55,t.DhwPipeMeanCelsius.ToArray(),1.11,resolvedDhwStorageVolumePerSystemLitres:300,diagnosticStoredCombinedBoilerSharedCycling:true);
        Check(result.HeatingGenerationLoss.ToArray().SequenceEqual(direct.HeatingGenerationLosses.ToArray()),"heating loss equals existing aggregate operator");
        Check(result.DhwGenerationLoss.ToArray().SequenceEqual(direct.DhwGenerationLosses.ToArray()),"DHW loss equals existing aggregate operator");
        Check(result.CommonAuxiliary.ToArray().All(x=>x==12),"source common auxiliary counted once");
        Check(result.ZoneInlets[0].Heating[0]==610&&result.ZoneInlets[1].Heating[0]==410&&result.ZoneInlets[0].Dhw[0]==132&&result.ZoneInlets[1].Dhw[0]==92,"allocated service inlet closure");
        var power=H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(24,true,false,true);
        Check(result.GeneratorAuxiliary.ToArray().Select((x,i)=>x==H5056AuxiliaryEnergyCalculator.CombinedBoilerDrive(power,1244d/24,1,true,true,days[i],days[i])).All(x=>x),"one shared burner drive equals original expression");
        var split=new[]{loads[0] with{HeatingBeforeCommonLosses=M(350),DhwBeforeCommonLosses=M(50)},loads[1] with{HeatingBeforeCommonLosses=M(650),DhwBeforeCommonLosses=M(150)}};
        var other=Solve(split,common,basis:ClimateBasis.Site);
        Check(other.HeatingGenerationLoss.ToArray().SequenceEqual(result.HeatingGenerationLoss.ToArray())&&other.DhwGenerationLoss.ToArray().SequenceEqual(result.DhwGenerationLoss.ToArray()),"zone split invariance at identical aggregate boundary");
        Check(!result.StatutoryAdmission&&!other.StatutoryAdmission&&other.ClimateBasis==ClimateBasis.Site,"explicit climate tag and no statutory admission");
        Hold(()=>Solve(loads,new[]{common[0],common[1],common[2],common[0] with{ComponentId="alias"}}),"reject duplicate physical equipment with different receipt ID");
        Hold(()=>Solve(loads,common.Take(2).ToArray()),"reject missing shared storage receipt");
        Hold(()=>Solve(loads,new[]{common[0] with{NetThermalLoss=M(22)},common[1],common[2]}),"reject nonconservative allocation");
        Hold(()=>Solve(new[]{loads[0]},common),"reject incomplete served zone roster");
        Hold(()=>Solve(loads,common,ownership with{BuildingEquipment=equipment.Select(x=>x.Id=="S"?x with{BuildingId="B2"}:x).ToArray()}),"reject foreign storage owner");
        var d1=new H5056HeatingDhwDefinition(a,H5056HeatingDhwPreset.EfhGasCombination70_55,"synthetic") {NativeGeneratorIdentity=new("P","G",a,default,default,true,true,"ZONE_MANAGER:test")};
        var d2=d1 with{ZoneId=b,NativeGeneratorIdentity=d1.NativeGeneratorIdentity! with{ZoneId=b}};
        Hold(()=>H5056HeatingDhwCalculator.RequireExclusivePhysicalOwners(new[]{d1,d2}),"legacy zone loop rejects explicit shared generator");
        H5056HeatingDhwCalculator.RequireExclusivePhysicalOwners(new[]{d1,d2 with{NativeGeneratorIdentity=d2.NativeGeneratorIdentity! with{GeneratorId="G2"}}});
        Check(true,"legacy zone loop accepts distinct physical IDs");
        Console.WriteLine($"REF9I FINAL {n}/14 PASS");
        if(!ref9j)return;
        n=0;
        void J(bool v,string name){if(!v)throw new Exception(name);Console.WriteLine("PASS REF9J: "+name);n++;}
        void JHold(Action f,string name){bool held=false;try{f();}catch(InvalidOperationException e){held=e.Message.StartsWith("REF9J-HOLD:")||e.Message.StartsWith("REF9I-HOLD:");}J(held,name);}
        var h=new H5056HeatingDistributionInput(70,55,H5056HeatingCircuitControlMode.Constant,H5056EmitterType.RadiatorOrIndividualHeater,H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.ThreeThirds,true,H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.ThreeThirds,true,H5056PipeInsulationRatio.ThreeThirds,true,1,false,false,"synthetic physical heating network");
        var w=new H5056DhwLossInput(H5056DhwFittingType.SingleLever,H5056DhwAccountingType.Individual,H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.ThreeThirds,true,H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.ThreeThirds,true,true,H5056DhwBranchMaterial.Copper,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,H5056DhwStorageType.IndirectPost1994,false,false,true,H5056PipeLocation.Conditioned,1,null,true,false,"synthetic physical DHW network") {DistributionLengthMetres=20,RiserLengthMetres=8,CirculationDistributionLengthMetres=20,CirculationRiserLengthMetres=8,BranchLengthMetres=0,StorageVolumeLitres=300};
        var jt=t with{CircuitMeanCelsius=Enumerable.Repeat(62.5,12).ToArray(),DhwPipeMeanCelsius=Enumerable.Repeat(55d,12).ToArray()};
        H5056SharedMonthlyMaterialization.Component Comp(string id,ZoneId host)=>new(id,new[]{new H5056SharedMonthlyMaterialization.Share(a,0.6),new H5056SharedMonthlyMaterialization.Share(b,0.4)},host,"explicit synthetic accounting/host");
        var ji=new H5056SharedMonthlyMaterialization.PhysicalInput(h,25,10,w,200,24,Enumerable.Repeat(100d,12).ToArray(),Comp("H",a),Comp("D",b),Comp("S",a));
        H5056SharedMonthlyMaterialization.ZoneThermal Z(ZoneId id,double heat,double gain,double water)=>new(id,M(heat),M(gain),Enumerable.Repeat(2.5,12).ToArray(),M(10),M(8),M(8),M(water),M(5),M(4),M(9));
        var jz=new[]{Z(a,1200,100,120),Z(b,1000,120,80)};
        H5056SharedMonthlyMaterialization.Result JS(H5056SharedMonthlyMaterialization.PhysicalInput i,H5056SharedMonthlyBoiler.Timebase? time=null)=>H5056SharedMonthlyMaterialization.Calculate(ownership,"B","P","G",ClimateBasis.Reference,g,aux,time??jt,i,jz);
        var jr=JS(ji);
        var oldD=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhGasCombination70_55,w,200,160,days,24,jt.OutdoorCelsius,20);
        J(jr.DhwDiagnostics.DistributionLosses.ToArray().SequenceEqual(oldD.DistributionLosses.ToArray())&&jr.DhwDiagnostics.StorageLosses.ToArray().SequenceEqual(oldD.StorageLosses.ToArray()),"common DHW losses equal existing physical component operator");
        J(jr.GrossHeatingDistribution.AnnualSum>jr.ConditionedHeatingDistribution.AnnualSum&&jr.ConditionedHeatingDistribution.AnnualSum>0,"conditioned/unconditioned heating partition");
        var za=jr.Zones.Single(z=>z.ZoneId==a);var zb=jr.Zones.Single(z=>z.ZoneId==b);
        J(Math.Abs(za.RecoverableHeating[0]-18-jr.ConditionedHeatingDistribution[0])<1e-8&&zb.RecoverableHeating[0]==18,"heating recovery goes to physical host not accounting share");
        J(Math.Abs(za.RecoverableDhw[0]-9-oldD.ConditionedStorageLosses[0])<1e-8&&Math.Abs(zb.RecoverableDhw[0]-9-oldD.ConditionedDistributionLosses[0])<1e-8,"DHW recovery separately assigned to physical hosts");
        J(Math.Abs(jr.Settlement.CommonComponents.Single(c=>c.EquipmentId=="D").NetThermalLoss[0]+jr.DhwCirculationCredit[0]-oldD.DistributionLosses[0])<1e-8,"DHW circulation credit posted once");
        var moved=JS(ji with{HeatingCircuit=Comp("H",b)});
        J(moved.GrossHeatingDistribution.ToArray().SequenceEqual(jr.GrossHeatingDistribution.ToArray())&&moved.Zones[0].HeatingInlet[0]>za.HeatingInlet[0]&&moved.Zones[1].HeatingInlet[0]<zb.HeatingInlet[0],"host change affects zonal balance without altering gross pipe loss");
        J(jr.Settlement.CommonComponents.Count==3&&jr.Settlement.ZoneInlets.All(i=>Math.Abs(i.Heating[0]-jr.Zones.Single(z=>z.ZoneId==i.ZoneId).HeatingInlet[0])<1e-8),"single common equipment ledger and coupled inlet closure");
        J(!jr.StatutoryAdmission&&!jr.Settlement.StatutoryAdmission,"no statutory admission");
        JHold(()=>JS(ji with{HeatingCircuit=ji.HeatingCircuit with{HeatRecipient=null}}),"reject missing conditioned heat recipient");
        JHold(()=>JS(ji with{DhwCircuit=ji.DhwCircuit with{Shares=new[]{new H5056SharedMonthlyMaterialization.Share(a,0.5)}}}),"reject nonconservative accounting shares");
        JHold(()=>JS(ji with{HeatingPumpHours=Enumerable.Repeat(900d,12).ToArray()}),"reject runtime outside calendar");
        JHold(()=>JS(ji,jt with{DhwStorageMeanCelsius=60}),"reject contradictory DHW temperature authority");
        Console.WriteLine($"REF9J JAN heating gross={jr.GrossHeatingDistribution[0]:G17}; heating conditioned={jr.ConditionedHeatingDistribution[0]:G17}; dhw gross={oldD.DistributionLosses[0]:G17}; storage={oldD.StorageLosses[0]:G17}; heating inlet={jr.Zones.Sum(z=>z.HeatingInlet[0]):G17}; dhw inlet={jr.Zones.Sum(z=>z.DhwInlet[0]):G17}; common aux={jr.Settlement.CommonAuxiliary[0]:G17}");
        Console.WriteLine($"REF9J FINAL {n}/12 PASS");
        if(!ref9k)return;
        n=0;
        void KC(bool v,string name){if(!v)throw new Exception(name);Console.WriteLine("PASS REF9K: "+name);n++;}
        void KH(Action f,string name){bool held=false;try{f();}catch(InvalidOperationException e){held=e.Message.StartsWith("REF9K-HOLD:")||e.Message.StartsWith("REF9J-HOLD:")||e.Message.StartsWith("REF9I-HOLD:");}KC(held,name);}
        H5056ZoneHeatingPeriodResult Period(ZoneId id,double heat,double gain,ClimateBasis basis=ClimateBasis.Reference)=>new(id,basis,
            Enumerable.Range(0,12).Select(i=>new H5056HeatingPeriodMonthResult(
                MonthNumber:i+1,CalendarDays:(int)days[i],MonthlyMeanOutdoorTemperatureCelsius:5,
                LinearFirstDayOutdoorTemperatureCelsius:null,ModifiedMonthlyAmplitudeKelvin:null,DailyMeanOutdoorTemperatureCelsius:null,
                HeatTransferHeatingKilowattHours:heat,BaseHeatGainsHeatingKilowattHours:gain,RecoverableDhwLossesKilowattHours:999,
                TimeConstantHeatingHours:100,HeatingBoundaryTemperatureCelsius:null,RawGammaH:gain/heat,ResolvedGammaH:gain/heat,
                GammaLimit:null,GammaAtMonthBeginning:null,GammaAtMonthEnd:null,Gamma1:null,Gamma2:null,HeatingFractionBranch:"synthetic",
                UsefulHeatingProxyPositive:true,OutsideHeatingPeriodVetoApplied:false,CrossStandardHeatingMonthContradiction:false,
                HeatingDays:days[i],HeatingFraction:id==a?0.8:0.9){NumericalParameterHeating=2.5}).ToArray(),true,true,true,true,"synthetic","test resolved period");
        var emission=new H5056HeatingEmissionInput(H5056RoomControlType.ZoneRoomThermostatWithTimeControl,H5056EmitterType.RadiatorOrIndividualHeater,H5056HeatingCostAccountingType.Individual,false,"test emission");
        H5056SharedMonthlyBuildingBalance.ZoneLocal Local(ZoneId id,double heat,double gain,double area,double auxKwh)=>new(Period(id,heat,gain),area,area*0.8,emission,M(8),M(8),M(5),M(4),M(9),M(auxKwh),"synthetic local components only");
        var kl=new[]{Local(a,1500,125,120,1),Local(b,1200,130,80,2)};
        H5056SharedMonthlyBuildingBalance.ComponentBoundary CB(H5056SharedMonthlyMaterialization.Component c)=>new(c.Shares,c.HeatRecipient,c.Source);
        var kp=new H5056SharedMonthlyBuildingBalance.CommonPhysical(h,ji.MainLengthMetres,ji.RiserLengthMetres,w,CB(ji.HeatingCircuit),CB(ji.DhwCircuit),CB(ji.DhwStorage));
        var ko=new H5056SharedMonthlyBuildingBalance.Operation(days,20,24,100,20,55,jt.DhwPipeMeanCelsius,ji.HeatingPumpHours,1.11,"test common operating boundary");
        H5056SharedMonthlyBuildingBalance.Result KS(H5056SharedMonthlyBuildingBalance.ZoneLocal[]? l=null,EawBuildingOwnershipView? o=null,H5056SharedMonthlyBuildingBalance.CommonPhysical? p=null)=>H5056SharedMonthlyBuildingBalance.Calculate(o??ownership,"B",g,aux,p??kp,ko,l??kl);
        var kr=KS();var kb=kr.Boundary;var ks=kr.Components.Settlement;
        KC(kb.PlantId=="P"&&kb.GeneratorId=="G"&&kb.Physical.HeatingCircuit.Id=="H"&&kb.Physical.DhwCircuit.Id=="D"&&kb.Physical.DhwStorage.Id=="S","canonical graph resolves all physical IDs without preset selector");
        KC(kb.Timebase.ReferenceAreaSquareMetres==160&&kb.Physical.GrossFloorAreaSquareMetres==200&&kb.Timebase.CircuitMeanCelsius.All(x=>x==62.5),"building areas and constant circuit mean derived");
        KC(kb.Zones[0].Transfer[0]==1200&&kb.Zones[0].Gains[0]==100&&kb.Zones[1].Transfer[0]==1080&&kb.Zones[1].Gains[0]==117,"zone period weights and base gains applied once; prebalance recovery not reposted");
        var spec=H5056NormativeEquationKernel.Eq65SpecificHeatingEmissionLoss(0.88,0.25,0);
        KC(Math.Abs(kb.Zones[0].HeatingEmission[0]-spec*31*20*96/1000)<1e-10&&kb.Zones[0].UsefulDhw[0]==372&&kb.Zones[1].UsefulDhw[0]==248,"zone Eq.64/65 and Eq.8 independently reconstructed");
        KC(Enumerable.Range(0,12).All(m=>Math.Abs(kr.HeatingFuel[m]-ks.ZoneInlets.Sum(z=>z.Heating[m])-ks.HeatingGenerationLoss[m])<1e-8),"Eq.15 building service closure");
        KC(Enumerable.Range(0,12).All(m=>Math.Abs(kr.DhwFuel[m]-ks.ZoneInlets.Sum(z=>z.Dhw[m])-ks.DhwGenerationLoss[m])<1e-8),"Eq.16 building service closure including single circulation credit");
        KC(Enumerable.Range(0,12).All(m=>Math.Abs(kr.Auxiliary[m]-ks.CommonAuxiliary[m]-ks.GeneratorAuxiliary[m]-3)<1e-8&&Math.Abs(kr.Heb[m]-kr.HeatingFuel[m]-kr.DhwFuel[m]-kr.Auxiliary[m])<1e-8),"Eq.14 HEB and local/common/generator auxiliary closure");
        KC(Math.Abs(kr.AnnualHeb-kr.Heb.AnnualSum)<1e-8&&!kr.StatutoryAdmission,"Eq.13 annual closure; no statutory admission");
        var site=KS(kl.Select(z=>z with{Period=z.Period with{ClimateBasis=ClimateBasis.Site}}).ToArray());
        KC(site.Boundary.Climate==ClimateBasis.Site&&site.Heb.ToArray().SequenceEqual(kr.Heb.ToArray()),"climate label follows source, equal inputs retain parity");
        KH(()=>KS(kl.Take(1).ToArray()),"reject incomplete building zone roster");
        KH(()=>KS(o:ownership with{BuildingEquipment=equipment.Append(E("G2","Generator",both)).ToArray()}),"reject ambiguous plant topology");
        KH(()=>KS(o:ownership with{ZoneEmitters=emitters.Select(x=>x.ZoneId==a.Value&&x.Service==EawTechnicalService.SpaceHeating?x with{CircuitIds=new[]{"D"}}:x).ToArray()}),"reject incorrect service circuit");
        KH(()=>KS(new[]{kl[0],kl[1] with{Period=kl[1].Period with{ClimateBasis=ClimateBasis.Site}}}),"reject mixed climate receipts");
        KH(()=>KS(new[]{kl[0],kl[1] with{Period=kl[1].Period with{Months=kl[1].Period.Months.Select((x,i)=>i==0?x with{HeatingDays=20}:x).ToArray()}}}),"reject unequal heating days without shared calendar authority");
        KH(()=>KS(new[]{kl[0],kl[1] with{Period=kl[1].Period with{HeatingFractionSourceClosed=false}}}),"reject unresolved heating fraction");
        KH(()=>KS(p:kp with{HeatingNetwork=h with{CircuitControlMode=H5056HeatingCircuitControlMode.Sliding}}),"reject unmaterialized sliding temperature route");
        KH(()=>KS(new[]{kl[0],kl[1] with{LocalAuxiliary=M(-1)}}),"reject negative local auxiliary receipt");
        KH(()=>KS(p:kp with{HeatingCircuit=kp.HeatingCircuit with{HeatRecipient=null}}),"reject missing physical heat recipient");
        Console.WriteLine($"REF9K JAN heating fuel={kr.HeatingFuel[0]:G17}; dhw fuel={kr.DhwFuel[0]:G17}; aux={kr.Auxiliary[0]:G17}; heb={kr.Heb[0]:G17}; annual heb={kr.AnnualHeb:G17}");
        Console.WriteLine($"REF9K FINAL {n}/18 PASS");
        if(!ref9l)return;
        n=0;
        void LC(bool v,string name){if(!v)throw new Exception(name);Console.WriteLine("PASS REF9L: "+name);n++;}
        void LH(Action f,string name){bool held=false;try{f();}catch(InvalidOperationException e){held=e.Message.StartsWith("REF9L-HOLD:")||e.Message.StartsWith("REF9K-HOLD:");}LC(held,name);}
        var zones=kl.Select(z=>new H5056SharedMonthlyDhwPreBalance.ZoneInput(z.Period.ZoneId,new UsageProfileId("WG_1_2"),z.GrossArea,z.ReferenceArea)).ToArray();
        H5056SharedMonthlyDhwPreBalance.Result Pre(H5056SharedMonthlyBuildingBalance.CommonPhysical? p=null,EawBuildingOwnershipView? o=null)=>H5056SharedMonthlyDhwPreBalance.Calculate(o??ownership,"B",p??kp,zones,days,100,24,20,jt.OutdoorCelsius);
        var pre=Pre();
        LC(pre.Topology.Generator.Id=="G"&&pre.Topology.Storage.Id=="S"&&pre.Transfer.Zones.Count==2,"one shared physical roster");
        LC(pre.Common.DistributionLosses.ToArray().SequenceEqual(kr.Components.DhwDiagnostics.DistributionLosses.ToArray()),"common DHW loss kernel reused");
        LC(Enumerable.Range(0,12).All(m=>Math.Abs(pre.Transfer.Zones.Sum(z=>z.RecoverableDhwLossesKilowattHours[m])-pre.Common.RecoverableLosses[m])<1e-8),"total recoverable DHW conserved");
        LC(Enumerable.Range(0,12).All(m=>Math.Abs(pre.Transfer.Zones.Single(z=>z.ZoneId==a).RecoverableDhwLossesKilowattHours[m]-pre.LocalEmission[a][m]-pre.Common.ConditionedStorageLosses[m])<1e-8),"tank recovery belongs to actual heat host");
        LC(Enumerable.Range(0,12).All(m=>Math.Abs(pre.Transfer.Zones.Single(z=>z.ZoneId==b).RecoverableDhwLossesKilowattHours[m]-pre.LocalEmission[b][m]-pre.Common.ConditionedDistributionLosses[m])<1e-8),"network recovery belongs to actual heat host");
        var shares=new[]{new H5056SharedMonthlyMaterialization.Share(a,0.2),new H5056SharedMonthlyMaterialization.Share(b,0.8)};
        var changed=Pre(kp with{DhwCircuit=kp.DhwCircuit with{Shares=shares}});
        LC(changed.Transfer.Zones.Zip(pre.Transfer.Zones).All(x=>x.First.RecoverableDhwLossesKilowattHours.ToArray().SequenceEqual(x.Second.RecoverableDhwLossesKilowattHours.ToArray())),"accounting shares cannot change thermal gains");
        LH(()=>Pre(kp with{DhwStorage=kp.DhwStorage with{HeatRecipient=null}}),"conditioned store requires a known thermal host");
        LH(()=>Pre(kp with{DhwNetwork=w with{BranchLengthMetres=1}}),"reject local branch disguised as shared network");
        LH(()=>Pre(o:ownership with{BuildingEquipment=equipment.Append(E("S2","Storage",EawTechnicalService.DomesticHotWater)).ToArray()}),"reject duplicated common tank");
        var locals=kl.Select(z=>z with{DhwEmission=pre.LocalEmission[z.Period.ZoneId],DhwDistribution=MonthlyValues<EnergyKWh>.Zero,RecoverableDhw=pre.LocalEmission[z.Period.ZoneId]}).ToArray();
        var post=KS(locals);
        H5056SharedMonthlyDhwPreBalance.VerifyFinal(pre,post);
        LC(true,"pre/post DHW heat and loss vectors match before HEB publication");
        LH(()=>H5056SharedMonthlyDhwPreBalance.VerifyFinal(pre,kr),"reject incompatible local emission handoff");
        var swapped=KS(locals,p:kp with{DhwCircuit=kp.DhwCircuit with{HeatRecipient=a}});
        LH(()=>H5056SharedMonthlyDhwPreBalance.VerifyFinal(pre,swapped),"reject changed physical heat recipient");
        Console.WriteLine($"REF9L COMPONENT FINAL {n}/12 PASS");
        n=0;
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        const string relative="validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-3.json";
        while(root is not null&&!File.Exists(Path.Combine(root.FullName,relative)))root=root.Parent;
        if(root is null)throw new FileNotFoundException(relative);
        var original=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root.FullName,relative)));
        var originalZone=original.UseZones.Single();
        // Split a real geometric fixture into two identical thermal zones. This is a new synthetic
        // integration example, not a normative fixture or a reference output.
        var project=original with{
            ProjectId=new ProjectId("REF9L-synthetic-two-zone"),
            UseZones=new[]{a,b}.Select(id=>originalZone with{Id=id,Name=id.Value,ConditionedGrossFloorAreaSquareMetres=originalZone.ConditionedGrossFloorAreaSquareMetres/2,ConditionedGrossVolumeCubicMetres=originalZone.ConditionedGrossVolumeCubicMetres/2}).ToArray(),
            OpaqueElements=new[]{a,b}.SelectMany(id=>original.OpaqueElements.Select(x=>x with{Id=new ElementId(id.Value+"-"+x.Id.Value),ZoneId=id,AreaSquareMetres=x.AreaSquareMetres/2})).ToArray(),
            TransparentElements=new[]{a,b}.SelectMany(id=>original.TransparentElements.Select(x=>x with{Id=new ElementId(id.Value+"-"+x.Id.Value),ZoneId=id,GrossAreaSquareMetres=x.GrossAreaSquareMetres/2})).ToArray(),
            AirTightnessDefinitions=original.AirTightnessDefinitions.Select(x=>x with{ZoneIds=new[]{a,b}}).ToArray(),
            VentilationDefinitions=original.VentilationDefinitions.Select(x=>x with{ZoneIds=new[]{a,b}}).ToArray(),
            ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
        var unconditioned=kp with{
            HeatingNetwork=h with{DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned},
            DhwNetwork=w with{DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned},
            HeatingCircuit=kp.HeatingCircuit with{Shares=new[]{new H5056SharedMonthlyMaterialization.Share(a,0.5),new H5056SharedMonthlyMaterialization.Share(b,0.5)},HeatRecipient=null},
            DhwCircuit=kp.DhwCircuit with{Shares=new[]{new H5056SharedMonthlyMaterialization.Share(a,0.5),new H5056SharedMonthlyMaterialization.Share(b,0.5)},HeatRecipient=null},
            DhwStorage=kp.DhwStorage with{Shares=new[]{new H5056SharedMonthlyMaterialization.Share(a,0.5),new H5056SharedMonthlyMaterialization.Share(b,0.5)},HeatRecipient=null}};
        var plan=new H5056SharedMonthlyPlan(ownership,"B",unconditioned,g,aux,new[]{new H5056SharedMonthlyPlan.ZoneEmission(a,emission),new H5056SharedMonthlyPlan.ZoneEmission(b,emission)},Enumerable.Repeat(100d,12).ToArray(),1.11,"explicit synthetic shared monthly plant");
        var request=new EawCalculationRequest(project,ClimateBasis.Reference,null,null,null,null,EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault)){SharedMonthlyPlan=plan};
        var run=new At2025EawCalculationOrchestrator().Calculate(request);
        if(run.Exception is not null||run.SharedMonthlyHeb is null){Console.WriteLine("REF9L E2E HOLD "+run.Stage+" "+run.Exception);foreach(var diag in run.Diagnostics)Console.WriteLine(diag);if(run.H5056HeatingPeriods is {} pp)foreach(var z in pp.Zones)Console.WriteLine(z.ZoneId.Value+" d="+string.Join(",",z.MonthlyHeatingDays??Array.Empty<double>())+" f="+string.Join(",",z.MonthlyHeatingFractions??Array.Empty<double>()));}
        else {
            LC(run.H5056DhwPreBalance?.Zones.Count==2&&run.MonthlyDemand?.Zones.Count==2&&run.H5056HeatingPeriods?.Zones.Count==2,"ordinary orchestrator prebalance -> B8110 -> period -> shared HEB");
            LC(run.H5056HeatingDhw is null&&run.H5050FinalEnergy is null&&!run.SharedMonthlyHeb.StatutoryAdmission,"no duplicate legacy or statutory posting");
            LC(run.SharedMonthlyHeb.Heb.ToArray().All(double.IsFinite)&&run.SharedMonthlyHeb.AnnualHeb>0,"finite HEB in all months");
            Console.WriteLine($"REF9L E2E ANNUAL HEB {run.SharedMonthlyHeb.AnnualHeb:G17}");
        }
        if(run.SharedMonthlyHeb is null)throw new Exception("REF9L E2E shared monthly HEB not reached");
        Console.WriteLine($"REF9L E2E FINAL {n}/3 PASS");
        workerTest?.Invoke(request,run);


    }
}
