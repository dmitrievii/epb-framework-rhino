using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Frozen REF11F/G comparative conventions. Historical numerical authority is
/// distinct from statutory authority. The mixed route reuses the original operator for
/// an independently owned VAV branch; shared fans are never evaluated as separate fans.</summary>
public static class H5057HistoricalValidationRecovery
{
    public const string Authority = "REF11F/G_AP_EQUIVALENT_COMPARATIVE";
    internal sealed record ThermalInput(double EffectiveRecovery, NonResidentialRltAirChangeTransfer Transfer);
    internal static ThermalInput Thermal(VentilationDefinition v, ResolvedUsageProfile p, IReadOnlyList<double> days)
    {
        var h=Enumerable.Range(0,12).Select(m=>H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(p.HygienicAirChangePerHour,p.DailyUsageHours,p.MonthlyUsageDays[m],days[m])).ToArray();
        var c=h.Select((x,m)=>x+(v.NightVentilationAvailable?H5057EquationKernel.Eq11NightMonthlyAirChange(p.NightAirChangePerHour??0,p.DailyNightVentilationHours??0,p.MonthlyUsageDays[m],days[m]):0)).ToArray();
        var phi=Math.Min(1,(v.HeatRecoveryTemperatureEfficiency??0)+.16*(v.HeatRecoveryMoistureEfficiency??0));
        return new(phi,new(v.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"REF11F AP-equivalent thermal hypothesis"));
    }
    // The historical comparison is an explicit thermal policy, not an
    // equipment owner. Apply its projection to the original branch roster
    // once, regardless of the number of branches. Retain the physical
    // ventilation definitions separately for process-flow calculations.
    internal static EawCalculationRequest ProjectThermalBranches(EawCalculationRequest request,
        IReadOnlyList<(VentilationDefinition V,ThermalInput T)> branches)
    {
        if(branches.Select(x=>x.V.Id).Distinct().Count()!=branches.Count||
            !branches.Select(x=>x.V.Id).SequenceEqual(request.Project.VentilationDefinitions.Select(v=>v.Id))||
            branches.Any(x=>x.V.Mode!=VentilationMode.Mechanical||
                !ReferenceEquals(x.V,request.Project.VentilationDefinitions.Single(v=>v.Id==x.V.Id))))
            throw new InvalidOperationException("Historical thermal projection requires the original mechanical branch roster.");
        if(request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0)
            throw new InvalidOperationException("Historical thermal projection cannot replace an existing air-change transfer.");
        return request with {
            Project=request.Project with {VentilationDefinitions=branches.Select(x=>x.V with {
                HeatRecoveryTemperatureEfficiency=x.T.EffectiveRecovery,HeatRecoveryDuctCorrectionFactor=1}).ToArray()},
            PreBalanceTransfers=request.PreBalanceTransfers with {
                RltAirChangeTransfers=branches.Select(x=>x.T.Transfer).ToArray()}};
    }

    internal static double MonthlyMeanCorrection(double integratedVolume,double nightVolume,double volume,double hygienicAch,double dailyUsage,double usageDays,double calendarDays,double dailyRlt,double indoor,double outdoor,double effectiveRecovery)
    {
        var processMean=(integratedVolume-nightVolume)/(24*calendarDays);
        var hygienicMean=volume*hygienicAch*dailyUsage*usageDays/(24*calendarDays);
        return MonthlyMeanKernel(processMean,hygienicMean,calendarDays,dailyRlt,usageDays,indoor,outdoor,effectiveRecovery);
    }
    internal static double MonthlyMeanKernel(double processMean,double hygienicMean,double calendarDays,double dailyRlt,double usageDays,double indoor,double outdoor,double recovery)
        =>H5057EquationKernel.Eq104AirHeatingDemandCorrection(processMean,hygienicMean,0,0,calendarDays,dailyRlt,usageDays,indoor,outdoor,recovery);

