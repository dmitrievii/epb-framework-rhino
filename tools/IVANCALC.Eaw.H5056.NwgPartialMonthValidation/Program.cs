using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.52-phase3.16-nwg-partial-production";
const double identityTolerance = 1e-9;
const double displayTolerance = 0.011;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.16-h5056-nwg-partial");
var legacyCsv = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.Combine(root, "artifacts", "phase3.15-h5056-district-partial", "legacy-pre2025-pipe-row-replay.csv");
Directory.CreateDirectory(outDir);

var legacy = LoadLegacy(legacyCsv);
var corpusPath = Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json");
using var corpus = JsonDocument.Parse(File.ReadAllText(corpusPath));
var c = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("id").GetString() == "NWG-V2-A1-F1");
var fixture = c.GetProperty("fixtureId").GetString()!;
var hcase = c.GetProperty("b8110HeatingCaseNumber").GetInt32();
var preset = Enum.Parse<H5056HeatingDhwPreset>(c.GetProperty("preset").GetString()!);
var target = c.GetProperty("expectedMonthlyHEBKWh").EnumerateArray().Select(x => x.GetDouble()).ToArray();
if (preset != H5056HeatingDhwPreset.NwgDistrictHeating60_35) throw new InvalidOperationException("NWG case is not bound to the Table-42 district-heating preset.");

