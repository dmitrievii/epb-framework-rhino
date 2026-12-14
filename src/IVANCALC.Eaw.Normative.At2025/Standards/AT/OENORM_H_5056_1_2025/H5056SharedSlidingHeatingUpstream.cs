using IVANCALC.Eaw.Core.Primitives;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using U=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedHeatingUpstream;
using G=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedHeatingGeneration;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>One conditioned common main, riser and pump, with explicit physical
/// destinations and zone branches. The existing district common-network Eq5–6,
/// Eq64–74 and the heating-only gas generation boundary are reused, not replaced.
/// Requires equal resolved circuit temperatures/operating periods; unequal periods
/// need an independent common control authority. DHW prebalance is consumed, not
/// regenerated or purchased by this heating-only boiler. This is not a statutory
/// or source-closure authorization.</summary>
public static class H5056SharedSlidingHeatingUpstream
{
    public sealed record Branch(H5056NativeGeneratorIdentity Owner,string CircuitId,
        H5056HeatingEmissionInput Emission,double LengthMetres,double MainFraction,double RiserFraction,
        double PumpFraction,double TransmissionWattsPerKelvin,MonthlyValues<ThermalConductanceWattsPerKelvin> Ventilation,
        H5056ZonePreBalanceResult DhwPreBalance,string SourceId);
    public sealed record Network(string CircuitId,string PumpId,string SourceId,H5056HeatingDistributionInput Distribution,
        double MainLengthMetres,double RiserLengthMetres,double NormalOutdoorCelsius,double PumpRatedKw,
        bool RunsThroughoutHeatingPeriod,IReadOnlyList<Branch> Branches);
    public sealed record CommonMonth(int MonthNumber,double HeatingDays,double MeanCircuitCelsius,double MainLoss,double RiserLoss,
        double PumpHours,double PumpAuxiliary,double PumpRecovery);
    public sealed record Receipt(Network Physical,U.Receipt Upstream,G.Source Generation,
        IReadOnlyList<CommonMonth> Common)
    {
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
    }
    private static readonly int[] Calendar={31,28,31,30,31,30,31,31,30,31,30,31};
    private static void Need(bool b,string detail){if(!b)throw new InvalidOperationException("MONTHLY-SLIDING-HEATING-HOLD: "+detail);}
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool P(double x)=>N(x)&&x>0;
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public static Receipt Calculate(U.DeferredSource generator,Network physical,IReadOnlyList<U.ZoneInput> thermal,IReadOnlyList<G.AirInlet> air)
    {
        var branches=physical.Branches.OrderBy(x=>x.Owner.ZoneId.Value,StringComparer.Ordinal).ToArray();
        var ids=branches.Select(x=>x.Owner.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
        var d=physical.Distribution;
        Need(generator.Circuits.Count==0&&generator.YearRoundAvailable&&Text(generator.CalendarSourceId)&&
            Text(physical.SourceId)&&Text(physical.CircuitId)&&Text(physical.PumpId)&&physical.PumpId!=physical.CircuitId&&
            physical.RunsThroughoutHeatingPeriod&&P(physical.PumpRatedKw)&&P(physical.MainLengthMetres)&&P(physical.RiserLengthMetres)&&double.IsFinite(physical.NormalOutdoorCelsius),
            "explicit common conditioned network, pump operation and boiler availability required");
        Need(d.SourceTranscribed&&Text(d.Source)&&d.CircuitControlMode==H5056HeatingCircuitControlMode.Sliding&&
            d.DistributionLocation==H5056PipeLocation.Conditioned&&d.RiserLocation==H5056PipeLocation.Conditioned&&
            d.EmitterType==H5056EmitterType.RadiatorOrIndividualHeater&&d.SystemUnitCount==1&&!d.SharedTwoPipeDistribution&&
            P(d.DesignFlowTemperatureCelsius)&&P(d.DesignReturnTemperatureCelsius)&&d.DesignFlowTemperatureCelsius>d.DesignReturnTemperatureCelsius,
            "one sliding conditioned radiator network only");
        Need(branches.Length>=2&&ids.Count==branches.Length&&thermal.Count==ids.Count&&air.Count==ids.Count&&
            ids.SetEquals(thermal.Select(x=>x.Period.ZoneId.Value))&&ids.SetEquals(air.Select(x=>x.ZoneId))&&
            branches.Select(x=>x.SourceId).Distinct(StringComparer.Ordinal).Count()==ids.Count&&
            branches.Select(x=>x.Owner.SystemId).Distinct(StringComparer.Ordinal).Count()==1&&
            Near(branches.Sum(x=>x.MainFraction),1)&&Near(branches.Sum(x=>x.RiserFraction),1)&&Near(branches.Sum(x=>x.PumpFraction),1),
            "exact physical branch roster and conservative component destinations required");
        var first=thermal.First();
        var gross=thermal.Sum(x=>x.GrossArea);
        var reference=thermal.Sum(x=>x.ReferenceArea);
        Need(thermal.All(z=>P(z.ReferenceArea)&&P(z.GrossArea)&&z.GrossArea>=z.ReferenceArea&&P(z.DailyHeatingHours)&&
            z.DailyHeatingHours<=24&&Near(z.DailyHeatingHours,first.DailyHeatingHours)&&Near(z.RoomCelsius,first.RoomCelsius)&&
            z.Period.ClimateBasis==first.Period.ClimateBasis&&z.Period.ExecutableHeatingPeriodClosed&&z.Period.Months.Count==12),
            "one explicit common thermal timebase required");
        Need(d.DesignReturnTemperatureCelsius>=first.RoomCelsius&&physical.NormalOutdoorCelsius<first.RoomCelsius,
            "invalid design temperatures");
        foreach(var b in branches)
        {
            b.Owner.Validate();
            var z=thermal.Single(x=>x.Period.ZoneId==b.Owner.ZoneId);
            var p=b.DhwPreBalance;
            var a=air.Single(x=>x.ZoneId==b.Owner.ZoneId.Value).AirHeating;
            Need(b.Owner.GeneratorId==generator.GeneratorId&&b.Owner.Kind==generator.Generator.GeneratorKind&&
                b.Owner.Carrier==generator.Generator.Fuel&&b.Owner.ServesHeating&&!b.Owner.ServesDhw&&
                Text(b.CircuitId)&&b.CircuitId!=physical.PumpId&&Text(b.SourceId)&&b.Emission.SourceTranscribed&&
                Text(b.Emission.Source)&&b.Emission.EmitterType==d.EmitterType&&N(b.LengthMetres)&&
                N(b.MainFraction)&&N(b.RiserFraction)&&N(b.PumpFraction)&&N(b.TransmissionWattsPerKelvin)&&b.Ventilation.ToArray().All(N),
                "physical branch or conductance mismatch");
            Need(p.ZoneId==b.Owner.ZoneId&&Text(p.SourceId)&&Near(p.GrossFloorAreaSquareMetres,z.GrossArea)&&
                Near(p.ReferenceFloorAreaSquareMetres,z.ReferenceArea)&&p.UsefulDhwHeatDemandKilowattHours.ToArray().All(N)&&
                p.RecoverableDhwLossesKilowattHours.ToArray().All(N),"exact separate DHW prebalance required");
            Need(!a.SourceClosed&&a.InterpretationProfileId=="HF2C-SHARED-INDIRECT-NONPOSTING"&&
                a.DirectSupply.AnnualSum==0&&a.FrostProtectionElectricity.AnnualSum==0,"source-open indirect operator boundary only");
        }
        var exponent=H5056HeatingDistributionCatalog.EmitterExponent(d.EmitterType);
        double Linear(H5056PipeSection section,H5056PipeInsulationRatio ins,double area)=>
            H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(ins,H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(area,section));
        double Correction(H5056PipeSection section,H5056PipeInsulationRatio ins,bool fit)=>
            H5056HeatingDistributionCatalog.EquivalentLengthFactor(section,ins,fit);
        var mainLinear=Linear(H5056PipeSection.Distribution,d.DistributionInsulation,gross);
        var riserLinear=Linear(H5056PipeSection.Riser,d.RiserInsulation,gross);
        var mainCorrection=Correction(H5056PipeSection.Distribution,d.DistributionInsulation,d.DistributionFittingsInsulated);
        var riserCorrection=Correction(H5056PipeSection.Riser,d.RiserInsulation,d.RiserFittingsInsulated);
        var common=new List<CommonMonth>();
        var rows=branches.ToDictionary(b=>b.Owner.ZoneId.Value,b=>new List<U.Month>(),StringComparer.Ordinal);
        var outdoor=first.Period.Months.Select(m=>m.MonthlyMeanOutdoorTemperatureCelsius).ToArray();
        for(int m=0;m<12;m++)
        {
            double? days=null,mean=null;
            foreach(var b in branches)
            {
                var z=thermal.Single(x=>x.Period.ZoneId==b.Owner.ZoneId);var t=z.Period.Months[m];
                Need(t.MonthNumber==m+1&&t.CalendarDays==Calendar[m]&&Near(t.MonthlyMeanOutdoorTemperatureCelsius,outdoor[m])&&
                    t.HeatingDays is double&&N(t.HeatingDays.Value)&&t.HeatingDays.Value<=Calendar[m]&&
                    t.HeatingFraction is double&&N(t.HeatingFraction.Value)&&t.HeatingFraction.Value<=1&&
                    P(t.NumericalParameterHeating??0)&&double.IsFinite(t.HeatTransferHeatingKilowattHours)&&
                    double.IsFinite(t.BaseHeatGainsHeatingKilowattHours)&&Near(t.RecoverableDhwLossesKilowattHours,b.DhwPreBalance.RecoverableDhwLossesKilowattHours[m])&&
                    P(b.TransmissionWattsPerKelvin+b.Ventilation[m]),"period must consume the exact climate and separate DHW recovery");
                var limit=K.Eq6HeatingLimitTemperature(z.RoomCelsius,t.TimeConstantHeatingHours,Math.Max(0,t.BaseHeatGainsHeatingKilowattHours),
                    t.RecoverableDhwLossesKilowattHours,b.TransmissionWattsPerKelvin+b.Ventilation[m],Calendar[m]);
                var load=K.Eq5HeatingCircuitLoad(limit,outdoor[m],physical.NormalOutdoorCelsius);
                var tm=K.Eq2MeanHeatingCircuitTemperature(
                    K.Eq3Or4SlidingCircuitTemperature(load,exponent,d.DesignFlowTemperatureCelsius,z.RoomCelsius,z.RoomCelsius),
                    K.Eq3Or4SlidingCircuitTemperature(load,exponent,d.DesignReturnTemperatureCelsius,z.RoomCelsius,z.RoomCelsius));
                Need((days is null||Near(days.Value,t.HeatingDays!.Value))&&(mean is null||Near(mean.Value,tm)),
                    "unequal zone calendars/curve temperatures require actual common control authority");
                days=t.HeatingDays!.Value;mean=tm;
            }
            var runDays=days!.Value;var temperature=mean!.Value;
            var delta=K.Eq69HeatingTemperatureDifferenceConditioned(temperature,first.RoomCelsius);
            var main=K.Eq66MonthlyHeatingDistributionLoss(K.Eq67ConditionedHeatingPipeEquivalentPower(delta,physical.MainLengthMetres,mainLinear,mainCorrection,0,0,0,0,0,0),0,runDays,first.DailyHeatingHours);
            var riser=K.Eq66MonthlyHeatingDistributionLoss(K.Eq67ConditionedHeatingPipeEquivalentPower(delta,0,0,0,physical.RiserLengthMetres,riserLinear,riserCorrection,0,0,0),0,runDays,first.DailyHeatingHours);
            var runtime=runDays*first.DailyHeatingHours;var pump=K.Eq243HydronicHeatingPumpAuxiliary(physical.PumpRatedKw,runtime);
            common.Add(new(m+1,runDays,temperature,main,riser,runtime,pump,K.Eq22HeatingPumpRecoveredHeat(pump)));
            double mainShares=0,riserShares=0,pumpShares=0;
            foreach(var b in branches)
            {
                var z=thermal.Single(x=>x.Period.ZoneId==b.Owner.ZoneId);var t=z.Period.Months[m];var a=air.Single(x=>x.ZoneId==b.Owner.ZoneId.Value).AirHeating;
                var specific=K.Eq65SpecificHeatingEmissionLoss(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(b.Emission.RoomControlType),
                    H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(b.Emission.EmitterType),H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(b.Emission.HeatingCostAccountingType));
                var linear=Linear(H5056PipeSection.Branch,d.BranchInsulation,z.GrossArea);
                var correction=Correction(H5056PipeSection.Branch,d.BranchInsulation,d.BranchFittingsInsulated);
                var local=K.Eq66MonthlyHeatingDistributionLoss(K.Eq67ConditionedHeatingPipeEquivalentPower(delta,0,0,0,0,0,0,b.LengthMetres,linear,correction),0,runDays,z.DailyHeatingHours);
                var mainShare=main*b.MainFraction;var riserShare=riser*b.RiserFraction;var aux=pump*b.PumpFraction;
                mainShares+=mainShare;riserShares+=riserShare;pumpShares+=aux;
                var dist=local+mainShare+riserShare;
                var emission=K.Eq64MonthlyHeatingEmissionLoss(specific,runDays,z.DailyHeatingHours,z.ReferenceArea);
                var recovery=K.Eq20RecoverableHeatingLosses(emission,dist,0);
                var frac=t.HeatingFraction!.Value;var transfer=Math.Max(0,t.HeatTransferHeatingKilowattHours*frac);
                var gains=Math.Max(0,t.BaseHeatGainsHeatingKilowattHours*frac);var rd=b.DhwPreBalance.RecoverableDhwLossesKilowattHours[m];
                var eta=K.EvaluateSystemGainUtilization(transfer,gains,recovery,rd,0,a.RecoverableLoss[m],t.NumericalParameterHeating!.Value).Eta;
                var total=K.Eq74RequiredHeatingEnergy(transfer,emission,dist,0,0,0,eta,gains,recovery,rd,0,a.RecoverableLoss[m],a.TotalLoss[m]);
                var ahu=a.IndirectSupply[m];
                rows[b.Owner.ZoneId.Value].Add(new(m+1,runDays,frac,transfer,gains,t.NumericalParameterHeating.Value,temperature,specific,linear,correction,
                    emission,dist,recovery,a.RecoverableLoss[m],a.TotalLoss[m],eta,total,ahu,total-ahu,runtime,aux));
            }
            Need(Near(mainShares,main)&&Near(riserShares,riser)&&Near(pumpShares,pump),"common component allocation is not conserved");
        }
        var upstream=new U.Receipt(branches.Select(b=>new U.ZoneReceipt(b.Owner.ZoneId.Value,b.CircuitId,physical.PumpId,b.SourceId,rows[b.Owner.ZoneId.Value].AsReadOnly())).ToArray());
        Need(upstream.PartitionCompatible,"Eq74 below indirect Eq188");
        var localInlets=branches.Select(b=>new G.LocalInlet(b.Owner,V(m=>Math.Max(0,rows[b.Owner.ZoneId.Value][m].ZoneResidual)),
            V(m=>rows[b.Owner.ZoneId.Value][m].PumpAuxiliary),b.SourceId)).ToArray();
        var source=new G.Source(generator.AhuOwnerId,generator.GeneratorId,generator.Generator,localInlets,
            Calendar.Select(x=>(double)x).ToArray(),24,common.Select(x=>x.MeanCircuitCelsius).ToArray(),outdoor,
            reference,first.RoomCelsius,generator.CalendarSourceId);
        return new(physical,upstream,source,common.AsReadOnly());
    }
}
