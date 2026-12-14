using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13370;

var pass = 0;
void Require(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL: " + name);
    pass++;
}
void Near(double actual, double expected, double tol, string name)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tol)
        throw new Exception($"FAIL: {name}: actual={actual:R}, expected={expected:R}, tol={tol:R}");
    pass++;
}
void Throws<T>(Action a, string name) where T : Exception
{
    try { a(); } catch (T) { pass++; return; }
    throw new Exception("FAIL: expected " + typeof(T).Name + ": " + name);
}

// Identity / M2-5.
Require(Iso13370Standard.Descriptor.Id == "EN_ISO_13370", "standard id");
Require(Iso13370Standard.Descriptor.Modules.Any(x => x.Module == IVANCALC.Epb.Core.Modules.EpbModule.M2Building && x.Submodule == 5), "M2-5 registration");
Require(Iso13370NormativeCoverage.EquationProcedureCount == 67, "67 formula/procedure surfaces registered");
Require(Iso13370NormativeCoverage.Items.All(x => !string.IsNullOrWhiteSpace(x.Status)), "coverage classified");

// Tables and Annex-B choices.
var sand = Iso13370Tables.Ground(EpbGroundSoilCategory.SandOrGravel);
Near(sand.LambdaGround, 2.0, 0, "Table 7 sand/gravel lambda");
Near(sand.VolumetricHeatCapacity, 2e6, 0, "Table 7 sand/gravel capacity");
Near(Iso13370Tables.WindShieldingFactor(1), 0.02, 0, "Table 8 category 1");
Near(Iso13370Tables.WindShieldingFactor(2), 0.05, 0, "Table 8 category 2");
Near(Iso13370Tables.WindShieldingFactor(3), 0.10, 0, "Table 8 category 3");
Near(Iso13370Tables.PeriodicPenetrationDepthTableH1(EpbGroundSoilCategory.SandOrGravel), 3.2, 0, "Table H.1 category 2");
Near(Iso13370Tables.PhaseDifferenceTableH2("slab_vertical_or_external_edge_insulation").BetaMonths, 2.0, 0, "Table H.2 phase");
var choices = Iso13370ChoiceSet.InformativeAnnexB;
Require(choices.AllowMethodC, "Annex B method c");
Require(choices.ThermalBridgeMethod == "ISO_14683_DEFAULT_VALUES", "Annex B thermal bridge default owner");
Require(choices.HeatFlowMethod == Iso13370GroundHeatFlowMethod.AnnualAverage, "Annex B annual average choice");
Require(choices.DefaultSoilCategory == EpbGroundSoilCategory.SandOrGravel, "Annex B category 2");
Require(!choices.AllowFlowingGroundWater, "Annex B no groundwater allowance");
Require(choices.DefaultWindShieldingCategory == 2, "Annex B wind category 2");
Require(choices.AllowPartialBasementApproximation && choices.AllowAnnexDEdgeInsulation, "Annex B partial basement and edge insulation");

