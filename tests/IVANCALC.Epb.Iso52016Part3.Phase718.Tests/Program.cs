using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

var p=0;
void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}
void N(double a,double b,double t,string n){if(double.IsNaN(a)||Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a} vs {b}");p++;}
void T<T>(Action a,string n) where T:Exception{try{a();}catch(T){p++;return;}throw new Exception("FAIL expected "+typeof(T).Name+" "+n);}

R(Iso52016Part3NormativeCoverage.DetailedMultiNodeZoneCouplingComplete,"coverage flag");
var cv=Iso52016Part3DetailedPropertyConvergence.Check(new Dictionary<string,double>{{"g",.30},{"tau",.40}},new Dictionary<string,double>{{"g",.32},{"tau",.43}});R(cv.Converged,"0.03 boundary convergence");N(cv.MaxAbsoluteChangeSameUnit,.03,1e-12,"convergence max");
R(!Iso52016Part3DetailedPropertyConvergence.Check(new Dictionary<string,double>{{"g",.30}},new Dictionary<string,double>{{"g",.331}}).Converged,"convergence fail");
T<ArgumentException>(()=>Iso52016Part3DetailedPropertyConvergence.Check(new Dictionary<string,double>{{"g",.3}},new Dictionary<string,double>{{"tau",.3}}),"convergence ids");

const double hci=2.5,hri=5.13,hce=20,hre=4.14,u=1.2,g=.35;
var rc=1/u-1/(hci+hri)-1/(hce+hre);var h=1/rc;
Iso52016Part3DetailedPropertySnapshot Snap(string id,double? conductance=null,IReadOnlyList<double>? caps=null,IReadOnlyList<double>? abs=null,bool iterate=false,IReadOnlyDictionary<string,double>? conv=null)=>new(
    new Iso52016Part3Table8DetailedStateInput(id,caps?.Count??2,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,conductance??h)},hce,hre,abs??new[]{0d,0d},g,.6),
    caps??new[]{0d,0d},"TEST_M2_8",iterate,conv);
var fixedProvider=new Iso52016Part3FixedDetailedPropertyProvider(Snap("equivalent"));R(fixedProvider.NumberOfNodes==2,"fixed provider nodes");
var badNoCapacity=new Iso52016Part3DetailedPropertySnapshot(new Iso52016Part3Table8DetailedStateInput("bad",2,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,h)},hce,hre,new[]{0d,0d},g,.6),Array.Empty<double>(),"TEST");T<ArgumentException>(()=>badNoCapacity.Validate(),"capacities fail closed");

Iso52016HourlySolverInput MakeInput(int hours=4,double initial=21)
{
    var zone=new Iso52016ZoneInput("Z",50,500000,5,.4,.1,1,1,10000,10000);
    var el=new Iso52016ElementInput("W1",Iso52016ElementKind.TransparentExterior,10,null,u,0,Iso52016MassDistributionClass.D,0,g,hci,hri,hce,hre,.5,"S");
    var boundary=new Iso52016HourlyBoundaryInput(Enumerable.Repeat(3600d,hours).ToArray(),Enumerable.Repeat(10d,hours).ToArray(),Enumerable.Repeat(10d,hours).ToArray(),Enumerable.Repeat(0d,hours).ToArray(),Enumerable.Repeat(100d,hours).ToArray(),Enumerable.Repeat(20d,hours).ToArray(),Enumerable.Repeat(26d,hours).ToArray(),new Dictionary<string,IReadOnlyList<double>>{{"S",Enumerable.Repeat(200d,hours).ToArray()}},Enumerable.Repeat(1,hours).ToArray());
    return new(zone,new[]{el},boundary,0,hours,initial,Iso52016Standard.Source("6.5"));
}
var baseInput=MakeInput();var simple=Iso52016HourlySolver.Calculate(baseInput);
var scheduled=Enumerable.Range(0,baseInput.Boundary.Count).Select(_=>Snap("equivalent").ToPart1State("scheduled equivalence")).ToArray();var detailedScheduled=Iso52016HourlySolver.Calculate(baseInput with{DynamicDetailedTransparentStatesByElementId=new Dictionary<string,IReadOnlyList<Iso52016HourlyDetailedTransparentState>>{{"W1",scheduled}}});
N(detailedScheduled.AnnualHeatingNeedKilowattHours,simple.AnnualHeatingNeedKilowattHours,1e-8,"2-node limiting heating equivalence");N(detailedScheduled.AnnualCoolingNeedKilowattHours,simple.AnnualCoolingNeedKilowattHours,1e-8,"2-node limiting cooling equivalence");
for(var i=0;i<baseInput.Boundary.Count;i++){N(detailedScheduled.OperativeTemperatureCelsius[i],simple.OperativeTemperatureCelsius[i],1e-8,$"limiting op {i}");N(detailedScheduled.SignedLoadWatts[i],simple.SignedLoadWatts[i],1e-6,$"limiting load {i}");}
R(detailedScheduled.Diagnostics.Any(x=>x.Contains("multi-node",StringComparison.OrdinalIgnoreCase)),"scheduled detailed diagnostic");R(detailedScheduled.DetailedConvergence?.Count==4,"scheduled convergence summaries");

