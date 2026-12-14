using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

int pass=0;
void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);pass++;}
void T<T>(Action a,string n) where T:Exception {try{a();}catch(T){pass++;return;}throw new Exception($"FAIL expected {typeof(T).Name}: {n}");}

// A1 Table-C.1 resolver: source-backed, deterministic, never synthetic.
var families=new Dictionary<string,string>(StringComparer.Ordinal)
{
    ["EXTERNAL_ROLLER_CHROMOGENIC"]="ExRoChr",
    ["INTERNAL_ROLLER_CHROMOGENIC"]="InRoChr",
    ["EXTERNAL_SHUTTER"]="ExShu",
    ["EXTERNAL_VENETIAN"]="ExVen",
    ["INTERNAL_VENETIAN"]="InVen"
};
foreach(var (family,prefix) in families)
{
    var r=Iso52016Part3AdaptiveScenarioResolver.Resolve(family,Iso52016Part3ControlType.Automatic,"residential",true,false);
    R(r.Status==Iso52016Part3ScenarioResolutionStatus.Resolved&&r.ScenarioId==$"{prefix}-AUT-RES",$"residential AUT {prefix}");
}
var offHe=Iso52016Part3AdaptiveScenarioResolver.Resolve("EXTERNAL_VENETIAN",Iso52016Part3ControlType.Manual,"office",true,false);
R(offHe.ScenarioId=="ExVen-MAN-OFFHE","office heating manual source row");
var offHeCo=Iso52016Part3AdaptiveScenarioResolver.Resolve("EXTERNAL_VENETIAN",Iso52016Part3ControlType.Automatic,"office",true,true);
R(offHeCo.ScenarioId=="ExVen-AUT-OFFHECO","office heating+cooling automatic source row");
var noManualHeCo=Iso52016Part3AdaptiveScenarioResolver.Resolve("EXTERNAL_VENETIAN",Iso52016Part3ControlType.Manual,"office",true,true);
R(noManualHeCo.Status==Iso52016Part3ScenarioResolutionStatus.Unresolved&&noManualHeCo.ScenarioId is null,"manual office HECO unresolved, no invented scenario");
var coolOnly=Iso52016Part3AdaptiveScenarioResolver.Resolve("EXTERNAL_VENETIAN",Iso52016Part3ControlType.Automatic,"office",false,true);
R(coolOnly.Status==Iso52016Part3ScenarioResolutionStatus.Unresolved&&coolOnly.ScenarioId is null,"office cooling-only unresolved");
var passive=Iso52016Part3AdaptiveScenarioResolver.Resolve("EXTERNAL_SHUTTER",Iso52016Part3ControlType.Passive,"residential",true,false);
R(passive.Status==Iso52016Part3ScenarioResolutionStatus.NotRequired&&passive.ScenarioId is null,"passive scenario not required");
var integrated=Iso52016Part3AdaptiveScenarioResolver.Resolve("EXTERNAL_SHUTTER",Iso52016Part3ControlType.Integrated,"residential",true,false);
R(integrated.Status==Iso52016Part3ScenarioResolutionStatus.Unsupported&&integrated.ScenarioId is null,"integrated remains fail closed");

// New normal-workflow product surface contains no State # / extension / Table-18 axis inputs.
var productComponent=new AdaptiveProductComponent();
R(productComponent.Name=="Adaptive Product"&&productComponent.Exposure==GH_Exposure.primary,"new Adaptive Product primary");
R(productComponent.Params.Input.Count==6&&productComponent.Params.Output.Count==3,"new Adaptive Product compact contract");
R(productComponent.Params.Input.All(x=>!x.Name.Contains("State Number",StringComparison.OrdinalIgnoreCase)&&!x.NickName.Contains("#",StringComparison.Ordinal)),"normal product has no reference State #");
R(productComponent.Params.Input.All(x=>!x.Name.Contains("Primary",StringComparison.OrdinalIgnoreCase)&&!x.Name.Contains("Secondary",StringComparison.OrdinalIgnoreCase)&&!x.Name.Contains("Combination",StringComparison.OrdinalIgnoreCase)),"normal product hides Table-18 axes/compatibility");