// Main Formulae (1)-(20) and procedure 7.5.
Near(Iso13370Equations.Eq1SteadyStateGroundHeatTransferCoefficient(100, 0.45, 40, 0.05), 47.0, 1e-12, "Eq1");
Near(Iso13370Equations.Eq2CharacteristicDimension(100, 40), 5.0, 1e-12, "Eq2");
Near(Iso13370Equations.Eq3SlabEquivalentThickness(.30, 2.0, .17, .25, .04), 1.22, 1e-12, "Eq3");
var eq4 = 4.0/(Math.PI*5+1)*Math.Log(Math.PI*5/1+1);
Near(Iso13370Equations.Eq4SlabUValueModerate(5,1,2), eq4, 1e-14, "Eq4");
Near(Iso13370Equations.Eq5SlabUValueWellInsulated(5,6,2), 2.0/(0.457*5+6), 1e-14, "Eq5");
var rg=Iso13370Equations.Eq7EffectiveGroundResistance(5,2);
Near(rg,1.1425,1e-14,"Eq7");
Near(Iso13370Equations.Eq6SlabUValueWellInsulatedResistance(.17,4.69,.04,.30,2,rg),1.0/(.17+4.69+.04+.15+rg),1e-14,"Eq6");
Near(Iso13370Equations.Eq8SuspendedFloorUValue(.5,.4,.2),1.0/(1/.5+1/.6),1e-14,"Eq8");
Near(Iso13370Equations.Eq9SuspendedGroundEquivalentThickness(.30,2,.17,.5,.04),1.72,1e-14,"Eq9");
Near(Iso13370Equations.Eq10SuspendedGroundUValue(5,1,2),eq4,1e-14,"Eq10");
Near(Iso13370Equations.Eq11UnderfloorExternalExchangeUValue(.6,1.2,5,.001,4,.05),.346,1e-14,"Eq11");
Near(Iso13370Equations.Eq12BasementFloorEquivalentThickness(.30,2,.17,1.5,.04),3.72,1e-14,"Eq12");
var eq13=4.0/(Math.PI*6+2)*Math.Log(Math.PI*6/2+1);
Near(Iso13370Equations.Eq13BasementFloorUValueModerate(6,1,2,2),eq13,1e-14,"Eq13");
Near(Iso13370Equations.Eq14BasementFloorUValueWellInsulated(5,4,2,2),2.0/(.457*5+4+1),1e-14,"Eq14");
Near(Iso13370Equations.Eq15BasementWallEquivalentThickness(2,.13,2,.04),4.34,1e-14,"Eq15");
var eq16=(4.0/(Math.PI*2))*(1+0.5*1/(1+2))*Math.Log(2.0/4+1);
Near(Iso13370Equations.Eq16BasementWallUValue(2,1,4,2),eq16,1e-14,"Eq16");
Near(Iso13370Equations.Eq17WholeHeatedBasementEffectiveUValue(100,.25,2,40,.2),(25+16)/180.0,1e-14,"Eq17");
Near(Iso13370Equations.Eq18HeatedBasementGroundHeatTransferCoefficient(100,.25,2,40,.2,.05),43,1e-14,"Eq18");
var ext=100*.25+2*40*.2+.8*40*.4+.28*1.23*.3*250;
Near(Iso13370Equations.Eq19UnheatedBasementUValue(100,.6,.25,2,40,.2,.8,.4,.28,1.23,.3,250),1.0/(1/.6+100/ext),1e-14,"Eq19");
Near(Iso13370Equations.Eq20EffectiveFloorResistance(.5,.17),1.83,1e-14,"Eq20");
Near(Iso13370Equations.Procedure75PartlyHeatedBasement(1000,400,60,40),760,1e-14,"Procedure 7.5");
Throws<ArgumentOutOfRangeException>(()=>Iso13370Equations.Eq4SlabUValueModerate(5,5,2),"Eq4 boundary fail closed");
Throws<ArgumentOutOfRangeException>(()=>Iso13370Equations.Eq5SlabUValueWellInsulated(5,4.99,2),"Eq5 boundary fail closed");
Throws<ArgumentOutOfRangeException>(()=>Iso13370Equations.Eq20EffectiveFloorResistance(10,.2),"Eq20 negative R fail closed");

