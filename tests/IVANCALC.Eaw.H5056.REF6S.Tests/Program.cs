using IVANCALC.Eaw.Normative.At2025.H5056_1;
int count=0;
void Check(bool ok,string label) { if(!ok) throw new Exception(label); count++; }
void Close(double a,double b,string label) => Check(Math.Abs(a-b)<=1e-11*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))),label);
foreach(var dl in Enum.GetValues<H5056PipeLocation>())
foreach(var rl in Enum.GetValues<H5056PipeLocation>())
foreach(var cd in new[]{0.0,12.5,35.0})
foreach(var ud in new[]{0.0,21.5,45.0})
foreach(var lengths in new[]{(0.0,0.0,0.0,0.0),(10.0,20.0,4.0,8.0),(0.0,20.0,0.0,8.0),(10.0,0.0,4.0,0.0)})
{
    var (ld,lr,lc,lcr)=lengths;
    var p=H5056DhwPipeOwnership.Calculate(cd,ud,dl,rl,ld,lr,lc,lcr,.2,.24,.3,.35,1.1,1.25);
    double Expected(H5056PipeLocation loc,double dt)=>dt*((dl==loc?(ld*.2+lc*.3)*1.1:0)+(rl==loc?(lr*.24+lcr*.35)*1.25:0));
    Close(p.ConditionedWatts,Expected(H5056PipeLocation.Conditioned,cd),"conditioned ownership");
    Close(p.UnconditionedWatts,Expected(H5056PipeLocation.Unconditioned,ud),"unconditioned ownership");
    var r=H5056DhwPipeMonthReceipt.Create(1,3,744,.75,cd,ud,dl,rl,ld,lr,lc,lcr,.2,.24,.3,.35,1.1,1.25);
    Close(r.ConditionedKWh,p.ConditionedWatts*3*744*.75/1000,"conditioned receipt");
    Close(r.UnconditionedKWh,p.UnconditionedWatts*3*744*.75/1000,"unconditioned receipt");
}
foreach(var c in new[]{0.0,1.0,33.1,120.0}) foreach(var s in new[]{0.0,2.0,43.2}) foreach(var d in new[]{0.0,31.0}) {
    var exact=H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(c,s,d>0?c:0,d>0?s:0);
    var bounds=H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(c,s,d,31,true);
    Check(bounds.Exact,"full/zero period"); Close(exact,bounds.MinimumKilowattHours,"Eq23 common");
}
foreach(var p in new[]{.5,1.2,5.0,20.0}) {
    var a=H5056ChpSourceSemantics.Table68FuelCellFullLoad(p);
    Close(a.ElectricalEfficiency/a.ThermalEfficiency,H5056ChpElectricalRatioAuthority.Ratio(36.4),"Table68 common constant");
}
Check(!H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.EfhHydrogenFuelCell),"T59 remains blocked");
foreach(var level in Enum.GetValues<H5056ClosureLevel>())
foreach(var allowed in new[]{false,true})
foreach(var source in new[]{false,true})
foreach(var validation in new[]{false,true})
{
    var catalog=new H5056SourceReadiness(level,allowed,"source",new[]{"existing"},"catalog");
    var actual=catalog.WithRuntimeEvidence(source,validation);
    Check(actual.Level<=catalog.Level,"runtime never promotes");
    Check(actual.ExecutionAllowed==allowed,"runtime evidence not route eligibility");
    Check(actual.OpenFindings.Contains("existing"),"existing finding retained");
    Check(actual.NormativelyClosed==(source&&!validation&&catalog.NormativelyClosed),"runtime closure gate");
    Check(actual.OpenFindings.Contains("H5056_RUNTIME_SOURCE_OPEN")==!source,"runtime source finding");
    Check(actual.OpenFindings.Contains("H5056_VALIDATION_ONLY_CONTEXT")==validation,"validation-only finding");
}
Check(H5056ExecutionProfiles.ValidationOnlyExecutionProfileId!=H5056ExecutionProfiles.ReconciledProduction.ProfileId,"distinct execution profiles");
Console.WriteLine($"PASS REF6S {count} checks");
