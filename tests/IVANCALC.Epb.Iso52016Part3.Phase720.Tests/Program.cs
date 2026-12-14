using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

var p=0;void R(bool ok,string n){if(!ok)throw new Exception("FAIL "+n);p++;}
void N(double a,double b,double e,string n)=>R(Math.Abs(a-b)<=e,n);
void T<T>(Action a,string n) where T:Exception{try{a();throw new Exception("FAIL no exception "+n);}catch(T){p++;}}

Iso52016Part3ProductStateOption O(Iso52016Part3ProductStateAxis a,string id)=>new(a,id,id,"desc","product-doc");
var one=new Iso52016Part3AdaptiveProductDefinition("P1","W1",new[]{O(Iso52016Part3ProductStateAxis.Primary,"OPEN"),O(Iso52016Part3ProductStateAxis.Primary,"CLOSED")},null,"datasheet");
var s1=Iso52016Part3Table18ProductStateMaterializer.Materialize(one);
R(s1.Count==2,"one dimensional count");
R(s1[0].PhysicalStateId=="P1:CLOSED","deterministic sort");
R(s1[1].PhysicalStateId=="P1:OPEN","deterministic second");
R(s1.All(x=>x.OptionByAxis.Count==1),"one axis only");
R(s1.All(x=>x.Provenance.Contains("datasheet")),"state provenance");
T<ArgumentException>(()=>new Iso52016Part3AdaptiveProductDefinition("","W",new[]{O(Iso52016Part3ProductStateAxis.Primary,"A")},null,"p").Validate(),"product id required");
T<ArgumentException>(()=>new Iso52016Part3AdaptiveProductDefinition("P","W",Array.Empty<Iso52016Part3ProductStateOption>(),null,"p").Validate(),"options required");
T<ArgumentException>(()=>new Iso52016Part3AdaptiveProductDefinition("P","W",new[]{O(Iso52016Part3ProductStateAxis.SecondaryOption1,"A")},null,"p").Validate(),"primary required");
T<ArgumentException>(()=>new Iso52016Part3AdaptiveProductDefinition("P","W",new[]{O(Iso52016Part3ProductStateAxis.Primary,"A"),O(Iso52016Part3ProductStateAxis.Primary,"A")},null,"p").Validate(),"duplicate option rejected");

var opts=new[]{O(Iso52016Part3ProductStateAxis.Primary,"EXT"),O(Iso52016Part3ProductStateAxis.Primary,"RET"),O(Iso52016Part3ProductStateAxis.SecondaryOption1,"SLAT0"),O(Iso52016Part3ProductStateAxis.SecondaryOption1,"SLAT45")};
var combos=new[]{new Iso52016Part3ProductStateCombination("S1","EXT","SLAT0",Provenance:"manufacturer compatible"),new Iso52016Part3ProductStateCombination("S2","EXT","SLAT45",Provenance:"manufacturer compatible"),new Iso52016Part3ProductStateCombination("S3","RET","SLAT0",Provenance:"manufacturer compatible")};
var multi=new Iso52016Part3AdaptiveProductDefinition("P2","W1",opts,combos,"datasheet");var sm=Iso52016Part3Table18ProductStateMaterializer.Materialize(multi);
R(sm.Count==3,"explicit compatibility count");R(sm[0].PhysicalStateId=="S1","explicit deterministic sort");R(sm[0].OptionByAxis[Iso52016Part3ProductStateAxis.SecondaryOption1]=="SLAT0","secondary mapping");R(sm.All(x=>x.OptionByAxis.Count==2),"multi axes preserved");R(sm.All(x=>x.Provenance.Contains("manufacturer compatible")),"compatibility provenance");
T<InvalidOperationException>(()=>Iso52016Part3Table18ProductStateMaterializer.Materialize(multi with{AllowedCombinations=null}),"no cartesian product");
T<KeyNotFoundException>(()=>Iso52016Part3Table18ProductStateMaterializer.Materialize(multi with{AllowedCombinations=new[]{new Iso52016Part3ProductStateCombination("X","EXT","BAD")}}),"unknown option rejected");
T<InvalidOperationException>(()=>Iso52016Part3Table18ProductStateMaterializer.Materialize(multi with{AllowedCombinations=new[]{new Iso52016Part3ProductStateCombination("X","EXT")}}),"missing declared axis rejected");
T<ArgumentException>(()=>Iso52016Part3Table18ProductStateMaterializer.Materialize(multi with{AllowedCombinations=new[]{combos[0],combos[0]}}),"duplicate physical id rejected");
R(sm.Select(x=>x.PhysicalStateId).SequenceEqual(new[]{"S1","S2","S3"}),"state ordering stable");

