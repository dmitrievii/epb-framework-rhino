using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using Oib = IVANCALC.Eaw.Grasshopper.Runtime.OibReferenceEquipmentCatalog;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

if(args.Contains("--hf71d-equations",StringComparer.Ordinal)) { Hf71dEquationProbe.Run(); return 0; }

if(args.Contains("--ref8f2-boundary-tests",StringComparer.Ordinal)) { Ref8f2BoundaryProbe.Run(); return 0; }

var failures = new List<string>();
void Check(bool condition, string name, string? detail = null)
{
    if (!condition) failures.Add(detail is null ? name : $"{name}: {detail}");
}
void Nearly(double actual, double expected, double tol, string name)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tol)
        failures.Add($"{name}: actual={actual:R}, expected={expected:R}, tol={tol:R}");
}
void ThrowsCode(Action action, string code, string name)
{
    try { action(); failures.Add($"{name}: expected {code}, no exception thrown"); }
    catch (InvalidOperationException ex)
    {
        if (!ex.Message.Contains(code, StringComparison.Ordinal))
            failures.Add($"{name}: expected code {code}, actual '{ex.Message}'");
    }
}

// AUD-H5056-015 — overload is fail-visible, never FC-clipped.
var below = H5056HeatPumpRuntimeCalculator.Resolve(79.0, 8.0, 10.0, H5056HeatPumpRuntimePolicy.SourceExactNonModulating);
Nearly(below.RuntimeHours, 9.875, 1e-12, "Runtime below boundary");
Nearly(below.LoadFactor, 0.9875, 1e-12, "FC below boundary");
Check(below.SourceClosed, "Non-modulating runtime is source-closed below strict boundary");
ThrowsCode(() => H5056HeatPumpRuntimeCalculator.Resolve(80.0, 8.0, 10.0, H5056HeatPumpRuntimePolicy.SourceExactNonModulating),
    H5056HeatPumpRuntimeCalculator.RuntimeCapacityError, "Runtime equality boundary");
ThrowsCode(() => H5056HeatPumpRuntimeCalculator.Resolve(81.0, 8.0, 10.0, H5056HeatPumpRuntimePolicy.SourceExactNonModulating),
    H5056HeatPumpRuntimeCalculator.RuntimeCapacityError, "Runtime overload boundary");

// AUD-H5056-013 — modulating equality is executable only as a named reconciliation; true overload still fails.
var mod = H5056HeatPumpRuntimeCalculator.Resolve(64.0, 8.0, 10.0, H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration);
Nearly(mod.ModulationDegree, 0.8, 1e-12, "Modulating degree");
Nearly(mod.RuntimeHours, 10.0, 1e-12, "Modulating reconciliation equality");
Nearly(mod.LoadFactor, 1.0, 1e-12, "Modulating reconciliation FC");
Check(!mod.SourceClosed && mod.ProfileId == H5056HeatPumpRuntimeCalculator.ModulatingDurationReconciliationProfile,
    "Modulating equality is named non-source-closed reconciliation");
ThrowsCode(() => H5056HeatPumpRuntimeCalculator.Resolve(81.0, 8.0, 10.0, H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration),
    H5056HeatPumpRuntimeCalculator.RuntimeCapacityError, "Modulating overload boundary");

// AUD-H5056-014 — no guessed shared RH/DHW denominator in production.
ThrowsCode(() => H5056HeatPumpSourceSemantics.EnsureCombinedOperationAllowed(64.0, 32.0, false),
    H5056HeatPumpSourceSemantics.CombinedRuntimeError, "Combined RH/DHW production blocker");
Check(H5056HeatPumpSourceSemantics.EnsureCombinedOperationAllowed(64.0, 32.0, true)
        == H5056HeatPumpSourceSemantics.CombinedSeparateServiceEvidenceProfile,
    "Combined separate-service route is validation evidence only");
Check(H5056HeatPumpSourceSemantics.EnsureCombinedOperationAllowed(64.0, 0.0, false) == "H5056-1-SINGLE-SERVICE",
    "Single-service runtime remains available");

// AUD-H5056-017 — exact Table-41 period is typed; Part-2 'ab 2005' is not source-closed.
var periods = new[]
{
    H5056HeatPumpConstructionPeriod.From2025,
    H5056HeatPumpConstructionPeriod.From2023To2024,
    H5056HeatPumpConstructionPeriod.From2017To2022,
    H5056HeatPumpConstructionPeriod.From2005To2016,
    H5056HeatPumpConstructionPeriod.From1995To2004,
    H5056HeatPumpConstructionPeriod.From1979To1994,
    H5056HeatPumpConstructionPeriod.UpTo1978,
};
var airExpected = new[] { 0.42, 0.38, 0.36, 0.30, 0.27, 0.24, 0.22 };
var waterExpected = new[] { 0.46, 0.43, 0.43, 0.40, 0.36, 0.32, 0.29 };
var brineExpected = new[] { 0.51, 0.50, 0.50, 0.44, 0.40, 0.36, 0.31 };
var dxExpected = new[] { 0.47, 0.46, 0.46, 0.44, 0.40, 0.36, 0.31 };
for (var i = 0; i < periods.Length; i++)
{
    Nearly(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater, periods[i]), airExpected[i], 1e-12, $"Table41 A/W {periods[i]}");
    Nearly(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater, periods[i]), waterExpected[i], 1e-12, $"Table41 W/W {periods[i]}");
    Nearly(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(H5056HeatPumpSourceSinkFamily.GroundBrineToWater, periods[i]), brineExpected[i], 1e-12, $"Table41 brine {periods[i]}");
    Nearly(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater, periods[i]), dxExpected[i], 1e-12, $"Table41 DX {periods[i]}");
}
var ambiguousGroundwater = H5056HeatPumpSourceSemantics.ResolveTable41Factor(H5056HeatingDhwPreset.EfhGroundwaterHeatPump, null);
Nearly(ambiguousGroundwater.Factor, 0.40, 1e-12, "Part2 ab2005 groundwater evidence factor");
Check(!ambiguousGroundwater.SourceClosed && ambiguousGroundwater.Profile == H5056HeatPumpSourceSemantics.Part2Ab2005ValidationPeriodProfile,
    "Part2 ab2005 groundwater period is evidence, not source closure");
var exact2025Groundwater = H5056HeatPumpSourceSemantics.ResolveTable41Factor(H5056HeatingDhwPreset.EfhGroundwaterHeatPump, H5056HeatPumpConstructionPeriod.From2025);
Nearly(exact2025Groundwater.Factor, 0.46, 1e-12, "Exact 2025 groundwater Table41 factor");
Check(exact2025Groundwater.SourceClosed, "Exact project Table41 period is source-selectable");

