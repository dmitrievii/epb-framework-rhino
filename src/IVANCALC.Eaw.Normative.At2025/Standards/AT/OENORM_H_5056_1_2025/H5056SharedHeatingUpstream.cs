using IVANCALC.Eaw.Core.Primitives;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Source-open upstream H5056 receipt. Reuse Eq64–70, Eq17–20, Eq74 and Eq243.
/// Independent local hydronic branch only; no fabricated shared main, storage or DHW.
/// Eq74 includes the air-heating losses and recoverable gains already. Separate Eq188
/// from the total only when the residual is nonnegative. Do not add Eq188 to Eq74.
/// No externally supplied prepared energy, statutory posting or B8110 feedback claim.</summary>
public static class H5056SharedHeatingUpstream
{
    public sealed record LocalCircuit(H5056NativeGeneratorIdentity Owner,string CircuitId,string PumpId,
        H5056HeatingEmissionInput Emission,H5056HeatingDistributionInput Distribution,
        double BranchLengthMetres,double PumpRatedKw,IReadOnlyList<double> PumpRuntimeHours,string SourceId);
    // The generation header carries only physical/common-operation inputs; LocalInlets must be empty.
    public sealed record Source(H5056SharedHeatingGeneration.Source Generation,IReadOnlyList<LocalCircuit> Circuits);
    public sealed record ZoneInput(H5056ZoneHeatingPeriodResult Period,double GrossArea,double ReferenceArea,
        double RoomCelsius,double DailyHeatingHours);
    /// <summary>Frozen physical installation and explicit operation policy, before the coupled thermal periods exist.
    /// No monthly heat, area, weather, room temperature or pump runtime override. Year-round availability
    /// is an authored policy, not a reconstruction of actual operating hours.</summary>
    public sealed record CircuitDeclaration(H5056NativeGeneratorIdentity Owner,string CircuitId,string PumpId,
        H5056HeatingEmissionInput Emission,H5056HeatingDistributionInput Distribution,double BranchLengthMetres,
        double PumpRatedKw,bool RunsThroughoutHeatingPeriod,string SourceId);
    public sealed record DeferredSource(string AhuOwnerId,string GeneratorId,H5056GeneratorClassification Generator,
        IReadOnlyList<CircuitDeclaration> Circuits,bool YearRoundAvailable,string CalendarSourceId);
    public static Source Bind(DeferredSource declaration,IReadOnlyList<ZoneInput> thermal)
    {
        ArgumentNullException.ThrowIfNull(declaration);ArgumentNullException.ThrowIfNull(thermal);
        var c=declaration.Circuits;var ids=c.Select(x=>x.Owner.ZoneId).ToArray();
        Need(declaration.YearRoundAvailable&&Text(declaration.CalendarSourceId)&&c.Count>=2&&ids.Distinct().Count()==c.Count&&
            thermal.Count==c.Count&&thermal.Select(x=>x.Period.ZoneId).ToHashSet().SetEquals(ids)&&
            c.All(x=>x.RunsThroughoutHeatingPeriod&&N(x.PumpRatedKw)&&x.PumpRatedKw>0&&Text(x.SourceId)&&Text(x.CircuitId)&&Text(x.PumpId))&&
            c.SelectMany(x=>new[]{x.CircuitId,x.PumpId}).Distinct(StringComparer.Ordinal).Count()==2*c.Count,
            "explicit year-round availability, independent pump operation policy and exact roster required");
        var calendar=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
        var first=thermal.First();
        Need(thermal.All(z=>z.Period.ExecutableHeatingPeriodClosed&&z.Period.Months.Count==12&&P(z.ReferenceArea)&&P(z.DailyHeatingHours)&&z.DailyHeatingHours<=24&&double.IsFinite(z.RoomCelsius)&&
            Math.Abs(z.RoomCelsius-first.RoomCelsius)<1e-8&&z.Period.Months.Select((m,i)=>m.MonthNumber==i+1&&m.CalendarDays==calendar[i]&&m.HeatingDays is double d&&N(d)&&d<=calendar[i]&&double.IsFinite(m.MonthlyMeanOutdoorTemperatureCelsius)).All(x=>x)),
            "closed common non-leap thermal timebase, common room temperature and source periods required");
        var outdoor=first.Period.Months.Select(m=>m.MonthlyMeanOutdoorTemperatureCelsius).ToArray();
        Need(thermal.All(z=>z.Period.Months.Select((m,i)=>Math.Abs(m.MonthlyMeanOutdoorTemperatureCelsius-outdoor[i])<1e-8).All(x=>x)),"competing outdoor climate sources");
        var mean=K.Eq7ConstantMeanHeatingCircuitTemperature(c[0].Distribution.DesignFlowTemperatureCelsius,c[0].Distribution.DesignReturnTemperatureCelsius);
        Need(c.All(x=>x.Distribution.CircuitControlMode==H5056HeatingCircuitControlMode.Constant&&Math.Abs(K.Eq7ConstantMeanHeatingCircuitTemperature(x.Distribution.DesignFlowTemperatureCelsius,x.Distribution.DesignReturnTemperatureCelsius)-mean)<1e-8),"one common constant circuit temperature required");
        var local=c.OrderBy(x=>x.Owner.ZoneId.Value,StringComparer.Ordinal).Select(x=>{
            var z=thermal.Single(t=>t.Period.ZoneId==x.Owner.ZoneId);
            return new LocalCircuit(x.Owner,x.CircuitId,x.PumpId,x.Emission,x.Distribution,x.BranchLengthMetres,x.PumpRatedKw,
                z.Period.Months.Select(m=>m.HeatingDays!.Value*z.DailyHeatingHours).ToArray(),x.SourceId);
        }).ToArray();
        return new(new(declaration.AhuOwnerId,declaration.GeneratorId,declaration.Generator,Array.Empty<H5056SharedHeatingGeneration.LocalInlet>(),
            calendar.Select(x=>(double)x).ToArray(),24,Enumerable.Repeat(mean,12).ToArray(),outdoor,thermal.Sum(x=>x.ReferenceArea),first.RoomCelsius,declaration.CalendarSourceId),local);
    }
    public sealed record Month(int MonthNumber,double HeatingDays,double HeatingFraction,double Transfer,double BaseGains,
        double NumericalParameter,double MeanCircuitCelsius,double SpecificEmissionWm2,double BranchLinearWmK,double BranchCorrection,
        double EmissionLoss,double DistributionLoss,double RecoverableHeating,double RecoverableAir,double AirLoss,double Utilization,
        double PreparedCombined,double AhuPrepared,double ZoneResidual,double PumpHours,double PumpAuxiliary);
    public sealed record ZoneReceipt(string ZoneId,string CircuitId,string PumpId,string SourceId,IReadOnlyList<Month> Months);
    public sealed record Receipt(IReadOnlyList<ZoneReceipt> Zones)
    {
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
        public bool PartitionCompatible=>Zones.All(z=>z.Months.All(m=>m.ZoneResidual>=-1e-8));
    }
    private static void Need(bool b,string message){if(!b)throw new InvalidOperationException("HF2C HF2 upstream heating: "+message);}
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool P(double x)=>N(x)&&x>0;
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    public static Receipt Calculate(Source source,IReadOnlyList<ZoneInput> thermal,IReadOnlyList<H5056SharedHeatingGeneration.AirInlet> air)
    {
        var gen=source.Generation;var local=source.Circuits;
        Need(gen.LocalInlets.Count==0&&local.Count>=2&&local.Count==thermal.Count&&local.Count==air.Count,"exclusive physical source and complete local/air/thermal roster required");
        var ids=local.Select(c=>c.Owner.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
        Need(ids.Count==local.Count&&ids.SetEquals(thermal.Select(t=>t.Period.ZoneId.Value))&&ids.SetEquals(air.Select(a=>a.ZoneId))&&
            local.Select(c=>c.Owner.SystemId).Distinct().Count()==1&&local.Select(c=>c.SourceId).Distinct().Count()==local.Count&&
            local.SelectMany(c=>new[]{c.CircuitId,c.PumpId}).Where(Text).Distinct().Count()==local.Count*2,"duplicate or missing physical source/zone/circuit/pump identity");
        Need(Math.Abs(thermal.Sum(t=>t.ReferenceArea)-gen.ReferenceAreaSquareMetres)<1e-8,"common reference area mismatch");
        Need(gen.HeatingDays.Count==12&&gen.CircuitMeanCelsius.Count==12&&gen.OutdoorCelsius.Count==12&&P(gen.DailyHeatingHours)&&gen.DailyHeatingHours<=24,"common generator timebase required");
        var receipts=new List<ZoneReceipt>();
        foreach(var c in local.OrderBy(c=>c.Owner.ZoneId.Value,StringComparer.Ordinal))
        {
            c.Owner.Validate();var z=thermal.Single(t=>t.Period.ZoneId==c.Owner.ZoneId);var a=air.Single(x=>x.ZoneId==c.Owner.ZoneId.Value).AirHeating;var d=c.Distribution;var e=c.Emission;
            Need(c.Owner.GeneratorId==gen.GeneratorId&&c.Owner.Kind==gen.Generator.GeneratorKind&&c.Owner.Carrier==gen.Generator.Fuel&&c.Owner.ServesHeating&&!c.Owner.ServesDhw&&Text(c.SourceId)&&Text(e.Source)&&Text(d.Source),"local heating ownership mismatch");
            Need(d.SourceTranscribed&&e.SourceTranscribed&&d.SystemUnitCount==1&&!d.SharedTwoPipeDistribution&&d.CircuitControlMode==H5056HeatingCircuitControlMode.Constant&&d.EmitterType==e.EmitterType&&e.EmitterType is H5056EmitterType.RadiatorOrIndividualHeater or H5056EmitterType.SurfaceHeating&&
                d.DistributionLocation==H5056PipeLocation.NotApplicable&&d.RiserLocation==H5056PipeLocation.NotApplicable&&N(c.BranchLengthMetres)&&P(d.DesignFlowTemperatureCelsius)&&P(d.DesignReturnTemperatureCelsius)&&d.DesignFlowTemperatureCelsius>=d.DesignReturnTemperatureCelsius,"constant temperature branch-only hydronic topology required; no assumed common pipes");
            Need(z.Period.ExecutableHeatingPeriodClosed&&z.Period.Months.Count==12&&P(z.GrossArea)&&P(z.ReferenceArea)&&z.GrossArea>=z.ReferenceArea&&P(z.DailyHeatingHours)&&z.DailyHeatingHours<=24&&double.IsFinite(z.RoomCelsius)&&
                c.PumpRuntimeHours.Count==12&&N(c.PumpRatedKw)&&a.InterpretationProfileId=="HF2C-SHARED-INDIRECT-NONPOSTING"&&a.DirectSupply.AnnualSum==0&&a.FrostProtectionElectricity.AnnualSum==0,"closed period and indirect air/operation evidence required");
            var mean=K.Eq7ConstantMeanHeatingCircuitTemperature(d.DesignFlowTemperatureCelsius,d.DesignReturnTemperatureCelsius);
            var specific=K.Eq65SpecificHeatingEmissionLoss(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(e.RoomControlType),H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(e.EmitterType),H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(e.HeatingCostAccountingType));
            var pipe=H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(d.BranchInsulation,H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(z.GrossArea,H5056PipeSection.Branch));
            var correction=H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Branch,d.BranchInsulation,d.BranchFittingsInsulated);
            var months=new List<Month>();
            for(var m=0;m<12;m++)
            {
                var t=z.Period.Months[m];var days=t.HeatingDays!.Value;var f=t.HeatingFraction!.Value;var runtime=c.PumpRuntimeHours[m];
                Need(t.MonthNumber==m+1&&N(days)&&days<=t.CalendarDays&&N(f)&&f<=1&&N(runtime)&&runtime<=days*z.DailyHeatingHours+1e-8&&(c.PumpRatedKw>0||runtime==0)&&
                    P(t.NumericalParameterHeating??0)&&double.IsFinite(t.HeatTransferHeatingKilowattHours)&&double.IsFinite(t.BaseHeatGainsHeatingKilowattHours)&&Math.Abs(t.RecoverableDhwLossesKilowattHours)<=1e-8,"invalid source period/operation or competing DHW gains");
                Need(double.IsFinite(gen.OutdoorCelsius[m])&&Math.Abs(gen.OutdoorCelsius[m]-t.MonthlyMeanOutdoorTemperatureCelsius)<1e-8&&
                    Math.Abs(gen.CircuitMeanCelsius[m]-mean)<1e-8&&Math.Abs(gen.RoomCelsius-z.RoomCelsius)<1e-8&&gen.HeatingDays[m]*gen.DailyHeatingHours+1e-8>=days*z.DailyHeatingHours,"generator timebase/temperature not consistent with branch");
                // Mirror existing H5056FullSystemCalculator Eq74 boundary: signed raw B8110 heat transfer is allowed.
                var transfer=Math.Max(0,t.HeatTransferHeatingKilowattHours*f);var gains=Math.Max(0,t.BaseHeatGainsHeatingKilowattHours*f);
                var emission=K.Eq64MonthlyHeatingEmissionLoss(specific,days,z.DailyHeatingHours,z.ReferenceArea);
                var dist=K.Eq66MonthlyHeatingDistributionLoss(K.Eq67ConditionedHeatingPipeEquivalentPower(K.Eq69HeatingTemperatureDifferenceConditioned(mean,z.RoomCelsius),0,0,0,0,0,0,c.BranchLengthMetres,pipe,correction),0,days,z.DailyHeatingHours);
                var recovery=K.Eq20RecoverableHeatingLosses(emission,dist,0);
                var eta=K.EvaluateSystemGainUtilization(transfer,gains,recovery,0,0,a.RecoverableLoss[m],t.NumericalParameterHeating!.Value).Eta;
                var total=K.Eq74RequiredHeatingEnergy(transfer,emission,dist,0,0,0,eta,gains,recovery,0,0,a.RecoverableLoss[m],a.TotalLoss[m]);
                var ahu=a.IndirectSupply[m];
                months.Add(new(m+1,days,f,transfer,gains,t.NumericalParameterHeating.Value,mean,specific,pipe,correction,emission,dist,recovery,a.RecoverableLoss[m],a.TotalLoss[m],eta,total,ahu,total-ahu,runtime,K.Eq243HydronicHeatingPumpAuxiliary(c.PumpRatedKw,runtime)));
            }
            receipts.Add(new(c.Owner.ZoneId.Value,c.CircuitId,c.PumpId,c.SourceId,months.AsReadOnly()));
        }
        return new(receipts.AsReadOnly());
    }
    public static H5056SharedHeatingGeneration.Source Materialize(Source source,Receipt receipt)
    {
        Need(receipt.PartitionCompatible,"Eq74 total is less than Eq188; independent zone inlet cannot be established");
        return source.Generation with{LocalInlets=receipt.Zones.Select(z=>new H5056SharedHeatingGeneration.LocalInlet(source.Circuits.Single(c=>c.Owner.ZoneId.Value==z.ZoneId).Owner,
            new MonthlyValues<EnergyKWh>(z.Months.Select(m=>Math.Max(0,m.ZoneResidual))),new MonthlyValues<EnergyKWh>(z.Months.Select(m=>m.PumpAuxiliary)),z.SourceId)).ToArray()};
    }
}
