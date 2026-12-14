using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
void Near(double a,double b,string label)=>Check(Math.Abs(a-b)<1e-8,label);
MonthlyValues<EnergyKWh> V(double x)=>new(Enumerable.Range(1,12).Select(i=>x*i));
H5050NativeAuxiliaryComponent Comp(string key,double x,string owner="DISTRIBUTION")=>new("H5056/Z/"+key,owner,V(x),"synthetic normative receipt");
H5050MonthlyEnergyFlow Flow(H5050EnergyUse use,H5050EnergyCarrier carrier,double x)=>new(use,carrier,V(x),"synthetic");
var dh=Flow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.DistrictHeatNonRenewable,40);
var rh=Flow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.DistrictHeatNonRenewable,60);
var aux=Flow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,6) with {NativeAuxiliaryComponents=new[]{Comp("DHW_STORAGE",1),Comp("DHW_DISTRIBUTION",2),Comp("HEATING_HYDRONIC_DISTRIBUTION",3)}};
var fan=Flow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,4) with {NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent("H5057/Z/AIR_TRANSPORT_FAN_TRANSFER","VENTILATION",V(4),"synthetic Eq244")}};
var ledger=new H5050EnergyCarrierLedger(new[]{dh,rh,aux,fan});
var rows=H5050DistrictHeatingServiceReport.Build(ledger);
for(int m=0;m<12;m++){
    var i=m+1; Near(rows[0].Energy[m],40*i,"DHW heat");Near(rows[1].Energy[m],3*i,"DHW aux");Near(rows[2].Energy[m],60*i,"RH heat");Near(rows[3].Energy[m],7*i,"RH aux");
    Near(rows.Sum(r=>r.Energy[m]),110*i,"Energy conserved");Near(rows.Sum(r=>r.Converted.PrimaryTotal[m]),(100*1.19+10*1.43)*i,"PEB");Near(rows.Sum(r=>r.Converted.PrimaryNonRenewable[m]),(100*.80+10*.43)*i,"PEBnr");Near(rows.Sum(r=>r.Converted.PrimaryRenewable[m]),(100*.39+10)*i,"PEBr");Near(rows.Sum(r=>r.Converted.CarbonDioxideEquivalentKilograms[m]),(100*.118+10*.074)*i,"CO2");
}
void Reject(string label,params H5050MonthlyEnergyFlow[] f){bool rejected=false;try{H5050DistrictHeatingServiceReport.Build(new(f));}catch(InvalidOperationException){rejected=true;}Check(rejected,label);}
Reject("Unattributed",aux with {NativeAuxiliaryComponents=new[]{Comp("UNATTRIBUTED_AUXILIARY_REMAINDER",6)}});
Reject("Missing receipt",aux with {NativeAuxiliaryComponents=Array.Empty<H5050NativeAuxiliaryComponent>()});
Reject("Nonconserved receipt",aux with {NativeAuxiliaryComponents=new[]{Comp("DHW_STORAGE",5)}});
Reject("Duplicate across flows",aux,aux);
Reject("Duplicate within flow",aux with {NativeAuxiliaryComponents=new[]{Comp("DHW_STORAGE",3),Comp("DHW_STORAGE",3)}});
Reject("Unknown shared plant",Flow(H5050EnergyUse.SharedHeatingDhwPlant,H5050EnergyCarrier.DistrictHeatNonRenewable,100));
Reject("Electric DHW not in scoped operator",dh with {Carrier=H5050EnergyCarrier.Electricity});
Reject("Cooling fan outside normative scope",fan with {ResidentialCoolingFanOutsideNormativeScope=true});
Reject("Export",rh with {IsExport=true});
Reject("Foreign auxiliary",aux with {NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent("H5058/Z/DHW_STORAGE","DISTRIBUTION",V(6),"wrong source")}});
Reject("Negative flow",rh with {EnergyKilowattHours=V(-1)});
Reject("Unresolved solar auxiliary",aux with {NativeAuxiliaryComponents=new[]{Comp("SOLAR_AUXILIARY",6)}});
foreach(var p in new[]{H5056B12GAuxiliaryPolicy.CentralStorageWholeAreaRating,H5056B12GAuxiliaryPolicy.CentralExchangerWholeAreaRating,H5056B12GAuxiliaryPolicy.CentralBothChargingWholeAreaRating}){
    bool rejected=false;try{new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,false,"synthetic prohibited production test"){DiagnosticTertiaryAuxiliaryPolicy=p}.Validate();}catch(InvalidOperationException){rejected=true;}Check(rejected,"Diagnostic production guard");
}
foreach(var preset in new[]{H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe}){
    var equipment=H5056AuxiliaryEnergyCatalog.Resolve(preset);
    Check(!equipment.SourceTranscribed && equipment.HasDhwStorageChargingPump && equipment.HasDhwHeatExchangerChargingPump,"Tertiary assumptions held, inherited numerical switches preserved");
}
// B13A: same non-posting service projection for a gas-only ledger.
var gasDh=dh with {Carrier=H5050EnergyCarrier.GaseousFossil};
var gasRh=rh with {Carrier=H5050EnergyCarrier.GaseousFossil};
var gasRows=H5050DistrictHeatingServiceReport.BuildGas(new(new[]{gasDh,gasRh,aux,fan}));
for(int m=0;m<12;m++){
    var i=m+1; Near(gasRows[0].Energy[m],40*i,"Gas DHW");Near(gasRows[1].Energy[m],3*i,"Gas DHW aux");Near(gasRows[2].Energy[m],60*i,"Gas RH");Near(gasRows[3].Energy[m],7*i,"Gas RH aux");
    Near(gasRows.Sum(r=>r.Converted.PrimaryTotal[m]),(100*1.10+10*1.43)*i,"Gas PEB");Near(gasRows.Sum(r=>r.Converted.PrimaryNonRenewable[m]),(100*1.10+10*.43)*i,"Gas PEBnr");Near(gasRows.Sum(r=>r.Converted.PrimaryRenewable[m]),10*i,"Gas PEBr");Near(gasRows.Sum(r=>r.Converted.CarbonDioxideEquivalentKilograms[m]),(100*.201+10*.074)*i,"Gas CO2");
}
void RejectGas(string label,params H5050MonthlyEnergyFlow[] f){bool rejected=false;try{H5050DistrictHeatingServiceReport.BuildGas(new(f));}catch(InvalidOperationException){rejected=true;}Check(rejected,label);}
RejectGas("Mixed district and gas",dh,gasRh);RejectGas("Mixed electric and gas",gasDh,gasRh with {Carrier=H5050EnergyCarrier.Electricity});RejectGas("Unresolved auxiliary",gasDh,aux with {NativeAuxiliaryComponents=new[]{Comp("UNATTRIBUTED_AUXILIARY_REMAINDER",6)}});RejectGas("Duplicate aux",gasDh,aux,aux);Reject("District report still rejects gas",gasDh,gasRh);
Console.WriteLine($"B12Z/B13A tests PASS: {checks} assertions");
