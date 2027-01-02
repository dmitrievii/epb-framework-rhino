using HpNetwork = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Enums;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using System.Text.Json;
using System.Reflection;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using AirStandard=IVANCALC.Eaw.Normative.At2025.H5057_1;
using R=IVANCALC.Eaw.Orchestration.H505xMonthlyGeneratorRequests;
using ClimateBasis=IVANCALC.Eaw.Core.Model.ClimateBasis;
if(args.Length<2||args.Length>3||(args.Length==3&&args[2]!="--require-m01"))throw new ArgumentException("Expected repository root, output directory and optional --require-m01.");
Directory.CreateDirectory(args[1]);
foreach (var stamp in new[] {
    new DateTimeOffset(2024,3,1,0,0,0,TimeSpan.FromHours(1)),
    new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.FromHours(1)) })
{
    foreach (var meaning in new EpbWeatherTimestampMeaning?[] {
        EpbWeatherTimestampMeaning.IntervalEnd, EpbWeatherTimestampMeaning.HourNumberEnd,
        EpbWeatherTimestampMeaning.IntervalStart, EpbWeatherTimestampMeaning.IntervalMidpoint, null })
    {
        bool endLabel = meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd;
        int expectedMonth = endLabel ? stamp.AddDays(-1).Month : stamp.Month;
        if (EpbWeatherCalendar.AggregationMonth(stamp,meaning)!=expectedMonth ||
            EpbWeatherCalendar.AggregationMonth(stamp.AddHours(1),meaning)!=stamp.Month)
            throw new InvalidOperationException($"Weather month boundary mismatch at {stamp:O} for {meaning}");
    }
}
Console.WriteLine("PASS common weather month grouping across year-end and leap day");
// Table 3 and Tables 22–24 are independent characteristics of the same emitter.
// Monthly test boundary: 20 days x 10 h/day x 100 m², thermostatic valves and individual billing.
foreach (var (terminal, curve, expectedKwh) in new[] {
    (H5056EmitterType.FanCoil, 1.4, 27.5),
    (H5056EmitterType.RadiatorOrIndividualHeater, 1.3, 30.0),
    (H5056EmitterType.SurfaceHeating, 1.1, 35.0) })
{
    var specificLoss = H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(
        H5056RoomControlType.ThermostaticValves, terminal, H5056HeatingCostAccountingType.Individual);
    var monthlyLoss = H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(specificLoss,20,10,100);
    if (Math.Abs(monthlyLoss-expectedKwh)>1e-10 || !double.IsFinite(monthlyLoss) ||
        H5056HeatingDistributionCatalog.EmitterExponent(terminal)!=curve ||
        H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(specificLoss,0,10,100)!=0)
        throw new InvalidOperationException($"Emitter characteristic mismatch for {terminal}");
}
try
{
    H5056HeatingDistributionCatalog.EmitterExponent(H5056EmitterType.NotApplicable);
    throw new Exception("Missing physical emitter was assigned a heating curve");
}
catch (InvalidOperationException) { }
Console.WriteLine("PASS emitter curves and monthly emission losses, including zero days and absent emitter");
// The signed thermal balance is not a generator load. Apply the existing
// local heating-only transformation for every physical network and fraction.
foreach(var signed in new[]{-120d,0d,120d})
    foreach(var fraction in new[]{0d,.25,1d})
        if(H5056NormativeEquationKernel.HeatingPeriodServiceContribution(signed,fraction)!=Math.Max(0d,signed*fraction))
            throw new InvalidOperationException("Heating-only period contribution differs from validated local convention");
Console.WriteLine("PASS signed thermal boundary uses common heating-only period contribution");
var source=new EpbSourceReference("MASTER-F01-CONTROL","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture,Note:"Ordinary residential control, not M01.");
int checks=0;
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);checks++;Console.WriteLine("PASS "+label);}

 // Timebase-independent thermal energy boundary: independent hourly charges
 // and their monthly aggregate must reconcile without allocating solar heat
 // to a backup device or mistaking storage discharge for new generation.
 {
     var first=IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.BeforeFinalInventory(10,new[]{3d,7d},new[]{4d},1);
     var second=IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.BeforeFinalInventory(first,new[]{5d},new[]{6d,2d},2);
     var residual=IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.StorageResidual(10,new[]{3d,7d,5d},new[]{4d,6d,2d},3,second);
     Check(second==10&&residual==0,"common storage first law: interval and aggregate parity");
     Check(IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.PartitionCloses(15,new[]{12d,3d},1e-8)&&
         !IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.PartitionCloses(15,new[]{15d,3d},1e-8)&&
         !IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.PartitionCloses(15,new[]{16d,-1d},1e-8)&&
         !IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.WithinTolerance(double.NaN,1e-8),
         "common storage service partition rejects duplicate, negative and nonfinite energy");
 }

// Differential control: reproduce the exact pre-consolidation Eq.6/5/3/4/2
// sequence from integration/monthly 59d1a271 without changing its operands.
{
    var monthDays=new[]{31d,28d,31d,30d,31d,30d,31d,31d,30d,31d,30d,31d};
    var outdoor=new[]{-5d,-2d,3d,8d,13d,18d,24d,22d,15d,9d,3d,-2d};
    foreach(var (exponent,flowDesign,returnDesign) in new[]{(1.3,70d,55d),(1.1,35d,28d),(1.4,50d,40d)})
    foreach(var recovery in new[]{0d,120d})
    {
        for(int m=0;m<12;m++)
        {
            const double room=20, timeConstant=48, gains=250, conductance=400, design=-12;
            var limit=H5056NormativeEquationKernel.Eq6HeatingLimitTemperature(room,timeConstant,gains,recovery,conductance,monthDays[m]);
            var load=H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(limit,outdoor[m],design);
            var flow=H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load,exponent,flowDesign,room,room);
            var ret=H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load,exponent,returnDesign,room,room);
            var mean=H5056NormativeEquationKernel.Eq2MeanHeatingCircuitTemperature(flow,ret);
            var common=H5056PhysicalThermalOperation.ResolveSlidingCircuit(room,timeConstant,gains,recovery,
                conductance,monthDays[m],outdoor[m],design,exponent,flowDesign,returnDesign,room);
            Check(common.HeatingLimitCelsius==limit&&common.LoadFactor==load&&common.Flow==flow&&
                common.Return==ret&&common.Mean==mean,
                $"validated sliding circuit exact parity: exponent={exponent}, recovery={recovery}, month={m+1}");
        }
    }
}

// Compare every original Eq.67/68 section slot and combined Eq.66
// with identical materialized operands, including absent sections.
{
    var m=new H5056PhysicalThermalOperation.PipeTerm(21.3,.17,1.2);
    var s=new H5056PhysicalThermalOperation.PipeTerm(8.7,.35,1.1);
    var b=new H5056PhysicalThermalOperation.PipeTerm(57.6,.24,1.05);
    H5056PhysicalThermalOperation.PipeTerm absent=default;
    foreach(var (cm,cs,cb,um,us) in new[]{
        (m,s,b,absent,absent),(absent,absent,b,m,s),(m,absent,b,absent,s),
        (m,absent,absent,absent,absent),(absent,s,absent,absent,absent),
        (absent,absent,b,absent,absent),(absent,absent,absent,absent,absent)})
    foreach(var (dc,du) in new[]{(0d,0d),(0d,17.1),(12.3,25.8)})
    foreach(var days in new[]{0d,12.5,31d})
    {
        var qc=H5056NormativeEquationKernel.Eq67ConditionedHeatingPipeEquivalentPower(dc,
            cm.Length,cm.Conductance,cm.Correction,cs.Length,cs.Conductance,cs.Correction,cb.Length,cb.Conductance,cb.Correction);
        var qu=H5056NormativeEquationKernel.Eq68UnconditionedHeatingPipeEquivalentPower(du,
            um.Length,um.Conductance,um.Correction,us.Length,us.Conductance,us.Correction);
        var common=H5056PhysicalThermalOperation.ResolveHeatingPipeLoss(dc,du,cm,cs,cb,um,us,days,14.7);
        Check(common.ConditionedPower==qc&&common.UnconditionedPower==qu&&
            common.Conditioned==H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(qc,0,days,14.7)&&
            common.Total==H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(qc,qu,days,14.7),
            "validated heating pipe exact parity, conditioned/unconditioned section slots");
    }
}

void Hold(Action a,string label){bool rejected=false;try{a();}catch(InvalidOperationException){rejected=true;}Check(rejected,label);}
{
    var candidate=H5058ConditionalCoolingMonth.TryCreate(7,0,1200,100,20);
    Check(candidate is {SourceFraction:0,CandidateFraction:1,GeneratorUsefulKwh:1200,AvailableHours:100,NominalCapacityKw:20},
        "conditional cooling retains printed zero duration and physical capacity/availability");
    Check(H5058ConditionalCoolingMonth.TryCreate(7,.5,1200,100,20) is null&&
        H5058ConditionalCoolingMonth.TryCreate(7,0,0,100,20) is null&&
        H5058ConditionalCoolingMonth.TryCreate(7,0,2001,100,20) is null&&
        H5058ConditionalCoolingMonth.TryCreate(7,0,1200,0,20) is null,
        "conditional cooling does not replace active source periods, invent demand or exceed rated capacity");
}
{
    foreach(var (useful,emission,distribution,storage) in new[]{(100d,3d,7d,12d),(40d,1d,0d,0d),(0d,0d,0d,0d)})
    {
        var inlet=H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(useful,emission,distribution,storage,0,0);
        var generation=H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(inlet);
        var expected=H5056NormativeEquationKernel.Eq16MonthlyDhwHeatingEnergyDemand(useful,emission+distribution+storage+generation,0,0,0,0);
        var water=H5056PhysicalThermalOperation.ResolveDirectElectricDhw(useful,emission,distribution,storage);
        Check(water.Inlet==inlet&&water.GenerationLoss==generation&&water.Electricity==expected,
            "shared direct electric DHW Eq38/54/16 parity including zero service");
    }
    foreach(var solar in new[]{0d,20d,50d,122d,130d})
    {
        var expectedInlet=H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(100,3,7,12,solar,0,4,2);
        var expectedLoss=H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(expectedInlet);
        var expectedElectricity=H5056NormativeEquationKernel.Eq16MonthlyDhwHeatingEnergyDemand(100,22+expectedLoss,solar,0,4,2);
        var water=H5056PhysicalThermalOperation.ResolveDirectElectricDhw(100,3,7,12,4,2,solar);
        Check(Near(water.Inlet,expectedInlet)&&Near(water.GenerationLoss,expectedLoss)&&
            Near(water.Electricity,expectedElectricity)&&Near(water.Electricity,water.Inlet+water.GenerationLoss),
            "coupled solar and pump credit in direct electric DHW at zero/partial/full/excess service coverage "+solar);
    }
    var equipment=new H5056PhysicalThermalOperation.LocalHydronicDhwEquipment(120,96,21,24,20,
        1.5,20,0.5,1.2,1.3,70,55,0.5,0,10,0.1,1,0.54,60);
    var first=H5056PhysicalThermalOperation.ResolveLocalHydronicDhwMonth(equipment,1,31,5000,1000,3,72,0,-12,220);
    // Useful tap-water demand is delivered to the consumer, not a zone
    // heat gain. With fixed operating days, pipe and cylinder properties,
    // Eq28/34/35 and Eq21 recovery are unchanged when only Eq8 changes.
    var changed=H5056PhysicalThermalOperation.ResolveLocalHydronicDhwMonth(equipment with {DailyDhwWhPerSquareMetre=30},1,31,5000,1000,3,72,0,-12,220);
    var usefulDelta=(30d-21d)*120d*31d/1000d;
    var electricDelta=usefulDelta+H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(usefulDelta);
    Check(first.Load.RequiredHeating>0&&first.Load.HeatingHours==744&&
        Math.Abs(changed.Load.DirectElectricDhw-first.Load.DirectElectricDhw-electricDelta)<1e-8&&
        changed.Load.RequiredHeating==first.Load.RequiredHeating&&changed.BuildingHeatingNeed==first.BuildingHeatingNeed&&
        changed.Load.MeanCircuitCelsius==first.Load.MeanCircuitCelsius,
        "physical local service separates useful DHW demand from fixed recoverable equipment losses");
    // Perturb actual conditioned storage losses independently of useful draw.
    // These losses increase the electric DHW purchase and enter the zone
    // thermal balance exactly once through the recoverable DHW loss term.
    var storageChanged=H5056PhysicalThermalOperation.ResolveLocalHydronicDhwMonth(equipment with {DhwStorageStandbyKwhPerDay=2},1,31,5000,1000,3,72,0,-12,220);
    var storageDelta=H5056NormativeEquationKernel.Eq35MonthlyDhwStorageLoss(2,0.54,40,31)-
        H5056NormativeEquationKernel.Eq35MonthlyDhwStorageLoss(1,0.54,40,31);
    var storageElectricDelta=storageDelta+H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(storageDelta);
    Check(storageDelta>0&&Math.Abs(storageChanged.Load.DirectElectricDhw-first.Load.DirectElectricDhw-storageElectricDelta)<1e-8&&
        storageChanged.BuildingHeatingNeed<first.BuildingHeatingNeed&&storageChanged.Load.RequiredHeating<first.Load.RequiredHeating&&
        storageChanged.Load.MeanCircuitCelsius<first.Load.MeanCircuitCelsius&&storageChanged.Load.HeatingHours==first.Load.HeatingHours,
        "physical local service couples increased conditioned storage losses to building demand and circuit temperature");
}
{
    // Same physical inlet with independently declared calendar, emitter and pipe
    // ownership; neither CHP accounting nor a historical route is an input.
    foreach(var (days,total,conditioned) in new[]{(20d,30d,10d),(15d,40d,40d),(0d,0d,0d)})
    {
        var emission=H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(1.5,days,24,100);
        var recovery=H5056NormativeEquationKernel.Eq20RecoverableHeatingLosses(emission,conditioned,0);
        var eta=H5056NormativeEquationKernel.Eq17To18UtilizationFactor(H5056NormativeEquationKernel.Eq19HeatingGainLossRatio(1000,200,recovery,25,0,0),2);
        var expected=days>0?H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(1000,emission,total,0,0,0,eta,200,recovery,25):0;
        var physical=H5056PhysicalThermalOperation.ResolveHydronicHeatingService(1000,200,2,25,days,24,100,1.5,total,conditioned);
        Check(physical.Emission==emission&&physical.Recovery==recovery&&physical.RequiredHeat==expected,
            "canonical hydronic service inlet preserves Eq64/20/74 for "+days+" days");
    }
    Hold(()=>H5056PhysicalThermalOperation.ResolveHydronicHeatingService(1000,200,2,25,20,24,100,1.5,10,20),
        "canonical hydronic service rejects recovery exceeding physical distribution loss");
}
{
    var flow=Enumerable.Range(1,12).Select(m=>100d*m).ToArray();
    var hours=Enumerable.Repeat(8d,12).ToArray();
    var days=Enumerable.Repeat(20d,12).ToArray();
    var evaporative=new H5056HumidificationTable61Row(.2,.35,"independent Table 61 control");
    var energy=H5056HumidificationEnergy.Evaporative(300,flow,hours,days,evaporative);
    var expected=Enumerable.Range(0,12).Select(m=>H5056NormativeEquationKernel.Eq258EvaporativeHumidifierPumpEnergy(
        300,flow[m]/300,.2,hours[m],days[m],.35)).ToArray();
    Check(energy.ToArray().SequenceEqual(expected),"common H5056 humidification evaluates twelve physical operating months");
    var full=H5056HumidificationEnergy.Evaporative(300,Enumerable.Repeat(1200d,12).ToArray(),hours,days,evaporative);
    Check(full.ToArray().All(v=>v==energy[11]),"declared full-flow humidification policy uses the same physical operator");
    var steam=new H5056HumidificationTable62Row(1.16,H5056HumidificationFinalEnergyCarrier.Electricity,"independent Table 62 control");
    var useful=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>(double)m));
    Check(H5056HumidificationEnergy.Steam(useful,steam).ToArray().SequenceEqual(
        Enumerable.Range(0,12).Select(m=>H5056NormativeEquationKernel.SteamHumidificationFinalEnergy(useful[m],1.16))),
        "common H5056 steam service preserves the declared carrier conversion");
    Hold(()=>H5056HumidificationEnergy.Evaporative(300,new double[11],hours,days,evaporative),
        "common humidification rejects incomplete physical operating calendar");
    Hold(()=>H5056HumidificationEnergy.Evaporative(300,new[]{-1d}.Concat(flow.Skip(1)).ToArray(),hours,days,evaporative),
        "common humidification rejects negative airflow");
}

{
    // A non-absorption cooling result must not trigger a phantom second
    // heating pass. The common coupled executor owns the decision.
    var noAbsorption=new H5058CoolingResult(Array.Empty<H5058ZoneResult>(),
        Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),true,false);
    var replayCalls=0;
    var feedback=H5056AnnexBAbsorptionFeedbackCalculator.ExecuteCoupled(noAbsorption,extra=>
    {
        replayCalls++;
        throw new InvalidOperationException("unexpected heating replay");
    });
    Check(feedback is null&&replayCalls==0,"common Annex B physical executor skips absent absorption demand");
    MonthlyValues<EnergyKWh> UniformEnergy(double x)=>new(Enumerable.Repeat(x,12));
    var initialInlets=new H5056CoupledPlant.Inlets("source","source","tank",1,1,UniformEnergy(10),UniformEnergy(5));
    var increased=initialInlets with {Heating=UniformEnergy(115)};
    foreach(var count in new[]{1,36})
    {
        double L(double? declared,H5056PipeSection section,bool shared=false)=>H5056PhysicalPipeLengths.ResolveHeating(
            declared,80*count,count,H5056EmitterType.RadiatorOrIndividualHeater,section,shared);
        Check(Near(L(null,H5056PipeSection.Distribution),count*(7.5+.048*80))&&
            Near(L(null,H5056PipeSection.Riser),count*8)&&Near(L(null,H5056PipeSection.Branch),count*56)&&
            L(0,H5056PipeSection.Distribution)==0&&L(3,H5056PipeSection.Distribution)==3,
            "Table26 default geometry aggregated once; explicit zero and whole-circuit lengths retained");
        Check(L(null,H5056PipeSection.Distribution,true)==0&&L(null,H5056PipeSection.Riser,true)==0&&
            Near(L(null,H5056PipeSection.Branch,true),count*56),
            "section8.3 shared mains and risers owned by DHW; heating branches retained");
        Hold(()=>L(3,H5056PipeSection.Distribution,true),"reject duplicate ownership of a shared main");
    }
    foreach(var weight in new[]{1d,36d,2.4d})
    {
        var sharedWater=H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe)
            with {SystemUnitCount=1,DistributionLengthMetres=48,RiserLengthMetres=0,
                CirculationDistributionLengthMetres=null,CirculationRiserLengthMetres=12,BranchLengthMetres=7};
        var meanGeometry=H5056PhysicalPipeLengths.ResolveSharedDhw(sharedWater,80,weight);
        var buildingGeometry=H5056PhysicalPipeLengths.ResolveDhw(sharedWater,80*weight);
        Check(Near(meanGeometry.Distribution*weight,48)&&meanGeometry.Riser==0&&
            Near(meanGeometry.CirculationDistribution*weight,buildingGeometry.CirculationDistribution)&&
            Near(meanGeometry.CirculationRiser*weight,12)&&meanGeometry.Branch==7,
            "shared lengths allocated once while retaining local branches and explicit zero");
        Hold(()=>H5056PhysicalPipeLengths.ResolveSharedDhw(sharedWater with {SystemUnitCount=2},80,weight),
            "a second system multiplicity cannot be applied to an Annex D mean unit");
        var weighted=initialInlets with {UnitWeight=weight,IndependentWaterElectricity=UniformEnergy(5.025)};
        Check(weighted.BuildingHeating.ToArray().All(v=>Near(v,10*weight))&&
            weighted.BuildingDhw.ToArray().All(v=>Near(v,5*weight))&&
            weighted.BuildingWaterElectricity!.ToArray().All(v=>Near(v,5.025*weight))&&
            weighted.Heating[0]==10&&weighted.Dhw[0]==5&&weighted.CylinderCount==1,
            "Annex D graph inlet uses one physical energy weight, preserves intensive device identity "+weight);
    }
    foreach(var invalid in new[]{0d,-1d,double.NaN,double.PositiveInfinity})
        Hold(()=>{_= (initialInlets with {UnitWeight=invalid}).BuildingHeating;},
            "Annex D graph inlet rejects invalid aggregation factor");
    H5056AnnexBAbsorptionFeedbackCalculator.RequireSamePlant(initialInlets,increased,UniformEnergy(105));
    Check(true,"Annex B replay keeps reference tank and adds heat once");
    foreach(var broken in new[]{increased with {FixedHeatingOwner="foreign"},increased with {TankId="foreign"},
        increased with {Dhw=UniformEnergy(6)},increased with {Heating=UniformEnergy(220)},increased with {UnitWeight=2}})
        Hold(()=>H5056AnnexBAbsorptionFeedbackCalculator.RequireSamePlant(initialInlets,broken,UniformEnergy(105)),
            "Annex B rejects changed owners, changed water or repeated provision");
    var balance=H5056AnnexBAbsorptionFeedbackCalculator.ComputeMonthlyFeedback(100,10,14);
    Check(balance.HeatProvisionKilowattHours==105&&balance.IncrementalGenerationLossKilowattHours==4&&balance.AdjustedAbsorptionHeatKilowattHours==109,
        "common Annex B physical executor preserves provision and incremental loss");
    Hold(()=>H5056AnnexBAbsorptionFeedbackCalculator.ComputeMonthlyFeedback(100,10,9),
        "common Annex B physical executor rejects negative incremental generation loss");
}

// Reference equipment is constructed by one physical materializer, whether
// a local definition or a common building plant consumes the numerical row.
{
    const string referenceSource="independent reference materialization control";
    foreach(var temperatures in new[]{(55d,45d),(60d,35d),(40d,30d)})
    {
        var network=H5056SharedReferenceEquipment.MaterializeHeatingNetwork(temperatures.Item1,temperatures.Item2,
            H5056EmitterType.RadiatorOrIndividualHeater,referenceSource);
        var authored=H5056SharedReferenceEquipment.MaterializeHeatingAuthoring(temperatures.Item1,temperatures.Item2,referenceSource);
        var prior=new H5056HeatingDistributionAuthoringDefinition(H5056PipeLocation.Unconditioned,H5056PipeLocation.Conditioned,
            H5056PipeInsulationRatio.EqualDiameterPre2025,H5056PipeInsulationRatio.EqualDiameterPre2025,H5056PipeInsulationRatio.OneThird,
            true,true,true,SharedTwoPipeDistribution:false,SourceId:referenceSource,DesignFlowTemperatureCelsius:temperatures.Item1,
            DesignReturnTemperatureCelsius:temperatures.Item2);
        Check(authored==prior&&authored.Apply(network)==(network with{Source=network.Source+"; "+referenceSource}),
            "reference network authoring and numerical rows agree "+temperatures);
    }
    foreach(var preset in H5056DhwLossCatalog.RegisteredPresets)
    {
        var dhw=H5056DhwLossCatalog.Resolve(preset);
        var expected=dhw with {FittingType=H5056DhwFittingType.TwoHandle,DistributionLocation=H5056PipeLocation.Unconditioned,
            RiserLocation=H5056PipeLocation.Conditioned,DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,
            RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,DistributionFittingsInsulated=true,RiserFittingsInsulated=true,
            HasCirculation=dhw.HasCirculation,BranchMaterial=H5056DhwBranchMaterial.Plastic,StorageType=H5056DhwStorageType.IndirectPost1994,
            StorageHasElectricImmersionHeater=false,StorageHasSolarRegister=false,StorageConnectionsInsulated=true,
            StorageLocation=H5056PipeLocation.Unconditioned,SystemUnitCount=1,GrossFloorAreaPerSystemSquareMetres=null,
            DistributionAndRiserApplicable=true,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source=referenceSource};
        Check(H5056SharedReferenceEquipment.MaterializeLocalStoredDhw(dhw,dhw.SingleFamilyHouse,dhw.HasCirculation,referenceSource)==expected,
            "reference DHW physical projection retains qualified typed characteristics "+preset);
    }
}

bool Near(double a,double b)=>Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
// Analytical full-load CHP + residual backup, independent of validation cases.
var priorityChp=new H5056ChpPhysicalDispatch.Equipment("CONTROL-CHP","Declared engineering control",5,
    new H5056ChpEfficiencyPoint(.8,.3,.5),null,1.1,0,.1);
var priorityBackup=new H5056ChpPhysicalDispatch.BackupEquipment("CONTROL-BOILER","Declared backup control",10,1.1,.95,.98,.01,20,.05);
var priorityHeat=H5056ChpPhysicalDispatch.DispatchPriorityHeating(priorityChp,priorityBackup,false,1,80,10,50);
Check(Near(priorityHeat.Chp.HeatingKilowattHours,50)&&Near(priorityHeat.BackupHeat,30)&&
    Near(priorityHeat.BackupRuntimeHours,3)&&Near(priorityHeat.UnservedHeat,0)&&
    Near(priorityHeat.Chp.FuelHhvKilowattHours,110)&&Near(priorityHeat.Chp.GrossElectricityKilowattHours,30)&&
    Near(priorityHeat.Chp.AuxiliaryKilowattHours,1)&&Near(priorityHeat.BackupAuxiliary,.15),
    "canonical CHP-priority generator covers heat, fuel, co-product and auxiliary from physical ratings");
var priorityShort=H5056ChpPhysicalDispatch.DispatchPriorityHeating(priorityChp,priorityBackup,false,1,180,10,50);
Check(Near(priorityShort.UnservedHeat,30)&&Near(priorityShort.BackupHeat,100)&&Near(priorityShort.HeatBalanceResidual,0),
    "canonical CHP-priority generator retains capacity shortfall");
Hold(()=>H5056ChpPhysicalDispatch.DispatchPriorityHeating(priorityChp,priorityBackup with{OwnerId=priorityChp.GeneratorId},false,1,80,10,50),
    "canonical CHP-priority generator rejects competing physical identity");
var annualChpLoads=Enumerable.Range(1,12)
    .Select(m=>new H5056ChpPhysicalDispatch.HeatingLoad(m,m%2==0?80:0,10,50)).ToArray();
var annualChp=H5056ChpPhysicalDispatch.DispatchHeatingYear(priorityChp,priorityBackup,false,annualChpLoads,CancellationToken.None);
Check(annualChp.SequenceEqual(annualChpLoads.Select(m=>H5056ChpPhysicalDispatch.DispatchPriorityHeating(
    priorityChp,priorityBackup,false,m.MonthNumber,m.RequiredHeat,m.HeatingHours,m.MeanCircuitCelsius)))&&
    Near(annualChp.Sum(m=>m.Chp.FuelHhvKilowattHours),660)&&Near(annualChp.Sum(m=>m.BackupHeat),180),
    "canonical CHP annual state uses the identical independent monthly dispatch and zero-load behaviour");
Hold(()=>H5056ChpPhysicalDispatch.DispatchHeatingYear(priorityChp,priorityBackup,false,
    annualChpLoads.Reverse().ToArray(),CancellationToken.None),"canonical CHP annual state rejects reordered inlets");
Hold(()=>H5056ChpPhysicalDispatch.DispatchHeatingYear(priorityChp,priorityBackup,false,
    annualChpLoads.Take(11).ToArray(),CancellationToken.None),"canonical CHP annual state rejects incomplete inlets");