var settings=new Iso52016Part3AdaptiveControlSettings(Iso52016Part3ControlType.Passive,"external_or_integrated_roller_or_chromogenic","residential",null,Iso52016Part3AdaptiveElementModel.Detailed,PassiveStateNumber:1,PassiveStateExtensionNumber:1);
var binding=new Iso52016Part3DetailedAdaptiveStateBinding("W1",1,1,fixedProvider);var catalog=new Iso52016Part3DetailedAdaptiveStateCatalog(new[]{binding});
var signals=Enumerable.Range(0,baseInput.Boundary.Count).Select(_=>new Iso52016Part3HourlyControlSignal("DA","NE","RL","OCC-AW","GN","LN")).ToArray();var plan=new Iso52016Part3DetailedAdaptiveControlPlan(settings,catalog,signals);
var integrated=Iso52016Part3DetailedInteractiveIntegration.Calculate(baseInput,plan);N(integrated.HourlySolverResult.AnnualHeatingNeedKilowattHours,simple.AnnualHeatingNeedKilowattHours,1e-8,"interactive limiting equivalence");R(integrated.ControlTrace.Count==4,"detailed trace count");R(integrated.ControlTrace.All(x=>x.DecisionId.Contains("MODEL=DETAILED",StringComparison.Ordinal)),"detailed trace marker");R(integrated.ControlTrace.All(x=>x.DetailedPropertyConvergence is not null),"trace convergence evidence");

// Genuine 3-node state: arbitrary Table-8 graph, explicit external node capacities and node solar absorption.
var state3=new Iso52016Part3DetailedPropertySnapshot(new Iso52016Part3Table8DetailedStateInput("three-node",3,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,8),new Iso52016Part3DetailedNodeConductance(2,3,12),new Iso52016Part3DetailedNodeConductance(1,3,1)},hce,hre,new[]{.1,.05,.02},.2,.5),new[]{5000d,10000d,7000d},"TEST_M2_8");
var p3=new Iso52016Part3FixedDetailedPropertyProvider(state3);var cat3=new Iso52016Part3DetailedAdaptiveStateCatalog(new[]{new Iso52016Part3DetailedAdaptiveStateBinding("W1",1,1,p3)});var plan3=new Iso52016Part3DetailedAdaptiveControlPlan(settings,cat3,signals);var r3=Iso52016Part3DetailedInteractiveIntegration.Calculate(baseInput,plan3);R(r3.HourlySolverResult.OperativeTemperatureCelsius.All(double.IsFinite),"3-node finite temperatures");R(r3.HourlySolverResult.SolarGainWatts.All(x=>x>=0&&double.IsFinite(x)),"3-node direct solar finite");R(r3.HourlySolverResult.Diagnostics.Any(x=>x.Contains("External M2-8",StringComparison.Ordinal)),"external owner diagnostic");