// Annex C.
Near(Iso13370Equations.C1MonthlyInternalTemperature(20,2,1,1),18,1e-14,"C1");
Near(Iso13370Equations.C2MonthlyExternalTemperature(8,10,7,1),18,1e-14,"C2");
var c3Expected=100*15-10*2*Math.Cos(2*Math.PI*(1-1+0)/12)+15*10*Math.Cos(2*Math.PI*(1-1-1)/12);
Near(Iso13370Equations.C3MonthlyHeatFlowSinusoidal(100,20,5,10,2,15,10,1,1,0,1),c3Expected,1e-12,"C3");
Near(Iso13370Equations.C4MonthlyHeatFlowAverageTemperatures(.3,100,40,.05,20,5,18,0,10,15),.3*100*15+40*.05*18-10*2+15*5,1e-12,"C4");
var gamma=12.0/(6*Math.PI);
Near(Iso13370Equations.C6SeasonalGamma(6),gamma,1e-14,"C6");
Near(Iso13370Equations.C5HeatingSeasonAverageHeatFlow(100,20,5,10,2,15,10,6),1500-gamma*20+gamma*150,1e-12,"C5");
Near(Iso13370Equations.C7CoolingSeasonAverageHeatFlow(100,20,5,10,2,15,10,6),1500+gamma*20-gamma*150,1e-12,"C7");
Near(Iso13370Equations.C8AnnualAverageHeatFlow(100,20,5),1500,1e-14,"C8");
Near(Iso13370Equations.C9MaximumMonthlyHeatFlow(100,20,5,15,10),1650,1e-14,"C9");
Near(Iso13370Equations.C10MonthlyGroundHeatTransferCoefficient(1500,20,5),100,1e-14,"C10");
var hgs=new[]{100d,110,120,130,140,150}; var tis=new[]{20d,19,18,17,16,15}; var tes=new[]{0d,0,0,0,0,0};
Near(Iso13370Equations.C11HeatingSeasonAdjustedGroundCoefficient(hgs,tis,tes,20,5),(750.0/6)*((20+19+18+17+16+15)/(6.0*15)),1e-12,"C11 final-standard ratio");
var cgs=new[]{90d,91,92,93,94,95}; var cti=new[]{15d,14,13,12,11,10}; var cte=new[]{0d,0,0,0,0,0};
Near(Iso13370Equations.C12CoolingSeasonAdjustedGroundCoefficient(cgs,cti,cte,20,5),(555.0/6)*((15+14+13+12+11+10)/(6.0*15)),1e-12,"C12 final-standard ratio");
var jan=Iso13370Equations.C14MonthlyHeatTransferEnergy(31,100); var feb=Iso13370Equations.C14MonthlyHeatTransferEnergy(28,110);
Near(Iso13370Equations.C13TotalHeatTransfer(new[]{jan,feb}),jan+feb,1e-6,"C13/C14");
Near(Iso13370Equations.C15SeasonHeatTransferEnergy(59,105),86400*59*105,1e-6,"C15");
Throws<ArgumentException>(()=>Iso13370Equations.C11HeatingSeasonAdjustedGroundCoefficient(new[]{1d},new[]{1d},new[]{1d},20,5),"C11 exactly six months");

// Annex D.
Near(Iso13370Equations.D2AdditionalThermalResistance(2.5,.2,2),2.4,1e-14,"D2");
Near(Iso13370Equations.D1AdditionalEquivalentThickness(2.4,2),4.8,1e-14,"D1");
Near(Iso13370Equations.D3GroundHeatTransferWithEdgeInsulation(100,.4,40,.05,-.02),41.2,1e-14,"D3");
Near(Iso13370Equations.D4SlabUValueWithEdgeInsulation(.4,5,-.02),.392,1e-14,"D4");
var d5=-(2/Math.PI)*(Math.Log(1.0/1.2+1)-Math.Log(1.0/(1.2+4.8)+1));
Near(Iso13370Equations.D5HorizontalEdgeInsulationPsi(1,1.2,4.8,2),d5,1e-14,"D5");
var d6=-(2/Math.PI)*(Math.Log(2.0/1.2+1)-Math.Log(2.0/(1.2+4.8)+1));
Near(Iso13370Equations.D6VerticalEdgeInsulationPsi(1,1.2,4.8,2),d6,1e-14,"D6");
Throws<ArgumentOutOfRangeException>(()=>Iso13370Equations.D3GroundHeatTransferWithEdgeInsulation(100,.4,40,.05,.01),"D3 edge psi sign");

// Annex E.
Near(Iso13370Equations.AnnexEAverageEdgeWidth(40,20),2,1e-14,"Annex E helper b");
var e1=Iso13370Equations.E1EdgeRegionHeatFlow(1000,40,60,2,1,5);
Near(e1,437.5,1e-12,"E1");
Near(Iso13370Equations.E2CentralRegionHeatFlow(1000,e1),562.5,1e-12,"E2");
Near(Iso13370Equations.E3EdgeHeatFluxDensity(600,40),15,1e-14,"E3");
Near(Iso13370Equations.E4CentralHeatFluxDensity(300,60),5,1e-14,"E4");

