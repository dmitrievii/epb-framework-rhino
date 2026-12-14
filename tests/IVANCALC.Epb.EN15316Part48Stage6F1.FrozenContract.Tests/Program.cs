using IVANCALC.Epb.Core.TechnicalSystems;

int passed=0;
void Pass(bool condition,string name){if(!condition)throw new Exception("FAIL "+name);++passed;}
void Reject(En15316Part48HeaterAuthoring a,string code)
{
    try { _=En15316Part48FrozenValidator.Freeze(a); throw new Exception("MISSED REJECTION "+code); }
    catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN48-6F1-"+code+":",StringComparison.Ordinal),"REJECT "+code+" "+e.Message);}
}
var product=new En15316Part48ProductRating(12.0,10.0,83.33,null,10.2,11.4,
    "MANUFACTURER:HEATER-2026-DATASHEET","M1-10:CALORIFIC-MEASURED");
var a=new En15316Part48HeaterAuthoring(
    "ZONE_SET_1","HEATER_1","ROOM_1","FUEL_NATURAL_GAS",
    En15316Part48HeaterFamily.AirHeating,En15316Part48PowerControl.OnOff,
    En15316Part48EvidenceBasis.ManufacturerDeclared,En15316Part48FuelHeatingValueBasis.Net,
    En15316Part48AirMoverOwner.LocalGenerator,null,
    "ZONE_MANAGER:ZONE_SET_1","NATIONAL:AT2025-ANNEX-A-PROVENANCE",
    product, new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.ChimneyLossOnPercent,8.0,"MANUFACTURER:CHIMNEY")},
    Array.Empty<En15316Part48DedicatedRoomTransfer>(),
    new[]{new En15316Part48AuxiliaryDevice("HEATER_BLOWER_1",En15316Part48AuxiliaryOwner.Generator,"MANUFACTURER:FAN")},
    null);
var frozen=En15316Part48FrozenValidator.Freeze(a);
Pass(frozen.Procedure==En15316Part48Procedure.Clause6OnOff,"on/off Clause 6");
Pass(frozen.Authoring.HeaterId=="HEATER_1","identity frozen");
Pass(frozen.Boundary.Contains("NO_H5056_H5050_POSTING",StringComparison.Ordinal),"non-posting boundary");
En15316Part48FrozenValidator.Validate(frozen);Pass(true,"frozen snapshot revalidate");
var sourceParams=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.PilotFlameLossPercent,2,"MANUFACTURER:PILOT")};
var deep=En15316Part48FrozenValidator.Freeze(a with{StaticParameters=sourceParams});
sourceParams[0]=sourceParams[0] with{Value=5};
Pass(deep.Authoring.StaticParameters[0].Value==2,"deep immutable parameter collection");
Pass(frozen.Authoring.AuxiliaryDevices is not En15316Part48AuxiliaryDevice[],"auxiliary collection immutable");
Pass(frozen.Authoring.DedicatedRoomTransfers is not En15316Part48DedicatedRoomTransfer[],"room collection immutable");
Reject(a with{SystemSetId=""},"001");
Reject(a with{InstallationRoomId="HEATER_1"},"002");
Reject(a with{Family=(En15316Part48HeaterFamily)999},"003");
Reject(a with{ZoneManagerSourceReference="CALCULATE:LATE_READBACK"},"004");
Reject(a with{ApplicableAnnexAOrNationalDataSheetReference="NONE"},"005");
Reject(a with{ProductEvidence=En15316Part48EvidenceBasis.ExplicitInformativeAnnexB},"006");
Reject(a with{UseInformativeAnnexB=true},"007");
Reject(a with{InformativeAnnexBSelectionReference="STANDARD:EN15316-4-8:2017/ANNEX_B/TABLE_B_12"},"008");
Pass(En15316Part48FrozenValidator.Freeze(a with{ProductEvidence=En15316Part48EvidenceBasis.ExplicitInformativeAnnexB,
    UseInformativeAnnexB=true,InformativeAnnexBSelectionReference="STANDARD:EN15316-4-8:2017/ANNEX_B/TABLE_B_12"}).Authoring.UseInformativeAnnexB,
    "explicit informative Annex B");
Reject(a with{Product=product with{CalorificValueReference=""}},"009");
Reject(a with{Product=product with{RatedNetThermalInputKilowatts=double.NaN}},"010");
Reject(a with{Product=product with{DeclaredNetEfficiencyPercent=121}},"011");
Reject(a with{Product=product with{RatedNetThermalInputKilowatts=null,RatedDirectRoomOutputKilowatts=null,RatedFuelFlowPerHour=null}},"012");
Pass(En15316Part48FrozenValidator.Freeze(a with{Product=product with{RatedNetThermalInputKilowatts=null}}).Procedure==En15316Part48Procedure.Clause6OnOff,
    "rated output + efficiency basis");