var stateCatalog=new Iso52016Part3AdaptiveStateCatalog(new[]{
    new Iso52016Part3AdaptiveStateBinding("W1",1,1,new("OPEN",1.2,.5,.6,"fixture")),
    new Iso52016Part3AdaptiveStateBinding("W1",2,1,new("CLOSED",1.1,.2,.3,"fixture"))
});
var pda=new GH_TestDataAccess().WithInput(0,"W1").WithInput(1,"P-W1").WithInput(2,"EXTERNAL_ROLLER_CHROMOGENIC").WithInput(3,stateCatalog).WithInput(4,"AUTO").WithInput(5,"manufacturer datasheet");
productComponent.TestSolve(pda);
var product=pda.Data[0] as AdaptiveProductDefinition??throw new Exception("no Stage-E product");
R(product.ElementFamily=="external_or_integrated_roller_or_chromogenic"&&product.ElementModel==Iso52016Part3AdaptiveElementModel.Simplified,"product family/model resolution");
R(ReferenceEquals(product.ResolveExecutableStateSource(),stateCatalog),"product preserves source-backed state catalog");

var pdaUnresolved=new GH_TestDataAccess().WithInput(0,"W2").WithInput(1,"P-W2").WithInput(2,"EXTERNAL_SHUTTER").WithInput(5,"library entry");
productComponent.TestSolve(pdaUnresolved);
var unresolvedProduct=pdaUnresolved.Data[0] as AdaptiveProductDefinition??throw new Exception("no unresolved product");
R(!unresolvedProduct.HasExecutableStateSource,"product authoring allowed without invented state properties");
T<InvalidOperationException>(()=>unresolvedProduct.ResolveExecutableStateSource(),"unresolved product execution fails closed");

// New normal control surface auto-resolves ScenarioId.
var strategy=new AdaptiveControlStrategyComponent();
R(strategy.Name=="Adaptive Settings"&&strategy.Exposure==GH_Exposure.primary,"Adaptive Settings primary");
R(strategy.Params.Input.Count==8&&strategy.Params.Output.Count==3,"strategy compact contract");
R(strategy.Params.Input.All(x=>!x.Name.Contains("Scenario",StringComparison.OrdinalIgnoreCase)),"ScenarioId not a normal input");
R(strategy.Params.Input.All(x=>!x.Name.Contains("Passive State",StringComparison.OrdinalIgnoreCase)),"Passive State # not a normal input");
var sda=new GH_TestDataAccess().WithInput(0,product).WithInput(1,"AUTOMATIC").WithInput(2,"RESIDENTIAL").WithInput(3,true).WithInput(4,false);
strategy.TestSolve(sda);
var settings=sda.Data[0] as Iso52016Part3AdaptiveControlSettings??throw new Exception("no settings");
R(settings.ScenarioId=="ExRoChr-AUT-RES"&&settings.ControlType==Iso52016Part3ControlType.Automatic,"strategy resolves A1 scenario");
R(sda.Data[1] is string scenarioText&&scenarioText.Length>0,"strategy returns resolved scenario text");

var officePda=new GH_TestDataAccess().WithInput(0,"W1").WithInput(1,"P-OFF").WithInput(2,"EXTERNAL_VENETIAN").WithInput(3,stateCatalog).WithInput(4,"SIMPLIFIED").WithInput(5,"fixture");
productComponent.TestSolve(officePda);var officeProduct=(AdaptiveProductDefinition)officePda.Data[0]!;
var officeSda=new GH_TestDataAccess().WithInput(0,officeProduct).WithInput(1,"AUTOMATIC").WithInput(2,"OFFICE").WithInput(3,true).WithInput(4,true);
strategy.TestSolve(officeSda);R(((Iso52016Part3AdaptiveControlSettings)officeSda.Data[0]!).ScenarioId=="ExVen-AUT-OFFHECO","strategy resolves office HECO scenario");
var badManual=new GH_TestDataAccess().WithInput(0,officeProduct).WithInput(1,"MANUAL").WithInput(2,"OFFICE").WithInput(3,true).WithInput(4,true);
T<InvalidOperationException>(()=>strategy.TestSolve(badManual),"missing MAN/OFFHECO remains UNRESOLVED");
var badIntegrated=new GH_TestDataAccess().WithInput(0,officeProduct).WithInput(1,"INTEGRATED").WithInput(2,"OFFICE").WithInput(3,true).WithInput(4,true);
T<NotSupportedException>(()=>strategy.TestSolve(badIntegrated),"CNTRL_INTEGR remains unsupported");

