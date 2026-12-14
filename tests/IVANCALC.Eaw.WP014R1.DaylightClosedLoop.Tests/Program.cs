using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using Ivancalc.Epb.En15193;

var passed=0;
void Check(bool ok,string name){if(!ok)throw new InvalidOperationException("FAIL "+name);passed++;}
void Near(double actual,double expected,double eps,string name)
    =>Check(double.IsFinite(actual)&&Math.Abs(actual-expected)<eps,name+": "+actual+" vs "+expected);
void Reject(Action test,string name)
{
    try{test();}catch(ArgumentException){passed++;return;}catch(InvalidOperationException){passed++;return;}
    throw new InvalidOperationException("Expected fail-closed: "+name);
}
var src=new EpbSourceReference("MODEL:R1_TEST","2026",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var window=new Iso52016ElementInput("WIN",Iso52016ElementKind.TransparentExterior,
    12,null,1.1,0,Iso52016MassDistributionClass.M,0,.55,2.5,5,20,5,.5,"ORI",Source:src)
    {DaylightTransmittance=.7};
var wall=new Iso52016ElementInput("W",Iso52016ElementKind.OpaqueExterior,50,2,null,
    100000,Iso52016MassDistributionClass.D,.6,0,2.5,5.13,20,4.14,.5,"ORI");
Iso52016HourlySolverInput Base(double irr)
{
    var b=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{22d},new[]{22d},
        new[]{10d},new[]{350d},new[]{20d},new[]{26d},
        new Dictionary<string,IReadOnlyList<double>>{{"ORI",new[]{irr}}},new[]{6});
    var zone=new Iso52016ZoneInput("Z",60,600000,5,.4,.1,1,1,100000,100000);
    return new Iso52016HourlySolverInput(zone,new[]{window,wall},b,0,1,23,src);
}
var model=new EpbLightingDaylightDeskModel("WIN",115,1,.02,0,"MODEL:R1:DESK_CALIBRATION");
EpbLightingRuntimeControl Control(double target=500) => new(EpbLightingRuntimeControlKind.IlluminanceClosedLoop,
    target,0,"MODEL:R1:USER_INPUT",src)
    {DeskIlluminanceModel=model,RatedArtificialIlluminanceLux=600};
EawLuxClosedLoopLightingController Controller(EpbLightingRuntimeControl control,bool dim,bool occupied=true,bool previousOn=false)
    =>new(control,dim,100,500,occupied,previousOn);

// No blind: 350 W/m2 × 115 lm/W × .02 × .7 = 563.5 lx > 500; no electric light.
var open=Controller(Control(),false);
var freeOpen=Iso52016HourlySolver.Calculate(Base(350) with{InteractiveInternalGainsController=open});
Near(open.LastDeskIlluminanceLux!.Value,563.5,1e-9,"open blind task-plane lux");
Near(open.LastResolvedFactor,0,1e-12,"open blind -> no artificial light");
Near(open.LastArtificialIlluminanceLux!.Value,0,1e-12,"daylight is sufficient");
Check(open.CommittedOn is null,"preview does not commit controller state");
open.CommitAcceptedHour();Check(open.CommittedOn==false&&open.CommitCount==1,"off state committed once");
Reject(open.CommitAcceptedHour,"double commit prohibited");

EawSimpleSolarProtectionHourController ClosedShade()
{
    var shade=new EawWindowEnvelopeOverride("OPEN1",ActivatedSolarEnergyTransmittance:.12,
        SolarProtectionType:"EXTERNAL",SolarProtectionHourlyControl:"ISO_REFERENCE_IRRADIANCE")
        {ActivatedDaylightTransmittance=.25};
    var state=new EawSimpleSolarProtectionRuntimeState("OPEN1",window,shade);
    return new EawSimpleSolarProtectionHourController(
        new List<(EawSimpleSolarProtectionRuntimeState,double)>{(state,350)},previewOnly:true);
}