Pass(En15316Part48FrozenValidator.Freeze(a with{Product=product with{RatedNetThermalInputKilowatts=null,RatedDirectRoomOutputKilowatts=null,
    DeclaredNetEfficiencyPercent=null,RatedFuelFlowPerHour=1}}).Procedure==En15316Part48Procedure.Clause6OnOff,
    "fuel flow + net calorific basis");
Reject(a with{CalorificBasis=En15316Part48FuelHeatingValueBasis.GrossRequiresEquation1To3Conversion,
    Product=product with{GrossCalorificKilowattHoursPerFuelUnit=9}},"013");
Pass(En15316Part48FrozenValidator.Freeze(a with{CalorificBasis=En15316Part48FuelHeatingValueBasis.GrossRequiresEquation1To3Conversion}).Authoring.Product.GrossCalorificKilowattHoursPerFuelUnit==11.4,
    "gross input requires conversion references without performing conversion");
Reject(a with{StaticParameters=null!},"014");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter((En15316Part48ParameterCode)999,1,"TEST")}},"015");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.PilotFlameLossPercent,1,"TEST"),
    new En15316Part48StaticParameter(En15316Part48ParameterCode.PilotFlameLossPercent,2,"TEST")}},"016");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.PilotFlameLossPercent,double.PositiveInfinity,"TEST")}},"017");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.PilotFlameLossPercent,-1,"TEST")}},"018");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.FullLoadCombustionEfficiencyPercent,140,"TEST")}},"019");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.BlowerAuxiliaryPowerKilowatts,-0.2,"TEST")}},"020");
Reject(a with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.ChimneyLoadExponent,1.01,"TEST")}},"021");
var neighbour=new En15316Part48DedicatedRoomTransfer("ROOM_2","DUCT_FAN_2",2.5,"DESIGN:TRANSFER-TEST");
Reject(a with{DedicatedRoomTransfers=new[]{neighbour with{DesignOrMeasurementEvidence=""}}},"022");
Reject(a with{DedicatedRoomTransfers=new[]{neighbour,neighbour with{DedicatedTransferDeviceId="DUCT_FAN_3"}}},"023");
Reject(a with{DedicatedRoomTransfers=new[]{neighbour with{RatedTransferCapacityKilowatts=0}}},"024");
Reject(a with{DedicatedRoomTransfers=new[]{neighbour with{DedicatedTransferDeviceId="HEATER_1"}}},"025");
Reject(a with{DedicatedRoomTransfers=new[]{neighbour with{ReceivingRoomId="FUEL_NATURAL_GAS"}}},"026");
Pass(En15316Part48FrozenValidator.Freeze(a with{DedicatedRoomTransfers=new[]{neighbour}}).Authoring.DedicatedRoomTransfers.Count==1,
    "neighbour room only via capacity-evidenced dedicated transfer");
Reject(a with{AirMoverOwner=En15316Part48AirMoverOwner.NotApplicable},"027");
Reject(a with{AirMoverOwner=En15316Part48AirMoverOwner.SharedVentilation},"028");
Reject(a with{LinkedVentilationSystemId="AHU_1"},"029");
Reject(a with{AirMoverOwner=En15316Part48AirMoverOwner.SharedVentilation,LinkedVentilationSystemId="HEATER_1"},"030");
var sharedAux=new En15316Part48AuxiliaryDevice("AHU_SUPPLY_FAN_1",En15316Part48AuxiliaryOwner.Ventilation,"VENTILATION:OWNERSHIP-1");
var shared=a with{AirMoverOwner=En15316Part48AirMoverOwner.SharedVentilation,LinkedVentilationSystemId="AHU_1",
    AuxiliaryDevices=new[]{sharedAux}};
Pass(En15316Part48FrozenValidator.Freeze(shared).Authoring.AuxiliaryDevices[0].Owner==En15316Part48AuxiliaryOwner.Ventilation,
    "shared ventilation owns fan energy exactly once");
Reject(a with{AirMoverOwner=En15316Part48AirMoverOwner.SharedVentilation,LinkedVentilationSystemId="AHU_1"},"040");
Reject(a with{AuxiliaryDevices=new[]{sharedAux}},"038");
Reject(a with{AuxiliaryDevices=new[]{new En15316Part48AuxiliaryDevice("PUMP_1",En15316Part48AuxiliaryOwner.HydronicCirculation,"DATA:PUMP")}},"039");
Reject(a with{AuxiliaryDevices=new[]{new En15316Part48AuxiliaryDevice("HEATER_1",En15316Part48AuxiliaryOwner.Generator,"DATA:DUP")}},"037");
Reject(a with{AuxiliaryDevices=new[]{new En15316Part48AuxiliaryDevice("SOME_ID",(En15316Part48AuxiliaryOwner)90,"DATA:DUP")}},"036");
var stove=a with{Family=En15316Part48HeaterFamily.LocalStove,AirMoverOwner=En15316Part48AirMoverOwner.NotApplicable};
Pass(En15316Part48FrozenValidator.Freeze(stove).Procedure==En15316Part48Procedure.Clause6OnOff,"stove without water on/off");
Pass(En15316Part48FrozenValidator.Freeze(stove with{PowerControl=En15316Part48PowerControl.Modulating}).Procedure==En15316Part48Procedure.Clause7HighLowOrModulating,
    "dry stove modulating Clause 7");
