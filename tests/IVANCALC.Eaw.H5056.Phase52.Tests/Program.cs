using System.Text.Json;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var failures = new List<string>();
Run("Annex D actual/project/virtual dwelling-unit precedence", () =>
{
    var preset = H5056HeatingDhwPreset.MfhGasCombinationPost1994;
    Assert(H5056AnnexD.ResolveEquipmentMultiplicity(preset) == 36, "Fixture must discriminate equipment multiplicity 36 from dwelling count.");
    var project = new BuildingDefinition("MFH", 400.0, 1000.0, 600.0, 4, NumberOfDwellingUnits: 10);
    foreach (var actualN in new[] { 1, 2, 7, 36 })
    {
        var explicitContext = H5056AnnexD.ResolveUnitCount(preset, project, new H5056DwellingUnitContext(actualN), 400.0);
        Nearly(explicitContext.UnitCount, actualN, 0.0);
        Assert(explicitContext.EquipmentMultiplicity == 36, "Equipment multiplicity must remain topology metadata and must not replace Annex-D n.");
    }
    var projectContext = H5056AnnexD.ResolveUnitCount(preset, project, null, 400.0);
    Nearly(projectContext.UnitCount, 10.0, 0.0);
    var virtualProject = project with { NumberOfDwellingUnits = null };
    var virtualContext = H5056AnnexD.ResolveUnitCount(preset, virtualProject, null, 400.0);
    Nearly(virtualContext.UnitCount, 3.2, 1e-12);
    Nearly(H5056AnnexD.ResolveUnitCount(preset, virtualProject, null, 250.0).UnitCount, 2.0, 1e-12);
    Nearly(H5056AnnexD.ResolveUnitCount(preset, virtualProject, null, 312.5).UnitCount, 2.5, 1e-12);
    Assert(virtualContext.UnitCountBasis.Contains("125", StringComparison.Ordinal), "Virtual n provenance must expose BGF/125.");
    Throws<InvalidOperationException>(() => H5056AnnexD.ResolveUnitCount(preset, virtualProject, new H5056DwellingUnitContext(null, false), 400.0));
});

Run("B10H Annex D fixed virtual divisor and actual-system presence", () =>
{
    var preset=H5056HeatingDhwPreset.MfhGasCombinationPost1994;
    var building=new BuildingDefinition("MFH",400.0,1000.0,600.0,4);
    foreach(var a in new[]{100.0,124.999,125.001,150.0})
        Throws<InvalidOperationException>(()=>H5056AnnexD.ResolveUnitCount(preset,building,new H5056DwellingUnitContext(null,true,a),400.0));
    Nearly(H5056AnnexD.ResolveUnitCount(preset,building,new H5056DwellingUnitContext(null,true,125),400).UnitCount,3.2,1e-12);
    Nearly(H5056AnnexD.ResolveUnitCount(preset,building,new H5056DwellingUnitContext(8,true,100),400).UnitCount,8,0);
    var heat=H5056HeatingDistributionCatalog.Resolve(preset);
    foreach(var inherited in new[]{false,true})
    {
        var row=heat with {SharedTwoPipeDistribution=inherited};
        bool? flag=inherited?null:true;
        Throws<InvalidOperationException>(()=>new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:1,SharedTwoPipeDistribution:flag).Apply(row));
        Throws<InvalidOperationException>(()=>new H5056HeatingDistributionAuthoringDefinition(RiserLengthMetres:1,SharedTwoPipeDistribution:flag).Apply(row));
        Assert(new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SharedTwoPipeDistribution:flag).Apply(row).SharedTwoPipeDistribution,"shared zero lengths rejected");
    }
    Assert(!new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:1,RiserLengthMetres:1,SharedTwoPipeDistribution:false).Apply(heat).SharedTwoPipeDistribution,"actual independent pipework rejected");
    var dhw=H5056DhwLossCatalog.Resolve(preset) with {SystemUnitCount=1,GrossFloorAreaPerSystemSquareMetres=100};
    var days=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
    H5056DhwLossDiagnostics Calc(H5056DhwLossInput row)=>H5056DhwLossCalculator.Calculate(preset,row,100,80,days,24,Enumerable.Repeat(0d,12).ToArray(),20);
    var local=dhw with {DistributionAndRiserApplicable=false,DistributionLengthMetres=0,RiserLengthMetres=0};
    foreach(var bad in new[]{local with {DistributionLengthMetres=1},local with {RiserLengthMetres=1},local with {HasCirculation=true},local with {CirculationDistributionLengthMetres=1},local with {CirculationRiserLengthMetres=1},dhw with {CirculationDistributionLengthMetres=1},dhw with {CirculationRiserLengthMetres=1},dhw with {StorageVolumeLitres=1}})
        Throws<InvalidOperationException>(()=>Calc(bad));
    var absent=Calc(local);var present=Calc(dhw);
    Nearly(absent.DistributionLengthPerSystemMetres,0,0);Nearly(absent.RiserLengthPerSystemMetres,0,0);
    Assert(present.DistributionLengthPerSystemMetres>0 && present.RiserLengthPerSystemMetres>0,"default lengths must be retained for present pipes");
    Nearly(absent.BranchLengthPerSystemMetres,present.BranchLengthPerSystemMetres,0);
});