// P04–P08: analytic controls use authored equipment inputs only, not
// a validation-case carrier target.
{
    var policy=H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration;
    var p04p08HpServices=new H5056PhysicalHeatPumpServices("P05-COMPRESSOR",
        H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir){RuntimePolicy=policy};
    // RH: 12 kWh / 2 kW, TW: 9 kWh / 3 kW. One twelve-hour
    // compressor has .75 common modulation, not two independent full calendars.
    var joint=H5056HeatPumpRuntimeCalculator.ResolveJoint(12,2,8,9,3,12,policy);
    var common=p04p08HpServices.ResolveSharedRuntime(6,3,12);
    Check(joint.Heating is not null&&joint.Dhw is not null&&Near(common.Degree,.75)&&
        Near(joint.Heating.RuntimeHours,8)&&Near(joint.Dhw.RuntimeHours,4)&&
        Near(joint.Heating.ModulationDegree,joint.Dhw.ModulationDegree)&&
        Near(joint.Heating.ModulationDegree,common.Degree)&&
        Near(joint.TotalRuntimeHours,12)&&Near(joint.CommonLoadFactor,1)&&
        Near(2*joint.Heating.RuntimeHours*common.Degree,12)&&
        Near(3*joint.Dhw.RuntimeHours*common.Degree,9)&&!joint.Heating.SourceClosed&&!joint.Dhw.SourceClosed,
        "P05 shared modulating compressor uses one degree, actual runtime and two conserved heat deliveries");
    var p04p08Stopped=H5056HeatPumpRuntimeCalculator.ResolveJoint(0,0,0,0,0,12,policy);
    Check(p04p08Stopped.Heating is null&&p04p08Stopped.Dhw is null&&p04p08Stopped.TotalRuntimeHours==0,
        "P05 absent loads do not fabricate runtime");
    Hold(()=>H5056HeatPumpRuntimeCalculator.ResolveJoint(20,2,12,9,3,12,policy),
        "P05 shared capacity exhaustion rejects rather than clipping");
    var shortHeat=H5056HeatPumpRuntimeCalculator.ResolveJoint(8,2,6,3,3,20,policy);
    Check(shortHeat.Heating is not null&&shortHeat.Dhw is not null&&
        Near(shortHeat.Heating.ModulationDegree,2d/3)&&Near(shortHeat.Dhw.ModulationDegree,2d/3)&&
        Near(shortHeat.Heating.RuntimeHours,6)&&Near(shortHeat.Dhw.RuntimeHours,1.5)&&
        Near(shortHeat.TotalRuntimeHours,7.5),
        "P05 tighter heating subcalendar governs common modulation without artificial capacity hold");
    var heatingOnly=H5056HeatPumpRuntimeCalculator.ResolveJoint(8,2,6,0,0,20,policy);
    Check(heatingOnly.Heating==H5056HeatPumpRuntimeCalculator.Resolve(8,2,6,policy)&&heatingOnly.Dhw is null,
        "P05 single service retains independently qualified duty when its calendar is shorter");
    Hold(()=>H5056HeatPumpRuntimeCalculator.ResolveJoint(14,2,6,3,3,20,policy),
        "P05 true heating subcalendar overload remains blocked");
    var fixedJoint=H5056HeatPumpRuntimeCalculator.ResolveJoint(12,2,8,9,3,12,
        H5056HeatPumpRuntimePolicy.SourceExactNonModulating);
    Check(Near(fixedJoint.TotalRuntimeHours,9)&&Near(fixedJoint.CommonLoadFactor,.75),
        "P05 source-exact nonmodulating schedule retains its original interval boundary");
    // Differential probe: reproduce the pre-consolidation independent service
    // runtime operands on identical authored interval inputs. Diagnostic only;
    // no historical result is consumed by production.
    foreach(var input in new[]{(H:12d,PH:2d,HH:8d,W:9d,PW:3d,WH:12d),
        (H:8d,PH:2d,HH:6d,W:3d,PW:3d,WH:20d)})
    {
        var oldH=H5056HeatPumpRuntimeCalculator.Resolve(input.H,input.PH,input.HH,policy);
        var oldW=H5056HeatPumpRuntimeCalculator.Resolve(input.W,input.PW,input.WH,policy);
        var current=H5056HeatPumpRuntimeCalculator.ResolveJoint(input.H,input.PH,input.HH,input.W,input.PW,input.WH,policy);
        var newH=current.Heating!;
        var newW=current.Dhw!;
        // Pre-consolidation joint load factor uses summed independent runtime.
        // Overbooked legacy intervals are explicitly marked, not evaluated
        // through Table 44 outside its admissible occupancy domain.
        var oldOccupancy=(oldH.RuntimeHours+oldW.RuntimeHours)/input.WH;
        var newOccupancy=current.CommonLoadFactor;
        foreach(var sourceCelsius in new[]{-5d,0d,10d})
        {
            var oldEH=H5056HeatPumpIntervalEquations.CalculateEnergy(input.H,.36,40,sourceCelsius,1,oldH.ModulationFactor).DriveEnergyKilowattHours;
            var newEH=H5056HeatPumpIntervalEquations.CalculateEnergy(input.H,.36,40,sourceCelsius,1,newH.ModulationFactor).DriveEnergyKilowattHours;
            var oldEW=H5056HeatPumpIntervalEquations.CalculateEnergy(input.W,.36,60,sourceCelsius,1,oldW.ModulationFactor).DriveEnergyKilowattHours;
            var newEW=H5056HeatPumpIntervalEquations.CalculateEnergy(input.W,.36,60,sourceCelsius,1,newW.ModulationFactor).DriveEnergyKilowattHours;
            Console.WriteLine("HP_RUNTIME_DIFFERENTIAL "+System.Text.Json.JsonSerializer.Serialize(new {
                Input=new {input.H,input.PH,input.HH,input.W,input.PW,input.WH},sourceCelsius,HeatingSink=40,DhwSink=60,Quality=.36,PartLoad=1,
                OldHeating=oldH,OldDhw=oldW,NewHeating=newH,NewDhw=newW,
                OldHeatingDrive=oldEH,NewHeatingDrive=newEH,OldDhwDrive=oldEW,NewDhwDrive=newEW}));
            foreach(var largeArea in new[]{false,true})
            foreach(var storageLitres in new[]{0d,200d})
            {
                var nominalKw=3d;
                double? oldPartLoad=oldOccupancy<=1
                    ? H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeArea,oldOccupancy,storageLitres,nominalKw):null;
                var newPartLoad=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeArea,newOccupancy,storageLitres,nominalKw);
                var newEnergyH=H5056HeatPumpIntervalEquations.CalculateEnergy(input.H,.36,40,sourceCelsius,newPartLoad,newH.ModulationFactor);
                var newEnergyW=H5056HeatPumpIntervalEquations.CalculateEnergy(input.W,.36,60,sourceCelsius,newPartLoad,newW.ModulationFactor);
                double? oldDriveH=oldPartLoad is double oph?H5056HeatPumpIntervalEquations.CalculateEnergy(input.H,.36,40,sourceCelsius,oph,oldH.ModulationFactor).DriveEnergyKilowattHours:null;
                double? oldDriveW=oldPartLoad is double opw?H5056HeatPumpIntervalEquations.CalculateEnergy(input.W,.36,60,sourceCelsius,opw,oldW.ModulationFactor).DriveEnergyKilowattHours:null;
                Console.WriteLine("HP_TABLE44_DIFFERENTIAL "+System.Text.Json.JsonSerializer.Serialize(new {
                    Input=new {input.H,input.PH,input.HH,input.W,input.PW,input.WH},
                    sourceCelsius,HeatingSink=40,DhwSink=60,Quality=.36,largeArea,storageLitres,nominalKw,
                    OldOccupancy=oldOccupancy,NewOccupancy=newOccupancy,OldCalendarAdmissible=oldOccupancy<=1,
                    OldPartLoad=oldPartLoad,NewPartLoad=newPartLoad,OldDriveH=oldDriveH,OldDriveW=oldDriveW,
                    NewDriveH=newEnergyH.DriveEnergyKilowattHours,NewDriveW=newEnergyW.DriveEnergyKilowattHours,
                    OldHeatingRuntime=oldH.RuntimeHours,NewHeatingRuntime=newH.RuntimeHours,
                    OldDhwRuntime=oldW.RuntimeHours,NewDhwRuntime=newW.RuntimeHours,
                    AuxiliaryEnergyDeltaPerKw=newH.RuntimeHours+newW.RuntimeHours-oldH.RuntimeHours-oldW.RuntimeHours}));
                Check(Near(newEnergyH.DriveEnergyKilowattHours+newEnergyH.EnvironmentalHeatKilowattHours,input.H)&&
                    Near(newEnergyW.DriveEnergyKilowattHours+newEnergyW.EnvironmentalHeatKilowattHours,input.W),
                    "HP Table44 differential conserves both service energy balances");
            }
            Check(double.IsFinite(oldEH)&&double.IsFinite(newEH)&&double.IsFinite(oldEW)&&double.IsFinite(newEW)&&
                Near(input.PH*newH.RuntimeHours*newH.ModulationDegree,input.H)&&
                Near(input.PW*newW.RuntimeHours*newW.ModulationDegree,input.W)&&
                current.TotalRuntimeHours<=input.WH+1e-8,
                "HP differential identical inputs preserve heat and canonical calendar");
        }
    }
    var classes=new Dictionary<int,double>{{-5,1},{0,1},{5,1}};
    var inclusive=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(classes,20,0);
    var graph=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(classes,20,0,t=>t>0);
    Check(Near(inclusive.TotalHeatingDegreeDays,60)&&Near(inclusive.HeatPumpHeatingDegreeDays,35)&&
        Near(graph.TotalHeatingDegreeDays,60)&&Near(graph.HeatPumpHeatingDegreeDays,15)&&
        Near(graph.AdditionalGeneratorHeatingDegreeDays,45)&&Near(graph.HeatPumpShare,.25)&&
        Near(graph.HeatPumpShare+graph.AdditionalGeneratorShare,1)&&!graph.SourceClosed,
        "P06 graph-owned exact bivalence class controls both complementary HGT shares");

    var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
    var available=days.Select((d,m)=>m==0?0:d).ToArray();
    var nightDays=new double[12];nightDays[6]=4;
    var night=AirStandard.H5057NightCalendarBoundary.ResolveDeclaredOperation(nightDays,available,days,8,2);
    Check(night.DailyHours==8&&night.AirChangesPerHour==2&&Near(nightDays[6]*night.DailyHours*night.AirChangesPerHour,64),
        "P04 fan night runtime and air-change margin use one declared calendar");
    Hold(()=>AirStandard.H5057NightCalendarBoundary.ResolveDeclaredOperation(nightDays,available,days,null,2),
        "P04 positive night calendar without duty cannot silently become zero");
    Hold(()=>AirStandard.H5057NightCalendarBoundary.ResolveDeclaredOperation(nightDays,available,days,8,null),
        "P04 positive night calendar without air change cannot silently become zero");
    var conflicting=(double[])nightDays.Clone();conflicting[0]=1;
    Hold(()=>AirStandard.H5057NightCalendarBoundary.ResolveDeclaredOperation(conflicting,available,days,8,2),
        "P04 night ventilation cannot overlap a fully heated month");
    var off=AirStandard.H5057NightCalendarBoundary.ResolveDeclaredOperation(new double[12],available,days,null,null);
    Check(off.DailyHours==0&&off.AirChangesPerHour==0,
        "P04 explicitly absent night operation needs no artificial rating");

    // Explicit partial-load characteristics only. These are engineering test
    // inputs, not invented Table68 fuel-cell coefficients.
    var mixedEquipment=priorityChp with {Half=new H5056ChpEfficiencyPoint(.75,.25,.5),StandbyFuelKilowatts=.1};
    var declaredSchedule=new H5056ChpPhysicalDispatch.Schedule(12,4,4,2,20,10,0);
    var mixedChp=H5056ChpPhysicalDispatch.Calculate(mixedEquipment,declaredSchedule);
    Check(Near(mixedChp.HeatingKilowattHours,20)&&Near(mixedChp.DhwKilowattHours,10)&&
        Near(mixedChp.FuelHhvKilowattHours,66.2)&&Near(mixedChp.GrossElectricityKilowattHours,17)&&
        Near(mixedChp.AuxiliaryKilowattHours,.8)&&Near(mixedChp.BalanceResidual,0)&&!mixedChp.StatutoryAdmission,
        "P07 CHP declared full, half and standby operation closes both thermal services and the coproduct");
    var controller = new H5056ChpPhysicalDispatch.HeatLed(mixedEquipment,"Z1",200,8)
        {UseDeclaredTwoPointControl=true};
    foreach(var (load,expectedHours,expectedElectric) in new[]{
        (0d,0d,0d),(10d,4d,5d),(20d,8d,10d),(30d,8d,17d),(40d,8d,24d),(50d,8d,24d)})
    {
        var row = controller.Dispatch(.75*load,.25*load,1);
        Check(Near(row.OperatingHours,expectedHours) && Near(row.GrossElectricityKilowattHours,expectedElectric) &&
            Near(row.HeatingKilowattHours,.75*Math.Min(40,load)) && Near(row.DhwKilowattHours,.25*Math.Min(40,load)) &&
            Near(row.BalanceResidual,0) && Near(row.AuxiliaryKilowattHours,.1*expectedHours),
            "declared CHP two-point duty and independent carrier balance "+load);
    }
    Hold(()=>(controller with {Unit=priorityChp}).Dispatch(20,0,1),"two-point CHP requires half-load data");
    Hold(()=>H5056ChpPhysicalDispatch.Calculate(priorityChp,declaredSchedule),
        "P07 missing half-load characteristics remain blocked");
}
// Explicit graph class ownership can differ from the legacy inclusive
// equality convention. Both dispatch and its balance must honor that owner.
var graphJointMethod=typeof(H5056BivalentJointDiagnostic).GetMethod("CalculateClasses",
    BindingFlags.Static|BindingFlags.NonPublic)??throw new InvalidOperationException("Missing joint class kernel");
var graphJointCalendar=new Dictionary<(int Daily,int Hourly),int>{{(0,0),24},{(5,5),24}};
var graphJointDays=new Dictionary<int,double>{{0,1},{5,1}};
var graphJointHours=new Dictionary<int,double>{{0,24},{5,24}};
var graphJoint=(IReadOnlyList<H5056BivalentJointCell>)graphJointMethod.Invoke(null,new object?[]{
    1,graphJointCalendar,graphJointDays,graphJointHours,35d,0d,35d,55d,20d,.4d,10d,200d,0d,2d,24d,
    H5056BivalenceClassOwner.HeatPump,
    null,(Func<int,bool>)(temperature=>temperature>0)})!;
Check(Near(graphJoint.Sum(m=>m.HeatingHeat),15)&&graphJoint.Where(m=>m.DailyClass==0).All(m=>Near(m.HeatingHeat,0)),
    "joint bivalent physical class selector owns dispatch and heat-balance numerator");
var noStandby=H5056PhysicalThermalOperation.BoilerLoss(true,10,10,.3,3,7,1.1,.95,.98,.01);
Check(noStandby.Standby==0&&Near(noStandby.Total,H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(10,10,.3,1.1,.95,.98,.01)),
    "modulating boiler posts principal conversion loss once");
var fixedBoiler=H5056PhysicalThermalOperation.BoilerLoss(false,10,10,.3,3,7,1.1,.95,0,.01);
Check(Near(fixedBoiler.Operating,H5056NormativeEquationKernel.Eq77HeatingBoilerOperatingLoss(10,1.1,.95,3))&&
    Near(fixedBoiler.Standby,H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(10,.01,7)),
    "nonmodulating boiler retains separate operating and standby components");
// Common thermal storage loss: 45 K test delta, 2 kWh/day, 1 W/K connections.
var tankHeating=H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.Heating,2,1,65,20,10,true);
var tankDhw=H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.DomesticHotWater,2,1,65,20,30,false);
Check(Near(tankHeating.Total,30.8)&&Near(tankHeating.Conditioned,30.8)&&tankHeating.Unconditioned==0&&
    Near(tankDhw.Total,92.4)&&Near(tankDhw.Unconditioned,92.4)&&tankDhw.Conditioned==0,
    "common storage physical loss preserves service calendar and thermal recipient");
Check(H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.DomesticHotWater,2,1,15,20,30,true).Total==0,
    "DHW retains nonnegative temperature difference convention");
var combinedElectric=H5050OnSiteElectricitySemantics.AllocateMonth(6,4,5);
Check(Near(combinedElectric.DirectUseKilowattHours,6)&&Near(combinedElectric.ExportKilowattHours,3)&&
    !combinedElectric.ComponentExportAttributionSourceClosed,
    "mixed CHP/PV electricity closes aggregate balance without invented technology export attribution");
var storageControl=new H5050PhysicalElectricalOperation.Storage(10,4,3,.8,.75);
var charged=H5050PhysicalElectricalOperation.Dispatch(2,8,1,storageControl);
Check(Near(charged.Direct,2)&&Near(charged.Charge,4)&&Near(charged.ClosingSoc,4.2)&&
    Near(charged.Loss,.8)&&Near(charged.Export,2)&&charged.Import==0&&charged.Discharge==0,
    "chronological common electrical operator surplus-only charging with conversion loss");
var discharged=H5050PhysicalElectricalOperation.Dispatch(5,1,charged.ClosingSoc,storageControl);
Check(Near(discharged.Discharge,3)&&Near(discharged.ClosingSoc,.2)&&Near(discharged.Loss,1)&&
    Near(discharged.Import,1)&&discharged.Export==0&&discharged.Charge==0,
    "common electrical operator bounded discharge and closing SOC");
var emptyBus=H5050PhysicalElectricalOperation.Dispatch(5,1,0,null);
Check(Near(emptyBus.Import,4)&&emptyBus.Charge==0&&emptyBus.Discharge==0&&emptyBus.ClosingSoc==0,
    "storage-free electrical bus shares direct allocation");
// Unified Eq17-19/Eq74/127 service inlet with independently supplied recovery.
var coupledHeat=H5056PhysicalThermalOperation.ResolveHeatingService(new(100,50,2,10,15,5,10,5,5,30,20,10,DirectAirSupply:5));
Check(Near(coupledHeat.Gamma,1)&&Near(coupledHeat.Utilization,2d/3)&&Near(coupledHeat.RequiredHeat,65+10d/3),
    "canonical combined heating inlet includes static, storage, air and solar service terms once");
var evidenceProbe=new H5056RuntimeSourceEvidence("test",false,new H5056ComponentSourceReceipt[]{
    new("Distribution",true,true,false,"test"),new("Storage",null,true,true,"optional"),
    new("Generation",false,true,true,"failed"),new("Auxiliary",null,true,false,"absent")});
Check(H5050HeatingSourceAdmission.ComponentHolds(evidenceProbe).SequenceEqual(new[]{"Generation=OPEN","Auxiliary=MISSING"})&&
    H5050HeatingSourceAdmission.ComponentHolds(null).Contains("MISSING")&&
    H5050HeatingSourceAdmission.ComponentHolds(evidenceProbe with{ValidationOnly=true}).Contains("VALIDATION_ONLY")&&
    H5050HeatingSourceAdmission.ComponentHolds(evidenceProbe with{Components=evidenceProbe.Components.Concat(evidenceProbe.Components).ToArray()}).Contains("DUPLICATE_COMPONENT"),
    "national component admission distinguishes optional absence, missing evidence and failed observations");
var coupledServices=H5056PhysicalThermalOperation.ResolveServices(
    new(100,50,2,10,15,5,10,5,5,30,20,10,DirectAirSupply:5),new(50,2,3,5,10,2,4),true);
Check(coupledServices.Heating==coupledHeat&&Near(coupledServices.RequiredWater,47),
    "coupled service balance counts cylinder loss, solar and each auxiliary credit once");
Hold(()=>H5056PhysicalThermalOperation.ResolveServices(new(100,0,2,0,0,0,0,0),new(5,0,0,0,6),true),
    "excess solar water withdrawal cannot become space heat");
Hold(()=>H5056PhysicalThermalOperation.ResolveServices(new(100,0,2,0,0,0,0,0,SolarYield:110),new(20,0,0,0),true),
    "excess solar space heating withdrawal cannot become water heat");
var coupledSurplus=H5056PhysicalThermalOperation.ResolveHeatingService(new(100,0,2,0,0,0,0,0,SolarYield:120));
Check(coupledSurplus.RequiredHeat==0,"canonical heating service clamps surplus rather than dispatching negative load");
var coupledZero=H5056PhysicalThermalOperation.ResolveHeatingService(new(0,10,2,0,0,0,0,0));
Check(double.IsPositiveInfinity(coupledZero.Gamma)&&coupledZero.Utilization==0&&coupledZero.RequiredHeat==0,
    "canonical heating service preserves existing zero-transfer limit");
var n=2;var profile="WG_1_2";
var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0);
new ClimateComponent().TestSolve(climateDa);var climate=climateDa.Data[0]!;
    var ids=Enumerable.Range(1,n).Select(i=>$"Z{i}").ToArray();
    string Bid(string id)=>profile=="SEPARATE_BUILDINGS"?"B-"+id:"B";
    string Sid(string id)=>profile=="SEPARATE_BUILDINGS"?"S-"+id:"S";
    var building=new BuildingModelSnapshot{ModelId=$"CLEAN-{profile}-{n}",GroundElevationM=0,IsValid=true,
      Buildings=ids.GroupBy(Bid).Select(g=>new BuildingRecord{BuildingId=g.Key,GeometryRevision="G-"+g.Key,VolumeM3=g.Count()*300,ZoneIds=g.ToArray()}).ToArray(),
      Storeys=ids.GroupBy(Sid).Select(g=>new StoreyRecord{StoreyId=g.Key,BuildingId=Bid(g.First()),LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=g.ToArray()}).ToArray(),
      Zones=ids.Select((id,i)=>new ZoneRecord{ZoneId=id,BuildingId=Bid(id),StoreyId=Sid(id),GeometryRevision="ZG-"+id,LevelIndex=0,ComponentIndex=i,ExternalKey=id,VolumeM3=300,FloorAreaM2=100}).ToArray(),
      Boundaries=ids.Select(id=>new BoundaryRecord{BoundaryId="EXT-"+id,BuildingId=Bid(id),StoreyId=Sid(id),ZoneId=id,GeometryRevision="EXT-G-"+id,Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray(),
      SurfaceElements=Array.Empty<SurfaceElementRecord>(),Openings=Array.Empty<OpeningRecord>(),Validation=Array.Empty<ValidationMessage>()};
    var construction=BuildConstruction(building,source);
    var manager=new ZoneManagerComponent();
    EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,building);manager.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
    var plan=Solve();
    if(profile!="UNTOUCHED"&&profile!="SEPARATE_BUILDINGS"){
      void Edit(string name,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,args);
      Edit("ActivateSet","Default");Edit("SetProfile","WG_1_2");Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Cooling","NOT_INSTALLED");if(profile!="WG_1_2")Edit("SetSystemService","Heating",profile);plan=Solve();
    }

Check(!plan.IsPlaceholder,"ordinary Zone Manager control");
var modelDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,plan);
new EpbModelComponent().TestSolve(modelDa);
var model=modelDa.Data.GetValueOrDefault(0) as EawModelGoo??throw new InvalidOperationException("ordinary EPB Model control missing");
var disabled=new GH_TestDataAccess().WithInput(0,model).WithInput(1,false).WithInput(2,"MONTHLY");
new EawCalculateCompleteComponent().TestSolve(disabled);
var stopped=(disabled.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
Check(stopped is {Status:"NotRun",IsComplete:false,SixStateProduction:null},"Run=false publishes no state");
var calc=new GH_TestDataAccess().WithInput(0,model).WithInput(1,true).WithInput(2,"MONTHLY");
new EawCalculateCompleteComponent().TestSolve(calc);
var data=(calc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data??throw new InvalidOperationException("ordinary Calculate result missing");
{
    var curve=new EawResolvedHourlyHeatingCircuit(20,-10,15,55,40,1.3,25,10,"cross-method operator control");
    foreach(var outside in new[]{-20d,-10,0,15,25})
    {
        var hourly=HourlyHeatingCircuitRuntime.Evaluate(curve,outside,4,.5);
        var loadRatio=Math.Clamp((15-outside)/25,0,1);
        Check(Near(hourly.EmitterSupplyTemperatureCelsius,20+35*Math.Pow(loadRatio,1/1.3))&&
            Near(hourly.EmitterReturnTemperatureCelsius,20+20*Math.Pow(loadRatio,1/1.3))&&
            Near(hourly.IdealZoneHeatingDemandKilowattHours,2)&&
            Near(hourly.GeneratorHeatingRequestKilowattHours,2+hourly.NonRecoverableDistributionLossKilowattHours),
            "common heating curve and half-hour energy "+outside);
    }
    Hold(()=>CanonicalEquipment.ResolvePhysicalValue("supply",40,55),"divergent circuit authority rejected");
    Check(CanonicalEquipment.ResolvePhysicalValue("supply",null,55)==55&&
        CanonicalEquipment.ResolvePhysicalValue("supply",null,null)==null,"no invented physical default");
    EawGeneratorDispatch.RequireMachineRoster(new[]{"primary","backup"},new[]{"backup","primary"});
    Hold(()=>EawGeneratorDispatch.RequireMachineRoster(new[]{"primary","backup"},new[]{"primary","primary"}),
        "two control positions cannot reference the same physical unit");
    Hold(()=>EawGeneratorDispatch.RequireMachineRoster(new[]{"primary","backup"},new[]{"primary"}),
        "uncontrolled secondary owner rejected");
    Hold(()=>new EawGeneratorDispatch.ServiceBalance(10,9,0).Verify(1e-8),"unserved service cannot be hidden");
    Hold(()=>new EawGeneratorDispatch.ServiceBalance(10,11,0).Verify(1e-8),"overdelivery cannot cancel another service");
    Hold(()=>data.EnergySeries(EawEnergyBasis.HourlyGroup),"monthly receipt cannot impersonate accepted hours");
}
var receipt=data.SixStateProduction??throw new InvalidOperationException("six-state result missing");
Check(receipt.AllSixPublished,"ordinary control publishes six independent state keys");
Check(receipt.States.Select(x=>x.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>()),"exact scenario roster");
var report=H5050ProductionReporting.Build(data)??throw new InvalidOperationException("six-state report missing");
double maxResidual=0;
foreach(var s in receipt.States)
{
    var e=s.PublishedEnergy!;
    Check(e.Scenario==s.Scenario&&s.MonthlyResultAdmitted,"correct state energy "+s.Scenario);
    Check(e.HeatingEnergyDemand.ToArray().Length==12&&e.FinalEnergyDemand.ToArray().All(v=>double.IsFinite(v)&&v>=0),"finite monthly output "+s.Scenario);
    Check(e.HeatingEnergyDemand.AnnualSum>0,"positive annual heating "+s.Scenario);
    Check(!e.Ledger.Flows.Any(f=>f.IsExport),"no export in control "+s.Scenario);
    for(int m=0;m<12;m++)
    {
        var sum=e.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]);
        maxResidual=Math.Max(maxResidual,Math.Abs(e.FinalEnergyDemand[m]-sum));
        Check(Near(e.FinalEnergyDemand[m],sum),"monthly EEB carrier balance "+s.Scenario+"/"+(m+1));
    }
    var row=report.States.Single(x=>x.State==H5050ProductionReporting.Label(s.Scenario));
    Check(row.Eeb is double ee&&Near(ee,e.FinalEnergyKilowattHoursPerSquareMetreYear),"Results/Export EEB identity "+s.Scenario);
}
var rows=receipt.States.ToArray();
var duplicate=receipt with{States=rows.Take(5).Append(rows[0]).ToArray()};
Check(!duplicate.AllSixPublished&&!duplicate.AllSixSourceClosed,"duplicate state cannot be six-state complete");
Check(!(receipt with{States=rows.Take(5).ToArray()}).AllSixPublished,"missing state rejected");
foreach(var stateRow in rows)
{
    var original=stateRow.PublishedEnergy!;
    Check(H5050ScenarioCalculator.VerifyMonthlyCarrierBalance(original)<=1e-8,"carrier reconciliation "+stateRow.Scenario);
    var shifted=original.FinalEnergyDemand.ToArray();
    shifted[0]+=1;
    shifted[1]-=1;
    Hold(()=>H5050ScenarioCalculator.VerifyMonthlyCarrierBalance(original with{FinalEnergyDemand=new MonthlyValues<EnergyKWh>(shifted)}),
        "monthly drift with unchanged annual total rejected "+stateRow.Scenario);
}
var wrong=rows[0] with{PublishedEnergy=rows[1].PublishedEnergy};
Check(!wrong.MonthlyResultAdmitted&&!wrong.SourceClosed,"wrong scenario ledger cannot be admitted");
Check(!(receipt with{States=new[]{wrong}.Concat(rows.Skip(1)).ToArray()}).AllSixPublished,"mismatched energy state rejected");
var noEnergy=rows[0] with{PublishedEnergy=null};
Check(!noEnergy.MonthlyResultAdmitted&&!noEnergy.SourceClosed,"missing energy is not zero or published");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=receipt with{States=new[]{wrong}.Concat(rows.Skip(1)).ToArray()}},rows[0].Scenario),"Results/Export rejects wrong state ledger");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=receipt with{States=rows.Skip(1).ToArray()}},rows[0].Scenario),"Results/Export cannot fall back to a missing receipt state");
Hold(()=>MasterM01Acceptance.Run(model,Path.Combine(args[1],"wrong-model-negative")),"ordinary two-zone control is not admitted as M01");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=duplicate},rows[1].Scenario),"Results/Export rejects duplicate unrelated state");
Hold(()=>H5050ProductionReporting.Select(data with{SixStateProduction=receipt with{States=rows.Take(5).ToArray()}},rows[0].Scenario),"Results/Export rejects incomplete roster even for a present state");
var badCandidate=rows[0] with{PhysicalCandidate=rows[1].PublishedEnergy};
Hold(()=>H5050ProductionReporting.Build(data with{SixStateProduction=receipt with{States=new[]{badCandidate}.Concat(rows.Skip(1)).ToArray()}}),"Results/Export rejects mismatched separate candidate");
var extra=rows[0] with{Scenario=(H5050ScenarioKind)999};
Hold(()=>H5050ProductionReporting.Build(data with{SixStateProduction=receipt with{States=rows.Append(extra).ToArray()}}),"Results/Export rejects extraneous scenario");

// R2 acceptance-policy unit controls only; no fixture values are used in a real calculation.
var r2Services=new[]{H5050EnergyUse.DomesticHotWater,H5050EnergyUse.Humidification,H5050EnergyUse.Lighting,H5050EnergyUse.OperationalElectricity}
    .Select(u=>new H5050MonthlyEnergyFlow(u,H5050EnergyCarrier.Electricity,
        new MonthlyValues<EnergyKWh>(Enumerable.Repeat(1.0,12)),"test-only-R2:"+u)).ToArray();
MasterM01Acceptance.VerifyR2ActualServices(r2Services);
Check(true,"R2 exact positive independent electric services accepted by ledger policy");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Where(f=>f.Use!=H5050EnergyUse.DomesticHotWater).ToArray()),"R2 missing DHW rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Where(f=>f.Use!=H5050EnergyUse.Humidification).ToArray()),"R2 missing steam rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Select(f=>f.Use==H5050EnergyUse.DomesticHotWater?f with{Carrier=H5050EnergyCarrier.GaseousFossil}:f).ToArray()),"R2 gas DHW rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Append(r2Services[0] with{Use=H5050EnergyUse.SharedHeatingDhwPlant}).ToArray()),"R2 competing combined gas DHW rejected");
Hold(()=>MasterM01Acceptance.VerifyR2ActualServices(r2Services.Where(f=>f.Use!=H5050EnergyUse.OperationalElectricity).ToArray()),"R2 missing OFFICE electricity rejected");

var comparative=rows[0] with{PublishedEnergy=rows[0].PublishedEnergy! with{IsComplete=false}};
Check(comparative.MonthlyResultAdmitted&&!comparative.SourceClosed,"comparative energy never source closed");
// Reuse actual calculated ledgers to exercise the common comparative publication boundary.
var commonReceiptFactory=typeof(H5050SixStateProductionReceipt).GetMethod("FromComparativeStates",BindingFlags.Static|BindingFlags.NonPublic)
    ??throw new InvalidOperationException("Common comparative receipt factory missing");
H5050SixStateProductionReceipt MakeComparative(Dictionary<H5050ScenarioKind,H5050ScenarioResult> map)
    => (H5050SixStateProductionReceipt)commonReceiptFactory.Invoke(null,new object[]{
        "Master comparative publication control",map,
        (Func<H5050ScenarioKind,H5050ScenarioResult?,string?>)((kind,e)=>"owner:"+kind),
        (Func<H5050ScenarioKind,H5050ScenarioResult?,string>)((kind,e)=>e?.CompletenessNote??"explicit HOLD"),
        "invalid comparative state"})!;
var comparativeMap=rows.ToDictionary(s=>s.Scenario,s=>s.PublishedEnergy! with{IsComplete=false});
var emptyComparative=MakeComparative(new());
Check(emptyComparative.States.Count==6&&!emptyComparative.AllSixPublished&&emptyComparative.States.All(s=>s.PublishedEnergy is null&&s.Holds.Single()=="explicit HOLD"),"common publication preserves missing states");
var oneComparative=MakeComparative(new(){{rows[0].Scenario,comparativeMap[rows[0].Scenario]}});
Check(oneComparative.States.Count(s=>s.MonthlyResultAdmitted)==1&&!oneComparative.AllSixPublished,"common publication partial state coverage");
var allComparative=MakeComparative(comparativeMap);
Check(allComparative.AllSixPublished&&!allComparative.AllSixSourceClosed,"common comparative publication never establishes statutory admission");
Check(allComparative.States.All(s=>ReferenceEquals(s.PublishedEnergy,comparativeMap[s.Scenario])&&s.PlantAuthority=="owner:"+s.Scenario),"common publication preserves original ledger and owner identity");
void RejectComparative(Dictionary<H5050ScenarioKind,H5050ScenarioResult> map,string label)
{
    bool rejected=false;
    try{_ = MakeComparative(map);}catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){rejected=true;}
    Check(rejected,label);
}
RejectComparative(new(){{rows[1].Scenario,comparativeMap[rows[0].Scenario]}},"common publication rejects wrong scenario ledger");
RejectComparative(new(){{(H5050ScenarioKind)999,comparativeMap[rows[0].Scenario]}},"common publication rejects unknown scenario");
RejectComparative(new(){{rows[0].Scenario,comparativeMap[rows[0].Scenario] with{IsComplete=true}}},"comparative factory rejects source-closed ledger");
// Keep execution and admission tests in the existing Master suite; no separate qualification route.
// Common plant-set owner boundary: exercise production assembly internals,
 // not test-linked copies of the implementation.
