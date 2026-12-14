using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using D = IVANCALC.Eaw.Core.TechnicalSystems.EffectiveEpbDistributionPumpEquations;

int pass=0, fail=0;
void Test(string title,Action a) {
    try {a();pass++;}catch(Exception ex){fail++;Console.WriteLine($"FAIL {title}: {ex.GetType().Name}: {ex.Message}");}
}
void Eq(double got,double expect){if(!double.IsFinite(got)||Math.Abs(got-expect)>1e-9*Math.Max(1,Math.Abs(expect)))throw new Exception($"wanted {expect:R}, got {got:R}");}
void Reject<T>(Action f)where T:Exception{try{f();}catch(T){return;}throw new Exception($"Missing {typeof(T).Name}");}
Test("provenance-ops",()=>{if(D.Trace.Count!=6||D.Trace.Any(x=>x.Owner==""||x.EffectiveResolution==""||x.GeneralClause==""))throw new Exception("missing trace");});
for(int i=0;i<48;i++){
    var a=5.0+i*3.71; var days=5.0+i*.4; var hours=1.0+(i%20); var k=0.6+(i%15)*.04;
    var power=.03+i*.004; var dh=1+i*.15; var psi=.02+i*.003;
    Test($"EN signed heat flow {i}",()=>Eq(D.PipeSegmentSignedEnergyKwh(psi,a,2,k,hours),psi*(a+2)*k*hours/1000));
    Test($"cooling reverse signed zone {i}",()=>Eq(D.PipeSegmentSignedEnergyKwh(psi,a,0,-k,hours),-psi*a*k*hours/1000));
    Test($"H5056 Eq29 DHW pipeline+branch {i}",()=>Eq(
        H5056NormativeEquationKernel.Eq29MonthlyDhwDistributionLoss(120+i,80+i,days,hours,.25*i),
        (200+2*i)*days*hours/1000+.25*i));
    Test($"H5056 Eq34 branch {i}",()=>Eq(H5056NormativeEquationKernel.Eq34MonthlyDhwBranchTemperatureChangeLoss(a,psi,days,hours),a*psi*days*hours/1000));
    Test($"H5056 Eq32 and Eq33 DHW pipe national coefficients {i}",()=>{
        var expected=k*((a*psi+12*psi)*1.3+(5*psi+7*psi)*.85);
        Eq(H5056NormativeEquationKernel.Eq32ConditionedDhwPipeEquivalentPower(k,a,psi,12,psi,1.3,5,psi,7,psi,.85),expected);
        Eq(H5056NormativeEquationKernel.Eq33UnconditionedDhwPipeEquivalentPower(k,a,psi,12,psi,1.3,5,psi,7,psi,.85),expected);
    });
    Test($"H5056 Eq67 conditioned pipe UA {i}",()=>Eq(H5056NormativeEquationKernel.Eq67ConditionedHeatingPipeEquivalentPower(k,a,psi,1.2,12,psi,1.1,5,psi,.9),k*(a*psi*1.2+12*psi*1.1+5*psi*.9)));
    Test($"H5056 Eq68 unconditioned pipe UA {i}",()=>Eq(H5056NormativeEquationKernel.Eq68UnconditionedHeatingPipeEquivalentPower(k,a,psi,1.2,12,psi,1.1),k*(a*psi*1.2+12*psi*1.1)));
    Test($"H5056 Eq226 circulation rated catalog {i}",()=>Eq(H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(75+i,days),.001*(27+.011*(75+i))*24*days));
    Test($"H5056 Eq227 charging pump {i}",()=>Eq(H5056NormativeEquationKernel.Eq227DhwStorageChargingPumpAuxiliary(75+i,hours,days),.001*(44+.076*(75+i))*hours*days));
    Test($"H5056 Eq229 heat exchanger pump {i}",()=>Eq(H5056NormativeEquationKernel.Eq229DhwHeatExchangerPumpAuxiliary(75+i,hours,days),.005*(44+.076*(75+i))*hours*days));
    Test($"H5056 Eq243 hydronic heat {i}",()=>Eq(H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(power,hours),power*hours));
    Test($"H5056 Eq245 storage charge {i}",()=>Eq(H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(75+i,hours),.001*(44+.076*(75+i))*hours));
    var pressure=25000.0+i*1200; var flow=.0007+i*.00008;
    Test($"EN Eq20 and national H5058 Eq38 equivalence {i}",()=>Eq(D.HydraulicPowerKwFromKpaM3h(pressure/1000,flow*3600),H5058EquationKernel.Eq38StaticHydraulicPower(pressure,flow)));
    Test($"H5058 Eq39 RLT hydraulic power {i}",()=>Eq(H5058EquationKernel.Eq39RltHydraulicPower(pressure,flow),pressure*flow/1000));
    var hydraul=power*hours*k*1.25;
    Test($"H5058 Eq36 static hydraulic energy {i}",()=>Eq(H5058EquationKernel.Eq36StaticHydraulicEnergy(power,hours,k,1.25),hydraul));
    Test($"H5058 Eq37 RLT hydraulic energy {i}",()=>Eq(H5058EquationKernel.Eq37RltHydraulicEnergy(power,hours,k,1.25),hydraul));
    Test($"H5058 Eq34 static elec {i}",()=>Eq(H5058EquationKernel.Eq34StaticPumpElectricity(hydraul,3.5),hydraul*3.5));
    Test($"H5058 Eq35 RLT elec {i}",()=>Eq(H5058EquationKernel.Eq35RltPumpElectricity(hydraul,3.5),hydraul*3.5));
    Test($"H5058 Eq43 flow dimensional {i}",()=>Eq(H5058EquationKernel.Eq43StaticDesignVolumeFlow(power*100,k),power*100/(k*4.19*1000)));
    Test($"H5058 Eq44 RLT flow dimensional {i}",()=>Eq(H5058EquationKernel.Eq44RltDesignVolumeFlow(power*100,k),power*100/(k*4.19*1000)));
    var national=2.1*(.4+.6/k);
    Test($"H5058 Eq55 effort national not EN24 {i}",()=>Eq(H5058EquationKernel.Eq55StaticDistributionEffortFactor(2.1,.4,.6,k),national));
    Test($"H5058 Eq56 effort RLT {i}",()=>Eq(H5058EquationKernel.Eq56RltDistributionEffortFactor(2.1,.4,.6,k),national));
    Test($"H5058 Eq57 known efficiency {i}",()=>Eq(H5058EquationKernel.Eq57StaticPumpEfficiencyFactor(power*3,power),3));
    Test($"H5058 Eq58 known efficiency RLT {i}",()=>Eq(H5058EquationKernel.Eq58RltPumpEfficiencyFactor(power*3,power),3));
    Test($"H5058 Eq59 default efficiency {i}",()=>Eq(H5058EquationKernel.Eq59StaticDefaultPumpEfficiencyFactor(power,1.05,1.2),(1.25+Math.Sqrt(.2/power))*1.05*1.2));
    Test($"H5058 Eq60 default efficiency RLT {i}",()=>Eq(H5058EquationKernel.Eq60RltDefaultPumpEfficiencyFactor(power,1.05,1.2),(1.25+Math.Sqrt(.2/power))*1.05*1.2));
    var pumpHeat=D.RecoverablePumpHeatKwh(power*hours,.65,false);
    Test($"EN Eq32/34 recovered pump heat heating {i}",()=>{Eq(pumpHeat.ZoneHeatKwh,power*hours*.65);Eq(pumpHeat.FluidHeatKwh,power*hours*.35);});
    var cool=D.RecoverablePumpHeatKwh(power*hours,.65,true);
    Test($"EN Eq33/35 recovered pump heat cooling {i}",()=>{Eq(cool.ZoneHeatKwh,-power*hours*.65);Eq(cool.FluidHeatKwh,-power*hours*.35);});
}
Test("year 8760 running pump",()=>Eq(Enumerable.Range(0,8760).Sum(_=>D.PumpRatedEnergyKwh(.15,1)),1314));
Test("same year electricity single owner not duplicative",()=>{
 var hydraulic=D.HydraulicPowerKwFromKpaM3h(55,3.6);
 var energy=D.HydraulicEnergyKwh(hydraulic,1000,.8,1.25);
 var electricity=D.PumpElectricityKwh(energy,2.6);
 Eq(electricity,55*.001*1000*.8*1.25*2.6);
});
Test("zero-load pump with explicit runtime can still consume",()=>Eq(D.PumpRatedEnergyKwh(.05,24),1.2));
Test("zero hydraulic with national effort finite",()=>Eq(D.PumpElectricityKwh(0,3.7),0));
Test("reject NaN",()=>Reject<ArgumentOutOfRangeException>(()=>D.PumpElectricityKwh(double.NaN,1)));
Test("reject negative hours",()=>Reject<ArgumentOutOfRangeException>(()=>D.PumpRatedEnergyKwh(1,-1)));
Test("reject zero EN hydraulic denominator",()=>Reject<ArgumentOutOfRangeException>(()=>D.DesignVolumeFlowM3s(10,0,4.19,1000)));
Test("reject invalid national beta",()=>Reject<ArgumentOutOfRangeException>(()=>H5058EquationKernel.Eq55StaticDistributionEffortFactor(1,1,1,0)));
Test("reject invalid recoverable fraction",()=>Reject<ArgumentOutOfRangeException>(()=>D.RecoverablePumpHeatKwh(5,1.1,true)));
Test("reject nonfinite signed pipe T",()=>Reject<ArgumentOutOfRangeException>(()=>D.PipeSegmentSignedEnergyKwh(.2,10,0,double.NaN,1)));
Test("reject thermal overflow",()=>Reject<InvalidOperationException>(()=>D.PipeZoneHeatFlowW(double.MaxValue,double.MaxValue)));
Test("national and EN heat-flow sign are distinct",()=>{
 Eq(D.PipeSegmentSignedEnergyKwh(.2,10,0,-10,1),-.02);
 Eq(H5056NormativeEquationKernel.Eq69HeatingTemperatureDifferenceConditioned(20,30),0);
});
Console.WriteLine($"Stage7.2R3 clause-level pump and distribution numerical checks: {pass}/{pass+fail} {(fail==0?"PASS":"FAIL")}");
return fail==0?0:1;