Run("Tables 25-28 distribution discriminators", () =>
{
    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(249.999, H5056PipeSection.Distribution), 20.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(250.0, H5056PipeSection.Distribution), 50.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(999.999, H5056PipeSection.Distribution), 50.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(1000.0, H5056PipeSection.Distribution), 70.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(400.0, 1, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Distribution, false), 26.7, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(400.0, 1, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Riser, false), 40.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(400.0, 1, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Branch, false), 280.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.DoubleDiameter, 20.0), 0.17, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.ThreeThirds, 20.0), 0.20, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.OneHalf, 20.0), 0.30, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.UnderPlaster, 20.0), 0.30, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.OneAndHalfDiameterPre2025, 20.0), 0.20, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.EqualDiameterPre2025, 20.0), 0.24, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.TwoThirds, 20.0), 0.30, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.OneThird, 20.0), 0.45, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.None, 20.0), 0.842, 1e-12);
    Nearly(H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.EqualDiameterPre2025, 20.0), 0.24, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution, H5056PipeInsulationRatio.DoubleDiameter, false), 1.70, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution, H5056PipeInsulationRatio.OneAndHalfDiameterPre2025, true), 1.50, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution, H5056PipeInsulationRatio.UnderPlaster, false), 1.40, 1e-12);
    var qBeh = H5056NormativeEquationKernel.Eq67ConditionedHeatingPipeEquivalentPower(30.0, 10.0, 0.20, 1.50, 20.0, 0.20, 1.25, 15.0, 0.30, 1.07);
    var qU = H5056NormativeEquationKernel.Eq68UnconditionedHeatingPipeEquivalentPower(30.0, 10.0, 0.20, 1.50, 20.0, 0.20, 1.25);
    Nearly(H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(qBeh, qU, 31.0, 24.0), (qBeh + qU) * 31.0 * 24.0 / 1000.0, 1e-12);
});

Run("Eq.71 Tables 29-34 independent storage discriminator", () =>
{
    var volume = H5056HeatingStorageCatalog.DefaultVolumeLitres(H5056HeatingStorageSizingRoute.OtherHeatingSystem, 8.0);
    Nearly(volume, 200.0, 1e-12);
    var qb = H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(H5056HeatingStorageAgeClass.From1994, volume);
    Nearly(qb, 2.581383018504683, 1e-12);
    var qAt = H5056HeatingStorageCatalog.BaseConnectionLossWattsPerKelvin(true);
    Nearly(qAt, 0.66, 1e-12);
    var independent = (qb / (24.0 * 45.0) + qAt / 1000.0) * (35.0 - 20.0) * 31.0 * 24.0;
    Nearly(independent, 34.039891191215055, 1e-12);
    var productionKernel = H5056NormativeEquationKernel.Eq71MonthlyHeatingStorageLoss(qb, qAt, H5056NormativeEquationKernel.Eq72HeatingStorageTemperatureDifference(35.0, 20.0), 31.0);
    Nearly(productionKernel, independent, 1e-12);
    var withoutConnections = H5056NormativeEquationKernel.Eq71MonthlyHeatingStorageLoss(qb, 0.0, 15.0, 31.0);
    Assert(Math.Abs(productionKernel - withoutConnections) > 7.0, "Eq.71 connection term must be numerically discriminating.");
    Nearly(H5056HeatingStorageCatalog.DefaultVolumeLitres(H5056HeatingStorageSizingRoute.ManuallyFedSolidFuelHeating, 8.0), 480.0, 1e-12);
    Nearly(H5056HeatingStorageCatalog.BaseConnectionLossWattsPerKelvin(false), 1.32, 1e-12);
    Nearly(H5056HeatingStorageCatalog.ElectricImmersionConnectionLossWattsPerKelvin(true), 0.06, 1e-12);
    Nearly(H5056HeatingStorageCatalog.SolarRegisterConnectionLossWattsPerKelvin(true), 0.28, 1e-12);
    var unresolved = new H5056HeatingStorageInput(H5056HeatingStorageAgeClass.From1994, H5056HeatingStorageSizingRoute.OtherHeatingSystem, H5056HeatingStorageTemperatureRoute.CombinedDhwHeatingHigherTemperatureUnresolved, H5056PipeLocation.Conditioned, true, false, true, false, true, null, null, true, "test");
    Throws<InvalidOperationException>(() => H5056HeatingStorageCatalog.OperatingTemperatureCelsius(unresolved, 35.0));
});

