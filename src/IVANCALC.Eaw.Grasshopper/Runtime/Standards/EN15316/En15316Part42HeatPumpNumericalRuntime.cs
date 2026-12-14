using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// EN 15316-4-2:2017 Clause 6 (Method A), Clause 7 (Method B) selected physically
/// closed compressor-only performance route: Eq (5),(6),(8),(9),(21),(22) and
/// Eq (56) when EXTERNALLY verified Method B bin weights exist. No executable
/// repair of source-open Eqs (17),(19),(28),(55),(58),(D.5). No H5056/H5050
/// electricity postings, extra dispatch, inferred source/sink temperatures,
/// cycling, standby, backup or generator losses. Product COP boundary is frozen.
/// </summary>
public static class En15316Part42HeatPumpNumericalRuntime
{

    public sealed record PointResult(string GeneratorId,int IntervalIndex,string Status,
        double DurationHours,double RequiredHeatKilowattHours,double? ActualSourceCelsius,
        double? ActualSinkCelsius,double? FullLoadCapacityKilowatts,
        double? FullLoadCompressorCop,double? ContinuousLoadFraction,
        double? PartLoadCompressorCop,double? CompressorElectricityKilowattHours,
        double? GeneratorAuxiliaryElectricityKilowattHours,double? SourceHeatKilowattHours,
        double? EnergyBalanceResidualKilowattHours,string EvidenceReference);

    public sealed record VerifiedBin(string BinId,double DurationHours,
        double SourceTemperatureCelsius,double SinkTemperatureCelsius,
        double HeatingRequirementWeight,double ControlWeight,double RecoveredHeatKilowattHours,
        string BinClimateContractId,string Provenance);

    public sealed record SeriesResult(string GeneratorId,EawEn15316Part42Method Method,string Status,
        IReadOnlyList<PointResult> Points,double? CompressorElectricityKilowattHours,
        double? GeneratorAuxiliaryElectricityKilowattHours,double? SourceHeatKilowattHours,
        int CalculatedPoints,int HeldPoints,string Boundary);

    public sealed record PlantResult(string SystemId,string GeneratorId,string Status,
        SeriesResult? Performance,string Source);

    public sealed record Result(string Status,IReadOnlyList<PlantResult> Plants,
        int CalculatedPoints,int HeldPoints,string Boundary);

    public const string Boundary="EN15316_4_2_ELECTRIC_COMPRESSOR_ONLY; " +
        "generator auxiliary electricity separately owned; no standby/cycling/defrost/backup inference; " +
        "NO_H5056_H5050_ELECTRICITY_POSTING; no duplicate dispatch";

    public static void ValidateMap(EawEn15316Part42PerformanceMap map)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.ValidateMap(map);

    public static (double compressorCop,double capacityKw) FullLoadAt(
        EawEn15316Part42PerformanceMap map,double sourceCelsius,double sinkCelsius)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.FullLoadAt(map,sourceCelsius,sinkCelsius);

    public static PointResult EvaluateInterval(EawEn15316Part42FrozenHeatPump hp,int index,
        double deliveredHeatKwh,double durationHours,double? sourceCelsius,double? sinkCelsius)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.EvaluateInterval(hp,index,deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius);

    public static SeriesResult EvaluateMethodA(EawEn15316Part42FrozenHeatPump hp,
        IReadOnlyList<(double heatKwh,double durationHours,double? sourceC,double? sinkC)> intervals)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.EvaluateMethodA(hp,intervals);

    public static IReadOnlyList<double> PhysicalWeightsFromCumulativeDegreeHours(
        IReadOnlyList<double> cumulativeDegreeHours,string sourceReference)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.PhysicalWeightsFromCumulativeDegreeHours(cumulativeDegreeHours,sourceReference);

    public static double PhysicalEffectiveBinHours(double actualBinHours,double verifiedCutoutHours)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.PhysicalEffectiveBinHours(actualBinHours,verifiedCutoutHours);

    public static SeriesResult EvaluateMethodB(EawEn15316Part42FrozenHeatPump hp,
        IReadOnlyList<VerifiedBin> bins,double upstreamTotalHeatingKwh)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.EvaluateMethodB(hp,bins,upstreamTotalHeatingKwh);

    public static Result FromCalculate(EawBuildingSystems? systems,
        HourlyGenerationProductionRuntime.Projection projection,
        IReadOnlyList<HourlyGenerationProductionRuntime.WeatherStep> weather,
        int? initializationHours=null)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.FromCalculate(systems,projection,weather,initializationHours);
}
