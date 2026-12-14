using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Orchestration;

public sealed record H5057VvsCoupledIteration(int Iteration,double MaxAchResidual,
    double AnnualHeatingDemand,double AnnualCoolingDemand, double AnnualFanEnergy,
    int CapacityLimitedMonths);
public sealed record H5057VvsCoupledDiagnosticResult(bool Converged,string Admission,
    string LeSource, IReadOnlyList<H5057VvsCoupledIteration> Iterations,
    IReadOnlyList<H5057VvsMonthInput> FinalInputs, IReadOnlyList<H5057VvsMonthReceipt> FinalMonths,
    IReadOnlyList<double> FinalInputHeatingAch,IReadOnlyList<double> FinalInputCoolingAch,
    IReadOnlyList<H5057VvsConditioningReceipt>? FinalConditioning);

public sealed record H5057SharedVvsBranchReceipt(string ZoneId,string VentilationId,
    IReadOnlyList<H5057VvsMonthInput> Inputs,IReadOnlyList<H5057VvsMonthReceipt> Months,
    IReadOnlyList<double> AppliedHeatingAch,IReadOnlyList<double> AppliedCoolingAch);
public sealed record H5057SharedVvsFanMonth(int Month,double IntegratedVolume,double CubicMoment,
    double SupplyKwh,double ExtractKwh,IReadOnlyList<H5057CommonFanSettlement.Allocation> Allocations);
public sealed record H5057SharedVvsPeriodMonth(string ZoneId,string VentilationId,int Month,
    double CalendarDays,double HeatingDays,double UsageDays,double HeatingUsageDays,double CoolingUsageDays,
    double HeatingDemand,double CoolingDemand,double HeatingResidualWithoutPeriod,double CoolingResidualWithoutPeriod,bool CapacityLimited);
public sealed record H5057SharedVvsTreatmentMonth(string ZoneId,string VentilationId,int Month,
    double OutdoorTemperature,double BranchVolume,double CommonVolume,double CommonSupplyKwh,H5057VvsReferenceTreatmentReceipt Treatment);
public sealed record H5057SharedVvsResult(bool Converged,string Admission,string LeSource,
    IReadOnlyList<H5057VvsCoupledIteration> Iterations,IReadOnlyList<H5057SharedVvsBranchReceipt> Branches,
    IReadOnlyList<H5057SharedVvsFanMonth> CommonFanMonths)
{
    internal IVANCALC.Eaw.Core.Calculation.Demand.MonthlyDemandResult? CoupledDemand {get;init;}
    internal IVANCALC.Eaw.Core.Calculation.Demand.MonthlyDemandResult? EquipmentIndependentCoupledDemand {get;init;}
    internal H5056DhwPreBalanceResult? CoupledDhw {get;init;}
    internal H5056HeatingPeriodResult? CoupledPeriods {get;init;}
    public bool SourceInputsClosed => false;
    public IReadOnlyList<H5057SharedVvsPeriodMonth> PeriodMonths {get;init;}=Array.Empty<H5057SharedVvsPeriodMonth>();
    public IReadOnlyList<H5057SharedVvsTreatmentMonth>? TreatmentMonths {get;init;}
    public string? TreatmentHold {get;init;}
    public bool PeriodLoadsCompatible => PeriodMonths.Count>0&&PeriodMonths.All(p=>p.HeatingResidualWithoutPeriod<=1e-8&&p.CoolingResidualWithoutPeriod<=1e-8);
}

