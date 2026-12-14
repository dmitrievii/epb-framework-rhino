using Grasshopper.Kernel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016Part3;
using IVANCALC.Epb.Iso52022;

int p=0;void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}void T<T>(Action a,string n) where T:Exception{try{a();}catch(T){p++;return;}throw new Exception($"FAIL expected {typeof(T).Name}: {n}");}
EpbSourceReference S()=>new("E4_FIXTURE","Stage E4 fixture",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
const double hci=2.5,hri=5.13,hce=20,hre=4.14,u=1.2,g=.35;var rc=1/u-1/(hci+hri)-1/(hce+hre);var h=1/rc;
var table8=new Iso52016Part3Table8DetailedStateInput("D",2,hci,hri,new[]{new Iso52016Part3DetailedNodeConductance(1,2,h)},hce,hre,new[]{.02,.01},g,.6);
var snap=new Iso52016Part3DetailedPropertySnapshot(table8,new[]{7000d,7000d},"E4_DETAIL");
Iso52016Part3DetailedAdaptiveStateBinding D(int state)=>new("W1",state,1,new Iso52016Part3FixedDetailedPropertyProvider(snap));
EpbBidirectionalOpticalProperties O(double t,double r)=>new(t,t,r,r);var a=new Iso52022OpticalLayer("A",O(.75,.1),O(.75,.1),0,.84,.84,S());var b=new Iso52022OpticalLayer("B",O(.7,.12),O(.7,.12),0,.84,.84,S());var gap=new Iso52022GasGap("gap",.05,2,1,"air",Iso52022GapVentilationKind.Unventilated);var sys=new Iso52022SystemDefinition("avf",new[]{a,b},new[]{gap},0);
var facade=new ActiveFacadeComponent();
Iso52016Part3AvfStateBinding Make(string mode,int state){var da=new GH_TestDataAccess().WithInput(0,D(state)).WithInput(1,mode);if(mode=="AVF_BUF")da.WithInput(2,"AVF_MECH");else da.WithInput(2,"AVF_MECH").WithInput(3,sys).WithInput(4,"EXTERNAL").WithInput(8,.01).WithInput(9,500d).WithInput(10,"E4 physical fixture");facade.TestSolve(da);return (Iso52016Part3AvfStateBinding)da.Data[0]!;}
var buf=Make("AVF_BUF",1);var ii=Make("AVF_II",2);var ee=Make("AVF_EE",3);var catalog=new Iso52016Part3AvfStateCatalog(new[]{buf,ii,ee});

var c=new ActiveFacadeControlComponent();
R(c.Name=="Active Facade Control","E4 component name");
R(c.Exposure==GH_Exposure.quarternary,"E4 Active Facade Control grouped in Adaptive / Active Facade");
R(c.Category=="EAW"&&c.SubCategory=="04 Adaptive","E4 palette");
R(c.Params.Input.Count==9&&c.Params.Output.Count==2,"E4 compact contract");
foreach(var forbidden in new[]{"DAY","HC","RAD","HFLOW","Control Signals","Previous 24"})R(c.Params.Input.All(x=>!x.Name.Equals(forbidden,StringComparison.OrdinalIgnoreCase)),"no raw hourly input "+forbidden);
R(c.Params.Input.Any(x=>x.Name=="Part1 Cavity Air Path"),"physical air path input");
R(c.Params.Input.Any(x=>x.Name=="RAD Low")&&c.Params.Input.Any(x=>x.Name=="RAD High"),"situation RAD thresholds retained");
R(c.Params.Input.Any(x=>x.Name=="Neutral Mode"),"explicit neutral mode");
var da0=new GH_TestDataAccess().WithInput(0,new object[]{buf,ii,ee}).WithInput(1,"NONE").WithInput(2,100d).WithInput(3,300d).WithInput(4,"AVF_BUF").WithInput(5,"E4 fixture");c.TestSolve(da0);
var def=(EawAvfControlDefinition)da0.Data[0]!;R(def.ElementId=="W1","control owns one element");R(!def.SupplyAirViaCavity&&!def.ExtractAirViaCavity,"NONE path ownership");R(def.NeutralModeIdentifier=="AVF_BUF","neutral policy preserved");R(def.PreferredModeByTable34RuleId.Count==Iso52016Part3AdaptiveReferenceData.AvfRules.Count,"all Table34 rules mapped");R(def.PreferredModeByTable34RuleId.Values.All(x=>x is "AVF_II" or "AVF_EE"),"NONE maps only native II/EE candidates");
var supply=Iso52016Part3AvfTable34PreferenceResolver.Resolve(true,false);R(supply.Values.Contains("AVF_EI"),"SUPPLY chooses EI alternative");
var extract=Iso52016Part3AvfTable34PreferenceResolver.Resolve(false,true);R(extract.Values.Contains("AVF_IE"),"EXTRACT chooses IE alternative");
var both=Iso52016Part3AvfTable34PreferenceResolver.Resolve(true,true);R(both.Values.Contains("AVF_EI")&&both.Values.Contains("AVF_IE"),"SUPPLY_AND_EXTRACT chooses both through-flow alternatives");
T<InvalidOperationException>(()=>new EawAvfControlDefinition("X","W1",catalog,true,false,100,300,"AVF_BUF",Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,.03,50,"fixture").Validate(),"unsupported supply mapping fails because physical EI states absent");
T<ArgumentOutOfRangeException>(()=>new EawAvfControlDefinition("X","W1",catalog,false,false,300,100,"AVF_BUF",Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,.03,50,"fixture").Validate(),"RAD high must exceed low");
T<ArgumentException>(()=>new EawAvfControlDefinition("X","W1",catalog,false,false,100,300,"",Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,.03,50,"fixture").Validate(),"neutral is explicit");
R(da0.Data[1]!.ToString()!.Contains("Hourly DAY/HC/RAD arrays: NONE",StringComparison.Ordinal),"report says no raw arrays");
R(da0.Data[1]!.ToString()!.Contains("HFLOW: same-hour ISO 52016-1",StringComparison.Ordinal),"report says same-hour HFLOW");
var calc=new EawCalculateCompleteComponent();R(calc.Params.Input.Count==7&&calc.Params.Input[2].Name=="Calculation Model"&&calc.Params.Input[4].Name=="Active Facade Control"&&calc.Params.Input[4].Optional&&calc.Params.Input[5].Name=="Solar Irradiation"&&calc.Params.Input[5].Optional&&calc.Params.Input[6].Name=="Validation Trace Settings"&&calc.Params.Input[6].Optional,"Calculate preserves capability/E4/Solar slots and appends optional alpha40 validation trace tail");
var explicitControl=new ActivelyVentilatedFacadeControlComponent();R(explicitControl.Exposure==GH_Exposure.hidden,"explicit Table34 compatibility remains advanced");
R(explicitControl.Params.Input.Any(x=>x.Name.Contains("Signals",StringComparison.OrdinalIgnoreCase)||x.Name.Contains("DAY",StringComparison.OrdinalIgnoreCase)),"advanced route retains explicit signal authoring");
Console.WriteLine($"STAGE E E4 AUTOMATIC AVF TABLE-34 TESTS PASS: {p} checks");
