using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
var root=Path.GetFullPath(args[0]); int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name); checks++;}
void Near(double x,double y,string name)=>Check(double.IsFinite(x)&&Math.Abs(x-y)<=1e-7*Math.Max(1,Math.Abs(y)),name+$" actual={x:R} expected={y:R}");
var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V1/heating-3.json")));
if(!p.Location.CadastralCommunityNumber.HasValue){var loc=new At2025ClimateDataRepository().FindLocationsByName(p.Location.Municipality).Single(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);p=p with {Location=p.Location with {CadastralCommunityNumber=loc.CadastralCommunityNumber}};}
var preset=H5056HeatingDhwPreset.MfhDistrictHeatingTertiary;
var recovery=new List<double>();
foreach(int? authored in new int?[]{1,10,36,null}){
 var project=p with {Building=p.Building with {NumberOfDwellingUnits=authored}};
 var z=project.UseZones.Single(); var bgf=z.ConditionedGrossFloorAreaSquareMetres; var n=authored??(bgf/125.0);
 var def=new H5056HeatingDhwDefinition(z.Id,preset,"E5D4A3 synthetic unit-count sensitivity") {DwellingUnitContext=new H5056DwellingUnitContext(authored)};
 var req=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
 var run=new At2025EawCalculationOrchestrator().Calculate(req);
 var hz=run.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new Exception(string.Join(" | ",run.Diagnostics.Select(x=>x.Code+":"+x.Message)));
 var f=hz.FinalBalance??throw new Exception("Missing balance"); var d=hz.HeatingDistribution??throw new Exception("Missing distribution"); var tw=hz.DhwLosses??throw new Exception("Missing DHW"); var pre=run.H5056DhwPreBalance!.Zones.Single();
 Near(hz.AnnexDAggregation!.UnitCount,n,"unit count"); Near(tw.GrossFloorAreaPerSystemSquareMetres,bgf/n,"mean unit BGF");
 for(int i=0;i<12;i++){
  var b=f.ServiceBalanceMonths![i]; var c=d.Months[i]; var pipe=c.PipeAudit!;
  Near(pre.RecoverableDhwLossesKilowattHours[i],tw.RecoverableLosses[i],"pre/post recovery"); Near(b.PreBalanceDhwRecovery,b.FinalDhwRecovery,"balance pre/post recovery");
  Near(c.TotalDistributionLossKilowattHours,hz.Ledger.HeatingDistributionLosses[i],"aggregate distribution diagnostic");
  Near(pipe.ConditionedPipePowerWatts,pipe.ConditionedConductanceWattsPerKelvin*c.ConditionedTemperatureDifferenceKelvin,"Eq67");
  Near(pipe.UnconditionedPipePowerWatts,pipe.UnconditionedConductanceWattsPerKelvin*c.UnconditionedTemperatureDifferenceKelvin,"Eq68");
  Near(c.TotalDistributionLossKilowattHours,(pipe.ConditionedPipePowerWatts+pipe.UnconditionedPipePowerWatts)*b.HeatingDays*pipe.DailyOperatingHours/1000,"Eq66");
  Near(f.RecoverableHeatingLossesKilowattHours[i],hz.Ledger.HeatingEmissionLosses[i]+c.ConditionedDistributionLossKilowattHours,"Eq20");
  Near(hz.HeatingEnergyDemandKilowattHours[i],f.HeatingComponentKilowattHours[i]+f.DhwComponentKilowattHours[i]+hz.Ledger.AuxiliaryEnergyHeating[i]+hz.Ledger.AuxiliaryEnergyDhw[i],"Eq14");
 }
 recovery.Add(pre.RecoverableDhwLossesKilowattHours.AnnualSum);
 Console.WriteLine($"RESULT n={n:R}; DHW recovery={recovery[^1]:R}; HEB={hz.AnnualHeatingEnergyDemandKilowattHours:R}");
}
Check(Math.Abs(recovery[0]-recovery[2])>1,"unit count materially changes prebalance topology");
Console.WriteLine($"E5D4A3 TARGETED PASS {checks}/{checks}");
