using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using IVANCALC.Epb.Iso52022;

int p=0;void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}void T<T>(Action a,string n) where T:Exception{try{a();}catch(T){p++;return;}throw new Exception($"FAIL expected {typeof(T).Name}: {n}");}
EpbSourceReference S()=>new("E3_FIXTURE","Stage E3 fixture",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
const double hci=2.5,hri=5.13,hce=20,hre=4.14,u=1.2,g=.35;var rc=1/u-1/(hci+hri)-1/(hce+hre);var h=1/rc;
var table8=new Iso52016Part3Table8DetailedStateInput("D",2,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,h)},hce,hre,new[]{.02,.01},g,.6);
var snap=new Iso52016Part3DetailedPropertySnapshot(table8,new[]{7000d,7000d},"E3_DETAIL");var detailed=new Iso52016Part3DetailedAdaptiveStateBinding("W1",1,1,new Iso52016Part3FixedDetailedPropertyProvider(snap));
EpbBidirectionalOpticalProperties O(double t,double r)=>new(t,t,r,r);var a=new Iso52022OpticalLayer("A",O(.75,.1),O(.75,.1),0,.84,.84,S());var b=new Iso52022OpticalLayer("B",O(.7,.12),O(.7,.12),0,.84,.84,S());var gap=new Iso52022GasGap("gap",.05,2,1,"air",Iso52022GapVentilationKind.Unventilated);var sys=new Iso52022SystemDefinition("avf",new[]{a,b},new[]{gap},0);
Iso52016HourlyDetailedPropertyObservation Obs()=>new(0,0,0,new(0,10,21,21,21,0),new Dictionary<string,IReadOnlyList<double>>{{"W1",new[]{21d,21d}}});

var c=new ActiveFacadeComponent();
R(c.Name=="Active Facade"&&c.Exposure==GH_Exposure.quarternary,"Active Facade grouped in Adaptive / Active Facade");
R(c.Category=="EAW"&&c.SubCategory=="04 Adaptive","Active Facade palette grouping");
R(c.Params.Input.Count==11&&c.Params.Output.Count==3,"Active Facade compact physical contract");
foreach(var forbidden in new[]{"Resolved qV","Node Heat Flux","Zone Convective Heat Flux","Cavity Temperature","Cavity Velocity","Pressure Difference","Buoyancy Resolved","Wind Pressure Resolved","Mechanical Flow Resolved"})R(c.Params.Input.All(x=>!x.Name.Equals(forbidden,StringComparison.OrdinalIgnoreCase)),"normal AVF omits calculated input "+forbidden);

var bufDa=new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_BUF").WithInput(2,"AVF_MECH");c.TestSolve(bufDa);var buf=(Iso52016Part3AvfStateBinding)bufDa.Data[0]!;
R(buf.PhysicsProvider is Iso52016Part3BufferAvfPhysicsProvider&&buf.VentilationInput.MechanicalAirFlowRateCubicMetresPerSecond==0,"BUF uses runtime zero-flow provider, not user-resolved qV");
var bufR=buf.PhysicsProvider.Resolve(new("W1","AVF_BUF",buf.VentilationTypeIdentifier,buf.VentilationInput,null,200,snap,Obs()));R(bufR.VentilationAirFlowRateCubicMetresPerSecond==0&&bufR.AdditionalNodeHeatFluxWattsPerSquareMetre.All(x=>x==0)&&bufR.AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre==0,"BUF runtime contribution is zero");

var natDa=new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_II").WithInput(2,"AVF_NAT").WithInput(3,sys).WithInput(4,"EXTERNAL").WithInput(5,new[]{"outer","outer"}).WithInput(6,new[]{"bottom","top"}).WithInput(7,new[]{.02,.02}).WithInput(10,"physical fixture");c.TestSolve(natDa);var nat=(Iso52016Part3AvfStateBinding)natDa.Data[0]!;
R(nat.PhysicsProvider is Iso52016Part3Iso52022AvfPhysicsProvider&&natDa.Data[1]?.ToString()=="AVF_NATIVE_NAT_STACK_ONLY","II+NAT routes to native M2-8 capability");
var natR=nat.PhysicsProvider.Resolve(new("W1","AVF_II","AVF_NAT",nat.VentilationInput,new(2,90,.25),200,snap,Obs()));R(double.IsFinite(natR.VentilationAirFlowRateCubicMetresPerSecond)&&natR.BuoyancyResolved&&!natR.WindPressureResolved,"native NAT computes qV/stack but does not claim wind pressure");