object? InvokeInternal(MethodInfo method,object? target,params object?[] values)
{
    try{return method.Invoke(target,values);}
    catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){throw ex.InnerException;}
}
{
    var owner=typeof(At2025EawCalculationOrchestrator).Assembly.GetType(
        "IVANCALC.Eaw.Orchestration.H5050ScenarioMaterializer",true)!;
    var verify=owner.GetMethod("RequireIndependentServiceRows",BindingFlags.NonPublic|BindingFlags.Static)!;
    var oldHeat=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(20d,12));
    var newHeat=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(10d,12));
    var zero=MonthlyValues<EnergyKWh>.Zero;
    var household=new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,newHeat,"independent household");
    var oldRow=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,oldHeat,"installed generator");
    var newRow=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,newHeat,"independent reference");
    var cooling=new H5050MonthlyEnergyFlow(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,newHeat,"independent cooling");
    var selectServices=owner.Assembly.GetType("IVANCALC.Eaw.Orchestration.H5050MonthlyServiceSettlement",true)!
        .GetMethod("SelectThermalServices",BindingFlags.NonPublic|BindingFlags.Static)!;
    var waterDrive=new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,newHeat,"independent cylinder");
    var thermalAux=new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,newHeat,"charge pump");
    var primaryChp=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Hydrogen,newHeat,"CHP");
    foreach(var sources in new[]{new[]{newRow},new[]{oldRow},new[]{primaryChp,oldRow}})
    {
        var thermal=InvokeInternal(selectServices,null,sources,waterDrive,new[]{thermalAux})!;
        var chosen=(IReadOnlyList<H5050MonthlyEnergyFlow>)thermal.GetType().GetProperty("Rows",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(thermal)!;
        Check(chosen.SequenceEqual(sources.Append(waterDrive).Append(thermalAux)),"independent generator, cylinder and auxiliary owners settle in physical order");
    }
    Hold(()=>InvokeInternal(selectServices,null,new[]{oldRow,oldRow},waterDrive,new[]{thermalAux}),"repeated thermal input rejected");
    Hold(()=>InvokeInternal(selectServices,null,new[]{oldRow},waterDrive with {SourceId=oldRow.SourceId},new[]{thermalAux}),"independent water and heat cannot claim one owner");
    Hold(()=>InvokeInternal(selectServices,null,new[]{oldRow},waterDrive,new[]{thermalAux,thermalAux}),"duplicate charging pump rejected");
    Hold(()=>InvokeInternal(selectServices,null,new[]{cooling},waterDrive,new[]{thermalAux}),"wrong service cannot enter heat input");
    var candidate=new H5050EnergyCarrierLedger(new[]{newRow});
    var full=new H5050EnergyCarrierLedger(new[]{newRow,household,cooling});
    InvokeInternal(verify,null,full,candidate,newHeat,newHeat);
    Check(full.AnnualImportedKilowattHours==360,"state-first common factory retains independent heating and cooling once");
    Hold(()=>InvokeInternal(verify,null,full,candidate,oldHeat,newHeat),
        "independent reference mismatched monthly heating total held");
    Hold(()=>InvokeInternal(verify,null,full,candidate,newHeat,zero),
        "independent cooling partition mismatch held");
    Hold(()=>InvokeInternal(verify,null,full with {Flows=new[]{newRow,newRow,household,cooling}},candidate,newHeat,newHeat),
        "duplicate independent carrier partition held");
    Hold(()=>InvokeInternal(verify,null,full with {Flows=new[]{oldRow,household,cooling}},candidate,oldHeat,newHeat),
        "state-first forbids installed heating seed even if total closes");
    Hold(()=>InvokeInternal(verify,null,full with {Flows=new[]{newRow,household,cooling,
        new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,newHeat,"unresolved coupled fan")}},candidate,newHeat,newHeat),
        "coupled ventilation must be recalculated before state-first composition");
}
{
    var residualMethod=typeof(At2025EawCalculationOrchestrator).Assembly
        .GetType("IVANCALC.Eaw.Orchestration.MonthlyHeatRecovery",true)!
        .GetMethod("MaximumChange",BindingFlags.NonPublic|BindingFlags.Static)!;
    var vectorChange=residualMethod.DeclaringType!.GetMethod("VectorChange",BindingFlags.NonPublic|BindingFlags.Static)!;
    var waterDelta=new double[12];waterDelta[3]=3;
    var heatingDelta=new double[12];heatingDelta[3]=-3;
    double Residual(double[][] next,double[][] previous)=>(double)InvokeInternal(vectorChange,null,next,previous)!;
    Check(Residual(new[]{waterDelta,heatingDelta},new[]{new double[12],new double[12]})==3,
        "opposing changes in heating and water must not cancel in a carrier sum");
    Hold(()=>Residual(new[]{waterDelta},new[]{waterDelta,heatingDelta}),"missing coupled service rejected");
    Hold(()=>Residual(Array.Empty<double[]>(),Array.Empty<double[]>()),"empty coupled service set rejected");
    var changedMonths=new double[12];changedMonths[0]=4;changedMonths[11]=-4;
    Check((double)InvokeInternal(residualMethod,null,changedMonths,new double[12])! == 4,
        "opposing monthly recovery changes must not cancel in an annual sum");
    Hold(()=>InvokeInternal(residualMethod,null,new double[11],new double[12]),
        "missing calendar month blocks coupled balance");
    foreach(var month in Enumerable.Range(0,12))
    {
        foreach(var invalid in new[]{double.NaN,double.PositiveInfinity,double.NegativeInfinity})
        {
            var invalidMonths=new double[12];invalidMonths[month]=invalid;
            Hold(()=>InvokeInternal(residualMethod,null,invalidMonths,new double[12]),
                $"nonfinite current feedback cannot converge month {month+1} {invalid}");
            Hold(()=>InvokeInternal(residualMethod,null,new double[12],invalidMonths),
                $"nonfinite previous feedback cannot converge month {month+1} {invalid}");
        }
    }
    var upper=new double[12];var lower=new double[12];
    upper[6]=double.MaxValue;lower[6]=-double.MaxValue;
    Hold(()=>InvokeInternal(residualMethod,null,upper,lower),
        "overflowed monthly residual cannot converge");
    Check((double)InvokeInternal(residualMethod,null,new double[12],new double[12])! == 0,
        "equal finite vectors converge");
}
{
    var processRow=new AirStandard.H5057RltDefinition(new VentilationId("climate-owner"),
        AirStandard.H5057SystemKind.ConstantVolumeProcess,AirStandard.H5057ConditioningKind.Heating,
        "Table 4 process",SourceInputsClosed:true,ProcessCharacteristicVariantNumber:1);
    var climateRow=AirStandard.H5057RltCalculator.BindNationalClimate(processRow);
    Check(climateRow.UseCatalogSiteClimateConversion&&!climateRow.UseLoadResolvedKvsCharacteristics&&
        !processRow.UseCatalogSiteClimateConversion&&ReferenceEquals(climateRow,AirStandard.H5057RltCalculator.BindNationalClimate(climateRow)),
        "national climate conversion is selected once and preserves the original process declaration");
    foreach(var excluded in new[]{processRow with{SystemKind=AirStandard.H5057SystemKind.AirRenewal},
        processRow with{MonthlyProcessCharacteristics=Array.Empty<AirStandard.H5057CharacteristicValues>()},
        processRow with{UseAnnualProcessCharacteristic=true},processRow with{SourceInputsClosed=false}})
        Check(ReferenceEquals(excluded,AirStandard.H5057RltCalculator.BindNationalClimate(excluded)),
            "no conversion of explicit, annual, unqualified or nonprocess inputs");
}
// Apply one Zone Manager edit to the real authoring transaction. The
// independent controls use the returned physical rows without rebuilding them.
{
    const string inputSource="Master cross-method heating network";
    const string machineId="HEAT-B01";
    var tankId=StorageIdentity.GetOrCreate("MASTER-SHARED-INPUT",null);
    var zoneKey=new ZoneId(ids[0]);
    const H5056HeatingDhwPreset networkPreset=H5056HeatingDhwPreset.EfhGasCombination70_55;
    var generatorInput=new EawHeatGeneratorData(H5056GeneratorKind.CombinationBoiler,H5056EnergyCarrier.NaturalGas,
        6,false,"BOILER",null,null,null,null,null,null,null,networkPreset,new(),false,inputSource){PhysicalOwnerId=machineId};
    var tankInput=new H5056HeatingStorageAuthoringDefinition(100,H5056PipeLocation.Unconditioned,true,
        H5056HeatingStorageAgeClass.From1994,H5056HeatingStorageSizingRoute.ExplicitVolume,
        H5056HeatingStorageTemperatureRoute.Explicit,50,HasElectricImmersionHeater:false,HasSolarRegister:false,
        SourceId:inputSource){PhysicalStorageId=tankId};
    var initialDefinition=new H5056HeatingDhwDefinition(zoneKey,networkPreset,inputSource,
        new H5056SystemOverrides(HeatingFlowTemperatureCelsius:70,HeatingReturnTemperatureCelsius:55)){
        HeatingStorageAuthoring=tankInput,
        GeneratorClassification=new H5056GeneratorClassification(generatorInput.GeneratorKind,generatorInput.EnergyCarrier,
            "BOILER",null,6){IndependentProductionGenerator=true}};
    var initialHeating=new EawHeatingSystemData(new[]{zoneKey},null,null,
        new EawHeatingStorageData("BUFFER",100,"Unconditioned",true,tankInput,false,inputSource),
        generatorInput,null,new[]{initialDefinition},networkPreset,false,inputSource);
    var editBase=new EawPhysicalServiceCustomization("Heating",null,null,null,inputSource){
        NominalGeneratorPowerKilowatts=8,GeneratorEfficiency=.9,
        HeatingDesignSupplyCelsius=55,HeatingDesignReturnCelsius=40,
        HeatingDistributionLocation=H5056PipeLocation.Unconditioned,HeatingDistributionLengthMetres=6,
        HeatingRiserLengthMetres=0,HeatingBranchLengthMetres=0,HourlyIndoorDesignTemperatureCelsius=20,
        HourlyOutdoorDesignTemperatureCelsius=-10,HourlyHeatingLimitTemperatureCelsius=15,
        HourlyExternalPipeAmbientCelsius=10,HeatingStorageLitres=100,HourlyStorageMode=EawResolvedHourlyStorage.IdealDirectSeries,
        HourlyStorageDensityKgPerL=1,HourlyStorageHeatCapacityKwhPerKgKelvin=.00116,HourlyStorageStandbyUaWattsPerKelvin=2,
        HourlyStorageAmbientTemperatureCelsius=10,HourlyStorageMinimumTemperatureCelsius=20,HourlyStorageMaximumTemperatureCelsius=80,
        HourlyStorageInitialTemperatureCelsius=50,HourlyStorageChargeTargetTemperatureCelsius=60,HourlyStorageChargeSourceTemperatureCelsius=70,
        HourlyStorageMaximumChargePowerKilowatts=5,HourlyStorageMaximumDischargePowerKilowatts=5};
    var applyEdit=typeof(ZoneAssignmentRuntime).GetMethod("ApplyHeatingCustomization",BindingFlags.Static|BindingFlags.NonPublic)!;
    EawHeatingSystemData MaterializeEdit(EawPhysicalServiceCustomization fields)
    {
        var originals=new[]{new EawHeatingSystem(inputSource,"master",false){Data=initialHeating}};
        var resolvedSystems=(IReadOnlyList<EawHeatingSystem>)InvokeInternal(applyEdit,null,originals,fields,building,
            new List<EawDiagnosticEntry>())!;
        return resolvedSystems.Single().Data!;
    }
    var authored=MaterializeEdit(editBase);
    var revised=MaterializeEdit(editBase with{NominalGeneratorPowerKilowatts=12,HeatingDistributionLengthMetres=12,HeatingStorageLitres=200});
    foreach(var item in new[]{authored,revised})
    {
        var national=item.CoreDefinitions.Single();
        var design=H5056ResolvedHeatingEquipment.ResolveCircuit(national,80,100);
        var resolvedCircuit=item.ResolvedHourlyHeatingCircuit!;
        var step=HourlyHeatingCircuitRuntime.Evaluate(resolvedCircuit,-10,5,1);
        var loss=H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(0,design.ExternalPowerWatts(37.5),30,24);
        Check(Near(design.Design.DesignFlowTemperatureCelsius,55)&&Near(design.Design.DesignReturnTemperatureCelsius,40)&&
            Near(design.EmitterExponent,resolvedCircuit.EmitterExponent)&&Near(step.NonRecoverableDistributionLossKilowattHours*720,loss)&&loss>0,
            "same physical pipe loss at identical operating conditions");
        var machine=item.ResolvedGenerationPlant!;
        var dispatch=HourlyGenerationRuntime.Step(machine,new EawHourlyGenerationRequest(1,-10,10,55));
        var power=national.GeneratorClassification!.NominalPowerKilowatts!.Value;
        var runtime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(120,power);
        Check(machine.Control.PrimaryGeneratorId==machineId&&dispatch.ByGenerator.Single().GeneratorId==machineId&&
            Near(power,machine.Generators.Single().RatedThermalPowerKilowatts!.Value)&&
            Near(dispatch.UnmetHeatingKilowattHours,Math.Max(0,10-power))&&Near(dispatch.DeliveredHeatKilowattHours,Math.Min(10,power)),
            "same physical generator owner and rating, independent timebase");
        var dynamicTank=item.ResolvedHourlyStorage!;
        Check(H5056ResolvedHeatingEquipment.TryStorage(national,out var storageRow)&&
            storageRow.ExplicitVolumeLitres==dynamicTank.Physical.VolumeLitres&&item.Storage!.VolumeLitres==dynamicTank.Physical.VolumeLitres&&
            dynamicTank.PhysicalStorageId==tankId,"one physical tank ID and volume across methods");
        var monthlyStore=H5056HeatingStorageCalculator.Calculate(storageRow,power,Enumerable.Repeat(47.5,12).ToArray(),
            Enumerable.Repeat(20d,12).ToArray(),Enumerable.Repeat(0d,12).ToArray(),20);
        var tankLoss=monthlyStore.DailyTestLossKilowattHoursPerDay;
        Check(monthlyStore.VolumeLitres==dynamicTank.Physical.VolumeLitres&&
            monthlyStore.TotalMonthlyLosses.ToArray().All(v=>double.IsFinite(v)&&v>0)&&
            Near(tankLoss,.5+.25*Math.Pow(dynamicTank.Physical.VolumeLitres,.4)),
            "all twelve monthly standing losses use the edited buffer volume");
        var tankStep=PhysicalStorageRuntime.Step(dynamicTank.Physical,new(50),new(1,0,0,70,30));
        Check(Near(tankStep.EnergyResidualKilowattHours,0)&&
            Near(tankStep.EndState.MeanWaterTemperatureCelsius,10+40*Math.Exp(-.002/(dynamicTank.Physical.VolumeLitres*.00116))),
            "dynamic storage energy balance and passive temperature after edit");
        Console.WriteLine(FormattableString.Invariant($"CROSS_METHOD {machineId} rated_kw={power:R} monthly_runtime_h={runtime:R} hourly_unmet_kwh={dispatch.UnmetHeatingKilowattHours:R} external_loss_kwh={loss:R} tank_l={dynamicTank.Physical.VolumeLitres:R} tank_test_kwh_day={tankLoss:R} tank_end_c={tankStep.EndState.MeanWaterTemperatureCelsius:R}"));
    }
    Check(authored.Generator.RatedPowerKilowatts==8&&revised.Generator.RatedPowerKilowatts==12&&
        Near(revised.ResolvedHourlyHeatingCircuit!.NonRecoverableDistributionUaWattsPerKelvin!.Value,
            2*authored.ResolvedHourlyHeatingCircuit!.NonRecoverableDistributionUaWattsPerKelvin!.Value)&&
        revised.Storage!.VolumeLitres==200&&authored.Storage!.VolumeLitres==100,
        "edit propagation and immutable original equipment");
    Hold(()=>MaterializeEdit(editBase with{HourlyPhysicalStorageId=StorageIdentity.CreateNew()}),"independent tank IDs cannot be silently merged");
    Hold(()=>HourlyHeatingCircuitResolver.Resolve(editBase,authored with{CoreDefinitions=new[]{initialDefinition,initialDefinition}},building),
        "duplicate monthly rows cannot double hourly pipe UA");
    Hold(()=>CanonicalEquipment.ValidateHeating(revised with{ResolvedGenerationPlant=authored.ResolvedGenerationPlant}),
        "stale generator snapshot rejected after rating edit");
    var equalRatedBackup=authored.Generator with {PhysicalOwnerId="HEAT-B02"};
    var pairInput=authored.Generator with {Primary=authored.Generator,Secondary=equalRatedBackup,
        PhysicalOwnerId=null,OperatingMode="Parallel",BivalencePointCelsius=2};
    var dual=authored with {Generator=pairInput,ResolvedGenerationPlant=UniversalGenerationRuntime.Resolve(pairInput)};
    CanonicalEquipment.ValidateHeating(dual);
    Hold(()=>CanonicalEquipment.ValidateHeating(dual with {Generator=pairInput with {Secondary=equalRatedBackup with {PhysicalOwnerId="HEAT-B03"}}}),
        "equal rating cannot hide another physical backup generator");
    Hold(()=>CanonicalEquipment.ValidateHeating(dual with {Generator=authored.Generator}),
        "orphan frozen backup generator rejected");
    Hold(()=>CanonicalEquipment.ValidateHeating(authored with {Generator=pairInput}),
        "missing frozen backup generator rejected");
}
// Physical branch ownership must survive a method switch. An unequal
// split cannot be inferred from these two equal-area, equal-volume rooms.
{
    var destinations=ids.Select(key=>new ZoneId(key)).ToArray();
    var branchesInput=destinations.Select((z,i)=>new EawVentilation("branch",z.Value,false){
        CoreVentilation=new VentilationDefinition(new VentilationId("VENT-"+z.Value),new[]{z},
            IVANCALC.Eaw.Core.Model.VentilationMode.Mechanical,.5,i==0?250d:220d,null,null,1,0,0,false,false,default,null,1)
    }).ToArray();
    var airData=new EawRltSystemData(destinations,"CAV",IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SystemKind.ConstantVolumeProcess,IVANCALC.Eaw.Normative.At2025.H5057_1.H5057ConditioningKind.None,
        470,IVANCALC.Eaw.Normative.At2025.H5057_1.H5057HeatRecoveryKind.None,null,null,null,null,null,null,null,true,null,false,"Master AHU"){
        CanonicalSharedProcessProjection=true,PhysicalAhuOwnerId="AHU-1"};
    var unitInput=new EawRltSystem("Air","AHU-1",false){Data=airData};
    var airSystems=new EawBuildingSystems("Physical","Physical",false){Ventilation=branchesInput,Rlt=new[]{unitInput}};
    var nationalAir=VentilationSourceBinding.Bind(airData,branchesInput.Select(x=>x.CoreVentilation!).ToArray());
    var physicalAir=VentilationSourceBinding.SharedDesignFlows(airSystems);
    Check(physicalAir.Count==2&&Near(physicalAir[ids[0]]*3600,250)&&Near(physicalAir[ids[1]]*3600,220)&&
        Near(nationalAir.Sum(x=>x.DesignFlow!.Value),physicalAir.Values.Sum()*3600),"shared AHU keeps both physical branch flows across units");
    Hold(()=>VentilationSourceBinding.SharedDesignFlows(airSystems with{Rlt=new[]{unitInput,unitInput}}),
        "two AHUs cannot own the same branch");
    Hold(()=>VentilationSourceBinding.SharedDesignFlows(airSystems with{Rlt=new[]{unitInput with{Data=airData with{DesignAirFlowCubicMetresPerHour=480}}}}),
        "branch total cannot diverge from the common AHU");
    EawCoolingSystemData CoolingPlant(double rating)
    {
        const H5058CoolingSystemKind technology=H5058CoolingSystemKind.WaterCooledCentralCompression;
        var machine=new H5058GeneratorMachineDefinition("COOL-01",rating,technology);
        var national=new H5058CoolingDefinition(destinations,technology,"Master cooling",CoolingTopology:H5058CoolingTopology.RltOnly,
            NominalCoolingCapacityKilowatts:rating,GeneratorMachines:new[]{machine});
        return new EawCoolingSystemData(destinations,"None",null,null,
            new(technology,national.FinalEnergyCarrier,rating,null,null,machine,false,"Master chiller"),
            null,national,false,"AHU only"){RltOnlyCompressorEer=3};
    }
    AhuOnlyCoolingBinding.Source ColdSource(EawCoolingSystemData cold)=>AhuOnlyCoolingBinding.Resolve(airSystems with{
        Cooling=new[]{new EawCoolingSystem("AHU cooling","COOL-01",false){Data=cold}}})!;
    var coldOwner=CoolingPlant(12);
    foreach(var topology in new[]{H5058CoolingTopology.StaticOrDecentralOnly,H5058CoolingTopology.RltOnly,H5058CoolingTopology.CombinedRltAndStatic})
    {
        var coolingRow=new H5058CoolingDefinition(destinations,H5058CoolingSystemKind.WaterCooledCentralCompression,
            "cooling ownership",CoolingTopology:topology,NominalCoolingCapacityKilowatts:12);
        var coolingGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(cooling:new[]{coolingRow}).Model;
        var served=coolingGraph.ZoneEmissionAssignments.Aggregate(EawTechnicalService.None,(mask,x)=>mask|x.Service);
        Check(served==coolingGraph.GeneratorUnits.Single().Services&&served==coolingGraph.Plants.Single().Services&&
            served==coolingGraph.DispatchPolicies.Single().GeneratorPriorities.Single().Services,
            "cooling dispatch matches actual terminal services "+topology);
    }
    // Resolve physical coil transfer for RLT-only and combined service
    // without changing the existing chiller's capacity or branch roster.
    foreach(var topology in new[]{H5058CoolingTopology.RltOnly,H5058CoolingTopology.CombinedRltAndStatic})
    {
        var row=new H5058CoolingDefinition(destinations,H5058CoolingSystemKind.WaterCooledCentralCompression,
            "typed coil control",CoolingTopology:topology,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,
            NominalCoolingCapacityKilowatts:12);
        var projection=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(cooling:new[]{row});
        var graph=projection.Model;
        var coil=graph.Circuits.Single(c=>c.TechnologyId.StartsWith("AT.H5058.TRANSFER.COIL.",StringComparison.Ordinal));
        var generator=graph.GeneratorUnits.Single();
        var paths=EawTechnicalSystemTopologyResolver.Resolve(graph).Paths.Where(p=>p.Service==EawTechnicalService.AirCooling).ToArray();
        Check(projection.IsValid&&paths.Length==destinations.Length&&
            paths.All(p=>p.IsComplete&&p.GeneratorUnitIds.SequenceEqual(new[]{generator.Id})&&p.CircuitIds.Contains(coil.Id))&&
            coil.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).Medium==EawTransferMedium.Water&&
            coil.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output).Medium==EawTransferMedium.Air,
            "typed cooling coil closes each air service through one physical machine "+topology);
        // H5058 alone does not declare the physical AHU identity. The
        // topology projection must not turn a list of zones into an owner.
        Hold(()=>R.ResolveGraphConnections(graph,new[]{EawTechnicalService.AirCooling}),
            "projected cooling graph cannot invent an AHU owner "+topology);
        var explicitCoilOwnerGraph=graph with{Circuits=graph.Circuits.Select(c=>
            c.Id==coil.Id?c with{ScopeReferenceId="COIL-AHU-TEST"}:c).ToArray()};
        var coilOwnerLinks=R.ResolveGraphConnections(explicitCoilOwnerGraph,new[]{EawTechnicalService.AirCooling});
        Check(coilOwnerLinks.Count==destinations.Length&&coilOwnerLinks.All(l=>l.Link.OwnerId=="COIL-AHU-TEST"&&l.Link.GeneratorId==generator.Id),
            "mixed-medium coil can carry the sole physical AHU owner "+topology);
        var sameCoilOwnerGraph=explicitCoilOwnerGraph with{Circuits=explicitCoilOwnerGraph.Circuits.Select(c=>
            c.Services.HasFlag(EawTechnicalService.AirCooling)?c with{ScopeReferenceId="COIL-AHU-TEST"}:c).ToArray()};
        Check(R.ResolveGraphConnections(sameCoilOwnerGraph,new[]{EawTechnicalService.AirCooling})
            .Select(l=>l.Link).SequenceEqual(coilOwnerLinks.Select(l=>l.Link)),
            "serial coil and air components retain one physical owner "+topology);
        var conflictingCoilOwnerGraph=sameCoilOwnerGraph with{Circuits=sameCoilOwnerGraph.Circuits.Select(c=>
            c.Id==coil.Id?c with{ScopeReferenceId="FOREIGN-AHU"}:c).ToArray()};
        Hold(()=>R.ResolveGraphConnections(conflictingCoilOwnerGraph,new[]{EawTechnicalService.AirCooling}),
            "distinct physical AHU owners cannot be collapsed "+topology);
        var incompatibleCoil=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(cooling:new[]{
            row with {RltCoolingMedium=H5058RltCoolingMediumKind.DirectExpansion}});
        Check(incompatibleCoil.Findings.Any(f=>f.Code=="H505X-BOOT-301")&&
            EawTechnicalSystemTopologyResolver.Resolve(incompatibleCoil.Model).Paths.Where(p=>p.Service==EawTechnicalService.AirCooling).All(p=>!p.IsComplete),
            "incompatible cooling medium cannot create a fictitious air service "+topology);
    }
    var firstCold=ColdSource(coldOwner);
    var nextCold=ColdSource(CoolingPlant(18));
    Check(firstCold.GeneratorId=="COOL-01"&&firstCold.GeneratorId==nextCold.GeneratorId&&firstCold.NominalKw==12&&
        nextCold.NominalKw==18&&firstCold.ServedZones.Count==2&&firstCold.Eer==3,"one AHU cooling rating shared by both branches");
    Hold(()=>ColdSource(coldOwner with{CoreDefinition=coldOwner.CoreDefinition with{GeneratorMachines=new[]{
        coldOwner.Generator.Machine with{Id="FOREIGN"}}}}),"foreign monthly chiller rejected despite equal kW");
    Hold(()=>ColdSource(coldOwner with{Generator=coldOwner.Generator with{RatedCapacityKilowatts=18}}),
        "stale monthly cooling capacity rejected");
    Console.WriteLine(FormattableString.Invariant($"NETWORK AHU-1 total_m3h={physicalAir.Values.Sum()*3600:R} {firstCold.GeneratorId} kw={firstCold.NominalKw:R}/{nextCold.NominalKw:R}"));
}
var validatePlantRoster=typeof(H5056SharedMonthlyPlan).GetMethod("ValidatePlantRoster",BindingFlags.Static|BindingFlags.NonPublic)!;
void ValidatePlantRoster(IEnumerable<string> zones,IEnumerable<(string GeneratorId,string PlantId,IReadOnlyList<string> Zones)> groups)
    =>InvokeInternal(validatePlantRoster,null,zones,groups);
var stateSchedule=typeof(H5056SharedMonthlyPlan).Assembly.GetType("IVANCALC.Eaw.Orchestration.H5050MonthlyStateSchedule",true)!;
var verifyPreparedReceipt=stateSchedule.GetMethod("RequireReferenceCompatibleReceipt",BindingFlags.Static|BindingFlags.NonPublic)!;
var preparedReceiptControl=new EawReferenceCompatibleResult(EawReferenceCompatibleState.Actual,ClimateBasis.Reference,
    "common prepared state control",null,Array.AsReadOnly(new double[12]),100);
InvokeInternal(verifyPreparedReceipt,null,H5050ScenarioKind.RealReferenceClimate,preparedReceiptControl,CancellationToken.None);
Check(true,"common prepared receipt accepts independently materialized matching state");
Hold(()=>InvokeInternal(verifyPreparedReceipt,null,H5050ScenarioKind.RealSiteClimate,preparedReceiptControl,CancellationToken.None),
    "common prepared receipt rejects a different climate");
Hold(()=>InvokeInternal(verifyPreparedReceipt,null,H5050ScenarioKind.AllowableReferenceClimate,preparedReceiptControl,CancellationToken.None),
    "common prepared receipt rejects substitution of Actual for Zul");
IReadOnlyList<(ClimateBasis Climate,bool ReferenceVentilation,H5050ScenarioKind Scenario)> InstalledStates(bool includeReference)
    =>(IReadOnlyList<(ClimateBasis Climate,bool ReferenceVentilation,H5050ScenarioKind Scenario)>)InvokeInternal(stateSchedule.GetMethod("InstalledStates",BindingFlags.Static|BindingFlags.NonPublic)!,null,includeReference)!;
var groupOne=("gen-1","plant-1",(IReadOnlyList<string>)new[]{"z1","z2"});
var groupTwo=("gen-2","plant-2",(IReadOnlyList<string>)new[]{"z3","z4"});
var zoneRoster=new[]{"z1","z2","z3","z4"};
ValidatePlantRoster(zoneRoster,new[]{groupOne,groupTwo});
ValidatePlantRoster(zoneRoster,new[]{("gen-all","plant-all",(IReadOnlyList<string>)zoneRoster)});
Check(true,"same owner boundary accepts one shared or several disjoint plants");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-1","plant-2",groupTwo.Item3)}),"one generator cannot settle twice");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-2","plant-1",groupTwo.Item3)}),"one plant cannot settle twice");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-2","plant-2",(IReadOnlyList<string>)new[]{"z2","z4"})}),"overlapping physical zone ownership rejected");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne}),"incomplete physical plant coverage rejected");
Hold(()=>ValidatePlantRoster(zoneRoster,new[]{groupOne,("gen-2","plant-2",(IReadOnlyList<string>)new[]{"z3","foreign"})}),"foreign zone rejected");
var installedStates=InstalledStates(true);
Check(installedStates.Select(s=>s.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate}),"common installed state order and identity");
Check(InstalledStates(false).Select(s=>s.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate}),"Actual-only state roster does not invent Ref or Zul");
var batchType=stateSchedule.GetNestedType("Batch",BindingFlags.NonPublic)!;
var scheduleBatch=Activator.CreateInstance(batchType,true)!;
void ClaimState(H5050ScenarioKind kind)=>InvokeInternal(batchType.GetMethod("Claim",BindingFlags.Instance|BindingFlags.NonPublic)!,scheduleBatch,kind,CancellationToken.None);
void VerifyState(H5050ScenarioKind kind,H5050ScenarioKind actual)=>InvokeInternal(batchType.GetMethod("Verify",BindingFlags.Static|BindingFlags.NonPublic)!,null,kind,actual,CancellationToken.None);
ClaimState(installedStates[0].Scenario);
Hold(()=>ClaimState(installedStates[0].Scenario),"duplicate installed state execution rejected");
Hold(()=>VerifyState(installedStates[0].Scenario,installedStates[1].Scenario),"cross-state publication rejected");

