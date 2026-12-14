using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

var p=0;
void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}
void N(double a,double b,double t,string n){if(double.IsNaN(a)||Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a} {b}");p++;}
void Na(double a,string n){if(!double.IsNaN(a))throw new Exception($"FAIL {n}: expected NaN, got {a}");p++;}
void T<T>(Action a,string n) where T:Exception{try{a();}catch(T){p++;return;}throw new Exception("FAIL expected "+typeof(T).Name+" "+n);}

// Standard/A1 coverage.
R(Iso52016Part3Standard.Descriptor.Id=="EN_ISO_52016_3","id");
R(Iso52016Part3Standard.Edition.Contains("A1:2026-02-15",StringComparison.Ordinal),"A1 edition");
R(Iso52016Part3Standard.Amendment1SourceSha256=="06c6b064985eef0a10eea76ed74baef967ebdf08b45fac7d1f078fbffa232d28","A1 source hash");
R(Iso52016Part3NormativeCoverage.EquationOrProcedureRows==32,"32 surfaces");
R(Iso52016Part3NormativeCoverage.UnresolvedRows==0,"zero unresolved");
R(Iso52016Part3NormativeCoverage.Amendment1Applied,"A1 applied");
R(Iso52016Part3NormativeCoverage.Tables7To18TypedMaterializersComplete,"typed materializers flag");
R(Iso52016Part3NormativeCoverage.AutomaticControlSignalsComplete,"automatic signals flag");
R(Iso52016Part3NormativeCoverage.NativePerformanceKpisComplete,"KPI flag");
R(Iso52016Part3NormativeCoverage.NativeClause7QualityControlSupportComplete,"QC flag");
R(Iso52016Part3NormativeCoverage.DetailedMultiNodeZoneCouplingComplete,"detailed multi-node coupling complete");
R(!Iso52016Part3NormativeCoverage.AvfAirflowPressureBuoyancyCavitySolverComplete,"AVF physics still open");

// Amendment 1 Annex C replacement.
R(Iso52016Part3AdaptiveReferenceData.AnnexC1Scenarios.Count==8,"A1 C1 8 patterns");
R(Iso52016Part3AdaptiveReferenceData.AnnexC2ToC8StatePositions.Count==322,"A1 C2-C8 322 rows");
foreach(var t in Enumerable.Range(2,7))R(Iso52016Part3AdaptiveReferenceData.AnnexC2ToC8StatePositions.Count(x=>x.TableNumber==$"Table C.{t}")==46,$"C{t} 46 rows");
R(Iso52016Part3AdaptiveReferenceData.StateExtensions.Count==8,"A1 extension definitions");
R(Iso52016Part3AdaptiveReferenceData.AvfRules.Count==8,"Table34 rules");
var offco=Iso52016Part3AdaptiveReferenceData.MaterializeRadiationScenario("InVen-AUT-OFFHECO");
R(offco.ElementFamily=="internal_venetian"&&offco.SpaceCategory=="office_heating_cooling","A1 scenario materialization");
N(offco.NeThRlKlux,10,1e-12,"OFFHECO threshold low");N(offco.CoTvRhKlux,15,1e-12,"OFFHECO threshold high");
R(Iso52016Part3AdaptiveReferenceData.MaterializeRadiationScenario("ExShu-MAN-RES").ElementFamily=="external_shutter","shutter scenario materialization");
T<KeyNotFoundException>(()=>Iso52016Part3AdaptiveReferenceData.MaterializeRadiationScenario("InShu-AUT-RES"),"unsupported internal shutter");
var c2m=Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.2","manual",6);N(c2m.FractionExtendedByRule,1,1e-12,"C2 state6 fraction");N(c2m.OccupantCorrectionFraction,-.4,1e-12,"C2 state6 correction");
N(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.3","automated",21).FractionExtendedByRule,.5,1e-12,"C3 state21 auto fraction");
R(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.4","automated",9).StateExtensionNumber==3,"C4 state9 extension");
N(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.5","manual",19).OccupantCorrectionFraction,-.2,1e-12,"C5 state19 correction");
N(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.6","automated",1).FractionExtendedByRule,0,1e-12,"C6 state1 auto");
N(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.7","automated",2).OccupantCorrectionFraction,-.4,1e-12,"C7 state2 auto correction");
R(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.8","manual",1).StateExtensionNumber==3,"C8 state1 manual extension");
R(Iso52016Part3AdaptiveReferenceData.GetStatePosition("Table C.8","automated",1).StateExtensionNumber==1,"C8 state1 auto extension");
R(Iso52016Part3AdaptiveReferenceData.StateExtensions.Any(x=>x.ElementFamily=="internal_venetian_manual"&&x.StateExtensionNumber==1&&x.SlatAngleDegrees==10),"internal manual 10deg");
R(Iso52016Part3AdaptiveReferenceData.StateExtensions.Any(x=>x.ElementFamily=="external_or_integrated_venetian"&&x.StateExtensionNumber==2&&x.SlatAngleDegrees==45),"external half-open 45deg");

// Equations/control primitives incl. A1 identifiers.
N(Iso52016Part3Equations.Formula2ExternalIlluminance(100),11500,1e-12,"formula2");
N(Iso52016Part3Equations.Formula3DaylightGlareProbability(1000),.19955,1e-12,"formula3");
N(Iso52016Part3Equations.Formula4InternalDeskIlluminance(1000,.5,1,.5,0),250,1e-12,"formula4");
R(Iso52016Part3ModeDerivation.Tint(21.999)=="TN","TINT below 22");R(Iso52016Part3ModeDerivation.Tint(22)=="TH","TINT at22");R(Iso52016Part3ModeDerivation.Tint(24)=="TV","TINT at24");
R(Iso52016Part3ModeDerivation.DaylightFromInternalDeskIlluminance(299)=="LL","A1 LL");R(Iso52016Part3ModeDerivation.DaylightFromInternalDeskIlluminance(300)=="LN","A1 LN");
T<ArgumentOutOfRangeException>(()=>new Iso52016Part3ControlModes("DA","NE","TN","RL","OCC-AW","GN","DN","HFLIN").Validate(),"legacy DN rejected after A1");
R(Iso52016Part3ModeDerivation.Radiation(1000,2000,4000)=="RL","RAD low");R(Iso52016Part3ModeDerivation.Radiation(5000,2000,4000)=="RH","RAD high");R(Iso52016Part3ModeDerivation.Radiation(3000,2000,4000,"RH")=="RH","RAD persistence");
R(Iso52016Part3ModeDerivation.HeatFlow(22,10)=="HFLOUT","HFLOW out");R(Iso52016Part3ModeDerivation.Occupancy(false,true)=="OCC-SLP","sleeping");R(Iso52016Part3ModeDerivation.HcFromPreviousDayNeeds(0,0,21.5)=="NE","HC neutral");
R(Iso52016Part3AdaptiveReferenceData.LookupAvfRule("DA","CO","RL","HFLOUT").RuleId=="T34-DA-CO-RL-HFLOUT","Table34 lookup");

// Typed Tables 7-18 materialization.
R(Iso52016Part3Tables7To18.VentilationModes.Count==5,"Table10 modes");R(Iso52016Part3Tables7To18.VentilationTypes.Count==3,"Table11 types");R(Iso52016Part3Tables7To18.ControlTypes.Count==5,"Table12 controls");R(Iso52016Part3Tables7To18.Sensors.Count==17,"Table14 sensors");R(Iso52016Part3Tables7To18.StateDimensions.Count==4,"Table18 dimensions");
R(Iso52016Part3Tables7To18.Sensors.Single(x=>x.Symbol=="Isol;w").Comment.Contains("incident",StringComparison.Ordinal),"A1 Table23 incident wording");
R(Iso52016Part3Tables7To18.StateDimensions.Single(x=>x.DimensionId=="secondary_option_1").Description.Contains("slat position",StringComparison.Ordinal),"A1 Table18 slat position");
var mat=Iso52016Part3Tables7To18.Materialize(
    new[]{new Iso52016Part3Table7SimplifiedStateInput("s1",1.1,.35,.55,"Table7 test")},null,null,null,"CNTRL_AUTO",
    new[]{new Iso52016Part3Table13StateDefinition(1,"base")},new[]{"Isol;w","θint;op","Oc"},new[]{new Iso52016Part3Table15MethodSelection("TINT-MODE","AC1","AM1")},new Iso52016Part3Table16ControlInput(22),new[]{new Iso52016Part3Table17ClimateInput(5,180,.5)},new[]{"primary","secondary_option_1"});
R(mat.SimplifiedStates.Count==1&&mat.SimplifiedStates[0].StateId=="s1","Table7 materialized");R(mat.ControlType.ControlType==Iso52016Part3ControlType.Automatic,"Table12 materialized");R(mat.Sensors.Count==3,"Table14 selected");R(mat.StateDimensions.Count==2,"Table18 selected");
var detailed=new Iso52016Part3Table8DetailedStateInput("d1",2,2.5,5,new[]{new Iso52016Part3DetailedNodeConductance(1,2,10)},20,4,new[]{.3,.4},.2,.5);detailed.Validate();R(true,"Table8 typed validation");
var vent=new Iso52016Part3Table9VentilationStateInput("v1",new[]{new Iso52016Part3NaturalVentOpening("outer","lower",.02)},null);vent.Validate();R(true,"Table9 natural opening typed");
var avfmat=Iso52016Part3Tables7To18.Materialize(null,null,new[]{vent},"AVF_NAT","CNTRL_AUTO",new[]{new Iso52016Part3Table13StateDefinition(1,"vent state")},new[]{"uwind"},new[]{new Iso52016Part3Table15MethodSelection("DAY-MODE","AC1","AM1")},null,new[]{new Iso52016Part3Table17ClimateInput(3,90,.25)});
R(avfmat.VentilationType!.RequiresExternalDetailedAirflowPropertyOwner,"Table11 external owner preserved");
T<InvalidOperationException>(()=>Iso52016Part3Tables7To18.Materialize(new[]{new Iso52016Part3Table7SimplifiedStateInput("s",1,.2,.3,"x")},new[]{detailed},null,null,"CNTRL_AUTO",new[]{new Iso52016Part3Table13StateDefinition(1,"x")},Array.Empty<string>(),Array.Empty<Iso52016Part3Table15MethodSelection>(),null,null),"Table7/Table8 alternatives");
T<ArgumentOutOfRangeException>(()=>new Iso52016Part3Table17ClimateInput(1,0,2).Validate(),"Table17 cloudiness printed 0..1");

// State selector / A1 table routing.
var wildcardModes=new Iso52016Part3ControlModes("DA","HE","TV","RL","OCC-AW","GN","LL","HFLIN");R(Iso52016Part3ReferenceStateSelector.StateIdentifierMatches("DA-HE-TX-RX-GN-LX",wildcardModes),"TX wildcard");
var mixedTxModes=new Iso52016Part3ControlModes("NI","NE","TV","RL","OCC-AW","GN","LN","HFLIN");R(!Iso52016Part3ReferenceStateSelector.StateIdentifierMatches("NI-NE-Tx-RX-GX-LX",mixedTxModes),"Tx restricted wildcard");
var occupiedAuto=new Iso52016Part3ControlModes("DA","CO","TV","RH","OCC-AW","GY","LL","HFLIN");var autoOcc=Iso52016Part3ReferenceStateSelector.Select("external_or_integrated_roller_or_chromogenic","residential",Iso52016Part3ControlType.Automatic,occupiedAuto);R(autoOcc.StateNumber==18&&Math.Abs(autoOcc.CorrectedExtendedFraction-.8)<1e-12,"A1 C2 auto occupied");
var autoUnocc=Iso52016Part3ReferenceStateSelector.Select("external_or_integrated_roller_or_chromogenic","residential",Iso52016Part3ControlType.Automatic,occupiedAuto with{OccupancyMode="UNOCC"});R(autoUnocc.StateNumber==18&&!autoUnocc.OccupantCorrectionApplied&&Math.Abs(autoUnocc.CorrectedExtendedFraction-1)<1e-12,"A1 residential unoccupied");
var officeUnocc=Iso52016Part3ReferenceStateSelector.Select("external_or_integrated_venetian","office",Iso52016Part3ControlType.Automatic,occupiedAuto with{OccupancyMode="UNOCC"});R(officeUnocc.TableNumber=="Table C.8"&&officeUnocc.StateNumber==17&&officeUnocc.Modes.GlareMode=="GN"&&officeUnocc.Modes.DaylightMode=="LN","A1 office C8 unoccupied");
T<NotSupportedException>(()=>new Iso52016Part3AdaptiveControlSettings(Iso52016Part3ControlType.Integrated,"external_or_integrated_roller_or_chromogenic","residential",null).Validate(),"CNTRL_INTEGR fail closed");
new Iso52016Part3AdaptiveControlSettings(Iso52016Part3ControlType.Automatic,"external_or_integrated_venetian","office","ExVen-AUT-OFFHECO").Validate();R(true,"A1 OFFHECO settings valid");

// Automatic signal materializer.
var autoSignal=Iso52016Part3AutomaticControlSignalMaterializer.Materialize(new Iso52016Part3AutomaticControlSignalInput(15,200,true,false,false,PreviousCompleted24hHeatingNeedKilowattHours:0,PreviousCompleted24hCoolingNeedKilowattHours:0,PreviousCompleted24hMeanOperativeTemperatureCelsius:21.5,InternalDeskIlluminanceLux:250));
R(autoSignal.DayMode=="DA"&&autoSignal.HcMode=="NE"&&autoSignal.RadMode=="AUTO"&&autoSignal.GlareMode=="AUTO"&&autoSignal.DaylightMode=="AUTO","automatic signal modes");N(autoSignal.ExternalIlluminanceLux!.Value,23000,1e-9,"automatic external illuminance");
T<InvalidOperationException>(()=>Iso52016Part3AutomaticControlSignalMaterializer.Materialize(new Iso52016Part3AutomaticControlSignalInput(null,100,true,false,false)),"HC history required");

// Part1 bridge and detailed fail-closed.
var bridgeStates=new Dictionary<string,IReadOnlyList<Iso52016Part3State>>{{"W1",new[]{new Iso52016Part3State("open",1.2,.5,.7,"test"),new("closed",1.0,.1,.2,"test")}}};var bridge=Iso52016Part3HourlyBridge.BuildTransparentStateSeries(bridgeStates);R(bridge["W1"].Count==2,"bridge count");N(bridge["W1"][1].TotalSolarEnergyTransmittance,.1,1e-12,"bridge g");Iso52016Part3HourlyBridge.RequireDetailedModelCouplingAvailable(Iso52016Part3AdaptiveElementModel.Detailed);R(true,"detailed bridge available");

// A1 previous-time-interval TINT discriminating controller test.
const int hours=2;
var boundary=new Iso52016HourlyBoundaryInput(new[]{3600d,3600d},new[]{10d,10d},new[]{10d,10d},new[]{0d,0d},new[]{0d,0d},new[]{20d,20d},new[]{26d,26d},new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{200d,200d}}},new[]{1,1});
var zone=new Iso52016ZoneInput("ZT1",50,500000,5,.4,.1,1,1,10000,10000);var element=new Iso52016ElementInput("W1",Iso52016ElementKind.TransparentExterior,10,null,1.2,0,Iso52016MassDistributionClass.D,0,.5,2.5,5.13,20,4.14,.5,"S");
var input=new Iso52016HourlySolverInput(zone,new[]{element},boundary,0,hours,21,Iso52016Standard.Source("6.5"));
var allStates=Enumerable.Range(1,23).SelectMany(i=>Enumerable.Range(1,3).Select(ext=>new Iso52016Part3AdaptiveStateBinding("W1",i,ext,new Iso52016Part3State($"s{i}e{ext}",1.2,.2,.3,"test physical state")))).ToArray();var catalog=new Iso52016Part3AdaptiveStateCatalog(allStates);
var manualSettings=new Iso52016Part3AdaptiveControlSettings(Iso52016Part3ControlType.Manual,"external_or_integrated_roller_or_chromogenic","residential","ExRoChr-MAN-RES");
var directSignals=new[]{new Iso52016Part3HourlyControlSignal("DA","NE","RL","OCC-AW","GN","LN"),new Iso52016Part3HourlyControlSignal("DA","CO","RH","OCC-AW","GN","LN")};
var ctrl=new Iso52016Part3InteractiveController(new(manualSettings,catalog,directSignals));ctrl.BeginSimulation(input);
ctrl.ResolveStates(new Iso52016HourlyControlObservation(0,10,30,30,30,0));R(ctrl.Trace[0].Modes.TintMode=="TN","A1 MM1 step0 TINT from initial previous interval");N(ctrl.Trace[0].TintInputOperativeTemperatureCelsius!.Value,21,1e-12,"A1 MM1 step0 TINT input");R(ctrl.Trace[0].TintInputSemantics=="A1_Table26_MM1_previous_time_interval","A1 MM1 temporal label");
ctrl.CommitStep(new Iso52016HourlyControlObservation(0,10,25,25,25,0),0);ctrl.ResolveStates(new Iso52016HourlyControlObservation(1,10,18,18,18,0));R(ctrl.Trace[1].Modes.TintMode=="TV","A1 MM1 step1 TINT from previous committed interval");N(ctrl.Trace[1].TintInputOperativeTemperatureCelsius!.Value,25,1e-12,"A1 MM1 step1 previous interval evidence");
// Automated AM1 was not changed by A1 and remains current calculated observation.
var autoSettings=new Iso52016Part3AdaptiveControlSettings(Iso52016Part3ControlType.Automatic,"external_or_integrated_roller_or_chromogenic","residential","ExRoChr-AUT-RES");
var autoCtrl=new Iso52016Part3InteractiveController(new(autoSettings,catalog,new[]{directSignals[0],directSignals[1]}));autoCtrl.BeginSimulation(input);autoCtrl.ResolveStates(new Iso52016HourlyControlObservation(0,10,30,30,30,0));R(autoCtrl.Trace[0].Modes.TintMode=="TV"&&autoCtrl.Trace[0].TintInputSemantics=="Table26_AM1_current_calculated_observation","Table26 AM1 current observation preserved");

// AUTO RAD/GLARE/DAYL in actual controller.
var oneBoundary=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{10d},new[]{10d},new[]{0d},new[]{0d},new[]{20d},new[]{26d},new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{200d}}},new[]{1});var oneInput=input with{Boundary=oneBoundary,AnnualHours=1,InitialStateTemperatureCelsius=23};
var autoPlan=new Iso52016Part3AdaptiveControlPlan(autoSettings,catalog,new[]{autoSignal},InitialPreviousRadiationMode:"RL");var integrated=Iso52016Part3InteractiveIntegration.Calculate(oneInput,autoPlan);R(integrated.ControlTrace.Count==1,"auto integrated trace");R(integrated.ControlTrace[0].Modes.RadMode=="RL","auto RAD from A1 C1");R(integrated.ControlTrace[0].Modes.GlareMode=="GY","auto GLARE");R(integrated.ControlTrace[0].Modes.DaylightMode=="LL","auto DAYL");R(integrated.HourlySolverResult.Diagnostics.Any(x=>x.Contains("one ISO 52016-1 hourly solver invocation",StringComparison.Ordinal)),"single solver ownership");

// Clause 6.10 KPI.
var perf=Iso52016Part3Performance.Calculate(100,900,300,1000,200,new[]{19d,26d},new[]{18d,24d},new[]{true,true},new[]{1d,1d},new[]{1d,2d},new[]{10d,-20d},new[]{.2,.4},new[]{100d,300d},new[]{.6,.2},new[]{1000d,3000d});
N(perf.Energy.HeatingAbsoluteKilowattHoursPerSquareMetreYear,-1,1e-12,"KPI dH abs");N(perf.Energy.HeatingRelativePercent,-10,1e-12,"KPI dH rel");N(perf.Energy.CoolingAbsoluteKilowattHoursPerSquareMetreYear,1,1e-12,"KPI dC abs");N(perf.Energy.CoolingRelativePercent,50,1e-12,"KPI dC rel");N(perf.Energy.HeatingCoolingAbsoluteKilowattHoursPerSquareMetreYear,0,1e-12,"KPI dHC abs");N(perf.Energy.HeatingCoolingRelativePercent,0,1e-12,"KPI dHC rel");
// adaptive low KH=1, reference low KH=2 => -1; adaptive high KH=1, ref=0 => +1 with relative undefined
N(perf.Comfort.LowTemperatureAbsoluteKelvinHours,-1,1e-12,"KPI low comfort abs");N(perf.Comfort.LowTemperatureRelativePercent,-50,1e-12,"KPI low comfort rel");N(perf.Comfort.HighTemperatureAbsoluteKelvinHours,1,1e-12,"KPI high comfort abs");Na(perf.Comfort.HighTemperatureRelativePercent,"KPI high comfort relative undefined reference zero");
N(perf.WeightedProperties.MeanThermalTransmittanceWattsPerSquareMetreKelvin,5d/3d,1e-12,"KPI weighted U abs dT");N(perf.WeightedProperties.MeanSolarTransmittance,.35,1e-12,"KPI weighted g");N(perf.WeightedProperties.MeanDaylightTransmittance,.3,1e-12,"KPI weighted tauV");R(perf.ApplicabilityNote.Contains("not product information",StringComparison.Ordinal),"KPI non-product semantics");

// Clause 7 QC support without invented universal acceptance bounds.
var qc1=Iso52016Part3QualityControl.EvaluateFixedExtremeStates(new Dictionary<string,double>{{"open",10},{"closed",8}},(_,v)=>v>=0);R(qc1.Count==2&&qc1.All(x=>x.CheckClass==Iso52016Part3QualityCheckClass.NormativeRecommendation&&x.Plausible),"QC extreme recommendation");
var qcTrace=integrated.ControlTrace.Concat(integrated.ControlTrace.Select(x=>x with{StepIndex=x.StepIndex+1})).ToArray();var qc2=Iso52016Part3QualityControl.AnalyzeRepresentativeShortSeries(qcTrace,(_,_)=>true);R(qc2.Count==1&&qc2[0].Plausible,"QC short-series recommendation");R(Iso52016Part3QualityControl.EngineeringTraceIntegrity(integrated.ControlTrace,1).Plausible,"engineering trace diagnostic");R(Iso52016Part3QualityControl.EngineeringTraceIntegrity(integrated.ControlTrace,2).CheckClass==Iso52016Part3QualityCheckClass.EngineeringDiagnostic,"engineering QC separated");

if(p<90)throw new Exception($"FAIL expected comprehensive Phase 7.17 test surface >=90 checks, got {p}");
Console.WriteLine($"ISO 52016-3 PHASE 7.17 A1 PRODUCTION COMPLETENESS TESTS PASS: {p} checks");
