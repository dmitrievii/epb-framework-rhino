using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.NormDataCompiler.LegacyBiff8;

namespace IVANCALC.Eaw.NormDataCompiler;

internal static class LocationClimateCompiler
{
    private const string WorkbookPassword = "VelvetSweatshop";
    private static readonly string[] FederalStateWorksheets = { "B", "K", "N", "O", "S", "ST", "T", "V", "W" };
    private const int ExpectedLocationCount = 7847;
    private const string PasswordPolicy = "The issued OIB workbooks use the standard read-only workbook password handled only by the build-time compiler.";

    public static void Compile(string natPath, string natT13Path, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(natPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(natT13Path);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        natPath = Path.GetFullPath(natPath);
        natT13Path = Path.GetFullPath(natT13Path);
        if (!File.Exists(natPath)) throw new FileNotFoundException("NAT workbook is missing.", natPath);
        if (!File.Exists(natT13Path)) throw new FileNotFoundException("NAT-T13 workbook is missing.", natT13Path);

        var nat = ReadAllFederalStates(natPath);
        var t13Rows = ReadAllFederalStates(natT13Path);
        if (nat.Count != ExpectedLocationCount || t13Rows.Count != ExpectedLocationCount)
            throw new InvalidDataException($"Expected {ExpectedLocationCount} cadastral-community rows in each workbook.");
        var t13 = t13Rows.ToDictionary(x => x.Number);

        var records = nat.Select((x,index) =>
        {
            if (!t13.TryGetValue(x.Number, out var y))
                throw new InvalidDataException($"NAT-T13 row is missing for cadastral-community number {x.Number}.");
            if (x.Name != y.Name || x.FederalState != y.FederalState ||
                x.ElevationMinimum != y.ElevationMinimum || x.ElevationMaximum != y.ElevationMaximum ||
                x.ClimateRegion != y.ClimateRegion)
                throw new InvalidDataException($"NAT/NAT-T13 join mismatch at cadastral-community number {x.Number}.");
            return new
            {
                sequence = index + 1,
                cadastralCommunityNumber = x.Number,
                name = x.Name,
                federalStateCode = x.FederalState,
                elevationMinimumMetres = x.ElevationMinimum,
                elevationMaximumMetres = x.ElevationMaximum,
                climateRegionCode = x.ClimateRegion,
                normalOutdoorTemperatureAtMinimumElevationCelsius = x.Value,
                summerOutdoorTemperatureAtMinimumElevationCelsius = y.Value,
            };
        }).ToArray();

        if (records.Select(x => x.cadastralCommunityNumber).Distinct().Count() != records.Length)
            throw new InvalidDataException("Cadastral-community numbers are not unique across the nine federal-state worksheets.");

        var stateCounts = records.GroupBy(x => x.federalStateCode).ToDictionary(x => x.Key, x => x.Count());
        var expectedStateCounts = new Dictionary<string,int>(StringComparer.Ordinal)
        {
            ["B"] = 328, ["K"] = 746, ["N"] = 3040, ["O"] = 1213, ["S"] = 381,
            ["ST"] = 1593, ["T"] = 350, ["V"] = 107, ["W"] = 89,
        };
        foreach (var expected in expectedStateCounts)
            if (!stateCounts.TryGetValue(expected.Key, out var actual) || actual != expected.Value)
                throw new InvalidDataException($"Federal-state worksheet {expected.Key} produced {actual} rows; expected {expected.Value}.");

        var model = new
        {
            schemaVersion = "1.1.0",
            datasetId = "OIB_LOCATION_CLIMATE_INDEX_NAT_AND_T13",
            source = new
            {
                nat = new { fileName = Path.GetFileName(natPath), sha256 = Sha256(natPath), worksheets = FederalStateWorksheets },
                natT13 = new { fileName = Path.GetFileName(natT13Path), sha256 = Sha256(natT13Path), worksheets = FederalStateWorksheets },
                legacyWorkbookPasswordPolicy = PasswordPolicy,
                extractionStrategy = "Direct read of all nine federal-state worksheets; compact MULRK cell records are decoded. The selection-dependent XXX worksheet is intentionally excluded.",
            },
            recordCount = records.Length,
            records,
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        options.Converters.Add(new CanonicalDoubleConverter());
        var json = JsonSerializer.Serialize(model, options).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        File.WriteAllText(outputPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Console.WriteLine($"Location dataset SHA-256: {Sha256(outputPath)}");
    }

    private static List<LocationSourceRow> ReadAllFederalStates(string path)
    {
        var rows = new List<LocationSourceRow>();
        foreach (var worksheet in FederalStateWorksheets)
            rows.AddRange(Biff8LocationWorkbookReader.ReadFederalStateSheet(path, worksheet, WorkbookPassword));
        return rows;
    }

    private static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    private sealed class CanonicalDoubleConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDouble();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            if (!double.IsFinite(value)) throw new JsonException("Canonical normative data cannot contain non-finite doubles.");
            var text = value.ToString("R", CultureInfo.InvariantCulture);
            if (!text.Contains(".", StringComparison.Ordinal) && !text.Contains("E", StringComparison.OrdinalIgnoreCase)) text += ".0";
            writer.WriteRawValue(text, skipInputValidation: true);
        }
    }
}