// Annex F. F.2 discriminator includes explicit subtraction of edge-related term.
Near(Iso13370Equations.AnnexFGroundHalfMetreResistance(2),.25,1e-14,"Annex F 0.5m Rg");
Near(Iso13370Equations.AnnexFGroundHalfMetreArealHeatCapacity(2e6),1e6,1e-8,"Annex F 0.5m capacity");
Near(Iso13370Equations.F1VirtualLayerResistance(.3,.17,1.5,.25),1.4133333333333336,1e-14,"F1");
Near(Iso13370Equations.F2MonthlyVirtualGroundTemperature(20,900,40,.05,20,5,100,.3),-9,1e-14,"F2 final-standard edge subtraction");
Near(Iso13370Equations.F3TimeStepVirtualGroundTemperature(20,600,100,.3),0,1e-14,"F3 interface");

// Annex G.
Near(Iso13370Equations.G4NaturalUnderfloorVentilationRate(.001,4,.05,40),.00472,1e-14,"G4");
Near(Iso13370Equations.G2DeepUnderfloorGroundUValue(.3,.8,40,.2,100),.364,1e-14,"G2");
var g7=Iso13370Equations.G7SuspendedUUnventilated(.5,.4,.6,1.2,5);
Near(g7,.2895622895622896,1e-14,"G7");
Near(Iso13370Equations.G6SuspendedUMechanicalVentilationFromOutside(.5,.4,.6,1.2,5,.02,1008,1.23,100),.3259014128448545,1e-14,"G6");
Near(Iso13370Equations.G5SuspendedUMechanicalVentilationFromInside(.5,.4,.6,1.2,5,0,1008,1.23,100),g7,1e-14,"G5 zero ventilation = G7");
var g1=Iso13370Equations.G1UnderfloorSpaceAverageTemperature(100,.5,20,.00472,1008,1.23,0,.4,.6,40,1.2,5);
Require(double.IsFinite(g1),"G1 finite");
var g3=Iso13370Equations.G3GeneralSuspendedFloorUValue(100,.5,.4,.6,40,1.2,.00472,1008,1.23,20,5,5);
Require(g3>0,"G3 positive");

// Annex H.
var delta=Iso13370Equations.H1PeriodicPenetrationDepth(2,2e6);
Near(delta,3.166,0.004,"H1");
var h2=Iso13370Equations.H2SlabInternalPeriodicCoefficient(100,2,1,3.2);
Near(h2,100*2.0*Math.Sqrt(2.0/(Math.Pow(1+3.2,2)+1)),1e-12,"H2");
var h3=Iso13370Equations.H3SlabExternalPeriodicCoefficient(40,2,3.2,1);
Near(h3,.37*40*2*Math.Log(3.2+1),1e-12,"H3");
Near(Iso13370Equations.H4HorizontalEdgeExternalPeriodicCoefficient(40,2,3.2,1,0,1),h3,1e-12,"H4 dprime=0 discriminator");
Near(Iso13370Equations.H5VerticalEdgeExternalPeriodicCoefficient(40,2,3.2,1,0,1),h3,1e-12,"H5 dprime=0 discriminator");
Require(Iso13370Equations.H6SuspendedInternalPeriodicCoefficient(100,.5,2,3.2,.3)>0,"H6 positive");
Require(Iso13370Equations.H7SuspendedExternalPeriodicCoefficient(100,40,.5,2,3.2,1.2,.3)>0,"H7 positive");
Require(Iso13370Equations.H8HeatedBasementInternalPeriodicCoefficient(100,40,2,2,1.2,1.5,3.2)>0,"H8 positive");
Near(Iso13370Equations.H9HeatedBasementExternalPeriodicCoefficient(40,0,2,3.2,1.2,1.5),.37*40*2*Math.Log(3.2/1.2+1),1e-12,"H9 z=0 slab limit");
Require(Iso13370Equations.H10UnheatedBasementInternalPeriodicCoefficient(100,40,2,2,3.2,.8,.4,.3,250,.6)>0,"H10 positive");
Require(Iso13370Equations.H11UnheatedBasementExternalPeriodicCoefficient(100,40,2,2,3.2,1.2,.8,.4,.3,250,.6)>0,"H11 positive");

