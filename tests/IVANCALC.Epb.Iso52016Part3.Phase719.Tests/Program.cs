using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using IVANCALC.Epb.Iso52022;

var p=0;void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}void N(double a,double b,double t,string n){if(double.IsNaN(a)||Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a:R} vs {b:R}");p++;}void T<T>(Action a,string n)where T:Exception{try{a();}catch(T){p++;return;}throw new Exception("FAIL expected "+typeof(T).Name+" "+n);}
EpbSourceReference S(string id="TEST")=>new(id,"test",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);

R(Iso52016Part3NormativeCoverage.AvfM2_8PhysicsCouplingComplete,"coverage M2-8 AVF coupling");
R(Iso52016Part3NormativeCoverage.NativeIso52022AvfBridgeAvailable,"coverage native ISO52022 bridge");
R(!Iso52016Part3NormativeCoverage.AvfAirflowPressureBuoyancyCavitySolverComplete,"universal solver deliberately not claimed");
R(Iso52016Part3AdaptiveReferenceData.AvfRules.Count==8,"Table 34 eight rules");
R(Iso52016Part3AvfControlPlan.CanonicalMode("AVF-IE")=="AVF_IE","canonical mode");

const double hci=2.5,hri=5.13,hce=20,hre=4.14,u=1.2,g=.35;var rc=1/u-1/(hci+hri)-1/(hce+hre);var h=1/rc;
Iso52016Part3DetailedPropertySnapshot Snap(string id="avf-base")=>new(new Iso52016Part3Table8DetailedStateInput(id,2,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,h)},hce,hre,new[]{.02,.01},g,.6),new[]{7000d,7000d},"TEST_M2_8");
var detailedProvider=new Iso52016Part3FixedDetailedPropertyProvider(Snap());
Iso52016Part3Table9VentilationStateInput V(string id,double? mech=null,bool nat=false)=>new(id,nat?new[]{new Iso52016Part3NaturalVentOpening("outer","bottom",.02),new Iso52016Part3NaturalVentOpening("outer","top",.02)}:null,mech);
Iso52016Part3AvfStateBinding B(string mode,string vent,double qv,double zone=0,double aux=0,bool nat=false,double? mech=.1,IIso52016Part3AvfPhysicsProvider? provider=null)=>new("W1",mode,vent,V(mode,mech,nat),new("W1",1,1,detailedProvider),provider??new Iso52016Part3FixedAvfPhysicsProvider("FIXED_"+mode,new(qv,new[]{0d,0d},zone,aux,20,0.2,2,false,false,vent=="AVF_MECH","fixture")));
var modes=new[]{B("AVF_BUF","AVF_MECH",0,mech:0),B("AVF_IE","AVF_MECH",.1,-2,5),B("AVF_EI","AVF_MECH",.2,2,6),B("AVF_II","AVF_MECH",.3,3,10),B("AVF_EE","AVF_MECH",.4,0,8)};var cat=new Iso52016Part3AvfStateCatalog(modes);
R(cat.Bindings.Count==5,"all five AVF state identities");
T<InvalidOperationException>(()=>B("AVF_BUF","AVF_MECH",.01,mech:0).PhysicsProvider.Resolve(new("W1","AVF_BUF","AVF_MECH",V("x",0),null,200,Snap(),Obs())).Validate(2,"AVF_BUF"),"BUF nonzero qV fail closed");
T<ArgumentException>(()=>new Iso52016Part3AvfStateBinding("W1","AVF_II","AVF_NAT",V("n",null,false),new("W1",1,1,detailedProvider),modes[3].PhysicsProvider).Validate(),"NAT openings required");
T<ArgumentException>(()=>new Iso52016Part3AvfStateBinding("W1","AVF_II","AVF_MECH",V("m",null,false),new("W1",1,1,detailedProvider),modes[3].PhysicsProvider).Validate(),"MECH qV required");
T<InvalidOperationException>(()=>new Iso52016Part3AvfStateBinding("W1","AVF_II","AVF_HYB",V("h",.1,false),new("W1",1,1,detailedProvider),modes[3].PhysicsProvider).Validate(),"HYB natural+mechanical required");

