using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;

using IVANCALC.Eaw.Orchestration;

int pass=0;
void Yes(bool ok, string what){ if(!ok)throw new Exception("FAILED "+what);pass++; }
void Refuse(Action action,string diagnostic){try{action();throw new Exception("NOT REJECTED "+diagnostic);}catch(InvalidOperationException ex){if(ex.Message.StartsWith("NOT REJECTED",StringComparison.Ordinal))throw;Yes(ex.Message.Contains(diagnostic,StringComparison.Ordinal),diagnostic);}}
var id=new ZoneId("ROOM");
var fuel=H5056EnergyCarrier.NaturalGas;
var identity=new H5056NativeGeneratorIdentity("SYS","EN48",id,H5056GeneratorKind.RoomHeater,fuel,true,false,"ZONE_MANAGER:TEST");
var definition=new H5056HeatingDhwDefinition(id,H5056HeatingDhwPreset.NwgDistrictHeating60_35,"TEST") { NativeGeneratorIdentity=identity };
var preZone=new H5056ZonePreBalanceResult(id,new UsageProfileId("PROFILE"),definition.Preset,100,80,
    MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,null!,"TEST");
var heat=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(100d,12));
var supplied=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(120d,12));
var aux=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(4d,12));
var src=new H5056En48NativeGenerationSource(id,"SYS","EN48",fuel,heat,supplied,aux,
    "ZONE_MANAGER:TEST","EN15316-4-8:HOURLY_VERIFIED:TEST");
Yes(src.Validate(definition,preZone)==src,"native typed source accepted");
Refuse(()=>(src with{SystemId="BAD"}).Validate(definition,preZone),"NATIVE_IDENTITY");
Refuse(()=>(src with{HourlyCalculationReceipt="UNVERIFIED"}).Validate(definition,preZone),"FROZEN_PROVENANCE");
Refuse(()=>(src with{FrozenAuthoringReceipt="UNKNOWN"}).Validate(definition,preZone),"FROZEN_PROVENANCE");
Refuse(()=>(src with{Fuel=H5056EnergyCarrier.Electricity}).Validate(definition,preZone),"FUEL_CARRIER");
Refuse(()=>(src with{DirectRoomHeat=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(-1d,12))}).Validate(definition,preZone),"FINITE_ENERGY");
Refuse(()=>src.Validate(definition with{NativeGeneratorIdentity=identity with{ServesDhw=true}},preZone),"NATIVE_IDENTITY");
Refuse(()=>src.Validate(definition,preZone with{UsefulDhwHeatDemandKilowattHours=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(1d,12))}),"MIXED_HEATING_DHW_FUEL_ALLOCATION_HOLD");
Refuse(()=>src.Validate(definition with{ZoneId=new ZoneId("OTHER")},preZone),"ZONE_OWNER");
Console.WriteLine($"Stage6F4R2 input-contract tests {pass}/{pass} PASS");
