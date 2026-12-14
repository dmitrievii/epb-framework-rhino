using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Admission of the H28 annual requirement operator, not of physical Zul energy.
/// Physical scope and calculated conservation checks only; no fixture IDs or oracle values.</summary>
internal static class H5050NwgAnnualRequirementAdmission
{
    internal static void Admit(EawCalculationRequest authored,EawOrchestrationResult run)
    {
        if(!H5050InstalledAirServiceSelection.CanAutoBind(authored) || run.Exception is not null ||
            authored.Project.RegulatoryContext.AssessmentType!=AssessmentType.MajorRenovation ||
            authored.Project.UseZones.Single().UsageProfileId.Value!="OFFICE" ||
            !H5056ActualReferenceMethod.IsCoupledNwgSecondary(authored.HeatingDhwDefinitions.Single()) ||
            authored.LightingDefinitions.Single().H5059 is not {Method:H5059LightingMethod.Benchmark,AreaFraction:1} ||
            authored.CoolingDefinitions.Any(c=>c.GeneratorMachines is {Count:>0} || !c.UseNormativeGenerationDefaults) ||
            run.ApEquivalentH5050Settlement is not {StatutoryAdmission:false,CompleteSixStateSettlement:false,NwgReferenceDemandHolds:null,NwgReferenceDemandStates:{Count:4}} receipt ||
            receipt.NwgAllowableHeating?.AnnualReferenceCoolingLimit is not {} limit ||
            receipt.NwgUnifiedAllowable is not {IndependentReferenceHeating:{} independent,AnnualReferenceRequirement:{} annual,HeightCorrectedRequirement:{} corrected} ||
            run.H5050FinalEnergy is {SourceSurfaceClosed:true} or {H5050_2NumericallyAccepted:true} or {Requirements.Count:>0}) return;
        // Independent heating calculation is qualified for the physical Table 42 source rows.
        var d=authored.HeatingDhwDefinitions.Single();
        var emission=H5056ResolvedHeatingEquipment.Emission(d);
        var expectedEmission=H5056HeatingEmissionCatalog.Resolve(d.Preset);
        if((emission with {Source="",SourceTranscribed=false})!=(expectedEmission with {Source="",SourceTranscribed=false}))return;
        var dist=H5056ResolvedHeatingEquipment.Distribution(d);
        var expectedDist=H5056HeatingDistributionCatalog.Resolve(d.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025};
        if((dist with {Source="",SourceTranscribed=false})!=(expectedDist with {Source="",SourceTranscribed=false}) ||
            d.HeatingDistributionAuthoring is not {DistributionLengthMetres:null,RiserLengthMetres:null,BranchLengthMetres:null})return;
        H5056DhwLossInput Canon(H5056DhwLossInput x)=>x with {Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false};
        if(d.DhwTopology is not {} dt || Canon(dt.LossInput)!=Canon(H5056DhwLossCatalog.Resolve(d.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025}))return;
        var rk=independent.ReferenceClimate;var sk=independent.SiteClimate;
        if(rk.AllowableBenchmark is not {Benchmark:H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,Iteration.Converged:true} benchmark ||
            rk.Definition!=sk.Definition || rk.AllowableLt!=sk.AllowableLt || rk.ReferenceLv!=sk.ReferenceLv || rk.CombinedPowerKw!=sk.CombinedPowerKw ||
            ReferenceEquals(rk.Demand,sk.Demand) || ReferenceEquals(rk.Heating,sk.Heating) ||
            rk.Scenario.Scenario!=H5050ScenarioKind.AllowableReferenceClimate || sk.Scenario.Scenario!=H5050ScenarioKind.AllowableSiteClimate)return;
        bool Eq(double a,double b,double tol=1e-8)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=tol;
        var therm=receipt.NwgReferenceDemandStates.Single(t=>t.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
        var thermSk=receipt.NwgReferenceDemandStates.Single(t=>t.Scenario==H5050ScenarioKind.AllowableSiteClimate);
        if(!Eq(therm.TransmissionConductanceHeatingWattsPerKelvin,rk.AllowableLt)||!Eq(thermSk.TransmissionConductanceHeatingWattsPerKelvin,rk.AllowableLt)||
            !Eq(therm.RawHeatingDemandKilowattHoursPerSquareMetreYear,corrected.AllowableHwb,.01) ||
            !Eq(benchmark.TargetHwb,corrected.AllowableHwb)||!Eq(benchmark.Iteration.AchievedAnnualHeatingDemand,benchmark.TargetHwb,.01))return;
        foreach(var q in new[]{rk,sk})
        {
            if(q.StatutoryAdmission || q.Scenario.IsComplete || q.NwgAir is not null || q.Scenario.GrossFloorAreaSquareMetres<=0 || q.CarrierLedger.Flows.Count==0 ||
                q.CarrierLedger.Flows.Any(f=>f.IsExport || f.Use is H5050EnergyUse.Ventilation or H5050EnergyUse.Cooling or H5050EnergyUse.Humidification || f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)))return;
            for(int m=0;m<12;m++)if(!Eq(q.Scenario.FinalEnergyDemand[m],q.CarrierLedger.Flows.Sum(f=>f.EnergyKilowattHours[m]),1e-6))return;
        }
        var area=authored.Project.Building.ConditionedGrossFloorAreaSquareMetres;
        var factor=authored.Project.Building.ConditionedGrossVolumeCubicMetres/area/3;
        if(!Eq(area,rk.Scenario.GrossFloorAreaSquareMetres)||!Eq(area,sk.Scenario.GrossFloorAreaSquareMetres)||
            !Eq(factor,corrected.HeightFactor)||!Eq(annual.HeatingIncludingHeatingFan,rk.Scenario.HeatingEnergyDemand.AnnualSum/area)||
            !Eq(corrected.HeatingIncludingHeatingFan,annual.HeatingIncludingHeatingFan)||!Eq(annual.AnnualCoolingLimit,limit.SpecificAnnualLimit)||
            !Eq(corrected.CorrectedCoolingLimit,annual.AnnualCoolingLimit*factor)||!Eq(corrected.CorrectedLightingComponent,annual.LightingBenchmarkComponent*factor)||
            !Eq(corrected.CorrectedOperationalElectricity,annual.OperationalElectricity*factor)||
            !Eq(corrected.AnnualAllowableEeb,corrected.HeatingIncludingHeatingFan+corrected.CorrectedCoolingLimit+corrected.CorrectedLightingComponent+corrected.CorrectedOperationalElectricity))return;
        var admission=new H5050NwgAnnualRequirementReceipt("Single-zone NWG office Major Renovation; independent maximum-reference secondary district heating; height-corrected annual RK requirement only",
            "REF12H28 H5056 Table 43 monthly and H5050-2 annual regression; engineering operator scope",
            corrected.AllowableHwb,therm.RawHeatingDemandKilowattHoursPerSquareMetreYear,corrected.HeatingIncludingHeatingFan,corrected.AnnualAllowableEeb,
            Array.AsReadOnly(new[]{"H5050_REF_ZUL_ENERGY_STATES_OPEN","H5050_STRICT_SOURCE_CLOSURE_OPEN","H5050_CERTIFICATE_GAIN_STATE_SOURCE_OPEN","H5056_RUNTIME_SOURCE_OPEN"}));
        run.ApEquivalentH5050Settlement=receipt with {AnnualRequirementAdmission=admission};
        if(run.H5050FinalEnergy is {} result)run.AttachFinalEnergyAdmission(result with {NwgAnnualRequirementValidatedProduction=admission});
        run.Diagnostics.Add(new Diagnostic("REF12H29_NWG_ANNUAL_REQUIREMENT_VALIDATED_PRODUCTION",DiagnosticSeverity.Information,
            "Independent annual NWG RK requirement engineering admission only; no scenario completeness or compliance admitted."));
    }
}