Iso52016HourlySolverInput Input(int hours=2,double outside=10)
{
    var zone=new Iso52016ZoneInput("Z",50,500000,5,.4,.1,1,1,10000,10000);var el=new Iso52016ElementInput("W1",Iso52016ElementKind.TransparentExterior,10,null,u,0,Iso52016MassDistributionClass.D,0,g,hci,hri,hce,hre,.5,"S");var boundary=new Iso52016HourlyBoundaryInput(Enumerable.Repeat(3600d,hours).ToArray(),Enumerable.Repeat(outside,hours).ToArray(),Enumerable.Repeat(outside,hours).ToArray(),Enumerable.Repeat(0d,hours).ToArray(),Enumerable.Repeat(100d,hours).ToArray(),Enumerable.Repeat(20d,hours).ToArray(),Enumerable.Repeat(26d,hours).ToArray(),new Dictionary<string,IReadOnlyList<double>>{{"S",Enumerable.Repeat(200d,hours).ToArray()}},Enumerable.Repeat(1,hours).ToArray());return new(zone,new[]{el},boundary,0,hours,21,Iso52016Standard.Source("6.5"));
}
Iso52016HourlyDetailedPropertyObservation Obs(int step=0,double outside=10,double op=21)=>new(step,0,0,new(step,outside,op,op,op,0),new Dictionary<string,IReadOnlyList<double>>{{"W1",new[]{21d,21d}}});
Dictionary<string,string> Pref(string heRl="AVF_II",string heRh="AVF_II",string coOut="AVF_EE",string coIn="AVF_II",string coRh="AVF_EE")=>new(StringComparer.Ordinal){["T34-DA-HE-RL"]=heRl,["T34-DA-HE-RH"]=heRh,["T34-DA-CO-RL-HFLOUT"]=coOut,["T34-DA-CO-RL-HFLIN"]=coIn,["T34-DA-CO-RH"]=coRh,["T34-NI-HE"]=heRl,["T34-NI-CO-HFLOUT"]=coOut,["T34-NI-CO-HFLIN"]=coIn};
Iso52016Part3HourlyControlSignal Sig(string day="DA",string hc="HE",string rad="RL")=>new(day,hc,rad,"OCC-AW","GN","LN",IncidentSolarIrradianceWattsPerSquareMetre:200);
var input=Input();var sigs=new[]{Sig(),Sig()};var plan=new Iso52016Part3AvfControlPlan(cat,sigs,Pref());plan.ValidateFor(input);R(true,"AVF plan preflight");
T<InvalidOperationException>(()=>new Iso52016Part3AvfControlPlan(cat,sigs,new Dictionary<string,string>()).ValidateFor(input),"all Table34 preferences required");
var badPref=Pref();badPref["T34-DA-HE-RL"]="AVF_EE";T<InvalidOperationException>(()=>new Iso52016Part3AvfControlPlan(cat,sigs,badPref).ValidateFor(input),"candidate restriction");
var catMissing=new Iso52016Part3AvfStateCatalog(modes.Where(x=>x.AvfModeIdentifier!="AVF_EE"));T<InvalidOperationException>(()=>new Iso52016Part3AvfControlPlan(catMissing,sigs,Pref()).ValidateFor(input),"every selected physical mode required per element");
var natCat=new Iso52016Part3AvfStateCatalog(new[]{B("AVF_II","AVF_NAT",.1,nat:true,mech:null),B("AVF_EE","AVF_NAT",.1,nat:true,mech:null)});T<InvalidOperationException>(()=>new Iso52016Part3AvfControlPlan(natCat,sigs,Pref()).ValidateFor(input),"NAT climate rows required");

