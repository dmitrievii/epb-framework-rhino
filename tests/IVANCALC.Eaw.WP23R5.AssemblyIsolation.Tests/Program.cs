// WP-23 R5: fail closed if an integration test accidentally binds duplicate monolithic types.
// Headless provenance, not a substitute for Rhino 8 native .gha/.gh qualification.
using System.Reflection;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;

int checks = 0;
void Check(bool condition, string description)
{
    checks++;
    if (!condition) throw new InvalidOperationException("WP23-R5-ASSEMBLY-001: " + description);
}

var gh = typeof(ZoneManagerComponent).Assembly;
var core = typeof(ZoneId).Assembly;
var at = typeof(H5056GeneratorKind).Assembly;
var building = typeof(BuildingModelSnapshot).Assembly;
var epb = typeof(EpbThermalBalanceHourlyResult).Assembly;

var cases = new (Type Type, string Assembly)[]
{
    (typeof(ZoneManagerComponent), "IVANCALC.Eaw.Grasshopper"),
    (typeof(ZoneId), "IVANCALC.Eaw.Core"),
    (typeof(H5056GeneratorKind), "IVANCALC.Eaw.Normative.At2025"),
    (typeof(H5056EnergyCarrier), "IVANCALC.Eaw.Normative.At2025"),
    (typeof(BuildingModelSnapshot), "IVANCALC.Eaw.BuildingCreator.Core"),
    (typeof(ZoneRecord), "IVANCALC.Eaw.BuildingCreator.Core"),
    (typeof(EpbThermalBalanceHourlyResult), "IVANCALC.Epb.Core"),
    (typeof(EpbThermalBalanceResult), "IVANCALC.Epb.Core")
};
var assemblies = new[] { gh, core, at, building, epb };
Check(assemblies.Select(a => a.GetName().Name).Distinct(StringComparer.Ordinal).Count() == assemblies.Length,
    "each physical contract assembly must have unique identity");
foreach (var (type, expectedAssembly) in cases)
{
    Check(type.Assembly.GetName().Name == expectedAssembly, type.FullName + " source assembly");
    var duplicates = assemblies.Where(a => a.GetType(type.FullName!, throwOnError: false) is not null).ToArray();
    Check(duplicates.Length == 1 && duplicates[0] == type.Assembly, type.FullName + " duplicated across loaded assemblies");
}
Check(gh.GetType(typeof(ZoneId).FullName!, false) is null,
    "GH must not recompile Core.ZoneId in modular test mode");
Check(gh.GetType(typeof(BuildingModelSnapshot).FullName!, false) is null,
    "GH must not recompile BuildingModelSnapshot in modular test mode");
Check(gh.GetType(typeof(EpbThermalBalanceHourlyResult).FullName!, false) is null,
    "GH must not recompile EPB thermal balance DTO in modular test mode");
Console.WriteLine($"WP23 R5 MODULAR ASSEMBLY ISOLATION PASS: {checks}/{checks}");
