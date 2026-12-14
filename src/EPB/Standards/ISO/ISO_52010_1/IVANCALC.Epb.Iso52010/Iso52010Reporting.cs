using System.Globalization;
using System.Text;

namespace IVANCALC.Epb.Iso52010;

public static class Iso52010Reporting
{
    public static string Report(Iso52010ClimateResult result)
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("EN ISO 52010-1 M1-13 External Climate");
        sb.AppendLine($"Status: {result.Status}");
        sb.AppendLine($"Dataset: {result.Station.DatasetId}");
        sb.AppendLine($"Station: {result.Station.StationName ?? "(unspecified)"}");
        sb.AppendLine($"Latitude/Longitude: {result.Station.LatitudeDeg.ToString("0.####", c)} / {result.Station.LongitudeDeg.ToString("0.####", c)} deg");
        sb.AppendLine($"Time zone: UTC{result.Station.TimeZoneHours:+0.##;-0.##;0}");
        sb.AppendLine($"Surface: beta={result.Surface.TiltFromHorizontalDeg.ToString("0.###", c)} deg, gamma={result.Surface.AzimuthFromSouthEastPositiveDeg.ToString("0.###", c)} deg (South=0, East positive)");
        sb.AppendLine($"Hourly samples: {result.Hourly.Count}");
        sb.AppendLine($"Annual unshaded irradiation: {result.AnnualTotalHemisphericalIrradiationKWhM2.ToString("0.###", c)} kWh/m2");
        sb.AppendLine($"Annual shaded irradiation: {result.AnnualShadedTotalIrradiationKWhM2.ToString("0.###", c)} kWh/m2");
        sb.AppendLine($"Source issues: {Iso52010Standard.SourceIssuePerezK}, {Iso52010Standard.SourceIssueEquationReferences}");
        foreach (var d in result.Diagnostics) sb.AppendLine($"- {d}");
        return sb.ToString().TrimEnd();
    }
}
