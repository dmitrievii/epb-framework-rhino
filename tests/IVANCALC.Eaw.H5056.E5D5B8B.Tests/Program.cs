using IVANCALC.Eaw.Normative.At2025.H5056_1;
int checks=0;
foreach(var mode in Enum.GetValues<H5056BuildingDemandBoundaryMode>())
foreach(var validation in new[]{false,true})
foreach(var runtime in new[]{false,true})
foreach(var shared in new[]{false,true})
foreach(var rating in new[]{false,true})
foreach(var boiler in new[]{false,true})
{
    var context=new H5056ExecutionContext(mode,validation,"B8B guard test") {
        DiagnosticCombinedSecondaryExchangerRuntime=runtime,DiagnosticSharedSecondaryExchangerPump=shared,DiagnosticOfficeMaximumExchangerRating=rating,
        DiagnosticCombinedBoilerAuxiliaryOwnership=boiler};
    var physical=mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance;
    var expected=(validation || (!runtime && physical)) && (!shared || (validation && runtime && physical)) && (!rating || shared) &&
        (!boiler || (validation && physical && !runtime && !shared && !rating));
    bool accepted;
    try {context.Validate();accepted=true;} catch(InvalidOperationException){accepted=false;}
    if(accepted!=expected)throw new Exception($"B8B guard failed: {mode}/{validation}/{runtime}/{shared}/{rating}/{boiler}");
    checks++;
}
if(H5056ExecutionContext.Production.DiagnosticCombinedBoilerAuxiliaryOwnership)throw new Exception("B8B production leak");checks++;
Console.WriteLine($"PASS {checks} compiled context assertions");
