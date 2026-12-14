using System.Globalization;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52010;

/// <summary>
/// EPW file adapter for the generic climate contract. EPW is a physical/source format, not a normative ISO 15927-4 compliance claim.
/// </summary>
public sealed class Iso52010EpwProvider : IEpbClimateProvider
{
    public EpbClimateDataset Load(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) throw new ArgumentException("EPW source path is required.", nameof(source));
        var lines = File.ReadAllLines(source);
        if (lines.Length < 9) throw new InvalidDataException("EPW file has no data rows.");
        var location = SplitCsv(lines[0]);
        if (location.Length < 10 || !string.Equals(location[0], "LOCATION", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("EPW LOCATION header is missing or invalid.");

        var stationName = location[1];
        var latitude = Parse(location[6], "latitude");
        var longitude = Parse(location[7], "longitude");
        var timeZone = Parse(location[8], "time zone");
        var elevation = Parse(location[9], "elevation");
        var samples = new List<EpbWeatherSample>(Math.Max(0, lines.Length - 8));
        var leapDay = false;

        for (var i = 8; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var v = SplitCsv(lines[i]);
            if (v.Length < 22) throw new InvalidDataException($"EPW row {i + 1} has fewer than 22 fields.");
            var year = ParseInt(v[0], "year");
            var month = ParseInt(v[1], "month");
            var day = ParseInt(v[2], "day");
            var hour = ParseInt(v[3], "hour");
            if (hour < 1 || hour > 24) throw new InvalidDataException($"EPW row {i + 1} hour must be 1..24.");
            if (month == 2 && day == 29) leapDay = true;
            var localEnd = new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.FromHours(timeZone)).AddHours(hour);
            var dayOfYear = new DateTime(year, month, day).DayOfYear;
            var dryBulb = Parse(v[6], "dry bulb");
            if (Math.Abs(dryBulb - 99.9) < 1e-6) throw new InvalidDataException($"EPW row {i + 1} has missing dry-bulb temperature.");

            samples.Add(new EpbWeatherSample(
                localEnd,
                dryBulb,
                ParseOptional(v[8], 999d, 0.01),
                ParseOptional(v[13], 9999d),
                ParseOptional(v[14], 9999d),
                ParseOptional(v[15], 9999d),
                ParseOptional(v[21], 999d),
                ParseOptional(v[20], 999d),
                ParseOptional(v[12], 9999d),
                null,
                dayOfYear,
                hour,
                null) {AtmosphericPressurePa=ParseOptional(v[9],999999d)});
        }

        if (samples.Count == 0) throw new InvalidDataException("EPW contains no usable hourly rows.");
        var firstDay = samples.Min(s => s.DayOfYear ?? s.Timestamp.DayOfYear);
        var lastDay = samples.Max(s => s.DayOfYear ?? s.Timestamp.DayOfYear);
        var metadata = new EpbWeatherDatasetMetadata(
            Path.GetFileName(source), stationName, EpbWeatherSourceKind.EpwExternal, EpbClimateDataConstructionKind.Unknown,
            timeZone, firstDay, lastDay, null, EpbDaylightSavingTreatment.Unknown, leapDay,
            EpbWeatherTimestampMeaning.HourNumberEnd,
            "External hourly EPW dataset; application range must be established by the project/user.",
            source,
            "Parsed as EPW. No automatic ISO 15927-4 compliance claim is made.");
        var provenance = new EpbSourceReference("EPW_EXTERNAL", null, EvidenceStatus: EpbSourceEvidenceStatus.ExternalMeasuredData, Note: source);
        return new EpbClimateDataset(Path.GetFileNameWithoutExtension(source), "EPW_EXTERNAL", latitude, longitude, elevation, samples, provenance, metadata);
    }

    private static string[] SplitCsv(string line)
    {
        // EPW fields do not normally contain quoted commas; support quoted fields nevertheless.
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"') { quoted = !quoted; continue; }
            if (ch == ',' && !quoted) { result.Add(current.ToString().Trim()); current.Clear(); }
            else current.Append(ch);
        }
        result.Add(current.ToString().Trim());
        return result.ToArray();
    }

    private static double Parse(string value, string field) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : throw new InvalidDataException($"Invalid EPW {field}: '{value}'.");

    private static int ParseInt(string value, string field) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ? x : throw new InvalidDataException($"Invalid EPW {field}: '{value}'.");

    private static double? ParseOptional(string value, double missingSentinel, double scale = 1d)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) return null;
        if (Math.Abs(x - missingSentinel) < 1e-9 || x >= missingSentinel) return null;
        return x * scale;
    }
}
