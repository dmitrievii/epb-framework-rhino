using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13789;

var pass=0;
void Require(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);pass++;}
void Near(double a,double e,double t,string name){if(!double.IsFinite(a)||Math.Abs(a-e)>t)throw new Exception($"FAIL: {name}: actual={a:R}, expected={e:R}, tol={t:R}");pass++;}
void Throws<T>(Action a,string name) where T:Exception{try{a();}catch(T){pass++;return;}throw new Exception("FAIL expected "+typeof(T).Name+": "+name);}

Require(Iso13789Standard.Descriptor.Id=="EN_ISO_13789","standard id");
Require(Iso13789Standard.Descriptor.Modules.Any(x=>x.Module==EpbModule.M2Building&&x.Submodule==5),"M2-5");
Require(Iso13789Standard.Descriptor.Modules.Any(x=>x.Module==EpbModule.M2Building&&x.Submodule==6),"M2-6");
Require(Iso13789NormativeCoverage.EquationSurfaceCount==15,"15 equation surfaces");
Require(Iso13789NormativeCoverage.TableSurfaceCount==26,"26 table surfaces");
Require(Iso13789NormativeCoverage.Items.All(x=>!string.IsNullOrWhiteSpace(x.Status)),"coverage classified");
Require(Iso13789Standard.SourceIssues.Count==3,"three explicit source/validation issues");

// Formulae 1-13 + C.1 + Annex B6.
Near(Iso13789Equations.Eq1TransmissionHeatTransferCoefficient(50.7,20,5.5,3),79.2,1e-12,"Eq1");
Near(Iso13789Equations.Eq2MeanThermalTransmittance(120,new[]{100d,140}),.5,1e-12,"Eq2");
Near(Iso13789Equations.Eq3DirectTransmissionHeatTransferCoefficient(new[]{(100d,.3),(20d,1.2)},new[]{(10d,.1)},new[]{.5}),55.5,1e-12,"Eq3");
Near(Iso13789Equations.Eq4MonthlyGroundAdjustmentFactor(80,100),.8,1e-12,"Eq4");
var eq5=Iso13789Equations.Eq5UnconditionedSpaceHeatTransferCoefficient(6,79.5);
Near(eq5.B,79.5/85.5,1e-14,"Eq5 b"); Near(eq5.Hu,6*79.5/85.5,1e-14,"Eq5 Hu");
var eq6=Iso13789Equations.Eq6SpaceCouplingCoefficients(6,0,30,49.5); Near(eq6.Hiu,6,0,"Eq6 Hiu");Near(eq6.Hue,79.5,0,"Eq6 Hue");
var eq7=Iso13789Equations.Eq7UnconditionedVentilationCoefficients(.33,0,150); Near(eq7.HveIu,0,0,"Eq7 iu"); Near(eq7.HveUe,49.5,1e-12,"Eq7 ue");
Near(Iso13789Equations.Eq8AdjacentBuildingHeatTransferCoefficient(.6,5),3,1e-12,"Eq8");
Near(Iso13789Equations.Eq9AdjacentBuildingAdjustmentFactor(20,11,5),.6,1e-12,"Eq9");
Near(Iso13789Equations.Eq10VentilationHeatTransferCoefficientFromCubicMetresPerHour(200),66,1e-12,"Eq10 m3h");
Near(Iso13789Equations.Eq10VentilationHeatTransferCoefficientFromCubicMetresPerSecond(.1),120,1e-12,"Eq10 m3s");
Near(Iso13789Equations.Eq11ConventionalConditionedToUnconditionedAirflow(),0,0,"Eq11");
Near(Iso13789Equations.Eq12UnconditionedToExteriorAirflow(300,.5),150,1e-12,"Eq12");
Near(Iso13789Equations.Eq13EstimatedAirChangeRateFromN50(20),1,1e-12,"Eq13 n50");
Near(Iso13789Equations.Eq13EstimatedAirChangeRateFromLeakageArea(500,100),.5,1e-12,"Eq13 leakage area");
Near(Iso13789Equations.C1UnconditionedSpaceTemperature(0,20,6,5,79.5),(20*6+5*79.5)/85.5,1e-12,"C1");
Near(Iso13789Equations.AnnexB6DefaultThermalBridgeAllowance(97),9.7,1e-12,"B6 allowance");
Throws<InvalidOperationException>(()=>Iso13789Equations.Eq5UnconditionedSpaceHeatTransferCoefficient(0,0),"Eq5 zero denominator");
Throws<InvalidOperationException>(()=>Iso13789Equations.Eq9AdjacentBuildingAdjustmentFactor(20,10,20),"Eq9 zero denominator");
Throws<InvalidOperationException>(()=>Iso13789Equations.C1UnconditionedSpaceTemperature(0,20,0,5,0),"C1 zero denominator");