var map=new[]{new Iso52016Part3ReferenceToPhysicalStateMap(1,1,"S1","project map"),new Iso52016Part3ReferenceToPhysicalStateMap(2,1,"S2","project map"),new Iso52016Part3ReferenceToPhysicalStateMap(3,1,"S3","project map")};
var props=new Dictionary<string,Iso52016Part3SimplifiedProductPropertyResult>{{"S1",new(1.1,.2,.3,"ISO10077","ISO52022-3","ISO52022-3","calc")},{"S2",new(1.2,.25,.35,"ISO10077","ISO52022-3","ISO52022-3","calc")},{"S3",new(1.3,.3,.4,"ISO10077","ISO52022-3","ISO52022-3","calc")}};
var pp=new Iso52016Part3DeclaredSimplifiedProductPropertyProvider("DECL",props);var catres=Iso52016Part3ProductStateCatalogMaterializer.MaterializeSimplified(multi,map,pp);
R(catres.SimplifiedCatalog is not null,"simplified catalog produced");R(catres.DetailedCatalog is null,"no detailed catalog");R(catres.ReferenceMap.Count==3,"reference map preserved");R(catres.SimplifiedCatalog!.Resolve("W1",2,1).StateId=="S2","reference resolves physical state");N(catres.SimplifiedCatalog.Resolve("W1",2,1).TotalSolarEnergyTransmittance,.25,1e-12,"g property preserved");N(catres.SimplifiedCatalog.Resolve("W1",2,1).DaylightTransmittance,.35,1e-12,"tau property preserved");R(catres.SimplifiedCatalog.Resolve("W1",2,1).ControlProvenance.Contains("U_owner=ISO10077"),"U owner trace");R(catres.SimplifiedCatalog.Resolve("W1",2,1).ControlProvenance.Contains("g_owner=ISO52022-3"),"g owner trace");
T<ArgumentException>(()=>Iso52016Part3ProductStateCatalogMaterializer.MaterializeSimplified(multi,Array.Empty<Iso52016Part3ReferenceToPhysicalStateMap>(),pp),"mapping required");
T<KeyNotFoundException>(()=>Iso52016Part3ProductStateCatalogMaterializer.MaterializeSimplified(multi,new[]{new Iso52016Part3ReferenceToPhysicalStateMap(1,1,"BAD","map")},pp),"unknown physical map fail");
T<ArgumentException>(()=>Iso52016Part3ProductStateCatalogMaterializer.MaterializeSimplified(multi,new[]{map[0],map[0]},pp),"duplicate normative key fail");
T<KeyNotFoundException>(()=>Iso52016Part3ProductStateCatalogMaterializer.MaterializeSimplified(multi,map,new Iso52016Part3DeclaredSimplifiedProductPropertyProvider("D",new Dictionary<string,Iso52016Part3SimplifiedProductPropertyResult>{{"S1",props["S1"]}})),"missing product properties fail");
T<ArgumentException>(()=>new Iso52016Part3SimplifiedProductPropertyResult(1,.2,.3,"","g","t","p").Validate(),"quantity owner required");

var th=new[]{new Iso52016Part3DiscreteEnvironmentalThreshold(1,2,20,"manufacturer"),new Iso52016Part3DiscreteEnvironmentalThreshold(2,1,18,"manufacturer")};
R(Iso52016Part3DiscreteEnvironmentalStateSelector.Select(1,19,21,th)==2,"discrete increasing");R(Iso52016Part3DiscreteEnvironmentalStateSelector.Select(2,19,17,th)==1,"discrete decreasing");R(Iso52016Part3DiscreteEnvironmentalStateSelector.Select(1,18,19,th)==1,"no threshold no transition");R(Iso52016Part3DiscreteEnvironmentalStateSelector.Select(1,20,20,th)==1,"equal condition persistence");R(Iso52016Part3DiscreteEnvironmentalStateSelector.Select(3,10,30,th)==3,"no outgoing persistence");T<ArgumentException>(()=>Iso52016Part3DiscreteEnvironmentalStateSelector.Select(1,1,2,Array.Empty<Iso52016Part3DiscreteEnvironmentalThreshold>()),"thresholds explicit");
var ambiguous=new[]{new Iso52016Part3DiscreteEnvironmentalThreshold(1,2,10,"p"),new Iso52016Part3DiscreteEnvironmentalThreshold(1,3,15,"p")};T<InvalidOperationException>(()=>Iso52016Part3DiscreteEnvironmentalStateSelector.Select(1,5,20,ambiguous),"multiple crossing fail closed");

