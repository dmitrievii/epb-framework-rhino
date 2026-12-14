using IVANCALC.Eaw.Core.Model;
using IVANCALC.Epb.Core.Climate;

namespace IVANCALC.Eaw.BuildingIntegration;

public enum EawClimateTemporalResolution { Monthly, Hourly }
public enum EawClimateModeKind { AtNormative, HourlyEpw }

/// <summary>
/// Unified climate authoring contract. AT normative mode always resolves the pair required for
/// comparison: the Austrian reference climate and the physical site climate. Hourly mode keeps
/// the original EPW chronology. Reference/Site are datasets inside AT normative mode, never
/// mutually exclusive user modes.
/// </summary>
public sealed record EawClimateContextDefinition(
    EawClimateModeKind Mode,
    EawClimateTemporalResolution TemporalResolution,
    ClimateResult? ReferenceMonthlyAt2025,
    ClimateResult? SiteMonthlyAt2025,
    EpbClimateDataset? HourlyDataset,
    ClimateLocation? Site,
    int? CadastralCommunityNumber,
    double? ElevationMetres,
    string Provenance,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>Explicit physical site design temperature, not a monthly weather override.
    /// Null preserves the location catalogue value. Reference climate is never changed.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DeclaredSiteDesignTemperatureCelsius {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? DeclaredSiteDesignTemperatureSource {get;init;}
    public int NativeCount => TemporalResolution == EawClimateTemporalResolution.Monthly ? 12 : HourlyDataset?.Samples.Count ?? 0;
    public bool HasNormativeComparisonPair => Mode == EawClimateModeKind.AtNormative && ReferenceMonthlyAt2025 is not null && SiteMonthlyAt2025 is not null;

    /// <summary>
    /// Convenience alias for code that needs one physical-site monthly dataset. It must not be
    /// interpreted as a replacement for the paired reference+site normative comparison.
    /// </summary>
    public ClimateResult? MonthlyAt2025 => SiteMonthlyAt2025;
}
