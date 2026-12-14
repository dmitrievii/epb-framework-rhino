using System.Reflection;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime.Identity;
using IVANCALC.Eaw.Grasshopper.Runtime.National;
using IVANCALC.Eaw.Grasshopper.Runtime.Coupling;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var passes = 0;
void Assert(bool result, string label)
{
    if (!result) throw new InvalidOperationException("WP23-R4B-FAIL: " + label);
    passes++;
    Console.WriteLine("PASS " + label);
}
void CompatiblePublicSurface(Type legacy, Type canonical)
{
    var binding = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
    var oldMethods = legacy.GetMethods(binding).OrderBy(x => x.Name).ToArray();
    var newMethods = canonical.GetMethods(binding).OrderBy(x => x.Name).ToArray();
    Assert(oldMethods.Length == newMethods.Length, legacy.Name + "-method-count");
    foreach (var original in oldMethods)
    {
        var signature = original.GetParameters().Select(x => x.ParameterType).ToArray();
        var target = canonical.GetMethod(original.Name, binding, null, signature, null);
        Assert(target is not null, legacy.Name + "-method-" + original.Name);
        Assert(original.ReturnType == target!.ReturnType, legacy.Name + "-return-" + original.Name);
        var op = original.GetParameters();
        var np = target.GetParameters();
        Assert(op.Zip(np).All(pair => pair.First.Name == pair.Second.Name &&
            pair.First.IsOptional == pair.Second.IsOptional &&
            Equals(pair.First.DefaultValue, pair.Second.DefaultValue)), legacy.Name + "-parameters-" + original.Name);
    }
    var oldConstants = legacy.GetFields(binding).Where(x => x.IsLiteral).ToArray();
    foreach (var field in oldConstants)
    {
        var mapped = canonical.GetField(field.Name, binding);
        Assert(mapped is not null && mapped.IsLiteral &&
            Equals(mapped.GetRawConstantValue(), field.GetRawConstantValue()), legacy.Name + "-constant-" + field.Name);
    }
}
(Type legacy, Type canonical)[] families =
{
    (typeof(SystemSetIdentityFacade), typeof(SystemSetIdentity)),
    (typeof(StorageIdentity), typeof(PhysicalStorageIdentity)),
    (typeof(HeatGenerationCapacityResolver), typeof(GeneratorCapacityEnvelopeResolver)),
    (typeof(UniversalMonthlyAllocationRuntime), typeof(H5056HeatingEnergyAllocator)),
    (typeof(En15316Part48NativeHourlyRuntime), typeof(En15316Part48HourlyGenerationAdapter))
};
foreach (var (legacy, canonical) in families)
{
    CompatiblePublicSurface(legacy, canonical);
    Assert(canonical.Namespace != legacy.Namespace && canonical.Namespace!.StartsWith(
        "IVANCALC.Eaw.Grasshopper.Runtime.", StringComparison.Ordinal), legacy.Name + "-domain-namespace");
}
Assert(SystemSetIdentityFacade.Default == SystemSetIdentity.Default, "system-set-default-preserved");
Assert(SystemSetIdentityFacade.SerializationVersion == SystemSetIdentity.SerializationVersion,
    "system-set-persistence-version-preserved");
foreach (string name in new[] { "Default", "Heating", "Cooling", "München", "Äußeres Gebäude", "Core/Plant" })
{
    Assert(SystemSetIdentityFacade.FromLegacyName(name) == SystemSetIdentity.FromLegacyName(name),
        "legacy-id-bitwise-" + name);
    Assert(SystemSetIdentityFacade.FromSerialized(null, name) == SystemSetIdentity.FromSerialized(null, name),
        "serialized-fallback-" + name);
}
Assert(StorageIdentity.GetOrCreate("S1", "STORAGE_TEST") ==
    PhysicalStorageIdentity.GetOrCreate("S1", "STORAGE_TEST"), "storage-existing-id-identity");
Assert(StorageIdentity.CreateNew().StartsWith("STORAGE_", StringComparison.Ordinal) &&
    PhysicalStorageIdentity.CreateNew().StartsWith("STORAGE_", StringComparison.Ordinal),
    "storage-generated-id-format");

void SameException(Action oldAction, Action newAction, string label)
{
    Exception? Capture(Action f)
    {
        try { f(); return null; }
        catch (Exception ex) { return ex; }
    }
    var oldError = Capture(oldAction);
    var newError = Capture(newAction);
    Assert(oldError is not null && newError is not null &&
        oldError.GetType() == newError.GetType() &&
        oldError.Message == newError.Message, label);
}
SameException(() => SystemSetIdentityFacade.FromLegacyName(""),
    () => SystemSetIdentity.FromLegacyName(""), "system-set-empty-fail-closed");
SameException(() => StorageIdentity.Validate("bad/id"),
    () => PhysicalStorageIdentity.Validate("bad/id"), "storage-malformed-fail-closed");
SameException(() => En15316Part48NativeHourlyRuntime.FromCalculate(null!, null!),
    () => En15316Part48HourlyGenerationAdapter.FromCalculate(null!, null!), "en48-null-fail-closed");

var generator = new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric,
    H5056EnergyCarrier.Electricity, 15, false, "ELEC", null, null, null,
    null, null, null, null, null, new H5056SystemOverrides(), true, "WP23-R4B")
{
    MaximumAvailableThermalPowerKilowatts = 16,
    AbsoluteThermalPowerLimitKilowatts = 17
};
Assert(HeatGenerationCapacityResolver.Resolve(generator) ==
    GeneratorCapacityEnvelopeResolver.Resolve(generator), "capacity-envelope-value-parity");
SameException(() => HeatGenerationCapacityResolver.Resolve(generator with { RatedPowerKilowatts = -1 }),
    () => GeneratorCapacityEnvelopeResolver.Resolve(generator with { RatedPowerKilowatts = -1 }),
    "capacity-envelope-reject-negative-rated");
var plant = UniversalGenerationRuntime.Resolve(generator);
var heatingDays = new Dictionary<int, double> { [1] = 31 };
var allocationOld = UniversalMonthlyAllocationRuntime.AllocateH5056HeatingOnly(
    plant, 150.25, heatingDays, 20);
var allocationNew = H5056HeatingEnergyAllocator.AllocateH5056HeatingOnly(
    plant, 150.25, heatingDays, 20);
Assert(allocationOld == allocationNew, "h5056-monovalent-parity");
SameException(() => UniversalMonthlyAllocationRuntime.AllocateH5056HeatingOnly(
    plant, -1, heatingDays, 20),
    () => H5056HeatingEnergyAllocator.AllocateH5056HeatingOnly(plant, -1, heatingDays, 20),
    "h5056-negative-load-fail-closed");
// Public contracts must remain in their historical namespaces; changing these would break clients.
Assert(typeof(EawMonthlyGenerationAllocation).FullName ==
    "IVANCALC.Eaw.Grasshopper.Runtime.EawMonthlyGenerationAllocation", "monthly-dto-type-identity");
Assert(typeof(EawGenerationCapacityEnvelope).FullName ==
    "IVANCALC.Eaw.Grasshopper.Runtime.EawGenerationCapacityEnvelope", "capacity-dto-type-identity");
Console.WriteLine($"WP-23 R4 Batch B executable compatibility PASS {passes}/{passes}");
