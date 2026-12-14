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
var checks=0;
void Near(double actual,double expected,string context) { checks++; if (!double.IsFinite(actual) || Math.Abs(actual-expected)>1e-8) throw new InvalidOperationException($"{context}: {actual:R} != {expected:R}"); }
Console.WriteLine("climate,emitter,month,required_heat_kWh,sink_C,expected_drive_kWh,actual_drive_kWh");
foreach (var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
foreach (var (emitter,part) in new[]{(H5056EmitterType.RadiatorOrIndividualHeater,.588),(H5056EmitterType.SurfaceHeating,.974)})
{
    var file=basis==ClimateBasis.Reference?"heating-3.json":"heating-4.json";
    var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V2",file)));
    if (!project.Location.CadastralCommunityNumber.HasValue) {
        var matches=new At2025ClimateDataRepository().FindLocationsByName(project.Location.Municipality).Where(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres && project.Location.ElevationMetres<=x.ElevationMaximumMetres).ToArray();
        if(matches.Length!=1)throw new InvalidOperationException("Ambiguous location");
        project=project with{Location=project.Location with{CadastralCommunityNumber=matches[0].CadastralCommunityNumber}};
    }
    var zone=project.UseZones.Single();
    var def=new H5056HeatingDhwDefinition(zone.Id,H5056HeatingDhwPreset.EfhGroundwaterHeatPump,"Synthetic authored emission discriminator") with {
        Overrides=new(NominalHeatingPowerKilowatts:12), HeatingEmissionAuthoring=new(EmitterType:emitter), HeatingDistributionAuthoring=new(DesignFlowTemperatureCelsius:40,DesignReturnTemperatureCelsius:30)};
    var request=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var run=new At2025EawCalculationOrchestrator().Calculate(request);
    var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("Calculation failed: "+run.Exception);
    for(int i=0;i<12;i++){
        var heat=z.RequiredHeatingGeneratorInletKilowattHours![i]; var sink=z.HeatingDistribution!.Months[i].FlowTemperatureCelsius!.Value;
        var e=heat/(.4*(273.15+sink)/(sink-10)*part); var actual=z.Ledger.GenerationFinalEnergyElectricityHeating[i];
        Near(actual,e,"Low-load monthly COP"); Near(actual+z.Ledger.HeatPumpEnvironmentalYieldHeating[i],heat,"First law");
        Console.WriteLine($"{basis},{emitter},{i+1},{heat:R},{sink:R},{e:R},{actual:R}");
    }
}
Console.Error.WriteLine($"{checks}/{checks} end-to-end checks passed");
