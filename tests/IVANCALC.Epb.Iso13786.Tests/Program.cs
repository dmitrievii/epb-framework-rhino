using System.Numerics;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13786;

int pass=0;
void Ok(bool x,string n){if(!x)throw new Exception("FAIL: "+n);pass++;}
void Near(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a:R} != {b:R} tol={t:R}");pass++;}
void CNear(Complex a,Complex b,double t,string n){Near(a.Real,b.Real,t,n+" real");Near(a.Imaginary,b.Imaginary,t,n+" imag");}
void Throws<T>(Action a,string n) where T:Exception {try{a();}catch(T){pass++;return;}throw new Exception("FAIL no throw: "+n);}
EpbSourceReference Src(string id="TEST")=>new(id,null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData);
EpbMaterialLayer Mat(string id,string name,double d,double lambda,double rho,double c)=>new(id,name,d,new EpbMaterialThermalProperty(lambda,null,Src(id)),Src(id)){DynamicProperty=new EpbMaterialDynamicProperty(rho,c,Src(id))};
EpbOpaqueConstruction Con(string id,params IEpbConstructionLayer[] layers)=>new(id,id,layers,Src(id));

Ok(Iso13786Standard.Descriptor.Modules.Any(x=>x.ToString()=="M2-9"),"M2-9 module");
Ok(Iso13786NormativeCoverage.Items.Count(x=>x.Id.StartsWith("EQ-"))==31,"31 equation surfaces");
Ok(Iso13786NormativeCoverage.Items.Count(x=>x.Id.StartsWith("TABLE-")||x.Id=="SYMBOLS")==12,"12 table/context surfaces");
Ok(Iso13786NormativeCoverage.Items.Single(x=>x.Id=="EQ-26").Status==Iso13786CoverageStatus.SourceAmbiguityPreserved,"Eq26 ambiguity preserved");
Ok(Iso13786Standard.Edition.Contains("corrected version 2018-03"),"corrected edition identity");

// Basic definitions/equations (1)-(13).
Near(Iso13786Equations.AngularFrequency(86400),2*Math.PI/86400,1e-15,"omega");
Near(Iso13786Equations.Eq1Temperature(20,2,0,0,0),22,1e-12,"Eq1");
Near(Iso13786Equations.Eq2HeatFlow(100,10,0,0,0),110,1e-12,"Eq2");
CNear(Iso13786Equations.Eq3ComplexAmplitude(2,Math.PI/2),new Complex(0,2),1e-12,"Eq3");
CNear(Iso13786Equations.Eq4PeriodicHeatFlow(new(2,0),new(1,0),new(3,0),new(4,0)),new(2,0),1e-12,"Eq4");
Near(Iso13786Equations.Eq5HeatCapacity(new(2,0),new(1,0),.5),2,1e-12,"Eq5");
CNear(Iso13786Equations.Eq6ThermalAdmittance(new(4,0),new(2,0)),new(2,0),1e-12,"Eq6");
CNear(Iso13786Equations.Eq7PeriodicThermalTransmittance(new(4,0),new(2,0)),new(-2,0),1e-12,"Eq7");
Near(Iso13786Equations.Eq8ArealHeatCapacity(new(2,0),new(1,0),.5),2,1e-12,"Eq8 admittance");
Near(Iso13786Equations.Eq8ArealHeatCapacity(200,4),50,1e-12,"Eq8 area");
Near(Iso13786Equations.Eq9HeatCapacity(4,50),200,1e-12,"Eq9");
Near(Iso13786Equations.Eq10DecrementFactor(new(.2,0),.5),.4,1e-12,"Eq10");
Near(Iso13786Equations.Eq11PeriodicPenetrationDepth(86400,1.8,2400,1000),0.14361922094451576,1e-14,"Eq11");
var applied=Iso13786Equations.Eq12ApplyMatrix(new(1,2,3,4),new(5,0),new(6,0)); CNear(applied.TemperatureSide2,new(17,0),1e-12,"Eq12 theta"); CNear(applied.HeatFluxSide2,new(39,0),1e-12,"Eq12 q");
Near(Iso13786Equations.Eq13ThicknessRatio(.2,.1),2,1e-12,"Eq13");