// AUD-H5056-018 — unsupported technology must fail closed rather than reuse another family.
Nearly(H5056HeatPumpTable45.SourceTemperatureCelsius(H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater, -7.0), 10.0, 1e-12, "Table45 groundwater source");
Nearly(H5056HeatPumpTable45.SourceTemperatureCelsius(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater, -7.0), -7.0, 1e-12, "Table45 air source");
Nearly(H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater, 8.0, 35.0, 7.0), 8.0, 1e-12, "Table43 A7/W35 nominal point");
Nearly(H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater, 12.0, 35.0, 10.0), 12.0, 1e-12, "Table43 W10/W35 nominal point");
ThrowsCode(() => H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.GroundBrineToWater, 8.0, 35.0, 0.0),
    H5056HeatPumpTechnologyRegistry.UnsupportedTechnologyError, "Brine Table43 no fallback");
ThrowsCode(() => H5056HeatPumpTable45.SourceTemperatureCelsius(H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater, 0.0),
    H5056HeatPumpTechnologyRegistry.UnsupportedTechnologyError, "DX Table45 no fallback");
Check(H5056HeatPumpTechnologyRegistry.Resolve(H5056HeatPumpSourceSinkFamily.GroundBrineToWater).State == H5056HeatPumpTechnologyState.RegisteredFailClosed,
    "Brine coverage registered fail-closed");

// AUD-H5056-016 — exact bivalence class is counted once under named reconciliation.
var bins = new SortedDictionary<int, double> { [-5] = 2.0, [-2] = 1.0, [0] = 3.0, [5] = 4.0 };
var alt = H5056BivalentAlternativeHeatAllocationCalculator.Calculate(bins, 20.0, -2.0);
Nearly(alt.TotalHeatingDegreeDays, 192.0, 1e-12, "Alternative total HGT");
Nearly(alt.HeatPumpHeatingDegreeDays, 142.0, 1e-12, "Alternative HP HGT including exact Bp once");
Nearly(alt.AdditionalGeneratorHeatingDegreeDays, 50.0, 1e-12, "Alternative additional HGT");
Nearly(alt.HeatPumpShare + alt.AdditionalGeneratorShare, 1.0, 1e-12, "Alternative partition identity");
Check(!alt.SourceClosed && alt.ProfileId == H5056HeatPumpSourceSemantics.BivalenceHpInclusiveBoundaryProfile,
    "Alternative exact-Bp policy is named reconciliation");

// PH50-H5056-002 — source-exact Eq.(152)-(159) bivalent-parallel allocation.
var parallel = H5056BivalentParallelHeatAllocationCalculator.Calculate(1920.0, bins, 20.0, -2.0);
Nearly(parallel.TotalHeatingDegreeDays, 192.0, 1e-12, "Parallel HGT total");
Nearly(parallel.HeatPumpHeatingDegreeDays, 186.0, 1e-12, "Parallel HP HGT Eq152-155");
Nearly(parallel.AdditionalGeneratorHeatingDegreeDays, 6.0, 1e-12, "Parallel additional HGT Eq158");
Nearly(parallel.HeatingDaysAtOrBelowBivalencePoint, 3.0, 1e-12, "Parallel dHeiz,bp Eq159");
Nearly(parallel.HeatPumpRequiredHeatKilowattHours, 1860.0, 1e-9, "Parallel HP required heat Eq152");
Nearly(parallel.AdditionalGeneratorRequiredHeatKilowattHours, 60.0, 1e-9, "Parallel additional heat Eq156");
Nearly(parallel.HeatPumpShare + parallel.AdditionalGeneratorShare, 1.0, 1e-12, "Parallel partition identity");
Check(parallel.SourceClosed, "Parallel Eq152-159 allocation source closed");
var exactBpClass = parallel.Classes.Single(x => x.TemperatureCelsius == -2);
Nearly(exactBpClass.AdditionalGeneratorHeatingDegreeDays, 0.0, 1e-12, "Parallel exact-Bp class no double count");

// Metadata/coverage claim boundaries.
var groundwaterMeta = H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.EfhGroundwaterHeatPump);
var bivalentMeta = H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler);
Check(groundwaterMeta.Readiness.ExecutionAllowed, "Groundwater preset remains executable but non-closed until exact period is supplied");
Check(groundwaterMeta.Readiness.OpenFindings.Contains("AUD-H5056-017"), "Groundwater readiness exposes Table41 year ambiguity");
Check(!bivalentMeta.Readiness.ExecutionAllowed, "Bivalent-alternative generic production is blocked by combined runtime/source gaps");
Check(bivalentMeta.Readiness.OpenFindings.Contains("AUD-H5056-014"), "Bivalent readiness exposes combined-runtime finding");
ThrowsCode(() => H5056HeatPumpSourceSemantics.EnsureProductionExecutionAllowed(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler, false),
    "EAW-H5056-PH54-BLOCKED", "Bivalent full-route production blocker");
H5056HeatPumpSourceSemantics.EnsureProductionExecutionAllowed(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler, true);
var defaultGroundwater = H5056NormativeDefaults.Resolve(groundwaterMeta);
var defaultBivalent = H5056NormativeDefaults.Resolve(bivalentMeta);
Check(!defaultGroundwater.SourceInputsClosed, "Part2 ab2005 groundwater default not source-closed");
Check(!defaultBivalent.SourceInputsClosed, "Bivalent default not source-closed");
Check(H5056NormativeCoverage.Items.Count(x => x.Id.StartsWith("H5056-S09", StringComparison.Ordinal)) == 8,
    "Section 9 coverage split into technology/topology rows");
Check(H5056NormativeCoverage.Items.Single(x => x.Id == "H5056-S09-BRINE").State == H5056CoverageState.RegisteredFailClosed,
    "Brine coverage claim fail-closed");
Check(H5056NormativeCoverage.Items.Single(x => x.Id == "H5056-S09-BIV-PAR").State == H5056CoverageState.ValidationPending,
    "Parallel allocation implemented but end-to-end certification not overclaimed");
Check(H5056NormativeCoverage.ImplementedCount == 4, "Phase5.9 implemented/parametric coverage count", $"implemented={H5056NormativeCoverage.ImplementedCount}");

// Semantic registry completeness / test defect retirement.
var findingIds = H5056HeatPumpSourceSemantics.All.Select(x => x.FindingId).ToHashSet(StringComparer.Ordinal);
foreach (var id in new[] { "AUD-H5056-012", "AUD-H5056-013", "AUD-H5056-014", "AUD-H5056-015", "AUD-H5056-016", "AUD-H5056-017", "AUD-H5056-018", "PH50-H5056-002" })
    Check(findingIds.Contains(id), $"Semantic registry contains {id}");

// B11B: diagnostic execution is not source admission.
foreach (var finding in new[] { H5056HeatPumpSourceSemantics.GroundwaterHydronicRuntime, H5056HeatPumpSourceSemantics.GroundwaterClimateIntervalBoundary })
{
    Check(findingIds.Contains(finding.FindingId), "B11B source finding registered");
    Check(!finding.SourceSemanticsClosed && finding.ProductionExecutionAllowed, "B11B preserves numerical route without source closure");
    Check(H5056HeatPumpSourceSemantics.OpenFindingIdsForPreset(H5056HeatingDhwPreset.EfhGroundwaterHeatPump).Contains(finding.FindingId), "B11B groundwater finding exposed");
}

