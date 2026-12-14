using System.Security.Cryptography;
using System.Text.Json;

namespace IVANCALC.Eaw.NormDataCompiler;

internal static class DatasetVerifier
{
    public static void Verify(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var fullDirectory = Path.GetFullPath(directory);
        var manifestPath = Path.Combine(fullDirectory, "manifest.json");
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException("Normative dataset manifest is missing.", manifestPath);

        using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var verified = 0;
        foreach (var dataset in manifest.RootElement.GetProperty("datasets").EnumerateArray())
        {
            if (!dataset.TryGetProperty("fileName", out var fileNameProperty))
                continue;
            var fileName = fileNameProperty.GetString()
                ?? throw new InvalidDataException("A manifest dataset has an empty fileName.");
            var path = Path.Combine(fullDirectory, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Manifest dataset is missing: {fileName}", path);

            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            var expected = dataset.GetProperty("sha256").GetString();
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Checksum mismatch for {fileName}: expected {expected}, actual {actual}.");

            VerifyKnownDatasetShape(fileName, path);
            verified++;
        }

        if (verified == 0)
            throw new InvalidDataException("The manifest does not contain any verifiable datasets.");
        Console.WriteLine($"Normative dataset verification PASS ({verified} datasets)");
    }

    private static void VerifyKnownDatasetShape(string fileName, string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        switch (fileName)
        {
            case "location-climate-index.json":
                Require(root.GetProperty("recordCount").GetInt32() == 7847, "Location recordCount must be 7847.");
                var locations = root.GetProperty("records");
                Require(locations.GetArrayLength() == 7847, "Location records must contain 7847 rows.");
                Require(locations.EnumerateArray().Select(x => x.GetProperty("cadastralCommunityNumber").GetInt32()).Distinct().Count() == 7847,
                    "Cadastral-community numbers must be unique.");
                break;
            case "reference-climate.json":
                RequireLength(root, "monthlyTemperatureCelsius", 12);
                RequireLength(root, "monthlyHorizontalGlobalIrradiationKWhPerSquareMetre", 12);
                Require(root.GetProperty("surfaceIrradiation").GetArrayLength() == 6, "Reference climate must contain six non-horizontal tilt tables.");
                break;
            case "temperature-regression-coefficients.json":
                VerifyTemperatureRegression(root);
                break;
            case "semi-synthetic-climate-amplitudes.json":
                VerifyAmplitudes(root);
                break;
            case "global-irradiation-regression-coefficients.json":
                VerifyIrradiationRegression(root);
                break;
            case "transposition-factors.json":
                VerifyTransposition(root);
                break;
            case "usage_profiles_b8110_5_2025.json":
                Require(root.GetProperty("profiles").GetArrayLength() == 12, "Exactly 12 usage profiles are required.");
                break;
        }
    }

    private static void VerifyTemperatureRegression(JsonElement root)
    {
        var regions = root.GetProperty("regions");
        Require(regions.GetArrayLength() == 7, "Temperature regression must contain seven climate regions.");
        foreach (var region in regions.EnumerateArray())
        {
            var bands = region.GetProperty("elevationBands");
            Require(bands.GetArrayLength() == 3, "Each temperature region must contain three elevation bands.");
            foreach (var band in bands.EnumerateArray())
            {
                RequireLength(band, "a", 12);
                RequireLength(band, "b", 12);
            }
        }
    }

    private static void VerifyAmplitudes(JsonElement root)
    {
        var regions = root.GetProperty("regions");
        Require(regions.GetArrayLength() == 7, "Climate amplitudes must contain seven regions.");
        foreach (var region in regions.EnumerateArray())
        {
            RequireLength(region, "dailyAmplitudeKelvin", 12);
            RequireLength(region, "monthlyAmplitudeKelvin", 12);
        }
    }

    private static void VerifyIrradiationRegression(JsonElement root)
    {
        var regions = root.GetProperty("regions");
        Require(regions.GetArrayLength() == 7, "Irradiation regression must contain seven regions.");
        foreach (var region in regions.EnumerateArray())
        {
            RequireLength(region, "a2", 12);
            RequireLength(region, "a1", 12);
            RequireLength(region, "a0", 12);
        }
    }

    private static void VerifyTransposition(JsonElement root)
    {
        RequireLength(root, "absoluteAzimuthDegrees", 9);
        var bands = root.GetProperty("bands");
        Require(bands.GetArrayLength() == 7, "Transposition data must contain seven altitude bands.");
        var scalarCount = 0;
        foreach (var band in bands.EnumerateArray())
        {
            var months = band.GetProperty("months");
            Require(months.GetArrayLength() == 12, "Each transposition altitude band must contain 12 months.");
            foreach (var month in months.EnumerateArray())
            {
                var tilts = month.GetProperty("tilts");
                Require(tilts.GetArrayLength() == 7, "Each transposition month must contain seven tilt rows.");
                foreach (var tilt in tilts.EnumerateArray())
                {
                    var factors = tilt.GetProperty("factorsByAbsoluteAzimuth");
                    Require(factors.GetArrayLength() == 9, "Each transposition tilt must contain nine azimuth factors.");
                    scalarCount += factors.GetArrayLength();
                }
            }
        }
        Require(scalarCount == 5292, "Transposition dataset must contain 5292 factors.");
    }

    private static void RequireLength(JsonElement parent, string propertyName, int expected)
    {
        Require(parent.GetProperty(propertyName).GetArrayLength() == expected,
            $"Property '{propertyName}' must contain {expected} values.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
