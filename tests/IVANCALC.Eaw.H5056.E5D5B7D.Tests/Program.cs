using IVANCALC.Eaw.Normative.At2025.H5056_1;
var checks=0;
foreach(var mode in Enum.GetValues<H5056BuildingDemandBoundaryMode>())
foreach(var validation in new[]{false,true})
foreach(var candidate in new[]{false,true})
{
    var context=new H5056ExecutionContext(mode,validation,"B7D guard test") {DiagnosticCombinedSecondaryExchangerRuntime=candidate};
    var expected=validation || (!candidate && mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance);
    bool accepted;
    try {context.Validate();accepted=true;} catch(InvalidOperationException){accepted=false;}
    if(accepted!=expected)throw new Exception("Validation-only runtime guard failed"); checks++;
}
if(H5056ExecutionContext.Production.DiagnosticCombinedSecondaryExchangerRuntime || H5056ExecutionContext.Production.ValidationOnlyContext)throw new Exception("Production context leaked diagnostic flag");checks++;
Console.WriteLine($"PASS {checks} compiled context guard assertions; diagnostic route is validation-only.");
