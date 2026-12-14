using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
int checks=0;
foreach(var mode in Enum.GetValues<H5056BuildingDemandBoundaryMode>())
foreach(var validation in new[]{false,true})
foreach(var runtime in new[]{false,true})
foreach(var shared in new[]{false,true})
foreach(var rating in new[]{false,true})
{
    var context=new H5056ExecutionContext(mode,validation,"B7I guard test") {
        DiagnosticCombinedSecondaryExchangerRuntime=runtime,DiagnosticSharedSecondaryExchangerPump=shared,DiagnosticOfficeMaximumExchangerRating=rating};
    var expected=(validation || (!runtime && mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance)) &&
        (!shared || (validation && runtime && mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance)) && (!rating || shared);
    bool accepted;
    try {context.Validate();accepted=true;} catch(InvalidOperationException){accepted=false;}
    if(accepted!=expected)throw new Exception($"B7I guard failed: {mode}/{validation}/{runtime}/{shared}/{rating}");
    checks++;
}
var prod=H5056ExecutionContext.Production;
if(prod.ValidationOnlyContext || prod.DiagnosticCombinedSecondaryExchangerRuntime || prod.DiagnosticSharedSecondaryExchangerPump || prod.DiagnosticOfficeMaximumExchangerRating)throw new Exception("Diagnostic context leaked into production");checks++;
foreach(var (volume,ach,sfpClass,sfp) in new[]{(399.36,.28,H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily,750d),(6124.738464,.38,H5057SfpUsageClass.CentralMultiFamily,1250d)})
foreach(var days in new[]{28d,30d,31d})
foreach(var heat in new[]{0d,days})
{
    double p=volume*ach*sfp/3600000;
    var supply=H5057EquationKernel.Eq36To37FanPowerKilowatts(volume*ach,H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,false)!.Value);
    var extract=H5057EquationKernel.Eq36To37FanPowerKilowatts(volume*ach,H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,true)!.Value);
    var q=H5056NormativeEquationKernel.Eq244AirHeatingDistributionAuxiliary((supply+extract)*24*H5057EquationKernel.Eq3UsageDaysHeating(days,heat,days));
    if(Math.Abs(q-2*p*24*heat)>1e-10)throw new Exception("B7I fan parity");checks++;
}
Console.WriteLine($"PASS {checks} compiled context and fan equation assertions");