// Tables, Annex-B choices and source issues.
Near(Iso13789Tables.AirDensityTable6KilogramsPerCubicMetre,1.205,0,"Table6 rho");
Near(Iso13789Tables.AirSpecificHeatTable6LiteralWattHoursPerKilogramKelvin,1.008,0,"Table6 cp literal");
Near(Iso13789Tables.Clause8VolumetricHeatCapacityWattHoursPerCubicMetreKelvin,.33,0,"Clause8 0.33");
Near(Iso13789Tables.Clause8VolumetricHeatCapacityJoulesPerCubicMetreKelvin,1200,0,"Clause8 1200");
Require(Math.Abs(Iso13789Tables.Table6LiteralVolumetricHeatCapacityWattHoursPerCubicMetreKelvin-.33)>.8,"SRC002 discriminator");
foreach(var (type,rate) in new[]{(1,.1),(2,.5),(3,1d),(4,3d),(5,10d)})Near(Iso13789Tables.ConventionalAirChangeRate(type),rate,0,"Table7 rate "+type);
Near(Iso13789Tables.ClosestConventionalAirChangeRate(.72),.5,0,"Table7 closest");
var up=Iso13789Tables.SurfaceCoefficients(EpbHeatFlowDirection.Upward); Near(up.InternalConvectiveWattsPerSquareMetreKelvin,5,0,"Table8 hci up");Near(up.InternalRadiativeWattsPerSquareMetreKelvin,5.13,0,"Table8 hri");Near(up.ExternalConvectiveWattsPerSquareMetreKelvin,20,0,"Table8 hce");Near(up.ExternalRadiativeWattsPerSquareMetreKelvin,4.14,0,"Table8 hre");
var hor=Iso13789Tables.SurfaceCoefficients(EpbHeatFlowDirection.Horizontal); Near(hor.InternalConvectiveWattsPerSquareMetreKelvin,2.5,0,"Table8 hci horizontal");
var down=Iso13789Tables.SurfaceCoefficients(EpbHeatFlowDirection.Downward); Near(down.InternalConvectiveWattsPerSquareMetreKelvin,.7,0,"Table8 hci down");
var choices=Iso13789ChoiceSet.InformativeAnnexB(EpbDimensionSystem.External);Require(!choices.Formula3RestrictionsApply,"B3");Require(!choices.IncludePartyWallHeatTransfer,"B4");Require(choices.MeasuredThermalTransmittanceAllowed,"B5");Near(choices.DefaultThermalBridgeAllowanceWattsPerSquareMetreKelvin,.1,0,"B6");Require(choices.AirflowDeterminationReference=="EN_16798_7","B8");Require(choices.GroundMonthlyFactorsUseFormula4,"B7");

// Airflow semantic guard + conventional unconditioned-space path.
var ext=Iso13789Calculator.CreateConventionalUnconditionedSpaceInput("u",6,30,300,2);
Near(ext.ConditionedToUnconditionedAirflow.FlowRateCubicMetresPerHour,0,0,"conventional qiu");Near(ext.UnconditionedToExteriorAirflow.FlowRateCubicMetresPerHour,150,0,"conventional que");
var ur=Iso13789Calculator.CalculateUnconditionedSpace(ext,20,5);
Near(ur.VentilationUnconditionedToExteriorWattsPerKelvin,49.5,1e-12,"production Clause8 Eq7");
Near(ur.DirectConditionedToUnconditionedWattsPerKelvin,6,1e-12,"unconditioned Hiu");Near(ur.UnconditionedToExteriorWattsPerKelvin,79.5,1e-12,"unconditioned Hue");Near(ur.AdjustmentFactor,79.5/85.5,1e-14,"unconditioned b");
Near(ur.SteadyStateTemperatureCelsius!.Value,(20*6+5*79.5)/85.5,1e-12,"unconditioned theta");
Require(ur.Diagnostics.Any(x=>x.Contains(Iso13789Standard.SourceIssueAirHeatCapacity)),"SRC002 diagnostic carried");
var bad=ext with{ConditionedToUnconditionedAirflow=ext.ConditionedToUnconditionedAirflow with{QuantityKind=EpbAirflowQuantityKind.DesignRequirement}};
Throws<InvalidOperationException>(()=>Iso13789Calculator.CalculateUnconditionedSpace(bad),"design requirement rejected for actual airflow");
Near(Iso13789Calculator.EstimateConventionalUnconditionedAirChangeFromN50(20),1,0,"n50 closest Table7");
Near(Iso13789Calculator.EstimateConventionalUnconditionedAirChangeFromLeakageArea(500,100),.5,0,"Al closest Table7");

