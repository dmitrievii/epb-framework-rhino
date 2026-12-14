using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Serialization;

if (args.Length < 1)
{
    PrintUsage();
    return 2;
}

try
{
    var input = args[0];
    string? output = null;
    var bridgeMethod = ThermalBridgeCalculationMethod.ExplicitValues;
    var negativePolicy = NegativeLinearThermalBridgePolicy.PreserveSignedValues;

    for (var i = 1; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--output" when i + 1 < args.Length:
                output = args[++i];
                break;
            case "--thermal-bridges" when i + 1 < args.Length:
                bridgeMethod = args[++i].ToLowerInvariant() switch
                {
                    "explicit" => ThermalBridgeCalculationMethod.ExplicitValues,
                    "temporary-default" => ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
                    "catalogue-default" => ThermalBridgeCalculationMethod.CataloguePercentageDefault,
                    _ => throw new ArgumentException("Unknown thermal-bridge method."),
                };
                break;
            case "--exclude-negative-psi":
                negativePolicy = NegativeLinearThermalBridgePolicy.ExcludeNegativeValues;
                break;
            default:
                throw new ArgumentException($"Unknown argument '{args[i]}'.");
        }
    }

    var project = EawJson.DeserializeProject(File.ReadAllText(input));
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var geometryCalculation = new B8110GeometryCalculator().Calculate(prepared);
    if (!geometryCalculation.IsCalculated || geometryCalculation.Result is null)
    {
        var geometryJson = JsonSerializer.Serialize(geometryCalculation, EawJson.CreateOptions());
        if (output is null) Console.WriteLine(geometryJson); else File.WriteAllText(output, geometryJson);
        return 1;
    }

    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
        bridgeMethod,
        negativePolicy);
    var calculation = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometryCalculation.Result, options);
    var json = JsonSerializer.Serialize(calculation, EawJson.CreateOptions());
    if (output is null) Console.WriteLine(json); else File.WriteAllText(output, json);
    return calculation.IsCalculated ? 0 : 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.ToString());
    return 3;
}

static void PrintUsage()
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.TransmissionRunner <project.json> [--output result.json] [--thermal-bridges explicit|temporary-default|catalogue-default] [--exclude-negative-psi]");
}
