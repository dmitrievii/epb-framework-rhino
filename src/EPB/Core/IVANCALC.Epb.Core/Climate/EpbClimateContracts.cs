using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Climate;

public enum EpbWeatherSourceKind
{
    Iso15927_4Prepared,
    ExternalReferenceYear,
    EpwExternal,
    TmyExternal,
    CustomHourly,
}

public enum EpbClimateDataConstructionKind
{
    Unknown,
    Measured,
    PreprocessedMeasured,
    Synthetic,
    Mixed,
}

public enum EpbDaylightSavingTreatment
{
    Unknown,
    NotApplicable,
    ApplicableTakenIntoAccount,
    ApplicableDisregarded,
}

public enum EpbWeatherTimestampMeaning
{
    IntervalStart,
    IntervalEnd,
    IntervalMidpoint,
    HourNumberEnd,
}

/// <summary>Assign weather intervals in the source clock, before any monthly grouping.</summary>
public static class EpbWeatherCalendar
{
    // EPW hour 24 belongs to the source date even when represented as the next midnight.
    public static int AggregationMonth(DateTimeOffset timestamp, EpbWeatherTimestampMeaning? meaning) =>
        meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd
            ? timestamp.AddTicks(-1).Month
            : timestamp.Month;
}

/// <summary>
/// Dataset-level metadata needed to use hourly climatic data without losing station, clock or provenance semantics.
/// ISO 52010-1 consumes these values but does not itself certify that the source data were prepared to ISO 15927-4.
/// </summary>
public sealed record EpbWeatherDatasetMetadata(
    string DatasetName,
    string? StationName,
    EpbWeatherSourceKind SourceKind,
    EpbClimateDataConstructionKind ConstructionKind,
    double TimeZoneHours,
    int FirstDayOfYear,
    int LastDayOfYear,
    DayOfWeek? WeekdayOfJanuary1,
    EpbDaylightSavingTreatment DaylightSavingTreatment,
    bool LeapDayIncluded,
    EpbWeatherTimestampMeaning TimestampMeaning,
    string? ApplicationRange,
    string? SourceDocumentation,
    string? SpecificInformation = null);

/// <summary>
/// Raw weather sample contract. No orientation transposition or national monthly climate table is implied.
/// Solar components use GHI/DNI/DHI conventions. Clock-hour and day-of-year fields preserve ISO 52010-1 interval semantics.
/// </summary>
public sealed record EpbWeatherSample(
    DateTimeOffset Timestamp,
    double DryBulbTemperatureC,
    double? RelativeHumidityFraction,
    double? GlobalHorizontalIrradianceWm2,
    double? DirectNormalIrradianceWm2,
    double? DiffuseHorizontalIrradianceWm2,
    double? WindSpeedMs,
    double? WindDirectionDegFromNorth = null,
    double? AtmosphericLongWaveIrradianceWm2 = null,
    double? MoistureMixingRatioKgKg = null,
    int? DayOfYear = null,
    double? ClockHour = null,
    double? GroundSolarReflectivity = null,
    double? DirectHorizontalIrradianceWm2 = null)
{
    // EPW station pressure, not sea-level pressure. Missing remains unknown.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? AtmosphericPressurePa {get;init;}
}

public sealed record EpbClimateDataset(
    string Id,
    string SourceKind,
    double LatitudeDeg,
    double LongitudeDeg,
    double ElevationM,
    IReadOnlyList<EpbWeatherSample> Samples,
    EpbSourceReference Provenance,
    EpbWeatherDatasetMetadata? Metadata = null);

/// <summary>Provider boundary for EPW/TMY/custom climatic sources. A file parser is not a normative weather-source owner.</summary>
public interface IEpbClimateProvider
{
    EpbClimateDataset Load(string source);
}

/// <summary>
/// Generic surface orientation for solar calculations. ISO 52010-1 uses tilt from horizontal (0..180 degrees)
/// and signed azimuth from South, eastwards positive and westwards negative (-180..+180 degrees).
/// </summary>
public readonly record struct EpbSolarSurfaceOrientation
{
    public double TiltFromHorizontalDeg { get; }
    public double AzimuthFromSouthEastPositiveDeg { get; }

    public EpbSolarSurfaceOrientation(double tiltFromHorizontalDeg, double azimuthFromSouthEastPositiveDeg)
    {
        if (!double.IsFinite(tiltFromHorizontalDeg) || tiltFromHorizontalDeg < 0d || tiltFromHorizontalDeg > 180d)
            throw new ArgumentOutOfRangeException(nameof(tiltFromHorizontalDeg), tiltFromHorizontalDeg, "Solar surface tilt must be in 0..180 degrees.");
        if (!double.IsFinite(azimuthFromSouthEastPositiveDeg) || azimuthFromSouthEastPositiveDeg < -180d || azimuthFromSouthEastPositiveDeg > 180d)
            throw new ArgumentOutOfRangeException(nameof(azimuthFromSouthEastPositiveDeg), azimuthFromSouthEastPositiveDeg, "ISO solar azimuth must be in -180..+180 degrees from South.");

        TiltFromHorizontalDeg = tiltFromHorizontalDeg;
        AzimuthFromSouthEastPositiveDeg = azimuthFromSouthEastPositiveDeg;
    }

    /// <summary>Converts the common North=0, East=90, South=180, West=270 convention to ISO 52010-1.</summary>
    public static EpbSolarSurfaceOrientation FromNorthClockwise(double tiltFromHorizontalDeg, double azimuthFromNorthClockwiseDeg)
    {
        if (!double.IsFinite(azimuthFromNorthClockwiseDeg))
            throw new ArgumentOutOfRangeException(nameof(azimuthFromNorthClockwiseDeg));
        var a = azimuthFromNorthClockwiseDeg % 360d;
        if (a < 0d) a += 360d;
        var iso = 180d - a;
        if (iso > 180d) iso -= 360d;
        if (iso < -180d) iso += 360d;
        return new EpbSolarSurfaceOrientation(tiltFromHorizontalDeg, iso);
    }
}
