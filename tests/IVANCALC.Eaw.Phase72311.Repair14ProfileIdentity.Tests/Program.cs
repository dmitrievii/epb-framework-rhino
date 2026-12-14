using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failed = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else failed.Add($"FAIL {name}: {detail}");
}

var service = new At2025UsageProfileService(new At2025ClimateDataRepository());
var sourceProject = EawJson.DeserializeProject(File.ReadAllText(FindRepositoryFile("examples/minimal-project.contract-example.json")));
var nonResidential = service.List().Where(x => x.Group == UsageProfileGroup.NonResidential).Select(x => service.Resolve(x.Id)).ToArray();
Check(nonResidential.Length > 0, "non-residential profile catalogue is non-empty");
Check(nonResidential.Any(x => x.Id.Value == "HOME"), "HOME is included in non-residential regression coverage");

foreach (var source in nonResidential)
{
    var nHyg = Math.Max(0.01, source.HygienicAirChangePerHour * 0.8);
    var overrides = new UsageProfileOverrides(HygienicAirChangePerHour: nHyg);
    var original = sourceProject.UseZones.Single();
    var zone = original with
    {
        UsageProfileId = source.Id,
        ProfileOverrides = overrides,
        ConditionedGrossFloorAreaSquareMetres = 1200.0,
        ConditionedGrossVolumeCubicMetres = 4560.0,
        IsCooled = source.CoolingSetpointCelsius.HasValue
    };
    var project = sourceProject with
    {
        RegulatoryContext = sourceProject.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        Building = sourceProject.Building with
        {
            ConditionedGrossFloorAreaSquareMetres = 1200.0,
            ConditionedGrossVolumeCubicMetres = 4560.0,
            NumberOfDwellingUnits = null
        },
        UseZones = new[] { zone }
    };

    var resolved = zone.ResolveUsageProfile(service);
    Check(resolved.Id == source.Id, $"{source.Id.Value}: override resolution preserves sole source identity", $"resolved={resolved.Id.Value}");
    Check(Math.Abs(resolved.HygienicAirChangePerHour - nHyg) < 1e-12, $"{source.Id.Value}: nHyg override is applied transiently");
    Check(service.Resolve(source.Id).HygienicAirChangePerHour == source.HygienicAirChangePerHour, $"{source.Id.Value}: source library profile remains unchanged");

    var reference = H5050ReferenceDemandConventions.CreateReferenceDemandView(project).CalculationProject.UseZones.Single();
    Check(reference.UsageProfileId.Value == "WG_10_PLUS", $"{source.Id.Value}: H5050 NWG reference uses WG_10_PLUS at 1200 m²");
    Check(reference.ProfileOverrides is null, $"{source.Id.Value}: project overrides do not leak into residential analogue");
    Check(reference.ResolveUsageProfile(service).Id.Value == "WG_10_PLUS", $"{source.Id.Value}: residential analogue resolves without identity conflict");
}

if (failed.Count > 0)
{
    foreach (var f in failed) Console.Error.WriteLine(f);
    Environment.Exit(1);
}
Console.WriteLine($"PHASE 7.23.11 REPAIR14 PROFILE-ID + OVERRIDES TESTS PASS: {checks}/{checks}; profiles={nonResidential.Length}");

string FindRepositoryFile(string relativePath)
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        var candidate = Path.Combine(directory.FullName, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(candidate)) return candidate;
        directory = directory.Parent;
    }
    throw new FileNotFoundException(relativePath);
}
