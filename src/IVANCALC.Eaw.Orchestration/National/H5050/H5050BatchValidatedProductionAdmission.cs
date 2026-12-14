using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Scoped engineering admission of the previously qualified numerical operator.
/// REF12D's stronger AP physical-reference receipt is not weakened. No oracle, case ID,
/// file, expected value or fit is used by this runtime gate.</summary>
internal static class H5050BatchValidatedProductionAdmission
{
    internal static void AdmitProductionActual(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056InstalledCatalogMigration.Execution execution)
    {
        Admit(source,request,execution);
        AdmitActualPair(source,request,execution);
        AdmitApEquivalentLocal(source,request,execution);
        AdmitCapacityHeldActual(source,request,execution);
    }
    // Existing operator families with archived full six-state execution and H5050-2
    // Actual RK/SK plus allowable RK agreement. These are physics adapters, not case IDs.
    private static readonly HashSet<H5056HeatingDhwPreset> Families = new()
    {
        H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
        H5056HeatingDhwPreset.EfhGasCombination70_55,
        H5056HeatingDhwPreset.EfhDistrictHeating70_55,
        H5056HeatingDhwPreset.MfhPelletCondensing70_55,
        H5056HeatingDhwPreset.MfhDistrictHeating,
        H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,
        H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,
        H5056HeatingDhwPreset.MfhGasCombinationPost1994,
        H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,
        H5056HeatingDhwPreset.MfhGasHeatPump,
        H5056HeatingDhwPreset.NwgDistrictHeating60_35,
        H5056HeatingDhwPreset.EfhSolarThermalWoodChip,
    };
    // Explicit, existing source findings. They remain open, including those which
    // prohibit generic strict H5056 execution. No new or unknown finding is waived.
    private static readonly HashSet<string> KnownHolds = new(StringComparer.Ordinal)
    {
        "AUD-H5056-001","AUD-H5056-003","AUD-H5056-004","AUD-H5056-006","AUD-H5056-008","AUD-H5056-010",
        "AUD-H5056-012","AUD-H5056-013","AUD-H5056-014","AUD-H5056-016","AUD-H5056-017",
        "AUD-H5056-B11-GAS","AUD-H5056-B11-AUX","AUD-H5056-B11B-RUNTIME","AUD-H5056-B11B-CLIMATE",
        "AUD-H5056-022","AUD-H5056-023","AT25-REQ-13","NAQ-H5056-015",
        "H5056_RUNTIME_SOURCE_OPEN","H5056_VALIDATION_ONLY_CONTEXT",
        "OIB_REFERENCE_PIPE_INSTALLATION_YEAR_AUTHORITY_OPEN","H5056_HEATING_FRACTION_RECONCILIATION_OPEN"
    };
    internal static bool IsCandidate(H5056InstalledPhysicalSelection source,H5056HeatingDhwDefinition installed)
    {
        var s=source.ClimateAndAssessment;
        return !s.LegacyHebOnly && !s.IncludeComparativeEnergy && !s.IncludeAllClimateStates && !s.IncludeReferenceVentilation &&
            !s.IncludeActualOnlyServices && s.DeclaredReferenceHeatPumpRating is null && s.DeclaredElectricalStorage is null &&
            s.ElectricityMonthlyFactors is null && Families.Contains(installed.Preset) &&
            source.Equipment.Normalize()==H5056PhysicalOperatorResolution.DescribeLegacyOperator(installed.Preset).Normalize();
    }
    internal static void Admit(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056InstalledCatalogMigration.Execution execution)
    {
        var run=execution.ActualRun;
        if(request.HeatingDhwDefinitions.Count!=1 || !IsCandidate(source,request.HeatingDhwDefinitions.Single()) ||
            request.Policies.InternalGainTimeBasis!=MonthlyTimeBasisPolicy.CalendarMonthHours ||
            run.Exception is not null || run.H5050FinalEnergy is not {} result || !result.IsCalculated ||
            result.SourceSurfaceClosed || result.H5050_2NumericallyAccepted || result.Scenarios.Count!=6 ||
            result.Scenarios.Select(x=>x.Scenario).Distinct().Count()!=6 || result.Scenarios.Any(x=>x.IsComplete) ||
            result.Requirements.Any(x=>x.NormativeLimitAvailable||x.IsCompliant) || execution.AllowableSiteCapacityHold is not null ||
            execution.OtherClimate is not {} other || execution.SiteReferenceReceipt is not {} sk) return;
        var rkRun=run.Request.ClimateBasis==ClimateBasis.Reference?execution:other;
        if(rkRun.ReferenceRun?.ReferenceComparison is not {} rk || rk.StatutoryAdmission || sk.StatutoryAdmission ||
            rk.Definition!=sk.Definition || rk.CombinedPowerKw!=sk.CombinedPowerKw || rk.AllowableLt!=sk.AllowableLt ||
            ReferenceEquals(rk.Heating,sk.Heating) || ReferenceEquals(rk.Demand,sk.Demand) ||
            rk.Scenario.Scenario!=H5050ScenarioKind.AllowableReferenceClimate || sk.Scenario.Scenario!=H5050ScenarioKind.AllowableSiteClimate) return;
        var holds=new HashSet<string>(StringComparer.Ordinal);
        var genericSourceBlocked=false;
        bool Observe(H5056HeatingDhwResult? heating)
        {
            if(heating is not {Zones.Count:1})return false;
            var readiness=heating.Zones.Single().Readiness;
            holds.UnionWith(readiness.OpenFindings);
            genericSourceBlocked|=!readiness.ExecutionAllowed;
            return true;
        }
        foreach(var entry in execution.EnumerateStates())
        {
            if(entry.Result.ComparativeH5050 is null)return;
            if(entry.Run is {} branch && (branch.Exception is not null || !Observe(branch.H5056HeatingDhw)))return;
        }
        if(!Observe(rk.Heating)||!Observe(sk.Heating))return;
        var topologyAuditOpen=false;
        foreach(var state in result.Scenarios)
        {
            if(state.Ledger.Flows.Any(f=>f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)) ||
                new[]{state.HeatingEnergyDemand,state.CoolingEnergyDemand,state.LightingEnergyDemand,state.FinalEnergyDemand,state.PrimaryEnergyDemand,state.PrimaryEnergyNonRenewable,state.PrimaryEnergyRenewable,state.CarbonDioxideEquivalentKilograms}.Any(v=>v.ToArray().Any(x=>!double.IsFinite(x)||x<0)))return;
            if(state.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))continue;
            var plant=state.ReferenceRequirementBoundary?.IndependentPlant;
            var reference=state.Scenario==H5050ScenarioKind.AllowableReferenceClimate?rk:sk;
            var rows=state.Ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary).ToArray();
            if(plant?.ConditionalHeatingLedger is null || plant.NormativeAdmission || rows.Length==0 ||
                !rows.SequenceEqual(plant.ConditionalHeatingLedger.Flows) || !state.HeatingEnergyDemand.ToArray().SequenceEqual(reference.ComparisonHeatingEnergyDemand) ||
                Enumerable.Range(0,12).Any(m=>Math.Abs(rows.Sum(f=>f.EnergyKilowattHours[m])-state.HeatingEnergyDemand[m])>1e-6))return;
            if(plant.ExecutedTopology is {} topology)
            {
                if(!topology.DefinedTopologyMatches||!topology.InheritedCirculationMatches)return;
                holds.UnionWith(topology.OpenFindings);
            }
            else topologyAuditOpen=true;
        }
        if(!holds.IsSubsetOf(KnownHolds))return;
        // These are explicit limitations of this numerical engineering receipt,
        // not waivers or claims of source-exact reference hardware.
        holds.Add("AT25-X-001-IG_CALENDAR_GAIN_CONVENTION");
        if(topologyAuditOpen)holds.Add("OIB_REFERENCE_EXECUTED_TOPOLOGY_AUDIT_OPEN");
        if(genericSourceBlocked)holds.Add("H5056_GENERIC_SOURCE_EXECUTION_BLOCKED");
        holds.Add("H5050_STRICT_SOURCE_CLOSURE_OPEN");
        run.AttachFinalEnergyAdmission(result with {BatchValidatedProduction=new H5050ValidatedProductionReceipt(
            "Exact declared base physical operator; six-state numerical engineering execution: "+request.HeatingDhwDefinitions.Single().Preset,
            "REF11W / REF12E six-state regression; H5050-2 Actual RK/SK and EEB Zul RK table agreement; not project-specific AP validation",
            Array.AsReadOnly(result.Scenarios.Select(s=>s.Scenario).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()))});
        run.Diagnostics.Add(new Diagnostic("REF12E_BATCH_VALIDATED_PRODUCTION",DiagnosticSeverity.Information,
            "Previously validated numerical operator executed in its supported physical scope. Reference topology audit and strict source holds remain; no statutory certificate or compliance admission."));
    }
    // Existing independently qualified local room heating / independent electric DHW
    // operators. A two-state engineering receipt must never be treated as a six-state
    // admission. Do not select by fixture identifiers or numerical targets.
    internal static bool IsActualPairCandidate(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056HeatingDhwDefinition d)
    {
        var s=source.ClimateAndAssessment;
        if(s.LegacyHebOnly||s.IncludeComparativeEnergy||s.IncludeAllClimateStates||s.IncludeReferenceVentilation||s.IncludeActualOnlyServices||
            s.DeclaredReferenceHeatPumpRating is not null||s.DeclaredElectricalStorage is not null||s.ElectricityMonthlyFactors is not null||
            // SK climate classes belong only to the independently evaluated mixed Zul HP, not the installed room heater.
            s.ReferenceTemperatureClasses is null||s.LocalHeatPumpEquipment is not null||
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.MultiFamilyHouse||
            request.Project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural)||request.RltDefinitions.Count!=0||
            source.Overrides is not null||source.HeatingDistribution is not null||source.HeatingStorage is not null||source.PvPartition is not null)return false;
        if(d.Preset is not (H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler)||
            source.Equipment.Normalize()!=H5056PhysicalOperatorResolution.DescribeLegacyOperator(d.Preset).Normalize()||
            d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric,LossInput.DistributionAndRiserApplicable:false,LossInput.HasCirculation:false} topology||
            source.Equipment.Dhw is not {} baseDhw)return false;
        H5056DhwLossInput NormalizeDhw(H5056DhwLossInput row)=>row with {Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false};
        return NormalizeDhw(topology.LossInput)==NormalizeDhw(baseDhw with {DistributionAndRiserApplicable=false});
    }
    internal static void AdmitActualPair(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056InstalledCatalogMigration.Execution execution)
    {
        if(request.HeatingDhwDefinitions.Count!=1||request.Policies.InternalGainTimeBasis!=MonthlyTimeBasisPolicy.CalendarMonthHours)return;
        var d=request.HeatingDhwDefinitions.Single();
        if(!IsActualPairCandidate(source,request,d))return;
        var run=execution.ActualRun;
        if(run.Exception is not null||execution.OtherActualOnly is not {} other||execution.OtherActualHold is not null||execution.OtherClimate is not null||
            ReferenceEquals(run,other.ActualRun)||run.H5050FinalEnergy is not {} result||!result.IsCalculated||result.SourceSurfaceClosed||result.H5050_2NumericallyAccepted||
            result.ValidatedProduction is not null||result.BatchValidatedProduction is not null||result.Scenarios.Count is not (2 or 4)||
            result.Requirements.Any(x=>x.NormativeLimitAvailable||x.IsCompliant)||
            !result.Scenarios.Where(x=>x.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).Select(x=>x.Scenario).ToHashSet().SetEquals(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})||
            result.Scenarios.Any(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))return;
        var holds=new HashSet<string>(StringComparer.Ordinal);
        var entries=execution.EnumerateStates().Where(x=>x.Result.ComparativeH5050 is not null && x.Kind is (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)).ToArray();
        if(entries.Length!=2)return;
        foreach(var entry in entries)
        {
            if(entry.Run is not {} branch||branch.Exception is not null||branch.H5056HeatingDhw is not {Zones.Count:1} heating)return;
            var readiness=heating.Zones.Single().Readiness;
            holds.UnionWith(readiness.OpenFindings);
            var state=entry.Result.ComparativeH5050!;
            if(state.IsComplete||state.Ledger.Flows.Count==0||state.Ledger.Flows.Any(f=>f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))||
                new[]{state.HeatingEnergyDemand,state.FinalEnergyDemand,state.PrimaryEnergyDemand,state.PrimaryEnergyNonRenewable,state.PrimaryEnergyRenewable,state.CarbonDioxideEquivalentKilograms}.Any(v=>v.ToArray().Any(x=>!double.IsFinite(x)||x<0)))return;
        }
        if(!holds.IsSubsetOf(KnownHolds))return;
        holds.Add("AT25-X-001-IG_CALENDAR_GAIN_CONVENTION");
        holds.Add("H5050_REF_ZUL_ENERGY_STATES_OPEN");
        holds.Add("H5050_STRICT_SOURCE_CLOSURE_OPEN");
        if(entries.Any(x=>!x.Run!.H5056HeatingDhw!.Zones.Single().Readiness.ExecutionAllowed))holds.Add("H5056_GENERIC_SOURCE_EXECUTION_BLOCKED");
        run.AttachFinalEnergyAdmission(result with {ActualPairValidatedProduction=new H5050ValidatedProductionReceipt(
            "Existing local room-heating / independent electric DHW physical operator: "+d.Preset,
            "REF12H7 independent Actual RK/SK regression; engineering scope only; no Ref/Zul admission",
            Array.AsReadOnly(entries.Select(x=>x.Kind).OrderBy(x=>x).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()))});
        run.Diagnostics.Add(new Diagnostic("REF12H7_ACTUAL_PAIR_VALIDATED_PRODUCTION",DiagnosticSeverity.Information,
            "Previously validated Actual RK/SK operator executed. Ref/Zul, strict source and statutory admission remain open."));
    }
    // H37: independently AP-confirmed local solid-fuel / direct electric DHW.
    internal static bool IsApEquivalentLocalCandidate(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056HeatingDhwDefinition d)
    {
        var c=source.ClimateAndAssessment;
        return d.Preset==H5056HeatingDhwPreset.EfhWorstCase &&
            source.Equipment.Normalize()==H5056PhysicalOperatorResolution.DescribeLegacyOperator(d.Preset).Normalize() &&
            request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse &&
            request.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural) && request.RltDefinitions.Count==0 &&
            !c.LegacyHebOnly && !c.IncludeComparativeEnergy && !c.IncludeAllClimateStates && !c.IncludeActualOnlyServices && !c.IncludeReferenceVentilation &&
            c.LocalHeatPumpEquipment is null && c.DeclaredReferenceHeatPumpRating is null && c.DeclaredElectricalStorage is null && c.ElectricityMonthlyFactors is null &&
            source.Overrides is null && source.DwellingUnitContext is null && source.DhwTopology is null && source.HeatingDistribution is null && source.HeatingStorage is null && source.PvPartition is null;
    }
    internal static void AdmitApEquivalentLocal(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056InstalledCatalogMigration.Execution execution)
    {
        if(request.HeatingDhwDefinitions.Count!=1 || request.Policies.InternalGainTimeBasis!=MonthlyTimeBasisPolicy.CalendarMonthHours ||
            !IsApEquivalentLocalCandidate(source,request,request.HeatingDhwDefinitions.Single()))return;
        var run=execution.ActualRun;
        if(run.Exception is not null || run.H5050FinalEnergy is not {} result || !result.IsCalculated || result.SourceSurfaceClosed || result.H5050_2NumericallyAccepted ||
            result.ValidatedProduction is not null || result.BatchValidatedProduction is not null || result.ActualPairValidatedProduction is not null || result.CapacityHeldActualValidatedProduction is not null ||
            result.Scenarios.Any(s=>s.IsComplete) || result.Requirements.Any(x=>x.NormativeLimitAvailable||x.IsCompliant))return;
        var entries=execution.EnumerateStates().Where(x=>x.Kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).ToArray();
        if(entries.Length!=2 || entries[0].Kind==entries[1].Kind || ReferenceEquals(entries[0].Run,entries[1].Run))return;
        var holds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in entries)
        {
            if(entry.Run is not {} branch || branch.Exception is not null || branch.H5056HeatingDhw is not {Zones.Count:1} heating || entry.Result.ComparativeH5050 is not {} state || state.IsComplete)return;
            var flows=state.Ledger.Flows;
            if(flows.Count!=3 || flows.Any(f=>f.IsExport || f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)) ||
                !flows.Select(f=>(f.Use,f.Carrier)).ToHashSet().SetEquals(new[]{(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.SolidBiogenic),(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity),(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity)}))return;
            if(new[]{state.HeatingEnergyDemand,state.FinalEnergyDemand,state.PrimaryEnergyDemand,state.PrimaryEnergyNonRenewable,state.PrimaryEnergyRenewable,state.CarbonDioxideEquivalentKilograms}.Any(v=>v.ToArray().Any(x=>!double.IsFinite(x)||x<0)) ||
                Enumerable.Range(0,12).Any(m=>Math.Abs(flows.Sum(f=>f.EnergyKilowattHours[m])-state.FinalEnergyDemand[m])>1e-8))return;
            holds.UnionWith(heating.Zones.Single().Readiness.OpenFindings);
        }
        if(!holds.IsSubsetOf(KnownHolds))return;
        holds.Add("AT25-X-001-IG_CALENDAR_GAIN_CONVENTION");
        holds.Add("H5050_AP_EQUIVALENT_EEB_TABLE_DISCREPANCY");
        holds.Add("H5050_REF_ZUL_ENERGY_STATES_NOT_ADMITTED");
        holds.Add("H5050_STRICT_SOURCE_CLOSURE_OPEN");
        if(entries.Any(x=>!x.Run!.H5056HeatingDhw!.Zones.Single().Readiness.ExecutionAllowed))holds.Add("H5056_GENERIC_SOURCE_EXECUTION_BLOCKED");
        run.AttachFinalEnergyAdmission(result with {ActualPairValidatedProduction=new H5050ValidatedProductionReceipt(
            "Existing local solid-biogenic room heating / independent electric DHW, AP-equivalent engineering only",
            "REF12H36 independent AP carrier ledger parity; published RK EEB discrepancy retained; no normative table waiver",
            Array.AsReadOnly(entries.Select(x=>x.Kind).OrderBy(x=>x).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()))});
        run.Diagnostics.Add(new Diagnostic("REF12H37_AP_EQUIVALENT_ACTUAL",DiagnosticSeverity.Information,"AP-equivalent Actual pair; table EEB discrepancy retained, no Ref/Zul or statutory admission."));
    }
    // REF12H8: preserve the qualified Actual pair when the independent Zul SK is held.
    // No target lookup, equipment capacity uplift, or Ref/Zul admission.
    internal static bool IsCapacityHeldActualCandidate(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056HeatingDhwDefinition d)
    {
        var c=source.ClimateAndAssessment;
        // H36: the annual Solargebot operator accepts independently authored partitions
        // and storage ownership, not the unresolved total-power or monthly-factor fallback.
        var apMonthly=d.Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion && H5050MonthlyConversionFactorCatalog.IsAp2025Electricity(c.ElectricityMonthlyFactors);
        var declaredMandate=(d.Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate && c.ElectricityMonthlyFactors is null || apMonthly) &&
            source.PvPartition is {SolargebotPeakPowerKilowatts:>0,CompensationPeakPowerKilowatts:>0,OptimizationPeakPowerKilowatts:0} &&
            c.DeclaredElectricalStorage is not null;
        if(c.LegacyHebOnly||c.IncludeActualOnlyServices||c.IncludeComparativeEnergy||c.IncludeAllClimateStates||c.IncludeReferenceVentilation||
            c.DeclaredReferenceHeatPumpRating is not null||(!declaredMandate&&c.DeclaredElectricalStorage is not null)||(!apMonthly&&c.ElectricityMonthlyFactors is not null)||
            c.ReferenceTemperatureClasses is null||c.SiteTemperatureClasses is null||(!declaredMandate&&source.PvPartition is not null)||source.DwellingUnitContext is not null||
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse||
            source.Equipment.Normalize()!=H5056PhysicalOperatorResolution.DescribeLegacyOperator(d.Preset).Normalize())return false;
        if(declaredMandate||d.Preset is H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery)
            return c.LocalHeatPumpEquipment is null&&source.Overrides is null&&source.HeatingDistribution is null&&source.HeatingStorage is null&&
                source.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric,LossInput.DistributionAndRiserApplicable:false,LossInput.HasCirculation:false} pvDhw&&source.Equipment.Dhw is {} pvBase&&
                (pvDhw.LossInput with {Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false})==(pvBase with {DistributionAndRiserApplicable=false,Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false});
        if(d.Preset is not (H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler)||
            c.LocalHeatPumpEquipment is not {} eq||source.Overrides!=new H5056SystemOverrides(NominalHeatingPowerKilowatts:eq.NominalHeatPumpKilowatts)||
            source.HeatingDistribution is not {DistributionLengthMetres:0,RiserLengthMetres:0} distribution||
            source.DhwTopology is not {LossInput.DistributionAndRiserApplicable:false} topology||source.Equipment.Dhw is not {} baseDhw)return false;
        var gw=d.Preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
        H5056DhwLossInput Normalize(H5056DhwLossInput r)=>r with {Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false};
        var expected=baseDhw with {DistributionAndRiserApplicable=false};
        if(!gw)expected=expected with {StorageVolumeLitres=eq.DhwStorageLitres};
        if(Normalize(topology.LossInput)!=Normalize(expected))return false;
        var expectedDistribution=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:distribution.SourceId);
        if(!gw)expectedDistribution=expectedDistribution with {BranchInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025};
        if(distribution!=expectedDistribution)return false;
        if(gw)return topology.GeneratorConnection==H5056DhwGeneratorConnection.IndependentDirectElectric&&source.HeatingStorage is null;
        if(source.HeatingStorage is not {} storage)return false;
        var expectedStorage=new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:eq.HeatingBufferLitres,Location:H5056PipeLocation.Conditioned,TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,SourceId:storage.SourceId){PhysicalStorageId=storage.PhysicalStorageId};
        return topology.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&storage==expectedStorage;
    }
    internal static void AdmitCapacityHeldActual(H5056InstalledPhysicalSelection source,EawCalculationRequest request,H5056InstalledCatalogMigration.Execution execution)
    {
        if(request.HeatingDhwDefinitions.Count!=1||request.Policies.InternalGainTimeBasis!=MonthlyTimeBasisPolicy.CalendarMonthHours||!IsCapacityHeldActualCandidate(source,request,request.HeatingDhwDefinitions.Single()))return;
        var run=execution.ActualRun;
        if(run.Exception is not null||execution.OtherClimate is null||execution.AllowableSiteCapacityHold is null||execution.AllowableSiteThermalHold is not {BuildingOnlyBoundary:{Count:12}}||execution.AllowableSite is not null||execution.SiteReferenceReceipt is not null||
            run.H5050FinalEnergy is not {} result||!result.IsCalculated||result.SourceSurfaceClosed||result.H5050_2NumericallyAccepted||result.Scenarios.Count!=5||result.ValidatedProduction is not null||result.BatchValidatedProduction is not null||result.ActualPairValidatedProduction is not null||
            result.Scenarios.Any(s=>s.IsComplete||s.Scenario==H5050ScenarioKind.AllowableSiteClimate)||result.Requirements.Any(x=>x.NormativeLimitAvailable||x.IsCompliant))return;
        var entries=execution.EnumerateStates().Where(x=>x.Kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).ToArray();
        if(entries.Length!=2||entries[0].Kind==entries[1].Kind||ReferenceEquals(entries[0].Run,entries[1].Run))return;
        var holds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in entries)
        {
            if(entry.Run is not {} branch||branch.Exception is not null||branch.H5056HeatingDhw is not {Zones.Count:1} heating||entry.Result.ComparativeH5050 is not {} state||state.IsComplete||state.Ledger.Flows.Count==0||state.Ledger.Flows.Any(f=>f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))||new[]{state.HeatingEnergyDemand,state.FinalEnergyDemand,state.PrimaryEnergyDemand,state.PrimaryEnergyNonRenewable,state.PrimaryEnergyRenewable,state.CarbonDioxideEquivalentKilograms}.Any(v=>v.ToArray().Any(x=>!double.IsFinite(x)||x<0)))return;
            holds.UnionWith(heating.Zones.Single().Readiness.OpenFindings);
        }
        // Keep physical battery dispatch and the declared legal classification separate.
        var apMonthly=request.HeatingDhwDefinitions.Single().Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion && H5050MonthlyConversionFactorCatalog.IsAp2025Electricity(source.ClimateAndAssessment.ElectricityMonthlyFactors);
        var mandate=request.HeatingDhwDefinitions.Single().Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate || apMonthly;
        if(mandate && (execution.DeclaredElectricalStorage!=source.ClimateAndAssessment.DeclaredElectricalStorage ||
            entries.Any(x=>x.Result.ComparativeH5050?.PhotovoltaicAllocation is not {ElectricalStoragePresent:true,BatteryDispatchSourceClosed:false})))return;
        var knownPvHolds=mandate||request.HeatingDhwDefinitions.Single().Preset is H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery;
        if(holds.Any(h=>!KnownHolds.Contains(h)&&!(knownPvHolds&&h is ("AUD-H5056-034" or "AUD-H5056-035" or "AUD-H5056-036"))))return;
        if(apMonthly){holds.Add("H5050_AP_MONTHLY_CONVERSION_AUTHORITY_ONLY");holds.Add("H5050_AP_EQUIVALENT_EEB_TABLE_DISCREPANCY");}
        if(mandate){holds.Add("H5050_PV_DECLARED_PARTITION_AUTHORITY_OPEN");holds.Add("H5050_PV_BATTERY_DISPATCH_SOURCE_OPEN");}
        holds.Add("AT25-X-001-IG_CALENDAR_GAIN_CONVENTION");holds.Add("H5050_ZUL_SK_CAPACITY_HOLD");holds.Add("H5050_REF_ZUL_ENERGY_STATES_NOT_ADMITTED");holds.Add("H5050_STRICT_SOURCE_CLOSURE_OPEN");
        if(entries.Any(x=>!x.Run!.H5056HeatingDhw!.Zones.Single().Readiness.ExecutionAllowed))holds.Add("H5056_GENERIC_SOURCE_EXECUTION_BLOCKED");
        run.AttachFinalEnergyAdmission(result with {CapacityHeldActualValidatedProduction=new H5050ValidatedProductionReceipt(
            "Existing installed HP/PV Actual RK/SK operator: "+request.HeatingDhwDefinitions.Single().Preset,
            apMonthly?"REF12H37 AP2025 source monthly conversion; RK EEB table discrepancy retained; battery and statutory authority open":mandate?"REF12H36 declared annual PV/Solargebot allocation; battery dispatch and partition authority open; no Zul SK energy":"REF12H8 scoped Actual RK/SK numerical regression; remaining states comparative; no Zul SK energy",
            Array.AsReadOnly(entries.Select(x=>x.Kind).OrderBy(x=>x).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()))});
        run.Diagnostics.Add(new Diagnostic("REF12H8_CAPACITY_HELD_ACTUAL",DiagnosticSeverity.Information,"Actual RK/SK engineering receipt; independent Zul SK remains capacity-held; no Ref/Zul or statutory admission."));
    }

}