// Formula (14) exact Annex-I layer result.
var d=Iso13786Equations.Eq11PeriodicPenetrationDepth(86400,1.8,2400,1000);
var zL=Iso13786Equations.Eq14HomogeneousLayerMatrix(.2,1.8,d);
CNear(zL.Z11,new(.3788203559662164,1.85846340396224),1e-12,"Eq14 Z11");
CNear(zL.Z12,new(-.0972517862951999,-.07054045241440836),1e-12,"Eq14 Z12");
CNear(zL.Z21,new(22.160936708600566,-30.552549737348453),1e-11,"Eq14 Z21");
CNear(zL.Determinant,Complex.One,1e-11,"Eq14 determinant");
var za=Iso13786Equations.Eq15AirLayerMatrix(.18); CNear(za.Z12,new(-.18,0),1e-15,"Eq15");
var zr1=Iso13786Equations.Eq18SurfaceResistanceMatrix(.13); CNear(zr1.Z12,new(-.13,0),1e-15,"Eq18");
var seq=Iso13786Equations.Eq16ComponentMatrix(new[]{new EpbComplexMatrix2x2(1,-1,0,1),new EpbComplexMatrix2x2(1,-2,0,1)}); CNear(seq.Z12,new(-3,0),1e-12,"Eq16 ordered resistance");
var zee=Iso13786Equations.Eq17EnvironmentMatrix(new(1,-.1,0,1),.13,.04); CNear(zee.Z12,new(-.27,0),1e-12,"Eq17");

// TR 52019-2 Annex I Example 1, 200 mm concrete.
var ex1=Con("ANNEX-I-1",Mat("L1","concrete",.2,1.8,2400,1000));
var r1=Iso13786Calculator.CalculateDetailed(ex1,86400,1,EpbDynamicComponentUse.Envelope,EpbHeatFlowDirection.Horizontal,EpbDynamicApplicabilityState.PlaneOneDimensional);
CNear(r1.SurfaceToSurfaceMatrix.Z11,new(.3788203559662164,1.85846340396224),2e-12,"I1 surface Z11");
Near(Complex.Abs(r1.ThermalAdmittanceSide1WattsPerSquareMetreKelvin),5.70,.015,"I1 |Y11| printed");
Near(Complex.Abs(r1.ThermalAdmittanceSide2WattsPerSquareMetreKelvin),11.59,.015,"I1 |Y22| printed");
Near(Complex.Abs(r1.PeriodicThermalTransmittanceWattsPerSquareMetreKelvin),1.827071133165965,2e-12,"I1 |Y12| raw");
Near(r1.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin,86167.70938339985,2e-7,"I1 k1 raw");
Near(r1.ArealHeatCapacitySide2JoulesPerSquareMetreKelvin,170874.91385741817,2e-7,"I1 k2 raw");
Near(r1.PeriodicTransmittanceSemanticTimeShiftSeconds/3600,-5.675689315598,2e-9,"I1 semantic shift");
Near(r1.Formula26LiteralTimeShiftSeconds/3600,-6.324310684402,2e-9,"I1 literal shift discriminator");
Ok(r1.TimeShiftSourceIssueStatus==EpbDynamicSourceIssueStatus.SourceAmbiguity,"I1 SRC001 status");
Near(Iso13786Equations.Eq25DecrementFactor(r1.PeriodicThermalTransmittanceWattsPerSquareMetreKelvin,3.56),.513222228417406,2e-12,"I1 published-input f");
Near(r1.SteadyStateThermalTransmittanceU0WattsPerSquareMetreKelvin,1.0/(.13+.2/1.8+.04),2e-12,"I1 ISO6946 U0");

// TR 52019-2 Annex I Example 2 multilayer.
var ex2=Con("ANNEX-I-2",Mat("L1","concrete",.2,1.8,2400,1000),Mat("L2","insulation",.1,.04,30,1400),Mat("L3","coating",.005,1,1200,1500));
var r2=Iso13786Calculator.CalculateDetailed(ex2,86400,1,EpbDynamicComponentUse.Envelope,EpbHeatFlowDirection.Horizontal,EpbDynamicApplicabilityState.PlaneOneDimensional);
CNear(r2.SurfaceToSurfaceMatrix.Z12,new(-.4098144638590259,-4.860532659871785),2e-11,"I2 surface Z12");
CNear(r2.EnvironmentToEnvironmentMatrix.Z12,new(8.660544545369024,-14.059770097333807),2e-11,"I2 env Z12");
Near(Complex.Abs(r2.ThermalAdmittanceSide1WattsPerSquareMetreKelvin),5.9417598191687375,2e-11,"I2 Y11");
Near(Complex.Abs(r2.ThermalAdmittanceSide2WattsPerSquareMetreKelvin),.8470497907097968,2e-11,"I2 Y22");
Near(Complex.Abs(r2.PeriodicThermalTransmittanceWattsPerSquareMetreKelvin),.06055801506207259,2e-12,"I2 Y12");
Near(r2.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin,82290.12815275595,2e-7,"I2 k1");
Near(r2.ArealHeatCapacitySide2JoulesPerSquareMetreKelvin,12479.971826698105,2e-7,"I2 k2");
Near(r2.PeriodicTransmittanceSemanticTimeShiftSeconds,-29191.742481771464,2e-7,"I2 semantic shift");
Near(r2.Formula26LiteralTimeShiftSeconds,-14008.25751822854,2e-7,"I2 literal shift");
Near(Iso13786Equations.Eq25DecrementFactor(r2.PeriodicThermalTransmittanceWattsPerSquareMetreKelvin,.359),.1686852787244362,2e-12,"I2 published-input f");
Ok(Complex.Abs(r2.ReversedEnvironmentToEnvironmentMatrix.Z12-r2.EnvironmentToEnvironmentMatrix.Z12)>1e-6,"I2 reversed matrix differs");