/// <summary>Opt-in, single-zone diagnostic coupling of B8110 stage 11 to H5057 Eq.23/24.
/// Explicit LE and night-calendar inputs; no final energy posting, no statutory admission.
/// The Eq.21/22 period-weighted ACH transfer is a candidate mapping, not an adjudicated B8110 convention.</summary>
public static class H5057VvsCoupledDiagnostic
{
    public static H5057VvsCoupledDiagnosticResult Run(EawCalculationRequest request,
        IReadOnlyList<double> heatingLe, IReadOnlyList<double> coolingLe, string leSource,
        int maxIterations=60, double relaxation=0.5, double toleranceAch=1e-8,
        CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(heatingLe.Count!=12 || coolingLe.Count!=12 || string.IsNullOrWhiteSpace(leSource)||
            heatingLe.Concat(coolingLe).Any(v=>!double.IsFinite(v)||v<0)||maxIterations<1||
            !double.IsFinite(relaxation)||relaxation<=0||relaxation>1||!double.IsFinite(toleranceAch)||toleranceAch<=0)
            throw new ArgumentException("Invalid independent LE or convergence input.");
        if(request.Project.UseZones.Count!=1 || request.RltDefinitions.Count!=1 ||
            request.Project.VentilationDefinitions.Count!=1 || request.MonthlyEnergyNeedOverride is not null ||
            request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0)
            throw new ArgumentException("Single zone, single RLT owner, no externally overridden load/airflow required.");
        var d=request.RltDefinitions.Single(); var zone=request.Project.UseZones.Single(); var vent=request.Project.VentilationDefinitions.Single();
        if(d.SystemKind!=H5057SystemKind.VariableVolumeProcess || d.Conditioning!=H5057ConditioningKind.HeatingHumidificationCooling ||
            vent.Id!=d.VentilationId || vent.ZoneIds.Count!=1 || vent.ZoneIds.Single()!=zone.Id ||
            d.MaximumVolumeFlowCubicMetresPerHour is not >0)
            throw new ArgumentException("Explicit full-conditioning VVS and design flow required.");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var p=zone.ResolveUsageProfile(profiles);
        var volume=B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(request.Project,zone);
        var calendar=H5056H5057PeriodCouplingCalendarValues();
        var night=d.MonthlyNightVentilationDays;
        var nightRuntime=d.DailyNightVentilationHoursOverride??p.DailyNightVentilationHours;
        var nightAch=d.NightVentilationAirChangePerHourOverride??p.NightAirChangePerHour;
        if(vent.NightVentilationAvailable && (night is not { Count:12 } || nightRuntime is null || nightAch is null ||
            !double.IsFinite(nightRuntime.Value)||nightRuntime.Value<0||nightRuntime.Value>24||!double.IsFinite(nightAch.Value)||nightAch.Value<0||
            night.Where((v,m)=>!double.IsFinite(v)||v<0||v>calendar[m]).Any()))
            throw new ArgumentException("Independent valid night calendar required.");
        var daily=d.DailyRltHoursOverride??p.DailyRltHours??p.DailyUsageHours;
        double Sfp(bool extract)=> (extract?d.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond:d.SupplySpecificFanPowerWattsPerCubicMetrePerSecond)??
            H5057EquationKernel.Eq42To43SpecificFanPower((extract?d.ExtractPressureRisePascal:d.SupplyPressureRisePascal)??(extract?800:1200),
            (extract?d.ExtractFanEfficiency:d.SupplyFanEfficiency)??0.7);
        var orchestrator=new At2025EawCalculationOrchestrator();
        var demandStageRequest=request with { StopAfterBuildingDemandStage=11 };
        var pre=new H5057RltCalculator().CalculatePreBalance(request.Project,request.RltDefinitions,profiles);
        var seed=pre.AirChangeTransfers.Single();
        var h=seed.HeatingAirChangeRates.ToArray(); var c=seed.CoolingAirChangeRates.ToArray();
        var trace=new List<H5057VvsCoupledIteration>();
        H5057VvsMonthReceipt[] receipts=Array.Empty<H5057VvsMonthReceipt>();
        H5057VvsMonthInput[] inputs=Array.Empty<H5057VvsMonthInput>();
        for(int iteration=1;iteration<=maxIterations;iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var transfer=new NonResidentialRltAirChangeTransfer(vent.Id,new MonthlyValues<AirChangeRatePerHour>(h),new MonthlyValues<AirChangeRatePerHour>(c),"E5D4B3 diagnostic Eq21/22 candidate; never statutory");
            var result=orchestrator.Calculate(demandStageRequest with {PreBalanceTransfers=demandStageRequest.PreBalanceTransfers with {RltAirChangeTransfers=new[]{transfer}}},cancellationToken);
            if(result.MonthlyDemand is null || result.Climate is null || result.Exception is not null || !result.Completed)
                throw new InvalidOperationException("B8110 diagnostic stage 11 failed: "+string.Join("; ",result.Diagnostics.Select(x=>x.Code)));
            var demand=result.MonthlyDemand.Zones.Single();
            var periods=new H5056HeatingPeriodCalculator().Calculate(request.Project,result.H5056DhwPreBalance,result.MonthlyDemand,result.Climate);
            var schedule=H5056H5057PeriodCoupling.BuildSchedules(request.Project,periods,profiles).Single();
            if(schedule.HeatingDays is null || !schedule.SourceInputsClosed) throw new InvalidOperationException("No source-closed typed dHeiz schedule.");
            inputs=Enumerable.Range(0,12).Select(m=>new H5057VvsMonthInput(calendar[m],p.MonthlyUsageDays[m],
                H5057EquationKernel.Eq3UsageDaysHeating(p.MonthlyUsageDays[m],schedule.HeatingDays[m],calendar[m]),
                H5057EquationKernel.Eq4UsageDaysCooling(p.MonthlyUsageDays[m],schedule.HeatingDays[m],calendar[m]),
                daily,p.DailyUsageHours,volume,demand.HeatingDemand[m],demand.CoolingDemand[m],heatingLe[m],coolingLe[m],
                p.HeatingSetpointCelsius,p.CoolingSetpointCelsius??throw new InvalidOperationException("Cooling setpoint required."),
                d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,p.HygienicAirChangePerHour,d.MaximumVolumeFlowCubicMetresPerHour.Value,
                vent.NightVentilationAvailable?night![m]*nightRuntime!.Value:0,vent.NightVentilationAvailable?nightAch!.Value*volume:0,
                Sfp(false),Sfp(true),d.ConstantPressureFractionSupply??0.4,d.ConstantPressureFractionExtract??0.4)).ToArray();
            receipts=inputs.Select(H5057VvsMonthlyDiagnostic.Evaluate).ToArray();
            // Diagnostic mapping only. Night volume is distinct and must not be double-counted in fan or coil energy.
            var nh=receipts.Select(x=>x.HeatingMonthlyAch).ToArray();
            var nc=receipts.Select((x,m)=>x.CoolingMonthlyAch+x.NightVolume/(24*calendar[m]*volume)).ToArray();
            var residual=Enumerable.Range(0,12).Max(m=>Math.Max(Math.Abs(h[m]-nh[m]),Math.Abs(c[m]-nc[m])));
            trace.Add(new(iteration,residual,demand.AnnualHeatingDemandKilowattHours,demand.AnnualCoolingDemandKilowattHours,
                receipts.Sum(x=>x.SupplyEnergy+x.ExtractEnergy),receipts.Count(x=>x.CapacityLimited)));
            if(residual<=toleranceAch || iteration==maxIterations)
                return new(residual<=toleranceAch,"DIAGNOSTIC_ONLY_STATUTORY_HOLD",leSource,trace,inputs,receipts,h,c,
                    d.MonthlyProcessCharacteristics is { Count:12 } rows?inputs.Select((input,m)=>H5057VvsMonthlyDiagnostic.EvaluateConditioning(input,receipts[m],rows[m],d.HumidityRequirement,d.HumidifierKind==H5057HumidifierKind.Steam)).ToArray():null);
            h=h.Select((v,m)=>v+relaxation*(nh[m]-v)).ToArray(); c=c.Select((v,m)=>v+relaxation*(nc[m]-v)).ToArray();
        }
        throw new InvalidOperationException("Unreachable diagnostic iteration boundary.");
    }
    /// <summary>One coupled B8110 stage-11 solve for all branches of a single shared VVS.
    /// Independent reference LE is generated by the existing AirRenewal characteristic operator.
    /// Explicit nonposting scope: no site conversion, night ventilation, external load override,
    /// or statutory acceptance of the period-weighted ACH or common fan allocation.</summary>
    public static H5057SharedVvsResult RunSharedReference(EawCalculationRequest request,
        int maxIterations=80,double relaxation=0.5,double toleranceAch=1e-8,
        CancellationToken cancellationToken=default)
        => RunSharedCore(request,maxIterations,relaxation,toleranceAch,null,cancellationToken);

