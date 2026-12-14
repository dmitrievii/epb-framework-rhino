using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

int p=0;void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}void T<T>(Action a,string n)where T:Exception{try{a();}catch(T){p++;return;}throw new Exception("FAIL expected "+typeof(T).Name+" "+n);}
EpbSourceReference S()=>new("GH-P719","GH Phase7.19 fixture",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
const double hci=2.5,hri=5.13,hce=20,hre=4.14,u=1.2,g=.35;var rc=1/u-1/(hci+hri)-1/(hce+hre);var h=1/rc;
var table8=new Iso52016Part3Table8DetailedStateInput("D",2,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,h)},hce,hre,new[]{.02,.01},g,.6);var snap=new Iso52016Part3DetailedPropertySnapshot(table8,new[]{7000d,7000d},"GH_TEST_M2_8");var detailed=new Iso52016Part3DetailedAdaptiveStateBinding("W1",1,1,new Iso52016Part3FixedDetailedPropertyProvider(snap));

var stateComponent=new ActivelyVentilatedFacadeStateComponent();R(stateComponent.Name=="AVF State — Validation","AVF state component name");R(stateComponent.Category=="EAW"&&stateComponent.SubCategory=="04 Adaptive","AVF state category");R(stateComponent.Params.Input.Count==20&&stateComponent.Params.Output.Count==2,"AVF state contract");
var stateDa=new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_II").WithInput(2,"AVF_MECH").WithInput(3,"MECH-II").WithInput(7,.10).WithInput(8,.10).WithInput(9,new[]{0d,0d}).WithInput(10,3d).WithInput(11,10d).WithInput(17,true).WithInput(18,"GH_FIXED_M2_8").WithInput(19,"fixture");stateComponent.TestSolve(stateDa);R(stateDa.Data[0] is Iso52016Part3AvfStateBinding { AvfModeIdentifier:"AVF_II" },"AVF state functional output");

Iso52016Part3AvfStateBinding B(string mode,double qv,double zone=0,double aux=0)=>new("W1",mode,"AVF_MECH",new(mode,null,mode=="AVF_BUF"?0:.1),detailed,new Iso52016Part3FixedAvfPhysicsProvider("GH_"+mode,new(qv,new[]{0d,0d},zone,aux,20,.2,2,false,false,true,"GH fixture")));
var states=new[]{B("AVF_BUF",0),B("AVF_IE",.1,-2,5),B("AVF_EI",.2,2,6),B("AVF_II",.3,3,10),B("AVF_EE",.4,0,8)};
var controlComponent=new ActivelyVentilatedFacadeControlComponent();R(controlComponent.Name=="AVF Control — Validation","AVF control component name");R(controlComponent.Category=="EAW"&&controlComponent.SubCategory=="04 Adaptive","AVF control category");R(controlComponent.Params.Input.Count==17&&controlComponent.Params.Output.Count==2,"AVF control contract");
GH_TestDataAccess ControlData(string first="AVF_II")=>new GH_TestDataAccess().WithInput(0,states).WithInput(1,new[]{"DA","DA"}).WithInput(2,new[]{"HE","HE"}).WithInput(3,new[]{"RL","RL"}).WithInput(7,first).WithInput(8,"AVF_II").WithInput(9,"AVF_EE").WithInput(10,"AVF_II").WithInput(11,"AVF_EE").WithInput(12,"AVF_II").WithInput(13,"AVF_EE").WithInput(14,"AVF_II");
var controlDa=ControlData();controlComponent.TestSolve(controlDa);var plan=controlDa.Data[0] as Iso52016Part3AvfControlPlan??throw new Exception("AVF Control did not output plan");R(plan.ControlSignals.Count==2&&plan.PreferredModeByTable34RuleId.Count==8,"AVF control functional output");T<InvalidOperationException>(()=>controlComponent.TestSolve(ControlData("AVF_EE")),"invalid Table34 candidate fails closed");

var balance=new EpbThermalBalanceComponent();R(balance.Params.Input[4].Description.Contains("AVF",StringComparison.OrdinalIgnoreCase),"thermal balance AVF input contract");
Iso52016HourlySolverInput Input(){var zone=new Iso52016ZoneInput("Z",50,500000,5,.4,.1,1,1,10000,10000);var el=new Iso52016ElementInput("W1",Iso52016ElementKind.TransparentExterior,10,null,u,0,Iso52016MassDistributionClass.D,0,g,hci,hri,hce,hre,.5,"S");var b=new Iso52016HourlyBoundaryInput(new[]{3600d,3600d},new[]{10d,10d},new[]{10d,10d},new[]{0d,0d},new[]{100d,100d},new[]{20d,20d},new[]{26d,26d},new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{200d,200d}}},new[]{1,1});return new(zone,new[]{el},b,0,2,21,S());}
var balDa=new GH_TestDataAccess().WithInput(0,new object[]{Input()}).WithInput(1,"ISO52016").WithInput(2,"HOURLY").WithInput(4,plan).WithInput(5,true);balance.TestSolve(balDa);R(balDa.Data[0] is IVANCALC.Epb.Core.Building.EpbThermalBalanceResult,"thermal balance executes AVF plan");R(balDa.Data[2] is IEnumerable<string> diag&&diag.Any(x=>x.Contains("Part3-AVF",StringComparison.Ordinal)),"thermal balance AVF diagnostics");
T<InvalidOperationException>(()=>balance.TestSolve(new GH_TestDataAccess().WithInput(0,new object[]{Input()}).WithInput(1,"ISO52016").WithInput(2,"MONTHLY").WithInput(4,plan).WithInput(5,true)),"AVF hourly-only fail closed");
R(new DetailedAdaptiveEnvelopeStateComponent().Name=="Detailed State Override","Phase7.18 GH surface preserved");

if(p!=14)throw new Exception($"FAIL expected 14 GH Phase7.19 checks got {p}");Console.WriteLine($"GRASSHOPPER PHASE 7.19 AVF PRODUCTION SURFACE TESTS PASS: {p} checks");