// Clause 8 direct formula checks.
var (yy1,yy2)=Iso13786Equations.Eq19ThermalAdmittances(r2.EnvironmentToEnvironmentMatrix); CNear(yy1,r2.ThermalAdmittanceSide1WattsPerSquareMetreKelvin,1e-13,"Eq19 y1"); CNear(yy2,r2.ThermalAdmittanceSide2WattsPerSquareMetreKelvin,1e-13,"Eq19 y2");
Near(Iso13786Equations.Eq20AdmittanceTimeShift(yy1,86400),r2.AdmittanceTimeShiftSide1Seconds,1e-9,"Eq20");
CNear(Iso13786Equations.Eq21ModifiedInternalPartitionAdmittance(new(2,1),new(.5,.2)),new(1.5,.8),1e-12,"Eq21");
Near(Iso13786Equations.Eq22ArealHeatCapacitySide1(r2.EnvironmentToEnvironmentMatrix,86400),r2.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin,1e-9,"Eq22");
Near(Iso13786Equations.Eq23ArealHeatCapacitySide2(r2.EnvironmentToEnvironmentMatrix,86400),r2.ArealHeatCapacitySide2JoulesPerSquareMetreKelvin,1e-9,"Eq23");
CNear(Iso13786Equations.Eq24PeriodicThermalTransmittance(r2.EnvironmentToEnvironmentMatrix),r2.PeriodicThermalTransmittanceWattsPerSquareMetreKelvin,1e-13,"Eq24");
Near(Iso13786Equations.Eq26LiteralTimeShiftFromZ12(r2.EnvironmentToEnvironmentMatrix,86400),r2.Formula26LiteralTimeShiftSeconds,1e-9,"Eq26 literal");

// Internal partition route: both surfaces internal and modified admittance is populated.
var pi=Iso13786Calculator.CalculateDetailed(ex1,86400,10,EpbDynamicComponentUse.InternalPartition,EpbHeatFlowDirection.Horizontal,EpbDynamicApplicabilityState.PlaneOneDimensional);
Ok(pi.ModifiedInternalPartitionAdmittanceWattsPerSquareMetreKelvin.HasValue,"partition modified admittance");
Near(pi.SteadyStateThermalTransmittanceU0WattsPerSquareMetreKelvin,1/(.13+.2/1.8+.13),1e-12,"partition U0 uses two internal surface resistances");
Near(pi.HeatCapacitySide1JoulesPerKelvin,10*pi.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin,1e-8,"Eq9 area scaling integrated");

