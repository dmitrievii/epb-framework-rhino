using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

var root = args[0];
using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","H5056_2_2025","full","h5056-2-numerical-closure-corpus.json")));
var cases=doc.RootElement.GetProperty("cases").EnumerateArray().Where(x=>x.GetProperty("upstreamStatus").GetString()=="READY_REAL_RK").OrderBy(x=>x.GetProperty("id").GetString()).ToArray();
Console.WriteLine("Case,Month,Target,Actual,Delta,Qh,Qtw,QHEBH,QHEBTW,AuxH,AuxTW,HWA,HWV,HWS,HWB,TWWA,TWWV,TWWS,TWWB,RecH,RecTW,Util,fH,dHeiz,TW_WV_HE,TW_WS_HE,TW_WT_HE,TW_WB_HE,H_WV_HE,H_WB_HE");
foreach(var c in cases){
 var id=c.GetProperty("id").GetString()!; var fixture=c.GetProperty("fixtureId").GetString()!; var n=c.GetProperty("b8110HeatingCaseNumber").GetInt32(); var preset=Enum.Parse<H5056HeatingDhwPreset>(c.GetProperty("preset").GetString()!); var target=c.GetProperty("expectedMonthlyHEBKWh").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
 var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",fixture,$"heating-{n}.json")));
 var zone=project.UseZones.Single();
 var req=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{new H5056HeatingDhwDefinition(zone.Id,preset,"scratch")},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
 var calc=new At2025EawCalculationOrchestrator().Calculate(req); var r=calc.H5056HeatingDhw!.Zones.Single(); var b=calc.MonthlyDemand!.Zones.Single(); var f=r.FinalBalance!; var l=r.Ledger; var ax=r.AuxiliaryEnergy!;
 for(int i=0;i<12;i++) Console.WriteLine(string.Join(',',id,i+1,target[i],r.HeatingEnergyDemandKilowattHours[i],r.HeatingEnergyDemandKilowattHours[i]-target[i],b.HeatingDemand[i],r.UsefulDhwHeatDemandKilowattHours[i],f.HeatingComponentKilowattHours[i],f.DhwComponentKilowattHours[i],l.AuxiliaryEnergyHeating[i],l.AuxiliaryEnergyDhw[i],l.HeatingEmissionLosses[i],l.HeatingDistributionLosses[i],l.HeatingStorageLosses[i],l.HeatingGenerationLosses[i],l.DhwEmissionLosses[i],l.DhwDistributionLosses[i],l.DhwStorageLosses[i],l.DhwGenerationLosses[i],f.RecoverableHeatingLossesKilowattHours[i],r.RecoverableDhwLossesKilowattHours[i],f.UtilizationFactors[i],f.HeatingPeriodFractions[i],r.HeatingPeriod!.Months[i].HeatingDays,ax.DhwDistributionAuxiliary[i],ax.DhwStorageAuxiliary[i],ax.DhwHeatExchangerAuxiliary[i],ax.DhwGenerationAuxiliary[i],ax.HeatingHydronicDistributionAuxiliary[i],ax.HeatingGenerationAuxiliary[i]));
}