// Adjacent building.
var adj=Iso13789Calculator.CalculateAdjacentBuilding(new("adj",5,20,11,5));Near(adj.AdjustmentFactor,.6,1e-12,"adj b");Near(adj.AdjustedHeatTransferCoefficientWattsPerKelvin,3,1e-12,"adj Ha");

// Synthetic typed upstream results for adapters.
var src=Iso13789Standard.Source("test",evidence:EpbSourceEvidenceStatus.ValidationFixture);
var dir=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,.13,.04,2.0,2.17,1/2.17,0,1/2.17);
var opaque=new EpbConstructionThermalPerformance("EN_ISO_6946",dir with{HeatFlowDirection=EpbHeatFlowDirection.Upward},dir,dir with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,src,Array.Empty<string>());
var wall=Iso13789Calculator.FromIso6946("wall",100,opaque,EpbHeatFlowDirection.Horizontal,EpbDimensionSystem.External);Near(wall.ThermalResistanceSquareMetreKelvinPerWatt!.Value,2,0,"ISO6946 Rc handoff");Near(wall.ThermalTransmittanceWattsPerSquareMetreKelvin,1/2.17,1e-14,"ISO6946 U handoff");
var fen=new EpbFenestrationThermalPerformance("EN_ISO_10077_1",EpbFenestrationProductKind.Window,1.1,.9,.1,1.0,1.3,.04,null,EpbThermalTransmittanceSourceKind.CalculatedByStandard,src,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
var win=Iso13789Calculator.FromIso10077("win",10,fen,EpbDimensionSystem.External);Near(win.ThermalTransmittanceWattsPerSquareMetreKelvin,1.1,0,"ISO10077 Uw handoff");var winS=Iso13789Calculator.FromIso10077("win",10,fen,EpbDimensionSystem.External,true);Near(winS.ThermalTransmittanceWattsPerSquareMetreKelvin,.9,0,"ISO10077 Uws handoff");

var ground=new EpbGroundThermalPerformance(EpbGroundContactType.SlabOnGround,50,30,3.333,.4,20,.2,2.3,new[]{18d,18,19,20,21,22,23,23,22,21,20,19},18,22,5,6,.5,new[]{10d,10,10,10,10,10,10,10,10,10,10,10},src,Array.Empty<string>());
Near(Iso13789Calculator.GroundCoefficientFromIso13370(ground),20,0,"ISO13370 Hg handoff");var bm=Iso13789Calculator.GroundMonthlyAdjustmentFactors(ground);Require(bm.Count==12,"12 ground bm");Near(bm[0],.9,1e-12,"ground bm Jan");

var bridge=new EpbLinearThermalBridgePerformance("b",EpbThermalBridgeTopology.ExternalCorner,"C1",10,.1,EpbDimensionSystem.External,EpbThermalBridgeMethodKind.AnnexCDefault,src,Array.Empty<string>());
var groundBridge=new EpbLinearThermalBridgePerformance("bg",EpbThermalBridgeTopology.GroundFloorExternalWall,"GF",30,.05,EpbDimensionSystem.External,EpbThermalBridgeMethodKind.AnnexCDefault,src,Array.Empty<string>());
var point=new EpbPointThermalBridgePerformance("p",.3,EpbPointThermalBridgePolicy.ExplicitValue,src);
var airflow=new EpbAirflowRate("actual",200,EpbAirflowQuantityKind.ActualAirflow,src);
var input=new Iso13789BuildingInput(new[]{wall,win},new[]{bridge,groundBridge},new[]{point},Iso13789ThermalBridgeAggregationMode.Detailed,160,160,ground,new[]{ur},new[]{adj},airflow,EpbDimensionSystem.External,choices);
var result=Iso13789Calculator.CalculateBuilding(input);
var expectedHtb=10*.1+.3; // ground junction excluded because ISO13370 Hg already includes Psi_wf
var expectedHd=100*(1/2.17)+10*1.1+expectedHtb;
Near(result.ThermalBridgeContributionWattsPerKelvin,expectedHtb,1e-12,"detailed Htb no double ground Psi");Near(result.DirectTransmissionWattsPerKelvin,expectedHd,1e-12,"Hd high level");Near(result.GroundTransmissionWattsPerKelvin,20,0,"Hg high level");Near(result.UnconditionedTransmissionWattsPerKelvin,ur.EffectiveTransmissionWattsPerKelvin,1e-12,"Hu high level");Near(result.AdjacentBuildingTransmissionWattsPerKelvin,3,0,"Ha high level");Near(result.TotalTransmissionWattsPerKelvin,expectedHd+20+ur.EffectiveTransmissionWattsPerKelvin+3,1e-12,"Htr high level");Near(result.VentilationWattsPerKelvin,66,1e-12,"Hve actual airflow");Near(result.MeanThermalTransmittanceWattsPerSquareMetreKelvin,(expectedHd+20+ur.EffectiveTransmissionWattsPerKelvin)/160,1e-12,"Umn excludes Ha");Require(result.Diagnostics.Any(x=>x.Contains("double counting")),"ground bridge double-count guard diagnostic");
var handoff=Iso13789Calculator.CreateM22Handoff(input,result,EpbHeatFlowDirection.Horizontal);Require(handoff.Ground is not null,"M2-2 ground handoff");Require(handoff.DirectExteriorElements.Any(x=>x.ThermalResistanceSquareMetreKelvinPerWatt.HasValue),"M2-2 Rc retained");Near(handoff.SurfaceCoefficients.InternalConvectiveWattsPerSquareMetreKelvin,2.5,0,"M2-2 Table8 handoff");

// Dimension consistency + thermal bridge fallback exclusivity.
var mismatch=input with{LinearThermalBridges=new[]{bridge with{DimensionSystem=EpbDimensionSystem.Internal}}};Throws<InvalidOperationException>(()=>Iso13789Calculator.CalculateBuilding(mismatch),"dimension mismatch bridge fail closed");
var reqFlow=input with{BuildingActualAirflow=airflow with{QuantityKind=EpbAirflowQuantityKind.DesignRequirement}};Throws<InvalidOperationException>(()=>Iso13789Calculator.CalculateBuilding(reqFlow),"building design airflow rejected");
var fallback=input with{LinearThermalBridges=Array.Empty<EpbLinearThermalBridgePerformance>(),PointThermalBridges=Array.Empty<EpbPointThermalBridgePerformance>(),ThermalBridgeMode=Iso13789ThermalBridgeAggregationMode.AnnexBDefaultAllowance};var fr=Iso13789Calculator.CalculateBuilding(fallback);Near(fr.ThermalBridgeContributionWattsPerKelvin,16,1e-12,"AnnexB Htb high level");
Throws<InvalidOperationException>(()=>Iso13789Calculator.CalculateBuilding(input with{ThermalBridgeMode=Iso13789ThermalBridgeAggregationMode.AnnexBDefaultAllowance}),"fallback+detailed bridges rejected");

// TR 52019-2 Annex M.3 discriminator: formula-consistent result retained; reported 59.4 is not force-fit.
Near(Iso13789Equations.Eq10VentilationHeatTransferCoefficientFromCubicMetresPerHour(150),49.5,1e-12,"TR M3 formula-consistent Hveue");Require(Math.Abs(Iso13789Equations.Eq10VentilationHeatTransferCoefficientFromCubicMetresPerHour(150)-59.4)>9,"TR M3 documented arithmetic difference");

// Reporting.
Near(Iso13789Reporting.ThreeSignificantFigures(79.278947),79.3,1e-12,"Clause10 3 sig figs");
var checklist=new Iso13789ReportChecklist(true,true,true,true,true,true,true,true,true,true,true);Require(checklist.IsComplete,"Clause10 checklist");Iso13789Reporting.RequireClause10Complete(checklist);pass++;
Throws<InvalidOperationException>(()=>Iso13789Reporting.RequireClause10Complete(checklist with{PlansAndConditionedBoundary=false}),"Clause10 incomplete rejected");

Console.WriteLine($"ISO 13789 M2-5/M2-6 TESTS PASS: {pass} checks");
