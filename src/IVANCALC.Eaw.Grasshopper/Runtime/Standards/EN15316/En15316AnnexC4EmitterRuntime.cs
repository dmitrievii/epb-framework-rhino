using System;
using System.Collections.Generic;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Compatibility API: calculations are executed only by Emission.En15316AnnexC4EmitterModel. Retain nested DTO types and public signatures.</summary>
public static class En15316AnnexC4EmitterRuntime
{
    public const string Source = "EN 15316-1:2017 Annex C.4; physical reconstruction, not literal C.47-C.50";
    public const string ModelBoundary = "QUASI_STEADY_ON_OFF_WATER_TO_ROOM; constant on-flow; no emitter inertia, " +
        "pump auxiliary, distribution loss, source capacity or zone feedback inferred";

    public sealed record Inputs(
        double RequiredRoomHeatKwh,
        double StepHours,
        double AvailableOnHours,
        double IndoorTemperatureC,
        double SourceFlowTemperatureC,
        double NominalEmitterPowerKw,
        double NominalMeanWaterToAirDeltaK,
        double NominalWaterDeltaK,
        double EmitterExponent,
        double WaterVolumetricHeatCapacityKwhPerM3K,
        double MaximumEmitterFlowTemperatureC,
        double DesiredOnDutyFraction,
        bool MixingValvePresent);

    public sealed record Result(
        double NominalFlowM3PerHour,
        double NominalLogMeanTemperatureDifferenceK,
        double? MinimumRequiredEmitterFlowTemperatureC,
        double EmitterFlowTemperatureC,
        double EmitterReturnTemperatureC,
        double WaterSideOnPowerKw,
        double EmissionOnPowerKw,
        double UpstreamOnFlowM3PerHour,
        double RecirculatedOnFlowM3PerHour,
        double? RequiredOnHours,
        double ActualOnHours,
        double DeliveredRoomHeatKwh,
        double WaterExtractedKwh,
        double UnmetRoomHeatKwh,
        double DutyFraction,
        double RelativeOnPower,
        double MeanRelativePower,
        double FirstLawResidualKwh,
        string Status,
        string Boundary);

    public sealed record OnStateCapacity(double HeatPowerKw, double ReturnTemperatureC,
        double FlowM3PerHour, double UpstreamFlowM3PerHour,
        double RecirculatedFlowM3PerHour, double EnergyResidualKw);

    public static double LogMeanWaterToRoomDeltaK(double flowTemperatureC, double returnTemperatureC,
        double indoorTemperatureC)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.LogMeanWaterToRoomDeltaK(flowTemperatureC,returnTemperatureC,indoorTemperatureC);

    public static OnStateCapacity EvaluateOnCapacity(
        double roomC, double sourceFlowC, double nominalPowerKw,
        double nominalMeanWaterToAirDeltaK, double nominalWaterDeltaK,
        double emitterExponent, double waterHeatCapacityKwhM3K,
        double maximumEmitterFlowC, bool mixingValve, double flowFraction=1d)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity(roomC,sourceFlowC,nominalPowerKw,nominalMeanWaterToAirDeltaK,nominalWaterDeltaK,emitterExponent,waterHeatCapacityKwhM3K,maximumEmitterFlowC,mixingValve,flowFraction);

    public static Result Execute(Inputs p)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.Execute(p);
}