Run("Physical authored distribution/storage contracts", () =>
{
    var source = H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler);
    var authored = new H5056HeatingDistributionAuthoringDefinition(
        DistributionLocation: H5056PipeLocation.Unconditioned,
        DistributionInsulation: H5056PipeInsulationRatio.DoubleDiameter,
        DistributionFittingsInsulated: true,
        DistributionLengthMetres: 12.5,
        SourceId: "phase52-test").Validate();
    var merged = authored.Apply(source);
    Assert(merged.DistributionLocation == H5056PipeLocation.Unconditioned && merged.DistributionInsulation == H5056PipeInsulationRatio.DoubleDiameter && merged.DistributionFittingsInsulated, "Authored physical distribution state did not reach the typed row.");
    Nearly(authored.DistributionLengthMetres!.Value, 12.5, 0.0);
    var storage = new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres: 200.0, Location: H5056PipeLocation.Conditioned, ConnectionsInsulated: true, ExplicitMeanStorageTemperatureCelsius: 35.0, SourceId: "phase52-test").Validate();
    Assert(H5056HeatingStorageCatalog.TryResolve(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler, storage, out var mergedStorage), "Expected Table-47 storage source row.");
    Nearly(mergedStorage.ExplicitVolumeLitres!.Value, 200.0, 0.0);
    Nearly(H5056HeatingStorageCatalog.OperatingTemperatureCelsius(mergedStorage, 30.0), 35.0, 0.0);
});

Run("Grasshopper physical contract removes declared-loss bypass", () =>
{
    var contractPath = Find("specification/phase4/grasshopper_component_contract_v1.json");
    var text = File.ReadAllText(contractPath);
    Assert(!text.Contains("Declared Loss Override", StringComparison.OrdinalIgnoreCase), "Canonical GH component contract still exposes a declared-loss bypass.");
    using var doc = JsonDocument.Parse(text);
    var components = doc.RootElement.GetProperty("components").EnumerateArray().ToArray();
    var dist = components.Single(x => x.GetProperty("contractId").GetString() == "eaw.system.advanced.heating-distribution");
    var distInput = dist.GetProperty("inputs").EnumerateArray().Single(x => x.GetProperty("slot").GetInt32() == 4);
    Assert(distInput.GetProperty("name").GetString() == "Fittings Insulated" && distInput.GetProperty("dataType").GetString() == "Boolean", "Heating-distribution GH slot 4 is not physical fittings insulation.");
    var store = components.Single(x => x.GetProperty("contractId").GetString() == "eaw.system.advanced.heating-storage");
    var storeInput = store.GetProperty("inputs").EnumerateArray().Single(x => x.GetProperty("slot").GetInt32() == 3);
    Assert(storeInput.GetProperty("name").GetString() == "Connections Insulated" && storeInput.GetProperty("dataType").GetString() == "Boolean", "Heating-storage GH slot 3 is not physical connection insulation.");
});

if (failures.Count != 0)
{
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine("PHASE 5.2 H5056 BASE CHAIN / STORAGE / DISTRIBUTION TESTS PASS");
return 0;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures.Add("FAIL " + name + ": " + ex.Message); }
}
void Nearly(double actual, double expected, double tolerance)
{
    if (Math.Abs(actual - expected) > tolerance) throw new Exception($"expected {expected:R}, got {actual:R}");
}
void Throws<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    catch (Exception ex) { throw new Exception($"expected {typeof(TException).Name}, got {ex.GetType().Name}"); }
    throw new Exception($"expected {typeof(TException).Name}, but no exception was thrown");
}
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
string Find(string relative)
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        var p = Path.Combine(d.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(p)) return p;
        d = d.Parent;
    }
    throw new FileNotFoundException(relative);
}