// B11A: DHW has its own source clause; numerical equality is not a service identity.
foreach (var q in new[] {0.0, 0.125, 100.0, 1000.0, 12345.6789})
    Check(H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(q) == 0.005*q &&
        H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(q)==H5056NormativeEquationKernel.Eq95DirectElectricGenerationLoss(q), "Eq.54 direct-electric DHW source identity");
// B11C: printed Eq.127 has no auxiliary heat term. The three recovery
// receipts are not extra gains, and the same required-heat terms remain identical.
foreach (var q in new[] {0.0, 1.0, 100.0, 1000.0})
{
    var r22=H5056NormativeEquationKernel.Eq22HeatingPumpRecoveredHeat(q);
    var r23=H5056NormativeEquationKernel.Eq23DhwPumpRecoveredHeat(q/2);
    Nearly(r22,q/2,1e-12,"Eq22 pump recovery receipt");
    Nearly(r23,q/4,1e-12,"Eq23 period-owned DHW pump recovery receipt");
    Nearly(H5056NormativeEquationKernel.Eq24CombinedPumpRecoveredHeat(r22,r23),q*.75,1e-12,"Eq24 combined receipt");
    var hp=H5056NormativeEquationKernel.Eq127RequiredHeatPumpSpaceHeat(q,3,7,0,1,.8,5,3,2,0,0,0,0);
    Nearly(hp,Math.Max(0,q+10-1-.8*10),1e-12,"Eq127 required heat (no auxiliary credit)");
    Check(hp==H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(q,3,7,0,1,0,.8,5,3,2),"Eq127 equivalent boundary");
}
// B11C: compile and test the actual source descriptor, not a second catalog.
var refGroundwater = Oib.ResolveSection("8.2.9");
Check(refGroundwater.Generator.DeclaredPhysicalFamily == Oib.GenerationTechnology.GroundwaterHeatPump, "OIB physical family remains groundwater");
Check(refGroundwater.Generator.Technology == Oib.GenerationTechnology.AirWaterHeatPump, "OIB reference is air-water");
Nearly(refGroundwater.Generator.ThermodynamicReferenceQualityFactor ?? double.NaN, .36, 1e-12, "OIB thermodynamic reference grade");
Check(refGroundwater.Generator.Operation == "NON_MODULATING_SLIDING_REFERENCE_AIR_WATER", "OIB nonmodulating sliding");
Check(refGroundwater.Generator.BuildingCentral && refGroundwater.Generator.Placement == "UNCONDITIONED", "OIB central unconditioned reference");
Check(refGroundwater.HeatingStorage.Kind == Oib.HeatStorageKind.None && refGroundwater.ProjectHeatingStorageCandidate() is null, "OIB no heating buffer");
Check(refGroundwater.Dhw.Storage == Oib.DhwStorageKind.HeatPumpIndirectAfter1994 && refGroundwater.Dhw.CombinedWithHeating, "OIB combined indirect HP DHW");
Check(refGroundwater.Dhw.StorageLocation == "UNCONDITIONED", "OIB DHW unconditioned");
Check(refGroundwater.Dhw.ResolveReferenceCirculation(1,"WITHOUT_CIRCULATION") == "WITHOUT_CIRCULATION" && refGroundwater.Dhw.ResolveReferenceCirculation(2,"WITH_CIRCULATION") == "WITH_CIRCULATION", "OIB circulation inherits project in section 8.2");
Check(!refGroundwater.NormativelyClosed, "OIB catalog is not numeric certification");
var preview = refGroundwater.PreviewStorage(153.6,12);
Check(preview.DhwStorageVolumeLitres == 384 && preview.DhwStorageDailyStandbyLossKilowattHours is null && !preview.NumericallyCertified, "OIB HP storage volume Table13; loss preview remains unresolved");
ThrowsCode(refGroundwater.RequireNormativeClosure,"EAW-OIB-2025-82-BLOCKED","OIB reference production guard");
Console.WriteLine("B11C: Eq22-24/Eq127 20 checks; OIB section 8.2.9 descriptor and guards 12 checks");
// B11D: distinct HP storage class, source-specific size and sink; no certification.
var hpStore=H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.EfhGroundwaterHeatPump) with {StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasElectricImmersionHeater=false,StorageConnectionsInsulated=true};
Nearly(H5056DhwLossCatalog.StorageVolumeLitres(hpStore.StorageType,153.6),384,1e-12,"HP Table13 volume");
Nearly(H5056DhwLossCatalog.StorageVolumeLitres(hpStore.StorageType,50),250,1e-12,"HP Table13 minimum");
Nearly(H5056DhwLossCatalog.StorageMeanTemperatureCelsius(hpStore),45,1e-12,"HP Table16 EFH sink");
Nearly(H5056DhwLossCatalog.StorageMeanTemperatureCelsius(hpStore with {SingleFamilyHouse=false}),60,1e-12,"HP Table16 MFH sink");
Nearly(H5056DhwLossCatalog.StorageConnectionLossWattsPerKelvin(hpStore),.66,1e-12,"HP indirect Table14 connections");
Nearly(H5056HeatPumpIntervalEquations.Table44PartLoadFactor(true,.2,0,12),.974,1e-12,"reference surface emission Table44");
ThrowsCode(()=> (H5056ExecutionContext.Production with {DiagnosticMaximumReferenceEquipment=true,DiagnosticAirWaterReferenceHeatPump=true}).Validate(),"EAW-H5056-B11D","reference production guard");
Console.WriteLine("B11D: 7 storage, surface-heating and isolation checks");
// B11E: Eq143 service ownership and isolation; arithmetic closure cannot admit the joint timebase.
Nearly(H5056NormativeEquationKernel.Eq143RequiredHeatPumpDhw(100,10,20,30,5,4,6),150,1e-12,"Eq143 required heat; WV/WT only");
Nearly(H5056NormativeEquationKernel.Eq143RequiredHeatPumpDhw(1,0,0,0,5),0,1e-12,"Eq143 nonnegative boundary");
ThrowsCode(()=> (H5056ExecutionContext.Production with {DiagnosticAirWaterCrossClassTimebase=true}).Validate(),"EAW-H5056-B11E","cross-class context requires reference flag");
ThrowsCode(()=> (H5056ExecutionContext.Production with {DiagnosticAirWaterCrossClassTimebase=true,DiagnosticAirWaterReferenceHeatPump=true,DiagnosticMaximumReferenceEquipment=true}).Validate(),"EAW-H5056-B11D","cross-class production rejected");
Console.WriteLine("B11E: four Eq143 and timebase isolation checks");
// B11F: test actual generic generator path without the validation reference receipt flag.
var uniformClimate = new ClimateResult(ClimateBasis.Reference,
    new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(5.0,12)),
    new MonthlyValues<IrradiationKWhPerSquareMetre>(Enumerable.Repeat(50.0,12)),
    null,null,-13,null,"REFERENCE",new ResolvedClimateLocation(null,null,null,null,null,null),
    Array.Empty<SurfaceIrradiationResult>(),new ClimateDatasetProvenance(new NormativeProfileId("AT-OIB6-2025"),"B11F synthetic",new[]{new DatasetId("TEST")}));