// High-level calculator: default Table 7 path, complete Psi path and fail-closed incomplete Psi path.
var geo=new EpbGroundContactGeometry(100,40);
var props=Iso13370Calculator.GroundPropertiesFromTable(EpbGroundSoilCategory.SandOrGravel);
var explicitPsi=new EpbGroundThermalBridge(.05,EpbGroundThermalBridgeSourceKind.Explicit,Iso13370Standard.Source("6.6.2",note:"test explicit Psi"));
var slabInput=new Iso13370SlabOnGroundInput(geo,props,.3,.25,.17,.04,explicitPsi);
var perf=Iso13370Calculator.CalculateSlabOnGround(slabInput);
Near(perf.CharacteristicDimensionMetres,5,1e-14,"calculator B");
Near(perf.ThermalTransmittanceWattsPerSquareMetreKelvin,Iso13370Equations.Eq4SlabUValueModerate(5,1.22,2),1e-14,"calculator slab U");
Near(perf.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin!.Value,100*perf.ThermalTransmittanceWattsPerSquareMetreKelvin+2,1e-12,"calculator Hg");
var pending=Iso13370Calculator.CalculateSlabOnGround(slabInput with { WallFloorThermalBridge=null });
Require(!pending.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin.HasValue,"missing Psi does not assume zero");
Require(pending.Diagnostics.Any(x=>x.Contains("PENDING_ISO14683")),"missing Psi diagnostic");
var climate=new Iso13370MonthlyClimateInput(new[]{20d,20,20,21,21,22,22,22,21,21,20,20},new[]{0d,2,6,10,15,18,20,19,15,10,5,1},21,9,1,11,1);
var periodic=Iso13370Calculator.CalculateSlabMonthly(slabInput,climate);
Require(periodic.MonthlyHeatFlowWatts.Count==12 && periodic.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin.Count==12,"monthly 12 cells");
Require(double.IsFinite(periodic.HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin)&&double.IsFinite(periodic.CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin),"monthly adjusted coefficients finite");
Throws<Iso13370DependencyRequiredException>(()=>Iso13370Calculator.CalculateSlabMonthly(slabInput with { WallFloorThermalBridge=null },climate),"monthly fail closed pending ISO14683");

// Annex D high-level route.
var edge=new EpbGroundEdgeInsulation(EpbGroundEdgeInsulationKind.Horizontal,1,.2,2.5,Iso13370Standard.Source("Annex D"));
var edgePerf=Iso13370Calculator.CalculateSlabOnGround(slabInput with { EdgeInsulation=edge });
Require(edgePerf.ThermalTransmittanceWattsPerSquareMetreKelvin < perf.ThermalTransmittanceWattsPerSquareMetreKelvin,"edge insulation reduces U");

// High-level suspended floor, heated/unheated basement and ISO 6946 adapter.
var susGeo = new EpbGroundContactGeometry(100, 40, FloorHeightAboveGroundMetres: 0.6);
var susInput = new Iso13370SuspendedFloorInput(
    susGeo, props, .30, .50, .25, .60, .001, 4.0, .05, explicitPsi);
var susPerf = Iso13370Calculator.CalculateSuspendedFloor(susInput);
var susDg = Iso13370Equations.Eq9SuspendedGroundEquivalentThickness(.30, 2.0, .17, .25, .04);
var susUg = Iso13370Equations.Eq10SuspendedGroundUValue(5.0, susDg, 2.0);
var susUx = Iso13370Equations.Eq11UnderfloorExternalExchangeUValue(.6, .60, 5.0, .001, 4.0, .05);
var susExpectedU = Iso13370Equations.Eq8SuspendedFloorUValue(.50, susUg, susUx);
Near(susPerf.ThermalTransmittanceWattsPerSquareMetreKelvin, susExpectedU, 1e-14, "calculator suspended U");
Near(susPerf.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin!.Value, 100*susExpectedU+2.0, 1e-12, "calculator suspended Hg");
Throws<Iso13370DependencyRequiredException>(() => Iso13370Calculator.CalculateSuspendedFloor(susInput with { Geometry = susGeo with { BasementDepthMetres = .51 } }), "suspended deep underfloor fail closed");