Pass(En15316Part48FrozenValidator.Freeze(a with{PowerControl=En15316Part48PowerControl.HighLow}).Procedure==En15316Part48Procedure.Clause7HighLowOrModulating,
    "high-low Clause 7");
Pass(En15316Part48FrozenValidator.Freeze(a with{PowerControl=En15316Part48PowerControl.Modulating}).Procedure==En15316Part48Procedure.Clause7HighLowOrModulating,
    "modulating Clause 7");
var water=new En15316Part48WaterConnection("WATER_CIRCUIT_1","WATER_HEAT_OWNER_1",3,true,"MANUFACTURER:STOVE-WET");
var wet=stove with{WaterConnection=water};
Pass(En15316Part48FrozenValidator.Freeze(wet).Procedure==En15316Part48Procedure.Clause8WaterConnectedStoveOnOff,
    "water stove Clause 8.3 + Clause 6");
Pass(En15316Part48FrozenValidator.Freeze(wet).Authoring.WaterConnection!.RatedWaterOutputKilowatts==3,
    "separate water rated output (not counted as room heat)");
Reject(a with{WaterConnection=water},"031");
Reject(wet with{WaterConnection=water with{ManufacturerTestEvidence=""}},"032");
Reject(wet with{WaterConnection=water with{RatedWaterOutputKilowatts=double.NaN}},"033");
Reject(wet with{Product=product with{RatedDirectRoomOutputKilowatts=0}},"034");
Reject(wet with{WaterConnection=water with{WaterHeatDeliveryOwnerId="ROOM_1"}},"035");
Reject(wet with{PowerControl=En15316Part48PowerControl.Modulating},"031");
Reject(wet with{AuxiliaryDevices=new[]{new En15316Part48AuxiliaryDevice("WATER_CIRCUIT_1",En15316Part48AuxiliaryOwner.HydronicCirculation,"DATA:PUMP")}},"037");
Pass(En15316Part48FrozenValidator.Freeze(wet with{AuxiliaryDevices=new[]{new En15316Part48AuxiliaryDevice("PUMP_1",En15316Part48AuxiliaryOwner.HydronicCirculation,"DATA:PUMP")}}).Authoring.AuxiliaryDevices.Count==1,
    "water circuit pump separately owned");
var demand=new En15316Part48RoomDemandReceipt("HEATER_1","ROOM_1","CLIMATE_REFERENCE",En15316Part48Interval.Hourly,
    1,4,"ISO52016:ROOM_1/2026-01-01T12","CONTROL:SCHEDULE-2026");
En15316Part48FrozenValidator.ValidateDemand(frozen,demand);Pass(true,"matching upstream hourly demand");
void RejectDemand(En15316Part48RoomDemandReceipt d,string code)
{
    try {En15316Part48FrozenValidator.ValidateDemand(frozen,d);throw new Exception("MISSED DEMAND "+code);}
    catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN48-6F1-"+code+":",StringComparison.Ordinal),"REJECT DEMAND "+code);}
}
RejectDemand(demand with{HeaterId="OTHER_HEATER"},"D01");
RejectDemand(demand with{UpstreamDemandEvidence="LATE_ZONE_READBACK"},"D02");
RejectDemand(demand with{StepDurationHours=0},"D03");
RejectDemand(demand with{RequestedRoomHeatKilowattHours=double.NaN},"D04");
RejectDemand(demand with{StepDurationHours=2},"D05");
En15316Part48FrozenValidator.ValidateDemand(frozen,demand with{Interval=En15316Part48Interval.Monthly,StepDurationHours=744});
Pass(true,"monthly duration external, no invented hours");
try{En15316Part48FrozenValidator.Validate(frozen with{Boundary="READY_FOR_H5050"});throw new Exception("MISSED B01");}
catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN48-6F1-B01:",StringComparison.Ordinal),"forged posting prohibited");}
try{En15316Part48FrozenValidator.Validate(frozen with{Procedure=En15316Part48Procedure.Clause7HighLowOrModulating});throw new Exception("MISSED B02");}
catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN48-6F1-B02:",StringComparison.Ordinal),"forged method prohibited");}
try{En15316Part48FrozenValidator.Validate(frozen with{Authoring=frozen.Authoring with{StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.PilotFlameLossPercent,1,"DATA:VALUE")}}});throw new Exception("MISSED B03");}
catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN48-6F1-B03:",StringComparison.Ordinal),"forged mutable freeze prohibited");}
Console.WriteLine($"Stage 6F.1 EN 15316-4-8 frozen contract: {passed}/{passed} PASS");
