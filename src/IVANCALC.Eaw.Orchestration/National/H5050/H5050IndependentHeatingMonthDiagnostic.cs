using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Non-posting H5050 reference-ventilation heating-month candidate. Excludes system gains,
/// actual RLT conductance and Annex A equipment feedback. Not an adjudication that Eq.59 refers to this state.</summary>
public static class H5050IndependentHeatingMonthDiagnostic
{
    public sealed record ZoneReceipt(string ZoneId, double[] HeatTransferKWh, double[] GainsKWh,
        double[] HeatingDemandKWh, double[] NumericalParameterHeating, double[] ReferenceVentilationWPerK, double[] CalendarHeatingDays);
    public sealed record Receipt(string ClimateBasis, string ReferenceProfile, IReadOnlyList<ZoneReceipt> Zones,
        string Admission = "REFERENCE_MONTH_STATE_CANDIDATE_ONLY");
    public static Receipt Calculate(EawOrchestrationResult integrated, IUsageProfileService profiles) => CalculateThermalState(integrated,profiles,false);
    // The historical comparison fan convention uses the reference ventilation state of the
    // actual residential building, retaining the already calculated equipment heat gains.
    public static Receipt CalculateActualResidentialReferenceVentilation(EawOrchestrationResult integrated,IUsageProfileService profiles) =>
        CalculateThermalState(integrated,profiles,true);
    private static Receipt CalculateThermalState(EawOrchestrationResult integrated,IUsageProfileService profiles,bool retainActualGains)
    {
        ArgumentNullException.ThrowIfNull(integrated);
        var physical = retainActualGains ? integrated.EffectiveProject : integrated.Request.Project;
        if(retainActualGains && physical.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding)
            throw new InvalidOperationException("REF7 actual reference ventilation is residential only.");
        var view = H5050ReferenceDemandConventions.CreateReferenceDemandView(physical);
        var project = retainActualGains ? view.CalculationProject : view.CalculationProject with {
            ExternalBalanceTransfers = ExternalBalanceTransfers.Empty,
            VentilationDefinitions = view.CalculationProject.VentilationDefinitions.Select(v=>v with {
                Mode=VentilationMode.Natural, HeatRecoveryTemperatureEfficiency=null, HeatRecoveryMoistureEfficiency=null,
                GroundHeatExchangerEfficiencyHeating=0, GroundHeatExchangerEfficiencyCooling=0,
                NightVentilationAvailable=false, SummerBypassAvailable=false, MechanicalVentilatedVolumeFraction=0,
                MechanicalAirFlowCubicMetresPerHour=null }).ToArray() };
        var prepared = EawProjectPreparationService.Prepare(project, new EawProjectValidationOptions(
            AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: true));
        if (!prepared.IsReadyForCalculation) throw new InvalidOperationException("Independent reference preparation failed: " + string.Join(";", prepared.Validation.Diagnostics.Select(d=>d.Code+":"+d.Message)));
        var p=integrated.Request.Policies;
        var geometry=Require<IVANCALC.Eaw.Core.Calculation.Geometry.BuildingGeometryResult>(new B8110GeometryCalculator().Calculate(prepared),"geometry");
        var transmission=Require<TransmissionConductanceResult>(new B8110TransmissionConductanceCalculator().Calculate(prepared,geometry,
            new TransmissionCalculationOptions(TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,p.ThermalBridgeMethod,p.NegativeLinearBridgePolicy)),"transmission");
        var ventilation=H5050ReferenceVentilationCalculator.Resolve(integrated.Ventilation ?? throw new InvalidOperationException("Missing structural ventilation seed"),physical,profiles,project.RegulatoryContext.BuildingCategory);
        var climate=integrated.Climate ?? throw new InvalidOperationException("Missing climate");
        var transfer=Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(prepared,climate,transmission,ventilation,
            new MonthlyHeatLossCalculationOptions(p.HeatingTransmissionPolicy,true)),"heat transfer");
        var internalGains=Require<InternalHeatGainResult>(new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,Array.Empty<ZoneAnnualLightingEnergyInput>(),
            new InternalHeatGainCalculationOptions(p.LightingRoomLoadFactorPolicy,true,true,p.InternalGainTimeBasis)),"gains");
        var solar=Require<IVANCALC.Eaw.Core.Calculation.SolarGains.SolarHeatGainResult>(new B8110SolarHeatGainCalculator().Calculate(prepared,climate,opaqueSolarInputs:integrated.Request.OpaqueSolarInputs),"solar");
        var total=Require<TotalHeatGainResult>(new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,climate,transmission,internalGains,solar,
            new TotalHeatGainCalculationOptions(p.ReversedFlowGainPolicy,retainActualGains?p.InternalGainBasis:InternalGainScenarioBasis.NormativeOnly,true)),"total gains");
        var storage=Require<IVANCALC.Eaw.Core.Calculation.ThermalStorage.ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(prepared,transmission,ventilation),"storage");
        var demand=Require<MonthlyDemandResult>(new B8110MonthlyDemandCalculator().Calculate(prepared,transfer,total,storage,
            new MonthlyDemandCalculationOptions(p.CoolingBalancePolicy,p.ZeroGainRatioPolicy,true,1e-12)),"demand");
        return new(climate.Basis.ToString(),view.ReferenceUsageProfileId?.Value ?? "multiple",demand.Zones.Select(z=>new ZoneReceipt(z.ZoneId.Value,
            z.HeatTransferHeating.ToArray(),z.HeatGainsHeating.ToArray(),z.HeatingDemand.ToArray(),z.NumericalParameterHeating.ToArray(),
            ventilation.Zones.Single(v=>v.ZoneId==z.ZoneId).TotalConductanceHeating.ToArray(),
            z.HeatingDemand.ToArray().Select((q,m)=>q>1e-12? (double)DateTime.DaysInMonth(2025,m+1):0).ToArray())).ToArray(),
            retainActualGains?"ACTUAL_RESIDENTIAL_REFERENCE_VENTILATION_COMPARISON":"REFERENCE_MONTH_STATE_CANDIDATE_ONLY");
    }
    // Replay post-balance only; fixed upstream demand and pre-balance air-change transfers.
    public static H5057RltResult ReplayRltPeriod(EawOrchestrationResult integrated,IUsageProfileService profiles,Receipt receipt)
    {
        var project=integrated.EffectiveProject;
        var zones=receipt.Zones.ToDictionary(z=>z.ZoneId);
        var schedules=project.UseZones.Select(z=>new H5057OperatingPeriodSchedule(z.Id,
            Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray(),
            z.ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),zones[z.Id.Value].CalendarHeatingDays,
            true,"Diagnostic only: H5050 reference-ventilation month candidate, not statutory adoption").Validate()).ToArray();
        var calculator=new H5057RltCalculator();
        var pre=calculator.CalculatePreBalance(project,integrated.Request.RltDefinitions,profiles,integrated.Request.PreBalanceTransfers.RltAirChangeTransfers);
        var replay=calculator.CompletePostBalance(project,integrated.Request.RltDefinitions,pre,integrated.MonthlyDemand!,integrated.Climate!,profiles,schedules);
        // The schedule is complete for the counterfactual execution, not source-admitted.
        return replay with { SourceSurfaceClosed=false, H5057_2NumericallyAccepted=false };
    }
    private static T Require<T>(dynamic calculation,string stage) where T:class
    {
        object? raw=calculation.Result;
        var diagnostics=(IEnumerable<Diagnostic>)calculation.Diagnostics;
        if(raw is T result && diagnostics.All(d=>d.Severity!=DiagnosticSeverity.Error)) return result;
        throw new InvalidOperationException("Independent reference "+stage+" failed: "+string.Join(";",diagnostics.Select(d=>d.Code+":"+d.Message)));
    }
}