// Existing low-level components remain loadable by GUID but move out of normal palette.
var legacyProduct=new AdaptiveProductStatesComponent();
R(legacyProduct.Exposure==GH_Exposure.secondary&&legacyProduct.SubCategory=="04 Adaptive","raw Table-18 product mapping demoted to Advanced");
var rawSignals=new AdaptiveControlSignalsComponent();
R(rawSignals.Exposure==GH_Exposure.septenary&&rawSignals.SubCategory=="04 Adaptive","raw control signals grouped in Adaptive / Validation");
var explicitControl=new AdaptiveEnvelopeControlComponent();
R(explicitControl.Exposure==GH_Exposure.tertiary&&explicitControl.SubCategory=="04 Adaptive","explicit signal control grouped in Adaptive / Control Overrides");
R(new AdaptiveControlSettingsComponent().Exposure==GH_Exposure.tertiary,"manual ScenarioId settings grouped in Adaptive / Control Overrides");
R(new AdaptiveEnvelopeStatesComponent().Exposure==GH_Exposure.secondary,"raw State # catalog remains Advanced");
R(new DetailedAdaptiveEnvelopeStateComponent().Exposure==GH_Exposure.secondary,"detailed state override remains Advanced");

// Existing Auto Control can consume the new product wrapper, preserving execution seam for E2.
var sigs=new[]{new Iso52016Part3HourlyControlSignal("DA","HE","RL","OCC-AW","GN","LX",null,null,200,10)};
var autoControl=new AdaptiveEnvelopeAutoControlComponent();
var acda=new GH_TestDataAccess().WithInput(0,settings).WithInput(1,product).WithInput(2,sigs);
autoControl.TestSolve(acda);
R(acda.Data[0] is Iso52016Part3AdaptiveControlPlan,"existing same-hour runtime accepts Stage-E Adaptive Product wrapper");

// E2 normal control surface contains no raw hourly signal/history inputs.
var runtimeControlComponent=new AdaptiveControlComponent();
R(runtimeControlComponent.Name=="Adaptive Control"&&runtimeControlComponent.Exposure==GH_Exposure.primary,"E2 Adaptive Control primary");
R(runtimeControlComponent.Params.Input.Count==2&&runtimeControlComponent.Params.Output.Count==2,"E2 Adaptive Control compact product+settings contract");
R(runtimeControlComponent.Params.Input.All(x=>!x.Name.Contains("Signal",StringComparison.OrdinalIgnoreCase)&&!x.Name.Contains("History",StringComparison.OrdinalIgnoreCase)&&!x.Name.Contains("Previous",StringComparison.OrdinalIgnoreCase)),"E2 normal control exposes no raw signal/history arrays");
var rcda=new GH_TestDataAccess().WithInput(0,product).WithInput(1,settings);
runtimeControlComponent.TestSolve(rcda);
var runtimeControl=rcda.Data[0] as EawAdaptiveControlDefinition??throw new Exception("no E2 runtime control");
R(runtimeControl.ElementId=="W1"&&runtimeControl.HcMethod==Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,"E2 runtime control owns element and AM1 HC method");
R(runtimeControl.Source.Contains("product-source=manufacturer datasheet",StringComparison.Ordinal),"E2 runtime control preserves product provenance");
var calculate=new EawCalculateCompleteComponent();
R(calculate.Params.Input.Count==6&&calculate.Params.Input[0].Name=="Model"&&calculate.Params.Input[1].Name=="Run"&&calculate.Params.Input[2].Name=="Calculation Model"&&calculate.Params.Input[3].Name=="Adaptive Control"&&calculate.Params.Input[4].Name=="Active Facade Control"&&calculate.Params.Input[5].Name=="Solar Irradiation","Calculate preserves frozen Model/Run slots, exposes capability-gated Calculation Model, then Stage-E adaptive + AVF + Solar tails");
R(calculate.Params.Input[2].Access==GH_ParamAccess.item&&calculate.Params.Input[2].Optional,"Calculate model selector is optional typed text item");
R(calculate.Params.Input[3].Access==GH_ParamAccess.list&&calculate.Params.Input[3].Optional,"Calculate adaptive tail is optional list");
R(calculate.Params.Input[4].Access==GH_ParamAccess.list&&calculate.Params.Input[4].Optional,"Calculate AVF tail is optional list");
R(calculate.Params.Input[5].Access==GH_ParamAccess.item&&calculate.Params.Input[5].Optional,"Calculate Solar Irradiation tail is optional typed item");
R(autoControl.Exposure==GH_Exposure.tertiary,"explicit signal Auto Control grouped in Adaptive / Control Overrides");

Console.WriteLine($"GRASSHOPPER PHASE 7.22 STAGE E E1 TESTS PASS: {pass} checks");
