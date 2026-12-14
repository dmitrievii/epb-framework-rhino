using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.En16798;

public enum En16798BuildingSpaceType
{
    ResidentialLiving,
    ResidentialOther,
    OfficeOrSimilar,
}

public enum En16798ResidentialExtractRoomType
{
    Kitchen,
    BathroomOrShower,
    OtherWetRoom,
    ToiletSingleInDwelling,
    ToiletMultipleInDwelling,
}

public enum En16798CriterionSource
{
    AnnexBInformativeDefault,
    NationalAnnexADataSheet,
    ProjectDefined,
}

public enum En16798AdaptiveApplicabilityStatus
{
    Applicable,
    OutsideRunningMeanRange,
    RequiresNaturallyVentilatedAdaptiveConditions,
}

public sealed record En16798IeqCategoryCriterion(
    EpbIndoorEnvironmentCategory Category,
    string ExpectationLevel,
    double PpdLimitPercent,
    double PmvLower,
    double PmvUpper);

public sealed record En16798DesignTemperatureCriterion(
    En16798BuildingSpaceType SpaceType,
    EpbIndoorEnvironmentCategory Category,
    double ActivityMet,
    double HeatingMinimumC,
    double? CoolingMaximumC);

public sealed record En16798HourlyTemperatureCriterion(
    En16798BuildingSpaceType SpaceType,
    EpbIndoorEnvironmentCategory Category,
    double ActivityMet,
    EpbTemperatureRangeC HeatingRange,
    EpbTemperatureRangeC? CoolingRange);

public sealed record En16798LocalDiscomfortCriterion(
    EpbIndoorEnvironmentCategory Category,
    double DraughtRatePercent,
    double MaximumAirVelocityWinterMs,
    double MaximumAirVelocitySummerMs,
    double VerticalAirTemperatureDifferenceK,
    double FloorTemperatureMinimumC,
    double FloorTemperatureMaximumC,
    double WarmCeilingLimitK,
    double CoolWallLimitK,
    double CoolCeilingLimitK,
    double WarmWallLimitK);

public sealed record En16798HumidityCriterion(
    EpbIndoorEnvironmentCategory Category,
    double DehumidificationRelativeHumidityPercent,
    double HumidificationRelativeHumidityPercent,
    double AbsoluteHumidityLimitGKg);

public sealed record En16798AdaptiveTemperatureResult(
    double RunningMeanOutdoorTemperatureC,
    double OptimalOperativeTemperatureC,
    EpbIndoorEnvironmentCategory Category,
    double? LowerOperativeTemperatureC,
    double? UpperOperativeTemperatureC,
    En16798AdaptiveApplicabilityStatus Applicability,
    EpbSourceReference Provenance);

public sealed record En16798ResidentialSupplyVentilationDefault(
    EpbIndoorEnvironmentCategory Category,
    double TotalVentilationLpsM2,
    double TotalVentilationAch,
    double? SupplyAirflowLpsPerson,
    double? PerceivedIaqQpLpsPerson,
    double? PerceivedIaqQbLpsM2);

public sealed record En16798ResidentialExtractBase(
    int MinimumMainRooms,
    double KitchenLps,
    double BathroomOrShowerLps,
    double OtherWetRoomLps,
    double ToiletSingleLps,
    double ToiletMultipleLps);

public sealed record En16798NationalChoiceDataSheet(
    string Id,
    IReadOnlyDictionary<string, double?> NumericValues,
    IReadOnlyDictionary<string, string> TextValues,
    EpbSourceReference Provenance)
{
    public static En16798NationalChoiceDataSheet Empty(string id, EpbSourceReference provenance) =>
        new(id, new Dictionary<string, double?>(), new Dictionary<string, string>(), provenance);
}

public sealed record En16798ZoneOperatingConditions(
    EpbOccupancyOperatingProfile Profile,
    EpbIndoorEnvironmentCategory Category,
    EpbThermalConditioningMode ThermalMode,
    En16798DesignTemperatureCriterion? DesignTemperature,
    En16798HourlyTemperatureCriterion? HourlyTemperature,
    En16798HumidityCriterion? Humidity,
    EpbVentilationRequirement? VentilationRequirement,
    En16798CriterionSource CriterionSource,
    IReadOnlyList<string> Diagnostics,
    EpbSourceReference Provenance);

public sealed record En16798PersonVentilationDefault(
    EpbIndoorEnvironmentCategory Category,
    double ExpectedPercentageDissatisfiedPercent,
    double AirflowPerPersonLpsPerson);

public sealed record En16798BuildingEmissionVentilationDefault(
    EpbIndoorEnvironmentCategory Category,
    double VeryLowPollutingLpsM2,
    double LowPollutingLpsM2,
    double NonLowPollutingLpsM2)
{
    public double For(EpbBuildingPollutionClass pollutionClass) => pollutionClass switch
    {
        EpbBuildingPollutionClass.VeryLowPollutingLpb1 => VeryLowPollutingLpsM2,
        EpbBuildingPollutionClass.LowPollutingLpb2 => LowPollutingLpsM2,
        EpbBuildingPollutionClass.NonLowPollutingLpb3 => NonLowPollutingLpsM2,
        _ => throw new ArgumentOutOfRangeException(nameof(pollutionClass)),
    };
}

public sealed record En16798Co2Criterion(
    EpbIndoorEnvironmentCategory Category,
    double DeltaCo2AboveOutdoorPpm,
    double? EquivalentAirflowLpsPerson = null,
    double? BedroomDeltaCo2AboveOutdoorPpm = null);

public sealed record En16798LowEmissionCriterion(
    string Substance,
    double? LowEmittingLimitUgM3,
    double? VeryLowEmittingLimitUgM3,
    double? LowEmittingLimitDimensionless = null,
    double? VeryLowEmittingLimitDimensionless = null);

public sealed record En16798LightingCriterion(string ActivityId, string ExternalReference, double MaintainedIlluminanceLux);

public sealed record En16798DaylightThreshold(
    string Id,
    double VerticalFacadeMinPercentInclusive,
    double? VerticalFacadeMaxPercentExclusive,
    double RooflightMinPercent,
    bool RooflightMinimumInclusive,
    double? RooflightMaxPercentExclusive);

public sealed record En16798NoiseCriterion(
    string SpaceId,
    double CategoryIDbA,
    double CategoryIIDbA,
    double CategoryIIIDbA);

public sealed record En16798PollutantGuideline(
    string SubstanceId,
    bool NoSafeIndoorLevel,
    IReadOnlyDictionary<string, double> IndoorLimits,
    IReadOnlyDictionary<string, double> OutdoorLimits,
    string? Note = null);
