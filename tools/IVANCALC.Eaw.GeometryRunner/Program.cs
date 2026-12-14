using System.Text.Json;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Serialization;

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.GeometryRunner <project.json> [result.json]");
    return 2;
}

try
{
    var project = EawJson.DeserializeProject(File.ReadAllText(args[0]));
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var calculation = new B8110GeometryCalculator().Calculate(prepared);
    var json = JsonSerializer.Serialize(calculation, EawJson.CreateOptions());

    if (args.Length == 2)
        File.WriteAllText(args[1], json);
    else
        Console.WriteLine(json);

    return calculation.IsCalculated ? 0 : 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.ToString());
    return 3;
}