// Common lifecycle controls for the same production state executor used by
// catalog equipment, air-service and fuel-cell thermal preparation.
var validatePrepared=stateSchedule.GetMethod("ValidatePreparedRoster",BindingFlags.Static|BindingFlags.NonPublic)!;
void ValidatePrepared(params (H5050ScenarioKind Kind,ClimateBasis? Climate,bool HasFailure)[] roster)
    =>InvokeInternal(validatePrepared,null,(object)roster);
var actualRk=H5050ScenarioKind.RealReferenceClimate;
var actualSk=H5050ScenarioKind.RealSiteClimate;
var zulRk=H5050ScenarioKind.AllowableReferenceClimate;
ValidatePrepared((actualRk,ClimateBasis.Reference,false),(actualSk,ClimateBasis.Site,false),(zulRk,null,true));
Check(true,"common state roster accepts independently materialized states and explicit preparation hold");
Hold(()=>ValidatePrepared((actualRk,ClimateBasis.Reference,false),(actualRk,ClimateBasis.Reference,false)),"common state roster rejects duplicate physical state");
Hold(()=>ValidatePrepared((actualRk,ClimateBasis.Site,false)),"common state roster rejects wrong input climate");
Hold(()=>ValidatePrepared((actualSk,null,false)),"common state roster rejects missing input without hold");
Hold(()=>ValidatePrepared((actualRk,ClimateBasis.Reference,true)),"common state roster rejects input and preparation hold together");
Hold(()=>ValidatePrepared(((H5050ScenarioKind)999,ClimateBasis.Reference,false)),"common state roster rejects invalid state identity");
var lifecycleInput=new EawCalculationRequest(model.Value.CoreProject!,ClimateBasis.Reference,null,null,null,null,
    EawCalculationPolicies.Production(model.Value.ThermalBridgeMethod));
// A declared site design point is a physical input, not a comparison provider.
{
    var natInput=EawSiteDesignTemperature.BindImported(lifecycleInput,-13.7,"imported NAT control");
    var nat=natInput.SiteDesignTemperature!;
    Check(nat.Celsius==-13.7&&nat.SourceId=="imported NAT control"&&
        ReferenceEquals(natInput.Project,lifecycleInput.Project)&&natInput.ClimateBasis==lifecycleInput.ClimateBasis,
        "imported NAT retains project, provenance and state identity");
    Check(ReferenceEquals(EawSiteDesignTemperature.BindImported(natInput,-13.7,"corroborating NAT control"),natInput)&&
        ReferenceEquals(EawSiteDesignTemperature.BindImported(lifecycleInput,null,null),lifecycleInput),
        "equal site declaration is idempotent and absent declaration does not invent NAT");
    Hold(()=>EawSiteDesignTemperature.BindImported(natInput,-15,"conflicting NAT control"),
        "conflicting site design authorities are rejected");
    Hold(()=>EawSiteDesignTemperature.BindImported(natInput with {
        SiteDesignTemperature=nat with {CadastralCommunityNumber=nat.CadastralCommunityNumber+1}},-13.7,"foreign NAT control"),
        "imported NAT cannot validate a foreign site authority");
}
// The qualified gain calendar is an operating input, not a provider.
{
    var family=H5056HeatingDhwPreset.EfhGasCombination70_55;
    var meta=H5056HeatingDhwCatalog.Metadata(family);
    var zone=lifecycleInput.Project.UseZones[0] with {UsageProfileId=meta.IntendedUsageProfileId};
    var project=lifecycleInput.Project with {UseZones=new[]{zone},
        VentilationDefinitions=lifecycleInput.Project.VentilationDefinitions.Where(v=>v.ZoneIds.Contains(zone.Id))
            .Select(v=>v with {ZoneIds=new[]{zone.Id}}).ToArray(),
        RegulatoryContext=lifecycleInput.Project.RegulatoryContext with {AssessmentType=IVANCALC.Eaw.Core.Model.AssessmentType.NewBuilding}};
    var context=new H5056InstalledCatalogInputs("qualified operating input control",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding);
    var declaration=new H5056InstalledPhysicalSelection(zone.Id,"qualified operating input control",
        H5056PhysicalOperatorResolution.DescribeLegacyOperator(family),context);
    var def=declaration.Materialize();
    var calendar=IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy.CalendarMonthHours;
    var alternativeGainCalendar=Enum.GetValues<IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy>().First(x=>x!=calendar);
    var input=lifecycleInput with {Project=project,HeatingDhwDefinitions=new[]{def},
        RltDefinitions=Array.Empty<AirStandard.H5057RltDefinition>(),CoolingDefinitions=Array.Empty<H5058CoolingDefinition>(),
        Policies=lifecycleInput.Policies with {InternalGainTimeBasis=alternativeGainCalendar}};
    var resolved=declaration.BindValidatedOperatingInputs(input);
    Check(resolved.Policies==(input.Policies with {InternalGainTimeBasis=calendar})&&
        ReferenceEquals(resolved.HeatingDhwDefinitions,input.HeatingDhwDefinitions)&&
        ReferenceEquals(resolved.Project,input.Project),
        "qualified operating input preserves calendar without changing physical source");
    var local=declaration.BindNationalOperatingInputs(input).HeatingDhwDefinitions.Single();
    var pipes=H5056ResolvedHeatingEquipment.ResolveCircuit(local,150,187.5);
    Check(local.OperatingBranches is {} branchOnly&&def.OperatingBranches is null&&
        pipes.Main.LengthMetres==0&&pipes.Riser.LengthMetres==0&&pipes.Branch.LengthMetres>0&&
        !branchOnly.Water.SourceTranscribed&&!branchOnly.Water.DistributionAndRiserApplicable&&
        H5056PhysicalPipeLengths.ResolveDhw(branchOnly.Water,150).Branch>0,
        "verified local operating geometry keeps both branches and no invented mains");
    Check(local.BoilerOperation is {Stored:false,RatedKw:24,DrawTemperature:55}&&
        def.BoilerOperation is null&&H5056CombinedBoilerOperation.Bind(def).BoilerOperation is null,
        "unverified boiler geometry cannot select shared draw duty");
    Hold(()=>H5056CombinedBoilerOperation.Bind(local),"duplicate combined boiler duty rejected");
    Check(H5056CombinedBoilerOperation.Bind(H5056PhysicalPipeLengths.LocalBranches.Bind(def) with {
        Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:18)}).BoilerOperation is null,
        "edited boiler rating cannot inherit validated operating inputs");
    var changedPipeOwner=local with {HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(
        DistributionLengthMetres:12,SourceId:"declared main")};
    Hold(()=>H5056ResolvedHeatingEquipment.ResolveCircuit(changedPipeOwner,150,187.5),"a changed main invalidates local geometry");
    var notQualified=declaration with {ClimateAndAssessment=context with {IncludeComparativeEnergy=true}};
    Check(notQualified.BindNationalOperatingInputs(input).HeatingDhwDefinitions.Single().OperatingBranches is null,
        "an unverified installation retains its physical lengths");
    Check(ReferenceEquals(notQualified.BindValidatedOperatingInputs(input),input),
        "unqualified operating input retains explicitly selected project policy");
    Hold(()=>declaration.BindValidatedOperatingInputs(input with {HeatingDhwDefinitions=new[]{def with {SourceId="other owner"}}}),
        "operating convention rejects changed physical equipment owner");
}
var sameRkDesign=typeof(At2025EawCalculationOrchestrator).GetMethod("RequireSameReferenceDesign",BindingFlags.Static|BindingFlags.NonPublic)!;
void VerifyDesignInput(EawCalculationRequest second)=>InvokeInternal(sameRkDesign,null,lifecycleInput,second);
VerifyDesignInput(lifecycleInput with {});
Hold(()=>new At2025EawCalculationOrchestrator().CalculateNationalMonthly(lifecycleInput with {
    InstalledCatalogInputs=new H5056InstalledCatalogInputs("competing owner",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding)}),
    "national graph rejects catalogue comparison owners");
Hold(()=>new At2025EawCalculationOrchestrator().CalculateNationalMonthly(lifecycleInput with {EnableApEquivalentH5050Settlement=true}),
    "national graph rejects comparative air settlement");
Hold(()=>new At2025EawCalculationOrchestrator().Calculate(lifecycleInput with {EnableApEquivalentH5050Settlement=true,
    EnableApEquivalentRltCoolingComparison=true}),"ordinary Calculate cannot implicitly execute a comparative air plan");
Hold(()=>new At2025EawCalculationOrchestrator().Calculate(lifecycleInput with {
    InstalledCatalogInputs=new H5056InstalledCatalogInputs("legacy context without equipment",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding)}),
    "a catalogue context cannot generate a missing physical declaration");
Check(true,"independent equivalent RK inputs share one design");
Hold(()=>VerifyDesignInput(lifecycleInput with {ClimateBasis=ClimateBasis.Site}),"site request cannot replace RK design");
// The same physical DHW network must produce the same thermal gains before
// and after its electrical owner is declared. No surrogate boiler is needed.
{
    var waterProfiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
    var waterCalculator=new H5056HeatingDhwCalculator();
    var waterRow=H5056DhwLossCatalog.InstantaneousResidentialNetwork();
    var cell=new H5056HeatingDhwDefinition(lifecycleInput.Project.UseZones.First().Id,
        H5056HeatingDhwPreset.EfhHydrogenFuelCell,"thermal ownership test");
    var prioritySources=new IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.HeatSource[]{
        new(priorityChp.GeneratorId,"CHP",H5056EnergyCarrier.Hydrogen,priorityChp.NominalThermalKilowatts,priorityChp.SourceId),
        new(priorityBackup.OwnerId,"BOILER",H5056EnergyCarrier.NaturalGas,priorityBackup.ThermalRatingKw,priorityBackup.SourceId)};
    var localPriority=new IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.LocalPlant(
        cell.ZoneId,"CHP-CIR",70,55,prioritySources,"DHW-LOCAL",100,"Physical priority test");
    var priorityGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{cell},plant:localPriority);
    var localDispatch=MonthlyServiceGraph.Resolve(priorityGraph.Model);
    var declaredTank=localPriority with {ElectricCylinder=waterRow with {
        StorageType=H5056DhwStorageType.DirectElectricPost1994,StorageVolumeLitres=100,StorageLocation=H5056PipeLocation.Conditioned,
        StorageHasElectricImmersionHeater=true,StorageConnectionsInsulated=true,DistributionAndRiserApplicable=false,
        BranchLengthMetres=8,SourceTranscribed=false,Source="declared branch and cylinder"}};
    var releasedTank=declaredTank.ReleaseWater(cell,priorityGraph.Model);
    var waterPlant=new H5056CoupledPlant(priorityGraph.Model,cell.ZoneId);
    var tankCalculator=new H5056HeatingDhwCalculator {Plant=waterPlant};
    var tankBalance=tankCalculator.CalculatePreBalance(lifecycleInput.Project,new[]{releasedTank},waterProfiles);
    Check(tankBalance.IsCalculated&&tankBalance.Zones.Single().LocalWater is {} localTank&&
        localTank.Owner==localPriority.DhwGeneratorId&&localTank.Months.Count==12&&
        localTank.Months.Select((m,i)=>m.Inlet>tankBalance.Zones.Single().UsefulDhwHeatDemandKilowattHours[i]&&
            Math.Abs(m.Electricity-1.005*m.Inlet)<1e-8).All(ok=>ok),
        "independent electric cylinder converts its inlet even with multiple blocked heating sources");
    var indoorPipes=declaredTank.ElectricCylinder! with {DistributionAndRiserApplicable=true,
        DistributionLocation=H5056PipeLocation.Conditioned,RiserLocation=H5056PipeLocation.Conditioned,
        DistributionLengthMetres=7,RiserLengthMetres=3};
    var pipedTank=releasedTank with {DhwTopology=releasedTank.DhwTopology! with {LossInput=indoorPipes}};
    var pipedPre=tankCalculator.CalculatePreBalance(lifecycleInput.Project,new[]{pipedTank},waterProfiles);
    Check(pipedPre.IsCalculated&&pipedPre.Zones.Single().LocalWater is {} pipedWater&&
        pipedWater.Months.Sum(m=>m.Inlet)>tankBalance.Zones.Single().LocalWater!.Months.Sum(m=>m.Inlet),
        "conditioned mains and riser losses reach the independent electric owner");
    var coldPipes=pipedTank with {DhwTopology=pipedTank.DhwTopology! with {
        LossInput=indoorPipes with {RiserLocation=H5056PipeLocation.Unconditioned}}};
    var coldPre=tankCalculator.CalculatePreBalance(lifecycleInput.Project,new[]{coldPipes},waterProfiles);
    Check(coldPre.IsCalculated&&coldPre.Zones.Single().LocalWater is null,
        "an unconditioned riser requires actual climate even when the tank is indoors");
    var outsideTank=releasedTank with {DhwTopology=releasedTank.DhwTopology! with {
        LossInput=declaredTank.ElectricCylinder! with {StorageLocation=H5056PipeLocation.Unconditioned}}};
    var outsidePre=tankCalculator.CalculatePreBalance(lifecycleInput.Project,new[]{outsideTank},waterProfiles);
    Check(outsidePre.IsCalculated&&outsidePre.Zones.Single().LocalWater is null,
        "unconditioned cylinder waits for monthly outdoor temperatures");
    Check(tankBalance.IsCalculated&&tankBalance.Zones.Single().RecoverableDhwLossesKilowattHours.AnnualSum>0&&
        releasedTank.DhwTopology?.GeneratorPhysicalId==localPriority.DhwGeneratorId&&cell.DhwTopology is null&&
        !H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(cell.Preset),
        "independently connected tank runs before heating source admission");
    Hold(()=>declaredTank.ReleaseWater(releasedTank,priorityGraph.Model),"water network cannot displace an existing owner");
    Hold(()=> (declaredTank with {CylinderLitres=120}).ReleaseWater(cell,priorityGraph.Model),"different tank capacity rejected");
    Hold(()=> (declaredTank with {DhwHeatPumpKw=2}).ReleaseWater(cell,priorityGraph.Model),"electric cylinder cannot use heat pump identity");
    Hold(()=>MonthlyServiceGraph.Resolve(priorityGraph.Model with{Connections=Array.Empty<EawSystemConnection>()}),
        "monthly dispatch rejects disconnected equipment before numerical execution");
    var sourceOrder=localDispatch.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
    var viaNetwork=H5056ChpPhysicalDispatch.DispatchPriorityHeating(priorityChp,priorityBackup,false,1,80,10,50,sourceOrder);
    Check(viaNetwork==priorityHeat&&priorityGraph.IsValid,"canonical heating path reproduces priority energy and gas losses");
    Hold(()=>H5056ChpPhysicalDispatch.DispatchPriorityHeating(priorityChp,priorityBackup with{ThermalRatingKw=9},false,1,80,10,50,sourceOrder),
        "stale graph and backup nameplate rejected");
    Hold(()=>IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{cell},plant:localPriority with{DhwGeneratorId=priorityBackup.OwnerId}),
        "separate DHW and gas backup cannot share a device ID");
    var ownedCell=cell with {DhwTopology=new H5056DhwPhysicalTopology(waterRow,
        H5056DhwGeneratorConnection.IndependentDirectElectric,"DHW-TEST-1",waterRow.Source)};
    var separateGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{ownedCell}).Model;
    var waterMachine=separateGraph.GeneratorUnits.Single(x=>x.Id=="DHW-TEST-1");
    Check(waterMachine.Services==EawTechnicalService.DomesticHotWater&&
        separateGraph.GeneratorUnits.Single(x=>x.Id!=waterMachine.Id).Services==EawTechnicalService.SpaceHeating&&
        separateGraph.DispatchPolicies.Single().GeneratorPriorities.All(x=>
            x.Services==separateGraph.GeneratorUnits.Single(g=>g.Id==x.GeneratorUnitId).Services),
        "independent electric water heater retains its owner and service");
    var waterPath=EawTechnicalSystemTopologyResolver.Resolve(separateGraph).Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater);
    Check(waterPath.IsComplete&&waterPath.GeneratorUnitIds.SequenceEqual(new[]{"DHW-TEST-1"})&&
        waterPath.StorageUnitIds.Count==0&&waterPath.CircuitIds.Count==1,
        "instantaneous DHW has a complete independent water service path");
    var storedCell=ownedCell with {DhwTopology=ownedCell.DhwTopology! with {
        LossInput=waterRow with {StorageType=H5056DhwStorageType.DirectElectricPost1994,StorageVolumeLitres=100}}};
    var storedGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{storedCell});
    var storedPath=EawTechnicalSystemTopologyResolver.Resolve(storedGraph.Model).Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater);
    Check(storedGraph.IsValid&&storedPath.IsComplete&&storedPath.GeneratorUnitIds.SequenceEqual(new[]{"DHW-TEST-1"})&&
        storedPath.StorageUnitIds.Count==1&&storedGraph.Model.StorageUnits.Single().VolumeLitres==100,
        "independent electric cylinder connects its declared storage to DHW without a space-heating owner");
    var multiple=storedCell with {DhwTopology=storedCell.DhwTopology! with {
        LossInput=storedCell.DhwTopology!.LossInput with {SystemUnitCount=2}}};
    foreach(var unitFamily in new[]{H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler,H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler})
    {
        var repeated=new H5056HeatingDhwDefinition(cell.ZoneId,unitFamily,"repeated dwelling services")
            {DwellingUnitContext=new H5056DwellingUnitContext(12)};
        var physicalCount=H5056ResolvedHeatingEquipment.Generation(repeated).SystemUnitCount;
        var unitResolution=H5056AnnexD.ResolveInstalledUnits(repeated,lifecycleInput.Project.Building,1500);
        var groupProjection=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{repeated});
        var groupTopology=EawTechnicalSystemTopologyResolver.Resolve(groupProjection.Model);
        Check(physicalCount>1&&unitResolution.UnitCount==12&&unitResolution.EquipmentMultiplicity==physicalCount&&
            groupProjection.Model.GeneratorUnits.Count==2&&groupProjection.Model.GeneratorUnits.All(g=>g.EquipmentMultiplicity==physicalCount)&&
            groupProjection.Model.StorageUnits.Single().EquipmentMultiplicity==physicalCount&&
            groupTopology.Paths.Count==2&&groupTopology.Paths.All(p=>p.IsComplete)&&
            groupTopology.Paths.SelectMany(p=>p.GeneratorUnitIds).Distinct().Count()==2,
            "repeated heating and DHW groups independent of Annex D weight "+unitFamily);
    }
    var heldWater=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{multiple});
    Check(heldWater.Findings.Any(f=>f.Code=="H505X-BOOT-105")&&
        !heldWater.Model.ZoneEmissionAssignments.Any(a=>a.Service==EawTechnicalService.DomesticHotWater),
        "unidentified independent cylinder fleet is held rather than projected as one physical tank");
    foreach(var combinedFamily in new[]{H5056HeatingDhwPreset.EfhGasCombination70_55,
        H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,H5056HeatingDhwPreset.EfhDistrictHeating70_55})
    {
        var combinedDefinition=new H5056HeatingDhwDefinition(cell.ZoneId,combinedFamily,"shared service test");
        var sharedProjection=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{combinedDefinition});
        var sharedTopology=EawTechnicalSystemTopologyResolver.Resolve(sharedProjection.Model);
        var sharedOwnerIds=sharedTopology.Paths.Select(path=>EawCanonicalGeneratorDispatch.Bind(sharedTopology,path).RequireSingleGenerator()).ToArray();
        Check(sharedProjection.IsValid&&sharedOwnerIds.Length==2&&sharedOwnerIds.Distinct().Count()==1&&
            sharedProjection.Model.GeneratorUnits.Single().Id==sharedOwnerIds[0]&&
            sharedTopology.Paths.Single(p=>p.Service==EawTechnicalService.SpaceHeating).StorageUnitIds.Count==0&&
            sharedTopology.Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater).StorageUnitIds.Count==
                (H5056ResolvedHeatingEquipment.Generation(combinedDefinition).HasDhwStorage?1:0),
            "one shared source with independent space and water paths "+combinedFamily);
    }
    foreach(var balanceC in new[]{-5d,2d})
    {
        var alternatePlant=new H5056HeatingDhwDefinition(cell.ZoneId,H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,
            "alternative service test",new H5056SystemOverrides(HeatPumpBivalenceTemperatureCelsius:balanceC));
        var alternateGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{alternatePlant});
        var alternateTopology=EawTechnicalSystemTopologyResolver.Resolve(alternateGraph.Model);
        var ratedPlant=alternatePlant with {Overrides=new H5056SystemOverrides(
            HeatPumpBivalenceTemperatureCelsius:balanceC,NominalHeatingPowerKilowatts:7.25)};
        var plate=new H5056LocalHeatPumpEquipment("declared variable ratings",7.25,200,180,11.5,0.12);
        var ratedProjection=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.MaterializeHeatPump(ratedPlant,plate);
        var ratedPaths=MonthlyServiceGraph.Resolve(ratedProjection.Model);
        var ratedHeat=ratedPaths.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
        var thermalPlant=new H5056CoupledPlant(ratedProjection.Model,cell.ZoneId);
        var linked=thermalPlant.RequireAlternative(cell.ZoneId,balanceC,7.25);
        Check(linked.BackupKw==11.5&&linked.CompressorId==ratedHeat.Candidates[0].GeneratorId&&
            linked.BackupId==ratedHeat.Candidates[1].GeneratorId&&!linked.CompressorOwns(balanceC-1)&&
            linked.CompressorOwns(balanceC)&&linked.CompressorOwns(balanceC+1),
            "alternative conversion retains graph backup rating and temperature ownership "+balanceC);
        Hold(()=>thermalPlant.RequireAlternative(cell.ZoneId,balanceC,11.5),"reject backup rating assigned to compressor "+balanceC);
        Hold(()=>thermalPlant.RequireAlternative(cell.ZoneId,balanceC+1,7.25),"reject a stale changeover point "+balanceC);
        Check(ratedHeat.Candidates.Count==2&&ratedHeat.Candidates[0].NominalKw==7.25&&ratedHeat.Candidates[1].NominalKw==11.5&&
            ratedPaths.Single(b=>b.Path.Service==EawTechnicalService.DomesticHotWater).Candidates.Single().NominalKw==7.25,
            "compressor and log boiler have independent service ratings "+balanceC);
        Hold(()=>IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.MaterializeHeatPump(
            ratedPlant,plate with {NominalHeatPumpKilowatts=7.5}),"reject competing compressor ratings "+balanceC);
        var alternateHeat=EawCanonicalGeneratorDispatch.Bind(alternateTopology,alternateTopology.Paths.Single(p=>p.Service==EawTechnicalService.SpaceHeating));
        var alternateWater=EawCanonicalGeneratorDispatch.Bind(alternateTopology,alternateTopology.Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater));
        var compressorId=alternateGraph.Model.GeneratorUnits.Single(g=>g.TechnologyId=="HEAT_PUMP").Id;
        Check(alternateHeat.EligibleTemperatureClass(balanceC-1,false).Single()==alternateGraph.Model.GeneratorUnits.Single(g=>g.TechnologyId=="LOG_WOOD_BOILER").Id&&
            alternateHeat.EligibleTemperatureClass(balanceC,false).Single()==compressorId&&
            alternateHeat.EligibleTemperatureClass(balanceC+1,false).Single()==compressorId&&
            alternateWater.RequireSingleGenerator()==compressorId&&alternateWater.Path.StorageUnitIds.Count==1,
            "alternative heating temperature classes and compressor-only DHW "+balanceC);
        var alternateBackup=alternateHeat.Candidates[1].GeneratorId;
        foreach(var temperature in new[]{balanceC-1,balanceC,balanceC+1})
        {
            var serviceDispatch=EawCanonicalGeneratorDispatch.AllocatePriorityInterval(alternateTopology,new[]{
                new EawCanonicalGeneratorDispatch.IntervalRequest("water",alternateWater.Path,3),
                new EawCanonicalGeneratorDispatch.IntervalRequest("space",alternateHeat.Path,6,temperature)},
                new[]{new EawGeneratorDispatch.Capacity(compressorId,8),new EawGeneratorDispatch.Capacity(alternateBackup,9)});
            var demand=serviceDispatch.Services[1].Allocation;
            Check(serviceDispatch.Services[0].Allocation.DeliveredTo(compressorId)==3&&
                (temperature<balanceC?demand.DeliveredTo(alternateBackup)==6:
                    demand.DeliveredTo(compressorId)==5&&demand.UnservedEnergy==1),
                "only space heating switches at "+balanceC+" in class "+temperature);
        }
        var alternatePolicy=alternateGraph.Model.DispatchPolicies.Single();
        var serviceControl=alternatePolicy.Constraints.Single();
        Hold(()=>(alternatePolicy with {Constraints=new[]{serviceControl with {AppliesToServices=EawTechnicalService.SpaceCooling}}}).Validate(),
            "control scope must belong to a served path "+balanceC);
        foreach(var scope in new EawTechnicalService?[]{null,EawTechnicalService.DomesticHotWater})
        {
            var waterPolicy=alternatePolicy with {Constraints=new[]{serviceControl with {
                Kind=EawDispatchConstraintKind.AvailabilitySignal,AppliesToServices=scope}}};
            var controlledTopology=EawTechnicalSystemTopologyResolver.Resolve(alternateGraph.Model with {DispatchPolicies=new[]{waterPolicy}});
            var controlledWater=EawCanonicalGeneratorDispatch.Bind(controlledTopology,
                controlledTopology.Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater));
            Hold(()=>controlledWater.RequireSingleGenerator(),"retain global and water-specific controls "+scope+" "+balanceC);
        }
    }
    foreach(var cylinderCount in new[]{2,5})
    {
        var localTanks=waterRow with {StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,
            StorageLocation=H5056PipeLocation.Unconditioned,StorageVolumeLitres=80,
            SourceTranscribed=false,ProjectDeclaredAndValidated=false,LocalStorageUnitCount=cylinderCount,
            DistributionAndRiserApplicable=false};
        var absorptionSource=new H5056HeatingDhwDefinition(cell.ZoneId,H5056HeatingDhwPreset.MfhGasHeatPump,
            "central absorption",new H5056SystemOverrides(NominalHeatingPowerKilowatts:110)){
                DhwTopology=new H5056DhwPhysicalTopology(localTanks,H5056DhwGeneratorConnection.SharedHeatingGenerator,
                    "central-absorption","central heating and local cylinders")};
        var absorptionGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{absorptionSource});
        var absorptionTopology=EawTechnicalSystemTopologyResolver.Resolve(absorptionGraph.Model);
        var commonMachine=absorptionGraph.Model.GeneratorUnits.Single();
        var tankGroup=absorptionGraph.Model.StorageUnits.Single();
        var coupledPlant=new H5056CoupledPlant(absorptionGraph.Model,cell.ZoneId);
        var bankHeatingVector=new MonthlyValues<EnergyKWh>(Enumerable.Range(1,12).Select(m=>m*7.0));
        var bankWaterVector=new MonthlyValues<EnergyKWh>(Enumerable.Range(1,12).Select(m=>m*2.0));
        var routed=coupledPlant.Resolve(absorptionSource,bankHeatingVector,bankWaterVector,1);
        Check(coupledPlant.RequireCylinderBank(absorptionSource,localTanks)==cylinderCount&&
            routed.FixedHeatingOwner==commonMachine.Id&&routed.WaterOwner==commonMachine.Id&&
            routed.TankId==tankGroup.Id&&routed.CylinderCount==cylinderCount&&
            routed.Heating.ToArray().SequenceEqual(bankHeatingVector.ToArray())&&routed.Dhw.ToArray().SequenceEqual(bankWaterVector.ToArray()),
            "one central generator receives both post-loss inlets without multiplying local cylinders "+cylinderCount);
        Hold(()=>coupledPlant.RequireCylinderBank(absorptionSource,localTanks with{LocalStorageUnitCount=cylinderCount+1}),
            "reject divergent local storage inventory "+cylinderCount);
        Hold(()=>coupledPlant.Resolve(absorptionSource with{DhwTopology=absorptionSource.DhwTopology! with{
            GeneratorPhysicalId="another charging source"}},bankHeatingVector,bankWaterVector,1),
            "reject foreign cylinder charging owner "+cylinderCount);
        Check(absorptionTopology.IsCalculationReady&&absorptionTopology.Paths.Count==2&&
            absorptionTopology.Paths.All(p=>EawCanonicalGeneratorDispatch.Bind(absorptionTopology,p).RequireSingleGenerator()==commonMachine.Id)&&
            commonMachine.EquipmentMultiplicity is null&&commonMachine.Capabilities.Single().NominalOutputKilowatts==110&&
            tankGroup.EquipmentMultiplicity==cylinderCount&&tankGroup.VolumeLitres==80*cylinderCount,
            "local cylinders do not multiply central absorption plant rating "+cylinderCount);
    }
    var thermalOnly=waterCalculator.CalculateThermalPreBalance(lifecycleInput.Project,new[]{cell},waterProfiles,null,waterRow);
    var ownedWater=waterCalculator.CalculatePreBalance(lifecycleInput.Project,new[]{ownedCell},waterProfiles);
    Check(thermalOnly.IsCalculated&&ownedWater.IsCalculated&&thermalOnly.Zones.Single().Preset==cell.Preset&&
        thermalOnly.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray().SequenceEqual(
            ownedWater.Zones.Single().RecoverableDhwLossesKilowattHours.ToArray()),
        "DHW gains agree for twelve months without replacing installed fuel cell");
    Hold(()=>waterCalculator.CalculateThermalPreBalance(lifecycleInput.Project,new[]{ownedCell},waterProfiles,null,waterRow),
        "thermal network cannot displace an owned DHW service");
}
// Installed physical state materialization is independent of equipment family.
var materializeInstalled=stateSchedule.GetMethod("MaterializeInstalled",BindingFlags.Static|BindingFlags.NonPublic)!;
EawCalculationRequest InstalledInput(H5050ScenarioKind kind)
    =>(EawCalculationRequest)InvokeInternal(materializeInstalled,null,lifecycleInput,kind)!;
