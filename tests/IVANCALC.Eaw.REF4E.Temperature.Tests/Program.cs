using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using System.Globalization;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var root = Path.GetFullPath(args[0]);
var checks=0; var failures=0;
void Near(double actual,double expected,string context) { checks++; if (!double.IsFinite(actual) || Math.Abs(actual-expected)>1e-8) { failures++; Console.Error.WriteLine($"FAIL {context}: {actual:R} != {expected:R}"); } }
Console.WriteLine("climate,storage,explicit_override,month,required_dhw_kWh,storage_C,expected_dhw_drive_kWh,actual_dhw_drive_kWh");
foreach (var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
foreach (var store in new[]{H5056DhwStorageType.IndirectHeatPumpPost1994,H5056DhwStorageType.IndirectPost1994})
foreach (double? declared in new double?[]{null,50})
{
    var file=basis==ClimateBasis.Reference?"heating-3.json":"heating-4.json";
    var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V2",file)));
    if (!project.Location.CadastralCommunityNumber.HasValue) {
        var matches=new At2025ClimateDataRepository().FindLocationsByName(project.Location.Municipality).Where(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres && project.Location.ElevationMetres<=x.ElevationMaximumMetres).ToArray();
        if(matches.Length!=1)throw new InvalidOperationException("Ambiguous location");
        project=project with{Location=project.Location with{CadastralCommunityNumber=matches[0].CadastralCommunityNumber}};
    }
    var zone=project.UseZones.Single(); var preset=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
    var row=H5056DhwLossCatalog.Resolve(preset) with {StorageType=store, StorageHasElectricImmersionHeater=false, StorageVolumeLitres=300, StorageConnectionsInsulated=true};
    var gen=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"SYNTHETIC_GROUNDWATER",null,20) { HeatPumpSourceSinkFamily=H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,IndependentProductionGenerator=true };
    var def=new H5056HeatingDhwDefinition(zone.Id,preset,"Synthetic Table16 temperature binding") with {
        GeneratorClassification=gen, DhwTopology=new(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"TEST-HP","Synthetic shared indirect tank"),
        Overrides=new(NominalHeatingPowerKilowatts:20,HeatPumpThermodynamicQualityFactor:.4,DhwMeanTemperatureCelsius:declared), HeatingEmissionAuthoring=new(EmitterType:H5056EmitterType.RadiatorOrIndividualHeater), HeatingDistributionAuthoring=new(DesignFlowTemperatureCelsius:40,DesignReturnTemperatureCelsius:30)};
    var request=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var run=new At2025EawCalculationOrchestrator().Calculate(request);
    var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("Calculation failed: "+run.Exception);
    var temp=store==H5056DhwStorageType.IndirectHeatPumpPost1994?45d:55d;
    Near(z.DhwLosses!.StorageMeanTemperatureCelsius,temp,"Table16 actual storage");
    // Exercise the common authority independently of the preset and verify that it
    // retains explicit override precedence, absent-storage and separate-DHW boundaries.
    var defaultSet=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(preset));
    if(declared.HasValue) defaultSet=defaultSet with {DhwMeanTemperatureCelsius=declared.Value};
    var authored=def with {HeatingDistributionAuthoring=new(DesignFlowTemperatureCelsius:52,DesignReturnTemperatureCelsius:37)};
    var circuit=H5056ResolvedHeatingEquipment.Distribution(authored);
    var projected=H5056GeneratorTemperatureAuthority.ResolveHeatPumpDefaults(defaultSet,circuit,z.DhwLosses,true,declared.HasValue);
    Near(projected.HeatingFlowTemperatureCelsius,52,"Resolved design flow"); Near(projected.HeatingReturnTemperatureCelsius,37,"Resolved design return");
    Near(projected.DhwMeanTemperatureCelsius,declared??temp,"Shared installed storage temperature");
    Near(H5056GeneratorTemperatureAuthority.ResolveHeatPumpDefaults(defaultSet,circuit,z.DhwLosses,false,false).DhwMeanTemperatureCelsius,defaultSet.DhwMeanTemperatureCelsius,"Separate DHW ignored");
    Near(H5056GeneratorTemperatureAuthority.ResolveHeatPumpDefaults(defaultSet,circuit,z.DhwLosses with {StorageVolumePerSystemLitres=0},true,false).DhwMeanTemperatureCelsius,defaultSet.DhwMeanTemperatureCelsius,"Absent storage ignored");
    var constant=z.HeatingDistribution!.Months[0] with {CircuitControlMode="Constant"};
    Near(H5056GeneratorSinkDiagnostic.Selector(H5056GeneratorSinkPolicy.MonthlyGeneratorLinear,constant,20,projected.HeatingFlowTemperatureCelsius)!(0),52,"Diagnostic constant sink uses resolved design flow");
    var sink=declared??temp;
    for(int i=0;i<12;i++){
        var actual=z.Ledger.GenerationFinalEnergyElectricityDhw[i]; var heat=actual+z.Ledger.HeatPumpEnvironmentalYieldDhw[i];
        var expected=heat/(.4*(273.15+sink)/(sink-10)*.588);
        Near(actual,expected,$"{basis}/{store}/{declared}/{i+1} DHW COP");
        Console.WriteLine($"{basis},{store},{declared},{i+1},{heat:R},{temp:R},{expected:R},{actual:R}");
    }
}
Console.Error.WriteLine($"{checks-failures}/{checks} checks passed"); return failures==0?0:1;