var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", fixture, $"heating-{hcase}.json")));
var zone = project.UseZones.Single();
var profile = new At2025UsageProfileService(new At2025ClimateDataRepository()).Resolve(zone.UsageProfileId);
var request = new EawCalculationRequest(project, ClimateBasis.Reference,
    Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
    EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
    Array.Empty<EawLightingSystemDefinition>(),
    new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.16 NWG theta_ed/theta_gr and partial-month") },
    EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
var calc = new At2025EawCalculationOrchestrator().Calculate(request);
var z = calc.H5056HeatingDhw?.Zones.Single() ?? throw new InvalidOperationException("NWG H5056 result missing.");
var pre = calc.H5056HeatingDhw.PreBalance.Zones.Single();
var b = calc.MonthlyDemand?.Zones.Single() ?? throw new InvalidOperationException("NWG monthly demand missing.");
var dist = z.HeatingDistribution ?? throw new InvalidOperationException("NWG distribution diagnostics missing.");
var period = z.HeatingPeriod ?? throw new InvalidOperationException("NWG period diagnostics missing.");
var final = z.FinalBalance ?? throw new InvalidOperationException("NWG final-balance diagnostics missing.");
var aux = z.AuxiliaryEnergy ?? throw new InvalidOperationException("NWG auxiliary diagnostics missing.");
var gen = z.HeatingGeneration ?? throw new InvalidOperationException("NWG generation diagnostics missing.");
var row = H5056HeatingDistributionCatalog.Resolve(preset);
var lt = calc.Transmission!.Zones.Single().TotalTransmissionConductanceHeatingWattsPerKelvin;
var lv = calc.Ventilation!.Zones.Single().TotalConductanceHeating;

if (dist.InterpretationProfile != H5056HeatingCircuitInterpretationProfiles.NwgEq5Eq6ThetaEdPrintedAsThetaGrSemantic)
    throw new InvalidOperationException($"Unexpected NWG interpretation profile: {dist.InterpretationProfile}");

var rows = new List<Row>();
var maxIdentifierDelta = 0.0;
var maxEq5Delta = 0.0;
var maxCurrentReplayDelta = 0.0;
var maxLegacyReplayDelta = 0.0;
var maxSemanticRenameHebDelta = 0.0;
var partialCells = 0;
var noCommonAlternativeCells = 0;

for (var i = 0; i < 12; i++)
{
    var m = dist.Months[i];
    var p = period.Months[i];
    var binding = m.HeatingBoundaryIdentifier ?? throw new InvalidOperationException($"M{i+1}: identifier diagnostics missing.");
    if (binding.Binding != H5056HeatingBoundaryIdentifierBinding.Eq6PrintedThetaEdSemanticallyThetaGr ||
        binding.PrintedEquationSymbol != "theta_ed" || binding.SemanticSymbol != "theta_gr")
        throw new InvalidOperationException($"M{i+1}: incorrect identifier binding.");
    maxIdentifierDelta = Math.Max(maxIdentifierDelta, Math.Abs(binding.IdentityDeltaKelvin));

    var thetaPrinted = m.HeatingLimitTemperatureCelsius ?? throw new InvalidOperationException($"M{i+1}: Eq.(6) temperature missing.");
    var thetaSemantic = binding.SemanticHeatingBoundaryTemperatureCelsius;
    var phiPrinted = H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(thetaPrinted, m.MonthlyOutdoorTemperatureCelsius, m.NormalOutdoorTemperatureCelsius);
    var phiSemantic = H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(thetaSemantic, m.MonthlyOutdoorTemperatureCelsius, m.NormalOutdoorTemperatureCelsius);
    maxEq5Delta = Math.Max(maxEq5Delta, Math.Abs(phiPrinted - (m.HeatingCircuitLoad ?? double.NaN)));

    var productionDist = CalculateDistribution(phiPrinted, 0.20, i);
    var semanticDist = CalculateDistribution(phiSemantic, 0.20, i);
    var legacyDist = CalculateDistribution(phiPrinted, 0.24, i);
    var productionReplay = ReplayHeb(i, productionDist);
    var semanticReplay = ReplayHeb(i, semanticDist);
    var legacyHeatingReplay = ReplayHeb(i, legacyDist);
    maxCurrentReplayDelta = Math.Max(maxCurrentReplayDelta, Math.Abs(productionReplay.Heb - z.HeatingEnergyDemandKilowattHours[i]));
    maxSemanticRenameHebDelta = Math.Max(maxSemanticRenameHebDelta, Math.Abs(semanticReplay.Heb - productionReplay.Heb));
    var expectedLegacy = legacy[("NWG-V2-A1-F1", i + 1)];
    Replay LegacyAdjusted(Replay alternativeHeatingReplay) => alternativeHeatingReplay with
    {
        Heb = expectedLegacy.Actual + alternativeHeatingReplay.Heb - legacyHeatingReplay.Heb
    };
    var legacyReplay = LegacyAdjusted(legacyHeatingReplay);
    maxLegacyReplayDelta = Math.Max(maxLegacyReplayDelta, Math.Abs(legacyReplay.Heb - expectedLegacy.Actual));

    var phiDivFh = m.HeatingPeriodFraction > 1e-12 ? phiPrinted / m.HeatingPeriodFraction : double.NaN;
    var divFh = double.IsFinite(phiDivFh) ? LegacyAdjusted(ReplayHeb(i, CalculateDistribution(phiDivFh, 0.24, i))) : Replay.NaN;

    var daily = p.DailyMeanOutdoorTemperatureCelsius?.Where(double.IsFinite).ToArray() ?? Array.Empty<double>();
    var heatingDaysByBoundary = daily.Where(x => x < thetaSemantic).ToArray();
    var heatingDayMean = heatingDaysByBoundary.Length > 0 ? heatingDaysByBoundary.Average() : double.NaN;
    var phiHeatingDayMean = double.IsFinite(heatingDayMean)
        ? H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(thetaSemantic, heatingDayMean, m.NormalOutdoorTemperatureCelsius)
        : double.NaN;
    var heatingDayReplay = double.IsFinite(phiHeatingDayMean) ? LegacyAdjusted(ReplayHeb(i, CalculateDistribution(phiHeatingDayMean, 0.24, i))) : Replay.NaN;

    var designEnergy = (lt + lv[i]) * 1e-3 * (profile.HeatingSetpointCelsius - m.NormalOutdoorTemperatureCelsius) * 24.0 * m.CalendarDays;
    var phiDemand = designEnergy > 0.0 ? Math.Max(0.0, b.HeatingDemand[i] / designEnergy) : 0.0;
    var demandReplay = LegacyAdjusted(ReplayHeb(i, CalculateDistribution(phiDemand, 0.24, i)));

    var phiTarget = SolveTargetPhi(i, target[i], 0.24, expectedLegacy.Actual, legacyHeatingReplay.Heb);
    var targetReplay = double.IsFinite(phiTarget) ? LegacyAdjusted(ReplayHeb(i, CalculateDistribution(phiTarget, 0.24, i))) : Replay.NaN;
    var thetaTargetEffective = double.IsFinite(phiTarget)
        ? thetaSemantic - phiTarget * (thetaSemantic - m.NormalOutdoorTemperatureCelsius)
        : double.NaN;

    var partial = b.HeatingDemand[i] > 1e-12 && m.HeatingPeriodFraction < 1.0 - 1e-12;
    if (partial) partialCells++;
    var alternativeCloses = new[] { divFh.Residual(target[i]), heatingDayReplay.Residual(target[i]), demandReplay.Residual(target[i]) }
        .Any(x => double.IsFinite(x) && Math.Abs(x) <= displayTolerance);
    if (partial && !alternativeCloses) noCommonAlternativeCells++;

    var classification = b.HeatingDemand[i] <= 1e-12
        ? "ZERO_HEATING_PIPE_EDITION_DISCRIMINATOR"
        : partial
            ? "PARTIAL_MONTH_VALIDATION_GENERATOR_STATE_NOT_SOURCE_PRESCRIBED"
            : "ORDINARY_HEATING_MONTH_PIPE_EDITION_DISCRIMINATOR";

    rows.Add(new Row(i + 1, target[i], z.HeatingEnergyDemandKilowattHours[i], productionReplay.Heb, productionReplay.Residual(target[i]),
        legacyReplay.Heb, legacyReplay.Residual(target[i]), b.HeatingDemand[i], m.HeatingPeriodFraction, m.HeatingDays,
        m.MonthlyOutdoorTemperatureCelsius, thetaPrinted, thetaSemantic, binding.IdentityDeltaKelvin,
        phiPrinted, phiSemantic, productionDist.MeanTemperature, productionDist.TotalLoss, productionDist.ConditionedLoss,
        phiDivFh, divFh.Heb, divFh.Residual(target[i]), heatingDaysByBoundary.Length, heatingDayMean, phiHeatingDayMean,
        heatingDayReplay.Heb, heatingDayReplay.Residual(target[i]), phiDemand, demandReplay.Heb, demandReplay.Residual(target[i]),
        phiTarget, thetaTargetEffective, targetReplay.Heb, targetReplay.Residual(target[i]), classification));
}

var productionSource = File.ReadAllText(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5056_1", "H5056FullSystemCalculator.cs"));
var noTargetLookup = !productionSource.Contains("expectedMonthlyHEB", StringComparison.OrdinalIgnoreCase)
    && !productionSource.Contains("validation/H5056_2", StringComparison.OrdinalIgnoreCase);
var ordinaryLegacyMax = rows.Where(x => x.Classification == "ORDINARY_HEATING_MONTH_PIPE_EDITION_DISCRIMINATOR").Max(x => Math.Abs(x.Legacy024Residual));
var zeroLegacyMax = rows.Where(x => x.Classification == "ZERO_HEATING_PIPE_EDITION_DISCRIMINATOR").Max(x => Math.Abs(x.Legacy024Residual));
var partialLegacyMin = rows.Where(x => x.Classification.StartsWith("PARTIAL", StringComparison.Ordinal)).Min(x => Math.Abs(x.Legacy024Residual));
var referenceHeatingDayMeanUnavailable = rows.All(x => !double.IsFinite(x.HeatingDayMeanThetaE));
var formalPass = rows.Count == 12 && partialCells == 2 && maxIdentifierDelta <= identityTolerance && maxEq5Delta <= identityTolerance
    && maxCurrentReplayDelta <= 1e-7 && maxLegacyReplayDelta <= 1e-7 && maxSemanticRenameHebDelta <= identityTolerance
    && ordinaryLegacyMax < 5.0 && zeroLegacyMax < 2.0 && partialLegacyMin > 1000.0 && noCommonAlternativeCells == 2
    && referenceHeatingDayMeanUnavailable && noTargetLookup;

var report = new
{
    schemaVersion = "AT2025-H5056-Phase3.16-v1",
    release,
    formalPass,
    normativeBasis = "H 5056-1:2025 Table 1 and section 5.3 Eq.(2)-(6), Eq.(59)-(70), Eq.(121); H 5056-2:2025 section 6 Table 42 and Table 44; B 8110-5:2025 office usage profile.",
    productionInterpretation = dist.InterpretationProfile,
    sourceFinding = "Table 1 assigns Heizgrenztemperatur to theta_gr and defines theta_ed as outdoor temperature. Section 5.3 prose and Eq.(5)/(6) nevertheless print theta_ed for the calculated heating-boundary quantity. Production retains the Eq.(6) numerical result and exposes theta_ed->theta_gr as an explicit zero-delta identifier binding.",
    conclusion = "The theta_ed/theta_gr conflict is an internal symbol collision, not a second numeric input. Renaming Eq.(6) theta_ed to semantic theta_gr changes no monthly result. The 0.24 validation-only pipe replay closes ordinary and zero-heating months, but not April/October. Division by fH and demand-derived loading do not close those cells. A heating-day mean cannot be source-closed for the reference-climate validation case because the required Annex-C amplitude inputs are not supplied and H 5056-1 prescribes no substitute.",
    claimBoundary = "PASS closes the NWG Eq.(5)/(6) identifier binding, Eq.(2)-(6) arithmetic and source-visible partial-month diagnosis. It does not promote validation-target-implied loads to production. April/October remain a validation-generator/source-gap residual, separate from the proven pre-2025 0.24 pipe-row snapshot.",
    summary = new
    {
        nwgCases = "1/1",
        monthlyCells = "12/12",
        partialCells,
        maxIdentifierIdentityDeltaKelvin = maxIdentifierDelta,
        maxEq5IdentityDelta = maxEq5Delta,
        maxCurrentFullHebReplayDeltaKWh = maxCurrentReplayDelta,
        maxLegacy024ReplayDeltaKWh = maxLegacyReplayDelta,
        maxSemanticRenameHebDeltaKWh = maxSemanticRenameHebDelta,
        ordinaryHeatingLegacy024MaxResidualKWh = ordinaryLegacyMax,
        zeroHeatingLegacy024MaxResidualKWh = zeroLegacyMax,
        partialLegacy024MinResidualKWh = partialLegacyMin,
        partialCellsWithoutCommonAlternativeClosure = noCommonAlternativeCells,
        referenceHeatingDayMeanUnavailable,
        strictHebAccepted = rows.All(x => Math.Abs(x.ProductionResidual) <= displayTolerance),
        validationTargetLookupInProduction = !noTargetLookup
    },
    rows
};
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
File.WriteAllText(Path.Combine(outDir, "h5056-nwg-partial-validation.json"), JsonSerializer.Serialize(report, jsonOptions) + Environment.NewLine, new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir, "h5056-nwg-partial-monthly.csv"), rows);
WriteMarkdown(Path.Combine(outDir, "H5056_NWG_PARTIAL_MONTH_VALIDATION.md"), report, rows);
WriteIssueRegister(Path.Combine(outDir, "H5056_NWG_THETA_IDENTIFIER_SOURCE_ISSUE_REGISTER.md"), rows);
var marker = new
{
    schemaVersion = "1.0",
    phase = "Phase 3.16",
    release,
    status = formalPass ? "PASS" : "FAIL",
    gate = "H5056_NWG_EQ5_THETA_IDENTIFIER_AND_PARTIAL_MONTH",
    interpretationProfile = dist.InterpretationProfile,
    maxIdentifierDelta,
    maxEq5Delta,
    maxCurrentReplayDelta,
    maxLegacyReplayDelta,
    maxSemanticRenameHebDelta,
    partialCells,
    ordinaryLegacyMax,
    zeroLegacyMax,
    partialLegacyMin,
    noCommonAlternativeCells,
    referenceHeatingDayMeanUnavailable,
    noTargetLookup,
    claimBoundary = report.claimBoundary
};
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_16_H5056_NWG_PARTIAL_PASS.json"), JsonSerializer.Serialize(marker, jsonOptions) + Environment.NewLine, new UTF8Encoding(false));

Console.WriteLine($"NWG source route: 1/1 case; {rows.Count}/12 months");
Console.WriteLine($"theta_ed/theta_gr identifier identity max: {maxIdentifierDelta:R} K");
Console.WriteLine($"Eq.(5) identity max: {maxEq5Delta:R}");
Console.WriteLine($"Full HEB source replay max: {maxCurrentReplayDelta:R} kWh");
Console.WriteLine($"Legacy 0.24 replay identity max: {maxLegacyReplayDelta:R} kWh");
Console.WriteLine($"Semantic rename HEB delta max: {maxSemanticRenameHebDelta:R} kWh");
Console.WriteLine($"Legacy residual max ordinary/zero: {ordinaryLegacyMax:0.######}/{zeroLegacyMax:0.######} kWh");
Console.WriteLine($"Legacy residual min partial: {partialLegacyMin:0.######} kWh");
Console.WriteLine(formalPass ? "FORMAL PHASE3.16 H5056 NWG PARTIAL PASS" : "FORMAL PHASE3.16 H5056 NWG PARTIAL FAIL");
Environment.ExitCode = formalPass ? 0 : 1;

Distribution CalculateDistribution(double phi, double threeThirdsQ, int month)
{
    var bf = pre.ReferenceFloorAreaSquareMetres;
    var units = row.SystemUnitCount;
    var bfUnit = bf / units;
    var lDistribution = H5056HeatingDistributionCatalog.DefaultLengthMetres(bf, units, row.EmitterType, H5056PipeSection.Distribution, row.SharedTwoPipeDistribution);
    var lRiser = H5056HeatingDistributionCatalog.DefaultLengthMetres(bf, units, row.EmitterType, H5056PipeSection.Riser, row.SharedTwoPipeDistribution);
    var lBranch = H5056HeatingDistributionCatalog.DefaultLengthMetres(bf, units, row.EmitterType, H5056PipeSection.Branch, row.SharedTwoPipeDistribution);
    var dDistribution = H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(bfUnit, H5056PipeSection.Distribution);
    var dRiser = H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(bfUnit, H5056PipeSection.Riser);
    var dBranch = H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(bfUnit, H5056PipeSection.Branch);
    double Q(H5056PipeInsulationRatio ins, double d) => ins == H5056PipeInsulationRatio.ThreeThirds ? threeThirdsQ : H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(ins, d);
    var qDistribution = Q(row.DistributionInsulation, dDistribution);
    var qRiser = Q(row.RiserInsulation, dRiser);
    var qBranch = Q(row.BranchInsulation, dBranch);
    var fDistribution = H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution, row.DistributionInsulation, row.DistributionFittingsInsulated);
    var fRiser = H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Riser, row.RiserInsulation, row.RiserFittingsInsulated);
    var fBranch = H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Branch, row.BranchInsulation, row.BranchFittingsInsulated);
    var n = H5056HeatingDistributionCatalog.EmitterExponent(row.EmitterType);
    var flow = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(phi, n, row.DesignFlowTemperatureCelsius, profile.HeatingSetpointCelsius, profile.HeatingSetpointCelsius);
    var ret = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(phi, n, row.DesignReturnTemperatureCelsius, profile.HeatingSetpointCelsius, profile.HeatingSetpointCelsius);
    var mean = H5056NormativeEquationKernel.Eq2MeanHeatingCircuitTemperature(flow, ret);
    var thetaU = H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(calc.Climate!.MonthlyOutdoorTemperatureCelsius[month], profile.HeatingSetpointCelsius);
    var deltaBeh = H5056NormativeEquationKernel.Eq69HeatingTemperatureDifferenceConditioned(mean, profile.HeatingSetpointCelsius);
    var deltaU = H5056NormativeEquationKernel.Eq70HeatingTemperatureDifferenceUnconditioned(mean, thetaU);
    var qBeh = H5056NormativeEquationKernel.Eq67ConditionedHeatingPipeEquivalentPower(deltaBeh,
        row.DistributionLocation == H5056PipeLocation.Conditioned ? lDistribution : 0.0, qDistribution, fDistribution,
        row.RiserLocation == H5056PipeLocation.Conditioned ? lRiser : 0.0, qRiser, fRiser,
        lBranch, qBranch, fBranch);
    var qU = H5056NormativeEquationKernel.Eq68UnconditionedHeatingPipeEquivalentPower(deltaU,
        row.DistributionLocation == H5056PipeLocation.Unconditioned ? lDistribution : 0.0, qDistribution, fDistribution,
        row.RiserLocation == H5056PipeLocation.Unconditioned ? lRiser : 0.0, qRiser, fRiser);
    var dHeiz = dist.Months[month].HeatingDays;
    var conditionedLoss = H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(qBeh, 0.0, dHeiz, profile.DailyHeatingHours);
    var totalLoss = H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(qBeh, qU, dHeiz, profile.DailyHeatingHours);
    return new(phi, flow, ret, mean, totalLoss, conditionedLoss);
}

