using System.Text;
using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Epb.En16798;

public static class En16798Reporting
{
    public static string Report(En16798ZoneOperatingConditions result)
    {
        var b = new StringBuilder();
        b.AppendLine("EN 16798-1 — M1-6 Indoor Environmental Conditions");
        b.AppendLine($"Profile: {result.Profile.DisplayName} ({result.Profile.Id})");
        b.AppendLine($"IEQ category: {result.Category} — {En16798Tables.ExpectationLevel[result.Category]}");
        b.AppendLine($"Criterion source: {result.CriterionSource}");
        b.AppendLine($"Thermal mode: {result.ThermalMode}");
        if (result.DesignTemperature is not null)
            b.AppendLine($"Design operative T: heating >= {result.DesignTemperature.HeatingMinimumC:0.##} °C; cooling <= {(result.DesignTemperature.CoolingMaximumC?.ToString("0.##") ?? "n/a")} °C");
        if (result.HourlyTemperature is not null)
        {
            b.AppendLine($"Hourly heating range: {result.HourlyTemperature.HeatingRange.MinimumC:0.##}..{result.HourlyTemperature.HeatingRange.MaximumC:0.##} °C");
            if (result.HourlyTemperature.CoolingRange is { } c)
                b.AppendLine($"Hourly cooling range: {c.MinimumC:0.##}..{c.MaximumC:0.##} °C");
        }
        if (result.VentilationRequirement is not null)
        {
            b.AppendLine($"Required design outdoor airflow: {result.VentilationRequirement.DesignOutdoorAirflowLps:0.###} l/s");
            b.AppendLine($"Ventilation method: {result.VentilationRequirement.Method}");
            b.AppendLine("Actual airflow: NOT CALCULATED by EN 16798-1");
        }
        b.AppendLine($"Annex-C lighting power density: {(result.Profile.LightingGainWm2?.ToString("0.###") ?? "MISSING — not inferred from lux")} W/m²");
        b.AppendLine("Annex B/C status: informative defaults, not Austrian national Annex-A values.");
        b.AppendLine("AT2025/B 8110-5 route: unchanged and separate.");
        foreach (var d in result.Diagnostics) b.AppendLine("- " + d);
        return b.ToString().TrimEnd();
    }

    public static string ProfileReport(EpbOccupancyOperatingProfile profile)
    {
        return $"EN 16798-1 Annex C profile\nName: {profile.DisplayName}\nOperation: {profile.OperationStartHour:0.##}-{profile.OperationEndHour:0.##} h, {profile.DaysPerWeek:0.##} d/week\nOccupancy: {(profile.OccupancyAreaM2PerPerson?.ToString("0.###") ?? "n/a")} m²/person\nOccupant dry gain: {(profile.OccupantsDryGainWm2?.ToString("0.###") ?? "missing")} W/m²\nAppliances: {(profile.AppliancesGainWm2?.ToString("0.###") ?? "missing")} W/m²\nLighting: {(profile.LightingGainWm2?.ToString("0.###") ?? "missing")} W/m²\nMoisture: {(profile.MoistureProductionGm2h?.ToString("0.###") ?? "missing")} g/(m²h)\nCO2: {(profile.Co2ProductionLm2h?.ToString("0.###") ?? "missing")} l/(m²h)\nSource: Annex C informative default";
    }
}
