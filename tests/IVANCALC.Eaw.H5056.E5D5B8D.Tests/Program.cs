using IVANCALC.Eaw.Normative.At2025.H5056_1;
int checks=0;
foreach(var mode in Enum.GetValues<H5056BuildingDemandBoundaryMode>())
foreach(var validation in new[]{false,true})
foreach(var runtime in new[]{false,true})
foreach(var shared in new[]{false,true})
foreach(var rating in new[]{false,true})
foreach(var boiler in new[]{false,true})
foreach(var cycling in new[]{false,true})
foreach(var bounded in new[]{false,true})
foreach(var local in new[]{false,true})
{
    var context=new H5056ExecutionContext(mode,validation,"B8D guard test") {
        DiagnosticCombinedSecondaryExchangerRuntime=runtime,DiagnosticSharedSecondaryExchangerPump=shared,DiagnosticOfficeMaximumExchangerRating=rating,
        DiagnosticCombinedBoilerAuxiliaryOwnership=boiler,DiagnosticStoredCombinedBoilerSharedCycling=cycling,
        DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime=bounded,DiagnosticInstantaneousCombinedBoilerLocalTopology=local};
    var physical=mode==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance;
    var expected=(validation || (!runtime && physical)) && (!shared || (validation && runtime && physical)) && (!rating || shared) &&
        (!boiler || (validation && physical && !runtime && !shared && !rating)) && (!(cycling||bounded)||boiler) && (!local || (boiler && !cycling && !bounded));
    bool accepted;
    try {context.Validate();accepted=true;} catch(InvalidOperationException){accepted=false;}
    if(accepted!=expected)throw new Exception($"B8D guard failed: {mode}/{validation}/{runtime}/{shared}/{rating}/{boiler}/{cycling}/{bounded}/{local}");
    checks++;
}
var prod=H5056ExecutionContext.Production;
if(prod.DiagnosticCombinedBoilerAuxiliaryOwnership||prod.DiagnosticStoredCombinedBoilerSharedCycling||prod.DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime||prod.DiagnosticInstantaneousCombinedBoilerLocalTopology)throw new Exception("B8D production leak");checks++;
int tableChecks=0;
foreach(var bf in new[]{10d,153.6,2355.66864,10000d})
foreach(var t in new[]{0d,4.999,5d,5.001,9.151249737843552,10.939534883720933,14.999,15d,15.001,30d})
{
    var raw=150/Math.Pow(1.25*bf,.9);
    var expected=Math.Min(.5,raw*Math.Clamp((15-t)/10,0,1));
    var actual=H5056NormativeEquationKernel.Table35HeatingCyclingFactorWithFinalCap(bf,t);
    if(Math.Abs(actual-expected)>1e-14)throw new Exception("Table35 final cap failure");tableChecks++;
}
if(H5056NormativeEquationKernel.Table35HeatingCyclingFactorWithFinalCap(153.6,10.939534883720933)!=.5 || H5056NormativeEquationKernel.Table35HeatingCyclingFactor(153.6,10.939534883720933)!=.5)throw new Exception("B10 canonical Table35 EFH parity failed");tableChecks++;
foreach(var bad in new[]{double.NaN,double.NegativeInfinity,-1d}){
    bool rejected=false;try{H5056NormativeEquationKernel.Table35HeatingCyclingFactorWithFinalCap(153.6,bad);}catch(ArgumentException){rejected=true;}
    if(!rejected)throw new Exception("Table35 nonphysical input accepted");tableChecks++;
}
Console.WriteLine($"PASS {checks} compiled context assertions; {tableChecks} Table35 assertions");

var guarded=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B8D test") {DiagnosticCombinedBoilerAuxiliaryOwnership=true,DiagnosticInstantaneousCombinedBoilerLocalTopology=true};
var method=typeof(H5056ExecutionContext).GetMethod("RequireB8DDefinition",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
int definitionChecks=0;
foreach(var preset in Enum.GetValues<H5056HeatingDhwPreset>())
foreach(double? count in new double?[]{null,0,1,35,36,37})
foreach(var authored in new[]{false,true})
foreach(var reference in new[]{false,true})
{
    var definition=new H5056HeatingDhwDefinition(default,preset,"B8D test",authored?new H5056SystemOverrides():null){UseOibReferenceBoilerCoefficients=reference};
    bool expected=!authored&&!reference&&((preset==H5056HeatingDhwPreset.EfhGasCombination70_55&&count is null or 1)||(preset==H5056HeatingDhwPreset.MfhGasCombinationPost1994&&count==36));
    bool actual;
    try{method.Invoke(guarded,new object?[]{definition,count});actual=true;}catch(System.Reflection.TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){actual=false;}
    if(actual!=expected)throw new Exception($"B8D definition guard failed: {preset}/{count}/{authored}/{reference}");definitionChecks++;
}
Console.WriteLine($"PASS {definitionChecks} definition and Annex D scope assertions");
