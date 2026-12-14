using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

internal static class H5056ActualReferenceIntegration
{
    public static H5056ExecutionContext? Resolve(EawCalculationRequest request)
    {
        if(request.HeatingDhwDefinitions.Any(d=>d.AnnexCProjectPlant is not null))
        {
            H5056AnnexCProjectIntegration.Validate(request);
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,H5056AnnexCProjectPlant.ProfileId).Validate();
        }
        var method=request.ActualReferenceMethod;
        if(method is null) return null;
        method.ClimateClasses?.RequireBasis(request.ClimateBasis);
        if(request.NativeSolarThermalPostingsByClimate.Count!=0) EawReferenceCompatibleRequestGuard.Validate(request);
        if(request.Project.UseZones.Count!=1 || request.HeatingDhwDefinitions.Count!=1 ||
            
            request.MonthlyEnergyNeedOverride is not null || request.ActivateNativeEn48InNationalCalculate ||
            request.NativeEn48HeatingCandidates.Count!=0 ||
            request.NativeUnifiedStorageEvidenceByClimate.Count!=0 || request.PhotovoltaicDefinitions.Count!=0 ||
            (request.CoolingDefinitions.Count!=0 && !request.CatalogActualServicesOnly) || request.NativeSharedThermalServicePlansByClimate.Count!=0)
            throw new InvalidOperationException("REF7 actual boiler reference comparison: unsupported or competing physical posting boundary.");
        if(H5056ActualReferenceMethod.IsPhysicalActualPlant(request.HeatingDhwDefinitions.Single()) &&
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse)
            throw new InvalidOperationException("REF7G physical boiler comparison currently requires EFH.");
        if(H5056ActualReferenceMethod.IsPhysicalHeatPump(request.HeatingDhwDefinitions.Single()) && (request.RltDefinitions.Count!=0 || request.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural)))
            throw new InvalidOperationException("REF7K: physical HP comparison currently requires natural ventilation.");
        if(request.CatalogActualServicesOnly)
        {
            if(!H5050CatalogComparisonEnergy.SupportsOfficeServices(request)) throw new InvalidOperationException("REF9S unsupported actual service boundary");
            return method.Resolve(request.HeatingDhwDefinitions.Single(),true);
        }
        var mech=request.Project.VentilationDefinitions.Where(x=>x.Mode!=VentilationMode.Natural).ToArray();
        if(H5056ActualReferenceMethod.UsesLocalServiceCalendar(request.HeatingDhwDefinitions.Single()))
        {
            if(request.RltDefinitions.Count!=0 || mech.Length!=1 || mech.Any(x=>x.Mode!=VentilationMode.Mechanical || x.MechanicalVentilatedVolumeFraction!=1)) throw new InvalidOperationException("REF7C: local service comparison owns fan posting; competing RLT posting refused.");
            return method.Resolve(request.HeatingDhwDefinitions.Single(),request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding);
        }
        if(mech.Length>1 || request.RltDefinitions.Count!=mech.Length || mech.Any(x=>x.Mode!=VentilationMode.Mechanical || x.MechanicalVentilatedVolumeFraction!=1) ||
            request.RltDefinitions.Any(x=>x.SystemKind!=H5057SystemKind.AirRenewal || x.Conditioning!=H5057ConditioningKind.None ||
                x.ResidentialMechanicalNightVentilation!=false || x.ResidentialAnnualFanBoundaryConfirmed || x.DiagnosticEquipmentIndependentHeatingDays ||
                x.AirHeating is not null || x.FrostProtection is not null || x.HumidifierKind!=H5057HumidifierKind.None || !x.SourceInputsClosed) ||
            mech.Any(x=>!request.RltDefinitions.Any(d=>d.VentilationId==x.Id)))
            throw new InvalidOperationException("REF7 actual boiler reference comparison requires declared unambiguous LE heating-fan ownership.");
        return method.Resolve(request.HeatingDhwDefinitions.Single(),request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding);
    }
    public static ClimateResult HeatingClimate(ClimateResult x,H5056ActualReferenceMethod? method) =>
        method?.DesignOutdoorTemperatureCelsius is double t ? new ClimateResult(x.Basis,x.MonthlyOutdoorTemperatureCelsius,
            x.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,x.MonthlyDailyTemperatureAmplitudeKelvin,x.MonthlyTemperatureAmplitudeKelvin,
            t,x.NormalSummerOutdoorTemperatureCelsius,x.ClimateRegionCode,x.Location,x.SurfaceIrradiation,x.Provenance) : x;
    public static IReadOnlyList<H5057OperatingPeriodSchedule> FanSchedules(EawOrchestrationResult run,IUsageProfileService profiles)
    {
        if(run.Request.RltDefinitions.Count==0) return Array.Empty<H5057OperatingPeriodSchedule>();
        var infrared=H5056ActualReferenceMethod.IsInfrared(run.Request.HeatingDhwDefinitions.Single());
        if(infrared) return H5056H5057PeriodCoupling.BuildSchedules(run.EffectiveProject,run.H5056HeatingPeriods!,profiles,run.Request.RltDefinitions.Select(x=>x with {DiagnosticEquipmentIndependentHeatingDays=true}).ToArray());
        var receipt=H5056ActualReferenceMethod.UsesIndependentBaseCalendar(run.Request.HeatingDhwDefinitions.Single()) ? H5050IndependentHeatingMonthDiagnostic.Calculate(run,profiles) : H5050IndependentHeatingMonthDiagnostic.CalculateActualResidentialReferenceVentilation(run,profiles);
        return run.EffectiveProject.UseZones.Select(z=>new H5057OperatingPeriodSchedule(z.Id,
            Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray(),
            z.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(), receipt.Zones.Single(x=>x.ZoneId==z.Id.Value).CalendarHeatingDays,
            true,"REF7 comparison convention: reference ventilation calendar of actual building; not statutory admission").Validate()).ToArray();
    }

    // Shared two-pipe network: carry the final recoverable energy into the building
    // and repeat the service calculation. Only a separate comparison execution can call this.
    public static H5056HeatingDhwResult CloseTwoPipe(EawOrchestrationResult run,IUsageProfileService profiles,H5056ExecutionContext context,H5056HeatingDhwResult initial,CancellationToken cancellation)
    {
        var request=run.Request; var definition=request.HeatingDhwDefinitions.Single();
        if(!context.ValidationOnlyContext || !context.DiagnosticContinuousTwoPipe || request.ActualReferenceMethod is null || !H5056ActualReferenceMethod.IsTwoPipe(definition)) throw new InvalidOperationException("REF7B shared network comparison only.");
        var solver=new H5056HeatingDhwCalculator();var climate=HeatingClimate(run.Climate!,request.ActualReferenceMethod);
        var zone=run.EffectiveProject.UseZones.Single(); var original=run.H5056DhwPreBalance!; var old=original.Zones.Single().RecoverableDhwLossesKilowattHours;
        var effective=run.EffectiveProject;var transfer=effective.ExternalBalanceTransfers.ZoneTransfers.SingleOrDefault(x=>x.ZoneId==zone.Id);
        var policies=request.Policies;
        H5056HeatingPeriodResult Period(H5056HeatingPeriodResult basis,MonthlyValues<EnergyKWh> recovery)=>basis with {Zones=basis.Zones.Select(z=>z with {
            Months=z.Months.Select((m,i)=>{var active=m.HeatTransferHeatingKilowattHours>0 && (m.BaseHeatGainsHeatingKilowattHours+recovery[i])/m.HeatTransferHeatingKilowattHours<=2;
                return m with {HeatingDays=active?m.CalendarDays:0,HeatingFraction=active?1d:0d,HeatingFractionBranch="REF7B shared-network recovery calendar"};}).ToArray(),HeatingDaysSourceClosed=false,HeatingFractionSourceClosed=false,MappingState=H5056ActualReferenceMethod.PeriodMapping,
            SourceNote="REF7B comparison, shared network service recovery; no statutory claim"}).ToArray()};
        var current=initial.Zones.Single().RecoverableDhwLossesKilowattHours;
        var periods=Period(run.H5056HeatingPeriods!,current);
        var result=solver.CompleteSystemCalculation(effective,new[]{definition},original,run.MonthlyDemand!,climate,profiles,periods,run.Transmission,run.Ventilation,executionContext:context);
        for(int iter=0;iter<60;iter++)
        {
            cancellation.ThrowIfCancellationRequested();
            current=result.Zones.Single().RecoverableDhwLossesKilowattHours;
            if(Enumerable.Range(0,12).Max(i=>Math.Abs(current[i]-old[i]))<=1e-6)
            {
                run.H5056HeatingPeriods=periods;
                // The independent ventilation-reference state excludes the equipment gains;
                // the shared-network recovery is applied exactly once to its fan calendar.
                if(request.RltDefinitions.Count!=0)
                {
                    var rd=H5050IndependentHeatingMonthDiagnostic.Calculate(run,profiles).Zones.Single();
                    var hd=Enumerable.Range(0,12).Select(i=>rd.HeatTransferKWh[i]>0 && (rd.GainsKWh[i]+current[i])/rd.HeatTransferKWh[i]<=2?(double)DateTime.DaysInMonth(2025,i+1):0d).ToArray();
                    var sched=new H5057OperatingPeriodSchedule(zone.Id,Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray(),zone.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),hd,true,"REF7B shared-network fan calendar candidate");
                    var rlt=new H5057RltCalculator();run.H5057Rlt=rlt.CompletePostBalance(effective,request.RltDefinitions,rlt.CalculatePreBalance(effective,request.RltDefinitions,profiles),run.MonthlyDemand!,run.Climate!,profiles,new[]{sched});
                }
                return result;
            }
            var pre=original with {Zones=new[]{original.Zones.Single() with {RecoverableDhwLossesKilowattHours=current}}};
            var candidate=effective with {ExternalBalanceTransfers=new ExternalBalanceTransfers(new[]{new ZoneExternalBalanceTransfer(zone.Id,current,transfer?.LightingHeatGains??MonthlyValues<EnergyKWh>.Zero,"REF7B shared network recovery")})};
            var prepared=run.Prepared! with {Project=candidate};
            var internalGains=new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,null,new InternalHeatGainCalculationOptions(policies.LightingRoomLoadFactorPolicy,true,true,policies.InternalGainTimeBasis)).Result ?? throw new InvalidOperationException("REF7B missing gains");
            var gains=new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,run.Climate!,run.Transmission!,internalGains,run.SolarGains!,new TotalHeatGainCalculationOptions(policies.ReversedFlowGainPolicy,policies.InternalGainBasis,true)).Result ?? throw new InvalidOperationException("REF7B missing total gains");
            var demand=new B8110MonthlyDemandCalculator().Calculate(prepared,run.HeatTransfer!,gains,run.ThermalStorage!,new MonthlyDemandCalculationOptions(policies.CoolingBalancePolicy,policies.ZeroGainRatioPolicy,true,1e-12)).Result ?? throw new InvalidOperationException("REF7B missing demand");
            periods=Period(new H5056HeatingPeriodCalculator().Calculate(candidate,pre,demand,run.Climate!),current);
            result=solver.CompleteSystemCalculation(candidate,new[]{definition},pre,demand,climate,profiles,periods,run.Transmission,run.Ventilation,executionContext:context);
            run.EffectiveProject=candidate;run.Prepared=prepared;run.InternalGains=internalGains;run.TotalGains=gains;run.MonthlyDemand=demand;run.H5056DhwPreBalance=pre;
            old=current;
        }
        throw new InvalidOperationException("REF7B shared-network recovery did not converge within 60 iterations.");
    }
}