Hold(()=>VerifyDesignInput(InstalledInput(H5050ScenarioKind.ReferenceVentilationReferenceClimate)),"changed ventilation boundary invalidates design reuse");
var materializedInputs=installedStates.Select(state=>InstalledInput(state.Scenario)).ToArray();
Check(materializedInputs.Length==4&&materializedInputs.Zip(installedStates).All(x=>
    x.First.ClimateBasis==x.Second.Climate&&x.First.ComparisonReferenceVentilation==x.Second.ReferenceVentilation&&
    ReferenceEquals(x.First.Project,lifecycleInput.Project)&&ReferenceEquals(x.First.HeatingDhwDefinitions,lifecycleInput.HeatingDhwDefinitions))&&
    materializedInputs.All(r=>!ReferenceEquals(r,lifecycleInput))&&
    materializedInputs.Select((r,i)=>materializedInputs.Skip(i+1).All(other=>!ReferenceEquals(r,other))).All(x=>x),
    "common installed materializer preserves physical authority and creates independent climate/ventilation requests");
Hold(()=>InstalledInput(H5050ScenarioKind.AllowableReferenceClimate),"installed physical materializer cannot substitute Zul RK");
Hold(()=>InstalledInput(H5050ScenarioKind.AllowableSiteClimate),"installed physical materializer cannot substitute Zul SK");
 // Same six-state identity across installed heating and air conventions.
 var installedAirMaterializer=stateSchedule.GetMethod("MaterializeInstalledAir",BindingFlags.Static|BindingFlags.NonPublic)!;
 var airReferenceFlag=typeof(EawCalculationRequest).GetProperty("ApNaturalReferenceVentilation",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
     ??throw new InvalidOperationException("Internal air reference ventilation flag missing.");
 var installedAirSourceControl=lifecycleInput with {EnableApEquivalentH5050Settlement=true};
 airReferenceFlag.SetValue(installedAirSourceControl,true);
 EawCalculationRequest InstalledAirInput(H5050ScenarioKind kind)=> (EawCalculationRequest)InvokeInternal(installedAirMaterializer,null,
     installedAirSourceControl,kind)!;
 var airMaterializedInputs=installedStates.Select(s=>InstalledAirInput(s.Scenario)).ToArray();
 Check(airMaterializedInputs.Zip(installedStates).All(x=>x.First.ClimateBasis==x.Second.Climate&&
     (bool)airReferenceFlag.GetValue(x.First)! == x.Second.ReferenceVentilation&&!x.First.EnableApEquivalentH5050Settlement&&
     ReferenceEquals(x.First.Project,lifecycleInput.Project)&&ReferenceEquals(x.First.RltDefinitions,lifecycleInput.RltDefinitions)&&
     ReferenceEquals(x.First.CoolingDefinitions,lifecycleInput.CoolingDefinitions)&&
     x.First.ComparativeReferencePlant is null&&x.First.ComparativeAllowablePlant is null),
     "common installed air materializer owns climate/reference identity without changing physical services");
 Hold(()=>InstalledAirInput(H5050ScenarioKind.AllowableReferenceClimate),"installed air cannot materialize independent Zul RK");
 Hold(()=>InstalledAirInput(H5050ScenarioKind.AllowableSiteClimate),"installed air cannot materialize independent Zul SK");
 // The common independent-family boundary must create a new definition,
 // rather than relabel an installed plant for the allowable state.
 var independentInputBinding=typeof(At2025EawCalculationOrchestrator).Assembly.GetType("IVANCALC.Eaw.Orchestration.H505xPhysicalInputBinding")!;
 var independentSeedMethod=independentInputBinding.GetMethod("IndependentHeatingSeed",BindingFlags.Static|BindingFlags.NonPublic)!;
 var independentSiteMethod=independentInputBinding.GetMethod("MaterializeIndependentSiteBasis",BindingFlags.Static|BindingFlags.NonPublic)!;
 var installedSeedControl=new H5056HeatingDhwDefinition(lifecycleInput.Project.UseZones[0].Id,H5056HeatingDhwPreset.EfhGasCombination70_55,"installed control");
 var independentSeedControl=(H5056HeatingDhwDefinition)InvokeInternal(independentSeedMethod,null,installedSeedControl,installedSeedControl.Preset,"independent control",false)!;
 Check(!ReferenceEquals(independentSeedControl,installedSeedControl)&&independentSeedControl.ZoneId==installedSeedControl.ZoneId&&
     independentSeedControl.SourceId=="independent control"&&independentSeedControl.GeneratorClassification is null&&
     independentSeedControl.NativeGeneratorIdentity is null&&independentSeedControl.PhysicalHeatPumpServices is null&&
     independentSeedControl.DhwTopology is null&&independentSeedControl.HeatingDistributionAuthoring is null,
     "independent reference family uses a new plant seed without installed generator authority");
 var independentSiteControl=(EawCalculationRequest)InvokeInternal(independentSiteMethod,null,lifecycleInput,installedSeedControl,"independent site control",false)!;
 Check(!ReferenceEquals(independentSiteControl,lifecycleInput)&&independentSiteControl.ClimateBasis==ClimateBasis.Site&&
     independentSiteControl.HeatingDhwDefinitions.Count==1&&!ReferenceEquals(independentSiteControl.HeatingDhwDefinitions[0],installedSeedControl)&&
     independentSiteControl.HeatingDhwDefinitions[0].SourceId=="independent site control"&&
     independentSiteControl.Project.VentilationDefinitions.All(v=>v.Mode==IVANCALC.Eaw.Core.Model.VentilationMode.Natural)&&independentSiteControl.RltDefinitions.Count==0,
     "independent Zul site basis uses reference-family equipment and no installed mechanical ventilation owner");
 var naturalBoundaryMethod=independentInputBinding.GetMethod("NaturalVentilationProject",BindingFlags.Static|BindingFlags.NonPublic)!;
 var naturalBoundaryControl=(EawProject)InvokeInternal(naturalBoundaryMethod,null,lifecycleInput.Project,false,0.42)!;
 Check(naturalBoundaryControl.VentilationDefinitions.Count==lifecycleInput.Project.VentilationDefinitions.Count&&
     naturalBoundaryControl.VentilationDefinitions.All(v=>v.Mode==IVANCALC.Eaw.Core.Model.VentilationMode.Natural&&
     v.HygienicAirChangeRatePerHour==0.42&&v.MechanicalAirFlowCubicMetresPerHour is null&&v.MechanicalVentilatedVolumeFraction==0&&
     v.HeatRecoveryTemperatureEfficiency is null&&v.HeatRecoveryMoistureEfficiency is null&&!v.NightVentilationAvailable&&!v.SummerBypassAvailable)&&
     naturalBoundaryControl.VentilationDefinitions.Select(v=>v.Id).SequenceEqual(lifecycleInput.Project.VentilationDefinitions.Select(v=>v.Id)),
     "common natural ventilation boundary preserves identities and resets mechanical process while applying independent hygiene");
 // The Eq9 transform must change the equipment boundary as well as conductance.
 // Use the ordinary independently calculated RK climate and a fresh reference
 // conductance from the same lifecycle building. The report qualification
 // independently checks the actual ledger of each projected state.
 var airBoundary=typeof(At2025EawCalculationOrchestrator).Assembly.GetType(
     "IVANCALC.Eaw.Orchestration.H5050ScenarioMaterializer",true)!
     .GetMethod("MaterializeIndependentAirBoundary",BindingFlags.Static|BindingFlags.NonPublic)!;
 var naturalResult=(EawProject?)InvokeInternal(airBoundary,null,naturalBoundaryControl,
     null!,Array.Empty<AirStandard.H5057RltDefinition>(),null!);
 Check(ReferenceEquals(naturalResult,naturalBoundaryControl),"already natural reference air retains the physical project");
 var processAir=new AirStandard.H5057RltDefinition(naturalBoundaryControl.VentilationDefinitions[0].Id,
     AirStandard.H5057SystemKind.ConstantVolumeProcess,AirStandard.H5057ConditioningKind.Heating,"process air hold");
 var mechanicalControl=naturalBoundaryControl with {RegulatoryContext=naturalBoundaryControl.RegulatoryContext with {
     BuildingCategory=IVANCALC.Eaw.Core.Model.BuildingCategory.NonResidentialBuilding}};
 Check(InvokeInternal(airBoundary,null,mechanicalControl,null!,new[]{processAir},null!) is null,
     "process air requires an independent reference service network, not natural fallback");
 var buildingAirMethod=airBoundary.DeclaringType!.GetMethod("HasResidentialAirBoundary",BindingFlags.Static|BindingFlags.NonPublic)!;
 bool BuildingAir(EawProject project,params AirStandard.H5057RltDefinition[] air)
     =>(bool)InvokeInternal(buildingAirMethod,null,project,air)!;
 var indoorAir=naturalBoundaryControl with {
     RegulatoryContext=naturalBoundaryControl.RegulatoryContext with {
         BuildingCategory=IVANCALC.Eaw.Core.Model.BuildingCategory.SingleFamilyHouse},
     VentilationDefinitions=naturalBoundaryControl.VentilationDefinitions.Select(v=>v with {
         Mode=IVANCALC.Eaw.Core.Model.VentilationMode.Mechanical,MechanicalAirFlowCubicMetresPerHour=120,
         MechanicalVentilatedVolumeFraction=1}).ToArray()};
 Check(BuildingAir(indoorAir)&&!BuildingAir(indoorAir,processAir)&&
     !BuildingAir(indoorAir with {RegulatoryContext=mechanicalControl.RegulatoryContext})&&
     !BuildingAir(indoorAir with {VentilationDefinitions=indoorAir.VentilationDefinitions.Select(v=>v with {
         MechanicalAirFlowCubicMetresPerHour=null}).ToArray()})&&
     BuildingAir(indoorAir with {VentilationDefinitions=indoorAir.VentilationDefinitions.Select(v=>v with {
         NightVentilationAvailable=true}).ToArray()})&&
     !BuildingAir(indoorAir with {VentilationDefinitions=indoorAir.VentilationDefinitions.Select(v=>v with {
         MechanicalVentilatedVolumeFraction=0}).ToArray()})&&
     !BuildingAir(indoorAir with {VentilationDefinitions=indoorAir.VentilationDefinitions.Concat(indoorAir.VentilationDefinitions).ToArray()}),
     "building-only residential air requires complete positive airflow and no process or competing owners regardless of installed night availability");
 var passiveMethod=typeof(At2025EawCalculationOrchestrator).Assembly.GetType(
     "IVANCALC.Eaw.Orchestration.H5050ScenarioMaterializer",true)!
     .GetMethod("IsPassiveAirRenewal",BindingFlags.Static|BindingFlags.NonPublic)!;
 bool Passive(AirStandard.H5057RltDefinition d)=>(bool)InvokeInternal(passiveMethod,null,d)!;
 var passive=processAir with {SystemKind=AirStandard.H5057SystemKind.AirRenewal,Conditioning=AirStandard.H5057ConditioningKind.None};
 var none=passive with {Humidifier=AirStandard.H5057HumidifierDefinition.None,
     AirHeating=new AirStandard.H5057AirHeatingDefinition(AirStandard.H5057AirHeatingTopology.None),
     FrostProtection=new AirStandard.H5057FrostProtectionDefinition(AirStandard.H5057FrostPreheaterControlKind.None,true)};
 Check(Passive(passive)&&Passive(none),"passive reference air treats absent and explicitly inactive sections identically");
 Check(!Passive(processAir)&&!Passive(none with {Humidifier=none.Humidifier! with {Requirement=AirStandard.H5057HumidityRequirement.WithTolerance}})&&
     !Passive(none with {AirHeating=none.AirHeating! with {Topology=AirStandard.H5057AirHeatingTopology.CentralOutdoorAirIndirect}})&&
     !Passive(none with {FrostProtection=none.FrostProtection! with {ControlKind=AirStandard.H5057FrostPreheaterControlKind.Controlled}})&&
     !Passive(none with {SharedFanOwner=new AirStandard.H5057SharedFanOwner("shared",100,new[]{"Z1","Z2"})}),
     "reference passive air rejects active or conflicting humidity, heat, frost and shared owners");
// Verify the actual central H5050 publication boundary, not just its calculator.
var commitMethod=typeof(EawOrchestrationResult).GetMethod("CommitFinalEnergy",BindingFlags.Instance|BindingFlags.NonPublic)!;
var residualProperty=typeof(EawOrchestrationResult).GetProperty("LocalCarrierResiduals",BindingFlags.Instance|BindingFlags.NonPublic)!;
var commitStates=rows.Select(r=>r.PublishedEnergy!).ToArray();
var commitCandidate=new H5050Result(lifecycleInput.Project.RegulatoryContext.BuildingCategory,
    commitStates[0].GrossFloorAreaSquareMetres,1,commitStates,
    Array.Empty<H5050RequirementResult>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),false,false);
{
    var splitRun=new EawOrchestrationResult{Request=lifecycleInput,EffectiveProject=lifecycleInput.Project};
    var holds=(Dictionary<H5050ScenarioKind,string>)typeof(EawOrchestrationResult)
        .GetProperty("ServiceHolds",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(splitRun)!;
    foreach(var item in commitStates.Skip(2))holds.Add(item.Scenario,"independent service unavailable");
    var subset=commitCandidate with {Scenarios=commitStates.Take(2).ToArray()};
    Hold(()=>InvokeInternal(commitMethod,splitRun,commitCandidate),"held state cannot also publish a ledger");
    Hold(()=>InvokeInternal(commitMethod,splitRun,subset with {Scenarios=commitStates.Take(1).ToArray()}),
        "missing service outcome cannot silently disappear");
    Hold(()=>InvokeInternal(commitMethod,splitRun,subset with {SourceSurfaceClosed=true}),
        "partial service set cannot grant source closure");
    InvokeInternal(commitMethod,splitRun,subset);
    Check(splitRun.SixStateProduction.States.Count(s=>s.MonthlyResultAdmitted)==2&&
        splitRun.SixStateProduction.States.Where(s=>!s.MonthlyResultAdmitted).All(s=>s.Holds.Contains(holds[s.Scenario]))&&
        splitRun.SixStateProduction.RkRequirement is null,"partial set preserves independent energy and explicit holds only");
}
var committed=new EawOrchestrationResult{Request=lifecycleInput,EffectiveProject=lifecycleInput.Project};
InvokeInternal(commitMethod,committed,commitCandidate);
var committedResiduals=(IReadOnlyDictionary<H5050ScenarioKind,double>)residualProperty.GetValue(committed)!;
Check(ReferenceEquals(committed.H5050FinalEnergy,commitCandidate)&&committedResiduals.Count==6&&
    committedResiduals.Values.All(r=>r<=1e-8),"single H5050 commit reconciles all six physical carrier ledgers");
Hold(()=>InvokeInternal(commitMethod,committed,commitCandidate),"second H5050 commit rejected");
var altered=commitStates[^1].FinalEnergyDemand.ToArray();
altered[0]+=1;altered[1]-=1;
var rejectedCommit=new EawOrchestrationResult{Request=lifecycleInput,EffectiveProject=lifecycleInput.Project};
var badCommit=commitCandidate with{Scenarios=commitStates.Take(5).Append(commitStates[^1] with{
    FinalEnergyDemand=new MonthlyValues<EnergyKWh>(altered)}).ToArray()};
Hold(()=>InvokeInternal(commitMethod,rejectedCommit,badCommit),"central H5050 commit rejects monthly drift with same annual result");
Check(rejectedCommit.H5050FinalEnergy is null&&residualProperty.GetValue(rejectedCommit) is null,
    "failed late monthly state cannot publish partial result or carrier evidence");
var verifyPrepared=stateSchedule.GetMethod("VerifyPreparedSource",BindingFlags.Static|BindingFlags.NonPublic)!;
void VerifyPrepared(EawCalculationRequest expected,EawCalculationRequest? returned,ClimateBasis inputClimate,ClimateBasis? calculatedClimate)
    =>InvokeInternal(verifyPrepared,null,actualRk,expected,returned,inputClimate,calculatedClimate,CancellationToken.None);
VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Reference,ClimateBasis.Reference);
VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Reference,null);
Check(true,"common executor preserves exact source identity including uncalculated thermal hold");
Hold(()=>VerifyPrepared(lifecycleInput,lifecycleInput with{},ClimateBasis.Reference,ClimateBasis.Reference),"common executor rejects substituted physical request");
Hold(()=>VerifyPrepared(lifecycleInput,null,ClimateBasis.Reference,ClimateBasis.Reference),"common executor rejects missing source");
Hold(()=>VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Site,ClimateBasis.Reference),"common executor rejects changed request climate");
Hold(()=>VerifyPrepared(lifecycleInput,lifecycleInput,ClimateBasis.Reference,ClimateBasis.Site),"common executor rejects changed calculated climate");

// A final Zul energy state and its independent heating basis have separate
// lifecycles; duplicated work within either purpose is still rejected.
var validateWorkRoster=stateSchedule.GetMethod("ValidatePreparedWorkRoster",BindingFlags.Static|BindingFlags.NonPublic)!;
void ValidateWorkRoster(params (H5050ScenarioKind Kind,ClimateBasis? Climate,bool HasFailure,bool IndependentBasis)[] roster)
    =>InvokeInternal(validateWorkRoster,null,(object)roster);
ValidateWorkRoster((zulRk,ClimateBasis.Reference,false,false),(zulRk,ClimateBasis.Reference,false,true));
Check(true,"independent Zul thermal basis cannot collide with final energy state");
Hold(()=>ValidateWorkRoster((zulRk,ClimateBasis.Reference,false,true),(zulRk,ClimateBasis.Reference,false,true)),"duplicate independent thermal basis rejected");
Hold(()=>ValidateWorkRoster((actualRk,ClimateBasis.Reference,false,true)),"Actual cannot claim independent allowable heating basis");
Hold(()=>ValidateWorkRoster((zulRk,ClimateBasis.Site,false,true)),"independent basis must retain its climate");
Hold(()=>ValidateWorkRoster(),"empty work roster rejected");

// Common physical provider binding: use the actual control project's roster,
// not a manufactured generator identity or numerical target.
var physicalBinding=typeof(H5056SharedMonthlyPlan).Assembly.GetType("IVANCALC.Eaw.Orchestration.H505xPhysicalInputBinding",true)!;
var validateBindings=physicalBinding.GetMethod("ValidateServiceBindings",BindingFlags.Static|BindingFlags.NonPublic)!;
var projectForBinding=lifecycleInput.Project;
var heatBindings=projectForBinding.UseZones.Select(z=>new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.EfhGasCombination70_55,"binding control")).ToArray();
void ValidateBindings(IReadOnlyList<H5056HeatingDhwDefinition> heating)
    =>InvokeInternal(validateBindings,null,projectForBinding,heating,
        Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>(),Array.Empty<H5058CoolingDefinition>());
ValidateBindings(heatBindings);
Check(true,"common physical binding accepts multiple zone heating definitions");
Hold(()=>ValidateBindings(heatBindings.Append(heatBindings[0]).ToArray()),"common physical binding rejects duplicate heating owner");
Hold(()=>ValidateBindings(new[]{heatBindings[0] with{ZoneId=new ZoneId("foreign-zone")}}),"common physical binding rejects foreign heating zone");
var localBinding=physicalBinding.GetMethod("RequireLocalHeating",BindingFlags.Static|BindingFlags.NonPublic)!;
Hold(()=>InvokeInternal(localBinding,null,lifecycleInput with{HeatingDhwDefinitions=heatBindings},null),"local operator cannot claim a multi-zone building");

// Generalized plant-set execution: author two single-zone plants using the
// existing Building editor, not a zone-split thermal model or expected output.
// Explicit physical values are test inputs, not inferred from a historical target.
var individualContracts=plan.Rows.Select(row=>{
    var id=new ZoneId(row.ZoneId);
    var draft=new SharedPlantDraft(SharedPlantDraft.Boiler.GasCondensing){
        Source="Master ordinary single-zone stored boiler control",
        CombinedRating=24,HeatingRating=12,Supply=70,Return=55,
        HeatingMain=8,HeatingRiser=4,DhwMain=6,DhwRiser=4,
        Circulation=false,CirculationMain=0,CirculationRiser=0,CylinderVolume=200,
        HeatingMainLocation=H5056PipeLocation.Unconditioned,HeatingRiserLocation=H5056PipeLocation.Unconditioned,
        DhwMainLocation=H5056PipeLocation.Unconditioned,DhwRiserLocation=H5056PipeLocation.Unconditioned,
        CylinderLocation=H5056PipeLocation.Conditioned,
        HeatingMainInsulation=H5056PipeInsulationRatio.ThreeThirds,HeatingRiserInsulation=H5056PipeInsulationRatio.ThreeThirds,
        DhwMainInsulation=H5056PipeInsulationRatio.ThreeThirds,DhwRiserInsulation=H5056PipeInsulationRatio.ThreeThirds,
        CylinderConnectionsInsulated=true};
    var share=new[]{new H5056SharedMonthlyMaterialization.Share(id,1d)};
    var unconditioned=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(share,null,"explicit test allocation");
    var conditioned=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(share,id,"explicit test thermal host");
    return draft.Build(plan with{Rows=new[]{row}},unconditioned,unconditioned,conditioned);
}).ToArray();
var individual=IndependentPlantAuthoring.Parse(IndependentPlantAuthoring.Create(plan,individualContracts));
Check(individual.Groups.Count==plan.Rows.Count&&individual.Groups.All(g=>g.Emissions.Count==1&&g.Owner.BuildingEquipment.Count==5),
    "ordinary editor authors a physical plant for each single zone");
Check(EawFingerprint.Of(IndependentPlantAuthoring.Parse(IndependentPlantAuthoring.Serialize(individual)))==EawFingerprint.Of(individual),
    "single-zone plants retain physical IDs and values on persistence round trip");
var individualRequest=lifecycleInput with{IndependentMonthlyPlantGroups=individual};
var individualPair=H5056IndependentMonthlyPlantGroups.CalculateActualPair(individualRequest);
Check(individualPair.Count==2&&individualPair.All(r=>r.MonthlyDemand!.Zones.Count==plan.Rows.Count&&
    r.H5056DhwPreBalance!.Zones.Count==plan.Rows.Count&&r.H5056HeatingPeriods!.Zones.Count==plan.Rows.Count),
    "single-zone plant groups consume one full-building demand and prebalance in each climate");
foreach(var calculated in individualPair){
    var settled=calculated.IndependentMonthlyPlantSettlement!;
    Check(settled.Groups.Count==individual.Groups.Count&&settled.Groups.All(g=>g.Balance.Boundary.Zones.Count==1)&&
        settled.Groups.Select(g=>g.Balance.Boundary.GeneratorId).Distinct(StringComparer.Ordinal).Count()==individual.Groups.Count,
        "once-only physical generator execution for independent single-zone groups "+calculated.Request.ClimateBasis);
    Check(Enumerable.Range(0,12).All(m=>Near(settled.Actual.HeatingEnergyDemand[m],settled.Groups.Sum(g=>g.Balance.Heb[m]))&&
        Near(settled.Actual.FinalEnergyDemand[m],settled.Actual.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),
        "monthly service and carrier balance for single-zone groups "+calculated.Request.ClimateBasis);
}
var editedIndividual=individual with{Groups=individual.Groups.Select((g,i)=>i==0?g with{
    Physical=g.Physical with{MainLengthMetres=g.Physical.MainLengthMetres+12}}:g).ToArray()};
var editedRun=new At2025EawCalculationOrchestrator().Calculate(individualRequest with{IndependentMonthlyPlantGroups=editedIndividual});
if(editedRun.Exception is not null||editedRun.IndependentMonthlyPlantSettlement is null)
    throw new InvalidOperationException("single-zone physical parameter sensitivity failed",editedRun.Exception);
var originalIndividual=individualPair.Single(r=>r.Request.ClimateBasis==individualRequest.ClimateBasis).IndependentMonthlyPlantSettlement!;
var editedSettlement=editedRun.IndependentMonthlyPlantSettlement;
Check(!originalIndividual.Groups[0].Balance.Heb.ToArray().SequenceEqual(editedSettlement.Groups[0].Balance.Heb.ToArray())&&
    originalIndividual.Groups.Skip(1).Zip(editedSettlement.Groups.Skip(1)).All(x=>x.First.Balance.Heb.ToArray().SequenceEqual(x.Second.Balance.Heb.ToArray())),
    "single-zone plant pipe edit affects only its physical owner");
Hold(()=>individual.ValidateTopology(individual.Groups.SelectMany(g=>g.Emissions.Select(e=>e.Id)).Skip(1)),
    "single-zone grouping does not permit missing served zone");

// The same physical HP operator that the installed full-system calculation
// uses is exercised at its plant boundary with one and two connected zones.
// These are post-loss inlet controls, not replayed historical output vectors.
const string hpControlSource="Master physical HP plant numerical control";
var hpCalendar=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
var hpServices=new H5056PhysicalHeatPumpServices(hpControlSource,H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater);
var hpBaseClimate=individualPair.Single(r=>r.Request.ClimateBasis==ClimateBasis.Site).Climate!;

{
    // Use independently calculated physical climates, not synthetic labels.
    var nativeClimateCheck=typeof(H5056SharedMonthlyPlan).Assembly.GetType(
        "IVANCALC.Eaw.Orchestration.H5050ScenarioMaterializer",true)!
        .GetMethod("ValidateNativeClimate",BindingFlags.Static|BindingFlags.NonPublic)!;
    var rkClimate=individualPair.Single(r=>r.Request.ClimateBasis==ClimateBasis.Reference).Climate!;
    var skClimate=hpBaseClimate;
    InvokeInternal(nativeClimateCheck,null,H5050ScenarioKind.RealReferenceClimate,rkClimate,null);
    InvokeInternal(nativeClimateCheck,null,H5050ScenarioKind.RealSiteClimate,skClimate,null);
    Check(true,"native six-state execution accepts its independently calculated RK and SK climates");
    Hold(()=>InvokeInternal(nativeClimateCheck,null,H5050ScenarioKind.RealReferenceClimate,skClimate,null),
        "native six-state execution rejects a substituted climate");
    InvokeInternal(nativeClimateCheck,null,H5050ScenarioKind.RealReferenceClimate,skClimate,skClimate);
    InvokeInternal(nativeClimateCheck,null,H5050ScenarioKind.RealSiteClimate,skClimate,skClimate);
    Check(true,"explicit non-certifying bridge retains the same physical climate for both labels");
    Hold(()=>InvokeInternal(nativeClimateCheck,null,H5050ScenarioKind.RealReferenceClimate,rkClimate,skClimate),
        "bridge cannot substitute another climate for the declared override");
}

var hpAmplitude=new MonthlyValues<TemperatureDifferenceKelvin>(Enumerable.Repeat(2d,12));
var hpClimate=new ClimateResult(ClimateBasis.Site,
    new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(-5d,12)),
    hpBaseClimate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,hpAmplitude,hpAmplitude,-12,null,
    hpBaseClimate.ClimateRegionCode,hpBaseClimate.Location,Array.Empty<SurfaceIrradiationResult>(),hpBaseClimate.Provenance);
var hpClassification=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"HEAT_PUMP",null,12)
    {IndependentProductionGenerator=true,HeatPumpSourceSinkFamily=hpServices.Family,ConstructionYear=2015};
var hpDefaults=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.EfhGroundwaterHeatPump)) with{
    HeatingFlowTemperatureCelsius=35,HeatingReturnTemperatureCelsius=30,DhwMeanTemperatureCelsius=45};
var hpDistribution=new H5056HeatingDistributionDiagnostics(H5056HeatingDhwPreset.EfhGroundwaterHeatPump,
    hpCalendar.Select((d,m)=>new H5056HeatingCircuitMonthDiagnostics(m+1,"Constant",d,d,1,true,-5,-12,null,null,35,30,32.5,12.5,20,0,0,H5056HeatingCircuitMonthSourceStatus.SourceExactConstantCircuitEq7)).ToArray(),
    false,hpControlSource,hpControlSource);