var mechDa=new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_EE").WithInput(2,"AVF_MECH").WithInput(3,sys).WithInput(4,"EXTERNAL").WithInput(8,.01).WithInput(9,500d);c.TestSolve(mechDa);var mech=(Iso52016Part3AvfStateBinding)mechDa.Data[0]!;
R(mechDa.Data[1]?.ToString()=="AVF_NATIVE_MECH","EE+MECH native capability");var mechR=mech.PhysicsProvider.Resolve(new("W1","AVF_EE","AVF_MECH",mech.VentilationInput,null,200,snap,Obs()));R(Math.Abs(mechR.VentilationAirFlowRateCubicMetresPerSecond-.01)<1e-8&&mechR.MechanicalFlowResolved&&Math.Abs(mechR.AuxiliaryElectricPowerWatts-5)<1e-5,"mechanical qV and auxiliary are runtime-resolved from physical declaration");

T<NotSupportedException>(()=>c.TestSolve(new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_II").WithInput(2,"AVF_HYB").WithInput(3,sys).WithInput(5,new[]{"outer","outer"}).WithInput(6,new[]{"bottom","top"}).WithInput(7,new[]{.02,.02}).WithInput(8,.01)),"HYB native fail closed");
T<NotSupportedException>(()=>c.TestSolve(new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_IE").WithInput(2,"AVF_NAT").WithInput(3,sys).WithInput(5,new[]{"outer","outer"}).WithInput(6,new[]{"bottom","top"}).WithInput(7,new[]{.02,.02})),"IE through-flow native fail closed");
T<NotSupportedException>(()=>c.TestSolve(new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_EI").WithInput(2,"AVF_MECH").WithInput(3,sys).WithInput(8,.01)),"EI through-flow native fail closed");
T<NotSupportedException>(()=>c.TestSolve(new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_II").WithInput(2,"AVF_NAT").WithInput(5,new[]{"outer","outer"}).WithInput(6,new[]{"bottom","top"}).WithInput(7,new[]{.02,.02})),"native II requires physical M2-8 system");
T<ArgumentException>(()=>c.TestSolve(new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_II").WithInput(2,"AVF_NAT").WithInput(3,sys)),"NAT requires physical opening geometry");
T<ArgumentException>(()=>c.TestSolve(new GH_TestDataAccess().WithInput(0,detailed).WithInput(1,"AVF_EE").WithInput(2,"AVF_MECH").WithInput(3,sys)),"MECH requires declared mechanical airflow");

var oldState=new ActivelyVentilatedFacadeStateComponent();R(oldState.Exposure==GH_Exposure.hidden&&oldState.SubCategory=="04 Adaptive","resolved AVF state binding retained only in Adaptive AVF validation surface");
R(oldState.Params.Input.Any(x=>x.Name=="Resolved qV")&&oldState.Params.Input.Any(x=>x.Name=="Pressure Difference"),"validation compatibility route preserves already-resolved physics inputs");
var oldControl=new ActivelyVentilatedFacadeControlComponent();R(oldControl.Exposure==GH_Exposure.hidden&&oldControl.SubCategory=="04 Adaptive","explicit hourly AVF control grouped as Adaptive AVF advanced route");

var multi=new Iso52022SystemDefinition("multi",new[]{a,b,a},new[]{gap,gap with{Id="gap2"}},0);var cap=Iso52016Part3AvfNativeCapability.Evaluate("AVF_II","AVF_NAT",multi);R(!cap.IsSupported&&cap.Code=="AVF_NATIVE_SINGLE_GAP_REQUIRED","multi-gap physical system fails closed");
R(Iso52016Part3AvfNativeCapability.Evaluate("AVF_BUF","AVF_MECH",null).IsSupported,"BUF requires no external airflow solver");

Console.WriteLine($"STAGE E E3 AVF PHYSICAL AUTHORING TESTS PASS: {p} checks");