// Annex C + corrected C.5 omega^2.
Near(Iso13786Tables.TableC1MaximumEffectiveThicknessMetres(3600),.02,0,"Table C1 hour");
Near(Iso13786Tables.TableC1MaximumEffectiveThicknessMetres(86400),.1,0,"Table C1 day");
Near(Iso13786Tables.TableC1MaximumEffectiveThicknessMetres(604800),.25,0,"Table C1 week");
Throws<KeyNotFoundException>(()=>Iso13786Tables.TableC1MaximumEffectiveThicknessMetres(31536000),"Table C1 no year interpolation");
Near(Iso13786Equations.C1ThinLayerHeatCapacity(.01,1000,1000,.03,true),10000,1e-9,"C1");
Throws<InvalidOperationException>(()=>Iso13786Equations.C1ThinLayerHeatCapacity(.02,1000,1000,.03,true),"C1 applicability");
Near(Iso13786Equations.C2SemiInfiniteHeatCapacity(.1,1800,840,.25),.1*1800*840/Math.Sqrt(2),1e-8,"C2");
Near(Iso13786Equations.C3MaximumEffectiveThickness(86400,1.4,2000,1000),Math.Sqrt(1.4*86400/(2*Math.PI*2000*1000)),1e-13,"C3");
Near(Iso13786Equations.C4EffectiveThicknessHeatCapacity(new[]{(.05,2000d,1000d),(.02,1000d,800d)}),116000,1e-9,"C4");
var c5=Iso13786Equations.C5EquivalentArealHeatCapacity(240000,86400,.13); Near(c5,96792.80986887576,1e-7,"C5 corrected omega squared");
var ann=Iso13786Calculator.CalculateAnnexCEffectiveThickness(ex2,86400,1,.2,.005,EpbHeatFlowDirection.Horizontal,EpbDynamicComponentUse.Envelope,Iso13786ChoiceSet.InformativeAnnexB);
Near(ann.EffectiveThicknessSide1Metres,.1,1e-12,"AnnexC d1"); Near(ann.EffectiveThicknessSide2Metres,.005,1e-12,"AnnexC d2");
Near(ann.ArealHeatCapacitySide1BeforeResistanceJoulesPerSquareMetreKelvin,240000,1e-8,"AnnexC k before1"); Near(ann.ArealHeatCapacitySide2BeforeResistanceJoulesPerSquareMetreKelvin,9000,1e-8,"AnnexC k before2");
Near(ann.EquivalentArealHeatCapacitySide1JoulesPerSquareMetreKelvin,96792.80986887576,1e-7,"AnnexC eq1"); Near(ann.EquivalentArealHeatCapacitySide2JoulesPerSquareMetreKelvin,8996.917333154093,1e-7,"AnnexC eq2");
Ok(ann.Diagnostics.Any(x=>x.Contains("not appropriate for product characterization")),"Annex C limitation provenance");

// Air layer uses ISO 6946 Ra and carries zero heat capacity in Formula (15).
var air=new EpbAirLayer("A1","air",.02,EpbAirLayerVentilationKind.Unventilated,null,0.9,0.9,.5,Src("AIR")){SimplifiedTableApplicabilityConfirmed=true};
var airCon=Con("AIR-CON",Mat("M1","plaster",.015,.7,1200,1000),air,Mat("M2","brick",.2,.7,1800,840));
var airDyn=Iso13786Calculator.CalculateDetailed(airCon,86400,1);
Ok(airDyn.Layers.Single(x=>x.LayerKind==EpbConstructionLayerKind.AirLayer).PeriodicPenetrationDepthMetres is null,"air no heat capacity/delta");
Ok(airDyn.Layers.Single(x=>x.LayerKind==EpbConstructionLayerKind.AirLayer).ThermalResistanceSquareMetreKelvinPerWatt>0,"air Ra from ISO6946");

// Fail-closed source/applicability boundaries.
var missingDyn=Con("missing",new EpbMaterialLayer("x","x",.1,new EpbMaterialThermalProperty(.1,null,Src()),Src()));
Throws<InvalidOperationException>(()=>Iso13786Calculator.CalculateDetailed(missingDyn,86400),"rho/c required");
var rOnly=new EpbMaterialLayer("r","r",.1,new EpbMaterialThermalProperty(null,1.0,Src()),Src()){DynamicProperty=new EpbMaterialDynamicProperty(1000,1000,Src())};
Throws<InvalidOperationException>(()=>Iso13786Calculator.CalculateDetailed(Con("ronly",rOnly),86400),"lambda required, not inferred from R");
Throws<InvalidOperationException>(()=>Iso13786Calculator.CalculateDetailed(ex1,86400,1,EpbDynamicComponentUse.Envelope,EpbHeatFlowDirection.Horizontal,EpbDynamicApplicabilityState.Unknown),"unknown applicability fail closed");
Throws<Iso13786DependencyRequiredException>(()=>Iso13786Calculator.CalculateDetailed(ex1,86400,1,EpbDynamicComponentUse.Envelope,EpbHeatFlowDirection.Horizontal,EpbDynamicApplicabilityState.NonPlaneOrImportantThermalBridge),"ISO10211 detailed boundary");
Ok(Iso13786ChoiceSet.InformativeAnnexB.AllowEffectiveThicknessMethod && !Iso13786ChoiceSet.InformativeAnnexB.AllowThinLayerApproximation && !Iso13786ChoiceSet.InformativeAnnexB.AllowSemiInfiniteApproximation,"Annex B effective thickness only");

// T is property period, arbitrary positive periods are supported by full matrix.
var oneHour=Iso13786Calculator.CalculateDetailed(ex1,3600); var oneYear=Iso13786Calculator.CalculateDetailed(ex1,31536000); Ok(Math.Abs(oneHour.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin-oneYear.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin)>1,"period-dependent property");

Console.WriteLine($"ISO 13786 M2-9 TESTS PASS: {pass} checks");