// Property-iteration provider: first update changes by 0.10, second by 0.02 -> convergence in two iterations.
var iterative=new IterativeProvider(hci,hri,hce,hre,g);var catIter=new Iso52016Part3DetailedAdaptiveStateCatalog(new[]{new Iso52016Part3DetailedAdaptiveStateBinding("W1",1,1,iterative)});var planIter=new Iso52016Part3DetailedAdaptiveControlPlan(settings,catIter,signals,PropertyConvergenceToleranceSameUnit:.03,MaximumPropertyIterations:8);var ri=Iso52016Part3DetailedInteractiveIntegration.Calculate(baseInput,planIter);
R(ri.HourlySolverResult.DetailedConvergence is not null,"iterative convergence output");R(ri.HourlySolverResult.DetailedConvergence!.SelectMany(x=>x.Attempts).Any(a=>a.PropertyIterations==2&&a.Converged),"two-iteration convergence recorded");R(iterative.MaxObservedIteration>=2,"provider was re-evaluated");
R(iterative.StepOneInitialNodeTemperatures is not null,"step1 persistence observed");R(iterative.StepOneInitialNodeTemperatures!.Any(t=>Math.Abs(t-baseInput.InitialStateTemperatureCelsius)>1e-5),"node temperatures persisted, not reset");

// Nw;pt is non-varying across states.
var provider3=new Iso52016Part3FixedDetailedPropertyProvider(state3);T<InvalidOperationException>(()=>new Iso52016Part3DetailedAdaptiveStateCatalog(new[]{new Iso52016Part3DetailedAdaptiveStateBinding("W1",1,1,fixedProvider),new Iso52016Part3DetailedAdaptiveStateBinding("W1",2,1,provider3)}),"node count invariant");

// Mixed static + detailed elements are allowed: only the referenced transparent element becomes detailed.
var mixedBase=MakeInput(2);var opaque=new Iso52016ElementInput("O1",Iso52016ElementKind.OpaqueExterior,20,.5,null,50000,Iso52016MassDistributionClass.D,.6,0,2.5,5.13,20,4.14,.5,"S");mixedBase=mixedBase with{Elements=new[]{mixedBase.Elements[0],opaque}};var mixedSignals=signals.Take(2).ToArray();var mixedPlan=new Iso52016Part3DetailedAdaptiveControlPlan(settings,catalog,mixedSignals);var mixed=Iso52016Part3DetailedInteractiveIntegration.Calculate(mixedBase,mixedPlan);R(mixed.HourlySolverResult.OperativeTemperatureCelsius.Count==2,"mixed detailed/static model");

if(p!=33)throw new Exception($"FAIL expected 33 Phase7.18 checks, got {p}");
Console.WriteLine($"ISO 52016-3 PHASE 7.18 DETAILED MULTI-NODE COUPLING TESTS PASS: {p} checks");

sealed class IterativeProvider : IIso52016Part3DetailedPropertyProvider
{
    private readonly double _hci,_hri,_hce,_hre,_tau;public int MaxObservedIteration{get;private set;}public IReadOnlyList<double>? StepOneInitialNodeTemperatures{get;private set;}
    public IterativeProvider(double hci,double hri,double hce,double hre,double tau){_hci=hci;_hri=hri;_hce=hce;_hre=hre;_tau=tau;}
    public string ProviderId=>"TEST_ITERATIVE_M2_8";public int NumberOfNodes=>2;
    public Iso52016Part3DetailedPropertySnapshot Resolve(Iso52016Part3DetailedPropertyContext context)
    {
        var i=context.Part1Observation.PropertyIterationIndex;MaxObservedIteration=Math.Max(MaxObservedIteration,i);if(context.Part1Observation.StepIndex==1&&i==0&&context.Part1Observation.NodeTemperaturesCelsiusByElementId.TryGetValue(context.ElementId,out var n))StepOneInitialNodeTemperatures=n.ToArray();
        var property=i switch{0=>1.0,1=>1.10,_=>1.12};var conductance=7+property;
        var table=new Iso52016Part3Table8DetailedStateInput("iterative",2,_hci,_hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,conductance)},_hce,_hre,new[]{.05,.02},_tau,.6);
        return new(table,new[]{8000d,8000d},ProviderId,true,new Dictionary<string,double>{{"external_property",property}});
    }
}