var integrated=Iso52016Part3AvfInteractiveIntegration.Calculate(input,plan);R(integrated.ControlTrace.Count==2,"trace count");R(integrated.ControlTrace.All(x=>x.Table34RuleId=="T34-DA-HE-RL"),"Table34 rule selection");R(integrated.ControlTrace.All(x=>x.AvfModeIdentifier=="AVF_II"),"explicit II mode selection");N(integrated.ControlTrace[0].AirFlowRateCubicMetresPerSecondByElement["W1"],.3,1e-12,"qV trace propagation");R(integrated.ControlTrace[0].PhysicsProviderByElement["W1"]=="FIXED_AVF_II","provider provenance");N(integrated.HourlySolverResult.AdaptiveEnvelopeAuxiliaryPowerWatts![0],10,1e-12,"aux power hourly");N(integrated.HourlySolverResult.AnnualAdaptiveEnvelopeAuxiliaryElectricityKilowattHours,.02,1e-12,"aux electricity integration");R(integrated.HourlySolverResult.Diagnostics.Any(x=>x.Contains("AVF",StringComparison.OrdinalIgnoreCase)),"Part1 AVF diagnostic");
var zeroModes=modes.Select(x=>x with{PhysicsProvider=new Iso52016Part3FixedAvfPhysicsProvider("ZERO_"+x.AvfModeIdentifier,new(x.AvfModeIdentifier=="AVF_BUF"?0:.3,new[]{0d,0d},0,0))}).ToArray();var zero=Iso52016Part3AvfInteractiveIntegration.Calculate(input,new(new Iso52016Part3AvfStateCatalog(zeroModes),sigs,Pref()));R(Math.Abs(integrated.HourlySolverResult.SignedLoadWatts[0]-zero.HourlySolverResult.SignedLoadWatts[0])>1e-6,"zone heat term changes Part1 load");
var nodeModes=modes.Select(x=>x.AvfModeIdentifier=="AVF_II"?x with{PhysicsProvider=new Iso52016Part3FixedAvfPhysicsProvider("NODE",new(.3,new[]{5d,-2d},0,0))}:x).ToArray();var node=Iso52016Part3AvfInteractiveIntegration.Calculate(input,new(new Iso52016Part3AvfStateCatalog(nodeModes),sigs,Pref()));R(Math.Abs(node.HourlySolverResult.SignedLoadWatts[0]-zero.HourlySolverResult.SignedLoadWatts[0])>1e-6,"node heat terms change Part1 load");

var planIe=new Iso52016Part3AvfControlPlan(cat,sigs,Pref(heRl:"AVF_IE"));R(Iso52016Part3AvfInteractiveIntegration.Calculate(input,planIe).ControlTrace[0].AvfModeIdentifier=="AVF_IE","IE execution");
var rh=new[]{Sig(rad:"RH"),Sig(rad:"RH")};R(Iso52016Part3AvfInteractiveIntegration.Calculate(input,new(cat,rh,Pref(heRh:"AVF_EI"))).ControlTrace[0].AvfModeIdentifier=="AVF_EI","EI execution");
var coolRh=new[]{Sig(hc:"CO",rad:"RH"),Sig(hc:"CO",rad:"RH")};R(Iso52016Part3AvfInteractiveIntegration.Calculate(input,new(cat,coolRh,Pref(coRh:"AVF_EE"))).ControlTrace[0].AvfModeIdentifier=="AVF_EE","EE execution");
R(cat.Resolve("W1","AVF_BUF").AvfModeIdentifier=="AVF_BUF","BUF physical state available");

