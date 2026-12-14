using IVANCALC.Eaw.Normative.At2025.H5056_1;
int checks=0;
foreach(var mode in Enum.GetValues<H5056BuildingDemandBoundaryMode>())
foreach(var validation in new[]{false,true})
foreach(var runtime in new[]{false,true})
foreach(var shared in new[]{false,true})
{
    var context=new H5056ExecutionContext(mode,validation,"B7H guard test") {
        DiagnosticCombinedSecondaryExchangerRuntime=runtime,DiagnosticSharedSecondaryExchangerPump=shared};
    var expected=(validation || (!runtime && mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance)) &&
        (!shared || (validation && runtime && mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance));
    bool accepted;
    try {context.Validate();accepted=true;} catch(InvalidOperationException){accepted=false;}
    if(accepted!=expected)throw new Exception($"B7H guard failed: {mode}/{validation}/{runtime}/{shared}");
    checks++;
}
var production=H5056ExecutionContext.Production;
if(production.ValidationOnlyContext || production.DiagnosticCombinedSecondaryExchangerRuntime || production.DiagnosticSharedSecondaryExchangerPump)throw new Exception("Diagnostic context leaked into production");checks++;
Console.WriteLine($"PASS {checks} compiled context assertions; shared pump cannot be admitted outside explicitly guarded validation.");
