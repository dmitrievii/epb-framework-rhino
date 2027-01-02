using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Separate equipment-gain comparison using existing B8110/H5056/H5057/H5058 operators.
/// The normative heated-month state and H5056 Eq74 base gains stay equipment-independent.
/// The candidate transfers only heating-period Eq20/26 losses, not pump heat, DHW, Eq104 or
/// hourly energy. Cooling internal gains are not augmented. No new normative period rule,
/// final energy posting or admission of the physical mixed-air topology.</summary>
public static class H505xSharedRecoveryFeedback
{
    public sealed record Iteration(int Number,double MaximumRecoveryResidualKwh,int VvsIterations,double AnnualAppliedRecoveryKwh,double AnnualHeatingNeedKwh);
    public sealed record Month(string ZoneId,int MonthNumber,double AppliedRecoveryKwh,double Eq20RecoveryKwh,double Eq26RecoveryKwh,
        double BaseHeatingGainsKwh,double EquipmentHeatingGainsKwh,double BaseHeatingNeedKwh,double EquipmentHeatingNeedKwh,
        double BaseCoolingGainsKwh,double EquipmentCoolingGainsKwh,double BaseCoolingNeedKwh,double EquipmentCoolingNeedKwh,
        double H5056HeatingDays,double H5056HeatingFraction,double H5057HeatingUsageDays,double H5057CoolingUsageDays,
        double H5057HeatingResidualWithoutPeriod,double H5057CoolingResidualWithoutPeriod,bool H5057CapacityLimited,
        double? H5058CoolingDays,double? H5058UnallocatedKwh,bool? H5058PositiveLoadWithoutPeriod);
    public sealed record Receipt(bool Converged,IReadOnlyList<Iteration> Iterations,IReadOnlyList<Month> Months,
        H5056SharedHeatingUpstream.Receipt? HeatingUpstream,H5056SharedHeatingGeneration.Receipt? HeatingGeneration,H5058SharedCoolingReceipt? Cooling,IReadOnlyList<string> Blockers)
    {
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
        public string Boundary=>"HEATING_EQUIPMENT_GAIN_COMPARISON_ONLY; H5056_EQ59_61_AND_EQ74_BASE_UNAUGMENTED; COOLING_GAIN_TRANSFER_NOT_ADMITTED";
    }
    private static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException("HF6 recovery feedback HOLD: "+message);}
    private static MonthlyValues<EnergyKWh> Vector(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    internal static MonthlyDemandResult ReevaluateDemand(EawCalculationRequest request,EawOrchestrationResult state,
        IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>> recovery)
    {
        Need(state.Completed&&state.Prepared is not null&&state.HeatTransfer is not null&&state.TotalGains is not null&&state.ThermalStorage is not null,"complete B8110 stage 11 basis required");
        var baseGains=state.TotalGains!;
        Need(recovery.Count==baseGains.Zones.Count&&baseGains.Zones.All(z=>recovery.ContainsKey(z.ZoneId))&&recovery.Values.All(v=>v.ToArray().All(x=>double.IsFinite(x)&&x>=0)),"exact nonnegative recovery roster required");
        var zones=baseGains.Zones.Select(z=>z with{
            InternalGainsHeating=Vector(m=>z.InternalGainsHeating[m]+recovery[z.ZoneId][m]),
            TotalGainsHeating=Vector(m=>z.TotalGainsHeating[m]+recovery[z.ZoneId][m])}).ToArray();
        var total=Vector(m=>zones.Sum(z=>z.TotalGainsHeating[m]));
        var gains=baseGains with{Zones=zones,InternalGainsHeating=Vector(m=>zones.Sum(z=>z.InternalGainsHeating[m])),TotalGainsHeating=total,AnnualTotalGainsHeatingKilowattHours=total.AnnualSum};
        var result=new B8110MonthlyDemandCalculator().Calculate(state.Prepared!,state.HeatTransfer!,gains,state.ThermalStorage!,
            new MonthlyDemandCalculationOptions(request.Policies.CoolingBalancePolicy,request.Policies.ZeroGainRatioPolicy,true,1e-12));
        Need(result.IsCalculated,"existing B8110 demand operator refused equipment-gain state");
        return result.Result!;
    }
    // All vectors are derived from accepted upstream receipts; no user-supplied monthly kWh.
    private static Dictionary<ZoneId,MonthlyValues<EnergyKWh>> Recover(H5056SharedHeatingUpstream.Receipt upstream)=>upstream.Zones.ToDictionary(z=>new ZoneId(z.ZoneId),z=>Vector(m=>z.Months[m].RecoverableHeating+z.Months[m].RecoverableAir));
    internal static Receipt Calculate(EawCalculationRequest request,H5057RltResult template,H5056SharedHeatingUpstream.Receipt seed,CancellationToken cancellationToken)
    {
        Need(request.SharedHeatingPhysicalSource is not null&&request.SharedHeatingUpstreamSource is null&&request.SharedHeatingInletSource is null,"exclusive deferred physical source required");
        Need(request.RltDefinitions.All(d=>d.AirHeating is {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,DistributionLossKind:H5057AirDistributionLossKind.InsideConditionedZone,SourceInputsClosed:true}&&d.FrostProtection is null),"conditioned indirect outdoor-air topology required");
        Need(seed.PartitionCompatible,"initial heating partition is invalid");
        var applied=Recover(seed);var iterations=new List<Iteration>();
        var blockers=new List<string>{"HF6_HEATING_EQUIPMENT_GAIN_MAPPING_NOT_STATUTORILY_QUALIFIED","HF6_COOLING_RECOVERY_GAIN_MAPPING_OPEN","H5050_INDEPENDENT_SIX_STATE_SOURCE_OPEN"};
        const int max=16;const double tolerance=1e-6;
        for(int i=1;i<=max;i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var vvs=H5057VvsCoupledDiagnostic.RunSharedWithRecovery(request,applied,cancellationToken);
            Need(vvs.Converged&&vvs.TreatmentMonths is not null&&vvs.CoupledDemand is not null&&vvs.EquipmentIndependentCoupledDemand is not null&&vvs.CoupledPeriods is not null,"inner VAV or treatment state failed");
            var handoff=H505xSharedServiceHandoff.Build(request,vvs,template,null);
            Need(handoff.UpstreamHeating is {PartitionCompatible:true},"existing H5056 upstream refused recovered state: "+string.Join(";",handoff.Blockers));
            var upstream=handoff.UpstreamHeating!;
            var updated=Recover(upstream);
            Need(updated.Count==applied.Count&&applied.Keys.All(updated.ContainsKey),"recovery owner roster changed");
            var residual=applied.Max(z=>MonthlyHeatRecovery.MaximumChange(z.Value.ToArray(),updated[z.Key].ToArray()));
            iterations.Add(new(i,residual,vvs.Iterations.Count,applied.Values.Sum(x=>x.AnnualSum),vvs.CoupledDemand!.AnnualHeatingDemandKilowattHours));
            if(residual<=tolerance||i==max)
            {
                if(residual>tolerance)blockers.Add("HF6_RECOVERY_FIXED_POINT_NOT_CONVERGED");
                if(!vvs.PeriodLoadsCompatible)blockers.Add("H5057_PERIOD_LOAD_CONFLICT");
                blockers.AddRange(handoff.Blockers.Where(b=>b.StartsWith("H5056_SHARED_GENERATION_HOLD",StringComparison.Ordinal)));
                if(vvs.PeriodMonths.Any(m=>m.CapacityLimited))blockers.Add("H5057_BRANCH_CAPACITY_LIMITED");
                H5058SharedCoolingReceipt? cooling=null;
                if(request.CoolingDefinitions.Count>0)
                {
                    try{cooling=H5058SharedRltBinding.Calculate(request,vvs,template,upstream);}
                    catch(ArgumentException ex){blockers.Add("HF6_H5058_HOLD: "+ex.Message);}
                    catch(InvalidOperationException ex){blockers.Add("HF6_H5058_HOLD: "+ex.Message);}
                    if(cooling?.PeriodChecks.Any(p=>p.PositiveLoadWithoutPeriod)==true)blockers.Add("H5058_PERIOD_LOAD_CONFLICT");
                    if(cooling?.PeriodChecks.Any(p=>p.UnallocatedKwh>1e-8)==true)blockers.Add("H5058_UNALLOCATED_COOLING");
                    if(cooling?.CapacityChecks.Any(p=>p.MinimumShortfallKwh>1e-8)==true)blockers.Add("H5058_GENERATOR_CAPACITY_SHORTFALL");
                }
                var rows=upstream.Zones.SelectMany(z=>z.Months.Select((u,m)=>{
                    var id=new ZoneId(z.ZoneId);var b=vvs.EquipmentIndependentCoupledDemand!.Zones.Single(x=>x.ZoneId==id);var a=vvs.CoupledDemand!.Zones.Single(x=>x.ZoneId==id);
                    var p=vvs.PeriodMonths.Single(x=>x.ZoneId==z.ZoneId&&x.Month==m);
                    var c=cooling?.PeriodChecks.Single(x=>x.ZoneId==id&&x.Month==m);
                    Need(Math.Abs(a.HeatGainsHeating[m]-b.HeatGainsHeating[m]-applied[id][m])<1e-8&&Math.Abs(u.BaseGains-Math.Max(0,b.HeatGainsHeating[m]*u.HeatingFraction))<1e-8&&a.HeatGainsCooling[m]==b.HeatGainsCooling[m],"recovery ownership or unaugmented Eq74 input failed");
                    return new Month(z.ZoneId,m+1,applied[id][m],u.RecoverableHeating,u.RecoverableAir,b.HeatGainsHeating[m],a.HeatGainsHeating[m],b.HeatingDemand[m],a.HeatingDemand[m],b.HeatGainsCooling[m],a.HeatGainsCooling[m],b.CoolingDemand[m],a.CoolingDemand[m],u.HeatingDays,u.HeatingFraction,p.HeatingUsageDays,p.CoolingUsageDays,p.HeatingResidualWithoutPeriod,p.CoolingResidualWithoutPeriod,p.CapacityLimited,c?.CoolingDays,c?.UnallocatedKwh,c?.PositiveLoadWithoutPeriod);
                })).ToArray();
                return new(residual<=tolerance,iterations.ToArray(),rows,upstream,handoff.SharedHeating,cooling,blockers.ToArray());
            }
            // Relax only the source-derived recovery vector; never assign artificial days.
            applied=applied.ToDictionary(z=>z.Key,z=>Vector(m=>0.5*(z.Value[m]+updated[z.Key][m])));
        }
        throw new InvalidOperationException("HF6 unreachable iteration boundary");
    }
}