// Native ISO 52022-3 bridge: one ventilated gap, Annex-E natural stack and prescribed mechanical flow.
EpbBidirectionalOpticalProperties O(double t,double r)=>new(t,t,r,r);var layerA=new Iso52022OpticalLayer("A",O(.75,.1),O(.75,.1),0,.84,.84,S());var layerB=new Iso52022OpticalLayer("B",O(.7,.12),O(.7,.12),0,.84,.84,S());var gap=new Iso52022GasGap("gap",.05,2,1,"air",Iso52022GapVentilationKind.Unventilated);var sys=new Iso52022SystemDefinition("avf",new[]{layerA,layerB},new[]{gap},0);
var natProvider=new Iso52016Part3Iso52022AvfPhysicsProvider(sys,EpbSolarProtectionPosition.External);var natBinding=new Iso52016Part3AvfStateBinding("W1","AVF_II","AVF_NAT",V("nat",null,true),new("W1",1,1,detailedProvider),natProvider);natBinding.Validate();var natResult=natProvider.Resolve(new("W1","AVF_II","AVF_NAT",natBinding.VentilationInput,new(2,90,.25),200,Snap(),Obs()));R(natResult.VentilationAirFlowRateCubicMetresPerSecond>=0,"native Annex-E qV finite");R(natResult.BuoyancyResolved,"native buoyancy flag");R(!natResult.WindPressureResolved,"native bridge does not claim wind pressure");R(double.IsFinite(natResult.AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre),"native inward ventilation heat finite");
var mechProvider=new Iso52016Part3Iso52022AvfPhysicsProvider(sys,EpbSolarProtectionPosition.External,500);var mechInput=V("mech",.01,false);var mechResult=mechProvider.Resolve(new("W1","AVF_II","AVF_MECH",mechInput,null,200,Snap(),Obs()));N(mechResult.VentilationAirFlowRateCubicMetresPerSecond,.01,1e-8,"native prescribed mechanical qV");R(mechResult.MechanicalFlowResolved,"mechanical-flow flag");N(mechResult.AuxiliaryElectricPowerWatts,5,1e-5,"mechanical auxiliary power");
T<NotSupportedException>(()=>natProvider.Resolve(new("W1","AVF_II","AVF_HYB",V("hyb",.01,true),new(2,90,.25),200,Snap(),Obs())),"HYB native bridge fail closed");
T<NotSupportedException>(()=>natProvider.Resolve(new("W1","AVF_IE","AVF_NAT",V("ie",null,true),new(2,90,.25),200,Snap(),Obs())),"IE through-flow bridge fail closed");
T<NotSupportedException>(()=>natProvider.Resolve(new("W1","AVF_EI","AVF_NAT",V("ei",null,true),new(2,90,.25),200,Snap(),Obs())),"EI through-flow bridge fail closed");
var extFixed=new Iso52016Part3FixedAvfPhysicsProvider("EXT_WIND",new(.2,new[]{1d,2d},-1,0,22,.3,12,true,true,false,"external wind owner"));var extR=extFixed.Resolve(new("W1","AVF_IE","AVF_NAT",V("ext",null,true),new(5,180,.5),200,Snap(),Obs()));R(extR.WindPressureResolved&&extR.PressureDifferencePascals==12,"external wind/pressure evidence preserved");
T<ArgumentOutOfRangeException>(()=>new Iso52016Part3AvfPhysicsResult(-.1,new[]{0d,0d},0,0).Validate(2,"AVF_II"),"negative qV rejected");
var competing=input with{InteractiveDetailedTransparentStateController=new DummyDetailed()};T<InvalidOperationException>(()=>Iso52016Part3AvfInteractiveIntegration.Calculate(competing,plan),"competing detailed owner fail closed");

if(p!=42)throw new Exception($"FAIL expected 42 Phase7.19 checks, got {p}");Console.WriteLine($"ISO 52016-3 PHASE 7.19 AVF PHYSICS COUPLING TESTS PASS: {p} checks");

sealed class DummyDetailed:IIso52016HourlyDetailedTransparentStateController
{
    public double PropertyConvergenceToleranceSameUnit=>.03;public int MaximumPropertyIterations=>1;public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> BeginSimulation(Iso52016HourlySolverInput input)=>new Dictionary<string,Iso52016HourlyDetailedTransparentState>();public void SelectStates(Iso52016HourlyControlObservation o){}public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> ResolveProperties(Iso52016HourlyDetailedPropertyObservation o)=>new Dictionary<string,Iso52016HourlyDetailedTransparentState>();public void CommitStep(Iso52016HourlyControlObservation o,double l,Iso52016HourlyDetailedConvergenceSummary c){}
}
