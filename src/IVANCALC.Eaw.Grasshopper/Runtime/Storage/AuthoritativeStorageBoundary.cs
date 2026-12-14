using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using O = IVANCALC.Eaw.Orchestration;
using N = IVANCALC.Eaw.Normative.At2025.H5056_1;
using K = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using C = IVANCALC.Eaw.Core.Model.ClimateBasis;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static partial class UnifiedStorageLedgerRuntime
{
    public sealed record MaterializedBoundary(BuildingServiceBoundary Boundary,
        IReadOnlyList<string> ReplacedStorageIds, IReadOnlyList<double> OriginalHeatingDutyKwh,
        IReadOnlyList<double> OriginalDhwDutyKwh, IReadOnlyList<double> RemovedHeatingStorageLossKwh,
        IReadOnlyList<double> RemovedDhwStorageLossKwh, IReadOnlyList<double> RemovedStorageRecoveryKwh)
    {
        public IReadOnlyList<NativeCalendarMonth>? HeatPumpCalendar {get;init;}
        public double? HeatPumpQualityFactor {get;init;}
        public IReadOnlyList<NativeSinkMonth>? NativeSinkBoundary {get;init;}
        public IReadOnlyList<NativeAuxiliaryMonth>? NativeAuxiliaryBoundary {get;init;}
    }
    public sealed record NativeSinkMonth(int Month,double CircuitFlowC,double CircuitMeanC,double DhwSinkC,
        IReadOnlyDictionary<int,double> GeneratorFlowByDailyClass);
    public sealed record NativeAuxiliaryMonth(int Month,double HeatingEmissionKwh,double HeatingDistributionKwh,
        double DhwDistributionKwh,double DhwExchangerKwh,double ReplacedHeatingStoragePumpKwh,double ReplacedDhwStoragePumpKwh,
        double Eq38DhwCreditKwh,double LegacyHeatingRecoveryReceiptKwh,double LegacyDhwRecoveryReceiptKwh,
        double LegacyGenerationAuxiliaryKwh,double LegacyHeatPumpAuxiliaryKwh);
    public sealed record NativeCalendarMonth(int Month,double HeatingDays,double OutdoorMeanC,
        IReadOnlyDictionary<(int Daily,int Hourly),int> Classes);

    /// <summary>REF7V: execute the installed comparison building once, then recover the actual
    /// pre-generation H5056 Eq.74/38 inputs from its own trace. All authored legacy tank IDs
    /// must be explicitly replaced. This is not a national topology mutation or admission.
    /// A comparison calendar is retained, not asserted to be the statutory calendar.</summary>
    public static MaterializedBoundary MaterializeBuildingServiceBoundary(O.EawCalculationRequest request,
        int year,string targetStorageId,IReadOnlyList<string> replacedStorageIds,bool resolveNationalBoundary=false)
    {
        ArgumentNullException.ThrowIfNull(request);ArgumentNullException.ThrowIfNull(replacedStorageIds);
        Check(year>=1900&&year<=2200&&!DateTime.IsLeapYear(year)&&!string.IsNullOrWhiteSpace(targetStorageId)&&
            request.Project.UseZones.Count==1&&request.HeatingDhwDefinitions.Count==1&&
            request.ActualReferenceMethod is not null&&request.ReferenceComparisonMethod is null&&
            request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null&&
            request.NativeSolarThermalPostingsByClimate.Count==0&&request.NativeUnifiedStorageEvidenceByClimate.Count==0,
            "REF7V-REQUEST","one installed native-climate comparison zone with a non-leap calendar and no competing overrides required");
        var settings=O.EawReferenceCompatibleSettings.FromRequest(request);
        Check(settings.State==O.EawReferenceCompatibleState.Actual&&settings.ClimateClasses is null,
            "REF7V-REQUEST","installed actual state and native climate classes required");
        var def=request.HeatingDhwDefinitions.Single();
        var oldIds=def.StorageTopology.Select(x=>x.PhysicalStorageId).ToArray();
        Check(oldIds.Length>0&&oldIds.All(x=>!string.IsNullOrWhiteSpace(x))&&
            oldIds.Distinct(StringComparer.Ordinal).Count()==oldIds.Length&&
            oldIds.ToHashSet(StringComparer.Ordinal).SetEquals(replacedStorageIds)&&replacedStorageIds.Count==oldIds.Length&&
            def.StorageTopology.Count(x=>x.ServiceRole==N.H5056StorageServiceRole.DomesticHotWater)==1&&
            def.StorageTopology.Count(x=>x.ServiceRole==N.H5056StorageServiceRole.SpaceHeating)<=1&&
            def.StorageTopology.All(x=>x.ServiceRole is N.H5056StorageServiceRole.DomesticHotWater or N.H5056StorageServiceRole.SpaceHeating),
            "REF7V-OWNERSHIP","all and only independently authored heating/DHW tanks must be explicitly replaced");
        var run=new O.At2025EawCalculationOrchestrator().Calculate(request);
        var z=run.H5056HeatingDhw?.Zones.SingleOrDefault();
        Check(run.Exception is null&&run.Climate?.Basis==request.ClimateBasis&&z is not null&&z.ZoneId==def.ZoneId&&
            z.FinalBalance?.ServiceBalanceMonths is {Count:12}&&z.DhwLosses is not null&&run.GetReferenceCompatibleResult() is not null,
            "REF7V-SOURCE","executed H5056 trace and actual comparison result required");
        var ledger=z!.Ledger;var f=z.FinalBalance!;var dhw=z.DhwLosses!;
        var rows=new BuildingServiceMonth[12];var oh=new double[12];var ow=new double[12];var hl=new double[12];var wl=new double[12];var rec=new double[12];
        for(int i=0;i<12;i++){
            var m=f.ServiceBalanceMonths![i];
            Check(m.Month==i+1&&m.BoundaryMode==N.H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance.ToString()&&
                double.IsFinite(m.HeatingFraction)&&m.HeatingFraction>=0&&m.HeatingFraction<=1&&
                m.NumericalParameter>0&&m.DirectAirHeatingSupply==0&&m.AnnexBAdditionalGenerationHeat==0&&
                ledger.AirHeatingLosses[i]==0&&ledger.AirHeatingRecoverableLosses[i]==0&&
                f.RecoverableSolarPipeLossesKilowattHours[i]==0&&ledger.SolarThermalYieldHeating[i]==0&&ledger.SolarThermalYieldDhw[i]==0,
                "REF7V-TERMS","only water-heating service boundary without competing air/solar/Annex B terms is supported");
            hl[i]=ledger.HeatingStorageLosses[i];wl[i]=ledger.DhwStorageLosses[i];
            var rh=z.HeatingStorage?.ConditionedMonthlyLosses[i]??0;var rw=dhw.ConditionedStorageLosses[i];rec[i]=rh+rw;
            Check(Near(hl[i],z.HeatingStorage?.TotalMonthlyLosses[i]??0)&&Near(wl[i],dhw.StorageLosses[i])&&
                (hl[i]==0||def.StorageTopology.Any(x=>x.ServiceRole==N.H5056StorageServiceRole.SpaceHeating))&&
                rh>=0&&rh<=hl[i]+1e-9&&rw>=0&&rw<=wl[i]+1e-9&&
                f.RecoverableHeatingLossesKilowattHours[i]>=rh&&m.FinalDhwRecovery>=rw,
                "REF7V-STORAGE","source trace must independently partition all replaced tank losses and recovery");
            var ql=Math.Max(0,m.SignedHeatTransfer*m.HeatingFraction);var qg=Math.Max(0,m.BaseGains*m.HeatingFraction);
            var hrec=f.RecoverableHeatingLossesKilowattHours[i];var wrec=m.FinalDhwRecovery;
            var gamma=K.Eq19HeatingGainLossRatio(ql,qg,hrec,wrec,0,0);
            var eta=double.IsPositiveInfinity(gamma)?0:K.Eq17To18UtilizationFactor(gamma,m.NumericalParameter);
            oh[i]=K.Eq74RequiredHeatingEnergy(ql,ledger.HeatingEmissionLosses[i],ledger.HeatingDistributionLosses[i],hl[i],0,0,eta,qg,hrec,wrec);
            ow[i]=K.Eq38RequiredDhwEnergy(m.UsefulDhw,ledger.DhwEmissionLosses[i],ledger.DhwDistributionLosses[i],wl[i],0,0,m.DhwDistributionAuxiliaryBeforeGeneration,m.DhwExchangerAuxiliaryBeforeGeneration);
            Check(Near(eta,m.Utilization)&&Near(oh[i],m.RequiredHeating)&&Near(ow[i],m.RequiredDhw),
                "REF7V-REPLAY","actual H5056 pre-generation trace must reproduce before removing tank terms");
            rows[i]=new(i,ql,qg,m.NumericalParameter,ledger.HeatingEmissionLosses[i],ledger.HeatingDistributionLosses[i],
                hrec-rh,wrec-rw,m.UsefulDhw,ledger.DhwEmissionLosses[i],ledger.DhwDistributionLosses[i],
                m.DhwDistributionAuxiliaryBeforeGeneration,m.DhwExchangerAuxiliaryBeforeGeneration);
        }
        var basis=request.ClimateBasis==C.Reference?"REFERENCE":"SITE";
        var boundary=new BuildingServiceBoundary(def.ZoneId.Value,basis,year,targetStorageId,
            "REF7V:executed-H5056-comparison:Eq74/38:replace-all-authored-tanks:"+string.Join(";",oldIds),Array.AsReadOnly(rows));
        var result=new MaterializedBoundary(boundary,Array.AsReadOnly(oldIds),Array.AsReadOnly(oh),Array.AsReadOnly(ow),Array.AsReadOnly(hl),Array.AsReadOnly(wl),Array.AsReadOnly(rec));
        if(z.ReferenceHeatPumpCrossClassCells is {Count:>0} cells){
            var calendar=Enumerable.Range(1,12).Select(month=>{
                var mc=cells.Where(x=>x.Month==month).ToArray();
                var days=DateTime.DaysInMonth(year,month);
                Check(mc.Length>0&&mc.All(x=>double.IsFinite(x.CalendarHours)&&x.CalendarHours>0&&x.CalendarHours==Math.Round(x.CalendarHours))&&
                    mc.Sum(x=>x.CalendarHours)==days*24,"REF7V-CLASSES","native executed heat-pump temperature classes must cover the calendar exactly");
                var classes=new System.Collections.ObjectModel.ReadOnlyDictionary<(int Daily,int Hourly),int>(mc.ToDictionary(x=>(x.DailyClass,x.HourlyClass),x=>checked((int)x.CalendarHours)));
                return new NativeCalendarMonth(month,f.ServiceBalanceMonths![month-1].HeatingDays,run.Climate!.MonthlyOutdoorTemperatureCelsius[month-1],classes);
            }).ToArray();
            var quality=cells.Select(x=>x.CrossClassQualityFactor).Distinct().ToArray();
            Check(quality.Length==1&&quality[0] is >0,"REF7V-QUALITY","one executed heat pump quality factor required");
            result=result with{HeatPumpCalendar=Array.AsReadOnly(calendar),HeatPumpQualityFactor=quality[0]};
        }
        if(resolveNationalBoundary){
            var circ=z.HeatingDistribution;
            var aux=z.AuxiliaryEnergy;
            var input=def.DhwTopology?.LossInput;
            var authored=def.HeatingDistributionAuthoring;
            Check(circ is {Months.Count:12}&&aux is not null&&input is {StorageType:N.H5056DhwStorageType.IndirectHeatPumpPost1994}&&
                authored?.DesignFlowTemperatureCelsius is >0&&authored.DesignReturnTemperatureCelsius is >0&&result.HeatPumpCalendar is {Count:12},
                "REF7Y-SINK","explicit water heating circuit, heat-pump store, native classes and auxiliary trace required");
            var defaultDhw=N.H5056DhwLossCatalog.StorageMeanTemperatureCelsius(input!);
            Check(Near(dhw.StorageMeanTemperatureCelsius,defaultDhw)&&
                (def.Overrides?.DhwMeanTemperatureCelsius is null || Near(def.Overrides.DhwMeanTemperatureCelsius.Value,defaultDhw)),
                "REF7Y-SINK","explicit DHW sink contradicts Table16 default; project-specific authority required");
            var design=authored!.DesignFlowTemperatureCelsius!.Value;
            var indoor=run.EffectiveProject.UseZones.Single().ResolveUsageProfile(new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository())).HeatingSetpointCelsius;
            // Indoor temperature is sourced from the executed HP conversion, not the controller target.
            var sinks=new List<NativeSinkMonth>();var auxiliaries=new List<NativeAuxiliaryMonth>();
            for(int i=0;i<12;i++){
                var c=circ!.Months[i];var cal=result.HeatPumpCalendar![i];var m=f.ServiceBalanceMonths![i];
                // Section 5.3 specifies the medium supplied by the generator without the emitter exponent.
                // Interval substitution into Eq.5 is the existing B11J comparative selector, not new statutory authority.
                var selector=cal.HeatingDays>0?N.H5056GeneratorSinkDiagnostic.Selector(N.H5056GeneratorSinkPolicy.IntervalGeneratorLinear,c,indoor,design):null;
                var map=cal.Classes.Keys.Select(k=>k.Daily).Distinct().ToDictionary(k=>k,k=>selector?.Invoke(k)??design);
                sinks.Add(new(i+1,c.FlowTemperatureCelsius??design,c.MeanHeatingCircuitTemperatureCelsius,defaultDhw,
                    new System.Collections.ObjectModel.ReadOnlyDictionary<int,double>(map)));
                Check(Near(m.DhwDistributionAuxiliaryBeforeGeneration,aux!.DhwDistributionAuxiliary[i])&&Near(m.DhwExchangerAuxiliaryBeforeGeneration,aux.DhwHeatExchangerAuxiliary[i]),
                    "REF7Y-AUX","Eq.38/143 credit must retain the original independent WV/WT owner");
                auxiliaries.Add(new(i+1,aux.HeatingEmissionAuxiliary[i],aux.HeatingHydronicDistributionAuxiliary[i],
                    aux.DhwDistributionAuxiliary[i],aux.DhwHeatExchangerAuxiliary[i],aux.HeatingStorageAuxiliary[i],aux.DhwStorageAuxiliary[i],
                    .5*(m.DhwDistributionAuxiliaryBeforeGeneration+m.DhwExchangerAuxiliaryBeforeGeneration),aux.HeatingPumpRecoveredHeat[i],aux.DhwPumpRecoveredHeat[i],
                    aux.HeatingGenerationAuxiliary[i]+aux.DhwGenerationAuxiliary[i],aux.HeatPumpAuxiliary[i]));
            }
            result=result with{NativeSinkBoundary=sinks.AsReadOnly(),NativeAuxiliaryBoundary=auxiliaries.AsReadOnly()};
        }
        return result;
    }

    public sealed record CoupledNationalSettlement(CoupledBalance Balance,NationalMonthlySettlement Settlement)
    {
        public bool NationalPostingAdmitted=>false;
    }
    /// <summary>Settle only the final converged physical trajectory. Do not replay an
    /// uncoupled calendar or discard nonzero recovery. External service-charge and
    /// temperature authorities are still required; no production posting is authorized.</summary>
    public static CoupledNationalSettlement RunCoupledWithNationalMonthlySettlement(Plan plan,BuildingServiceBoundary boundary,
        Func<IReadOnlyList<MonthlyAcceptedHeat>,O.H5056NationalStorageConversionPlan> independentlyAllocated,
        double toleranceKwh=1e-6,int maximumIterations=40)
    {
        ArgumentNullException.ThrowIfNull(independentlyAllocated);
        var coupled=RunCoupledCore(plan,boundary,toleranceKwh,maximumIterations);
        var settlement=SettleNationalMonthly(plan,coupled.Trajectory,independentlyAllocated,false);
        return new(coupled.Balance,settlement);
    }
}