// Solar overload -> blinds close to tau_v=.25 -> task-plane lux=201.25 -> non-dim full ON.
var binary=Controller(Control(),false);
var shade=ClosedShade();
var closed=Iso52016HourlySolver.Calculate(Base(350) with{
    InteractiveTransparentStateController=shade,InteractiveInternalGainsController=binary});
Near(binary.LastCurrentVisibleTransmittance!.Value,.25,1e-12,"activated tau-v is not gTot");
Near(binary.LastDeskIlluminanceLux!.Value,201.25,1e-9,"after blind task-plane lux");
Near(binary.LastResolvedFactor,1,1e-12,"non-dim forced 100% on");
Near(binary.LastArtificialIlluminanceLux!.Value,600,1e-12,"full output artificial lux");
Check(binary.CommittedOn is null,"blind preview does not commit light");
Check(shade.IsPreviewOnly,"solar state remains preview until acceptance");
binary.CommitAcceptedHour();Check(binary.CommittedOn==true,"accepted on state committed");

// Calibrated dimming: at half light output electrical input is 60% of rated.
var curve=new[]{new EpbLightingDimmingPoint(0,0),new EpbLightingDimmingPoint(.5,.6),new EpbLightingDimmingPoint(1,1)};
var dim=Controller(Control() with{DimmingCurve=curve},true);
var dimSolver=Iso52016HourlySolver.Calculate(Base(350) with{
    InteractiveTransparentStateController=ClosedShade(),InteractiveInternalGainsController=dim});
var wantedLux=500-201.25;
var expectedElectricFraction=(wantedLux/600)*1.2;
Near(dim.LastResolvedFactor,expectedElectricFraction,1e-10,"manufacturer curve sets electrical input");
Near(dim.LastArtificialIlluminanceLux!.Value,wantedLux,1e-8,"dimming tops up only missing lux");
Check(dim.LastResolvedFactor is >0 and <1,"actual dimming between off and rated");

// Non-dim partial operation through two separate source-declared ON/OFF groups.
var staged=Controller(Control() with{SwitchingGroups=new[]{
    new EpbLightingSwitchGroup("near-window",325,.5),
    new EpbLightingSwitchGroup("deep-room",275,.5)}},false);
var stageSolver=Iso52016HourlySolver.Calculate(Base(350) with{
    InteractiveTransparentStateController=ClosedShade(),InteractiveInternalGainsController=staged});
Near(staged.LastResolvedFactor,.5,1e-12,"one of two nondimmable groups ON");
Near(staged.LastArtificialIlluminanceLux!.Value,325,1e-12,"switched source-backed group lux");

// Occupancy is gating, not an arbitrary 0.25 fractional power for non-dimmable hardware.
var absent=Controller(Control(),false,occupied:false);
Iso52016HourlySolver.Calculate(Base(350) with{
    InteractiveTransparentStateController=ClosedShade(),InteractiveInternalGainsController=absent});
Near(absent.LastResolvedFactor,0,1e-12,"unoccupied light OFF");

// 0 sun: artificial light ON (and no invented b_dayl lux at night).
var night=Controller(Control(),false);
Iso52016HourlySolver.Calculate(Base(0) with{InteractiveInternalGainsController=night});
Near(night.LastDeskIlluminanceLux!.Value,0,1e-12,"night daylight 0 lx");
Near(night.LastResolvedFactor,1,1e-12,"night full power when occupied");

// ISO 7730/52016/Stage J2 trial solve repeats the same thermal hour.
// Lighting and blinds must remain uncommitted throughout all Picard iterations.
var physiology=new EpbSiaHumanPhysiology(1.2,1,.5,21,26,0,"MODEL:R1:SIA_PERSON");
var coupling=new EawIso7730CouplingSettings(
    new Dictionary<string,IReadOnlyList<double>>{{"Z",new[]{.02}}},
    new Dictionary<string,string>{{"Z","MODEL:R1:PLANTS"}});