var zeroAmplitude = new MonthlyValues<TemperatureDifferenceKelvin>(Enumerable.Repeat(0.0,12));
var uniformFrequency = new H5056HeatPumpTemperatureFrequencyInput(zeroAmplitude,zeroAmplitude,"TEST",false,"B11F","Synthetic constant-temperature calendar");
var hpPreset=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
var uniformDefaults=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(hpPreset)) with { HeatingFlowTemperatureCelsius=40, DhwMeanTemperatureCelsius=45, HeatPumpThermodynamicQualityFactor=.4 };
var uniformDistribution=new H5056HeatingDistributionDiagnostics(hpPreset,Array.Empty<H5056HeatingCircuitMonthDiagnostics>(),false,"B11F","Synthetic fixed sink");
var uniformDays=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
var uniformHeat=Enumerable.Repeat(100d,12).ToArray();var uniformDhw=Enumerable.Repeat(50d,12).ToArray();
foreach(var family in new[]{ H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater })
{
    var equipment=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"B11F_SYNTHETIC",null,8){ HeatPumpSourceSinkFamily=family, IndependentProductionGenerator=true };
    var source=family==H5056HeatPumpSourceSinkFamily.OutdoorAirToWater?5d:10d;
    foreach(var (emitter,buffer,part) in new[]{(H5056EmitterType.RadiatorOrIndividualHeater,0d,.588),(H5056EmitterType.RadiatorOrIndividualHeater,200d,.838),(H5056EmitterType.RadiatorOrIndividualHeater,240d,.888),(H5056EmitterType.SurfaceHeating,0d,.974),(H5056EmitterType.SurfaceHeating,200d,.974)})
    foreach(var shared in new[]{false,true})
    {
        var result=H5056HeatPumpGenerationCalculator.TryCalculateGeneric(equipment,uniformDefaults,uniformClimate,uniformHeat,uniformDhw,uniformDistribution,uniformFrequency,uniformDays,24,20,8,emitter,buffer,shared)!;
        var expectedH=100/(.4*(273.15+40)/(40-source)*part);
        var expectedW=shared?50/(.4*(273.15+45)/(45-source)*part):50*1.005;
        for(var m=0;m<12;m++)
        {
            Nearly(result.FinalEnergyElectricityHeating[m],expectedH,1e-10,"B11F actual generic H Table44");
            Nearly(result.FinalEnergyElectricityDhw[m],expectedW,1e-10,"B11F actual generic TW boundary");
            Nearly(result.EnvironmentalYieldHeating[m]+result.FinalEnergyElectricityHeating[m],100,1e-10,"B11F generic H closure");
            Nearly(result.EnvironmentalYieldDhw[m]+result.FinalEnergyElectricityDhw[m],shared?50:50*1.005,1e-10,"B11F generic TW closure");
        }
        Check(result.ReferenceHeatPumpIntervals is null && result.ReferenceHeatPumpCrossClassCells is null,"B11F factor independent of diagnostic receipts");
        Check(!shared || !result.SourceClosed,"B11F shared source admission remains closed");
    }
    ThrowsCode(()=>H5056HeatPumpGenerationCalculator.TryCalculateGeneric(equipment,uniformDefaults,uniformClimate,uniformHeat,uniformDhw,uniformDistribution,uniformFrequency,uniformDays,24,20,8,H5056EmitterType.NotApplicable,0),"EAW-H5056-B11F","B11F unresolved emitter rejected");
    ThrowsCode(()=>H5056HeatPumpGenerationCalculator.TryCalculateGeneric(equipment,uniformDefaults,uniformClimate,uniformHeat,uniformDhw,uniformDistribution,uniformFrequency,uniformDays,24,20,8,H5056EmitterType.RadiatorOrIndividualHeater,0,true,true),"EAW-H5056-B11F","B11F reference flag cannot select emitter");
}
Nearly(H5056AnnexASurfaceHeatingCoupling.ReducedCorrectionFactor(20,40,30,-13),1+15d/33,1e-12,"B11F Annex A factor");
Console.WriteLine("B11F: 20 generic A/W and W/W cases x 12 months; 1005 new assertions incl. reference isolation and Annex A");
// Calendar-only T48 sensitivity; full calendar-day membership is not actual T48 operation.
var climateFixtures = new[] {
    (new[]{.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19},new[]{607,487,409,250,124,31,44,47,110,262,419,552},new[]{607,487,409,250,124,31,44,47,110,262,419,552},new[]{198,0,0,0,0,0,0,0,0,0,0,22}),
    (new[]{-3.5515,-1.175,3.0325,7.5625,11.947,15.496,17.2965,16.6285,13.5835,8.4025,2.225,-2.546},new[]{737,598,529,367,256,131,109,99,200,355,540,692},new[]{191,323,414,367,256,131,109,99,200,355,468,388},new[]{88,66,66,0,0,0,0,0,0,0,44,286}) };
