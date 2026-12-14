using IVANCALC.Eaw.BuildingIntegration;
using K = IVANCALC.Eaw.BuildingIntegration.En16798Part7NativeAirflowKernel;

var tests = 0;
void Check(bool ok, string name) { tests++; if (!ok) throw new InvalidOperationException("FAIL: " + name); }
void Close(double a, double b, double tol, string name) => Check(Math.Abs(a-b) <= tol, name + $" [{a} != {b}]");
void Reject(Action action, string name)
{
    var rejected = false;
    try { action(); } catch (ArgumentException) { rejected = true; } catch (InvalidOperationException) { rejected = true; }
    Check(rejected, name);
}
var paths = new[] { new K.LeakagePath("ENVELOPE-1", 0, 100, 0.65, "EN16798-7_EQ62_TEST") };
K.ZoneHourInput Make(int hour, string scenario, double supply=100, double extract=0,
    double lower=-40, double upper=40, double massTol=1e-7) => new(
        "ZONE-1", hour, scenario, 1.20, 1.18, paths,
        new[] { new K.PrescribedMassPath("MECH-SUPPLY", supply, K.PrescribedAirflowKind.MechanicalSupply,"M5-6_SOURCE"),
                new K.PrescribedMassPath("MECH-EXTRACT", -extract, K.PrescribedAirflowKind.MechanicalExtract,"M5-6_SOURCE") },
        lower, upper, massTol, 1e-12, 128);

Close(K.LeakageVolumeFlowM3PerHour(100, 4, 0.65), 100*Math.Pow(4, 0.65), 1e-10, "Eq62-positive");
Close(K.LeakageVolumeFlowM3PerHour(100, -4, 0.65), -100*Math.Pow(4, 0.65), 1e-10, "Eq62-negative");
Close(K.SignedMassFlowKgPerHour(10, 1.2, 1.18), 12, 1e-12, "Eq65");
Close(K.SignedMassFlowKgPerHour(-10, 1.2, 1.18), -11.8, 1e-12, "Eq66");
var a=K.Solve(Make(0,"SITE"));
Check(a.Converged && a.MassBalanceWithinSpecifiedTolerance, "pressure-converged");
Close(a.ReferencePressurePa,0.7751973811537027,2e-8,"Python-reference-positive-pressure");
Close(a.MassBalanceResidualKgPerHour,0,1e-7,"Eq67-balance");
Close(a.MechanicalSupplyM3PerHour,100/1.2,1e-9,"mechanical-volume");
Close(a.EnvelopeOutflowM3PerHour,100/1.18,1e-5,"envelope-exhaust-volume");
Close(a.EnvelopeOutdoorInflowM3PerHour,0,1e-12,"no envelope inflow");
Check(a.ReferencePressurePa>0,"positive-zone-pressure");
Check(a.Paths.Count==3,"path-identity");
var b=K.Solve(Make(0,"REFERENCE", 0,100));
Check(b.ReferencePressurePa<0,"mechanical-extract-induced-infiltration");
Close(b.ReferencePressurePa,-0.755409945268184,2e-8,"Python-reference-negative-pressure");
Check(b.EnvelopeOutdoorInflowM3PerHour>0,"infiltration-is-separate");
Close(b.MechanicalSupplyM3PerHour,0,1e-12,"no-mechanical-supply");
for(var i=0;i<8760;i++) Check(K.Solve(Make(i,"SITE")).Converged,"8760-hour pressure solve");
for(var i=0;i<8784;i++) Check(K.Solve(Make(i,"REFERENCE")).Converged,"8784-hour pressure solve");
Reject(()=> K.Solve(Make(0,"SITE",100,0,-10,0)),"unbracketed");
Reject(()=> K.Solve(Make(0,"SITE",100,0,-40,40,1e-24)),"numerical-nonconvergence");
Reject(()=> K.LeakageVolumeFlowM3PerHour(10,1,0),"invalid-flow-exponent");
Reject(()=> K.Solve(Make(0,"SITE") with { LeakagePaths = new[]{paths[0],paths[0]} }),"duplicate-ID");
Reject(()=> K.Solve(Make(0,"SITE") with { OutdoorAirDensityKgPerM3 = -1 }),"bad-density");
Reject(()=> K.Solve(Make(0,"SITE") with { LeakagePaths = Array.Empty<K.LeakagePath>() }),"underdetermined-pressure");
Reject(()=> K.Solve(Make(0,"SITE") with { PrescribedMassPaths = new[] {
    new K.PrescribedMassPath("MECH-SUPPLY",-1,K.PrescribedAirflowKind.MechanicalSupply,"invalid") } }),"wrong-sign-supply");
Console.WriteLine($"EN16798-7 selected single-zone C# source tests PASS ({tests} assertions)");

Console.WriteLine($"EN16798-7 expanded Method1 PASS ({ExpandedMethod1Tests.Execute()} assertions)");
Console.WriteLine($"EN16798-7 additional equations PASS ({AuxiliaryOperatorTests.Execute()} assertions)");
Console.WriteLine($"EN16798-7 verification interfaces PASS ({VerificationInterfaceTests.Execute()} assertions)");
