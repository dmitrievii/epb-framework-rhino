using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

var root = Path.GetFullPath(args[0]);
int checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; Console.WriteLine("PASS | " + name); }
void Near(double a,double b,string name) => Check(double.IsFinite(a) && Math.Abs(a-b)<=1e-8,name+ $" | actual={a:R} expected={b:R}");

var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V2/heating-3.json")));
if (!project.Location.CadastralCommunityNumber.HasValue) {
 var match=new At2025ClimateDataRepository().FindLocationsByName(project.Location.Municipality).Single(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres && project.Location.ElevationMetres<=x.ElevationMaximumMetres);
 project=project with {Location=project.Location with {CadastralCommunityNumber=match.CadastralCommunityNumber}};
}
var zone=project.UseZones.Single();
// Synthetic authored DHW volume variation; not a published validation fixture.
var preset=H5056HeatingDhwPreset.EfhPelletLowTemperature70_55;
Check(H5056DhwLossCatalog.TryResolve(preset,out var row),"pellet shared DHW source row");
var factors=new List<double>();
foreach(double volume in new[]{5.0,500.0}) {
 var def=new H5056HeatingDhwDefinition(zone.Id,preset,"E5D4A2 synthetic DHW volume",null) {
  DhwTopology=new H5056DhwPhysicalTopology(row with {StorageVolumeLitres=volume},H5056DhwGeneratorConnection.SharedHeatingGenerator,"GEN-01","E5D4A2 synthetic")};
 var request=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
 var calc=new At2025EawCalculationOrchestrator().Calculate(request);
 var hz=calc.H5056HeatingDhw?.Zones.SingleOrDefault() ?? throw new Exception("Synthetic case failed: "+string.Join(" | ",calc.Diagnostics.Select(x=>x.Code+":"+x.Message)));
 var dhw=hz.DhwLosses ?? throw new Exception("No DHW receipt");
 var gen=hz.HeatingGeneration ?? throw new Exception("No generation receipt");
 Near(dhw.StorageVolumePerSystemLitres,volume,"authored volume in DHW topology");
 Near(dhw.StorageMeanTemperatureCelsius,55,"Table16 EFH indirect temperature");
 var bf=dhw.ReferenceFloorAreaPerSystemSquareMetres;
 foreach(var m in gen.Months) {
  Near(m.DhwCyclingStorageVolumePerSystemLitres,volume,$"{volume} L month {m.Month} Eq53 volume");
  Check(m.DhwCyclingStorageVolumeSource=="Resolved DHW loss topology",$"{volume} L month {m.Month} source owner");
  var bridge=volume*7*60/(m.DhwNominalPowerPerSystemKilowatts*860);
  Near(m.DhwStorageBridgeMinutes,bridge,$"{volume} L month {m.Month} Eq53 bridge");
  var low=Math.Min(.8,5/Math.Pow(1.25*bf,.35));
  var factor=bridge>20?0:bridge>=5?low*(20-bridge)/15:low;
  Near(m.DhwCyclingFactor,factor,$"{volume} L month {m.Month} Table19 cycling");
  Near(m.DhwTemperatureBasisCelsius,dhw.StorageMeanTemperatureCelsius,$"{volume} L month {m.Month} temperature provenance");
  Near(m.CombinedBoilerMeanTemperatureCelsius,Math.Max(40,m.MeanHeatingCircuitTemperatureCelsius+(55-m.MeanHeatingCircuitTemperatureCelsius)*m.DhwShare),$"{volume} L month {m.Month} Eq114");
  Near(m.CombinedCyclingLossKilowattHours,.6*(m.HeatingCyclingLossKilowattHours+m.DhwCyclingLossKilowattHours),$"{volume} L month {m.Month} Eq118");
 }
 factors.Add(gen.Months[0].DhwCyclingFactor);
 Console.WriteLine($"RESULT | volume={volume} bridge={gen.Months[0].DhwStorageBridgeMinutes:R} factor={factors[^1]:R} HEB={hz.AnnualHeatingEnergyDemandKilowattHours:R}");
}
Check(factors[0]>factors[1],"larger DHW tank reduces cycling factor");
Console.WriteLine($"E5D4A2 STORAGE TARGETED PASS {checks}/{checks}");
// Independent synthetic tests of the two branches and the 0.3 transition.
const double nominal=24, hours=744, hhv=1.11, qbb=.0072;
var eta100=(89+Math.Log10(nominal))/100; var eta30=(84+Math.Log10(nominal))/100;
foreach(double f in new[]{0,.1,.299999,.3,.300001,.5,1.0}) {
 var expected=f<.3 ? f*(hhv/eta30-1-qbb/.3)+qbb : (f-.3)/.7*(hhv/eta100-.3*hhv/eta30-.7)+.3*hhv/eta30-.3;
 Near(H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(nominal,hours,f,hhv,eta100,eta30,qbb),nominal*hours*expected,$"Eq115/116 synthetic f={f:R}");
}
Near(H5056NormativeEquationKernel.Eq77HeatingBoilerOperatingLoss(nominal,hhv,eta100,150),nominal*(hhv/eta100-1)*150,"Eq105 nonmodulating operating loss");
Near(H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(nominal,qbb,hours-150),nominal*qbb*(hours-150),"Eq106 nonmodulating standby loss");
Console.WriteLine($"E5D4A2 TARGETED PASS {checks}/{checks}");
