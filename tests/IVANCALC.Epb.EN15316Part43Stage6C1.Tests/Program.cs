using IVANCALC.Epb.Core.TechnicalSystems;
var successes=0;
void Check(bool pass,string label){if(!pass)throw new Exception("FAIL "+label);successes++;Console.WriteLine("PASS "+label);}
void Reject(En15316Part43AuthoringSelection selection,string code)
{
    try{En15316Part43FrozenContractValidator.Freeze(selection);throw new Exception("FAIL missing rejection: "+code);}
    catch(InvalidOperationException ex){Check(ex.Message.StartsWith("EN43-6C1-"+code,StringComparison.Ordinal),code);}
}
var solar=new En15316Part43AuthoringSelection("SOL-1",En15316Part43SourceKind.SolarThermal,
    En15316Part43Method.SolarThermalMonthly,"RHINO:solar-face-1",21.4,"PRODUCT:EN12975/collector-1","MONTHLY:ISO52010/model1",
    "SYSTEM-H1","DHW","EN15316-5:TANK-1",new[]{"PUMP-SOLAR-1"},new[]{"PUMP-DISTRIBUTION-1"},"ZONE_MANAGER:SOLAR_THERMAL");
var pv=new En15316Part43AuthoringSelection("PV-1",En15316Part43SourceKind.Photovoltaic,
    En15316Part43Method.PvHourly,"RHINO:pv-face-1",12,"PRODUCT:IEC61215/module","HOURLY:ISO52010/epw1",
    "BUILDING-BUS-1","BUILDING_ELECTRICITY",null,Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:PV");
Check(En15316Part43FrozenContractValidator.Freeze(solar).Selection.Method==En15316Part43Method.SolarThermalMonthly,"solar monthly freeze");
Check(En15316Part43FrozenContractValidator.Freeze(pv).Selection.Method==En15316Part43Method.PvHourly,"PV hourly freeze");
Reject(solar with{Method=En15316Part43Method.PvMonthly},"003");
Reject(solar with{StorageContractId=null},"012");
Reject(solar with{GeneratorAuxiliaryDeviceIds=new[]{"PUMP-DISTRIBUTION-1"}},"010");
Reject(solar with{EvidenceReference="H5056_DEFAULT"},"006");
Reject(solar with{UseInformativeDefaults=true},"017");
Reject(solar with{Method=En15316Part43Method.SolarThermalHourlyCollectorStorage},"013");
Reject(pv with{Service="DHW"},"014");
Reject(pv with{StorageContractId="TANK-A"},"015");
Reject(pv with{ClimateDataReference="MONTHLY:ref"},"016");
Reject(pv with{AuthoringSource="CALCULATE:late"},"008");
Check(En15316Part43FrozenContractValidator.Freeze(solar).CalculationBoundary.Contains("NO_H5056_POSTING",StringComparison.Ordinal),"no fabricated national posting");
Console.WriteLine("Stage 6C.1 frozen-contract checks: "+successes+" PASS");
