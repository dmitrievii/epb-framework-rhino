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
if(args.Length>1){
    int conflicts=0; int rows=0;
    foreach(var line in File.ReadLines(args[1]).Skip(1)){
        var c=line.Split(','); double D(int i)=>double.Parse(c[i],CultureInfo.InvariantCulture);
        var label=$"{c[0]}/{c[1]}/{c[2]}"; rows++;
        var installed=H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(D(3),D(4));
        Near(installed,D(10),label+" cached circulation");
        Near(H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(D(6),D(7),D(8),D(9),0,0,D(10),D(11)),D(12),label+" cached Eq38");
        if(D(5)==1)Near(installed,D(10),label+" declared circulation");
        else if(Math.Abs(D(10))>1e-8)conflicts++;
    }
    Console.WriteLine($"Cached monthly rows {rows}; inconsistent declared circulation rows {conflicts}");
    Near(rows,144,"expected cached rows");Near(conflicts,12,"expected stale-cache contradictions");
    Console.WriteLine($"{checks-failures}/{checks} checks passed");return failures==0?0:1;
}
Console.WriteLine("basis,circulation,store,month,expected_circ,actual_circ,expected_charge,actual_charge,expected_circ_credit,actual_circ_credit,expected_potential,actual_potential");
int[] days={31,28,31,30,31,30,31,31,30,31,30,31};
foreach (var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
foreach (var circ in new[]{false,true})
foreach (var store in new[]{H5056DhwStorageType.IndirectHeatPumpPost1994,H5056DhwStorageType.IndirectPost1994})
{
    var file=basis==ClimateBasis.Reference?"heating-3.json":"heating-4.json";
    var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V2",file)));
    if (!project.Location.CadastralCommunityNumber.HasValue) {
        var matches=new At2025ClimateDataRepository().FindLocationsByName(project.Location.Municipality).Where(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres && project.Location.ElevationMetres<=x.ElevationMaximumMetres).ToArray();
        if(matches.Length!=1)throw new InvalidOperationException("Ambiguous location");
        project=project with{Location=project.Location with{CadastralCommunityNumber=matches[0].CadastralCommunityNumber}};
    }
    var zone=project.UseZones.Single(); var preset=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
    var row=H5056DhwLossCatalog.Resolve(preset) with {StorageType=store, StorageHasElectricImmersionHeater=false, StorageVolumeLitres=300, StorageConnectionsInsulated=true,HasCirculation=circ,DistributionAndRiserApplicable=true,CirculationDistributionLengthMetres=null,CirculationRiserLengthMetres=null};
    var gen=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"SYNTHETIC_GROUNDWATER",null,20) { HeatPumpSourceSinkFamily=H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,IndependentProductionGenerator=true };
    var def=new H5056HeatingDhwDefinition(zone.Id,preset,"Synthetic DHW auxiliary binding") with {
        GeneratorClassification=gen, DhwTopology=new(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"TEST-HP","Synthetic shared indirect tank"),
        Overrides=new(NominalHeatingPowerKilowatts:20,HeatPumpThermodynamicQualityFactor:.4), HeatingEmissionAuthoring=new(EmitterType:H5056EmitterType.RadiatorOrIndividualHeater), HeatingDistributionAuthoring=new(DesignFlowTemperatureCelsius:40,DesignReturnTemperatureCelsius:30)};
    var request=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var run=new At2025EawCalculationOrchestrator().Calculate(request);
    var z=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException("Calculation failed: "+run.Exception);
    var aux=z.AuxiliaryEnergy??throw new InvalidOperationException("Missing auxiliary receipt");
    var bf=z.DhwLosses!.TotalReferenceFloorAreaSquareMetres;
    // Eq226, 227/228: obtain existing charging rating from receipt, independently verify energy formula.
    for(int i=0;i<12;i++){
        var m=aux.Months[i];
        var expectedCirc=circ?(27+.011*bf)/1000*24*days[i]:0;
        var expectedCharge=(44+.076*bf)/1000*2.5*z.UsefulDhwHeatDemandKilowattHours[i]/m.DhwChargingPowerKilowatts;
        var expectedRecovery=.5*(expectedCirc+expectedCharge);
        Near(m.DhwDistributionAuxiliaryKilowattHours,expectedCirc,$"{basis}/{circ}/{store}/{i+1} Eq226");
        Near(m.DhwStorageAuxiliaryKilowattHours,expectedCharge,$"{basis}/{circ}/{store}/{i+1} Eq227/228");
        Near(m.DhwDistributionRecoveryCreditKilowattHours,.5*expectedCirc,$"{basis}/{circ}/{store}/{i+1} Eq38 distribution credit");
        Near(m.DhwPumpRecoveredHeatKilowattHours,expectedRecovery,$"{basis}/{circ}/{store}/{i+1} legacy Eq225/23 potential");
        Near(m.DhwHeatExchangerAuxiliaryKilowattHours,0,"No separate exchanger");
        Near(z.Ledger.AuxiliaryEnergyDhw[i],m.DhwTotalAuxiliaryKilowattHours,"Single ledger posting");
        Console.WriteLine($"{basis},{circ},{store},{i+1},{expectedCirc:R},{m.DhwDistributionAuxiliaryKilowattHours:R},{expectedCharge:R},{m.DhwStorageAuxiliaryKilowattHours:R},{.5*expectedCirc:R},{m.DhwDistributionRecoveryCreditKilowattHours:R},{expectedRecovery:R},{m.DhwPumpRecoveredHeatKilowattHours:R}");
    }
}
Console.Error.WriteLine($"{checks-failures}/{checks} checks passed"); return failures==0?0:1;
