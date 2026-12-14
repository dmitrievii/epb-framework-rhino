using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso13370;

public enum Iso13370GroundHeatFlowMethod
{
    Monthly,
    HeatingCoolingSeasonAverage,
    AnnualAverage,
}

public sealed record Iso13370ChoiceSet(
    bool AllowMethodC,
    string ThermalBridgeMethod,
    Iso13370GroundHeatFlowMethod HeatFlowMethod,
    EpbGroundSoilCategory DefaultSoilCategory,
    bool UseExternalAirAsGroundSurfaceTemperature,
    bool AllowFlowingGroundWater,
    int DefaultWindShieldingCategory,
    bool AllowPartialBasementApproximation,
    bool AllowAnnexDEdgeInsulation)
{
    public static Iso13370ChoiceSet InformativeAnnexB { get; } = new(
        AllowMethodC: true,
        ThermalBridgeMethod: "ISO_14683_DEFAULT_VALUES",
        HeatFlowMethod: Iso13370GroundHeatFlowMethod.AnnualAverage,
        DefaultSoilCategory: EpbGroundSoilCategory.SandOrGravel,
        UseExternalAirAsGroundSurfaceTemperature: true,
        AllowFlowingGroundWater: false,
        DefaultWindShieldingCategory: 2,
        AllowPartialBasementApproximation: true,
        AllowAnnexDEdgeInsulation: true);
}