Replay ReplayHeb(int i, Distribution d)
{
    var hEmit = z.Ledger.HeatingEmissionLosses[i];
    var hStore = z.Ledger.HeatingStorageLosses[i];
    var fH = final.HeatingPeriodFractions[i];
    var qLossFH = Math.Max(0.0, b.HeatTransferHeating[i] * fH);
    var qGainFH = Math.Max(0.0, final.BaseBuildingGainsKilowattHours[i] * fH);
    var recoverableHeating = hEmit + d.ConditionedLoss + hStore;
    var gamma = H5056NormativeEquationKernel.Eq19HeatingGainLossRatio(qLossFH, qGainFH, recoverableHeating, z.RecoverableDhwLossesKilowattHours[i], 0.0, 0.0);
    var eta = double.IsPositiveInfinity(gamma) ? 0.0 : H5056NormativeEquationKernel.Eq17To18UtilizationFactor(gamma, Math.Max(1e-12, b.NumericalParameterHeating[i]));
    var requiredH = H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(qLossFH, hEmit, d.TotalLoss, hStore,
        z.Ledger.SolarThermalYieldHeating[i], z.Ledger.HeatPumpEnvironmentalYieldHeating[i], eta, qGainFH,
        recoverableHeating, z.RecoverableDhwLossesKilowattHours[i]);
    var generationH = 0.02 * requiredH;
    var generationIdentity = Math.Abs(generationH - (requiredH <= 0.0 ? 0.0 : generationH));
    var qHSystemLoss = hEmit + d.TotalLoss + hStore + generationH;
    var qhebH = H5056NormativeEquationKernel.Eq15MonthlyHeatingEnergyDemand(b.HeatTransferHeating[i], qHSystemLoss, 0.0,
        z.Ledger.SolarThermalYieldHeating[i], z.Ledger.HeatPumpEnvironmentalYieldHeating[i], eta,
        final.BaseBuildingGainsKilowattHours[i], recoverableHeating, z.RecoverableDhwLossesKilowattHours[i], 0.0, 0.0, fH);
    var currentRequiredH = gen.RequiredHeatingEnergy[i];
    var currentHydronic = aux.HeatingHydronicDistributionAuxiliary[i];
    var hydronicPerRequired = currentRequiredH > 1e-12 ? currentHydronic / currentRequiredH : 0.0;
    var fixedHeatingAux = z.Ledger.AuxiliaryEnergyHeating[i] - currentHydronic;
    var auxH = Math.Max(0.0, fixedHeatingAux + hydronicPerRequired * requiredH);
    var heb = H5056NormativeEquationKernel.Eq14MonthlyHeatingEnergyDemand(qhebH, final.DhwComponentKilowattHours[i], auxH + z.Ledger.AuxiliaryEnergyDhw[i]);
    return new(heb, qhebH, requiredH, eta, generationH, auxH, generationIdentity);
}

