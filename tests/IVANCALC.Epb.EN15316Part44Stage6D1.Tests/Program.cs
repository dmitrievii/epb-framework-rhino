using IVANCALC.Epb.Core.TechnicalSystems;
var n=0;
void Pass(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);n++;Console.WriteLine("PASS "+label);}
void Reject(En15316Part44Authoring a,string code){try{En15316Part44FrozenChpValidator.Freeze(a);throw new Exception("MISSING REJECTION "+code);}catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN44-6D1-"+code,StringComparison.Ordinal),code);}}
void RejectDispatch(En15316Part44FrozenChpContract c,En15316Part44DispatchRequest r,string code){try{En15316Part44FrozenChpValidator.ValidateDispatch(c,r);throw new Exception("MISSING REJECTION "+code);}catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN44-6D1-"+code,StringComparison.Ordinal),code);}}
var p0=new En15316Part44ProductPoint(12,4,0.4,.88,.56,.32);
var p1=new En15316Part44ProductPoint(20,4.1,0.7,.91,.71,.20);
var a=new En15316Part44Authoring("CHP-01",1,"SET-A",En15316Part44ChpType.CEG,En15316Part44Fuel.NG,
    En15316Part44Use.XY,En15316Part44Location.INT,En15316Part44Hydraulics.HEX,En15316Part44TimeBasis.Hourly,
    "PLANT-HW-01","ELECTRIC-BUS-01","TANK-01","M10-8:CTRL-01","PRODUCT:EN50465-REPORT-01","EN50465",
    "ZONE_MANAGER:SYSTEM_SET_A",p0,p1,2,.2,0,.1,0,
    En15316Part44StandbyHeatBasis.ManufacturerEvidence,0,"PRODUCT:STANDBY-01",
    En15316Part44AuxiliaryBasis.ExplicitInterpolatedPower,new[]{"PUMP-CHP-01"},new[]{"PUMP-HEAT-01"});
var f=En15316Part44FrozenChpValidator.Freeze(a);
Pass(f.Authoring.Fuel==En15316Part44Fuel.NG,"manufacturer CHP freeze");
Pass(f.Boundary.Contains("NO_H5056_H5050_POSTING",StringComparison.Ordinal),"no energy posting");
Pass(f.Authoring.PhysicalStorageId=="TANK-01","separate physical storage identity");
Pass(f.Authoring.ChpAuxiliaryDeviceIds is not string[],"deep readonly device lists");
En15316Part44FrozenChpValidator.Validate(f);Pass(true,"frozen validation");
Reject(a with{AuthoringSource="CALCULATE:LATE"},"003");
Reject(a with{GeneratorNumber=0},"025");
Reject(a with{MinimumControlledHeatKilowatts=20},"026");
Reject(a with{DispatchControllerId="UNKNOWN"},"004");
Reject(a with{TestReportReference="DEFAULTS"},"005");
Reject(a with{TestStandardReference="UNSUPPORTED"},"006");
Reject(a with{Chp100Sup0=p0 with{UsefulHeatKilowatts=double.NaN}},"P02");
Reject(a with{Chp100Sup0=p0 with{ElectricalEfficiency=.6}},"P07");
Reject(a with{Chp100Sup0=p0 with{ThermalEfficiency=0}},"P08");
Reject(a with{Chp100Sup100=p1 with{UsefulHeatKilowatts=12}},"007");
Reject(a with{Chp100Sup100=p1 with{UsefulHeatKilowatts=8}},"007");
Reject(a with{StandbyThermalPowerKilowatts=null},"015");
Reject(a with{StandbyThermalPowerKilowatts=12},"015");
Reject(a with{StandbyHeatBasis=En15316Part44StandbyHeatBasis.ExplicitInformativeTrZeroLoad},"016");
var tr=a with{StandbyHeatBasis=En15316Part44StandbyHeatBasis.ExplicitInformativeTrZeroLoad,
     StandbyThermalPowerKilowatts=0,StandbyBasisEvidence="CEN/TR15316-6-7:2017/EXPLICIT_ZERO_LOAD"};
Pass(En15316Part44FrozenChpValidator.Freeze(tr).Authoring.StandbyThermalPowerKilowatts==0,"explicit informative standby branch");
Reject(a with{ChpAuxiliaryDeviceIds=new[]{"PUMP-HEAT-01"}},"018");
Reject(a with{ChpAuxiliaryDeviceIds=new[]{"CHP-01"}},"019");
Reject(a with{PhysicalStorageId="CHP-01"},"020");
Reject(a with{UseInformativeAnnexB=true},"021");
Pass(En15316Part44FrozenChpValidator.Freeze(a with{UseInformativeAnnexB=true,
  InformativeAnnexBSelectionReference="STANDARD:EN15316-4-4:2017/ANNEX_B/TABLE_B2"}).Authoring.UseInformativeAnnexB,"explicit Annex B selection");
Reject(a with{InformativeAnnexBSelectionReference="STANDARD:EN15316-4-4:2017/ANNEX_B/TABLE_B2"},"022");
Reject(a with{ApplianceType=(En15316Part44ChpType)99},"002");
Reject(a with{Fuel=(En15316Part44Fuel)99},"002");
Reject(a with{Chp100Sup100=p1 with{OverallEfficiency=double.PositiveInfinity}},"P05");
Reject(a with{MinimumControlledHeatKilowatts=double.NaN},"008");
Reject(a with{StandbyAuxiliaryPowerKilowatts=double.NegativeInfinity},"011");
try{En15316Part44FrozenChpValidator.Validate(f with{Boundary="PRODUCTION"});throw new Exception("FROZEN BYPASS");}
catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN44-6D1-024",StringComparison.Ordinal),"block forged posting boundary");}
var r=new En15316Part44DispatchRequest("CHP-01",En15316Part44TimeBasis.Hourly,"SITE-CLIMATE-AT",
    "M10-8:CTRL-01/STEP001","Q_CHW,gen,out:CTRL-01/STEP001",8,1,.2);
En15316Part44FrozenChpValidator.ValidateDispatch(f,r);Pass(true,"externally resolved CHP dispatch");
RejectDispatch(f,r with{GeneratorId="CHP-OTHER"},"D01");
RejectDispatch(f,r with{ControllerReceipt="M10-8:CTRL-02/STEP001"},"D03");
RejectDispatch(f,r with{UsefulHeatGenerationOutputReceipt="Q_CHW,dis,in:STEP001"},"D04");
RejectDispatch(f,r with{RequestedUsefulHeatOutputKilowattHours=-1},"D05");
RejectDispatch(f,r with{StepHours=0},"D06");
RejectDispatch(f,r with{StandbyHours=2},"D06");
RejectDispatch(f,r with{StepHours=2},"D07");
Pass(Enum.TryParse<En15316Part44ChpType>("FC",out _) == false,"TR FC is not silently mapped to FCP/FCS");
Pass(Enum.TryParse<En15316Part44ChpType>("FCS",out _),"Annex A FCS is valid");
Pass(Enum.TryParse<En15316Part44Fuel>("OI",out _),"normative oil code is OI");
Console.WriteLine($"Stage 6D.1 EN 15316-4-4 frozen contract: {n}/{n} PASS");
