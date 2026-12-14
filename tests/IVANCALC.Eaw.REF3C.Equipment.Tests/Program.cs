using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using System.Globalization;

// Synthetic equipment overrides on the existing EFH archetype, not normative targets.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var root = Path.GetFullPath(args[0]);
var checks = 0;
var failures = 0;
void Check(bool ok) { checks++; if (!ok) failures++; }
Console.WriteLine("preset,climate,variant,expected_pump_kW,actual_pump_kW,annual_pump_kWh,annual_eq22_recovery_kWh,monthly_checks_passed");
foreach (var preset in new[] { H5056HeatingDhwPreset.EfhPelletLowTemperature70_55, H5056HeatingDhwPreset.EfhGasCombination70_55 })
foreach (var basis in new[] { ClimateBasis.Reference, ClimateBasis.Site })
{
    var file = basis == ClimateBasis.Reference ? "heating-3.json" : "heating-4.json";
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1",file)));
    if (!project.Location.CadastralCommunityNumber.HasValue)
    {
        var matches = new At2025ClimateDataRepository().FindLocationsByName(project.Location.Municipality)
            .Where(x => project.Location.ElevationMetres >= x.ElevationMinimumMetres && project.Location.ElevationMetres <= x.ElevationMaximumMetres).ToArray();
        if (matches.Length != 1) throw new InvalidOperationException("Ambiguous location");
        project = project with { Location = project.Location with { CadastralCommunityNumber = matches[0].CadastralCommunityNumber } };
    }
    var zone = project.UseZones.Single();
    var bf = 0.8 * zone.ConditionedGrossFloorAreaSquareMetres;
    foreach (var (label, flow, ret, emitter, expected) in new (string, double?, double?, H5056EmitterType?, double)[] {
        
        
        ("radiator_40_30",40,30,H5056EmitterType.RadiatorOrIndividualHeater,(45 + .110*bf)/1000),
        ("surface_40_30",40,30,H5056EmitterType.SurfaceHeating,(80 + .195*bf)/1000) })
    {
        var definition = new H5056HeatingDhwDefinition(zone.Id,preset,"Synthetic distribution ownership test");
        if (flow.HasValue) definition = definition with {
            HeatingDistributionAuthoring = new(DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55),
            Overrides = new(HeatingFlowTemperatureCelsius:flow,HeatingReturnTemperatureCelsius:ret),
            HeatingEmissionAuthoring = new(EmitterType:emitter) };
        var resolved = H5056ResolvedHeatingEquipment.Distribution(definition);
        Check(resolved.DesignFlowTemperatureCelsius==flow && resolved.DesignReturnTemperatureCelsius==ret && resolved.EmitterType==emitter);
        var pipe=H5056ResolvedHeatingEquipment.ResolvePipe(definition,resolved,bf,zone.ConditionedGrossFloorAreaSquareMetres,1,H5056PipeSection.Branch);
        Check(Math.Abs(pipe.LengthMetres-H5056HeatingDistributionCatalog.DefaultLengthMetres(bf,1,emitter!.Value,H5056PipeSection.Branch,resolved.SharedTwoPipeDistribution))<1e-10);
        var explicitDef=definition with {HeatingDistributionAuthoring=definition.HeatingDistributionAuthoring! with {BranchLengthMetres=17}};
        var authoredPipe=H5056ResolvedHeatingEquipment.ResolvePipe(explicitDef,resolved,bf,zone.ConditionedGrossFloorAreaSquareMetres,1,H5056PipeSection.Branch);
        Check(authoredPipe.ExplicitLength && authoredPipe.LengthMetres==17 && Math.Abs(authoredPipe.UaWattsPerKelvin-17*authoredPipe.LinearConductanceWattsPerMetreKelvin*authoredPipe.EquivalentLengthFactor)<1e-10);
        var request = new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),
            EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{definition},
            EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
        var run = new At2025EawCalculationOrchestrator().Calculate(request);
        var z = run.H5056HeatingDhw?.Zones.SingleOrDefault() ?? throw new InvalidOperationException("Calculation failed: "+run.Exception);
        var aux = z.AuxiliaryEnergy ?? throw new InvalidOperationException("Auxiliary receipt missing");
        var startFailures = failures;
        foreach (var m in aux.Months) {
            Check(Math.Abs(m.HeatingPumpPowerKilowatts-expected)<1e-10);
            Check(Math.Abs(m.HeatingHydronicDistributionAuxiliaryKilowattHours-expected*m.HeatingRuntimeHours)<1e-8);
            Check(Math.Abs(m.HeatingPumpRecoveredHeatKilowattHours-.5*(m.HeatingHydronicDistributionAuxiliaryKilowattHours+m.HeatingStorageAuxiliaryKilowattHours))<1e-8);
        }
        Console.WriteLine($"{preset},{basis},{label},{expected:R},{aux.Months[0].HeatingPumpPowerKilowatts:R},{aux.HeatingHydronicDistributionAuxiliary.AnnualSum:R},{aux.HeatingPumpRecoveredHeat.AnnualSum:R},{failures==startFailures}");
    }
}
Console.Error.WriteLine($"{checks-failures}/{checks} checks passed; {failures} failed");
return failures == 0 ? 0 : 1;