    // Only the source-derived recovery owner may call this entry point. Keep the existing
    // equipment-independent H5056 Eq59/61 and Eq74 inlet boundary, and feed the separate
    // equipment heat state to Eq23/24. No statutory result or external gain override.
    internal static H5057SharedVvsResult RunSharedWithRecovery(EawCalculationRequest request,
        IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>> recovery,CancellationToken cancellationToken)
        => RunSharedCore(request,80,0.5,1e-8,recovery,cancellationToken);

    private static H5057SharedVvsResult RunSharedCore(EawCalculationRequest request,
        int maxIterations,double relaxation,double toleranceAch,
        IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>>? recovery,CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        void Require(bool valid,string reason) { if(!valid)throw new ArgumentException("HF3 HF1 shared VVS HOLD: "+reason); }
        Require(maxIterations>=1&&double.IsFinite(relaxation)&&relaxation>0&&relaxation<=1&&double.IsFinite(toleranceAch)&&toleranceAch>0,"invalid convergence controls");
        Require(request.ClimateBasis==ClimateBasis.Reference&&request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null&&request.PreBalanceTransfers.RltAirChangeTransfers.Count==0,"reference climate and independent demand required");
        Require(request.InstalledPhysicalSelection is null&&request.InstalledCatalogInputs is null&&request.InstalledAirServiceSelection is null&&request.InstalledChpSelection is null&&request.InstalledT59ApSelection is null&&request.SharedMonthlyPlan is null&&request.IndependentMonthlyPlantGroups is null&&request.ActualReferenceMethod is null&&request.ReferenceComparisonMethod is null,"competing plant or comparison authority");
        var defs=request.RltDefinitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).ToArray();
        Require(defs.Length>=2&&defs.Length==request.Project.UseZones.Count&&defs.Length==request.Project.VentilationDefinitions.Count&&defs.Select(d=>d.VentilationId).Distinct().Count()==defs.Length,"exact one-branch-per-zone roster required");
        var owner=defs[0].SharedFanOwner;
        Require(owner is not null&&!string.IsNullOrWhiteSpace(owner.OwnerKey)&&double.IsFinite(owner.DesignFlow)&&owner.DesignFlow>0&&owner.CommonCavHours is null&&owner.CommonCavCalendar is null,"one shared VVS owner required");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var vents=defs.Select(d=>request.Project.VentilationDefinitions.Single(v=>v.Id==d.VentilationId)).ToArray();
        Require(vents.All(v=>v.ZoneIds.Count==1&&!v.NightVentilationAvailable&&v.Mode==VentilationMode.Mechanical&&v.MechanicalVentilatedVolumeFraction==1),"fully mechanical single-zone branches without night ventilation required");
        var zones=vents.Select(v=>request.Project.UseZones.Single(z=>z.Id==v.ZoneIds.Single())).ToArray();
        Require(zones.Select(z=>z.Id).Distinct().Count()==defs.Length&&owner!.ZoneIds.Count==defs.Length&&owner.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(zones.Select(z=>z.Id.Value)),"owner roster mismatch");
        Require(defs.Select((d,i)=>d.SharedFanOwner is {} o&&o.OwnerKey==owner!.OwnerKey&&o.DesignFlow==owner.DesignFlow&&o.ZoneIds.Count==owner.ZoneIds.Count&&o.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(owner.ZoneIds)&&o.CommonCavHours is null&&o.CommonCavCalendar is null&&d.SystemKind==H5057SystemKind.VariableVolumeProcess&&d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling&&d.MaximumVolumeFlowCubicMetresPerHour is double q&&double.IsFinite(q)&&q>0&&vents[i].MechanicalAirFlowCubicMetresPerHour is double vq&&Math.Abs(q-vq)<1e-8&&!d.SourceInputsClosed&&!d.UseDeclaredNightBuildingTransfer&&!d.IsCoupledNightCalendar&&!d.IsComparativeNightCalendar).All(x=>x)&&Math.Abs(defs.Sum(d=>d.MaximumVolumeFlowCubicMetresPerHour!.Value)-owner!.DesignFlow)<1e-8,"inconsistent VVS branch topology/capacity");
        static bool Fraction(double f)=>double.IsFinite(f)&&f>=0&&f<=1;
        Require(defs.Select((d,i)=>d.HeatRecoveryKind!=H5057HeatRecoveryKind.HeatAndMoisture&&d.HeatRecoveryFraction is double phi&&Fraction(phi)&&vents[i].HeatRecoveryTemperatureEfficiency is double ventPhi&&Math.Abs(phi-ventPhi)<1e-8&&Fraction(d.GroundHeatExchangerHeatingEfficiency)&&Fraction(d.GroundHeatExchangerCoolingEfficiency)&&!d.UseCatalogSiteClimateConversion&&!d.UseLoadResolvedKvsCharacteristics).All(x=>x)&&defs.All(d=>d.HeatRecoveryKind==defs[0].HeatRecoveryKind&&d.HeatRecoveryFraction==defs[0].HeatRecoveryFraction&&d.GroundHeatExchangerHeatingEfficiency==defs[0].GroundHeatExchangerHeatingEfficiency&&d.GroundHeatExchangerCoolingEfficiency==defs[0].GroundHeatExchangerCoolingEfficiency)&&vents.All(v=>v.SummerBypassAvailable==vents[0].SummerBypassAvailable),"common independent reference LE recovery source unresolved or conflicting");
        var ps=zones.Select(z=>z.ResolveUsageProfile(profiles)).ToArray();
        var volumes=zones.Select(z=>B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(request.Project,z)).ToArray();
        var days=H5056H5057PeriodCouplingCalendarValues();
        double Sfp(H5057RltDefinition d,bool extract)=>(extract?d.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond:d.SupplySpecificFanPowerWattsPerCubicMetrePerSecond)??
            H5057EquationKernel.Eq42To43SpecificFanPower((extract?d.ExtractPressureRisePascal:d.SupplyPressureRisePascal)??(extract?H5057NormativeDefaults.DefaultVvsExtractPressurePascal:H5057NormativeDefaults.DefaultVvsSupplyPressurePascal),(extract?d.ExtractFanEfficiency:d.SupplyFanEfficiency)??H5057NormativeDefaults.DefaultFanTotalEfficiency);
        double F(H5057RltDefinition d,bool extract)=>(extract?d.ConstantPressureFractionExtract:d.ConstantPressureFractionSupply)??H5057NormativeDefaults.DefaultVvsConstantPressureFraction;
        Require(defs.All(d=>Sfp(d,false)==Sfp(defs[0],false)&&Sfp(d,true)==Sfp(defs[0],true)&&F(d,false)==F(defs[0],false)&&F(d,true)==F(defs[0],true)),"conflicting common fan characteristics");
        var calc=new H5057RltCalculator();var orchestrator=new At2025EawCalculationOrchestrator();
        var demandStageRequest=request with{StopAfterBuildingDemandStage=11};
        var seed=calc.CalculatePreBalance(request.Project,defs,profiles);
        var h=vents.Select(v=>seed.AirChangeTransfers.Single(t=>t.VentilationId==v.Id).HeatingAirChangeRates.ToArray()).ToArray();
        var c=vents.Select(v=>seed.AirChangeTransfers.Single(t=>t.VentilationId==v.Id).CoolingAirChangeRates.ToArray()).ToArray();
        // Independent LE route: the existing reference characteristic operator depends on profile, volume,
        // recovery and climate, not on the VVS residual demand. No fan or plant result is posted from LE.
        var leDefs=defs.Select(d=>d with{SystemKind=H5057SystemKind.AirRenewal,Conditioning=H5057ConditioningKind.None,SharedFanOwner=null,Humidifier=null,AirHeating=null,FrostProtection=null,SourceInputsClosed=false}).ToArray();
        var leRequest=demandStageRequest with{RltDefinitions=leDefs};
        cancellationToken.ThrowIfCancellationRequested();
        var leBase=orchestrator.CalculateMonthlyBasis(leRequest,cancellationToken);
        if(!leBase.Completed||leBase.MonthlyDemand is null||leBase.Climate is null||leBase.Climate.Basis!=ClimateBasis.Reference)throw new InvalidOperationException("Independent LE B8110 source failed: "+string.Join(";",leBase.Diagnostics.Select(x=>x.Code)));
        var lePeriods=new H5056HeatingPeriodCalculator().Calculate(request.Project,leBase.H5056DhwPreBalance,leBase.MonthlyDemand,leBase.Climate);
        var leSchedules=H5056H5057PeriodCoupling.BuildSchedules(request.Project,lePeriods,profiles);
        var le=calc.CompletePostBalance(request.Project,leDefs,calc.CalculatePreBalance(request.Project,leDefs,profiles),leBase.MonthlyDemand,leBase.Climate,profiles,leSchedules);
        var lh=zones.Select(z=>le.Zones.Single(x=>x.ZoneId==z.Id).UsefulHeatingAirRenewal.ToArray()).ToArray();
        var lc=zones.Select(z=>le.Zones.Single(x=>x.ZoneId==z.Id).UsefulCoolingAirRenewal.ToArray()).ToArray();
        Require(le.Zones.Count==zones.Length&&le.OperatingPeriods.Count==zones.Length&&le.OperatingPeriods.All(x=>x.SourceInputsClosed)&&lh.Concat(lc).All(v=>v.Length==12&&v.All(x=>double.IsFinite(x)&&x>=0)),"independent LE characteristic or period unresolved");
        var trace=new List<H5057VvsCoupledIteration>();
        for(int iteration=1;iteration<=maxIterations;iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var transfers=vents.Select((v,i)=>new NonResidentialRltAirChangeTransfer(v.Id,new MonthlyValues<AirChangeRatePerHour>(h[i]),new MonthlyValues<AirChangeRatePerHour>(c[i]),"HF3 HF1 nonposting Eq21/22 candidate")).ToArray();
            var result=orchestrator.CalculateMonthlyBasis(demandStageRequest with{PreBalanceTransfers=demandStageRequest.PreBalanceTransfers with{RltAirChangeTransfers=transfers}},cancellationToken);
            if(!result.Completed||result.MonthlyDemand is null||result.Climate is null)throw new InvalidOperationException("Shared VVS B8110 stage 11 failed: "+string.Join(";",result.Diagnostics.Select(x=>x.Code)));
            var periods=new H5056HeatingPeriodCalculator().Calculate(request.Project,result.H5056DhwPreBalance,result.MonthlyDemand,result.Climate);
            var schedules=H5056H5057PeriodCoupling.BuildSchedules(request.Project,periods,profiles);
            // Eq74 already handles these losses. Do not feed the augmented gains to its
            // base-gain term or to the equipment-independent H5050 heated-month decision.
            var effectiveDemand=recovery is null?result.MonthlyDemand:H505xSharedRecoveryFeedback.ReevaluateDemand(request,result,recovery);
            var inputs=new H5057VvsMonthInput[defs.Length][];var receipts=new H5057VvsMonthReceipt[defs.Length][];
            for(int i=0;i<defs.Length;i++)
            {
                var d=defs[i];var p=ps[i];var demand=effectiveDemand.Zones.Single(z=>z.ZoneId==zones[i].Id);var schedule=schedules.Single(z=>z.ZoneId==zones[i].Id);
                if(!schedule.SourceInputsClosed||schedule.HeatingDays is null)throw new InvalidOperationException("Shared VVS missing typed heating period");
                inputs[i]=Enumerable.Range(0,12).Select(m=>new H5057VvsMonthInput(days[m],p.MonthlyUsageDays[m],H5057EquationKernel.Eq3UsageDaysHeating(p.MonthlyUsageDays[m],schedule.HeatingDays[m],days[m]),H5057EquationKernel.Eq4UsageDaysCooling(p.MonthlyUsageDays[m],schedule.HeatingDays[m],days[m]),d.DailyRltHoursOverride??p.DailyRltHours??p.DailyUsageHours,p.DailyUsageHours,volumes[i],demand.HeatingDemand[m],demand.CoolingDemand[m],lh[i][m],lc[i][m],p.HeatingSetpointCelsius,p.CoolingSetpointCelsius??throw new InvalidOperationException("Cooling setpoint required"),d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,p.HygienicAirChangePerHour,d.MaximumVolumeFlowCubicMetresPerHour!.Value,0,0,Sfp(d,false),Sfp(d,true),F(d,false),F(d,true))).ToArray();
                receipts[i]=inputs[i].Select(H5057VvsMonthlyDiagnostic.Evaluate).ToArray();
            }
            var fan=Enumerable.Range(0,12).Select(m=>{
                var volume=receipts.Sum(r=>r[m].IntegratedVolume);var moment=H5057EquationKernel.VvsCubicFlowMoment(volume,volume/(24*days[m]),owner!.DesignFlow);
                var supply=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,owner.DesignFlow,Sfp(defs[0],false),F(defs[0],false),1);
                var extract=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,owner.DesignFlow,Sfp(defs[0],true),F(defs[0],true),1);
                var a=defs.Select((d,i)=>{var x=inputs[i][m];var share=volume>0?(supply+extract)*receipts[i][m].IntegratedVolume/volume:0;var f=x.UsageDays>0?x.HeatingUsageDays/x.UsageDays:0;return new H5057CommonFanSettlement.Allocation(d.VentilationId.Value,share*f,share*(1-f));}).ToArray();
                return new H5057SharedVvsFanMonth(m,volume,moment,supply,extract,a);
            }).ToArray();
            var residual=Enumerable.Range(0,defs.Length).Max(i=>Enumerable.Range(0,12).Max(m=>Math.Max(Math.Abs(h[i][m]-receipts[i][m].HeatingMonthlyAch),Math.Abs(c[i][m]-receipts[i][m].CoolingMonthlyAch))));
            trace.Add(new(iteration,residual,effectiveDemand.Zones.Sum(z=>z.AnnualHeatingDemandKilowattHours),effectiveDemand.Zones.Sum(z=>z.AnnualCoolingDemandKilowattHours),fan.Sum(x=>x.SupplyKwh+x.ExtractKwh),receipts.Sum(r=>r.Count(x=>x.CapacityLimited))));
            if(residual<=toleranceAch||iteration==maxIterations)
            {
                var periodMonths=defs.SelectMany((d,i)=>Enumerable.Range(0,12).Select(m=>{
                    var x=inputs[i][m];var q=receipts[i][m];var schedule=schedules.Single(z=>z.ZoneId==zones[i].Id);
                    return new H5057SharedVvsPeriodMonth(zones[i].Id.Value,d.VentilationId.Value,m,x.CalendarDays,schedule.HeatingDays![m],x.UsageDays,x.HeatingUsageDays,x.CoolingUsageDays,x.HeatingDemand,x.CoolingDemand,q.HeatingResidualWithoutPeriod,q.CoolingResidualWithoutPeriod,q.CapacityLimited);
                })).ToArray();
                IReadOnlyList<H5057SharedVvsTreatmentMonth>? treatment=null;string? treatmentHold=null;
                if(residual<=toleranceAch)
                {
                    try
                    {
                        var first=defs[0];
                        if(!defs.All(d=>d.Humidifier==first.Humidifier&&d.AirHeating==first.AirHeating&&d.HumidityRequirement==first.HumidityRequirement&&d.HeatingSupplyTemperatureLimitCelsius==first.HeatingSupplyTemperatureLimitCelsius&&d.CoolingSupplyTemperatureLimitCelsius==first.CoolingSupplyTemperatureLimitCelsius))
                            throw new ArgumentException("HF3 HF2: conflicting common treatment characteristics.");
                        treatment=defs.SelectMany((d,i)=>Enumerable.Range(0,12).Select(m=>{
                            var q=receipts[i][m];var f=fan[m];var share=f.IntegratedVolume>0?f.SupplyKwh*q.IntegratedVolume/f.IntegratedVolume:0;
                            var outdoor=result.Climate.MonthlyOutdoorTemperatureCelsius[m];
                            var t=H5057VvsMonthlyDiagnostic.EvaluateSharedReferenceTreatment(d,m,inputs[i][m],q,share,outdoor);
                            return new H5057SharedVvsTreatmentMonth(zones[i].Id.Value,d.VentilationId.Value,m,outdoor,q.IntegratedVolume,f.IntegratedVolume,f.SupplyKwh,t);
                        })).ToArray();
                        if(fan.Any(f=>Math.Abs(f.SupplyKwh-treatment.Where(t=>t.Month==f.Month).Sum(t=>t.Treatment.SupplyHeatingKwh+t.Treatment.SupplyCoolingKwh))>1e-8))
                            throw new InvalidOperationException("HF3 HF2: common supply fan heat is not conserved.");
                    }
                    catch(ArgumentException ex){treatment=null;treatmentHold=ex.Message;}
                    catch(InvalidOperationException ex){treatment=null;treatmentHold=ex.Message;}
                }
                else treatmentHold="VVS fixed point not converged.";
                return new(residual<=toleranceAch,"DIAGNOSTIC_ONLY_STATUTORY_HOLD","Existing H5057 reference AirRenewal characteristics (independent LE; not statutory admission)",trace.ToArray(),defs.Select((d,i)=>new H5057SharedVvsBranchReceipt(zones[i].Id.Value,d.VentilationId.Value,inputs[i],receipts[i],h[i],c[i])).ToArray(),fan)
                    {PeriodMonths=periodMonths,TreatmentMonths=treatment,TreatmentHold=treatmentHold,CoupledDemand=effectiveDemand,EquipmentIndependentCoupledDemand=recovery is null?null:result.MonthlyDemand,CoupledDhw=result.H5056DhwPreBalance,CoupledPeriods=periods};
            }
            for(int i=0;i<defs.Length;i++)for(int m=0;m<12;m++){h[i][m]+=relaxation*(receipts[i][m].HeatingMonthlyAch-h[i][m]);c[i][m]+=relaxation*(receipts[i][m].CoolingMonthlyAch-c[i][m]);}
        }
        throw new InvalidOperationException("Unreachable shared diagnostic iteration boundary");
    }

    private static IReadOnlyList<double> H5056H5057PeriodCouplingCalendarValues()=>
        H5056HeatingPeriodCalculatorCalendar.CalendarDaysAsDouble;
}