EawTechnicalSystemModel HpGraph(int count,bool splitHeating=false,double secondSupply=55,H5056PhysicalSecondaryBoiler? secondary=null,bool independentWater=false)
{
    const EawTechnicalService h=EawTechnicalService.SpaceHeating,w=EawTechnicalService.DomesticHotWater;
    EawEnergyPort Port(string id,string owner,EawEnergyPortDirection direction,EawTechnicalService service,EawEnergyPortRole role=EawEnergyPortRole.UsefulService)
        =>new(id,owner,direction,EawEnergyDomain.Thermal,role,service,EawTransferMedium.Water,SourceId:hpControlSource);
    var waterOwner=independentWater?"HP-WATER":"HP";
    var hp=new EawGeneratorUnit("HP","HEAT_PUMP",independentWater?h:h|w,
        independentWater?new[]{Port("HP:H","HP",EawEnergyPortDirection.Output,h)}:new[]{
        Port("HP:H","HP",EawEnergyPortDirection.Output,h),Port("HP:W","HP",EawEnergyPortDirection.Output,w)},
        independentWater?new EawGeneratorCapability[]{new(h,"HP:H",12)}:
        new EawGeneratorCapability[]{new(h,"HP:H",12),new(w,"HP:W",12)},hpControlSource);
    var tank=new EawStorageUnit("HP-TANK","INDIRECT_DHW",w,new[]{
        Port("HP-TANK:in","HP-TANK",EawEnergyPortDirection.Input,w,EawEnergyPortRole.StorageCharge),
        Port("HP-TANK:out","HP-TANK",EawEnergyPortDirection.Output,w,EawEnergyPortRole.StorageDischarge)},200,hpControlSource);
    var circuits=new[]{new EawDistributionCircuit("HP-RH","HYDRONIC",h,EawTransferMedium.Water,
        new[]{Port("HP-RH:in","HP-RH",EawEnergyPortDirection.Input,h,EawEnergyPortRole.SourceEnergy),Port("HP-RH:out","HP-RH",EawEnergyPortDirection.Output,h)},
        35,30,EawThermalQualityClass.Unspecified,null,null,hpControlSource),
        new EawDistributionCircuit("HP-TW","DHW",w,EawTransferMedium.Water,
        new[]{Port("HP-TW:in","HP-TW",EawEnergyPortDirection.Input,w,EawEnergyPortRole.SourceEnergy),Port("HP-TW:out","HP-TW",EawEnergyPortDirection.Output,w)},
        45,null,EawThermalQualityClass.Unspecified,null,null,hpControlSource)};
    if(splitHeating)circuits=circuits.Append(new EawDistributionCircuit("HP-RH2","HYDRONIC",h,EawTransferMedium.Water,
        new[]{Port("HP-RH2:in","HP-RH2",EawEnergyPortDirection.Input,h,EawEnergyPortRole.SourceEnergy),Port("HP-RH2:out","HP-RH2",EawEnergyPortDirection.Output,h)},
        secondSupply,secondSupply-5,EawThermalQualityClass.Unspecified,null,null,hpControlSource)).ToArray();
    var connections=new List<EawSystemConnection>{new("HP-L1","HP:H","HP-RH:in",h,hpControlSource),
        new("HP-L2",waterOwner+":W","HP-TANK:in",w,hpControlSource),new("HP-L3","HP-TANK:out","HP-TW:in",w,hpControlSource)};
    if(splitHeating)connections.Add(new("HP-L4","HP:H","HP-RH2:in",h,hpControlSource));
    var emissions=new List<EawEmissionSystem>();var assignments=new List<EawZoneEmissionAssignment>();
    foreach(var i in Enumerable.Range(1,count))
    {
        foreach(var service in new[]{h,w})
        {
            var id="HP-Z"+i+"-"+service;
            emissions.Add(new(id,"TEST.EMISSION",service,EawEmissionSupplyMode.Circuit,
                new[]{Port(id+":in",id,EawEnergyPortDirection.Input,service)},hpControlSource));
            assignments.Add(new(new ZoneId("HP-Z"+i),id,service,EawEmissionAllocationMode.FullService,null,null,hpControlSource));
            connections.Add(new("LINK:"+id,service==h?(splitHeating&&i==2?"HP-RH2:out":"HP-RH:out"):"HP-TW:out",id+":in",service,hpControlSource));
        }
    }
    var units=new List<EawGeneratorUnit>{hp};var policies=new List<EawDispatchPolicy>();
    if(secondary is not null)
    {
        var bid=secondary.GeneratorId;
        units.Add(new(bid,"GAS_BOILER",h,new[]{Port(bid+":out",bid,EawEnergyPortDirection.Output,h)},
            new EawGeneratorCapability[]{new(h,bid+":out",secondary.NominalThermalKw)},hpControlSource));
        foreach(var c in circuits.Where(c=>c.Services==h))connections.Add(new("LINK:"+bid+":"+c.Id,bid+":out",c.Id+":in",h,hpControlSource));
        policies.Add(new("HP-DISPATCH",secondary.Dispatch==H5056PhysicalBivalentDispatch.Alternative?EawDispatchMode.BivalentAlternative:EawDispatchMode.BivalentParallel,
            Array.Empty<EawDispatchServicePriority>(),new EawGeneratorDispatchPriority[]{new("HP",independentWater?h:h|w,0),new(bid,h,1)},
            new EawDispatchConstraint[]{new(EawDispatchConstraintKind.BalancePointTemperature,secondary.BivalenceCelsius,"degC",hpControlSource)},hpControlSource));
    }
    if(independentWater)
    {
        units.Add(new(waterOwner,"HEAT_PUMP",w,new[]{Port(waterOwner+":W",waterOwner,EawEnergyPortDirection.Output,w)},
            new EawGeneratorCapability[]{new(w,waterOwner+":W",12)},hpControlSource));
        var heatingPlant=new EawPlant("HP-PLANT","HEAT_PUMP_PLANT",h,units.Where(u=>u.Id!=waterOwner).Select(u=>u.Id).ToArray(),Array.Empty<string>(),
            circuits.Where(c=>c.Services==h).Select(c=>c.Id).ToArray(),secondary is null?null:"HP-DISPATCH",hpControlSource);
        var waterPlant=new EawPlant("HP-WATER-PLANT","HEAT_PUMP_PLANT",w,new[]{waterOwner},new[]{"HP-TANK"},
            new[]{"HP-TW"},null,hpControlSource);
        return new("1",emissions,assignments,circuits,units,new[]{tank},new[]{heatingPlant,waterPlant},connections,policies,hpControlSource);
    }
    var plant=new EawPlant("HP-PLANT","HEAT_PUMP_PLANT",h|w,units.Select(u=>u.Id).ToArray(),new[]{"HP-TANK"},circuits.Select(c=>c.Id).ToArray(),
        secondary is null?null:"HP-DISPATCH",hpControlSource);
    return new("1",emissions,assignments,circuits,units,new[]{tank},new[]{plant},connections,policies,hpControlSource);
}
H5056PhysicalHeatPumpPlant.ZoneInlet[] HpLoads(int count)
    =>Enumerable.Range(1,count).Select(i=>new H5056PhysicalHeatPumpPlant.ZoneInlet(new ZoneId("HP-Z"+i),ClimateBasis.Site,
        new MonthlyValues<EnergyKWh>(Enumerable.Repeat(120d/count,12)),new MonthlyValues<EnergyKWh>(Enumerable.Repeat(60d/count,12)),
        hpCalendar,24,20,H5056EmitterType.SurfaceHeating,100d/count,hpControlSource+":"+i)).ToArray();
var hpGraphOne=HpGraph(1);var hpGraphTwo=HpGraph(2);
void CheckSharedMultiCircuitDispatch()
{
    var sharedGraph=HpGraph(2,true);
    var physicalServices=hpServices with{SourceAuxiliary=new H5056PhysicalSourceAuxiliary(hpControlSource,3,true,1)};
    H5056PhysicalHeatPumpPlant.CircuitInlet Inlet(string id,EawTechnicalService service,double heat,double sink,double dayFraction)
        =>new(id,service,new MonthlyValues<EnergyKWh>(Enumerable.Repeat(heat,12)),Enumerable.Repeat(sink,12).ToArray(),
            hpCalendar.Select(x=>x*dayFraction).ToArray(),24,20,true,hpControlSource);
    var heating=Inlet("HP-RH",EawTechnicalService.SpaceHeating,60,35,1);
    var second=Inlet("HP-RH2",EawTechnicalService.SpaceHeating,60,55,.8);
    var water=Inlet("HP-TW",EawTechnicalService.DomesticHotWater,60,45,1);
    var state=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(sharedGraph,"HP",physicalServices,hpClassification,hpClimate,hpClimate,new[]{heating,second,water});
    Check(state.NominalKw==12&&Near(state.Heat("HP-RH").AnnualSum,720)&&Near(state.Heat("HP-RH2").AnnualSum,720)&&Near(state.Heat("HP-TW").AnnualSum,720)&&
        state.Intervals.GroupBy(x=>(x.Month,x.DailyClass,x.HourlyClass)).All(x=>x.Sum(y=>y.ActualHours)<=x.First().CalendarHours+1e-8),
        "one physical compressor closes three circuit heat loads and the common runtime calendar");
    Check(state.Intervals.Where(x=>x.CircuitId=="HP-RH2").All(x=>x.SinkCelsius==55)&&
        state.Electricity("HP-RH2").AnnualSum>state.Electricity("HP-RH").AnnualSum,
        "distinct sink temperatures change actual circuit drive without averaging");
    // Two independent compressors on one building graph: no duplicate
    // cylinder, no shared occupancy between physically distinct machines.
    var independentGraph=HpGraph(1,independentWater:true);
    var rh=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(independentGraph,"HP",physicalServices,hpClassification,hpClimate,hpClimate,new[]{heating});
    var tw=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(independentGraph,"HP-WATER",physicalServices,hpClassification,hpClimate,hpClimate,new[]{water});
    var rhControl=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(hpGraphOne,"HP",physicalServices,hpClassification,hpClimate,hpClimate,
        new[]{heating,water with{RequiredHeat=MonthlyValues<EnergyKWh>.Zero}});
    var twControl=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(hpGraphOne,"HP",physicalServices,hpClassification,hpClimate,hpClimate,
        new[]{heating with{RequiredHeat=MonthlyValues<EnergyKWh>.Zero},water});
    Check(rh.GeneratorId=="HP"&&tw.GeneratorId=="HP-WATER"&&rh.PlantId!=tw.PlantId&&
        rh.Intervals.Count>0&&tw.Intervals.Count>0&&
        rh.Intervals.All(x=>x.Service==EawTechnicalService.SpaceHeating)&&
        tw.Intervals.All(x=>x.Service==EawTechnicalService.DomesticHotWater)&&
        Enumerable.Range(0,12).All(m=>Near(rh.Heat("HP-RH")[m],heating.RequiredHeat[m])&&
            Near(tw.Heat("HP-TW")[m],water.RequiredHeat[m])&&
            Near(rh.Electricity("HP-RH")[m],rhControl.Electricity("HP-RH")[m])&&
            Near(tw.Electricity("HP-TW")[m],twControl.Electricity("HP-TW")[m])),
        "independent service-owned compressors close heat and drive without fictitious shared storage or occupancy");
    foreach(var dispatched in new[]{rh,tw})
        Check(dispatched.Intervals.GroupBy(x=>(x.Month,x.DailyClass,x.HourlyClass)).All(x=>
            x.Sum(y=>y.ActualHours)<=x.First().CalendarHours+1e-8)&&
            dispatched.Intervals.All(x=>Near(x.DeliveredHeat,x.CompressorDrive+x.EnvironmentalHeat)),
            "independent compressor calendar and energy conservation "+dispatched.GeneratorId);
    Hold(()=>H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(independentGraph,"HP",physicalServices,hpClassification,hpClimate,hpClimate,new[]{heating,water}),
        "unconnected DHW load cannot be assigned to heating-only compressor");
    Hold(()=>H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(independentGraph,"HP-WATER",physicalServices,hpClassification,hpClimate,hpClimate,new[]{heating}),
        "unconnected heating load cannot be assigned to DHW-only compressor");
    var same=second with{SinkCelsius=heating.SinkCelsius,HeatingDays=heating.HeatingDays};
    var split=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(HpGraph(2,true,35),"HP",physicalServices,hpClassification,hpClimate,hpClimate,new[]{heating,same,water});
    var merged=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(hpGraphTwo,"HP",physicalServices,hpClassification,hpClimate,hpClimate,
        new[]{heating with{RequiredHeat=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(120d,12))},water});
    Check(Enumerable.Range(0,12).All(m=>Near(split.Electricity("HP-RH")[m]+split.Electricity("HP-RH2")[m],merged.Electricity("HP-RH")[m])&&
        Near(split.Electricity("HP-TW")[m],merged.Electricity("HP-TW")[m])),"identical circuit partition preserves compressor and source drive");
    Hold(()=>H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(sharedGraph,"HP",physicalServices,hpClassification,hpClimate,hpClimate,new[]{heating,water}),
        "missing physical circuit cannot disappear at generation boundary");
    Hold(()=>H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(sharedGraph,"HP",physicalServices,hpClassification,hpClimate,hpClimate,
        new[]{heating with{RequiredHeat=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(100000d,12))},second,water}),
        "shared compressor capacity exhaustion fails without clipping");
    var backup=new H5056PhysicalSecondaryBoiler("BACKUP","BACKUP",new(H5056Section18FuelClass.Gaseous,
        H5056Section18BoilerFamily.Condensing,2015,12),-2,.03,H5056BivalenceClassOwner.AdditionalGenerator,true,H5056PhysicalBivalentDispatch.Alternative);
    var air=physicalServices with{SourceKind=H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,
        SourceAuxiliary=new H5056PhysicalSourceAuxiliary(hpControlSource,3,true,1,.05)};
    var airClassification=hpClassification with{HeatPumpSourceSinkFamily=air.Family};
    var boilerBoundary=new H5056PhysicalHeatPumpPlant.SecondaryOperatingBoundary(hpCalendar,24,Enumerable.Repeat(52.5,12).ToArray(),100,20,hpControlSource);
    foreach(var declaredBackup in new[]{backup,backup with{Dispatch=H5056PhysicalBivalentDispatch.ParallelDegreeDays,ExactClassOwner=H5056BivalenceClassOwner.HeatPump},
        backup with{Dispatch=H5056PhysicalBivalentDispatch.ParallelDegreeDays,ExactClassOwner=H5056BivalenceClassOwner.HeatPump,
            ParallelRuntimePolicy=H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration}})
    {
        var separate = HpGraph(2,true,55,declaredBackup,independentWater:true);
        var heatingServices = air with { SecondaryBoiler = declaredBackup };
        var heatingOnly = H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(separate,"HP",heatingServices,
            airClassification,hpClimate,hpClimate,new[]{heating,second},.40,boilerBoundary);
        Hold(()=>H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(separate,"HP",heatingServices,
            airClassification,hpClimate,hpClimate,new[]{heating,second,water},.40,boilerBoundary),
            "independent cylinder cannot charge from the hybrid");
        var hybrid=H5056PhysicalHeatPumpPlant.CalculateMultiCircuit(HpGraph(2,true,55,declaredBackup),"HP",air with{SecondaryBoiler=declaredBackup},
            airClassification,hpClimate,hpClimate,new[]{heating,second,water},.40,boilerBoundary);
        Check(heatingOnly.Intervals.All(row=>row.Service==EawTechnicalService.SpaceHeating) &&
            heatingOnly.SecondaryMonths!.All(row=>row.DhwLoss==0 && row.MeanBoilerTemperature==52.5) &&
            Enumerable.Range(0,12).All(i=>Near(heatingOnly.Gas[i],hybrid.Gas[i]) &&
                Near(heatingOnly.SecondaryDrive[i],hybrid.SecondaryDrive[i]) &&
                Near(heatingOnly.Heat("HP-RH")[i]+heatingOnly.Heat("HP-RH2")[i],120)),
            "independent water plant leaves heating backup duty, standby and drive invariant "+declaredBackup.Dispatch);
        Check(hybrid.SecondaryMonths!.Count==12&&hybrid.SecondaryGeneratorId=="BACKUP"&&hybrid.Gas.AnnualSum>0&&hybrid.Biomass.AnnualSum==0&&
            Near(hybrid.Heat("HP-RH").AnnualSum,720)&&Near(hybrid.Heat("HP-RH2").AnnualSum,720)&&Near(hybrid.Heat("HP-TW").AnnualSum,720)&&
            hybrid.SecondaryClasses!.Sum(x=>x.Heat)>0&&hybrid.Intervals.GroupBy(x=>(x.Month,x.DailyClass,x.HourlyClass)).All(x=>x.Sum(y=>y.ActualHours)<=x.First().CalendarHours+1e-8),
            "one physical secondary boiler and compressor with separate circuit sinks "+declaredBackup.Dispatch+"/"+declaredBackup.ParallelRuntimePolicy);
        Check(Near(hybrid.SecondaryDrive.AnnualSum,hybrid.SecondaryMonths.Sum(x=>x.RuntimeHours)*declaredBackup.ExternalDriveKw),
            "shared boiler auxiliary posted once");
    }
}
CheckSharedMultiCircuitDispatch();
{
    var hybridFamily=H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler;
    Check(H5056HeatingStorageCatalog.TryResolve(hybridFamily,null,out var storedRow),"registered heating equipment");
    Hold(()=>H5056HeatingStorageCatalog.BindHeatPumpStores(storedRow,"shared","shared"),
        "one physical tank cannot claim two independent identities");
    var bufferRow=H5056HeatingStorageCatalog.BindHeatPumpStores(storedRow,"heating","dhw");
    Check(bufferRow.TemperatureRoute==H5056HeatingStorageTemperatureRoute.SeparateHeatingBufferOnCombinedHeatPumpUnresolved,
        "Table 47 heating buffer is separate from the DHW cylinder");
    Hold(()=>H5056HeatingStorageCatalog.OperatingTemperatureCelsius(bufferRow,40),
        "do not substitute a boiler or combined tank temperature");
    var declaredBuffer=new H5056HeatingStorageAuthoringDefinition(ExplicitMeanStorageTemperatureCelsius:43,
        SourceId:"test project buffer"){PhysicalStorageId="independent-buffer"};
    Check(H5056HeatingStorageCatalog.TryResolve(hybridFamily,declaredBuffer,out var authoredBuffer)&&
        !H5056HeatingStorageCatalog.BindHeatPumpStores(authoredBuffer,"heating","dhw").SourceTranscribed&&H5056HeatingStorageCatalog.OperatingTemperatureCelsius(authoredBuffer,40)==43,
        "explicit project temperature remains distinct from Table 33 authority");
}
{
    var sharedTemperature=H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(300,100,40);
    Check(sharedTemperature.HasValue&&Near(sharedTemperature.Value,45)&&
        H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(0,100,35)==60&&
        H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(0,0,35) is null,
        "Annex C uses resolved return and useful demands, zero demand supplies no temperature");
    var duty=H5056TwoPipeEquationAuthority.Part2Runtime(300,100,100,1,720);
    Check(Near(duty.RuntimeHours,720*400d/620)&&Near(duty.EquationResidualKWh,0),
        "Part 2 shared loss is weighted once on the monthly exchanger calendar");
    Hold(()=>H5056TwoPipeEquationAuthority.RequirePhysicalCalendar(
        H5056TwoPipeEquationAuthority.Part2Runtime(600,100,100,1,720)),"reject shared exchanger overrun");
}
{
    var backupDispatch=new H5056PhysicalSecondaryBoiler("DISPATCH-BACKUP","DISPATCH-BACKUP",new(H5056Section18FuelClass.Gaseous,
        H5056Section18BoilerFamily.Condensing,2015,12),-2,.03,H5056BivalenceClassOwner.AdditionalGenerator,true,H5056PhysicalBivalentDispatch.Alternative);
    // Shared normative bivalent allocation: 25 degree-days at -5 C,
    // a 22 K capped primary contribution, one day, 100 total degree-days.
    Check(Near(backupDispatch.AllocateHeatingClass(-5,400,25,100,1,20),100)&&
        Near(backupDispatch.AllocateHeatingClass(-2,400,22,100,1,20),88)&&
        backupDispatch.AllocateHeatingClass(5,400,15,100,1,20)==0,
        "shared alternative degree-day allocation and exact secondary equality");
    var alternativeSplit=backupDispatch.DispatchHeatingClass(-5,400,100,1,20,10);
    Check(alternativeSplit.Primary==0&&Near(alternativeSplit.Secondary,100),"alternative heating class belongs to the boiler");
    Hold(()=>backupDispatch.DispatchHeatingClass(-5,400,100,1,20,8),
        "a common boiler calendar cannot extend an eight-hour circuit at 12 kW to deliver 100 kWh");
    var primaryEquality=backupDispatch with{ExactClassOwner=H5056BivalenceClassOwner.HeatPump};
    Check(primaryEquality.AllocateHeatingClass(-2,400,22,100,1,20)==0,
        "shared alternative degree-day allocation preserves primary equality");
    var parallelAllocation=primaryEquality with{Dispatch=H5056PhysicalBivalentDispatch.ParallelDegreeDays};
    var split=parallelAllocation.DispatchHeatingClass(-5,400,100,1,20,8);
    Check(Near(split.Primary,88)&&Near(split.Secondary,12),"parallel heat conserved before conversion");
    Check(Near(parallelAllocation.AllocateHeatingClass(-5,400,25,100,1,20),12)&&
        parallelAllocation.AllocateHeatingClass(-2,400,22,100,1,20)==0&&
        Near(parallelAllocation.AllocateHeatingClass(-5,200,25,100,1,20)+
            parallelAllocation.AllocateHeatingClass(-5,200,25,100,1,20),12),
        "shared parallel degree-day excess and identical circuit partition invariance");
    Check(parallelAllocation.AllocateHeatingClass(-5,0,0,0,0,20)==0,
        "shared degree-day allocation retains zero-demand calendar");
    Hold(()=>parallelAllocation.AllocateHeatingClass(-5,400,25,0,1,20),
        "positive heating cannot be allocated without a resolved degree-day basis");
    var hybridGraph=HpGraph(2,true,55,backupDispatch);
    var hybridTopology=EawTechnicalSystemTopologyResolver.Resolve(hybridGraph);
    var serviceBindings=EawCanonicalGeneratorDispatch.BindServices(hybridTopology,
        new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.DomesticHotWater});
    var heatBinding=serviceBindings.First(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
    var waterBindings=serviceBindings.Where(b=>b.Path.Service==EawTechnicalService.DomesticHotWater).ToArray();
    Check(serviceBindings.Count==4&&heatBinding.Candidates.Select(c=>c.GeneratorId).SequenceEqual(new[]{"HP","DISPATCH-BACKUP"})&&
        waterBindings.All(b=>b.Candidates.Count==1&&b.Candidates[0].GeneratorId=="HP"),
        "common service roster retains bivalent heating and primary-only DHW ownership");
    var available=new[]{new EawGeneratorDispatch.Capacity("HP",8),new EawGeneratorDispatch.Capacity("DISPATCH-BACKUP",5)};
    var below=heatBinding.AllocateTemperaturePriority(10,-5,true,available);
    var above=heatBinding.AllocateTemperaturePriority(10,5,true,available);
    Check(below.DeliveredTo("HP")==0&&below.DeliveredTo("DISPATCH-BACKUP")==5&&below.UnservedEnergy==5&&
        above.DeliveredTo("HP")==8&&above.DeliveredTo("DISPATCH-BACKUP")==0&&above.UnservedEnergy==2,
        "alternative bivalence keeps inactive machine and exposes unmet load");
    var parallelGraph=HpGraph(2,true,55,backupDispatch with{
        Dispatch=H5056PhysicalBivalentDispatch.ParallelDegreeDays,ExactClassOwner=H5056BivalenceClassOwner.HeatPump});
    var parallelBinding=EawCanonicalGeneratorDispatch.BindServices(EawTechnicalSystemTopologyResolver.Resolve(parallelGraph),
        new[]{EawTechnicalService.SpaceHeating}).First();
    var allocated=parallelBinding.AllocateTemperaturePriority(10,-5,false,available);
    Check(allocated.DeliveredTo("HP")==8&&allocated.DeliveredTo("DISPATCH-BACKUP")==2&&allocated.UnservedEnergy==0,
        "parallel bivalence dispatches backup only for residual available energy");
    var intervalTopology=EawTechnicalSystemTopologyResolver.Resolve(parallelGraph);
    var heatPaths=intervalTopology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating).ToArray();
    var intervalRequests=heatPaths.Select((p,i)=>new EawCanonicalGeneratorDispatch.IntervalRequest(
        "RH-"+i,p,10,-5,false)).ToArray();
    var commonDispatch=EawCanonicalGeneratorDispatch.AllocatePriorityInterval(intervalTopology,intervalRequests,available);
    Check(commonDispatch.Services.Count==2&&Near(commonDispatch.Services.Sum(x=>x.Allocation.Deliveries.Sum(y=>y.Energy)),13)&&
        Near(commonDispatch.Services.Sum(x=>x.Allocation.UnservedEnergy),7)&&commonDispatch.Remaining.All(x=>x.AvailableEnergy==0),
        "two physical heating branches share one bivalent generator budget");
    Hold(()=>EawCanonicalGeneratorDispatch.AllocatePriorityInterval(intervalTopology,
        new[]{intervalRequests[0],intervalRequests[0]},available),"duplicate physical service path cannot spend generator budget twice");
    Hold(()=>EawCanonicalGeneratorDispatch.AllocatePriorityInterval(intervalTopology,intervalRequests,available.Take(1)),
        "whole interval requires exact connected generator capacity roster");
    var sharedBudget=EawGeneratorDispatch.AllocatePriorityServices(available,new[]{
        new EawGeneratorDispatch.ServiceRequest("DHW",6,new[]{"HP"}),
        new EawGeneratorDispatch.ServiceRequest("RH",10,new[]{"HP","DISPATCH-BACKUP"})});
    Check(sharedBudget.Services[0].Allocation.DeliveredTo("HP")==6&&
        sharedBudget.Services[1].Allocation.DeliveredTo("HP")==2&&
        sharedBudget.Services[1].Allocation.DeliveredTo("DISPATCH-BACKUP")==5&&
        sharedBudget.Services[1].Allocation.UnservedEnergy==3,
        "explicit DHW-first interval cannot reuse compressor availability for heating");
    Hold(()=>EawGeneratorDispatch.AllocatePriorityServices(available,new[]{
        new EawGeneratorDispatch.ServiceRequest("RH",10,new[]{"HP","foreign"})}),
        "unconnected generator cannot serve an interval request");
    Hold(()=>heatBinding.AllocateTemperaturePriority(10,-5,true,available.Take(1)),
        "bivalent interval cannot silently omit the backup");
    Hold(()=>parallelBinding.AllocateTemperaturePriority(10,-5,false,new[]{
        available[0],available[1] with {AvailableEnergy=-1}}),
        "bivalent interval rejects invalid availability");
}
var dhwOnlyGraph=hpGraphOne with{ZoneEmissionAssignments=hpGraphOne.ZoneEmissionAssignments.Where(a=>a.Service==EawTechnicalService.DomesticHotWater).ToArray()};
var dhwOnlyTopology=EawTechnicalSystemTopologyResolver.Resolve(dhwOnlyGraph);
var dhwOnlyZone=dhwOnlyGraph.ZoneEmissionAssignments.Single().ZoneId;
Check(dhwOnlyTopology.IsTopologicallyResolved&&dhwOnlyTopology.Paths.Single().IsComplete&&
    !dhwOnlyGraph.IsHeated(dhwOnlyZone)&&!dhwOnlyGraph.IsCooled(dhwOnlyZone)&&
    !dhwOnlyTopology.IsHeated(dhwOnlyZone)&&!dhwOnlyTopology.IsCooled(dhwOnlyZone),
    "DHW-only terminal is a resolved physical service without space conditioning");
Hold(()=> (dhwOnlyGraph.ZoneEmissionAssignments.Single() with{Service=EawTechnicalService.DomesticHotWater|EawTechnicalService.SpaceHeating}).Validate(),
    "combined zone terminal service assignment remains invalid");
var hpOne=H5056PhysicalHeatPumpPlant.BindGraph(hpGraphOne,"HP",HpLoads(1),hpServices);
var hpTwo=H5056PhysicalHeatPumpPlant.BindGraph(hpGraphTwo,"HP",HpLoads(2),hpServices);
Check(hpTwo.GraphBound&&hpTwo.Zones.Count==2&&hpTwo.NominalKw==12&&hpTwo.CylinderLitres==200&&hpTwo.BufferLitres==0,
    "one physical HP and cylinder retained across two zone connections");
Check(hpOne.Loads.For(EawTechnicalService.SpaceHeating).ToArray().SequenceEqual(hpTwo.Loads.For(EawTechnicalService.SpaceHeating).ToArray())&&
    hpOne.Loads.For(EawTechnicalService.DomesticHotWater).ToArray().SequenceEqual(hpTwo.Loads.For(EawTechnicalService.DomesticHotWater).ToArray()),
    "zone split preserves separate aggregate heating and DHW inlets");
var hpAssembly=typeof(H5056PhysicalHeatPumpPlant).Assembly;
var hpCalculator=hpAssembly.GetType("IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpGenerationCalculator",true)!;
var hpFrequencyType=hpAssembly.GetType("IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpTemperatureFrequencyInput",true)!;
var hpFrequency=Activator.CreateInstance(hpFrequencyType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
    new object[]{hpAmplitude,hpAmplitude,hpClimate.ClimateRegionCode,false,hpControlSource,hpControlSource},null)!;
var hpSolve=hpCalculator.GetMethod("CalculatePhysicalPlant",BindingFlags.Static|BindingFlags.NonPublic)!;
object SolveHp(H5056PhysicalHeatPumpPlant.Prepared prepared)=>InvokeInternal(hpSolve,null,prepared,hpClassification,hpDefaults,hpClimate,hpDistribution,hpFrequency,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit)!;
object SolveWithCalendar(int zones,double fraction,double hours)
{
    var days=hpCalendar.Select(d=>d*fraction).ToArray();
    var plant=H5056PhysicalHeatPumpPlant.BindGraph(HpGraph(zones),"HP",
        HpLoads(zones).Select(r=>r with{HeatingDays=days,DailyHeatingHours=hours}).ToArray(),hpServices);
    var circuit=hpDistribution with{Months=hpDistribution.Months.Select((m,i)=>m with{
        HeatingDays=days[i],HeatingPeriodFraction=fraction}).ToArray()};
    return InvokeInternal(hpSolve,null,plant,hpClassification,hpDefaults,hpClimate,circuit,hpFrequency,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit)!;
}
Hold(()=>H5056PhysicalHeatPumpPlant.BindGraph(hpGraphTwo,"HP",
    HpLoads(2).Select((r,i)=>i==0?r:r with{DailyHeatingHours=12}).ToArray(),hpServices),
    "different daily heating durations cannot use the first zone calendar");
var hpResultOne=SolveHp(hpOne);var hpResultTwo=SolveHp(hpTwo);
MonthlyValues<EnergyKWh> HpVector(object result,string name)=>(MonthlyValues<EnergyKWh>)result.GetType().GetProperty(name)!.GetValue(result)!;
foreach(var name in new[]{"FinalEnergyElectricityHeating","FinalEnergyElectricityDhw","EnvironmentalYieldHeating","EnvironmentalYieldDhw","HeatPumpDeliveredHeating"})
    Check(HpVector(hpResultOne,name).ToArray().SequenceEqual(HpVector(hpResultTwo,name).ToArray()),"single compressor exact zone partition parity "+name);