foreach(var (temperatures,totals,hpTotals,overlaps) in climateFixtures)
{
    var calendar=B8110_5SemiSyntheticTemperatureCalculator.Materialize(temperatures,new[]{7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8},new[]{3.2,6.3,6.7,6.1,6.4,5.8,6.1,6.0,6.6,5.4,4.8,3.8});
    for(var m=0;m<12;m++)
    {
        var classes=calendar.Months[m].DailyMeanOutdoorTemperatureCelsius.GroupBy(x=>(int)Math.Round(x,MidpointRounding.AwayFromZero)).ToDictionary(x=>x.Key,x=>(double)x.Count());
        var split=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(classes,20,-2);
        Nearly(split.TotalHeatingDegreeDays,totals[m],1e-12,"B11F independent T48 calendar total");
        Nearly(split.HeatPumpHeatingDegreeDays,hpTotals[m],1e-12,"B11F independent T48 HP inclusive");
        Nearly(22*classes.GetValueOrDefault(-2),overlaps[m],1e-12,"B11F independent T48 overlap");
        Check(!split.SourceClosed && Math.Abs(split.HeatPumpShare+split.AdditionalGeneratorShare-1)<1e-12,"B11F T48 partition and hold");
    }
}
Nearly(H5056HeatingStorageCatalog.DefaultVolumeLitres(H5056HeatingStorageSizingRoute.OtherHeatingSystem,8),200,1e-12,"B11F T48 default heating buffer volume");
foreach(var fc in new[]{.5,.75,1d})
{
    Nearly(H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fc,0,8),.588+.822*(fc-.5),1e-12,"B11F unbuffered high Table44");
    Nearly(H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fc,200,8),.177+.02*25-.02*fc*(25-41.1),1e-12,"B11F intermediate storage high Table44");
    Nearly(H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fc,240,8),.888+.222*(fc-.5),1e-12,"B11F large buffer high Table44");
    Nearly(H5056HeatPumpIntervalEquations.Table44PartLoadFactor(true,fc,0,8),.974+.05*(fc-.5),1e-12,"B11F surface high Table44");
}
Console.WriteLine("B11F: 109 further assertions; 24 calendar-only T48 partitions, buffer sizing and upper Table44 branches");
// B11G: independent two-day joint calendar; exact bivalence assigned once.
var gCalendar=new Dictionary<(int Daily,int Hourly),int>{{(-3,-5),12},{(-3,0),12},{(-2,-5),12},{(-2,0),12}};
var gDays=new Dictionary<int,double>{{-3,1},{-2,1}};
var gHours=new Dictionary<int,double>{{-5,24},{0,24}};
var gCells=H5056BivalentJointDiagnostic.Calculate(1,gCalendar,gDays,gHours,48,24,35,45,20,.30,8,200,-2,2,24);
Nearly(gCells.Sum(x=>x.HeatingHeat),48*22d/45,1e-10,"B11G bivalent heat partition");
Nearly(gCells.Sum(x=>x.DhwHeat),24,1e-10,"B11G DHW heat conserved");
Check(gCells.All(x=>x.DailyClass>=-2||x.HeatingHeat==0),"B11G no HP heat below threshold");
foreach(var c in gCells){Nearly(c.ModulationDegree,.5,1e-12,"B11G minimum modulation");Nearly(c.ModulationFactor,1.1,1e-12,"B11G modulation factor");Check(c.HeatingRuntime+c.DhwRuntime<=c.CalendarHours,"B11G shared resource");Nearly(c.HeatingRuntime*c.ModulationDegree*c.HeatingCapacity,c.HeatingHeat,1e-10,"B11G heating runtime");Nearly(c.DhwRuntime*c.ModulationDegree*c.DhwCapacity,c.DhwHeat,1e-10,"B11G DHW runtime");}
ThrowsCode(()=>H5056BivalentJointDiagnostic.Calculate(1,gCalendar,gDays,gHours,48000,24,35,45,20,.30,8,200,-2,2,24),"Uniform joint timebase capacity exceeded", "B11G overload rejected");
ThrowsCode(()=>H5056BivalentJointDiagnostic.Calculate(1,gCalendar,gDays,gHours,48,24,35,45,20,.30,8,200,-2,1,24),"EAW-H5056-B11G", "B11G partial month rejected");
ThrowsCode(()=>H5056BivalentJointDiagnostic.Calculate(1,gCalendar,gDays,new Dictionary<int,double>{{-5,23},{0,25}},48,24,35,45,20,.30,8,200,-2,2,24),"EAW-H5056-B11G", "B11G invalid margins rejected");
var gOne=new Dictionary<(int Daily,int Hourly),int>{{(7,7),24}};
var gHigh=H5056BivalentJointDiagnostic.Calculate(1,gOne,new Dictionary<int,double>{{7,1}},new Dictionary<int,double>{{7,24}},.75*8*24,0,35,45,20,.30,8,200,-2,1,24).Single();
Nearly(gHigh.ModulationDegree,.75,1e-12,"B11G variable modulation");Nearly(gHigh.LoadFactor,1,1e-12,"B11G full duty");
Console.WriteLine("B11G: 28 joint calendar assertions, including overload, invalid margins, exact class and variable modulation");
// B11H: exact class alternate, independent boiler ownership and strict time resource.
var hCalendar=new Dictionary<(int Daily,int Hourly),int>{{(-3,-5),12},{(-3,0),12},{(-2,-5),12},{(-2,0),12},{(-1,-5),12},{(-1,0),12}};
var hDays=new Dictionary<int,double>{{-3,1},{-2,1},{-1,1}};
var hHours=new Dictionary<int,double>{{-5,36},{0,36}};
var hpInclusive=H5056BivalentJointDiagnostic.CalculateWithBoundary(1,hCalendar,hDays,hHours,66,30,35,45,20,.30,8,200,-2,3,24,H5056BivalenceClassOwner.HeatPump);
var woodInclusive=H5056BivalentJointDiagnostic.CalculateWithBoundary(1,hCalendar,hDays,hHours,66,30,35,45,20,.30,8,200,-2,3,24,H5056BivalenceClassOwner.AdditionalGenerator);
Nearly(hpInclusive.Sum(x=>x.HeatingHeat),43,1e-10,"B11H HP-inclusive heat");
Nearly(woodInclusive.Sum(x=>x.HeatingHeat),21,1e-10,"B11H wood-inclusive heat");
Nearly(hpInclusive.Sum(x=>x.HeatingHeat)-woodInclusive.Sum(x=>x.HeatingHeat),22,1e-10,"B11H exact class heat moved once");
Nearly(woodInclusive.Sum(x=>x.DhwHeat),30,1e-10,"B11H DHW invariant");
Check(woodInclusive.All(x=>x.DailyClass>-2||x.HeatingHeat==0),"B11H no HP heating on exact or colder classes");
Check(woodInclusive.All(x=>x.HeatingRuntime+x.DhwRuntime<=x.CalendarHours+1e-10),"B11H compressor resource");
var bMonths=Enumerable.Range(1,12).Select(i=>new H5056BivalentBoilerMonthInput(i,720,i==1?720:0,i==1?24:0,i==1?80:0,100,i==1?40:0,30)).ToArray();
foreach(var hypothesis in Enum.GetValues<H5056BivalentBoilerOwnershipHypothesis>())
{
    var result=H5056BivalentBoilerOwnershipDiagnostic.Calculate(bMonths,hypothesis,8,153.6,20,45,0);
    var m=result[0];
    Nearly(m.RuntimeHours,5,1e-12,"B11H wood runtime");
    Nearly(m.HeatingLoss+m.DhwLoss,m.StandbyLoss+m.OperatingLoss+m.CyclingLoss,1e-10,"B11H loss ownership");
    Nearly(m.WoodHeating+m.WoodDhw,40+m.HeatingLoss+m.DhwLoss,1e-10,"B11H carrier conservation");
    Check(result.All(x=>!x.SourceClosed),"B11H no normative admission");
    if(hypothesis is H5056BivalentBoilerOwnershipHypothesis.HeatingSeasonOnly or H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly)
    {
        Nearly(result.Sum(x=>x.WoodDhw),0,1e-12,"B11H independent boiler does not own DHW");
        Nearly(result.Skip(1).Sum(x=>x.StandbyLoss),0,1e-12,"B11H no off-season standby");
        var connected=H5056BivalentBoilerOwnershipDiagnostic.Calculate(bMonths,hypothesis,8,153.6,20,45,200);
        Nearly(connected[0].StorageBridgeMinutes,200*7d*60/(8*860),1e-12,"B11H separate buffer bridge");
        Check(connected.Sum(x=>x.CyclingLoss)<result.Sum(x=>x.CyclingLoss),"B11H buffer reduces conditional cycling loss");
    }
}
var shortCalendar=bMonths.Select(x=>x.Month==1?x with{AlternativeClassHours=1}:x).ToArray();
ThrowsCode(()=>H5056BivalentBoilerOwnershipDiagnostic.Calculate(shortCalendar,H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly,8,153.6,20,45,0),"runtime exceeds declared availability","B11H boiler time overrun fails closed");
var ratingRuntime=H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(4.032*31,31,8);
Nearly(ratingRuntime,1.26,1e-12,"B11H Eq228 declared 8 kW rating, 2.5 factor retained");
Nearly(H5056NormativeEquationKernel.Eq227DhwStorageChargingPumpAuxiliary(153.6,ratingRuntime,365),25.60428864,1e-10,"B11H independent annual charge pump check");
ThrowsCode(()=> (H5056ExecutionContext.Production with {DiagnosticBivalentDeclaredDhwChargingRating=true}).Validate(),"EAW-H5056-B11H","B11H rating cannot bypass production");
ThrowsCode(()=> (H5056ExecutionContext.PublishedQhStarValidation("invalid isolated route") with {DiagnosticBivalentDeclaredDhwChargingRating=true}).Validate(),"EAW-H5056-B11H","B11H rating requires joint context");
Console.WriteLine("B11H: 35 assertions (exact-class ownership, boiler loss, buffer, resource, Eq228 and non-admission)");
// B11J: generator temperature is distinct from the radiator circuit temperature.
var jMonth = new H5056HeatingCircuitMonthDiagnostics(1,"Sliding",31,31,1,true,2,-10,14,.5,32,26,29,9,15,100,100,H5056HeatingCircuitMonthSourceStatus.SourceExactSlidingCircuitEq2To6);
var jMonthly=H5056GeneratorSinkDiagnostic.Selector(H5056GeneratorSinkPolicy.MonthlyGeneratorLinear,jMonth,20,40)!;
var jInterval=H5056GeneratorSinkDiagnostic.Selector(H5056GeneratorSinkPolicy.IntervalGeneratorLinear,jMonth,20,40)!;
Check(H5056GeneratorSinkDiagnostic.Selector(H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,jMonth,20,40)==null,"B11J legacy unchanged");
Nearly(jMonthly(-10),30,1e-12,"B11J monthly load no exponent");
Nearly(jMonthly(14),30,1e-12,"B11J monthly independent of class");
Nearly(jInterval(-10),40,1e-12,"B11J design class");
Nearly(jInterval(2),30,1e-12,"B11J half design load");
Nearly(jInterval(14),20,1e-12,"B11J zero load");
Nearly(jInterval(18),20,1e-12,"B11J warm class");
Nearly(jInterval(-22),50,1e-12,"B11J cold extrapolation not clipped");
Nearly(H5056GeneratorSinkDiagnostic.Selector(H5056GeneratorSinkPolicy.IntervalGeneratorLinear,jMonth with {CircuitControlMode="Constant"},20,40)!(2),40,1e-12,"B11J constant circuit");
ThrowsCode(()=>H5056GeneratorSinkDiagnostic.Selector(H5056GeneratorSinkPolicy.MonthlyGeneratorLinear,jMonth with {HeatingCircuitLoad=null},20,40),"B11J","B11J missing load rejected");
ThrowsCode(()=>(H5056ExecutionContext.Production with {GeneratorSinkPolicy=H5056GeneratorSinkPolicy.MonthlyGeneratorLinear}).Validate(),"B11J","B11J production guard");
ThrowsCode(()=>(H5056ExecutionContext.PublishedQhStarValidation("guard") with {GeneratorSinkPolicy=H5056GeneratorSinkPolicy.IntervalGeneratorLinear}).Validate(),"B11J","B11J validation scope guard");
var jBase=H5056BivalentJointDiagnostic.Calculate(1,gCalendar,gDays,gHours,48,24,35,45,20,.30,8,200,-2,2,24);
var jCandidate=H5056BivalentJointDiagnostic.Calculate(1,gCalendar,gDays,gHours,48,24,35,45,20,.30,8,200,-2,2,24,jMonthly);
Nearly(jCandidate.Sum(x=>x.HeatingHeat),jBase.Sum(x=>x.HeatingHeat),1e-10,"B11J heating demand invariant");
Nearly(jCandidate.Sum(x=>x.DhwHeat),jBase.Sum(x=>x.DhwHeat),1e-10,"B11J DHW demand invariant");
Check(jCandidate.Sum(x=>x.HeatingElectricity)<jBase.Sum(x=>x.HeatingElectricity),"B11J lower sink reduces electricity");
Check(jCandidate.All(x=>x.HeatingRuntime+x.DhwRuntime<=x.CalendarHours+1e-10),"B11J common time conserved");
Console.WriteLine("B11J: 16 sink temperature, conservation and scope assertions");
// B11K: residual boundary, source contradiction, equipment-specific loss/pump ownership.
var kActive=new H5056BivalentSourceBoundaryMonth(1,30,30,720,1000,200,200,50,500,150,100,30,100,100,30,10,120,144,30,0,0,0,0,3);
var kMonths=Enumerable.Range(1,12).Select(i=>i==1?kActive:kActive with {Month=i,HeatingDays=0,RequiredHeatingBeforeHp=0,RequiredDhwBeforeHp=0,HpHeatingElectricity=0,HpDhwElectricity=0,HpHeatingEnvironmental=0,HpDhwEnvironmental=0,HpHeatingRuntime=0,HpDhwRuntime=0,RawDegreeDays=0,RoundedDegreeDays=0,RoundedColdDegreeDays=0,ExactClassDegreeDays=0,StrictColdHours=0,InclusiveColdHours=0}).ToArray();
var kEq=new H5056BivalentSourceBoundaryEquipment(10,6,153.6,20,45,200,384);
var kReceipt=H5056BivalentSourceBoundaryAudit.Calculate(kMonths,kEq);var kFirst=kReceipt[0];
Nearly(kFirst.Eq74ResidualHeating,300,1e-10,"B11K heating residual after HP electricity and ambient");
Nearly(kFirst.Eq38ResidualDhw,0,1e-10,"B11K DHW residual after HP electricity and ambient");
Nearly(kFirst.ExclusiveNormalizedShare,.3,1e-10,"B11K exclusive normalized share");
Nearly(kFirst.InclusiveRawShare,.4,1e-10,"B11K inclusive printed class overlap");
Nearly(kFirst.Literal149Normalized,90,1e-10,"B11K literal 149 double weight");
Nearly(kFirst.UncoveredNormalized,210,1e-10,"B11K double weighting conservation failure visible");
Nearly(kFirst.OwnedEq107Runtime,50,1e-10,"B11K separate boiler rating");
Nearly(kFirst.RuntimeMismatch,200.0/6,1e-10,"B11K legacy mixed Eq101 Eq107 mismatch");
Nearly(kFirst.CombinedAllocatedDhwLoss,0,1e-10,"B11K no HP DHW charge allocated to boiler");
Check(kReceipt.Skip(1).All(r=>r.CombinedUnallocatedLoss>0&&r.CombinedAllocatedDhwLoss==0&&r.CombinedAllocatedHeatingLoss==0),"B11K standby with zero service basis not silently posted");
Nearly(kFirst.CombinedAllocatedHeatingLoss+kFirst.CombinedAllocatedDhwLoss+kFirst.CombinedUnallocatedLoss,kFirst.CombinedLoss,1e-10,"B11K combined loss conservation");
Nearly(kFirst.HpBufferRatedRuntimeAux,kFirst.BufferPumpPowerKw*70,1e-10,"B11K independent HP rating for buffer");
Nearly(kFirst.HpBufferActualRuntimeAux,kFirst.BufferPumpPowerKw*100,1e-10,"B11K heating buffer excludes DHW runtime");
Nearly(kFirst.KnownHeatingAuxActual,kFirst.HydronicPumpPowerKw*150+kFirst.BufferPumpPowerKw*100,1e-10,"B11K no duplicate circulation posting");
Check(kReceipt.All(r=>!r.StatutoryAdmission),"B11K no normative admission");
Nearly(H5056BivalentSourceBoundaryAudit.LiteralEq149(300,1.01),303,1e-10,"B11K raw printed share not silently clamped");
Nearly(H5056BivalentSourceBoundaryAudit.ResidualAfterHeatPump(100,75,25+1e-12),0,1e-10,"B11K floating zero not assigned positive service share");
ThrowsCode(()=>H5056BivalentSourceBoundaryAudit.ResidualAfterHeatPump(100,75,26),"B11K","B11K overdelivery rejected");
ThrowsCode(()=>H5056BivalentSourceBoundaryAudit.LiteralEq149(100,-.1),"B11K","B11K invalid share rejected");
ThrowsCode(()=>H5056BivalentSourceBoundaryAudit.Calculate(kMonths.Take(11).ToArray(),kEq),"B11K","B11K incomplete calendar rejected");
ThrowsCode(()=>H5056BivalentSourceBoundaryAudit.Calculate(kMonths,kEq with {BoilerCombinedRatingKw=0}),"B11K","B11K zero equipment rating rejected");
Console.WriteLine("B11K: 21 source boundary, rating, residual, ownership and fail-closed assertions");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticBivalentSiteFrequency=true}).Validate(),"B11L","B11L production frequency guard");
ThrowsCode(()=>(H5056ExecutionContext.PublishedQhStarValidation("guard") with {DiagnosticBivalentSiteFrequency=true}).Validate(),"B11L","B11L unrelated validation guard");
Check((new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B11L synthetic guard") {DiagnosticBivalentJointTimebase=true,DiagnosticBivalentSiteFrequency=true}).Validate().DiagnosticBivalentSiteFrequency,"B11L explicit isolated validation guard");
Console.WriteLine("B11L: 3 frequency-scope assertions");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticTertiaryAuxiliaryPolicy=H5056B12GAuxiliaryPolicy.LocalStorageOnly}).Validate(),"B12G","B12G production pump guard");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticSolarAllocationBoundary=true}).Validate(),"B12G","B12G production solar guard");
ThrowsCode(()=>(H5056ExecutionContext.PublishedQhStarValidation("guard") with {DiagnosticSolarAllocationBoundary=true}).Validate(),"B12G","B12G unrelated boundary guard");
var b12gContext=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B12G guard");
ThrowsCode(()=>(b12gContext with {DiagnosticSolarAllocationCap=true}).Validate(),"B12G","B12G cap requires allocation boundary");
ThrowsCode(()=>(b12gContext with {DiagnosticTertiarySharedHydronicRuntime=true}).Validate(),"B12G","B12G runtime requires pump ownership");
Check((b12gContext with {DiagnosticSolarAllocationBoundary=true,DiagnosticSolarAllocationCap=true}).Validate().DiagnosticSolarAllocationCap,"B12G isolated solar context");
Check((b12gContext with {DiagnosticTertiaryAuxiliaryPolicy=H5056B12GAuxiliaryPolicy.CentralExchangerOnly,DiagnosticTwoPipeGrossRuntimeDemand=true}).Validate().DiagnosticTwoPipeGrossRuntimeDemand,"B12G isolated gross runtime context");
Console.WriteLine("B12G: seven diagnostic scope assertions");
var t50Distribution=H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.EfhSolarThermalWoodChip);
Check(t50Distribution is {DesignFlowTemperatureCelsius:40, DesignReturnTemperatureCelsius:30, CircuitControlMode:H5056HeatingCircuitControlMode.Sliding, EmitterType:H5056EmitterType.RadiatorOrIndividualHeater, DistributionLocation:H5056PipeLocation.Conditioned, RiserLocation:H5056PipeLocation.Conditioned, DistributionInsulation:H5056PipeInsulationRatio.ThreeThirds, RiserInsulation:H5056PipeInsulationRatio.ThreeThirds, BranchInsulation:H5056PipeInsulationRatio.ThreeThirds, DistributionFittingsInsulated:true, RiserFittingsInsulated:true, BranchFittingsInsulated:true},"B12H Table49 circuit topology");
Nearly(H5056NormativeEquationKernel.Table56HydronicPumpPowerKilowatts(153.6,40,30,false),0.061896,1e-12,"B12H T50 Table56 pump");
var b12hSplit=IVANCALC.Eaw.Normative.At2025.H5050_1.H5050SolarAuxiliaryServiceAllocation.Resolve(100,30,70);
Nearly(b12hSplit.HeatingKilowattHours,30,1e-12,"B12H Eq138");
Nearly(b12hSplit.DhwKilowattHours,70,1e-12,"B12H Eq139");
ThrowsCode(()=>IVANCALC.Eaw.Normative.At2025.H5050_1.H5050SolarAuxiliaryServiceAllocation.Resolve(10,0,0),"B12H","B12H undefined zero yield");
ThrowsCode(()=>IVANCALC.Eaw.Normative.At2025.H5050_1.H5050SolarAuxiliaryServiceAllocation.Resolve(10,-1,2),"B12H","B12H negative yield");
Check(IVANCALC.Eaw.Normative.At2025.H5050_1.H5050SolarAuxiliaryServiceAllocation.Resolve(0,0,0)==(0d,0d),"B12H no auxiliary no yield");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticSolarAuxiliaryServiceSplit=true}).Validate(),"B12H","B12H production split guard");
Check((b12gContext with {DiagnosticSolarAllocationBoundary=true, DiagnosticSolarZeroDemandShutdown=true, DiagnosticSolarAuxiliaryServiceSplit=true}).Validate().DiagnosticSolarAuxiliaryServiceSplit,"B12H isolated split");
ThrowsCode(()=>(b12gContext with {DiagnosticSolarSharedBoilerAuxiliary=true}).Validate(),"B12H","B12H shared boiler requires split");
Console.WriteLine("B12H: ten circuit, split and guard assertions");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticGasAbsorptionReference=true}).Validate(),"B12I","B12I production reference guard");
ThrowsCode(()=>(b12gContext with {DiagnosticGasAbsorptionReference=true}).Validate(),"B12I","B12I requires reference context");
Check((b12gContext with {DiagnosticMaximumReferenceEquipment=true,DiagnosticGasAbsorptionReference=true,DiagnosticGasAbsorptionDirectInput=true}).Validate().DiagnosticGasAbsorptionReference,"B12I isolated gas reference context");
ThrowsCode(()=>(b12gContext with {DiagnosticMaximumReferenceEquipment=true,DiagnosticGasAbsorptionReference=true,DiagnosticAirWaterReferenceHeatPump=true}).Validate(),"B12I","B12I competing technology guard");
Console.WriteLine("B12I: four reference context assertions");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticGasAbsorptionNetExpenditure=true}).Validate(),"B13B","B13B production guard");
ThrowsCode(()=>(b12gContext with {DiagnosticGasAbsorptionNetExpenditure=true,DiagnosticGasAbsorptionDirectInput=true}).Validate(),"B13B","B13B competing fuel interpretation guard");
ThrowsCode(()=>(b12gContext with {DiagnosticGasAbsorptionNetExpenditure=true,DiagnosticMaximumReferenceEquipment=true}).Validate(),"B13B","B13B reference scope guard");
Check((b12gContext with {DiagnosticGasAbsorptionNetExpenditure=true}).Validate().DiagnosticGasAbsorptionNetExpenditure,"B13B isolated actual context");
Console.WriteLine("B13B: four net expenditure context assertions");
ThrowsCode(()=>(H5056ExecutionContext.Production with {DiagnosticGroundwaterGeneratorSink=true}).Validate(),"B12J","B12J production groundwater guard");
ThrowsCode(()=>(b12gContext with {DiagnosticGroundwaterGeneratorSink=true,DiagnosticMaximumReferenceEquipment=true}).Validate(),"B12J","B12J reference conflict");
ThrowsCode(()=>(b12gContext with {DiagnosticGroundwaterGeneratorSink=true,DiagnosticBivalentJointTimebase=true}).Validate(),"B12J","B12J bivalent conflict");
Check((b12gContext with {DiagnosticGroundwaterGeneratorSink=true,GeneratorSinkPolicy=H5056GeneratorSinkPolicy.IntervalGeneratorLinear}).Validate().DiagnosticGroundwaterGeneratorSink,"B12J isolated groundwater context");
Console.WriteLine("B12J: four groundwater context assertions");

