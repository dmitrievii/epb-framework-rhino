using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var passes=0;
void Check(bool valid,string name)
{
    if(!valid)throw new InvalidOperationException("FAIL "+name);
    Console.WriteLine("PASS "+name);passes++;
}
void Near(double actual,double expected,double eps,string name)
    =>Check(double.IsFinite(actual) && Math.Abs(actual-expected)<eps,name+$" actual={actual:R}, expected={expected:R}");
void Throws(Action action,string name)
{
    try{action();}catch(InvalidOperationException){Check(true,name);return;}
    throw new InvalidOperationException("Expected refusal: "+name);
}
var source=new EpbSourceReference("MODEL:R4_TEST","2026",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var opening=new Iso52016ElementInput("WIN",Iso52016ElementKind.TransparentExterior,
    12,null,1.1,0,Iso52016MassDistributionClass.M,0,.55,2.5,5,20,5,.5,"ORI",Source:source)
    {DaylightTransmittance=.7};
var wall=new Iso52016ElementInput("W",Iso52016ElementKind.OpaqueExterior,50,2,null,
    100000,Iso52016MassDistributionClass.D,.6,0,2.5,5.13,20,4.14,.5,"ORI");
var b=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{22d},new[]{22d},
    new[]{10d},new[]{350d},new[]{20d},new[]{26d},
    new Dictionary<string,IReadOnlyList<double>>{{"ORI",new[]{350d}}},new[]{6});
var zone=new Iso52016ZoneInput("Z",60,600000,5,.4,.1,1,1,100000,100000);
var baseOne=new Iso52016HourlySolverInput(zone,new[]{opening,wall},b,0,1,23,source);
var profile=new EpbSiaHumanPhysiology(1.2,1d,.5d,21d,26d,0,"MODEL:SIA2024:PERSONS");
var settings=new EawIso7730CouplingSettings(
    new Dictionary<string,IReadOnlyList<double>>{{"Z",new[]{.02d}}},
    new Dictionary<string,string>{{"Z","MODEL:PLANTS:Z"}});
var lightSource=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.DaylightResponsive,
    500d,0d,"MODEL:R4_LIGHTING",source){ReferenceVisibleTransmittance=.7};
var lighting=new EawSiaDaylightResponsiveLightingController(100,500,lightSource);
var windowOverride=new EawWindowEnvelopeOverride("OPEN1",ActivatedSolarEnergyTransmittance:.12,
    SolarProtectionType:"EXTERNAL",SolarProtectionHourlyControl:"ISO_REFERENCE_IRRADIANCE")
    {ActivatedDaylightTransmittance=.25};
var state=new EawSimpleSolarProtectionRuntimeState("OPEN1",opening,windowOverride);
var controller=new EawSimpleSolarProtectionHourController(
    new List<(EawSimpleSolarProtectionRuntimeState,double)>{(state,350)},previewOnly:true);
var guarded=baseOne with {InteractiveTransparentStateController=controller,
    InteractiveInternalGainsController=lighting};
var (solved,receipt,executed)=EawIso7730CoupledHour.Solve(
    0,"Z",guarded,100,3,profile,.02,.008,101325,
    generation=>.008+generation*2e-6,settings);
Check(receipt.Iterations>=2,"Picard iterations >=2");
Check(state.ControlledHours==0,"No solar transaction commit in trial iterations");
Check(!state.PreviousClosed && state.ProposedClosed,"Solar proposal is closed; prior is open");
Check(lighting.LastAdjusted,"Daylight lighting reacts to reduced active tau-v");
Near(lighting.LastCurrentVisibleTransmittance??double.NaN,.25,1e-10,"Executed window tau-v delivered to lighting");
Near(executed.Boundary.InternalHeatGainsWatts[0],250,1e-9,"Legacy people removed once");
Near(receipt.SolverMrtC,solved.MeanRadiantTemperatureCelsius[0],1e-12,"Only existing solver MRT used");
Near(receipt.Human.ConvectiveGainW+receipt.Human.RadiantGainW+
    receipt.Human.LatentHeatW+receipt.Human.BodyStorageResidualW,
    receipt.Human.MetabolicHeatAfterWorkW,1e-7,"Human heat-energy balance");
Near(baseOne.Boundary.InternalHeatGainsWatts[0],350,1e-12,"Frozen base gains remain unchanged");
controller.CommitAcceptedHour();
Check(state.ControlledHours==1 && state.PreviousClosed,"Solar hysteresis commits once after acceptance");
Throws(controller.CommitAcceptedHour,"Duplicate solar commit refused");

// Non-controlling lighting also remains side-effect free under repeated attempts.
var standaloneLighting=new EawSiaDaylightResponsiveLightingController(100,500,lightSource);
var (_,withoutSolar,_)=EawIso7730CoupledHour.Solve(0,"Z",baseOne with{
    InteractiveInternalGainsController=standaloneLighting},100,3,profile,.02,.008,101325,
    generation=>.008+generation*2e-6,settings);
Check(!standaloneLighting.LastAdjusted,"No invented daylight loss without solar protection");
Check(withoutSolar.Iterations>=2,"Lighting-only coupled iterative hour converges");

Throws(()=>EawIso7730CoupledHour.Solve(0,"Z",baseOne with {
    InteractiveTransparentStateController=new EawSimpleSolarProtectionHourController(
        new List<(EawSimpleSolarProtectionRuntimeState,double)>{(state,350)})
    },100,3,profile,.02,.008,101325,generation=>.008+generation*2e-6,settings),
    "State-mutating trial solar controller refused");
// Both the end-to-end materializer and direct one-hour solve must reject
// a closed-shade state with no independently sourced visible transmittance.
var missingVisibleState=new EawSimpleSolarProtectionRuntimeState("OPEN1",opening,
    new EawWindowEnvelopeOverride("OPEN1",ActivatedSolarEnergyTransmittance:.12,
        SolarProtectionType:"EXTERNAL",SolarProtectionHourlyControl:"ISO_REFERENCE_IRRADIANCE"));
var missingVisibleController=new EawSimpleSolarProtectionHourController(
    new List<(EawSimpleSolarProtectionRuntimeState,double)>{(missingVisibleState,350)},previewOnly:true);
Throws(()=>EawIso7730CoupledHour.Solve(0,"Z",baseOne with{
        InteractiveTransparentStateController=missingVisibleController,
        InteractiveInternalGainsController=lighting},100,3,profile,.02,.008,101325,
        generation=>.008+generation*2e-6,settings),
    "Daylight/solar direct solver refuses missing activated tau-v");
Console.WriteLine($"WP013-R4 transactional controllers: PASS={passes}; iterations={receipt.Iterations}");