Check(Enumerable.Range(0,12).All(m=>Near(HpVector(hpResultTwo,"FinalEnergyElectricityHeating")[m]+HpVector(hpResultTwo,"EnvironmentalYieldHeating")[m],120)&&
    Near(HpVector(hpResultTwo,"FinalEnergyElectricityDhw")[m]+HpVector(hpResultTwo,"EnvironmentalYieldDhw")[m],60)),"shared HP first-law closure for both services");
{
    const H5056HeatingDhwPreset template=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
    var heatingNetwork=H5056HeatingDistributionCatalog.Resolve(template) with{
        DesignFlowTemperatureCelsius=35,DesignReturnTemperatureCelsius=30,EmitterType=H5056EmitterType.SurfaceHeating,
        CircuitControlMode=H5056HeatingCircuitControlMode.Constant,Source=hpControlSource};
    var waterNetwork=H5056DhwLossCatalog.Resolve(template) with{
        StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasElectricImmersionHeater=false,
        StorageVolumeLitres=200,GrossFloorAreaPerSystemSquareMetres=null,BranchLengthMetres=0,
        DistributionLengthMetres=3,RiserLengthMetres=2,CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,
        Source=hpControlSource};
    var pumps=H5056AuxiliaryEnergyCatalog.Resolve(template) with{Source=hpControlSource};
    var outdoors=hpClimate.MonthlyOutdoorTemperatureCelsius.ToArray();
    var water=H5056DhwLossCalculator.Calculate(template,waterNetwork,120,100,hpCalendar,24,outdoors,20);
    var clock=new H5056SharedMonthlyBoiler.Timebase(hpCalendar,hpCalendar,24,Enumerable.Repeat(32.5,12).ToArray(),
        outdoors,water.MeanPipeTemperatureCelsius.ToArray(),100,20,20,water.StorageMeanTemperatureCelsius,200,1,hpControlSource);
    MonthlyValues<EnergyKWh> Flat(double value)=>new(Enumerable.Repeat(value,12));
    var owners=HpLoads(2);
    var thermal=owners.Select((r,i)=>new H5056PhysicalHeatPumpPlant.ThermalZone(
        new HpNetwork.ZoneThermal(r.ZoneId,Flat(150),Flat(10),Enumerable.Repeat(2d,12).ToArray(),
            Flat(0),Flat(0),Flat(0),Flat(i==0?15:45),Flat(1),Flat(0),Flat(0)),50,r.SourceId)).ToArray();
    HpNetwork.Component Element(string id,int recipient)=>new(id,new[]{
        new HpNetwork.Share(owners[0].ZoneId,.25),new HpNetwork.Share(owners[1].ZoneId,.75)},owners[recipient].ZoneId,hpControlSource);
    var physicalNetwork=new HpNetwork.PhysicalInput(heatingNetwork,4,2,waterNetwork,120,24,Enumerable.Repeat(25d,12).ToArray(),
        Element("HP-RH",0),Element("HP-TW",1),Element("HP-TANK",0)){LocalDhwOutlets=true};
    H5056PhysicalHeatPumpPlant.CoupledPlant Couple(HpNetwork.PhysicalInput network)=>
        H5056PhysicalHeatPumpPlant.BindCoupled(hpGraphTwo,"HP",ClimateBasis.Site,clock,pumps,network,thermal,
            hpServices with{SourceAuxiliary=new H5056PhysicalSourceAuxiliary(hpControlSource,3,true,1)});
    var coupled=Couple(physicalNetwork);
    var shifted=Couple(physicalNetwork with{DhwStorage=Element("HP-TANK",1)});
    var generated=H5056PhysicalHeatPumpPlant.CalculateCoupled(coupled,hpClassification,hpDefaults,hpClimate,hpClimate,hpDistribution);
    Check(generated.SourceDriveHeating.AnnualSum>0&&generated.SourceDriveDhw.AnnualSum>0&&
        generated.NetworkElectricity.AnnualSum>0&&Near(generated.TotalElectricity.AnnualSum,
        generated.CompressorHeating.AnnualSum+generated.CompressorDhw.AnnualSum+generated.NetworkElectricity.AnnualSum+
        generated.SourceDriveHeating.AnnualSum+generated.SourceDriveDhw.AnnualSum)&&
        !generated.StatutoryAdmission,"network pumps posted once alongside compressor electricity");
    Hold(()=>H5056PhysicalHeatPumpPlant.CalculateCoupled(coupled,hpClassification,hpDefaults,hpClimate,hpClimate,
        hpDistribution with{Months=hpDistribution.Months.Select(m=>m with{MeanHeatingCircuitTemperatureCelsius=30}).ToArray()}),
        "generation and upstream distribution must share the same thermal boundary");
    Check(coupled.Services.Zones[0].HeatingInlet.AnnualSum<shifted.Services.Zones[0].HeatingInlet.AnnualSum&&
        coupled.Services.Zones[1].HeatingInlet.AnnualSum>shifted.Services.Zones[1].HeatingInlet.AnnualSum&&
        coupled.Plant.Loads.For(EawTechnicalService.DomesticHotWater).ToArray().SequenceEqual(shifted.Plant.Loads.For(EawTechnicalService.DomesticHotWater).ToArray()),
        "moving tank recovery changes only the host heat balance, preserving DHW");
    Check(Enumerable.Range(0,12).All(m=>
        Near(generated.CompressorHeating[m]+generated.EnvironmentHeating[m],
            coupled.Services.Zones.Sum(z=>z.HeatingInlet[m]))&&
        Near(generated.CompressorDhw[m]+generated.EnvironmentDhw[m],
            62+water.DistributionLosses[m]+water.StorageLosses[m])),
        "coupled generation balances heating and posts the shared water network once");
    Hold(()=>Couple(physicalNetwork with{DhwStorage=Element("OTHER",0)}),"unconnected storage rejected");

    // Add one physical heating buffer upstream of the common circuit. Reuse
    // the same compressor, zone loads, tank and source drive.
    const string bufferId="HP-BUFFER";
    const EawTechnicalService h=EawTechnicalService.SpaceHeating;
    var bufferNode=new EawStorageUnit(bufferId,"HEATING_BUFFER",h,new[]{
        new EawEnergyPort(bufferId+":in",bufferId,EawEnergyPortDirection.Input,EawEnergyDomain.Thermal,EawEnergyPortRole.StorageCharge,h,EawTransferMedium.Water,SourceId:hpControlSource),
        new EawEnergyPort(bufferId+":out",bufferId,EawEnergyPortDirection.Output,EawEnergyDomain.Thermal,EawEnergyPortRole.StorageDischarge,h,EawTransferMedium.Water,SourceId:hpControlSource)},200,hpControlSource);
    var bufferGraph=hpGraphTwo with{
        StorageUnits=hpGraphTwo.StorageUnits.Append(bufferNode).ToArray(),
        Plants=hpGraphTwo.Plants.Select(p=>p with{StorageUnitIds=p.StorageUnitIds.Append(bufferId).ToArray()}).ToArray(),
        Connections=hpGraphTwo.Connections.Where(c=>c.Id!="HP-L1").Concat(new[]{
            new EawSystemConnection("HP-B1","HP:H",bufferId+":in",h,hpControlSource),
            new EawSystemConnection("HP-B2",bufferId+":out","HP-RH:in",h,hpControlSource)}).ToArray()};
    var bufferInput=new H5056HeatingStorageInput(H5056HeatingStorageAgeClass.From1994,
        H5056HeatingStorageSizingRoute.ExplicitVolume,H5056HeatingStorageTemperatureRoute.Explicit,
        H5056PipeLocation.Conditioned,true,false,true,false,true,200,40,false,hpControlSource);
    var bufferNetwork=physicalNetwork with{Buffer=new HpNetwork.HeatingBuffer(Element(bufferId,0),bufferInput,12)};
    H5056PhysicalHeatPumpPlant.CoupledPlant WithBuffer(HpNetwork.PhysicalInput network,EawTechnicalSystemModel graph)=>
        H5056PhysicalHeatPumpPlant.BindCoupled(graph,"HP",ClimateBasis.Site,clock,
            pumps with{HasHeatingStorageChargingPump=true},network,thermal,
            hpServices with{SourceAuxiliary=new H5056PhysicalSourceAuxiliary(hpControlSource,3,true,1)});
    var buffered=WithBuffer(bufferNetwork,bufferGraph);
    var bufferMoved=WithBuffer(bufferNetwork with{Buffer=bufferNetwork.Buffer! with{Boundary=Element(bufferId,1)}},bufferGraph);
    var expectedBuffer=H5056HeatingStorageCalculator.Calculate(bufferInput,12,clock.CircuitMeanCelsius,clock.HeatingDays,clock.OutdoorCelsius,clock.ConditionedTemperatureCelsius);
    var posting=buffered.Services.Components.Single(c=>c.EquipmentId==bufferId);
    Check(buffered.Plant.BufferLitres==200&&buffered.Services.Components.Count==4&&
        posting.NetThermalLoss.ToArray().SequenceEqual(expectedBuffer.TotalMonthlyLosses.ToArray())&&posting.AuxiliaryElectricity.AnnualSum>0,
        "shared buffer reuses local Eq71/72 and posts one charging pump");
    Check(buffered.Services.Zones[0].RecoverableHeating.AnnualSum>bufferMoved.Services.Zones[0].RecoverableHeating.AnnualSum&&
        buffered.Services.Zones[1].RecoverableHeating.AnnualSum<bufferMoved.Services.Zones[1].RecoverableHeating.AnnualSum&&
        buffered.Plant.Loads.For(EawTechnicalService.DomesticHotWater).ToArray().SequenceEqual(coupled.Plant.Loads.For(EawTechnicalService.DomesticHotWater).ToArray()),
        "buffer heat recovery follows physical host and leaves DHW unchanged");
    var bufferEnergy=H5056PhysicalHeatPumpPlant.CalculateCoupled(buffered,hpClassification,hpDefaults,hpClimate,hpClimate,hpDistribution);
    Check(Enumerable.Range(0,12).All(m=>Near(bufferEnergy.CompressorHeating[m]+bufferEnergy.EnvironmentHeating[m],
        buffered.Services.Zones.Sum(z=>z.HeatingInlet[m]))&&Near(bufferEnergy.NetworkElectricity[m],
        buffered.Services.Components.Sum(c=>c.AuxiliaryElectricity[m]))),
        "one compressor and once-only buffer auxiliary close monthly heating balance");
    Hold(()=>WithBuffer(bufferNetwork,hpGraphTwo),"unconnected heating buffer rejected");
    Hold(()=>WithBuffer(bufferNetwork with{Buffer=bufferNetwork.Buffer! with{Storage=bufferInput with{ExplicitVolumeLitres=100}}},bufferGraph),
        "buffer graph nameplate volume must match thermal storage");
    Hold(()=>WithBuffer(bufferNetwork with{Buffer=bufferNetwork.Buffer! with{ChargingRatingKw=.001}},bufferGraph),
        "buffer charging capacity cannot exceed available heating calendar");
}
// Use the real ordinary model's full-building B8110 thermal period, not a
// manufactured post-loss heat-pump load. Both zones retain their physical IDs.
{
    var modelZones=lifecycleInput.Project.UseZones;
    // Zone IDs are opaque physical identities, not numeric suffixes.
    var graphZones=hpGraphTwo.ZoneEmissionAssignments.Select(a=>a.ZoneId).Distinct().ToArray();
    Check(graphZones.Length==modelZones.Count,"ordinary HP graph and building zone roster sizes agree");
    var zoneMap=graphZones.Zip(modelZones,(from,to)=>(From:from,To:to.Id)).ToDictionary(x=>x.From,x=>x.To);
    var graph=hpGraphTwo with{ZoneEmissionAssignments=hpGraphTwo.ZoneEmissionAssignments.Select(a=>a with{
        ZoneId=zoneMap[a.ZoneId]}).ToArray()};
    const H5056HeatingDhwPreset template=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
    var heatingNetwork=H5056HeatingDistributionCatalog.Resolve(template) with{
        DesignFlowTemperatureCelsius=35,DesignReturnTemperatureCelsius=30,EmitterType=H5056EmitterType.SurfaceHeating,
        CircuitControlMode=H5056HeatingCircuitControlMode.Constant,
        DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned,Source=hpControlSource};
    var waterNetwork=H5056DhwLossCatalog.Resolve(template) with{
        StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasElectricImmersionHeater=false,
        StorageHasSolarRegister=false,StorageVolumeLitres=200,GrossFloorAreaPerSystemSquareMetres=null,BranchLengthMetres=0,
        DistributionLengthMetres=3,RiserLengthMetres=2,CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,
        DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned,
        StorageLocation=H5056PipeLocation.Unconditioned,Source=hpControlSource};
    var pumps=H5056AuxiliaryEnergyCatalog.Resolve(template) with{Source=hpControlSource};
    var physicalShares=modelZones.Select(z=>new HpNetwork.Share(z.Id,z.ConditionedGrossFloorAreaSquareMetres/
        modelZones.Sum(x=>x.ConditionedGrossFloorAreaSquareMetres))).ToArray();
    var boundary=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(physicalShares,null,hpControlSource);
    var physical=new H5056SharedMonthlyBuildingBalance.CommonPhysical(heatingNetwork,4,2,waterNetwork,boundary,boundary,boundary);
    foreach(var climateRun in individualPair)
    {
        var actualClimate=climateRun.Climate!;
        var profileProvider=new At2025UsageProfileService(new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository());
        var usage=modelZones[0].ResolveUsageProfile(profileProvider);
        var definitions=modelZones.Select(z=>new H5056PhysicalHeatPumpPlant.ZoneDefinition(
            new H5056SharedMonthlyDhwPreBalance.ZoneInput(z.Id,z.ResolveUsageProfile(profileProvider).Id,
                z.ConditionedGrossFloorAreaSquareMetres,.8*z.ConditionedGrossFloorAreaSquareMetres),
            individual.Groups[0].Emissions[0].Emission with{EmitterType=H5056EmitterType.SurfaceHeating})).ToArray();
        var prepared=H5056PhysicalHeatPumpPlant.PrepareNetwork(graph,"B","HP",hpServices,physical,pumps,definitions,
            usage.MonthlyUsageDays.ToArray(),usage.DailyDhwHeatDemandWhPerSquareMetre,usage.DailyHeatingHours,
            usage.HeatingSetpointCelsius,actualClimate,Enumerable.Repeat(25d,12).ToArray());
        var external=new ExternalBalanceTransfers(prepared.PreBalance.Zones.Select(z=>new ZoneExternalBalanceTransfer(
            z.ZoneId,z.RecoverableDhwLossesKilowattHours,MonthlyValues<EnergyKWh>.Zero,z.SourceId)).ToArray());
        // Stop at the actual B8110 demand boundary. With no legacy heating
        // definitions the ordinary orchestrator has an empty H5056 prebalance;
        // asking it for its final period would misclassify DHW recovery as
        // base gains. Materialize the period with the exact typed HP receipt
        // whose recovery was supplied to B8110, using the production calculator.
        var input=lifecycleInput with{ClimateBasis=actualClimate.Basis,StopAfterBuildingDemandStage=11,
            PreBalanceTransfers=lifecycleInput.PreBalanceTransfers with{ExternalBalanceTransfers=external}};
        var thermalRun=new At2025EawCalculationOrchestrator().CalculateMonthlyBasis(input);
        if(thermalRun.Exception is not null||thermalRun.MonthlyDemand is null||thermalRun.Climate is null)
            throw new InvalidOperationException("ordinary B8110 network thermal basis unavailable",thermalRun.Exception);
        var periodCalculator=new H5056HeatingPeriodCalculator();
        var incorrect=periodCalculator.Calculate(thermalRun.EffectiveProject,thermalRun.H5056DhwPreBalance,
            thermalRun.MonthlyDemand,thermalRun.Climate);
        Hold(()=>H5056PhysicalHeatPumpPlant.BindPeriods(prepared,incorrect),
            "empty legacy DHW prebalance cannot authenticate HP heating periods "+actualClimate.Basis);
        var period=periodCalculator.Calculate(thermalRun.EffectiveProject,prepared.PreBalance,
            thermalRun.MonthlyDemand,thermalRun.Climate);
        var coupled=H5056PhysicalHeatPumpPlant.BindPeriods(prepared,period);
        Check(coupled.Plant.Climate==actualClimate.Basis&&coupled.Plant.Zones.ToHashSet().SetEquals(modelZones.Select(z=>z.Id))&&
            coupled.Services.Zones.Count==modelZones.Count&&coupled.Plant.NominalKw==12&&
            coupled.Plant.Loads.For(EawTechnicalService.DomesticHotWater).AnnualSum>prepared.PreBalance.AnnualUsefulDhwHeatDemandKilowattHours,
            "ordinary B8110 period feeds one graph-owned heat pump "+actualClimate.Basis);
    }
}
// Production Calculate now executes HP and boilers via the same existing
// physical plant-set owner, including a real B8110 recovery and period solve.
{
    var modelZones=lifecycleInput.Project.UseZones;
    var hpZone=modelZones[0].Id;
    var graph=hpGraphOne with{ZoneEmissionAssignments=hpGraphOne.ZoneEmissionAssignments.Select(a=>a with{ZoneId=hpZone}).ToArray()};
    const H5056HeatingDhwPreset template=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
    var heating=H5056HeatingDistributionCatalog.Resolve(template) with{
        DesignFlowTemperatureCelsius=35,DesignReturnTemperatureCelsius=30,EmitterType=H5056EmitterType.SurfaceHeating,
        CircuitControlMode=H5056HeatingCircuitControlMode.Constant,
        DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned,Source=hpControlSource};
    var dhw=H5056DhwLossCatalog.Resolve(template) with{
        StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasElectricImmersionHeater=false,StorageHasSolarRegister=false,
        StorageVolumeLitres=200,GrossFloorAreaPerSystemSquareMetres=null,BranchLengthMetres=0,DistributionLengthMetres=3,RiserLengthMetres=2,
        CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,DistributionLocation=H5056PipeLocation.Unconditioned,
        RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned,Source=hpControlSource};
    var pumps=H5056AuxiliaryEnergyCatalog.Resolve(template) with{Source=hpControlSource};
    var boundary=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(new[]{new HpNetwork.Share(hpZone,1)},null,hpControlSource);
    var physical=new H5056SharedMonthlyBuildingBalance.CommonPhysical(heating,4,2,dhw,boundary,boundary,boundary);
    var replaced=individual.Groups.Single(g=>g.Emissions.Any(e=>e.Id==hpZone));
    var hpGroup=new H5056IndependentMonthlyPlantGroups.HeatPumpGroup(replaced.BuildingId,graph,"HP",
        hpServices with{SourceAuxiliary=new H5056PhysicalSourceAuxiliary(hpControlSource,3,true,1)},hpClassification,physical,pumps,
        replaced.Emissions.Select(e=>e with{Emission=e.Emission with{EmitterType=H5056EmitterType.SurfaceHeating}}).ToArray(),
        Enumerable.Repeat(25d,12).ToArray(),hpControlSource);
    var mixed=new H5056IndependentMonthlyPlantGroups(individual.Groups.Where(g=>g!=replaced).ToArray()){HeatPumps=new[]{hpGroup}};
    mixed.ValidateTopology(modelZones.Select(z=>z.Id));
    Hold(()=> (mixed with{HeatPumps=new[]{hpGroup,hpGroup}}).ValidateTopology(modelZones.Select(z=>z.Id)),
        "mixed plant set rejects duplicate zone and generator ownership");
    var basis=lifecycleInput with{IndependentMonthlyPlantGroups=mixed};
    var actual=H5056IndependentMonthlyPlantGroups.CalculateActualPair(basis);
    foreach(var run in actual)
    {
        var mixedReceipt=run.IndependentMonthlyPlantSettlement!;
        var energy=mixedReceipt.HeatPumpBalances!.Single();
        Check(run.H5056DhwPreBalance!.Zones.Count==modelZones.Count&&run.H5056HeatingPeriods!.Zones.Count==modelZones.Count&&
            energy.Boundary.Plant.Zones.SequenceEqual(new[]{hpZone})&&mixedReceipt.Groups.Count==1&&energy.TotalElectricity.AnnualSum>0&&
            Enumerable.Range(0,12).All(m=>Near(mixedReceipt.Actual.HeatingEnergyDemand[m],mixedReceipt.Groups.Sum(g=>g.Balance.Heb[m])+energy.TotalElectricity[m]+energy.Gas[m]+energy.Biomass[m])&&
                Near(mixedReceipt.Actual.FinalEnergyDemand[m],mixedReceipt.Actual.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),
            "ordinary mixed boiler and HP physical plant-set carrier closure "+run.Request.ClimateBasis);
    }
    var allocatedSet=mixed with{UseServiceOwnedReferenceAllocation=true};
    var allocations=H5050SharedAllowableDesign.ResolveServiceAllocation(allocatedSet);
    Check(allocations.Count==2&&allocations.Single(a=>a.Technology==H5050ReferenceGenerator.AirWaterHeatPump).Zones.SequenceEqual(new[]{hpZone})&&
        allocations.SelectMany(a=>a.Zones).ToHashSet().SetEquals(modelZones.Select(z=>z.Id)),
        "reference allocation follows exclusive physical service topology, not installed energy");
    var allocatedExecution=H5050IndependentProductionExecution.Calculate(basis with{IndependentMonthlyPlantGroups=allocatedSet});
    if(allocatedExecution.AllocatedReference is null||allocatedExecution.AllocatedAllowable is null)
        throw new InvalidOperationException("Allocated mixed reference unavailable: "+string.Join("; ",allocatedExecution.SixState.States.SelectMany(x=>x.Holds)));
    Check(allocatedExecution.SixState.AllSixPublished&&!allocatedExecution.SixState.AllSixSourceClosed,
        "mixed boiler and HP independent six-state engineering publication");
    foreach(var allocatedPair in new[]{allocatedExecution.AllocatedReference,allocatedExecution.AllocatedAllowable})
    {
        Check(allocatedPair.Plants.Count==2&&allocatedPair.Plants.Single(p=>p.HeatPump is not null).HeatPump!.Reference.Energy.ExecutedRatingKw==
            allocatedPair.Plants.Single(p=>p.HeatPump is not null).HeatPump!.Site.Energy.ExecutedRatingKw,
            "separate 40/30 HP and conventional reference circuits with paired rating");
        foreach(var allocatedState in new[]{allocatedPair.Reference,allocatedPair.Site})
        {
            Check(allocatedState.Scenario.Ledger.Flows.Count(f=>f.Use==H5050EnergyUse.HouseholdElectricity)==1&&
                allocatedState.Scenario.Ledger.Flows.Any(f=>f.Carrier==H5050EnergyCarrier.GaseousFossil)&&
                allocatedState.Scenario.Ledger.Flows.Any(f=>f.Carrier==H5050EnergyCarrier.Electricity)&&
                Enumerable.Range(0,12).All(m=>Near(allocatedState.Scenario.FinalEnergyDemand[m],allocatedState.Scenario.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),
                "allocated reference separate carriers and one building household electricity owner");
        }
    }
}
// Homogeneous HP plant set: same building as the qualified mixed control,
    // but independent reference equipment must not inherit installed rating,
    // source family, storage, pipe lengths or physical IDs.
void CheckIndependentHeatPumpReferencePair()
{
    var modelZones=lifecycleInput.Project.UseZones;
    var referenceControlZoneMap=hpGraphTwo.ZoneEmissionAssignments.Select(a=>a.ZoneId).Distinct().Zip(modelZones,(from,to)=>(From:from,To:to.Id)).ToDictionary(x=>x.From,x=>x.To);
    var graph=hpGraphTwo with{ZoneEmissionAssignments=hpGraphTwo.ZoneEmissionAssignments.Select(a=>a with{ZoneId=referenceControlZoneMap[a.ZoneId]}).ToArray()};
    const H5056HeatingDhwPreset template=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
    var heating=H5056HeatingDistributionCatalog.Resolve(template) with{
        DesignFlowTemperatureCelsius=35,DesignReturnTemperatureCelsius=30,EmitterType=H5056EmitterType.SurfaceHeating,
        CircuitControlMode=H5056HeatingCircuitControlMode.Constant,
        DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned,Source=hpControlSource};
    var dhw=H5056DhwLossCatalog.Resolve(template) with{
        StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasElectricImmersionHeater=false,StorageHasSolarRegister=false,
        StorageVolumeLitres=200,GrossFloorAreaPerSystemSquareMetres=null,BranchLengthMetres=0,DistributionLengthMetres=3,RiserLengthMetres=2,
        CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,DistributionLocation=H5056PipeLocation.Unconditioned,
        RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned,Source=hpControlSource};
    var boundary=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(modelZones.Select(z=>new HpNetwork.Share(z.Id,
        z.ConditionedGrossFloorAreaSquareMetres/modelZones.Sum(x=>x.ConditionedGrossFloorAreaSquareMetres))).ToArray(),null,hpControlSource);
    var hpGroup=new H5056IndependentMonthlyPlantGroups.HeatPumpGroup(individual.Groups[0].BuildingId,graph,"HP",
        hpServices with{SourceAuxiliary=new H5056PhysicalSourceAuxiliary(hpControlSource,3,true,1)},hpClassification,
        new H5056SharedMonthlyBuildingBalance.CommonPhysical(heating,4,2,dhw,boundary,boundary,boundary),
        H5056AuxiliaryEnergyCatalog.Resolve(template) with{Source=hpControlSource},
        individual.Groups.SelectMany(g=>g.Emissions).Select(e=>e with{Emission=e.Emission with{EmitterType=H5056EmitterType.SurfaceHeating}}).ToArray(),
        Enumerable.Repeat(25d,12).ToArray(),hpControlSource);
    var referenceControlPlantSet=new H5056IndependentMonthlyPlantGroups(Array.Empty<H5056SharedMonthlyPlan>()){HeatPumps=new[]{hpGroup}};
    // Two physical heating circuits, the existing full-building DHW
    // pre-balance and a conditioned pipe hosted in the other zone.
    var twoCircuitGraph=HpGraph(2,true) with{ZoneEmissionAssignments=HpGraph(2,true).ZoneEmissionAssignments.Select(a=>a with{ZoneId=referenceControlZoneMap[a.ZoneId]}).ToArray()};
    var firstBoundary=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(new[]{new HpNetwork.Share(modelZones[0].Id,1)},modelZones[1].Id,hpControlSource);
    var secondBoundary=new H5056SharedMonthlyBuildingBalance.ComponentBoundary(new[]{new HpNetwork.Share(modelZones[1].Id,1)},null,hpControlSource);
    var multiGroup=hpGroup with{Graph=twoCircuitGraph,PrimaryHeatingCircuitId="HP-RH",
        Physical=hpGroup.Physical with{HeatingNetwork=heating with{DistributionLocation=H5056PipeLocation.Conditioned},HeatingCircuit=firstBoundary},
        AdditionalHeatingCircuits=new[]{new H5056MultiCircuitNetwork.HeatingCircuit("HP-RH2",heating with{DesignFlowTemperatureCelsius=55,
            DesignReturnTemperatureCelsius=50},3,2,secondBoundary,true,Enumerable.Repeat(25d,12).ToArray())}};
    var multiSet=referenceControlPlantSet with{HeatPumps=new[]{multiGroup}};
    var savedMulti=IndependentPlantAuthoring.Serialize(multiSet);
    Check(!IndependentPlantAuthoring.CanUseBoilerTopologyEditor(savedMulti),
        "HP contract is never passed to boiler-only topology UI mutations");
    var emissionZone=multiGroup.Emissions[0];
    var nextControl=Enum.GetValues<H5056RoomControlType>().First(c=>c!=H5056RoomControlType.NotApplicable&&c!=emissionZone.Emission.RoomControlType);
    var editedEmission=IndependentPlantAuthoring.Parse(ZoneServiceAuthoring.Edit(savedMulti,emissionZone.Id.Value,"Control",nextControl.ToString())).HeatPumps!.Single();
    Check(editedEmission.Emissions.Single(e=>e.Id==emissionZone.Id).Emission.RoomControlType==nextControl&&
        editedEmission.Emissions.Where(e=>e.Id!=emissionZone.Id).All(e=>e.Emission==multiGroup.Emissions.Single(z=>z.Id==e.Id).Emission)&&
        editedEmission.Graph.GeneratorUnits.Select(g=>g.Id).SequenceEqual(multiGroup.Graph.GeneratorUnits.Select(g=>g.Id))&&
        editedEmission.Graph.Circuits.Select(c=>c.Id).SequenceEqual(multiGroup.Graph.Circuits.Select(c=>c.Id)),
        "ordinary zone emitter edit targets only the physical HP terminal and preserves graph identities");
    var fields=IndependentPlantAuthoring.Fields(savedMulti);
    Check(fields.Any(f=>f.Path=="/heatPumps/0/additionalHeatingCircuits/0/designFlowTemperatureCelsius"&&f.Editable),
        "ordinary building editor exposes distinct HP circuit physical fields");
    var editedMulti=IndependentPlantAuthoring.Parse(IndependentPlantAuthoring.Apply(savedMulti,new Dictionary<string,string>{
        ["/heatPumps/0/classification/nominalPowerKilowatts"]="13",
        ["/heatPumps/0/additionalHeatingCircuits/0/designFlowTemperatureCelsius"]="56",
        ["/heatPumps/0/physical/dhwNetwork/storageVolumeLitres"]="220"}));
    var editedHp=editedMulti.HeatPumps!.Single();
    Check(editedHp.Classification.NominalPowerKilowatts==13&&editedHp.Graph.GeneratorUnits.Single().Capabilities.All(c=>c.NominalOutputKilowatts==13)&&
        editedHp.Graph.Circuits.Single(c=>c.Id=="HP-RH2").DesignSupplyTemperatureCelsius==56&&
        editedHp.AdditionalHeatingCircuits!.Single().Distribution.DesignFlowTemperatureCelsius==56&&
        editedHp.Graph.StorageUnits.Single().VolumeLitres==220&&editedHp.Physical.DhwNetwork.StorageVolumeLitres==220,
        "HP editor commits synchronized equipment values and canonical graph without losing circuits");
    var multiRuns=H5056IndependentMonthlyPlantGroups.CalculateActualPair(lifecycleInput with{IndependentMonthlyPlantGroups=multiSet});
    // Author the same physical plant without a handwritten graph or historical case selector.
    var authoredMulti=H5056IndependentMonthlyPlantGroups.MaterializeHeatPump(multiGroup.BuildingId,"AUTH-PLANT","AUTH-HP","AUTH-TW","AUTH-TANK",
        multiGroup.Services,multiGroup.Classification,multiGroup.Physical,multiGroup.Auxiliary,multiGroup.Emissions,multiGroup.ResolveHeatingCircuits(),multiGroup.Source);
    var authoredSet=IndependentPlantAuthoring.Parse(IndependentPlantAuthoring.Serialize(multiSet with{HeatPumps=new[]{authoredMulti}}));
    Check(authoredSet.ResolveOwnership().ZoneEmitters.Count==4&&authoredMulti.Graph.Circuits.Count==3&&authoredMulti.Graph.GeneratorUnits.Count==1,
        "physical materializer builds one compressor and exact circuit/terminal roster");
    var authoredRuns=H5056IndependentMonthlyPlantGroups.CalculateActualPair(lifecycleInput with{IndependentMonthlyPlantGroups=authoredSet});
    foreach(var authoredRun in authoredRuns)
    {
        var previous=multiRuns.Single(r=>r.Request.ClimateBasis==authoredRun.Request.ClimateBasis).IndependentMonthlyPlantSettlement!.Actual;
        var current=authoredRun.IndependentMonthlyPlantSettlement!.Actual;
        Check(Enumerable.Range(0,12).All(m=>Near(previous.HeatingEnergyDemand[m],current.HeatingEnergyDemand[m])&&Near(previous.FinalEnergyDemand[m],current.FinalEnergyDemand[m])),
            "automatic graph materialization preserves full-building monthly H5050 numerical execution "+authoredRun.Request.ClimateBasis);
    }
    Hold(()=>H5056IndependentMonthlyPlantGroups.MaterializeHeatPump(multiGroup.BuildingId,"AUTH-PLANT","AUTH-HP","AUTH-TW","AUTH-TANK",
        multiGroup.Services,multiGroup.Classification,multiGroup.Physical,multiGroup.Auxiliary,multiGroup.Emissions,
        multiGroup.ResolveHeatingCircuits().Select(c=>c with{Id="DUPLICATE"}).ToArray(),multiGroup.Source),"duplicate circuit identity rejected during authoring");
    foreach(var run in multiRuns)
    {
        var actual=run.IndependentMonthlyPlantSettlement!;
        var balance=actual.MultiCircuitBalances!.Single();
        Check(run.H5056DhwPreBalance!.Zones.Count==2&&balance.Components.Count==4&&balance.Dispatch.Intervals.Select(x=>x.CircuitId).Distinct().Count()==3&&
            balance.Components.Select(c=>c.EquipmentId).Distinct().Count()==4&&
            balance.Zones.Single(z=>z.ZoneId==modelZones[1].Id).RecoverableHeating.AnnualSum>0&&
            Enumerable.Range(0,12).All(m=>Near(actual.Actual.HeatingEnergyDemand[m],balance.TotalElectricity[m])&&
                Near(actual.Actual.FinalEnergyDemand[m],actual.Actual.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))),
            "ordinary multi-temperature HP with cross-circuit conditioned loss recovery and one H5050 settlement "+run.Request.ClimateBasis);
    }
    const string sharedBufferId="HP-MULTI-BUFFER";
    const EawTechnicalService heatingService=EawTechnicalService.SpaceHeating;
    var sharedBufferNode=new EawStorageUnit(sharedBufferId,"HEATING_BUFFER",heatingService,new[]{
        new EawEnergyPort(sharedBufferId+":in",sharedBufferId,EawEnergyPortDirection.Input,EawEnergyDomain.Thermal,EawEnergyPortRole.StorageCharge,heatingService,EawTransferMedium.Water,SourceId:hpControlSource),
        new EawEnergyPort(sharedBufferId+":out",sharedBufferId,EawEnergyPortDirection.Output,EawEnergyDomain.Thermal,EawEnergyPortRole.StorageDischarge,heatingService,EawTransferMedium.Water,SourceId:hpControlSource)},200,hpControlSource);
    var sharedBufferGraph=twoCircuitGraph with{StorageUnits=twoCircuitGraph.StorageUnits.Append(sharedBufferNode).ToArray(),
        Plants=twoCircuitGraph.Plants.Select(x=>x with{StorageUnitIds=x.StorageUnitIds.Append(sharedBufferId).ToArray()}).ToArray(),
        Connections=twoCircuitGraph.Connections.Where(c=>c.Id!="HP-L1"&&c.Id!="HP-L4").Concat(new[]{
            new EawSystemConnection("MB-IN","HP:H",sharedBufferId+":in",heatingService,hpControlSource),
            new EawSystemConnection("MB-OUT1",sharedBufferId+":out","HP-RH:in",heatingService,hpControlSource),
            new EawSystemConnection("MB-OUT2",sharedBufferId+":out","HP-RH2:in",heatingService,hpControlSource)}).ToArray()};
    var sharedBufferInput=new H5056HeatingStorageInput(H5056HeatingStorageAgeClass.From1994,
        H5056HeatingStorageSizingRoute.ExplicitVolume,H5056HeatingStorageTemperatureRoute.Explicit,
        H5056PipeLocation.Conditioned,true,false,true,false,true,200,40,false,hpControlSource);
    var bufferGroup=multiGroup with{Graph=sharedBufferGraph,BufferControlCircuitId="HP-RH2",Buffer=new HpNetwork.HeatingBuffer(
        new HpNetwork.Component(sharedBufferId,boundary.Shares,modelZones[1].Id,hpControlSource),sharedBufferInput,12),
        Auxiliary=multiGroup.Auxiliary with{HasHeatingStorageChargingPump=true}};
    var bufferSet=multiSet with{HeatPumps=new[]{bufferGroup}};
    var bufferRuns=H5056IndependentMonthlyPlantGroups.CalculateActualPair(lifecycleInput with{IndependentMonthlyPlantGroups=bufferSet});
    foreach(var run in bufferRuns)
    {
        var balance=run.IndependentMonthlyPlantSettlement!.MultiCircuitBalances!.Single();
        Check(balance.Components.Count==5&&balance.Components.Single(c=>c.EquipmentId==sharedBufferId).NetThermalLoss.AnnualSum>0&&
            balance.Dispatch.Intervals.Where(x=>x.Service==heatingService).All(x=>x.SinkCelsius==55)&&
            Near(balance.TotalElectricity.AnnualSum,run.IndependentMonthlyPlantSettlement.Actual.HeatingEnergyDemand.AnnualSum),
            "one upstream shared buffer loss and charge boundary; one H5050 settlement "+run.Request.ClimateBasis);
    }
    var hpOwner=referenceControlPlantSet.ResolveOwnership();
    Check(hpOwner.BuildingEquipment.Count==5&&hpOwner.ZoneEmitters.Count==4&&
        hpOwner.BuildingEquipment.Single(e=>e.Id=="HP").ServedZoneIds.ToHashSet().SetEquals(modelZones.Select(z=>z.Id.Value))&&
        referenceControlPlantSet.ServedZones().ToHashSet().SetEquals(modelZones.Select(z=>z.Id)),
        "saved physical HP ownership projects exact graph assets and full zone roster");
    Hold(()=> (referenceControlPlantSet with{HeatPumps=new[]{hpGroup with{Classification=hpClassification with{NominalPowerKilowatts=13}}}}).ValidateTopology(modelZones.Select(z=>z.Id)),
        "authored numerical nameplate cannot disagree with physical graph before climate calculation");
    Hold(()=> (referenceControlPlantSet with{HeatPumps=new[]{hpGroup with{Graph=graph with{Connections=graph.Connections.Skip(1).ToArray()}}}}).ValidateTopology(modelZones.Select(z=>z.Id)),
        "disconnected authored graph rejected before climate calculation");
    var hpSix=H5050IndependentProductionExecution.Calculate(lifecycleInput with{IndependentMonthlyPlantGroups=referenceControlPlantSet});
    if(hpSix.ReferenceHeatPump is null||hpSix.AllowableHeatPump is null)
        throw new InvalidOperationException("Independent HP pair unavailable: "+string.Join("; ",hpSix.SixState.States.SelectMany(s=>s.Holds)));
    Check(hpSix.SixState.AllSixPublished&&!hpSix.SixState.AllSixSourceClosed,
        "ordinary shared HP six independent comparative states; statutory admission remains separate");
    foreach(var pair in new[]{hpSix.ReferenceHeatPump,hpSix.AllowableHeatPump})
    {
        Check(pair.Reference.Energy.ExecutedRatingKw==pair.Site.Energy.ExecutedRatingKw&&
            Near(pair.ExecutedRatingKw,Math.Max(pair.DesignCandidateKw,
                Math.Max(pair.Reference.Energy.MinimumJointRatingKw,pair.Site.Energy.MinimumJointRatingKw)*(1+1e-8)+1e-9))&&
            pair.Reference.Energy.StorageAndAuxiliaryVerified&&pair.Site.Energy.StorageAndAuxiliaryVerified&&
            pair.Reference.Energy.CirculationPump.AnnualSum==0&&pair.Site.Energy.CirculationPump.AnnualSum==0&&
            pair.Reference.Scenario.Ledger.Flows.All(f=>!f.SourceId.StartsWith("HP/")),
            "paired independent HP rating, noncirculating EFH topology and carrier ownership");
    }
}
CheckIndependentHeatPumpReferencePair();
var partialSingle=SolveWithCalendar(1,.5,12);
var partialShared=SolveWithCalendar(2,.5,12);
foreach(var field in new[]{"FinalEnergyElectricityHeating","FinalEnergyElectricityDhw","EnvironmentalYieldHeating","EnvironmentalYieldDhw"})
    Check(HpVector(partialSingle,field).ToArray().SequenceEqual(HpVector(partialShared,field).ToArray()),"partial operating calendar partition parity "+field);
Check(Enumerable.Range(0,12).All(m=>Near(HpVector(partialShared,"FinalEnergyElectricityHeating")[m]+HpVector(partialShared,"EnvironmentalYieldHeating")[m],120)&&
    Near(HpVector(partialShared,"FinalEnergyElectricityDhw")[m]+HpVector(partialShared,"EnvironmentalYieldDhw")[m],60)),
    "partial heating days retain whole-month water and heat balances");
Hold(()=>SolveWithCalendar(2,.5,.01),"heating runtime cannot consume the DHW-only calendar margin");
Hold(()=>SolveWithCalendar(2,1.1,12),"overlong heating month rejected");
Hold(()=>SolveWithCalendar(2,.5,25),"overlong heating day rejected");
Hold(()=>SolveHp(H5056PhysicalHeatPumpPlant.BindGraph(hpGraphOne,"HP",
    HpLoads(1).Select(r=>r with{HeatingDays=hpCalendar.Select(d=>d*.5).ToArray()}).ToArray(),hpServices)),
    "different plant and circuit calendars rejected");
Check(!(bool)hpResultTwo.GetType().GetProperty("SourceClosed")!.GetValue(hpResultTwo)!,"shared HP numerical control does not grant statutory source closure");
Hold(()=>H5056PhysicalHeatPumpPlant.BindGraph(hpGraphTwo,"HP",HpLoads(2).Take(1).ToArray(),hpServices),"missing HP inlet zone rejected");
Hold(()=>H5056PhysicalHeatPumpPlant.BindGraph(hpGraphTwo,"HP",HpLoads(2).Select((r,i)=>i==1?r with{Climate=ClimateBasis.Reference}:r).ToArray(),hpServices),"cross-climate HP inlet rejected");
Hold(()=>H5056PhysicalHeatPumpPlant.BindGraph(hpGraphTwo,"HP",HpLoads(2).Select((r,i)=>i==1?r with{HeatingDays=hpCalendar.Select((d,m)=>m==0?0:d).ToArray()}:r).ToArray(),hpServices),"different HP zone calendars rejected");
Hold(()=>H5056PhysicalHeatPumpPlant.BindGraph(hpGraphTwo with{StorageUnits=hpGraphTwo.StorageUnits.Select(t=>t with{VolumeLitres=null}).ToArray()},"HP",HpLoads(2),hpServices),"unresolved physical HP cylinder volume rejected");

// Complete catalog technology census, including the equivalent direct-row representation.
// Tests independently preserve the historical applicability set; no expected energy is used.
int technologyCount=0,directTechnologyCount=0;
foreach(var meta in H5056HeatingDhwCatalog.All)
{
    var definition=new H5056HeatingDhwDefinition(new IVANCALC.Eaw.Core.Primitives.ZoneId("technology-census"),meta.Preset,"technology census");
    var hp=meta.Preset is H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler;
    var solar=meta.Preset==H5056HeatingDhwPreset.EfhSolarThermalWoodChip;
    Check(H5056ActualReferenceMethod.IsElectricalHeatPump(definition)==hp&&H5056ActualReferenceMethod.IsSolarWoodchip(definition)==solar&&
        H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(definition)==(meta.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35)&&
        H5056ResolvedHeatingEquipment.IsHydrogenFuelCell(definition)==(meta.Preset==H5056HeatingDhwPreset.EfhHydrogenFuelCell),
        "physical technology compatibility "+meta.Preset);
    if(H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(definition))
    {
        var descriptive=new H5056GeneratorClassification(H5056GeneratorKind.DistrictHeating,
            H5056EnergyCarrier.DistrictHeat,"district secondary",null,null);
        var tagged=definition with {GeneratorClassification=descriptive};
        var pumpProof=H5056ReferenceAuxiliaryOwnership.AttributeAuthority.Resolve(tagged,meta.Preset);
        Check(pumpProof is not null&&pumpProof.ActualSourceId==definition.SourceId&&
            H5056ResolvedHeatingEquipment.TryAuxiliaries(definition,out var actualPump)&&
            actualPump.HasHydronicHeatingDistributionPump&&actualPump.SourceTranscribed&&
            pumpProof.ComponentAge==actualPump.ComponentAge&&pumpProof.Source==actualPump.Source,
            "descriptive district classification keeps the live hydronic pump attribute");
        foreach(var conflict in new[]{descriptive with {IndependentProductionGenerator=true},
            descriptive with {GeneratorKind=H5056GeneratorKind.Boiler},descriptive with {Fuel=H5056EnergyCarrier.NaturalGas}})
            Check(H5056ReferenceAuxiliaryOwnership.AttributeAuthority.Resolve(tagged with {GeneratorClassification=conflict},meta.Preset) is null,
                "reference pump inheritance rejects a conflicting physical generator");
    }
    technologyCount++;
    if(!H5056ActualReferenceMethod.Supports(meta.Preset)||!H5050ReferenceComparisonMethod.Supports(meta.Preset))continue;
    var e=H5056PhysicalOperatorResolution.DescribeLegacyOperator(meta.Preset);
    var direct=definition with{DirectEquipmentRows=new H5056DirectEquipmentRows(meta.Preset,e.ThermalAndRenewableParameters,e.Generation,e.Emission,e.Distribution,e.Dhw,e.Auxiliaries,e.HeatingStorage)
        {GeneratorKind=e.GeneratorKind,Carrier=e.Carrier,Services=e.Services}};
    var declaration=new H5056InstalledPhysicalSelection(definition.ZoneId,definition.SourceId,e,
        new H5056InstalledCatalogInputs("physical equipment audit",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding));
    var boundDefinition=declaration.Materialize();
    declaration.RequireBoundDefinition(boundDefinition);
    // Exact released parameters can enter the ordinary kernel; the ordinary
    // equipment, calendar and source-closure gates still apply independently.
    var productionRows=boundDefinition.DirectEquipmentRows!;
    productionRows.RequireProductionSourceRows(boundDefinition);
    // Compare the canonical bound equipment against the established independent
    // catalog resolver path, including nullable/absent components and provenance.
    Check(productionRows==direct.DirectEquipmentRows&&productionRows==H5056DirectEquipmentRows.FromReleasedCatalog(meta.Preset)&&
        H5056ResolvedHeatingEquipment.Defaults(definition,meta)==H5056ResolvedHeatingEquipment.Defaults(boundDefinition,meta)&&
        H5056ResolvedHeatingEquipment.Emission(definition)==H5056ResolvedHeatingEquipment.Emission(boundDefinition),
        "materialized direct rows preserve released source parameters "+meta.Preset);
    Check(H5056ResolvedHeatingEquipment.TryGeneration(definition,out var legacyGeneration)==
        H5056ResolvedHeatingEquipment.TryGeneration(boundDefinition,out var boundGeneration)&&legacyGeneration==boundGeneration&&
        H5056ResolvedHeatingEquipment.TryDistribution(definition,out var legacyDistribution)==
        H5056ResolvedHeatingEquipment.TryDistribution(boundDefinition,out var boundDistribution)&&legacyDistribution==boundDistribution&&
        H5056ResolvedHeatingEquipment.TryDhw(definition,out var legacyDhw)==
        H5056ResolvedHeatingEquipment.TryDhw(boundDefinition,out var boundDhw)&&legacyDhw==boundDhw&&
        H5056ResolvedHeatingEquipment.TryAuxiliaries(definition,out var legacyAuxiliaries)==
        H5056ResolvedHeatingEquipment.TryAuxiliaries(boundDefinition,out var boundAuxiliaries)&&legacyAuxiliaries==boundAuxiliaries&&
        H5056ResolvedHeatingEquipment.TryStorage(definition,out var legacyStorage)==
        H5056ResolvedHeatingEquipment.TryStorage(boundDefinition,out var boundStorage)&&legacyStorage==boundStorage,
        "effective equipment input binding parity including absent components "+meta.Preset);
    if(H5056ResolvedHeatingEquipment.TryDistribution(definition,out _))
        Check(H5056ResolvedHeatingEquipment.Distribution(definition)==H5056ResolvedHeatingEquipment.Distribution(boundDefinition),
            "effective hydronic design input parity "+meta.Preset);
    // A reference can inherit only an actual source-defined attribute, not
    // an equipment preset, and cannot inherit new pump age from a local stove.
    var authority=H5056ReferenceAuxiliaryOwnership.AttributeAuthority.Resolve(boundDefinition,meta.Preset);
    if(H5056ReferenceAuxiliaryOwnership.Supports(meta.Preset)&&productionRows.Auxiliaries is {SourceTranscribed:true,HasHydronicHeatingDistributionPump:true})
    {
        Check(authority is not null&&authority.ComponentAge==productionRows.Auxiliaries.ComponentAge&&
            authority.ActualSourceId==boundDefinition.SourceId&&authority.ZoneId==boundDefinition.ZoneId.Value&&
            authority.Source==productionRows.Auxiliaries.Source,
            "reference attribute authority is bound to the released physical source "+meta.Preset);
        Hold(()=>H5056ReferenceAuxiliaryOwnership.AttributeAuthority.Resolve(boundDefinition with {
            DirectEquipmentRows=productionRows with {Auxiliaries=productionRows.Auxiliaries with {Source="forged auxiliary source"}}},meta.Preset),
            "reference attribute source forgery rejected "+meta.Preset);
    }
    else if(productionRows.Auxiliaries is {HasHydronicHeatingDistributionPump:false})
        Check(authority is null&&H5056ReferenceAuxiliaryOwnership.AttributeAuthority.Resolve(boundDefinition,H5056HeatingDhwPreset.EfhGasCombination70_55) is null,
            "local equipment cannot supply reference hydronic auxiliary age "+meta.Preset);
    Hold(()=> (productionRows with {Defaults=productionRows.Defaults with {SourceNote="forged source"}}).RequireProductionSourceRows(boundDefinition),
        "national direct rows reject altered provenance "+meta.Preset);
    Hold(()=> (productionRows with {Carrier=null}).RequireProductionSourceRows(boundDefinition),
        "national direct rows reject absent carrier authority "+meta.Preset);
    if(e.Dhw is {HasCirculation:false,StorageType:H5056DhwStorageType.DirectElectricPre1989 or H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPost1994})
    {
        var water=boundDefinition with {DhwTopology=new H5056DhwPhysicalTopology(
            productionRows.Dhw!,H5056DhwGeneratorConnection.IndependentDirectElectric,"independent-water-test","separate electric storage")};
        var expectedCarrier=e.GeneratorKind==H5056GeneratorKind.DirectElectric && e.Carrier==H5056EnergyCarrier.Electricity
            ? H5056EnergyCarrier.Electricity
            : e.GeneratorKind==H5056GeneratorKind.RoomHeater && e.Generation?.Fuel==H5056BoilerFuel.Gas
                ? H5056EnergyCarrier.NaturalGas
                : meta.Preset is H5056HeatingDhwPreset.EfhWorstCase or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler
                    ? H5056EnergyCarrier.Biomass : (H5056EnergyCarrier?)null;
        if(expectedCarrier==H5056EnergyCarrier.Biomass)
        {
            Check(H5056HeatingGenerationCatalog.ReleasedLocalHeatingCarrier(productionRows.Generation!)==H5056EnergyCarrier.Biomass,
                "released wood stove identifies biogenic fuel "+meta.Preset);
            Check(productionRows.Generation!.UsesDedicatedRoomHeaterEq94LossRoute &&
                H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(water)==H5056EnergyCarrier.Biomass,
                "physical Eq94 row determines fuel even when aggregate technology label differs "+meta.Preset);
            Check(H5056HeatingGenerationCatalog.ReleasedLocalHeatingCarrier(productionRows.Generation! with {Source="unverified solid fuel"}) is null,
                "ambiguous solid fuel is not assumed biogenic "+meta.Preset);
        }
        if(expectedCarrier is H5056EnergyCarrier.Biomass or H5056EnergyCarrier.NaturalGas)
        {
            var suppliedRows=boundDefinition with {DhwTopology=null};
            var releasedNetwork=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{suppliedRows});
            var releasedPlant=new H5056CoupledPlant(releasedNetwork.Model,suppliedRows.ZoneId);
            var resolvedWater=releasedPlant.BindLocalWater(suppliedRows);
            var connectedCylinder=releasedNetwork.Model.GeneratorUnits.Single(g=>g.Services==EawTechnicalService.DomesticHotWater);
            Check(releasedNetwork.IsValid&&suppliedRows.DhwTopology is null&&
                resolvedWater.DhwTopology?.GeneratorPhysicalId==connectedCylinder.Id&&
                ReferenceEquals(resolvedWater.DhwTopology!.LossInput,productionRows.Dhw)&&
                ReferenceEquals(releasedPlant.BindLocalWater(resolvedWater),resolvedWater)&&
                H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(resolvedWater)==expectedCarrier,
                "graph releases the existing electric cylinder independently of local heating "+meta.Preset);
            Hold(()=>releasedPlant.BindLocalWater(suppliedRows with {ZoneId=new ZoneId("foreign-zone")}),
                "local water cannot cross physical zone identities "+meta.Preset);
            Hold(()=>releasedPlant.BindLocalWater(suppliedRows with {DirectEquipmentRows=productionRows with {
                Generation=productionRows.Generation! with {Source="unverified local heater"}}}),
                "local water cannot confer fuel authority on a forged conversion row "+meta.Preset);
            var servicePlan=H5050ReferenceEquipmentPlanner.ResolveServicePlans(water,IVANCALC.Eaw.Core.Model.BuildingCategory.MultiFamilyHouse);
            Check(servicePlan.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true}&&
                servicePlan.ReferenceGenerator==(expectedCarrier==H5056EnergyCarrier.NaturalGas?
                    H5050ReferenceGenerator.GasCondensing:H5050ReferenceGenerator.Pellet),
                "reference plan separates local combustion and electric water "+meta.Preset);
        }
        Check(H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(water)==expectedCarrier,
            "direct service carrier authority "+meta.Preset);
        Check(H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(water with {DhwTopology=null}) is null,
            "missing water owner does not admit split "+meta.Preset);
        Check(H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(water with {
            DhwTopology=water.DhwTopology! with {GeneratorConnection=H5056DhwGeneratorConnection.SharedHeatingGenerator}}) is null,
            "shared water owner cannot enter independent dispatch "+meta.Preset);
        if(expectedCarrier.HasValue)
        {
            var graph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(new[]{water});
            var paths=EawTechnicalSystemTopologyResolver.Resolve(graph.Model).Paths;
            Check(graph.IsValid&&paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater).GeneratorUnitIds.SequenceEqual(new[]{"independent-water-test"})&&
                !paths.Single(p=>p.Service==EawTechnicalService.SpaceHeating).GeneratorUnitIds.Contains("independent-water-test"),
                "independent electric water path and separate heat owner "+meta.Preset);
        }
    }
    Hold(()=>declaration.RequireBoundDefinition(boundDefinition with {DirectEquipmentRows=null}),"missing physical rows "+meta.Preset);
    Hold(()=>declaration.RequireBoundDefinition(boundDefinition with {SourceId="other owner"}),"foreign physical declaration "+meta.Preset);
    Check(H5056ResolvedHeatingEquipment.GeneratorKind(direct)==H5056ResolvedHeatingEquipment.GeneratorKind(definition)&&
        H5056ResolvedHeatingEquipment.Carrier(direct)==H5056ResolvedHeatingEquipment.Carrier(definition)&&
        H5056ResolvedHeatingEquipment.Services(direct)==H5056ResolvedHeatingEquipment.Services(definition)&&
        H5056ActualReferenceMethod.IsRoom(direct)==H5056ActualReferenceMethod.IsRoom(definition)&&
        H5056ActualReferenceMethod.IsElectricalHeatPump(direct)==H5056ActualReferenceMethod.IsElectricalHeatPump(definition)&&
        H5056ActualReferenceMethod.IsInfrared(direct)==H5056ActualReferenceMethod.IsInfrared(definition)&&
        H5056ActualReferenceMethod.IsGasAbsorption(direct)==H5056ActualReferenceMethod.IsGasAbsorption(definition)&&
        H5056ActualReferenceMethod.IsTertiary(direct)==H5056ActualReferenceMethod.IsTertiary(definition)&&
        H5056ActualReferenceMethod.IsTwoPipe(direct)==H5056ActualReferenceMethod.IsTwoPipe(definition)&&
        H5056ActualReferenceMethod.IsSolarWoodchip(direct)==H5056ActualReferenceMethod.IsSolarWoodchip(definition),
        "same technology from catalog or direct rows "+meta.Preset);
    // The existing canonical graph builder consumes the same rows as the
    // numerical operator. Compare physical topology rather than source strings.
    var directGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(heatingDhw:new[]{direct}).Model;
    var catalogGraph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(heatingDhw:new[]{definition}).Model;
    Check(directGraph.GeneratorUnits.Select(g=>(g.Id,g.TechnologyId,g.Services)).SequenceEqual(catalogGraph.GeneratorUnits.Select(g=>(g.Id,g.TechnologyId,g.Services)))&&
        directGraph.Emissions.Select(e=>(e.Id,e.TechnologyId,e.Services)).SequenceEqual(catalogGraph.Emissions.Select(e=>(e.Id,e.TechnologyId,e.Services)))&&
        directGraph.Circuits.Select(c=>(c.Id,c.TechnologyId,c.Services)).SequenceEqual(catalogGraph.Circuits.Select(c=>(c.Id,c.TechnologyId,c.Services))),
        "canonical graph topology parity "+meta.Preset);
    Check(directGraph.DispatchPolicies.SelectMany(p=>p.GeneratorPriorities).All(p=>
        p.Services==directGraph.GeneratorUnits.Single(g=>g.Id==p.GeneratorUnitId).Services),
        "each generator receives only its physical services "+meta.Preset);
    if(e.GeneratorKind is H5056GeneratorKind.RoomHeater or H5056GeneratorKind.IndividualStove || e.Generation?.UsesDedicatedRoomHeaterEq94LossRoute==true)
    {
        var roomSource=directGraph.GeneratorUnits.Single(g=>g.Services==EawTechnicalService.SpaceHeating);
        Check(directGraph.Connections.Single(c=>c.Services==EawTechnicalService.SpaceHeating).FromPortId==
            roomSource.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output).Id,
            "independent water heater does not interrupt room heating "+meta.Preset);
    }
    directTechnologyCount++;
}
Console.WriteLine($"PHYSICAL TECHNOLOGY CENSUS PASS: {technologyCount} registered, {directTechnologyCount} supported direct-row families");