var b12lActive=IVANCALC.Eaw.Orchestration.H5050B12LGainBoundary.Calculate(5,100,150,50,150,4);
Check(b12lActive.Branch=="Eq77" && b12lActive.AllowableGamma==3 && b12lActive.RequiredHeat>0,"B12L real cutoff distinct from allowable ratio");
var b12lOff=IVANCALC.Eaw.Orchestration.H5050B12LGainBoundary.Calculate(5,100,250,100,100,4);
Check(b12lOff.Branch=="Eq76" && b12lOff.RequiredHeat==0,"B12L Eq76 real cutoff");
var b12lNegative=IVANCALC.Eaw.Orchestration.H5050B12LGainBoundary.Calculate(7,-100,100,-50,100,4);
Check(b12lNegative.Branch=="Eq75" && b12lNegative.RequiredHeat==0,"B12L Eq75 signed loss");
Nearly(b12lNegative.Utilization,-.5,1e-12,"B12L Eq73 reciprocal signed gamma");
var b12lEqual=IVANCALC.Eaw.Orchestration.H5050B12LGainBoundary.Calculate(1,100,100,100,100,4);
Nearly(b12lEqual.Utilization,.8,1e-12,"B12L Eq72 equality");
Nearly(b12lEqual.RequiredHeat,20,1e-12,"B12L Eq77 equality heat");
ThrowsCode(()=>IVANCALC.Eaw.Orchestration.H5050B12LGainBoundary.Calculate(1,0,10,20,10,2),"B12L","B12L undefined real gain ratio");
ThrowsCode(()=>IVANCALC.Eaw.Orchestration.H5050B12LGainBoundary.Calculate(1,20,10,0,10,2),"B12L","B12L undefined allowable gain ratio");
Console.WriteLine("B12L: eight gain-state assertions");


