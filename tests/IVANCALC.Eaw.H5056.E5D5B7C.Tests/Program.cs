using System.Text.Json;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
if (args.Length != 1) throw new ArgumentException("Expected independent kernel inputs JSON");
using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));
int checks=0, cases=0;
double max=0;
foreach(var row in doc.RootElement.EnumerateArray()) {
    double R(string name)=>row.GetProperty(name).GetDouble();
    void Equal(string name, double expected, double actual) {
        double error=Math.Abs(expected-actual); max=Math.Max(max,error);
        if (!double.IsFinite(error)||error>1e-8) throw new Exception($"{row.GetProperty("mode")} {row.GetProperty("climate")} {R("month")}: {name} {expected:R} != {actual:R}"); checks++;
    }
    var bf=R("BF"); var days=R("days"); var useful=K.Eq8MonthlyUsefulDhw(R("dailyDhw"),R("BGF"),days);
    Equal("Eq8",R("usefulDhw"),useful);
    Equal("Eq44",R("dhwNominal"),K.Eq44DhwNominalPowerWithoutStorage(bf,R("dailyDhw")));
    var circ=K.Eq226DhwCirculationPumpAuxiliary(bf,days); Equal("Eq226",R("circulationAux"),circ);
    var runtime=K.Eq228Or230DhwDailyChargingRuntime(R("exchangerRuntimeNumerator"),days,R("exchangerRuntimeDenominator"));
    Equal("Eq230",R("exchangerRuntime"),runtime*days);
    var ex=K.Eq229DhwHeatExchangerPumpAuxiliary(bf,runtime,days); Equal("Eq229",R("exchangerAux"),ex);
    var tw=K.Eq38RequiredDhwEnergy(useful,0,R("recoverableDhw"),0,0,0,circ,ex); Equal("Eq38",R("requiredDhw"),tw);
    var eta=R("loss")>0 ? K.Eq17To18UtilizationFactor(K.Eq19HeatingGainLossRatio(R("loss"),R("baseGains"),R("recoverableHeating"),R("recoverableDhw"),0,0),R("parameter")) : 0;
    Equal("Eq17-19",R("utilization"),eta);
    var h=K.Eq74RequiredHeatingEnergy(R("loss"),R("emission"),R("distribution"),0,0,0,eta,R("baseGains"),R("recoverableHeating"),R("recoverableDhw"));
    Equal("Eq74",R("requiredHeating"),h);
    var hAux=K.Eq243HydronicHeatingPumpAuxiliary(K.Table56HydronicPumpPowerKilowatts(bf,70,55,false),h/R("heatingPumpRating")); Equal("Eq243",R("heatingPumpAux"),hAux);
    var combined=K.Eq98Or121SecondaryHeatExchangerLoss(h+tw); var alloc=K.Eq27And58AllocateCombinedGenerationLoss(combined,h,tw);
    Equal("Eq121 heating",R("heatingGeneration"),alloc.HeatingAllocatedLossKilowattHours); Equal("Eq121 DHW",R("dhwGeneration"),alloc.DhwAllocatedLossKilowattHours);
    Equal("Eq14",R("heb"),K.Eq14MonthlyHeatingEnergyDemand(h+alloc.HeatingAllocatedLossKilowattHours,tw+alloc.DhwAllocatedLossKilowattHours,hAux+circ+ex)); cases++;
}
if(cases!=192)throw new Exception($"Unexpected case count {cases}");
Console.WriteLine($"PASS {checks} compiled equation assertions across {cases} nonposting monthly modes; max arithmetic error {max:R}; no reference admission.");