// Routing identity controls, synthetic inlet vectors, never production energy.
var rk=R.Scope.ForCalculatedState(H5050ScenarioKind.RealReferenceClimate,ClimateBasis.Reference,"model-a","climate-a");
var other=R.Scope.ForCalculatedState(H5050ScenarioKind.RealReferenceClimate,ClimateBasis.Reference,"model-a","climate-b");
var sk=R.Scope.ForCalculatedState(H5050ScenarioKind.RealSiteClimate,ClimateBasis.Site,"model-a","climate-c");
var zul=R.Scope.ForCalculatedState(H5050ScenarioKind.AllowableReferenceClimate,ClimateBasis.Reference,"zul-model","climate-a");
var link=new R.Connection("request","zone","generator",R.Service.SpaceHeating);
var request=new R.Request(rk,link,new MonthlyValues<EnergyKWh>(Enumerable.Range(1,12).Select(i=>(double)i)),"test-only",true);
R.Plan Bind(R.Scope scope)=>R.Bind(scope,new[]{"generator"},new[]{link},new[]{request});
Check(rk.HasCalculatedClimate&&Bind(rk).Groups.Single().ByService[R.Service.SpaceHeating].AnnualSum==78,"same-state request routes exact synthetic inlet");
Hold(()=>Bind(other),"same scenario but different climate fingerprint rejected");
Hold(()=>Bind(sk),"RK cannot be reused for SK");
Hold(()=>Bind(zul),"Actual cannot be reused for Zul");
Hold(()=>R.Scope.ForCalculatedState(H5050ScenarioKind.RealSiteClimate,ClimateBasis.Reference,"model","climate"),"scenario/climate disagreement rejected");
Hold(()=>R.Scope.ForCalculatedState(H5050ScenarioKind.RealReferenceClimate,ClimateBasis.Reference,"model",""),"missing climate fingerprint rejected");
Check(!new R.Scope(H5050ScenarioKind.RealReferenceClimate,"typed-fixture").HasCalculatedClimate,"legacy fixture scope not live calculated climate");
File.WriteAllText(Path.Combine(args[1],"control-six-state.json"),JsonSerializer.Serialize(new{Status="ORDINARY_CONTROL_NOT_M01",Checks=checks,MaxEebCarrierResidualKwh=maxResidual,receipt.AllSixPublished,receipt.AllSixSourceClosed,States=receipt.States.Select(s=>new{s.Scenario,s.Status,s.SourceClosed,Energy=s.PublishedEnergy})},new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(Path.Combine(args[1],"control-states.csv"),H5050ProductionReporting.StateCsv(report));
Console.WriteLine($"MASTER CONTROL PASS {checks}/{checks}");
var m01Directory=Path.Combine(args[1],"m01");
Directory.CreateDirectory(m01Directory);
void M01Status(string status,string? reason=null)=>File.WriteAllText(Path.Combine(m01Directory,"execution-status.json"),
    JsonSerializer.Serialize(new{Status=status,Reason=reason,NativeRhino="NOT_RUN"},new JsonSerializerOptions{WriteIndented=true}));
#if M01_FACTORY_AVAILABLE
M01Status("STARTED_ORDINARY_M01");
try
{
    var m01=M01Factory.Create(args[0],m01Directory);
    MasterM01Acceptance.Run(m01,m01Directory,System.Environment.GetEnvironmentVariable("EPB_REQUIRE_STATUTORY")=="1");
    M01Status("PASS_MANAGED_ORDINARY_M01_ENGINEERING");
}
catch(Exception ex)
{
    M01Status("FAIL_M01",ex.ToString());
    throw;
}
#else
M01Status("NOT_RUN_MODEL_FACTORY_MISSING","Model-owned ordinary M01Factory.cs has not been integrated.");
Console.WriteLine("M01 NOT RUN: model-owned factory missing.");
if(args.Length==3)throw new InvalidOperationException("M01 ACCEPTANCE HOLD: model-owned factory missing.");
#endif
static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model, EpbSourceReference source)
{
    var layer = new EpbMaterialLayer("L", "massive", 0.20, new EpbMaterialThermalProperty(0.20, null, source), source)
    { DynamicProperty = new EpbMaterialDynamicProperty(1800, 900, source) };
    var c = new EpbOpaqueConstruction("C", "fixture wall", new IEpbConstructionLayer[] { layer }, source);
    var perf = Performance(0.5, source);
    var external = new EawAssignedOpaqueConstruction(
        EawConstructionRole.ExternalWall, "EXT", c, perf, Iso52016MassDistributionClass.D,
        EawLayerAuthoringDirection.ExteriorToInterior, EawSurfaceColourClass.Intermediate, 0.6, "Outdoors", source,
        ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin: 0.20 * 1800 * 900,
        HeatCapacitySource: "STAGE_H_FIXTURE");
    return ConstructionAssignmentMaterializer.Create(model, new[] { external });
}

static EpbConstructionThermalPerformance Performance(double u, EpbSourceReference source)
{
    var d = new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal, 0.13, 0.04, 1.0 / u - 0.17, 1.0 / u, u, 0, u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946", d with { HeatFlowDirection = EpbHeatFlowDirection.Upward }, d, d with { HeatFlowDirection = EpbHeatFlowDirection.Downward }, EpbThermalTransmittanceSourceKind.CalculatedByStandard, source, Array.Empty<string>());
}


