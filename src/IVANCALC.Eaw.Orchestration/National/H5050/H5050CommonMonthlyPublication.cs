using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>One final H5050 engineering-result owner for the native common
/// monthly transaction. An independently executed, carrier-reconciled result
/// may be reported without claiming that every normative authority is closed.
/// This is not a statutory or Part-2 admission and does not change any source flag.</summary>
internal static class H5050CommonMonthlyPublication
{
    internal const string ProfileId="AT2025-H5050-CommonMonthlyEngineering-v1";
    private static void Need(bool condition,string detail)
    { if(!condition)throw new InvalidOperationException("COMMON-MONTHLY-PUBLICATION-HOLD: "+detail); }
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-7+1e-10*Math.Abs(b);

    /// <summary>H5050 §7.4.2 / §7.5.2: classify fan electricity using
    /// the independently calculated reference-ventilation heating period.
    /// Never change purchased energy, actual boiler/compressor dispatch,
    /// physical device ownership or source-closure status.</summary>
    internal static IReadOnlyList<H5050ScenarioResult> ActualForPublication(
        IReadOnlyList<H5050ScenarioResult> physical,H5050SharedAllowableDesign.CommonMixedBenchmark mixed)
    {
        var rk=mixed.ReferenceFan??throw new InvalidOperationException("Missing RK reference fan allocation.");
        var sk=mixed.SiteFan??throw new InvalidOperationException("Missing SK reference fan allocation.");
        var fans=new[]{rk,sk};
        Need(physical.Count==2&&physical.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{
            H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})&&
            rk.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate&&
            sk.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate,
            "exact Actual and reference fan scenario roster");
        var result=physical.Select(e=>{
            var fan=fans.Single(f=>f.ActualWithReferenceFanClassification.Scenario==e.Scenario);
            var revised=fan.ActualWithReferenceFanClassification;
            Need(!fan.StatutoryAdmission&&fan.RecoveryAndCalendarVerified&&fan.ReferenceRecovery is {IsCalculated:true}&&!e.IsComplete&&!revised.IsComplete&&
                ReferenceEquals(e.Ledger,revised.Ledger)&&
                Close(e.GrossFloorAreaSquareMetres,revised.GrossFloorAreaSquareMetres)&&
                fan.Period.ExecutableHeatingPeriodClosed&&fan.Zones.Count>0,
                "reference fan classification must consume the exact physical carrier ledger: "+e.Scenario);
            for(int m=0;m<12;m++)
            {
                var physicalFans=e.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[m]);
                Need(Close(fan.HeatingFan[m]+fan.CoolingFan[m],physicalFans)&&
                    Close(fan.HeatingFan[m],fan.Zones.Sum(z=>z.HeatingFan[m]))&&
                    Close(fan.CoolingFan[m],fan.Zones.Sum(z=>z.CoolingFan[m]))&&
                    Close(revised.HeatingEnergyDemand[m]+revised.CoolingEnergyDemand[m],e.HeatingEnergyDemand[m]+e.CoolingEnergyDemand[m])&&
                    Close(revised.LightingEnergyDemand[m],e.LightingEnergyDemand[m])&&
                    Close(revised.HouseholdOrOperationalElectricity[m],e.HouseholdOrOperationalElectricity[m])&&
                    Close(revised.FinalEnergyDemand[m],e.FinalEnergyDemand[m])&&
                    Close(revised.PrimaryEnergyDemand[m],e.PrimaryEnergyDemand[m])&&
                    Close(revised.PrimaryEnergyNonRenewable[m],e.PrimaryEnergyNonRenewable[m])&&
                    Close(revised.PrimaryEnergyRenewable[m],e.PrimaryEnergyRenewable[m])&&
                    Close(revised.CarbonDioxideEquivalentKilograms[m],e.CarbonDioxideEquivalentKilograms[m]),
                    "reference fan allocation changed physical purchase or other service: "+e.Scenario+"/"+(m+1));
            }
            return revised;
        }).ToArray();
        return Array.AsReadOnly(result);
    }

    /// <summary>Gather the scoped authorities for the complete transaction,
    /// not just the first failing assertion. Input closure, executable
    /// monthly timebase, Part-2 qualification and engineering capacity
    /// are different concepts. No inference from mere finite energy totals.</summary>
    internal static IReadOnlyList<H5050SixStateProductionReceipt.ClosureFinding> AssessClosure(
        EawOrchestrationResult selected,IReadOnlyList<EawOrchestrationResult> actualRuns)
    {
        var list=new List<H5050SixStateProductionReceipt.ClosureFinding>();
        void Add(H5050ScenarioKind? state,string code,string authority,string detail,bool blocks=true)
            =>list.Add(new(state,code,authority,detail,blocks));
        void CoolingCoverage(H5050ScenarioKind kind,IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingCalculator.CommonRltSourceReceipt cooling)
        {
            var coverage=cooling.Coverage;
            var outside=coverage.ZeroPeriodUnallocatedKilowattHours;
            var active=coverage.Months.Sum(x=>x.InPeriodShortfall);
            Need(Close(outside+active,coverage.UnallocatedKilowattHours),"cooling period coverage partition "+kind);
            if(outside>1e-8)Add(kind,"COOLING_OUTSIDE_NORMATIVE_PERIOD","H5058 Eq2–10",
                FormattableString.Invariant($"Corrected useful demand {outside:R} kWh/a outside independently verified Eq4–8 cooling period. Eq9 excludes it from generator duty; retained in coverage receipt, not a comfort claim."),false);
            if(active>1e-8)Add(kind,"COOLING_IN_PERIOD_SHORTFALL","H5058 Eq2–10",
                FormattableString.Invariant($"Unserved corrected demand {active:R} kWh/a within the calculated cooling period; complete cooling coverage is not established."));
        }
        foreach(var run in actualRuns)
        {
            var kind=run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate;
            var periods=run.H5056HeatingPeriods;var heat=run.H5056HeatingDhw;var cooling=run.CommonMonthlyCoolingGeneration;
            if(periods?.ExecutableHeatingPeriodClosed!=true)
                Add(kind,"MONTHLY_PERIOD_INPUTS","H5056 Eq59–63","Required calculated monthly days and fraction are incomplete.");
            else if(!periods.SourceInputsClosed)
                Add(kind,"EXTENDED_PERIOD_SURFACE","H5056 period result","Monthly days and fraction are executable; the broader daily-temperature/heating-boundary source surface is not fully closed. Qualify only applicable inputs, not unrelated coverage.",false);
            if(heat is null||!heat.CompleteHeatingEnergyDemandCalculated||heat.Zones.Any(z=>!z.Readiness.SourceInputsClosed))
                Add(kind,"ACTUAL_HEATING_INPUTS","H5056 native R2","Physical heating/DHW ledger or exact typed source inputs incomplete.");
            else if(!heat.NormativelyClosed)
                Add(kind,"ACTUAL_HEATING_CHAIN","H5056 native R2","Native typed inputs are verified, but equation-chain recertification remains open: "+string.Join(", ",heat.Zones.SelectMany(z=>z.Readiness.OpenFindings).Distinct(StringComparer.Ordinal)));
            if(run.H5057Rlt?.SourceSurfaceClosed!=true||run.AhuMonthlyHandoff?.SourceClosed!=true)
                Add(kind,"ACTUAL_AIR_INPUTS","H5057 native synchronized AHU","Actual air owner or treatment receipt incomplete.");
            if(cooling?.SourceInputsClosed!=true)
                Add(kind,"ACTUAL_COOLING_INPUTS","H5058 common RLT","Actual common chiller/pump source receipt incomplete.");
            else CoolingCoverage(kind,cooling);
            if(run.CommonMonthlyActualEnergy is null)Add(kind,"ACTUAL_LEDGER","H5050","Actual carrier ledger missing.");
        }
        var mixed=selected.CommonMonthlyMixedReferenceBenchmark;
        if(mixed is null)Add(null,"REFERENCE_EXECUTION","H5050/OIB reference design","Independent mixed reference design missing.");
        else
        {
            foreach(var failure in mixed.ExecutionFailures)Add(null,"DEPENDENCY_EXECUTION",failure.Boundary,failure.Reason);
            if(mixed.ReferenceThermal is not {Count:4})Add(null,"REFERENCE_ENVELOPE","H5050 Eq10","Canonical four reference-demand baselines missing.");
            void Reference(H5050ScenarioKind kind,H5050SharedReferenceSettlement.HeatPumpBenchmark? hp,
                H5050SharedReferenceSettlement.MixedAllowableSettlement? air,H5050SharedReferenceSettlement.Result? gas)
            {
                if(gas is null)Add(kind,"CONVENTIONAL_REFERENCE","OIB §8.2.3","Independent conventional RH reference missing.");
                if(hp is null)Add(kind,"HP_REFERENCE","OIB §8.3","Independent combined A/W benchmark missing.");
                else
                {
                    if(!Close(hp.Energy.ExecutedRatingKw,hp.Energy.DesignRatingKw))
                        Add(kind,"HP_RATING_AUTHORITY","H5056 Eq103 and joint intervals",
                            FormattableString.Invariant($"Eq103 {hp.Energy.DesignRatingKw:R} kW; minimum {hp.Energy.MinimumJointRatingKw:R} kW; executed {hp.Energy.ExecutedRatingKw:R} kW. Capacity extension is engineering evidence, not normative rating authority."));
                    Add(kind,"HP_AUXILIARY_AND_STORAGE","H5056/OIB §8.3",hp.Energy.Source);
                    var residual=hp.Zones.SelectMany(z=>z.HeatingBalance??Array.Empty<H5050SharedReferenceSettlement.ReferenceHeatingMonth>()).Sum(m=>m.HeatingCalendarExcludedHeat);
                    if(residual>1e-8)Add(kind,"HEATING_CALENDAR_RESIDUAL","H5056 Eq59–63 and Eq74",
                        FormattableString.Invariant($"Unrestricted Eq74 heat outside the generator heating calendar: {residual:R} kWh/a. Kept separately, not silently dispatched."));
                }
                if(air is null)Add(kind,"REFERENCE_AIR","H5057/H5058","Independent reference air comparison missing.");
                else
                {
                    var count=air.Ventilation.Zones.Sum(z=>z.CoolingCharacteristicReceipts.Count(x=>x is {SourceSupported:false}));
                    if(!air.Ventilation.IsCalculated||air.Ventilation.Zones.Count==0||
                        air.Ventilation.Zones.Any(z=>!z.SynchronizedTreatmentEquationsVerified)||
                        air.Ventilation.OperatingPeriods.Count!=air.Ventilation.Zones.Count||
                        air.Ventilation.OperatingPeriods.Any(x=>!x.SourceInputsClosed))
                        Add(kind,"REFERENCE_AIR_CHARACTERISTIC","H5057 Eq82–84",
                            FormattableString.Invariant($"Reference air equation evidence incomplete; {count} unsupported active characteristic evaluations retained. The nonnegative candidate is not normative authority."));
                    else Add(kind,"REFERENCE_AIR_EQUATIONS","H5057 synchronized CAV",
                        "Fresh reference-envelope period and owner treatment equations verified independently; normative equipment selection remains separate.",false);
                    if(!air.Cooling.SourceInputsClosed)
                        Add(kind,"REFERENCE_COOLING_INPUTS","OIB RL6 section 8 / H5058","Inherited physical equipment recalculated with independent reference loads; air-characteristic input authority remains open.");
                    else Add(kind,"REFERENCE_COOLING_EQUIPMENT","OIB RL6 section 8 / H5058","Unspecified reference cooling equipment inherits the planned characteristics; the same native common Eq1–64 operator recalculates compressor, pump, rejection and fans from the reference state.",false);
                    CoolingCoverage(kind,air.Cooling);
                    if(air.Energy.ReferenceRequirementBoundary is {NormativeLimitAvailable:false})
                        Add(kind,"REFERENCE_REQUIREMENT_BOUNDARY","H5050 reference equipment contract",air.Energy.ReferenceRequirementBoundary.Status);
                }
            }
            Reference(H5050ScenarioKind.AllowableReferenceClimate,mixed.ReferenceHeatPump,mixed.ReferenceAllowable,mixed.ConventionalHeating.ReferenceEnergy);
            Reference(H5050ScenarioKind.AllowableSiteClimate,mixed.SiteHeatPump,mixed.SiteAllowable,mixed.ConventionalHeating.SiteEnergy);
            var real=mixed.IndependentReference;
            Reference(H5050ScenarioKind.ReferenceVentilationReferenceClimate,real?.ReferenceHp,real?.Reference,real?.Conventional.ReferenceEnergy);
            Reference(H5050ScenarioKind.ReferenceVentilationSiteClimate,real?.SiteHp,real?.Site,real?.Conventional.SiteEnergy);
            void Fan(H5050ScenarioKind kind,H5050SharedReferenceSettlement.ReferenceFanSettlement? fan)
            {
                if(fan is null)Add(kind,"REFERENCE_FAN_CALENDAR","H5050 Eq58–67","Reference heating-period fan allocation missing.");
                else if(!fan.RecoveryAndCalendarVerified||fan.ReferenceRecovery is not {IsCalculated:true})
                    Add(kind,"REFERENCE_FAN_SOURCE","H5050 Eq58–67","Independent reference TW recovery and CAV timebase evidence incomplete.");
                else Add(kind,"REFERENCE_FAN_COMPONENT","H5050 Eq58–67","Scoped reference TW recovery, actual fixed-power CAV calendar and HEB/KEB conservation verified independently of compressor sizing; whole H5050 admission remains separate.",false);
            }
            Fan(H5050ScenarioKind.RealReferenceClimate,mixed.ReferenceFan);Fan(H5050ScenarioKind.RealSiteClimate,mixed.SiteFan);
            if(mixed.AnnualReferenceRequirement is null)Add(H5050ScenarioKind.AllowableReferenceClimate,"ANNUAL_EQ84","H5050 Eq82/84","Independent annual requirement missing.");
            else Add(H5050ScenarioKind.AllowableReferenceClimate,"ANNUAL_REQUIREMENT_AUTHORITY","H5050/OIB","Annual Eq84 calculated separately from the monthly comparator; normative requirement boundary is not admitted.");
        }
        // Historical Part-2 qualification is neither implied by synthetic
        // M01 nor an excuse to block unrelated scope by global flags.
        if(!H5050NormativeCoverage.IsNumericallyAccepted)
            Add(null,"PART2_SCOPE","H5050-2","Global Part-2 acceptance is separate from this synthetic common monthly source-closure task.",false);
        if(selected.H5050FinalEnergy is null)Add(null,"FINAL_LEDGER","H5050","Exact six-state publication not committed.");
        else foreach(var e in selected.H5050FinalEnergy.Scenarios.Where(e=>!e.IsComplete))
            if(!list.Any(f=>f.BlocksSourceClosure&&(f.Scenario is null||f.Scenario==e.Scenario)))
                Add(e.Scenario,"SOURCE_ADMISSION","H5050",e.CompletenessNote);
        return Array.AsReadOnly(list.ToArray());
    }

    internal static H5050Result Build(EawOrchestrationResult run)
    {
        Need(run.Exception is null&&run.H5050FinalEnergy is null&&run.Request.CommonMonthlyHeatingSource is not null,
            "exclusive native common monthly owner required");
        var mixed=run.CommonMonthlyMixedReferenceBenchmark??throw new InvalidOperationException("Missing independently evaluated reference equipment.");
        var independent=mixed.IndependentReference??throw new InvalidOperationException("Missing independently evaluated real-envelope Ref: "+mixed.IndependentReferenceHold);
        var zulR=mixed.ReferenceAllowable??throw new InvalidOperationException("Missing independently evaluated Zul RK: "+mixed.AllowableAirHold);
        var zulS=mixed.SiteAllowable??throw new InvalidOperationException("Missing independently evaluated Zul SK: "+mixed.AllowableAirHold);
        var actual=run.CommonMonthlyActualPair??throw new InvalidOperationException("Missing independently evaluated Actual RK/SK.");
        Need(actual.Count==2&&actual.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})&&
            mixed.ReferenceFan is not null&&mixed.SiteFan is not null&&mixed.AnnualReferenceRequirement is not null&&
            independent.Conventional.FullReferenceEnergyAvailable&&independent.Conventional.UsesRealReferenceTransmission&&
            mixed.ConventionalHeating.FullReferenceEnergyAvailable&&!mixed.ConventionalHeating.UsesRealReferenceTransmission&&
            run.CommonMonthlyReferenceThermal is {Count:4},
            "exact independent actual, real-envelope reference and allowable reference calculations required");
        var area=run.Request.Project.Building.ConditionedGrossFloorAreaSquareMetres;
        var states=ActualForPublication(actual,mixed).Concat(new[]{independent.Reference.Energy,independent.Site.Energy,zulR.Energy,zulS.Energy}).ToArray();
        Need(states.Length==6&&states.Select(e=>e.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>())&&
            states.All(e=>!e.IsComplete&&Close(e.GrossFloorAreaSquareMetres,area)),
            "exact six independent state keys, same BGF, no premature normative admission");
        foreach(var e in states)
        {
            Need(e.Ledger.Flows.Count>0&&e.Ledger.Flows.All(f=>!f.IsExport&&f.EnergyKilowattHours.ToArray().All(v=>double.IsFinite(v)&&v>=0)),
                "invalid or competing import/export ledger: "+e.Scenario);
            for(int m=0;m<12;m++)
            {
                var rows=e.Ledger.Flows;
                Need(Close(e.FinalEnergyDemand[m],rows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m]))&&
                    Close(e.FinalEnergyDemand[m],e.HeatingEnergyDemand[m]+e.CoolingEnergyDemand[m]+e.LightingEnergyDemand[m]+e.HouseholdOrOperationalElectricity[m])&&
                    Close(e.PrimaryEnergyDemand[m],rows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal))&&
                    Close(e.CarbonDioxideEquivalentKilograms[m],rows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour/1000)),
                    "monthly H5050 service/carrier/conversion mismatch: "+e.Scenario+"/"+(m+1));
            }
        }
        // Keep the exact independently evaluated reference fan classification
        // of Actual (same physical ledger), Ref and Zul result owners. No
        // installed Ref fallback or six-state source-closed promotion.
        return new H5050Result(run.Request.Project.RegulatoryContext.BuildingCategory,area,
            run.Geometry?.CharacteristicLengthMetres??throw new InvalidOperationException("Missing geometry"),
            Array.AsReadOnly(states),Array.Empty<H5050RequirementResult>(),Array.Empty<Diagnostic>(),false,false)
            {ExecutionProfileId=ProfileId};
    }
}