    public sealed record Branch(string ZoneId,string VentilationId,double? PhysicalSensibleRecovery,double? PhysicalMoistureRecovery,double EffectiveRecovery,
        IReadOnlyList<double> HeatingDemand,IReadOnlyList<double> CoolingDemand,IReadOnlyList<double> HeatingDays,
        IReadOnlyList<double>? NightDays,H5057RltResult Equipment,IReadOnlyList<H5057ApEquivalentVvs.Month>? VvsMonths);
    public sealed record Receipt(string State,IReadOnlyList<Branch> Branches,IReadOnlyList<string> SharedFanOwners,IReadOnlyList<string> Findings)
    {
        public string EvidenceAuthority=>Authority;
        public bool StatutoryAdmission=>false;
    }
    internal static Receipt Recover(EawCalculationRequest request,Func<EawCalculationRequest,EawOrchestrationResult> thermalReplay,CancellationToken token)
    {
        var owners=request.RltDefinitions.Where(d=>d.SharedFanOwner is not null).Select(d=>d.SharedFanOwner!.OwnerKey).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var findings=new List<string>();var branches=new List<Branch>();
        Receipt Result(string state)=>new(state,branches.AsReadOnly(),owners,findings.AsReadOnly());
        if(!H5057MixedNwgBoundary.IsDiagnosticScope(request)||request.ClimateBasis!=ClimateBasis.Reference||request.ClimateOverride is not null||request.MonthlyEnergyNeedOverride is not null)
            return Result("OUTSIDE_HISTORICAL_NATIVE_SCOPE");
        try
        {
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
            var project=request.Project;
            if(project.VentilationDefinitions.Count!=project.UseZones.Count||project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Mechanical||v.MechanicalVentilatedVolumeFraction!=1||v.ZoneIds.Count!=1)||
                project.VentilationDefinitions.Select(v=>v.ZoneIds.Single()).Distinct().Count()!=project.UseZones.Count)
                return Result("HISTORICAL_ONE_BRANCH_PER_ZONE_REQUIRED");
            // The recovered Variant 4 numerical evidence covers a steam humidifier
            // with tolerance, 73/50 recovery and no competing characteristic source.
            // Do not turn a dry branch into that fixture just to get a number.
            bool Eligible(H5057RltDefinition d,VentilationDefinition v) =>
                d.SharedFanOwner is null && d.SystemKind==H5057SystemKind.VariableVolumeProcess &&
                d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling &&
                d.HeatRecoveryKind==H5057HeatRecoveryKind.HeatAndMoisture &&
                d.HeatRecoveryFraction==.73 && d.MoistureRecoveryFraction==.50 &&
                v.HeatRecoveryTemperatureEfficiency==d.HeatRecoveryFraction && v.HeatRecoveryMoistureEfficiency==d.MoistureRecoveryFraction &&
                d.HumidifierKind==H5057HumidifierKind.Steam && d.HumidityRequirement==H5057HumidityRequirement.WithTolerance &&
                d.Humidifier?.SteamTechnology==H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance &&
                d.MonthlyProcessCharacteristics is null && d.ProcessCharacteristicVariantNumber is null &&
                d.MonthlyNightVentilationDays is null && !d.UseDeclaredNightBuildingTransfer && !d.IsCoupledNightCalendar && !d.IsComparativeNightCalendar &&
                !d.UseCatalogSiteClimateConversion && !d.UseLoadResolvedKvsCharacteristics && !d.UseAnnualProcessCharacteristic &&
                d.GroundHeatExchangerHeatingEfficiency==0 && d.GroundHeatExchangerCoolingEfficiency==0 && d.FrostProtection is null;
            var candidates=request.RltDefinitions.Where(d=>d.SharedFanOwner is null && d.SystemKind==H5057SystemKind.VariableVolumeProcess).ToArray();
            foreach(var d in candidates.Where(d=>!Eligible(d,project.VentilationDefinitions.Single(v=>v.Id==d.VentilationId))))
                findings.Add(FormattableString.Invariant($"REF11_VARIANT4_SCOPE_MISMATCH:{d.VentilationId.Value}: actual humidifier={d.HumidifierKind}, requirement={d.HumidityRequirement}, sensible={d.HeatRecoveryFraction}, moisture={d.MoistureRecoveryFraction}"));
            if(!candidates.Any(d=>Eligible(d,project.VentilationDefinitions.Single(v=>v.Id==d.VentilationId))))
            {
                if(owners.Length>0)findings.Add("SHARED_FAN_AND_COIL_OWNERS_REQUIRE_COMMON_SETTLEMENT_NOT_LEGACY_BRANCH_SUM");
                return Result("HISTORICAL_BRANCH_SCOPE_HOLD_NO_REPLAY");
            }
            var thermal=project.VentilationDefinitions.Select(v=>(V:v,T:Thermal(v,project.UseZones.Single(z=>z.Id==v.ZoneIds.Single()).ResolveUsageProfile(profiles),days))).ToArray();
            token.ThrowIfCancellationRequested();
            var run=thermalReplay(ProjectThermalBranches(request with {StopAfterBuildingDemandStage=11},thermal));
            if(run.Exception is not null||run.MonthlyDemand is null||run.Climate is null||run.Ventilation is null||run.H5056DhwPreBalance is not {IsCalculated:true}||run.Diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error)||run.H5050FinalEnergy is not null||run.GroupedNwgSettlement is not null)
            {findings.Add(run.Exception?.Message??string.Join(";",run.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error).Select(d=>d.Code)));return Result("HISTORICAL_THERMAL_REPLAY_HOLD");}
            var periods=new H5056HeatingPeriodCalculator().Calculate(run.EffectiveProject,run.H5056DhwPreBalance,run.MonthlyDemand,run.Climate);
            var physical=run.EffectiveProject with {VentilationDefinitions=project.VentilationDefinitions};
            var schedules=H5056H5057PeriodCoupling.BuildSchedules(physical,periods,profiles);
            foreach(var x in thermal)
            {
                token.ThrowIfCancellationRequested();
                var d=request.RltDefinitions.Single(d=>d.VentilationId==x.V.Id);
                if(!Eligible(d,x.V))continue;
                var zone=physical.UseZones.Single(z=>z.Id==x.V.ZoneIds.Single());
                var q=run.MonthlyDemand.Zones.Single(z=>z.ZoneId==zone.Id);
                var schedule=schedules.Single(s=>s.ZoneId==zone.Id);
                var projected=physical with {UseZones=new[]{zone},VentilationDefinitions=new[]{x.V}};
                var demand=run.MonthlyDemand with {Zones=new[]{q},HeatingDemand=q.HeatingDemand,CoolingDemand=q.CoolingDemand,AnnualHeatingDemandKilowattHours=q.AnnualHeatingDemandKilowattHours,AnnualCoolingDemandKilowattHours=q.AnnualCoolingDemandKilowattHours};
                var volume=run.Ventilation.Zones.Single(z=>z.ZoneId==zone.Id).EffectiveAirVolumeCubicMetres;
                try
                {
                    var result=H5057H5058ApEquivalentBoundary.CalculateRltEquipment(projected,d,demand,run.Climate,profiles,new[]{schedule},volume,x.T.EffectiveRecovery,findings);
                    if(!result.Rlt.IsCalculated||result.Rlt.Zones.Count!=1||result.Rlt.SourceSurfaceClosed||schedule.HeatingDays is null||result.VvsMonths?.Count!=12)
                    {findings.Add("HISTORICAL_BRANCH_RESULT_HOLD:"+x.V.Id.Value);continue;}
                    branches.Add(new(zone.Id.Value,x.V.Id.Value,d.HeatRecoveryFraction,d.MoistureRecoveryFraction,x.T.EffectiveRecovery,q.HeatingDemand.ToArray(),q.CoolingDemand.ToArray(),schedule.HeatingDays.ToArray(),result.Night,result.Rlt,result.VvsMonths));
                }
                catch(ArgumentException e){findings.Add(x.V.Id.Value+":"+e.Message);}
                catch(InvalidOperationException e){findings.Add(x.V.Id.Value+":"+e.Message);}
            }
            if(owners.Length>0)findings.Add("SHARED_FAN_AND_COIL_OWNERS_REQUIRE_COMMON_SETTLEMENT_NOT_LEGACY_BRANCH_SUM");
            return Result(branches.Count>0?"HISTORICAL_VAV_OPERATOR_RECOVERED_NONPOSTING":"HISTORICAL_BRANCH_HOLD");
        }
        catch(ArgumentException e){findings.Add(e.Message);return Result("HISTORICAL_RECOVERY_HOLD");}
        catch(InvalidOperationException e){findings.Add(e.Message);return Result("HISTORICAL_RECOVERY_HOLD");}
    }
}
