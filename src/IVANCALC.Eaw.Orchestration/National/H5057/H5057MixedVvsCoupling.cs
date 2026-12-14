using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Mixed CAV plus one independent VVS branch, native reference climate only.
/// Reuses Eq.5, the existing Eq.23/24 diagnostic and B8110 stage 11. The period-weighted
/// ACH transfer and common equipment posting remain unadjudicated. No energy posting.</summary>
public static class H5057MixedVvsCoupling
{
    public sealed record Step(int Index, double[] InputNightDays,double[] CandidateNightDays,double[] AvailableDays,
        double[] InputHeatingAch,double[] InputCoolingAch,double[] InputDayCoolingAch,double[] InputNightCoolingAch,
        double[] CandidateHeatingAch,double[] CandidateCoolingAch,double[] HeatingDemand,double[] CoolingDemand,double? NightResidual,double? AchResidual,string CalendarState,
        IReadOnlyList<H5057VvsMonthInput> Inputs,IReadOnlyList<H5057VvsMonthReceipt> Months)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<BuildingBranch>? IndependentBuildingDemand {get;init;}
    }
    public sealed record BuildingBranch(string ZoneId,string VentilationId,double[] HeatingDemand,double[] CoolingDemand,
        double[] HeatingAch,double[] CoolingAch);
    public sealed record Receipt(string State,bool Converged,string? ZoneId,string? VentilationId,
        IReadOnlyList<Step> Iterations,IReadOnlyList<string> Blockers,
        IReadOnlyList<H5057VvsReferenceTreatmentReceipt>? Treatment=null,
        IReadOnlyList<H5057CommonFanSettlement.Candidate>? CavFans=null,
        IReadOnlyList<H5057CommonAirTreatmentSettlement.Candidate>? CavTreatment=null)
    { public bool SourceInputsClosed=>false; public bool StatutoryAdmission=>false; }

    // Explicit comparative hypotheses, never selected by ordinary Calculate.
    internal enum TransferHypothesis { PeriodWeighted, IndependentFullUsage, HygienicFullUsage, AllHygienicFullUsage }
    internal enum CalendarHypothesis { Strict, Printed, BoundedProse }
    internal static Receipt Run(EawCalculationRequest request,EawOrchestrationResult initial,
        Func<EawCalculationRequest,EawOrchestrationResult> thermalReplay,CancellationToken cancellationToken,
        int maxIterations=80,double tolerance=1e-8) => RunComparison(request,initial,thermalReplay,cancellationToken,
            TransferHypothesis.PeriodWeighted,CalendarHypothesis.Strict,maxIterations,tolerance);

    internal static Receipt RunComparison(EawCalculationRequest request,EawOrchestrationResult initial,
        Func<EawCalculationRequest,EawOrchestrationResult> thermalReplay,CancellationToken cancellationToken,
        TransferHypothesis transferHypothesis,CalendarHypothesis calendarHypothesis,
        int maxIterations=80,double tolerance=1e-8) => RunCore(request,initial,thermalReplay,cancellationToken,
            transferHypothesis,calendarHypothesis,null,maxIterations,tolerance);

    // Fixed H5050 reference calendar is a distinct, non-posting comparison. Never
    // adopt it as an Eq.59 source decision solely on the basis of convergence.
    internal static Receipt RunIndependentPeriodComparison(EawCalculationRequest request,EawOrchestrationResult initial,
        Func<EawCalculationRequest,EawOrchestrationResult> thermalReplay,CancellationToken cancellationToken,
        TransferHypothesis transferHypothesis,CalendarHypothesis calendarHypothesis,
        H5050IndependentHeatingMonthDiagnostic.Receipt independent,
        int maxIterations=80,double tolerance=1e-8)
        => RunCore(request,initial,thermalReplay,cancellationToken,transferHypothesis,calendarHypothesis,
            independent ?? throw new ArgumentNullException(nameof(independent)),maxIterations,tolerance);

    private static Receipt RunCore(EawCalculationRequest request,EawOrchestrationResult initial,
        Func<EawCalculationRequest,EawOrchestrationResult> thermalReplay,CancellationToken cancellationToken,
        TransferHypothesis transferHypothesis,CalendarHypothesis calendarHypothesis,
        H5050IndependentHeatingMonthDiagnostic.Receipt? independent,int maxIterations,double tolerance)
    {
        var trace=new List<Step>(); string? zoneId=null,ventId=null;
        var sourceBlockers=new List<string>();
        if(independent is not null)sourceBlockers.Add("H5050_REFERENCE_PERIOD_COMPARISON_ONLY");
        if(transferHypothesis!=TransferHypothesis.PeriodWeighted||calendarHypothesis!=CalendarHypothesis.Strict)
            sourceBlockers.Add($"COMPARATIVE_ONLY:{transferHypothesis}/{calendarHypothesis}");
        Receipt Hold(string reason)=>new(reason,false,zoneId,ventId,trace.AsReadOnly(),
            new[]{reason,"STATUTORY_POSTING_HOLD"}.Concat(sourceBlockers)
            .Concat(trace.SelectMany(t=>t.Months).Any(m=>m.CapacityLimited)?new[]{"VVS_CAPACITY_LIMITED"}:Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray());
        if(request.ClimateBasis!=ClimateBasis.Reference||request.ClimateOverride is not null||request.MonthlyEnergyNeedOverride is not null)
            return Hold("REFERENCE_CLIMATE_AND_INDEPENDENT_DEMAND_REQUIRED");
        if(!H5057MixedNwgBoundary.IsDiagnosticScope(request)||initial.Climate is null||initial.MonthlyDemand is null||initial.H5056HeatingPeriods is null)
            return Hold("MIXED_NATIVE_SCOPE_REQUIRED");
        var vvs=request.RltDefinitions.Where(d=>d.SystemKind==H5057SystemKind.VariableVolumeProcess).ToArray();
        if(vvs.Length!=1||vvs[0].SharedFanOwner is not null||request.RltDefinitions.Any(d=>d.SystemKind is not (H5057SystemKind.VariableVolumeProcess or H5057SystemKind.ConstantVolumeProcess)))return Hold("ONE_INDEPENDENT_VVS_REQUIRED");
        var d=vvs[0];
        if(d.MonthlyProcessCharacteristics is not {Count:12})
        {
            if(!H5057NormativeDefaults.IsCatalogMoistureRecoveryCompatible(d))sourceBlockers.Add("VVS_UNEQUAL_HEAT_MOISTURE_RECOVERY_NO_CHARACTERISTIC_ROWS");
            if(d.HumidityRequirement==H5057HumidityRequirement.None&&d.HeatRecoveryKind==H5057HeatRecoveryKind.HeatAndMoisture)sourceBlockers.Add("VVS_DRY_MOISTURE_RECOVERY_NO_TABLE4_VARIANT");
        }
        var vent=request.Project.VentilationDefinitions.Single(v=>v.Id==d.VentilationId);
        if(vent.ZoneIds.Count!=1||!vent.NightVentilationAvailable||vent.Mode!=VentilationMode.Mechanical||vent.MechanicalVentilatedVolumeFraction!=1||d.MaximumVolumeFlowCubicMetresPerHour is not double design||!double.IsFinite(design)||design<=0||
            d.MonthlyNightVentilationDays is not null||d.UseDeclaredNightBuildingTransfer||d.IsCoupledNightCalendar||d.IsComparativeNightCalendar||d.SourceInputsClosed||
            d.UseCatalogSiteClimateConversion||d.UseLoadResolvedKvsCharacteristics||d.Conditioning!=H5057ConditioningKind.HeatingHumidificationCooling)
            return Hold("VVS_SOURCE_SCOPE_HOLD");
        var zone=request.Project.UseZones.Single(z=>z.Id==vent.ZoneIds.Single());zoneId=zone.Id.Value;ventId=vent.Id.Value;
        if(!zone.IsCooled)return Hold("ACTUAL_COOLING_SERVICE_REQUIRED");
        try
        {
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());var p=zone.ResolveUsageProfile(profiles);
            var volume=B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(request.Project,zone);
            var nightHours=d.DailyNightVentilationHoursOverride??p.DailyNightVentilationHours;
            var nightAch=d.NightVentilationAirChangePerHourOverride??p.NightAirChangePerHour;
            var daily=d.DailyRltHoursOverride??p.DailyRltHours??p.DailyUsageHours;
            if(nightHours is not double nh||nightAch is not double na||!double.IsFinite(nh)||!double.IsFinite(na)||nh<0||nh>8||na<0||daily+nh>24||p.CoolingSetpointCelsius is null)return Hold("NIGHT_DUTY_SOURCE_HOLD");
            double Sfp(bool extract)=>(extract?d.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond:d.SupplySpecificFanPowerWattsPerCubicMetrePerSecond)??
                H5057EquationKernel.Eq42To43SpecificFanPower((extract?d.ExtractPressureRisePascal:d.SupplyPressureRisePascal)??(extract?H5057NormativeDefaults.DefaultVvsExtractPressurePascal:H5057NormativeDefaults.DefaultVvsSupplyPressurePascal),
                    (extract?d.ExtractFanEfficiency:d.SupplyFanEfficiency)??H5057NormativeDefaults.DefaultFanTotalEfficiency);
            double F(bool extract)=>(extract?d.ConstantPressureFractionExtract:d.ConstantPressureFractionSupply)??H5057NormativeDefaults.DefaultVvsConstantPressureFraction;
            var calendar=H5056HeatingPeriodCalculatorCalendar.CalendarDaysAsDouble;
            // Recompute the independent state internally and reject a caller-supplied
            // receipt that is not identical to the existing native H5050 operator.
            if(independent is not null)
            {
                var verified=H5050IndependentHeatingMonthDiagnostic.Calculate(initial,profiles);
                if(System.Text.Json.JsonSerializer.Serialize(verified)!=System.Text.Json.JsonSerializer.Serialize(independent))
                    return Hold("INDEPENDENT_REFERENCE_PERIOD_RECEIPT_MISMATCH");
            }
            IReadOnlyList<H5057OperatingPeriodSchedule> Schedules(H5056HeatingPeriodResult periods)
                => independent is null ? H5056H5057PeriodCoupling.BuildSchedules(request.Project,periods,profiles)
                    : request.Project.UseZones.Select(z=>new H5057OperatingPeriodSchedule(z.Id,calendar.ToArray(),
                        z.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),
                        independent.Zones.Single(x=>x.ZoneId==z.Id.Value).CalendarHeatingDays.ToArray(),true,
                        "HF14 independent H5050 reference calendar comparison only; no statutory Eq.59 adoption").Validate()).ToArray();
            var calc=new H5057RltCalculator();
            var seedDefs=request.RltDefinitions.Select(x=>x.VentilationId==d.VentilationId?x with{MonthlyNightVentilationDays=new double[12]}:x).ToArray();
            var seed=calc.CalculatePreBalance(request.Project,seedDefs,profiles);
            if(!seed.IsCalculated)return Hold("VVS_PREBALANCE_SEED_HOLD");
            var fixedCav=seed.AirChangeTransfers.Where(t=>t.VentilationId!=vent.Id).ToArray();
            // Explicit whole-building hygienic comparison: use the existing LE
            // prebalance for each CAV zone, retaining the actual CAV process
            // definitions for the equipment postbalance. No recovery-rating change.
            if(transferHypothesis==TransferHypothesis.AllHygienicFullUsage)
            {
                if(independent is null)return Hold("INDEPENDENT_REFERENCE_PERIOD_REQUIRED");
                fixedCav=fixedCav.Select(t=>{
                    var cv=request.Project.VentilationDefinitions.Single(v=>v.Id==t.VentilationId);
                    if(cv.ZoneIds.Count!=1||cv.NightVentilationAvailable)throw new InvalidOperationException("HF14 one dry CAV branch without night duty required");
                    var cd=request.RltDefinitions.Single(v=>v.VentilationId==cv.Id);
                    var leDefinition=cd with{SystemKind=H5057SystemKind.AirRenewal,Conditioning=H5057ConditioningKind.None,SharedFanOwner=null,Humidifier=null,AirHeating=null,FrostProtection=null,SourceInputsClosed=false};
                    var leResult=calc.CalculatePreBalance(request.Project with{VentilationDefinitions=new[]{cv}},new[]{leDefinition},profiles);
                    if(!leResult.IsCalculated)throw new InvalidOperationException("HF14 CAV hygienic source unavailable");
                    return leResult.AirChangeTransfers.Single();
                }).ToArray();
            }
            if(fixedCav.Length!=request.RltDefinitions.Count-1||fixedCav.Select(t=>t.VentilationId).Distinct().Count()!=fixedCav.Length)return Hold("CAV_ROSTER_HOLD");
            var vvsSeed=seed.AirChangeTransfers.Single(t=>t.VentilationId==vent.Id);
            var h=vvsSeed.HeatingAirChangeRates.ToArray();var cDay=vvsSeed.CoolingAirChangeRates.ToArray();var night=new double[12];
            // Independent native LE characteristic: only the VVS branch is mapped to LE;
            // it is not a plant substitution and contributes no fan or treatment purchase.
            var leProject=request.Project with{VentilationDefinitions=new[]{vent with{NightVentilationAvailable=false}}};
            var leDef=d with{SystemKind=H5057SystemKind.AirRenewal,Conditioning=H5057ConditioningKind.None,SharedFanOwner=null,Humidifier=null,AirHeating=null,FrostProtection=null,SourceInputsClosed=false};
            var leSchedules=Schedules(initial.H5056HeatingPeriods);
            var lePre=calc.CalculatePreBalance(leProject,new[]{leDef},profiles);
            var le=calc.CompletePostBalance(leProject,new[]{leDef},lePre,initial.MonthlyDemand,initial.Climate,profiles,leSchedules);
            if(le.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error)||le.Zones.Count!=1||!le.OperatingPeriods.Single().SourceInputsClosed)return Hold("INDEPENDENT_LE_SOURCE_HOLD");
            var lh=le.Zones.Single().UsefulHeatingAirRenewal.ToArray();var lc=le.Zones.Single().UsefulCoolingAirRenewal.ToArray();
            // Earlier REF11E/F thermal comparison and H5057 Eq104 source note point
            // to hygienic-only building ventilation. Keep this explicit comparison
            // separate from actual process airflow and preserve the original recovery.
            var leTransfer=lePre.AirChangeTransfers.Single();
            if(transferHypothesis is TransferHypothesis.HygienicFullUsage or TransferHypothesis.AllHygienicFullUsage)
            {
                h=leTransfer.HeatingAirChangeRates.ToArray();cDay=leTransfer.CoolingAirChangeRates.ToArray();
            }
            for(int i=1;i<=maxIterations;i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Keep daytime ACH as an iterate and derive night ACH from the exact calendar
                // used in this B8110 replay. Relaxing total ACH separately would mix calendars.
                if(night.Any(x=>x>0)&&na*volume>design)return Hold("NIGHT_FLOW_EXCEEDS_DESIGN");
                var cNight=night.Select((v,m)=>H5057EquationKernel.Eq11NightMonthlyAirChange(na,nh,v,calendar[m])).ToArray();
                var c=cDay.Zip(cNight,(a,b)=>a+b).ToArray();
                var transfer=new NonResidentialRltAirChangeTransfer(vent.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"HF12 coupled Eq21/22 and Eq5 diagnostic; never statutory");
                var transfers=fixedCav.Append(transfer).ToArray();
                var run=thermalReplay(request with{StopAfterBuildingDemandStage=11,PreBalanceTransfers=request.PreBalanceTransfers with{RltAirChangeTransfers=transfers}});
                if(!run.Completed||run.MonthlyDemand is null||run.Climate is null||run.H5056DhwPreBalance is not {IsCalculated:true}||run.H5050FinalEnergy is not null||run.GroupedNwgSettlement is not null)
                    return Hold("B8110_STAGE11_HOLD:"+(run.Exception?.Message??string.Join(";",run.Diagnostics.Where(x=>x.Severity==DiagnosticSeverity.Error).Select(x=>x.Code))));
                if(run.H5057Rlt is null||!fixedCav.All(t=>run.H5057Rlt.AirChangeTransfers.Any(v=>v.VentilationId==t.VentilationId&&v.HeatingAirChangeRates.ToArray().SequenceEqual(t.HeatingAirChangeRates.ToArray())&&v.CoolingAirChangeRates.ToArray().SequenceEqual(t.CoolingAirChangeRates.ToArray()))))return Hold("CAV_TRANSFER_CHANGED");
                IReadOnlyList<BuildingBranch>? buildingBranches=independent is null?null:request.Project.UseZones.Select(z=>{
                    var v=request.Project.VentilationDefinitions.Single(v=>v.ZoneIds.Contains(z.Id));
                    var t=run.H5057Rlt.AirChangeTransfers.Single(t=>t.VentilationId==v.Id);
                    var q=run.MonthlyDemand.Zones.Single(q=>q.ZoneId==z.Id);
                    return new BuildingBranch(z.Id.Value,v.Id.Value,q.HeatingDemand.ToArray(),q.CoolingDemand.ToArray(),t.HeatingAirChangeRates.ToArray(),t.CoolingAirChangeRates.ToArray());
                }).ToArray();
                var periods=new H5056HeatingPeriodCalculator().Calculate(request.Project,run.H5056DhwPreBalance,run.MonthlyDemand,run.Climate);
                var schedules=Schedules(periods);
                var schedule=schedules.Single(x=>x.ZoneId==zone.Id);
                if(!schedule.SourceInputsClosed||schedule.HeatingDays is null)return Hold("HEATING_PERIOD_SOURCE_OPEN");
                var available=calendar.Zip(schedule.HeatingDays,(a,b)=>a-b).ToArray();
                var demand=run.MonthlyDemand.Zones.Single(z=>z.ZoneId==zone.Id);var qh=demand.HeatingDemand.ToArray();var qc=demand.CoolingDemand.ToArray();
                var strict=H5057NightCalendarBoundary.Resolve(qc,available,calendar);
                var candidate=strict.State=="CALENDAR_ADMISSIBLE_REQUIRES_COUPLED_PREBALANCE"?strict.CandidateDays?.ToArray():null;
                if(calendarHypothesis!=CalendarHypothesis.Strict)
                {
                    var compare=H5057NightCalendarBoundary.Compare(qc,available,calendar);
                    candidate=(calendarHypothesis==CalendarHypothesis.Printed?compare.PrintedDays:compare.BoundedProseDays)?.ToArray();
                    if(candidate is not null&&candidate.Where((v,m)=>v>available[m]+1e-9).Any())candidate=null;
                }
                if(candidate is null)
                {
                    trace.Add(new(i,night.ToArray(),strict.CandidateDays?.ToArray()??Array.Empty<double>(),available,h.ToArray(),c.ToArray(),cDay.ToArray(),cNight,Array.Empty<double>(),Array.Empty<double>(),qh,qc,null,null,strict.State,Array.Empty<H5057VvsMonthInput>(),Array.Empty<H5057VvsMonthReceipt>()){IndependentBuildingDemand=buildingBranches});
                    return Hold(strict.State);
                }
                H5057NightCalendarBoundary.ValidateDeclared(night,available,calendar);
                var inputs=Enumerable.Range(0,12).Select(m=>new H5057VvsMonthInput(calendar[m],p.MonthlyUsageDays[m],H5057EquationKernel.Eq3UsageDaysHeating(p.MonthlyUsageDays[m],schedule.HeatingDays[m],calendar[m]),H5057EquationKernel.Eq4UsageDaysCooling(p.MonthlyUsageDays[m],schedule.HeatingDays[m],calendar[m]),daily,p.DailyUsageHours,volume,qh[m],qc[m],lh[m],lc[m],p.HeatingSetpointCelsius,p.CoolingSetpointCelsius.Value,d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,p.HygienicAirChangePerHour,design,night[m]*nh,na*volume,Sfp(false),Sfp(true),F(false),F(true))).ToArray();
                var rows=inputs.Select(H5057VvsMonthlyDiagnostic.Evaluate).ToArray();
                var nextH=rows.Select(x=>x.HeatingMonthlyAch).ToArray();var nextDay=rows.Select(x=>x.CoolingMonthlyAch).ToArray();
                // B8110 independent heating/cooling demand branches are not actual fan duty.
                // Compare full-usage monthly means, consistent with the existing prebalance seed.
                // This is a hypothesis, NOT a source-adjudicated Eq21/22 replacement.
                if(transferHypothesis==TransferHypothesis.IndependentFullUsage)
                {
                    nextH=rows.Select((x,m)=>H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(x.OperatingHeatingFlow/volume,daily,p.MonthlyUsageDays[m],calendar[m])).ToArray();
                    nextDay=rows.Select((x,m)=>H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(x.OperatingCoolingFlow/volume,daily,p.MonthlyUsageDays[m],calendar[m])).ToArray();
                }
                if(transferHypothesis is TransferHypothesis.HygienicFullUsage or TransferHypothesis.AllHygienicFullUsage)
                {
                    nextH=leTransfer.HeatingAirChangeRates.ToArray();nextDay=leTransfer.CoolingAirChangeRates.ToArray();
                }
                var nextC=nextDay.Zip(cNight,(a,b)=>a+b).ToArray();
                var dr=night.Zip(candidate,(a,b)=>Math.Abs(a-b)).Max();var ar=Enumerable.Range(0,12).Max(m=>Math.Max(Math.Abs(h[m]-nextH[m]),Math.Abs(cDay[m]-nextDay[m])));
                trace.Add(new(i,night.ToArray(),candidate,available,h.ToArray(),c.ToArray(),cDay.ToArray(),cNight,nextH,nextC,qh,qc,dr,ar,strict.State,inputs,rows){IndependentBuildingDemand=buildingBranches});
                if(dr<=tolerance&&ar<=tolerance)
                {
                    var blockers=new List<string>{"STATUTORY_COMMON_FAN_SOURCE_OPEN","AHU_HYDRAULIC_DISTRIBUTION_SOURCE_OPEN","EQ21_22_BUILDING_TRANSFER_NOT_ADJUDICATED"};blockers.AddRange(sourceBlockers);
                    if(calendarHypothesis!=CalendarHypothesis.Strict&&strict.State!="CALENDAR_ADMISSIBLE_REQUIRES_COUPLED_PREBALANCE")blockers.Add("STRICT_CALENDAR_NOT_ADMISSIBLE:"+strict.State);
                    if(rows.Any(x=>x.CapacityLimited))blockers.Add("VVS_CAPACITY_LIMITED");
                    if(rows.Any(x=>x.HeatingResidualWithoutPeriod>1e-8||x.CoolingResidualWithoutPeriod>1e-8))blockers.Add("VVS_PERIOD_LOAD_INCOMPATIBLE");
                    IReadOnlyList<H5057VvsReferenceTreatmentReceipt>? treatment=null;
                    try{treatment=inputs.Select((x,m)=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(d,m,x,rows[m],night[m],nh,run.Climate.MonthlyOutdoorTemperatureCelsius[m])).ToArray();}
                    catch(ArgumentException ex){blockers.Add("VVS_TREATMENT_HOLD:"+ex.Message);}
                    catch(InvalidOperationException ex){blockers.Add("VVS_TREATMENT_HOLD:"+ex.Message);}
                    // Re-evaluate the retained CAV branches at the converged B8110 periods, not at a stale initial period.
                    var cavDefs=request.RltDefinitions.Where(x=>x.VentilationId!=d.VentilationId).ToArray();
                    var cavProject=request.Project with{VentilationDefinitions=request.Project.VentilationDefinitions.Where(v=>v.Id!=vent.Id).ToArray()};
                    var cav=calc.CompletePostBalance(cavProject,cavDefs,calc.CalculatePreBalance(cavProject,cavDefs,profiles),run.MonthlyDemand,run.Climate,profiles,schedules);
                    if(cav.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))blockers.Add("CAV_POSTBALANCE_SOURCE_OPEN");
                    return new("CONVERGED_NONPOSTING",true,zoneId,ventId,trace.AsReadOnly(),blockers.AsReadOnly(),treatment,cav.SharedFanCandidates,cav.SharedTreatmentCandidates);
                }
                // No clipped calendar: a later strict conflict is a HOLD, not an accepted fixed point.
                night=night.Zip(candidate,(a,b)=>(a+b)*0.5).ToArray();h=h.Zip(nextH,(a,b)=>(a+b)*0.5).ToArray();cDay=cDay.Zip(nextDay,(a,b)=>(a+b)*0.5).ToArray();
            }
            return Hold("ITERATION_LIMIT_NO_CONVERGED_STATE");
        }
        catch(ArgumentException ex){return Hold("MIXED_VVS_SOURCE_HOLD:"+ex.Message);}
        catch(InvalidOperationException ex){return Hold("MIXED_VVS_SOURCE_HOLD:"+ex.Message);}
    }
}
