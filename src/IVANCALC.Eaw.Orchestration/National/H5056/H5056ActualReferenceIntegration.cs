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
        var climate=HeatingClimate(run.Climate!,request.ActualReferenceMethod);
        var zone=run.EffectiveProject.UseZones.Single();
        H5056HeatingPeriodResult Period(H5056HeatingPeriodResult basis,MonthlyValues<EnergyKWh> recovery)=>basis with {Zones=basis.Zones.Select(z=>z with {
            Months=z.Months.Select((m,i)=>{var active=m.HeatTransferHeatingKilowattHours>0 && (m.BaseHeatGainsHeatingKilowattHours+recovery[i])/m.HeatTransferHeatingKilowattHours<=2;
                return m with {HeatingDays=active?m.CalendarDays:0,HeatingFraction=active?1d:0d,HeatingFractionBranch="REF7B shared-network recovery calendar"};}).ToArray(),HeatingDaysSourceClosed=false,HeatingFractionSourceClosed=false,MappingState=H5056ActualReferenceMethod.PeriodMapping,
            SourceNote="REF7B comparison, shared network service recovery; no statutory claim"}).ToArray()};
        var firstRecovery=initial.Zones.Single().RecoverableDhwLossesKilowattHours;
        var periods=Period(run.H5056HeatingPeriods!,firstRecovery);
        var result=MonthlyHeatRecovery.Solve(run,profiles,context,climate,periods,null,
            (pre,output)=>pre with {RecoverableDhwLossesKilowattHours=output.RecoverableDhwLossesKilowattHours},
            Period,null,"REF7B shared network recovery",cancellation);
        MonthlyHeatRecovery.VerifyPipeRecovery(result.Zones.Single(),"REF7B shared network");
        var current=result.Zones.Single().RecoverableDhwLossesKilowattHours;
        var effective=run.EffectiveProject;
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
}

/// <summary>One Eq.21 fixed point between B8110 demand and H5056 services.
/// Re-evaluate the building with the previous service recovery exactly once.
/// Operating calendars and pipe losses remain owned by their physical operators.</summary>
internal static class MonthlyHeatRecovery
{
    internal const int PassLimit=60;
    internal const double ToleranceKwh=1e-6;

    // Compare each service separately. Neither annual totals nor a net
    // carrier sum can reveal a transfer between months, machines or services.
    internal static double VectorChange(double[][] current,double[][] previous)
    {
        if(current.Length==0||current.Length!=previous.Length)
            throw new InvalidOperationException("Coupled monthly service roster changed.");
        double error=0;
        for(int i=0;i<current.Length;i++)
            error=Math.Max(error,MaximumChange(current[i],previous[i]));
        return error;
    }

    internal static EawProject WithRecoveredWaterHeat(EawProject project,ZoneId zone,
        MonthlyValues<EnergyKWh> recovered,string source)
    {
        var transfers=project.ExternalBalanceTransfers.ZoneTransfers;
        if(project.UseZones.Count(z=>z.Id==zone)!=1||transfers.Count(t=>t.ZoneId==zone)!=1)
            throw new InvalidOperationException(source+" requires a unique existing DHW transfer.");
        return project with {ExternalBalanceTransfers=new ExternalBalanceTransfers(
            transfers.Select(t=>t.ZoneId==zone?t with {RecoverableDomesticHotWaterLosses=recovered}:t).ToArray())};
    }

    internal static H5056ZonePreBalanceResult WithPipeRecovery(H5056ZonePreBalanceResult prior,
        H5056ZoneHeatingDhwSystemResult output,string source)
    {
        var hours=VerifyPipeRecovery(output,source);
        var losses=output.DhwLosses!;
        var recovered=output.RecoverableDhwLossesKilowattHours;
        var breakdown=prior.RecoverableDhwBreakdown with {
            EmissionControlEquivalentPowerWatts=1000*losses.EmissionLosses.AnnualSum/hours,
            BranchLineEquivalentPowerWatts=1000*losses.BranchTemperatureChangeLosses.AnnualSum/hours,
            ConditionedDistributionAndRiserEquivalentPowerWatts=1000*losses.ConditionedDistributionLosses.AnnualSum/hours,
            StorageRecoverableAnnualKilowattHours=losses.ConditionedStorageLosses.AnnualSum,
            TotalRecoverableEquivalentPowerWatts=1000*recovered.AnnualSum/hours,
            PipeSourceOwnership=source+" prior iteration pipe receipt, final monthly data in DhwLosses"};
        return prior with {RecoverableDhwLossesKilowattHours=recovered,RecoverableDhwBreakdown=breakdown};
    }

