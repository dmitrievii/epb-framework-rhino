using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>Normative climate basis used by the building-demand calculation.</summary>
public enum ClimateBasis
{
    Reference,
    Site,
}

/// <summary>
/// Upward-facing surface orientation. Azimuth is measured clockwise from geographic north:
/// north = 0°, east = 90°, south = 180°, west = 270°. Tilt is measured from horizontal:
/// horizontal = 0°, vertical = 90°.
/// </summary>
public sealed record SurfaceOrientation
{
    public ElementId SurfaceId { get; }
    public double AzimuthFromNorthClockwiseDegrees { get; }
    public double TiltFromHorizontalDegrees { get; }

    public SurfaceOrientation(
        ElementId surfaceId,
        double azimuthFromNorthClockwiseDegrees,
        double tiltFromHorizontalDegrees)
    {
        if (string.IsNullOrWhiteSpace(surfaceId.Value))
            throw new ArgumentException("A non-empty surface identifier is required.", nameof(surfaceId));
        if (!double.IsFinite(azimuthFromNorthClockwiseDegrees))
            throw new ArgumentOutOfRangeException(nameof(azimuthFromNorthClockwiseDegrees));
        if (!double.IsFinite(tiltFromHorizontalDegrees) || tiltFromHorizontalDegrees is < 0.0 or > 90.0)
            throw new ArgumentOutOfRangeException(
                nameof(tiltFromHorizontalDegrees),
                tiltFromHorizontalDegrees,
                "Tilt must be within 0°..90° for an upward-facing building surface.");

        SurfaceId = surfaceId;
        AzimuthFromNorthClockwiseDegrees = NormalizeAzimuth(azimuthFromNorthClockwiseDegrees);
        TiltFromHorizontalDegrees = tiltFromHorizontalDegrees;
    }

    /// <summary>Angular distance from south used by B 8110-5 Annex A/E tables: south = 0°, north = 180°.</summary>
    public double AbsoluteAzimuthFromSouthDegrees
    {
        get
        {
            var difference = Math.Abs(AzimuthFromNorthClockwiseDegrees - 180.0);
            return Math.Min(difference, 360.0 - difference);
        }
    }

    public static double NormalizeAzimuth(double azimuthDegrees)
    {
        if (!double.IsFinite(azimuthDegrees))
            throw new ArgumentOutOfRangeException(nameof(azimuthDegrees));
        var normalized = azimuthDegrees % 360.0;
        if (normalized < 0.0)
            normalized += 360.0;
        return normalized >= 360.0 ? 0.0 : normalized;
    }
}

/// <summary>Audit record for the normative linear interpolation of one requested orientation.</summary>
public sealed record SurfaceInterpolationTrace(
    string Method,
    double AbsoluteAzimuthFromSouthDegrees,
    double LowerAzimuthDegrees,
    double UpperAzimuthDegrees,
    double AzimuthUpperWeight,
    double LowerTiltDegrees,
    double UpperTiltDegrees,
    double TiltUpperWeight,
    int? NominalElevationMetres);

/// <summary>Monthly irradiation on one requested building surface.</summary>
public sealed record SurfaceIrradiationResult(
    SurfaceOrientation Orientation,
    MonthlyValues<IrradiationKWhPerSquareMetre> MonthlyIrradiationKWhPerSquareMetre,
    SurfaceInterpolationTrace InterpolationTrace);

/// <summary>Resolved site identity retained in the calculation evidence.</summary>
public sealed record ResolvedClimateLocation(
    int? CadastralCommunityNumber,
    string? CadastralCommunityName,
    string? FederalStateCode,
    double? ElevationMetres,
    int? CadastralElevationMinimumMetres,
    int? CadastralElevationMaximumMetres);

/// <summary>Normative package and individual datasets used to produce a climate result.</summary>
public sealed record ClimateDatasetProvenance
{
    public NormativeProfileId NormativeProfileId { get; }
    public string PackageRelease { get; }
    public IReadOnlyList<DatasetId> DatasetIds { get; }

    public ClimateDatasetProvenance(
        NormativeProfileId normativeProfileId,
        string packageRelease,
        IReadOnlyList<DatasetId> datasetIds)
    {
        if (string.IsNullOrWhiteSpace(normativeProfileId.Value))
            throw new ArgumentException("Normative profile identity is required.", nameof(normativeProfileId));
        if (string.IsNullOrWhiteSpace(packageRelease))
            throw new ArgumentException("Package release is required.", nameof(packageRelease));
        ArgumentNullException.ThrowIfNull(datasetIds);
        if (datasetIds.Count == 0 || datasetIds.Any(x => string.IsNullOrWhiteSpace(x.Value)))
            throw new ArgumentException("At least one valid dataset identity is required.", nameof(datasetIds));

        NormativeProfileId = normativeProfileId;
        PackageRelease = packageRelease;
        DatasetIds = datasetIds.Distinct().ToArray();
    }
}

/// <summary>Input contract for resolving one reference- or site-climate package.</summary>
public sealed record ClimateServiceRequest
{
    public ClimateBasis Basis { get; }
    public int? CadastralCommunityNumber { get; }
    public double? ElevationMetres { get; }
    public IReadOnlyList<SurfaceOrientation> Surfaces { get; }

    public ClimateServiceRequest(
        ClimateBasis basis,
        int? cadastralCommunityNumber,
        double? elevationMetres,
        IReadOnlyList<SurfaceOrientation>? surfaces = null)
    {
        if (elevationMetres.HasValue && !double.IsFinite(elevationMetres.Value))
            throw new ArgumentOutOfRangeException(nameof(elevationMetres));

        Basis = basis;
        CadastralCommunityNumber = cadastralCommunityNumber;
        ElevationMetres = elevationMetres;
        Surfaces = (surfaces ?? Array.Empty<SurfaceOrientation>()).ToArray();

        var duplicate = Surfaces
            .GroupBy(x => x.SurfaceId)
            .FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException(
                $"Surface identifier '{duplicate.Key}' occurs more than once.",
                nameof(surfaces));
    }
}

/// <summary>Normative climate service boundary. Implementations must be stateless and deterministic.</summary>
public interface IClimateService
{
    ClimateResult Resolve(ClimateServiceRequest request);
}
