using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF11F explicitly selected, non-certifying AP comparison. No AP output or case id is an input.
/// The thermal hypothesis and diagnostic equipment results cannot enter the ordinary H5050 ledger.</summary>
public static class H5057H5058ApEquivalentBoundary
{
    public sealed record Receipt(string State, double? EffectiveRecovery, IReadOnlyList<double>? NightDays,
        H5057RltResult? Rlt, H5058CoolingResult? Cooling, IReadOnlyList<string> OpenAssumptions) { public IReadOnlyList<H5057ApEquivalentVvs.Month>? VvsMonths {get;init;} public IReadOnlyList<double>? CoolingSiteTransfer {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MonthlyValues<EnergyKWh>? CertificateCoolingPotential {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5058CoolingDefinition>? ResolvedAutoCooling {get;init;} }

    // Benchmark annual energy does not determine installed lighting power. Preserve the
    // explicit physical rating solely for the Annex A sizing input, without modifying
    // the H5059 energy result, or deriving a rating from annual energy.
    internal static H5059LightingResult? LightingForCapacity(EawCalculationRequest request,H5059LightingResult? lighting)
    {
        if(lighting is null || !lighting.IsCalculated || !request.CoolingDefinitions.Any(d=>d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.AnnexAAuto))return lighting;
        return lighting with {Zones=lighting.Zones.Select(z=>{
            var d=request.LightingDefinitions.Where(x=>x.H5059.ZoneId==z.ZoneId).Select(x=>x.H5059).ToArray();
            if(d.Length!=1 || d[0].Method!=H5059LightingMethod.Benchmark || d[0].SpecificConnectedLightingPowerWattsPerSquareMetre is not double p || !double.IsFinite(p) || p<=0 ||
                z.Segments.Count!=1 || z.Segments[0].Method!=d[0].Method || z.Segments[0].AreaFraction!=d[0].AreaFraction || z.Segments[0].SourceId!=d[0].SourceId)return z;
            return z with {Segments=new[]{z.Segments[0] with {SpecificConnectedLightingPowerWattsPerSquareMetre=p}}};
        }).ToArray()};
    }
    // Physical input transformation only. The equipment operator cannot execute a building solver.
    internal sealed record ThermalInputs(EawCalculationRequest Original, EawCalculationRequest Thermal,
        double? EffectiveRecovery, IReadOnlyList<string> Assumptions);
    internal static ThermalInputs PrepareThermalInputs(EawCalculationRequest request)
    {
        if(request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
            request.Project.UseZones.Count!=1 || request.Project.VentilationDefinitions.Count!=1 ||
            request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null ||
            request.SharedMonthlyPlan is not null || request.MonthlyEnergyNeedOverride is not null ||
            request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled || request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0 ||
            request.StopAfterBuildingDemandStage!=12 || request.CatalogActualServicesOnly ||
            request.ActivateNativeEn48InNationalCalculate)
            throw new InvalidOperationException("REF11F: AP comparison requires independent single-zone nonresidential physical state without competing authorities.");
        H505xPhysicalInputBinding.ValidateServiceBindings(request.Project,request.HeatingDhwDefinitions,request.RltDefinitions,request.CoolingDefinitions);
        var z=request.Project.UseZones.Single(); var v=request.Project.VentilationDefinitions.Single();
        if(v.ZoneIds.Count!=1 || v.ZoneIds[0]!=z.Id ||
            (v.Mode!=VentilationMode.Natural && (v.Mode!=VentilationMode.Mechanical || v.MechanicalVentilatedVolumeFraction!=1 ||
            request.RltDefinitions.Count!=1 || request.RltDefinitions[0].VentilationId!=v.Id || !request.RltDefinitions[0].SourceInputsClosed ||
            request.RltDefinitions[0].MonthlyNightVentilationDays is not null)))
            throw new InvalidOperationException("REF11F: unsupported ventilation topology or competing calendar.");
        if(v.Mode==VentilationMode.Natural && request.RltDefinitions.Count!=0)
            throw new InvalidOperationException("REF11F: natural ventilation has no mechanical RLT.");

        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var p=z.ResolveUsageProfile(profiles);
        var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
        var assumptions=new List<string>();
        if(request.ApNaturalReferenceVentilation) assumptions.Add(v.Mode==VentilationMode.Natural?"REF12H9: independent H5050 Eq.9 reference thermal ventilation; installed natural-ventilation cooling and heating plant retained; comparative only.":"REF12H10: independent Eq.9 thermal ventilation; installed process airflow and recovery separately retained; comparative only.");
        double? phi=null;
        var thermal=request with {EnableApEquivalentRltCoolingComparison=false,StopAfterBuildingDemandStage=11};
        if(v.Mode!=VentilationMode.Natural)
        {
            var historical=H5057HistoricalValidationRecovery.Thermal(v,p,days);
            phi=historical.EffectiveRecovery;
            thermal=thermal with {Project=request.Project with {VentilationDefinitions=new[]{v with {HeatRecoveryTemperatureEfficiency=phi,HeatRecoveryDuctCorrectionFactor=1}}},
                RltDefinitions=request.RltDefinitions.Select(x=>x with {SourceInputsClosed=false}).ToArray(),
                PreBalanceTransfers=request.PreBalanceTransfers with {RltAirChangeTransfers=new[]{historical.Transfer}}};
            assumptions.Add("Hygienic usage ACH; night ACH uses monthly usage days; eta_t+0.16 eta_x; duct factor unity: H5057/B8110 source conflict remains.");
        }
        return new ThermalInputs(request,thermal,phi,assumptions.AsReadOnly());
    }

    internal static bool HasThermalResult(EawOrchestrationResult run) =>
        run.Exception is null && run.MonthlyDemand is not null && run.Climate is not null &&
        !run.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error);

    // Declare the alternate demand input, never execute a counterfactual here.
    internal static EawCalculationRequest? PrepareCoolingPotential(ThermalInputs inputs,EawOrchestrationResult run)
    {
        var request=inputs.Original;
        var z=request.Project.UseZones.Single(); var v=request.Project.VentilationDefinitions.Single();
        if(!HasThermalResult(run) || v.Mode==VentilationMode.Natural || run.H5057Rlt is null)return null;
        var definition=request.RltDefinitions.Single();
        var certificateScope=request.HeatingDhwDefinitions.Count==1 && H5056ActualReferenceMethod.IsCoupledNwgSecondary(request.HeatingDhwDefinitions.Single());
        if(!(v.NightVentilationAvailable || certificateScope) || z.IsCooled || request.CoolingDefinitions.Count!=0 ||
            definition.SystemKind is not (H5057SystemKind.AirRenewal or H5057SystemKind.ConstantVolumeProcess))return null;
        var thermal=inputs.Thermal;
        return thermal with {Project=thermal.Project with {UseZones=new[]{thermal.Project.UseZones.Single() with {IsCooled=true}}}};
    }

    internal static EawOrchestrationResult Complete(ThermalInputs inputs,EawOrchestrationResult r,
        H5056HeatingPeriodResult? periods,EawOrchestrationResult? potential,Exception? preparationError,CancellationToken token)
    {
        if(!ReferenceEquals(r.Request,inputs.Thermal))throw new InvalidOperationException("REF16A HF3: air-service thermal state ownership mismatch.");
        r.PreparedComparativeAirSourceInput=inputs.Original;
        var request=inputs.Original;
        var z=request.Project.UseZones.Single(); var v=request.Project.VentilationDefinitions.Single();
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var p=z.ResolveUsageProfile(profiles);
        var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
        var assumptions=inputs.Assumptions.ToList(); var phi=inputs.EffectiveRecovery;
        if(r.Exception is not null || r.MonthlyDemand is null || r.Climate is null || r.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
        {r.ApEquivalentRltCoolingComparison=new("THERMAL_HOLD",phi,null,null,null,assumptions);return r;}
        var physical=r.EffectiveProject with {VentilationDefinitions=request.Project.VentilationDefinitions};
        H5057RltResult? rlt=null; H5058CoolingResult? cooling=null; double[]? night=null; IReadOnlyList<H5057ApEquivalentVvs.Month>? vvsMonths=null; double[]? coolingSiteTransfer=null; MonthlyValues<EnergyKWh>? certificateCoolingPotential=null; IReadOnlyList<H5058CoolingDefinition>? resolvedAutoCooling=null;
        try
        {
            if(preparationError is not null)throw new InvalidOperationException(preparationError.Message,preparationError);
            if(periods is null)throw new InvalidOperationException("REF16A HF3: canonical prepared heating period missing.");
            r.PreparedComparativeAirHeatingPeriods=periods;
            var schedules=H5056H5057PeriodCoupling.BuildSchedules(physical,periods,profiles);
            if(v.Mode!=VentilationMode.Natural && r.H5057Rlt is not null)
            {
                var processVolume=request.ApNaturalReferenceVentilation?B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(physical,physical.UseZones.Single()):r.Ventilation!.Zones.Single().EffectiveAirVolumeCubicMetres;
                var definition=request.RltDefinitions.Single();
                // REF11C already separates the night-cooling potential from the installed
                // cooling service. Reuse that boundary on this state's own REF11F thermal
                // model; never add a chiller or publish the counterfactual as useful demand.
                IReadOnlyList<double>? nightCoolingPotential=null;
                var certificateScope=request.HeatingDhwDefinitions.Count==1 &&
                    H5056ActualReferenceMethod.IsCoupledNwgSecondary(request.HeatingDhwDefinitions.Single());
                if((v.NightVentilationAvailable || certificateScope) && !z.IsCooled && request.CoolingDefinitions.Count==0 &&
                    definition.SystemKind is H5057SystemKind.AirRenewal or H5057SystemKind.ConstantVolumeProcess)
                {
                    token.ThrowIfCancellationRequested();
                    if(potential is null || potential.Exception is not null || potential.MonthlyDemand is null || potential.Climate?.Basis!=r.Climate.Basis ||
                        potential.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
                    {
                        if(v.NightVentilationAvailable)
                            throw new InvalidOperationException("REF12H21 independent passive night-cooling potential unavailable.");
                        assumptions.Add("REF12H22 building cooling potential unavailable; certificate thermal comparison held, installed services unchanged.");
                    }
                    else
                    {
                        if(certificateScope)certificateCoolingPotential=potential.MonthlyDemand.CoolingDemand;
                        if(v.NightVentilationAvailable)
                        {
                            nightCoolingPotential=potential.MonthlyDemand.CoolingDemand.ToArray();
                            assumptions.Add("REF12H21/REF11C private cooled counterfactual supplies only night-fan calendar potential; actual cooling demand and equipment unchanged; comparative only.");
                        }
                    }
                }
                (rlt,night,vvsMonths)=CalculateRltEquipment(physical,definition,r.MonthlyDemand,r.Climate,profiles,schedules,processVolume,phi!.Value,assumptions,nightCoolingPotential:nightCoolingPotential);
            }
            token.ThrowIfCancellationRequested();
            if(request.CoolingDefinitions.Count>0 && r.H5056DhwPreBalance is not null)
            {
                var capacity=new H5058AnnexACapacityResolver().Resolve(physical,request.CoolingDefinitions,r.Transmission!,r.Ventilation!,r.ThermalStorage!,LightingForCapacity(request,r.H5059Lighting),profiles);
                if(!capacity.IsResolved)throw new InvalidOperationException("Cooling capacity source open: "+string.Join("; ",capacity.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error).Select(d=>d.Code+": "+d.Message)));
                var defs=capacity.ResolvedDefinitions;
                var dx=defs.Count==1 && defs[0].StaticCoolingSystem==H5058StaticCoolingSystemKind.DirectExpansion && defs[0].CoolingTopology==H5058CoolingTopology.StaticOrDecentralOnly;
                assumptions.Add("H5058 comparison: positive-demand calendar, B8110 reference floor area for pumps, and 6 K activated-slab spread; printed authority unresolved.");
                if(dx)assumptions.Add("DX omitted losses conflict with printed table 4; comparison only.");
                var siteRlt=rlt;
                if(rlt is not null)
                {
                    var rz=rlt.Zones.Single();
                    coolingSiteTransfer=Enumerable.Range(0,12).Select(m=>{
                        var q=rz.UsefulCoolingConditioning[m];
                        return q==0?0:H5057FinalReconciliationDiagnostic.Site(m,p.HeatingSetpointCelsius,r.Climate.MonthlyOutdoorTemperatureCelsius[m],days[m],0,q).Cooling
                            ??throw new InvalidOperationException("REF11G unsupported site cooling degree-hours.");
                    }).ToArray();
                    siteRlt=rlt with {Zones=new[]{rz with {UsefulCoolingConditioning=new MonthlyValues<EnergyKWh>(coolingSiteTransfer)}}};
                    assumptions.Add("REF11G signed Eq.102/103 applied once at H5058 site transfer, both climate bases; characteristic retained independently.");
                }
                cooling=new H5058CoolingCalculator().CalculateDiagnostic(physical,defs,r.MonthlyDemand,siteRlt,r.H5056DhwPreBalance,
                    new(H5058DiagnosticCoolingPeriod.PositiveDemandCalendar,dx,true,true));
                if(request.CoolingDefinitions.Any(d=>d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.AnnexAAuto))resolvedAutoCooling=defs;
            }
            r.ApEquivalentRltCoolingComparison=new Receipt("COMPARATIVE_ONLY",phi,night,rlt,cooling,assumptions){VvsMonths=vvsMonths,CoolingSiteTransfer=coolingSiteTransfer,CertificateCoolingPotential=certificateCoolingPotential,ResolvedAutoCooling=resolvedAutoCooling};
        }
        catch(ArgumentException e){assumptions.Add(e.Message);r.ApEquivalentRltCoolingComparison=new("EQUIPMENT_HOLD",phi,night,rlt,cooling,assumptions);}
        catch(InvalidOperationException e){assumptions.Add(e.Message);r.ApEquivalentRltCoolingComparison=new("EQUIPMENT_HOLD",phi,night,rlt,cooling,assumptions);}
        r.SetModuleStatus(EawNormativeModule.B8110BuildingDemand,EawModuleExecutionState.Partial,"REF11F AP-equivalent thermal comparison, not a normative demand result.");
        if(rlt is not null)r.SetModuleStatus(EawNormativeModule.H5057Rlt,EawModuleExecutionState.Partial,"REF11F comparison receipt; no statutory posting.");
        if(cooling is not null)r.SetModuleStatus(EawNormativeModule.H5058Cooling,EawModuleExecutionState.Partial,"REF11F comparison receipt; no statutory posting.");
        r.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"REF11F AP comparison, no statutory posting.");
        r.Diagnostics.Add(new Diagnostic("REF11F_AP_COMPARISON_ONLY",DiagnosticSeverity.Warning,"Explicit AP-equivalent comparison. Not an energy certificate or statutory result."));
        return r;
    }

    // Shared existing AP-comparative equipment operator. The caller supplies its own
    // thermal demand and heating calendar; never copies another state's fan energy.
    internal static (H5057RltResult Rlt,double[]? Night,IReadOnlyList<H5057ApEquivalentVvs.Month>? VvsMonths) CalculateRltEquipment(
        EawProject physical,H5057RltDefinition d,MonthlyDemandResult demand,ClimateResult climate,IUsageProfileService profiles,
        IReadOnlyList<H5057OperatingPeriodSchedule> schedules,double processVolume,double phi,List<string> assumptions,bool noDemandNightCalendar=false,IReadOnlyList<double>? nightCoolingPotential=null)
    {
        // REF12H21: the REF11F/G load-resolved KVS operator was previously activated only
        // by fixture flags. Select that same existing catalog operator for an authored
        // constant-volume process in this non-certifying boundary, not the native route.
        // Explicit monthly characteristic rows retain their own authority.
        if(d.SystemKind==H5057SystemKind.ConstantVolumeProcess && d.MonthlyProcessCharacteristics is null)
            d=d with {UseCatalogSiteClimateConversion=true,UseLoadResolvedKvsCharacteristics=true};
        var v=physical.VentilationDefinitions.Single();
        var p=physical.UseZones.Single().ResolveUsageProfile(profiles);
        var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
        H5057RltResult rlt; double[]? night=null; IReadOnlyList<H5057ApEquivalentVvs.Month>? vvsMonths=null;
        if(v.NightVentilationAvailable && schedules.Single() is {SourceInputsClosed:true,HeatingDays:not null} schedule)
        {
            var available=days.Zip(schedule.HeatingDays,(a,b)=>a-b).ToArray();
            night=H5057NightCalendarBoundary.Compare(nightCoolingPotential??demand.Zones.Single().CoolingDemand.ToArray(),available,days).BoundedProseDays?.ToArray();
            if(noDemandNightCalendar && night is null && !physical.UseZones.Single().IsCooled && demand.CoolingDemand.ToArray().All(q=>q==0))
            {
                night=new double[12];
                H5057NightCalendarBoundary.ValidateDeclared(night,available,days);
                assumptions.Add("REF12H12 no positive cooling demand and no cooling service: zero night operation in comparison, not a normative Eq.5 calendar.");
            }
            if(night is not null)d=d with {MonthlyNightVentilationDays=night};
            assumptions.Add("Bounded prose Eq.(5) fan calendar; thermal usage-day ACH and fan calendar are deliberately distinct AP hypotheses.");
        }
        // Building hygienic ACH is not process airflow. Preserve the independent physical
        // H5057 process transfer for Eq.(104), instead of treating hygienic usage ACH as supply volume.
        var calculator=new H5057RltCalculator();
        var equipmentPre=calculator.CalculatePreBalance(physical,new[]{d},profiles);
        assumptions.Add("Separate H5057 equipment prebalance uses typed process airflow, not the AP-equivalent hygienic building ACH.");
        if(d.SystemKind==H5057SystemKind.ConstantVolumeProcess && d.UseLoadResolvedKvsCharacteristics)
            assumptions.Add("KVS comparison retains unscaled characteristics and evaluates fixed cooling supply limit with opposite gradient; published Eq.82–84/99–103 unresolved.");
        if(d.SystemKind==H5057SystemKind.VariableVolumeProcess)
        {
            var vv=H5057ApEquivalentVvs.Calculate(equipmentPre,d,p,schedules.Single(),processVolume,phi,climate.MonthlyOutdoorTemperatureCelsius.ToArray(),demand.Zones.Single().HeatingDemand,demand.Zones.Single().CoolingDemand,night);
            rlt=vv.Result;vvsMonths=vv.Months;
            assumptions.AddRange(rlt.Diagnostics.Where(x=>x.Code=="REF16C_HF1_VVS_CAPACITY_LIMIT").Select(x=>"REF16C_HF1_VVS_CAPACITY_LIMIT: "+x.Message));
            assumptions.Add("VVS mean-flow fan denominator, separate coil limits; effective equal-recovery catalog, unscaled characteristics and opposite cooling gradient; Eq.104 open.");
        }
        else rlt=calculator.CompletePostBalance(physical,new[]{d},equipmentPre,demand,climate,profiles,schedules,apEquivalentKvsComparison:true);
        // Eq. (104) AP comparison: monthly mean process volume, not operating flow.
        // Keep the characteristic receipt separate from downstream site transfer.
        var rz=rlt.Zones.Single();
        if(d.SystemKind!=H5057SystemKind.AirRenewal)
        {
            var volume=processVolume;
            var daily=d.DailyRltHoursOverride??p.DailyRltHours??p.DailyUsageHours;
            var usage=p.MonthlyUsageDays.ToArray();
            var corr=Enumerable.Range(0,12).Select(m=>{
                if(rz.HeatingOperatingVolumeFlowCubicMetresPerHour[m]<=0) return 0d;
                var fan=rz.MonthlyFanReceipts[m];
                return H5057HistoricalValidationRecovery.MonthlyMeanCorrection(fan.IntegratedVolume,fan.NightVolume,volume,p.HygienicAirChangePerHour,p.DailyUsageHours,usage[m],days[m],daily,p.HeatingSetpointCelsius,climate.MonthlyOutdoorTemperatureCelsius[m],phi);
            }).ToArray();
            rz=rz with {AirHeatingDemandCorrection=new MonthlyValues<EnergyKWh>(corr),DailyRltRuntimeHours=Enumerable.Repeat(daily,12).ToArray(),MonthlyUsageDays=usage,EffectiveAirVolumeCubicMetres=volume};
            rlt=rlt with {Zones=new[]{rz}};
            assumptions.Add("REF11G Eq.104 AP monthly mean process less hygienic and night flow, effective recovery; comparison only.");
        }
        rlt=rlt with {SourceSurfaceClosed=false,H5057_2NumericallyAccepted=false,ExecutionProfileId="REF11F-AP-COMPARISON-NONPOSTING",Zones=rlt.Zones.Select(x=>x with {SourceInputsClosed=false}).ToArray()};
        return (rlt,night,vvsMonths);
    }
}