    internal static double VerifyPipeRecovery(H5056ZoneHeatingDhwSystemResult output,string source)
    {
        var losses=output.DhwLosses ?? throw new InvalidOperationException(source+" missing DHW losses.");
        var recovered=output.RecoverableDhwLossesKilowattHours;
        var pipes=losses.PipeLedger;
        if(pipes is null||pipes.Count!=12||!pipes.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12)))
            throw new InvalidOperationException(source+" missing monthly pipe ledger.");
        var hours=pipes.Sum(x=>x.UsageHours);
        for(int m=0;m<12;m++)
        {
            var pipe=pipes[m];
            var branch=losses.BranchTemperatureChangeLosses[m];
            var expected=H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(
                losses.EmissionLosses[m],pipe.ConditionedKWh+branch,losses.ConditionedStorageLosses[m],0);
            var distribution=pipe.ConditionedKWh+pipe.UnconditionedKWh+branch;
            if(!double.IsFinite(expected)||!double.IsFinite(distribution)||!double.IsFinite(recovered[m])||
                !double.IsFinite(losses.DistributionLosses[m])||
                Math.Abs(expected-recovered[m])>ToleranceKwh||
                Math.Abs(distribution-losses.DistributionLosses[m])>ToleranceKwh)
                throw new InvalidOperationException(source+" inconsistent Eq.21 or pipe allocation in month "+(m+1));
        }
        if(!double.IsFinite(hours)||hours<=0)
            throw new InvalidOperationException(source+" missing shared network calendar.");
        return hours;
    }

    internal static H5056HeatingDhwResult Solve(EawOrchestrationResult run,IUsageProfileService profiles,
        H5056ExecutionContext context,ClimateResult heatingClimate,H5056HeatingPeriodResult periods,
        H5056HeatingDhwResult? seed,
        Func<H5056ZonePreBalanceResult,H5056ZoneHeatingDhwSystemResult,H5056ZonePreBalanceResult> update,
        Func<H5056HeatingPeriodResult,MonthlyValues<EnergyKWh>,H5056HeatingPeriodResult> calendar,
        Action<int,double,double?>? trace,string source,CancellationToken token,
        H5056CoupledPlant? independentPlant=null,
        IReadOnlyList<ZoneAnnualLightingEnergyInput>? lightingInputs=null,
        Func<MonthlyDemandResult,MonthlyDemandResult>? heatingBoundary=null,
        Func<EawProject,MonthlyDemandResult,H5056HeatingPeriodResult,H5057RltResult?>? processAir=null)
    {
        token.ThrowIfCancellationRequested();
        var request=run.Request;
        var policy=request.Policies;
        var project=run.EffectiveProject;
        var zone=project.UseZones.Single();
        var transfer=project.ExternalBalanceTransfers.ZoneTransfers.SingleOrDefault(x=>x.ZoneId==zone.Id);
        var prepared=run.Prepared!;
        var pre=run.H5056DhwPreBalance!;
        var demand=run.MonthlyDemand!;
        var climate=run.Climate!;
        var internalGains=run.InternalGains;
        var gains=run.TotalGains;
        // A state-owned graph is mutually exclusive with the installed graph.
        // Never resolve a reference generator against actual dispatch bindings.
        if(independentPlant is not null && (request.InstalledServices is not null||request.NationalServices is not null))
            throw new InvalidOperationException(source+" has competing installed and independent plant owners.");
        var plant=independentPlant??request.InstalledServices?.ForInstalledRows(request.HeatingDhwDefinitions);
        H5056HeatingDhwResult Evaluate()=>new H5056MonthlyServiceNetwork(project,request.HeatingDhwDefinitions,
            pre,demand,heatingClimate,profiles,periods,run.Transmission,run.Ventilation,context,
            processAir?.Invoke(project,demand,periods),processAir is null?null:request.RltDefinitions,
            postRltAuxiliary:processAir is not null){Plant=plant}.Calculate();
        var result=seed??Evaluate();
        double[]? previousHeating=null;
        double[]? previousCooling=null;
        for(int pass=1;pass<=PassLimit;pass++)
        {
            token.ThrowIfCancellationRequested();
            if(result.Zones.Count!=1||result.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error))
                throw new InvalidOperationException(source+": "+string.Join("; ",result.Diagnostics.Select(x=>x.Message)));
            var z=result.Zones.Single();
            var prior=pre.Zones.Single();
            if(z.ZoneId!=zone.Id||prior.ZoneId!=zone.Id||climate.Basis!=heatingClimate.Basis)
                throw new InvalidOperationException(source+" changed zone or climate.");
            var recovered=z.RecoverableDhwLossesKilowattHours;
            var thermal=demand.Zones.Single();
            var heat=thermal.HeatingDemand.ToArray();
            var cold=thermal.CoolingDemand.ToArray();
            var residual=MaximumChange(recovered.ToArray(),prior.RecoverableDhwLossesKilowattHours.ToArray());
            double? heatResidual=previousHeating is null?null:MaximumChange(heat,previousHeating);
            double? coldResidual=previousCooling is null?null:MaximumChange(cold,previousCooling);
            trace?.Invoke(pass,residual,heatResidual);
            // Do not accept unchanged heating while the same recovered water
            // heat is still changing cooling demand. Preserve the seedless
            // already-converged path, and both existing heating/recovery gates.
            if(residual<=ToleranceKwh&&
               (heatResidual<=ToleranceKwh&&coldResidual<=ToleranceKwh||seed is null&&previousHeating is null))
            {
                run.EffectiveProject=project;run.Prepared=prepared;run.InternalGains=internalGains;run.TotalGains=gains;
                run.MonthlyDemand=demand;run.H5056DhwPreBalance=pre;run.H5056HeatingPeriods=periods;
                return result;
            }
            if(pass==PassLimit)break;
            previousHeating=heat;
            previousCooling=cold;
            var next=update(prior,z);
            if(next.ZoneId!=zone.Id||!next.RecoverableDhwLossesKilowattHours.ToArray().SequenceEqual(recovered.ToArray()))
                throw new InvalidOperationException(source+" changed the physical recovery transfer.");
            pre=pre with {Zones=new[]{next}};
            project=project with {ExternalBalanceTransfers=new ExternalBalanceTransfers(new[]{
                new ZoneExternalBalanceTransfer(zone.Id,recovered,transfer?.LightingHeatGains??MonthlyValues<EnergyKWh>.Zero,source)})};
            prepared=prepared with {Project=project};
            internalGains=new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,lightingInputs,
                new InternalHeatGainCalculationOptions(policy.LightingRoomLoadFactorPolicy,true,true,policy.InternalGainTimeBasis))
                .Result??throw new InvalidOperationException(source+" missing internal gains");
            gains=new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,climate,run.Transmission!,internalGains,run.SolarGains!,
                new TotalHeatGainCalculationOptions(policy.ReversedFlowGainPolicy,policy.InternalGainBasis,true))
                .Result??throw new InvalidOperationException(source+" missing total gains");
            demand=new B8110MonthlyDemandCalculator().Calculate(prepared,run.HeatTransfer!,gains,run.ThermalStorage!,
                new MonthlyDemandCalculationOptions(policy.CoolingBalancePolicy,policy.ZeroGainRatioPolicy,true,1e-12))
                .Result??throw new InvalidOperationException(source+" missing demand");
            if(heatingBoundary is not null)demand=heatingBoundary(demand);
            periods=calendar(new H5056HeatingPeriodCalculator().Calculate(project,pre,demand,climate),recovered);
            result=Evaluate();
        }
        throw new InvalidOperationException(source+" failed to converge in 60 passes.");
    }

    internal static double MaximumChange(double[] current,double[] previous)
    {
        if(current.Length!=12||previous.Length!=12)
            throw new InvalidOperationException("Monthly recovery requires twelve aligned values.");
        // Validate every operand and subtraction before reduction. LINQ Max
        // can ignore NaN in a mixed finite/nonfinite vector.
        double error=0;
        for(int month=0;month<12;month++)
        {
            if(!double.IsFinite(current[month])||!double.IsFinite(previous[month]))
                throw new InvalidOperationException($"Nonfinite monthly feedback at month {month+1}.");
            var delta=Math.Abs(current[month]-previous[month]);
            if(!double.IsFinite(delta))
                throw new InvalidOperationException($"Nonfinite monthly feedback residual at month {month+1}.");
            error=Math.Max(error,delta);
        }
        return error;
    }
}