var a2=new Iso52016Part3Approach2DeviationSchedule(new[]{0d,.25,1d},"EXT-BEH","1.0","research protocol");N(Iso52016Part3UserBehaviour.Approach2RealizedDeviation(a2,1),.25,1e-12,"approach2 external schedule");R(Iso52016Part3UserBehaviour.Approach2RealizedDeviation(a2,2)==1,"approach2 full deviation");T<ArgumentOutOfRangeException>(()=>Iso52016Part3UserBehaviour.Approach2RealizedDeviation(a2,3),"approach2 index");T<ArgumentOutOfRangeException>(()=>new Iso52016Part3Approach2DeviationSchedule(new[]{1.1},"a","v","p").Validate(),"approach2 fractions bounded");
var a3=new[]{new Iso52016Part3WeightedCalculationResult("standard",.7,100,"calc"),new Iso52016Part3WeightedCalculationResult("deviating",.3,200,"calc")};N(Iso52016Part3UserBehaviour.Approach3WeightedResult(a3),130,1e-12,"approach3 weighted result");T<InvalidOperationException>(()=>Iso52016Part3UserBehaviour.Approach3WeightedResult(new[]{a3[0],a3[1] with{Weight=.2}}),"approach3 weights sum one");T<ArgumentException>(()=>Iso52016Part3UserBehaviour.Approach3WeightedResult(new[]{a3[0]}),"approach3 separate calculations required");

var history=new Iso52016Part3Completed24hControlHistory(2,0,19,10);var rows=new[]{new Iso52016Part3AutomaticControlSeriesRow(10,200,1,history,InternalDeskIlluminanceLux:400),new Iso52016Part3AutomaticControlSeriesRow(-5,0,0,history,InternalDeskIlluminanceLux:100),new Iso52016Part3AutomaticControlSeriesRow(5,100,.5,history,"OCC-SLP",500)};var signals=Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize(rows);
R(signals.Count==3,"automatic series count");R(signals[0].DayMode=="DA"&&signals[1].DayMode=="NI","DAY auto");R(signals[0].HcMode=="HE","HC previous24h");R(signals[0].OccupancyMode=="OCC-AW"&&signals[1].OccupancyMode=="UNOCC","occupancy fallback");R(signals[2].OccupancyMode=="OCC-SLP","sleep explicit override");R(signals[0].RadMode=="AUTO"&&signals[0].GlareMode=="AUTO","RAD GLARE auto retained");R(signals[0].DaylightMode=="AUTO","DAYL auto with desk value");N(signals[0].IncidentSolarIrradianceWattsPerSquareMetre!.Value,200,1e-12,"incident-plane value preserved");T<ArgumentOutOfRangeException>(()=>Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize(new[]{rows[0] with{OccupancyFactor=-1}}),"negative occupancy rejected");

Iso52016HourlySolverInput Input(){var zone=new Iso52016ZoneInput("Z",50,500000,5,.4,.1,1,1,10000,10000);var el=new Iso52016ElementInput("W1",Iso52016ElementKind.TransparentExterior,10,null,1.2,0,Iso52016MassDistributionClass.D,0,.4,3,5,20,5,.5,"S");var b=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{10d},new[]{10d},new[]{0d},new[]{100d},new[]{20d},new[]{26d},new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{200d}}},new[]{1});return new(zone,new[]{el},b,0,1,21,Iso52016Standard.Source("6.5"));}
var simpleCat=new Iso52016Part3AdaptiveStateCatalog(new[]{new Iso52016Part3AdaptiveStateBinding("W1",1,1,new("A",1.2,.3,.4,"p")),new Iso52016Part3AdaptiveStateBinding("W1",2,1,new("B",1.1,.2,.3,"p"))});var oneSig=new[]{new Iso52016Part3HourlyControlSignal("DA","NE","RX","UNOCC","GX","LX")};
T<InvalidOperationException>(()=>new Iso52016Part3IntegratedControlPlan(null!,simpleCat,oneSig).ValidateFor(Input()),"integrated absent provider fail closed");var ctrl=new TestIntegrated();var ip=new Iso52016Part3IntegratedControlPlan(ctrl,simpleCat,oneSig,1);ip.ValidateFor(Input());R(true,"integrated provider preflight");var ir=Iso52016Part3IntegratedExternalIntegration.Calculate(Input(),ip);R(ctrl.Calls==1,"integrated provider executed");R(ir.HourlySolverResult.SignedLoadWatts.Count==1,"integrated part1 execution");R(ctrl.Last?.AlgorithmId=="EXT-MPC","integrated algorithm provenance");R(Iso52016Part3NormativeCoverage.IntegratedPredictiveReferenceAlgorithmAvailable==false,"no invented reference MPC");

if(p!=61)throw new Exception($"FAIL expected 61 Phase7.20 checks, got {p}");Console.WriteLine($"ISO 52016-3 PHASE 7.20 PRODUCT-STATE AUTOMATION & CONTROL CLOSURE TESTS PASS: {p}/61 checks");

sealed class TestIntegrated:IIso52016Part3IntegratedController
{
    public int Calls;public Iso52016Part3IntegratedControlDecision? Last;public string ControllerId=>"EXTERNAL-INTEGRATED-TEST";public Iso52016Part3IntegratedControlDecision Decide(Iso52016Part3IntegratedControlContext c){Calls++;return Last=new(2,1,"test decision","EXT-MPC","1.2.3","external non-reference test controller");}
}