double SolveTargetPhi(int month, double targetHeb, double q3, double legacySnapshotActual, double printedLegacyHeatingReplayHeb)
{
    double F(double x) => legacySnapshotActual + ReplayHeb(month, CalculateDistribution(x, q3, month)).Heb - printedLegacyHeatingReplayHeb - targetHeb;
    var lo = 0.0; var hi = 2.0; var flo = F(lo); var fhi = F(hi);
    if (!double.IsFinite(flo) || !double.IsFinite(fhi) || flo * fhi > 0.0) return double.NaN;
    for (var k = 0; k < 100; k++)
    {
        var mid = 0.5 * (lo + hi); var fm = F(mid);
        if (Math.Abs(fm) < 1e-10) return mid;
        if (flo * fm <= 0.0) { hi = mid; fhi = fm; }
        else { lo = mid; flo = fm; }
    }
    return 0.5 * (lo + hi);
}

static Dictionary<(string Case, int Month), Legacy> LoadLegacy(string path)
{
    var lines = File.ReadAllLines(path);
    var h = ParseCsv(lines[0]).Select((x,i)=>(x,i)).ToDictionary(x=>x.x,x=>x.i,StringComparer.OrdinalIgnoreCase);
    var result = new Dictionary<(string,int),Legacy>();
    foreach (var line in lines.Skip(1).Where(x=>!string.IsNullOrWhiteSpace(x)))
    {
        var f = ParseCsv(line).ToArray();
        var id=f[h["Case"]]; if(id!="NWG-V2-A1-F1") continue;
        var m=int.Parse(f[h["Month"]],CultureInfo.InvariantCulture);
        result[(id,m)] = new(double.Parse(f[h["Actual"]],CultureInfo.InvariantCulture), double.Parse(f[h["Delta"]],CultureInfo.InvariantCulture));
    }
    if(result.Count!=12) throw new InvalidOperationException($"Legacy NWG replay has {result.Count}/12 rows.");
    return result;
}
static IEnumerable<string> ParseCsv(string line)
{
    var b=new StringBuilder(); var quoted=false;
    for(var i=0;i<line.Length;i++){var ch=line[i];if(ch=='\"'){if(quoted&&i+1<line.Length&&line[i+1]=='\"'){b.Append('\"');i++;}else quoted=!quoted;}else if(ch==','&&!quoted){yield return b.ToString();b.Clear();}else b.Append(ch);} yield return b.ToString();
}
static string C(double x)=>double.IsFinite(x)?x.ToString("R",CultureInfo.InvariantCulture):"";
static void WriteCsv(string path,IReadOnlyList<Row> rows)
{
    var props=typeof(Row).GetProperties(); using var w=new StreamWriter(path,false,new UTF8Encoding(false));
    w.WriteLine(string.Join(',',props.Select(x=>x.Name)));
    foreach(var r in rows) w.WriteLine(string.Join(',',props.Select(p=>p.GetValue(r) switch { double x=>C(x), _=>p.GetValue(r)?.ToString()??"" })));
}
static void WriteMarkdown(string path, object report, IReadOnlyList<Row> rows)
{
    var b=new StringBuilder("# H 5056 NWG Eq. (5), theta_ed/theta_gr and partial-month validation\n\n");
    b.AppendLine("## Source finding\n");
    b.AppendLine("H 5056-1 Table 1 assigns `theta_gr` to the heating-boundary temperature and defines `theta_ed` as outdoor temperature. Section 5.3 and Eq. (5)/(6) nevertheless print `theta_ed` for the calculated heating-boundary quantity. Phase 3.16 therefore records a typed `theta_ed -> theta_gr` semantic binding while retaining the Eq. (6) numerical result unchanged.\n");
    b.AppendLine("## Monthly discriminator\n");
    b.AppendLine("| M | Qh | fH | theta_e | theta_gr | phi Eq5 | prod residual | legacy 0.24 residual | phi/fH residual | heating-day-mean residual | demand residual | target-implied phi |");
    b.AppendLine("|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|");
    foreach(var x in rows) b.AppendLine($"| {x.Month} | {x.Qh:0.###} | {x.Fh:0.######} | {x.ThetaE:0.###} | {x.ThetaGrSemantic:0.###} | {x.PhiEq5:0.######} | {x.ProductionResidual:0.###} | {x.Legacy024Residual:0.###} | {(double.IsFinite(x.PhiDivFhResidual)?x.PhiDivFhResidual.ToString("0.###",CultureInfo.InvariantCulture):"—")} | {(double.IsFinite(x.HeatingDayMeanResidual)?x.HeatingDayMeanResidual.ToString("0.###",CultureInfo.InvariantCulture):"—")} | {x.DemandResidual:0.###} | {(double.IsFinite(x.TargetImpliedPhi)?x.TargetImpliedPhi.ToString("0.######",CultureInfo.InvariantCulture):"—")} |");
    b.AppendLine("\n## Decision\n");
    b.AppendLine("The identifier rename is exactly neutral. The legacy `0.24 W/(m·K)` row closes the ordinary and zero-heating months but leaves April and October with residuals above 1 MWh. `phi/fH` and demand-derived loading do not close both partial cells. A heating-day mean is not numerically evaluated because the reference-climate validation input does not contain the Annex-C amplitudes required to construct a source-closed daily series. Target-implied loads are reported only to demonstrate the hidden state required by the published vector; they are not production inputs.\n");
    b.AppendLine("## Claim boundary\n\nProduction remains on the 2025 `0.20 W/(m·K)` row and literal Eq. (5) calendar-month mean. April/October remain quarantined as a Part-2 validation-generator/source-gap residual.");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteIssueRegister(string path,IReadOnlyList<Row> rows)
{
    var partial=rows.Where(x=>x.Classification.StartsWith("PARTIAL",StringComparison.Ordinal)).ToArray();
    var b=new StringBuilder("# H 5056 NWG theta identifier source issue register\n\n");
    b.AppendLine("## H5056-SRC-2025-06 — theta_ed/theta_gr internal identifier collision\n");
    b.AppendLine("- Table 1: `theta_ed` = outdoor temperature; `theta_gr` = Heizgrenztemperatur.\n- Section 5.3 prose and Eq. (5)/(6): the calculated Heizgrenztemperatur is printed as `theta_ed`.\n- Resolution: retain the Eq. (6) numerical quantity and expose it as printed `theta_ed` / semantic `theta_gr` with zero identity delta.\n- Classification: `STANDARD_INTERNAL_SYMBOL_CONTRADICTION`; no numerical production override.\n");
    b.AppendLine("## H5056-SRC-2025-07 — NWG partial-month validation-generator state\n");
    foreach(var x in partial) b.AppendLine($"- Month {x.Month}: Qh={x.Qh:0.######} kWh, fH={x.Fh:0.######}, phiEq5={x.PhiEq5:0.######}, legacy-0.24 residual={x.Legacy024Residual:0.######} kWh, target-implied phi={x.TargetImpliedPhi:0.######}.");
    b.AppendLine("\nH 5056-1 contains no rule to substitute the target-implied load, divide Eq. (5) by `fH`, or replace the calendar-month mean by a selected heating-day mean. The published April/October vector therefore remains a validation-generator/source-gap residual.");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}

record Distribution(double Phi,double FlowTemperature,double ReturnTemperature,double MeanTemperature,double TotalLoss,double ConditionedLoss);
record Replay(double Heb,double HeatingComponent,double RequiredHeating,double UtilizationFactor,double GenerationLoss,double HeatingAuxiliary,double GenerationIdentityDelta)
{
    public static Replay NaN => new(double.NaN,double.NaN,double.NaN,double.NaN,double.NaN,double.NaN,double.NaN);
    public double Residual(double target)=>double.IsFinite(Heb)?Heb-target:double.NaN;
}
record Legacy(double Actual,double Delta);
record Row(int Month,double Target,double Production,double ProductionReplay,double ProductionResidual,double Legacy024,double Legacy024Residual,
    double Qh,double Fh,double DHeiz,double ThetaE,double ThetaEdPrinted,double ThetaGrSemantic,double ThetaIdentifierDelta,
    double PhiEq5,double PhiSemantic,double ProductionThetaMean,double ProductionQhWv,double ProductionRecoverableQhWv,
    double PhiDivFh,double PhiDivFhHeb,double PhiDivFhResidual,int HeatingDaysBelowThetaGr,double HeatingDayMeanThetaE,double HeatingDayMeanPhi,
    double HeatingDayMeanHeb,double HeatingDayMeanResidual,double DemandPhi,double DemandHeb,double DemandResidual,
    double TargetImpliedPhi,double TargetImpliedEffectiveThetaE,double TargetReplayHeb,double TargetReplayResidual,string Classification);