var humanLight=Controller(Control(),false);
var humanShade=ClosedShade();
var (humanThermal,humanReceipt,_) = EawIso7730CoupledHour.Solve(
    0,"Z",Base(350) with{InteractiveTransparentStateController=humanShade,
       InteractiveInternalGainsController=humanLight},
    100,3,physiology,.02,.008,101325,
    generation=>.008+generation*2e-6,coupling);
Check(humanReceipt.Iterations>=2,"lux controller participates in Picard thermal/moisture iterations");
Check(humanLight.CommittedOn is null && humanLight.CommitCount==0,"no lighting commit during repeated thermal trials");
Near(humanLight.LastDeskIlluminanceLux!.Value,201.25,1e-9,"Picard uses active blinds tau-v for daylight");
Near(humanReceipt.SolverMrtC,humanThermal.MeanRadiantTemperatureCelsius[0],1e-11,"existing MRT remains solver-owned");
humanLight.CommitAcceptedHour();Check(humanLight.CommitCount==1,"accepted coupled hour has one lighting commit");

var flatSource=new LightingHourInput("Z","C1","MODEL:R1:EN15193",new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero),
    1,500,1,1,1,.5,0,20,0,0,.8,.3,.6);
var baseReceipt=EpbLightingBridge.CalculateHours(new[]{flatSource})[0];
var accepted=EawEn15193HourlyFlux.AcceptedWithDaylightControl(flatSource,baseReceipt,500,
    dim.LastResolvedFactor,EawEn15193HourlyFlux.LuxQualification);
Near(accepted.OperationElectricalEnergyKwh,500*dim.LastResolvedFactor/1000,1e-12,"electrical energy tracks dimmer");
Near(accepted.StandbyElectricalEnergyKwh,baseReceipt.StandbyElectricalEnergyKwh,1e-12,"standby unaffected");
Near(accepted.TotalElectricalEnergyKwh,accepted.OperationElectricalEnergyKwh+accepted.StandbyElectricalEnergyKwh,1e-12,"electric closure");
Near(accepted.ConvectiveHeatGainW+accepted.RadiantHeatGainW,
    accepted.OperationElectricalEnergyKwh*1000*.8+accepted.StandbyElectricalEnergyKwh*1000*.3,1e-10,"heat closure");
Check(accepted.FactorQualification==EawEn15193HourlyFlux.LuxQualification,"simplified daylight not falsely claimed as Annex F9");

Reject(()=>Controller(Control(),true),"dimming YES without characteristic");
Reject(()=>new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.IlluminanceClosedLoop,500,0,"source",src)
    {RatedArtificialIlluminanceLux=600}.Validate(),"desk geometry required");
Reject(()=>(Control() with{DimmingCurve=new[]{new EpbLightingDimmingPoint(0,0),new EpbLightingDimmingPoint(1,.5)}}).Validate(),"non-full electrical endpoint");
Reject(()=>(Control() with{SwitchingGroups=new[]{new EpbLightingSwitchGroup("g",300,.3)}}).Validate(),"group power shares don't sum 1");
Reject(()=>Controller(Control() with{DimmingCurve=curve},false),"curve on non-dimmable system rejected");
Reject(()=>Controller(Control() with{DimmingCurve=curve,SwitchingGroups=new[]{new EpbLightingSwitchGroup("g",600,1)}},true),"dimming and staged configuration conflict");
Reject(()=>Controller(Control() with{DeskIlluminanceModel=model with{SourceId="UNSOURCED"}},false),"invalid calibration source");
Console.WriteLine($"WP014-R1 DAYLIGHT CLOSED LOOP PASS={passed}; shade={binary.LastDeskIlluminanceLux:0.###}lx; no-dim={binary.LastResolvedFactor:0.###}; dim={dim.LastResolvedFactor:0.###}; staged={staged.LastResolvedFactor:0.###}");