// REF4D: same monovalent heat pump, same resolved parameters, catalog vs generic route.
var ref4dChecks=0; var ref4dFailuresBefore=failures.Count;
foreach(var (emitter,buffer,part) in new[]{(H5056EmitterType.RadiatorOrIndividualHeater,0d,.588),(H5056EmitterType.SurfaceHeating,0d,.974),(H5056EmitterType.RadiatorOrIndividualHeater,120d,.688),(H5056EmitterType.RadiatorOrIndividualHeater,360d,.888),(H5056EmitterType.SurfaceHeating,120d,.974)})
{
    var result=H5056HeatPumpGenerationCalculator.TryCalculate(hpPreset,uniformDefaults,uniformClimate,uniformHeat,uniformDhw,uniformDistribution,uniformFrequency,uniformDays,uniformDays,24,20,153.6,26.25,Enumerable.Repeat(45d,12).ToArray(),12,H5056ExecutionContext.Production,emitter,buffer)!;
    var expected=100/(.4*(273.15+40)/30*part);
    Console.WriteLine(FormattableString.Invariant($"REF4D,{emitter},{buffer:R},{result.FinalEnergyElectricityHeating.AnnualSum:R},{12*expected:R}"));
    for(var m=0;m<12;m++){
        Nearly(result.FinalEnergyElectricityHeating[m],expected,1e-10,"REF4D preset Table44 resolved parameters");ref4dChecks++;
        Nearly(result.EnvironmentalYieldHeating[m]+result.FinalEnergyElectricityHeating[m],100,1e-10,"REF4D RH energy closure");ref4dChecks++;
        Nearly(result.FinalEnergyElectricityDhw[m],50*1.005,1e-10,"REF4D independent TW unchanged");ref4dChecks++;
        Nearly(result.GroundwaterHeatingOnlyAuxiliaryBasis!.HeatingRuntimeHours[m],100/(12*(1-.00543*(40-35))),1e-10,"REF4D actual compressor runtime unchanged by COP");ref4dChecks++;
    }
}
Console.WriteLine($"REF4D targeted checks={ref4dChecks}; failed={failures.Count-ref4dFailuresBefore}");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 5.4 HEAT-PUMP / BIVALENT TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine("FAIL | " + failure);
    return 1;
}

Console.WriteLine("PHASE 5.4 HEAT-PUMP / BIVALENT TESTS PASS");
Console.WriteLine("AUD-H5056-015 runtime below/equal/above boundary discriminated; no FC overload clamp");
Console.WriteLine("AUD-H5056-014 combined RH/DHW generic production blocked; separate-service validation evidence isolated");
Console.WriteLine("AUD-H5056-017 exact Table41 periods typed; Part2 'ab 2005' remains non-source-closed evidence");
Console.WriteLine("AUD-H5056-018 unsupported brine/DX families fail closed");
Console.WriteLine("AUD-H5056-016 exact-Bp alternative policy explicitly reconciled");
Console.WriteLine("PH50-H5056-002 Eq.(152)-(159) bivalent-parallel HGT allocation source-exact");
return 0;