var basementGeo = new EpbGroundContactGeometry(100, 40, BasementDepthMetres: 2.0);
var heatedInput = new Iso13370HeatedBasementInput(basementGeo, props, .30, 1.5, 2.0, explicitPsi);
var heatedPerf = Iso13370Calculator.CalculateHeatedBasement(heatedInput);
var hbDf = Iso13370Equations.Eq12BasementFloorEquivalentThickness(.30, 2.0, .17, 1.5, .04);
var hbUf = (hbDf + 1.0) < 5.0
    ? Iso13370Equations.Eq13BasementFloorUValueModerate(5.0, hbDf, 2.0, 2.0)
    : Iso13370Equations.Eq14BasementFloorUValueWellInsulated(5.0, hbDf, 2.0, 2.0);
var hbDwb = Iso13370Equations.Eq15BasementWallEquivalentThickness(2.0, .17, 2.0, .04);
var hbUw = Iso13370Equations.Eq16BasementWallUValue(2.0, hbDf, hbDwb, 2.0);
var hbUeff = Iso13370Equations.Eq17WholeHeatedBasementEffectiveUValue(100, hbUf, 2.0, 40, hbUw);
Near(heatedPerf.ThermalTransmittanceWattsPerSquareMetreKelvin, hbUeff, 1e-14, "calculator heated basement Ueff");
Near(heatedPerf.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin!.Value, Iso13370Equations.Eq18HeatedBasementGroundHeatTransferCoefficient(100,hbUf,2,40,hbUw,.05), 1e-12, "calculator heated basement Hg");
Throws<ArgumentOutOfRangeException>(() => Iso13370Calculator.CalculateHeatedBasement(heatedInput with { Geometry = basementGeo with { BasementDepthMetres = 0 } }), "heated basement z=0 routes to slab");

var unheatedInput = new Iso13370UnheatedBasementInput(heatedInput, .6, .8, .4, .3, 250);
var unheatedPerf = Iso13370Calculator.CalculateUnheatedBasement(unheatedInput);
var ubExpected = Iso13370Equations.Eq19UnheatedBasementUValue(100,.6,hbUf,2,40,hbUw,.8,.4,Iso13370Tables.AirSpecificHeatWattHoursPerKgKelvin,Iso13370Tables.AirDensityKgPerCubicMetre,.3,250);
Near(unheatedPerf.ThermalTransmittanceWattsPerSquareMetreKelvin, ubExpected, 1e-14, "calculator unheated basement U");
Near(unheatedPerf.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin!.Value, Iso13370Equations.Eq1SteadyStateGroundHeatTransferCoefficient(100,ubExpected,40,.05), 1e-12, "calculator unheated basement Hg");

var dir = new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Downward, .17, .04, 2.5, 2.71, 1/2.71, 0, 1/2.71);
var iso6946Result = new EpbConstructionThermalPerformance(
    "EN_ISO_6946",
    dir with { HeatFlowDirection = EpbHeatFlowDirection.Upward },
    dir with { HeatFlowDirection = EpbHeatFlowDirection.Horizontal },
    dir,
    EpbThermalTransmittanceSourceKind.CalculatedByStandard,
    Iso13370Standard.Source("6.4.2", note: "synthetic ISO 6946 upstream result for adapter test"),
    Array.Empty<string>());
Near(Iso13370Calculator.ComponentResistanceFromIso6946(iso6946Result, EpbHeatFlowDirection.Downward), 2.5, 0, "ISO6946 -> ISO13370 resistance adapter");
Throws<ArgumentException>(() => Iso13370Calculator.ComponentResistanceFromIso6946(iso6946Result with { StandardId = "OTHER" }, EpbHeatFlowDirection.Downward), "adapter rejects wrong standard owner");

var monthlyPerf = Iso13370Calculator.WithMonthlyPerformance(perf, periodic);
Require(monthlyPerf.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin?.Count == 12, "monthly performance attached to generic result");
Near(monthlyPerf.InternalPeriodicHeatTransferCoefficientWattsPerKelvin!.Value, periodic.InternalPeriodicCoefficientWattsPerKelvin, 0, "monthly performance Hpi attached");

// Reporting: final U shown to two significant figures; raw result stays unrounded.
Near(Iso13370Reporting.ThermalTransmittanceTwoSignificantFigures(.44340994),.44,1e-14,"reporting 2 sig figs");

Console.WriteLine($"ISO 13370 M2-5 TESTS PASS: {pass} checks");
