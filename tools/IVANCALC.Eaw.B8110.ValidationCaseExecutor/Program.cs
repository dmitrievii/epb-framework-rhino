using System.Text.Json;
using IVANCALC.Eaw.B8110.ValidationCaseExecutor;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using Diagnostic = IVANCALC.Eaw.Core.Diagnostics.Diagnostic;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

try
{
    var manifestPath = Required("--execution-manifest");
    var policyPath = Required("--policy");
    var outputPath = Read("--output") ?? "b8110-6-2-candidate-results.json";
    var manifestDir = Path.GetDirectoryName(Path.GetFullPath(manifestPath))!;
    var rebuildExternalTransfers = HasFlag("--rebuild-external-transfers");
    var historicalNwgInsulation = HasFlag("--diagnostic-nwg-pre2025-insulation");
    var ref6mInsulation = HasFlag("--ref6m-nwg-insulation") ? Required("--ref6m-nwg-insulation") : null;
    if (ref6mInsulation is not null)
    {
        if (!rebuildExternalTransfers || historicalNwgInsulation)
            throw new ArgumentException("REF6M insulation requires raw replay and excludes the legacy diagnostic override.");
        Ref6mDhwInsulationAudit.Parse(ref6mInsulation);
    }
    if (historicalNwgInsulation && !rebuildExternalTransfers)
        throw new ArgumentException("Diagnostic NWG insulation requires --rebuild-external-transfers.");
    using var manifestDoc = JsonDocument.Parse(File.ReadAllText(manifestPath));
    using var policyDoc = JsonDocument.Parse(File.ReadAllText(policyPath));
    var policy = policyDoc.RootElement;
    var casesOut = new List<object>();
    var attemptedScenarioCount = 0;
    var scenarioFailureCount = 0;

    foreach (var c in manifestDoc.RootElement.GetProperty("cases").EnumerateArray())
    {
        var caseId = c.GetProperty("caseId").GetString()!;
        var heating = new List<object>();
        object? cooling = null;
        var external = new List<object>();
        var scenarioFailures = new List<object>();

        foreach (var scenario in c.GetProperty("scenarios").EnumerateArray())
        {
            attemptedScenarioCount++;
            var type = scenario.GetProperty("type").GetString()!;
            var scenarioId = scenario.TryGetProperty("scenarioId", out var sid) ? sid.GetString() : null;
            var caseNumber = scenario.TryGetProperty("caseNumber", out var cn) ? cn.GetInt32() : (int?)null;
            var basisText = scenario.GetProperty("climateBasis").GetString()!;
            var projectRel = scenario.GetProperty("projectFile").GetString()!;
            var projectPath = Path.GetFullPath(Path.Combine(manifestDir, projectRel));
            if (!File.Exists(projectPath))
            {
                Console.Error.WriteLine($"BLOCKED {caseId}: missing {projectPath}");
                return 30;
            }

            try
            {
                var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
                RawUpstreamReplay? rawUpstreamReplay = null;
                if (rebuildExternalTransfers)
                {
                    rawUpstreamReplay = RebuildExternalTransfersFromProduction(project, caseId, scenario, historicalNwgInsulation, ref6mInsulation);
                    project = rawUpstreamReplay.Project;
                }
                var basis = Enum.Parse<ClimateBasis>(basisText, true);
                var siteOverride = scenario.TryGetProperty("siteClimateOverrideId", out var overrideId)
                    ? ResolveSiteOverride(manifestDoc.RootElement, overrideId.GetString()!)
                    : null;
                var result = Execute(project, basis, policy, siteOverride, type, scenarioId, HasFlag("--ref6l-annex-a-probe"));

                if (type == "heating")
                {
                    heating.Add(new
                    {
                        caseNumber = caseNumber!.Value,
                        scenarioId,
                        monthlyHeatingDemandKWh = result.Monthly.HeatingDemand.ToArray(),
                        annualSpecificHeatingDemandKWhPerM2A = result.AnnualSpecificHeatingDemandKilowattHoursPerSquareMetre,
                        h5050ReferenceHeatingDemandKWhPerM2A = result.H5050ReferenceHeatingDemandKilowattHoursPerSquareMetre,
                        pipeline = result.PipelineSnapshot,
                        rawUpstreamReplay = rawUpstreamReplay?.Summary,
                    });
                }
                else if (type == "cooling")
                {
                    cooling = new
                    {
                        monthlyCoolingDemandKWh = result.Monthly.CoolingDemand.ToArray(),
                        annualSpecificCoolingDemandKWhPerM2A = result.AnnualSpecificCoolingDemandKilowattHoursPerSquareMetre,
                        pipeline = result.PipelineSnapshot,
                        rawUpstreamReplay = rawUpstreamReplay?.Summary,
                    };
                }
                else if (type == "externalCooling")
                {
                    external.Add(new
                    {
                        climateBasis = basis.ToString(),
                        monthlyExternalCoolingDemandKWh = result.External!.CoolingDemand.ToArray(),
                        annualSpecificExternalCoolingDemandKWhPerM3A = result.AnnualSpecificExternalCoolingDemandKilowattHoursPerCubicMetre!.Value,
                        pipeline = result.PipelineSnapshot,
                        rawUpstreamReplay = rawUpstreamReplay?.Summary,
                    });
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or JsonException)
            {
                scenarioFailureCount++;
                scenarioFailures.Add(new
                {
                    caseId,
                    type,
                    caseNumber,
                    scenarioId,
                    climateBasis = basisText,
                    projectFile = projectRel,
                    exceptionType = ex.GetType().Name,
                    message = ex.Message,
                });
                Console.Error.WriteLine($"SCENARIO FAIL {caseId} {type} {scenarioId ?? caseNumber?.ToString() ?? "-"} {basisText}: {ex.Message}");
            }
        }

        casesOut.Add(new
        {
            caseId,
            heatingCases = heating,
            coolingDemand = cooling,
            externalCoolingDemand = external.Count == 0 ? null : external,
            scenarioFailures = scenarioFailures.Count == 0 ? null : scenarioFailures,
        });
    }

    var choices = policy.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString() ?? x.Value.ToString(), StringComparer.Ordinal);
    var bundle = new
    {
        schemaVersion = "1.2.0",
        standard = "ÖNORM B 8110-6-2:2025-10",
        candidateId = Path.GetFileNameWithoutExtension(policyPath) + (rebuildExternalTransfers ? "-raw-upstream-replay" : string.Empty) + (historicalNwgInsulation ? "-diagnostic-nwg-pre2025-insulation" : string.Empty),
        diagnosticOnly = historicalNwgInsulation || ref6mInsulation is not null,
        ref6mInsulation,
        normativeAdmission = "NOT_EVALUATED_BY_EXECUTOR",
        generatedBy = "IVANCALC.Eaw.B8110.ValidationCaseExecutor",
        policySet = choices,
        externalTransferMode = ref6mInsulation is not null ? "ref6m-explicit-insulation-candidate" : historicalNwgInsulation ? "diagnostic-nwg-pre2025-insulation" : rebuildExternalTransfers ? "production-recomputed-from-raw-project" : "materialized-fixture-transfer",
        attemptedScenarioCount,
        scenarioFailureCount,
        cases = casesOut,
    };
    outputPath = Path.GetFullPath(outputPath);
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    File.WriteAllText(outputPath, JsonSerializer.Serialize(bundle, new JsonSerializerOptions
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    }) + Environment.NewLine);
    Console.WriteLine($"Generated {outputPath}");
    Console.WriteLine($"Scenario execution: attempted={attemptedScenarioCount}; failed={scenarioFailureCount}; completed={attemptedScenarioCount - scenarioFailureCount}");
    return scenarioFailureCount == 0 ? 0 : 31;
}
catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine("ERROR: " + ex.Message);
    return 2;
}

static ScenarioExecutionResult Execute(EawProject project, ClimateBasis basis, JsonElement p, SiteClimateOverride? siteOverride, string scenarioType, string? scenarioId, bool annexAProbe)
{
    var physicalProject = project;
    var isReferenceHeatingState = string.Equals(scenarioType, "heating", StringComparison.Ordinal) &&
                                  (string.Equals(scenarioId, "Qh_ref_RK", StringComparison.Ordinal) ||
                                   string.Equals(scenarioId, "Qh_ref_SK_REF6L_diagnostic", StringComparison.Ordinal));
    var referenceView = isReferenceHeatingState
        ? H5050ReferenceDemandConventions.CreateReferenceDemandView(physicalProject)
        : null;
    if (referenceView is not null)
        project = referenceView.CalculationProject;

    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    if (!prepared.IsReadyForCalculation)
        throw new InvalidOperationException("Prepared project failed strict validation: " + FormatDiagnostics(prepared.Validation.Diagnostics));

    var repo = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repo);

    var geometryCalc = new B8110GeometryCalculator().Calculate(prepared);
    var geometry = RequireResult(geometryCalc.Result, geometryCalc.Diagnostics, "Geometry");

    var trMethod = ReadPolicy(p, "transmission.thermalBridgeMethod", "ExplicitValues");
    var trOptions = TransmissionCalculationOptions.SimplifiedExplicit with
    {
        ThermalBridgeMethod = Enum.Parse<IVANCALC.Eaw.Core.Calculation.Transmission.ThermalBridgeCalculationMethod>(trMethod, true),
    };
    var transmissionCalc = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry, trOptions);
    var transmission = RequireResult(transmissionCalc.Result, transmissionCalc.Diagnostics, "Transmission");

    var timePolicy = Enum.Parse<MonthlyTimeBasisPolicy>(ReadPolicy(p, "ANOM-010.t", "CalendarMonthHours"), true);
    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();
    var climate = basis == ClimateBasis.Site && siteOverride is not null
        ? ValidationSiteClimateResolver.Resolve(repo, siteOverride.ElevationMetres, siteOverride.ClimateRegionCode, siteOverride.NormalOutdoorTemperatureCelsius, surfaces)
        : new At2025ClimateService(repo).Resolve(new ClimateServiceRequest(
            basis,
            basis == ClimateBasis.Site ? project.Location.CadastralCommunityNumber : null,
            basis == ClimateBasis.Site ? project.Location.ElevationMetres : null,
            surfaces));

    var ventilationCalc = new B8110VentilationConductanceCalculator(profiles).Calculate(
        prepared, geometry, new VentilationCalculationOptions(monthlyTimeBasisPolicy: timePolicy));
    var ventilation = RequireResult(ventilationCalc.Result, ventilationCalc.Diagnostics, "Ventilation");
    if (isReferenceHeatingState)
        ventilation = H5050ReferenceVentilationCalculator.Resolve(
            ventilation, physicalProject, profiles, project.RegulatoryContext.BuildingCategory);

    var eq48 = Enum.Parse<IVANCALC.Eaw.Core.Calculation.HeatLosses.HeatingTransmissionBranchPolicy>(ReadPolicy(p, "ANOM-001.eq48", "SignedEquationAllMonths"), true);
    var lossesCalc = new B8110MonthlyHeatLossCalculator(profiles).Calculate(
        prepared, climate, transmission, ventilation,
        new IVANCALC.Eaw.Core.Calculation.HeatLosses.MonthlyHeatLossCalculationOptions(eq48, true, timePolicy));
    var losses = RequireResult(lossesCalc.Result, lossesCalc.Diagnostics, "Heat loss");

    var internalCalc = new B8110InternalHeatGainCalculator(profiles).Calculate(
        prepared, null,
        new InternalHeatGainCalculationOptions(
            Enum.Parse<LightingRoomLoadFactorPolicy>(ReadPolicy(p, "ANOM-008.muL", "PrintedDenominator"), true),
            true, true, timePolicy));
    var internalGains = RequireResult(internalCalc.Result, internalCalc.Diagnostics, "Internal gains");

    var solarCalc = new B8110SolarHeatGainCalculator().Calculate(prepared, climate);
    var solar = RequireResult(solarCalc.Result, solarCalc.Diagnostics, "Solar gains");

    var eq62 = Enum.Parse<HeatingTransmissionGainPolicy>(ReadPolicy(p, "ANOM-001.eq62", "PrintedSignedEquationTerm"), true);
    var totalCalc = new B8110TotalHeatGainCalculator(profiles).Calculate(
        prepared, climate, transmission, internalGains, solar,
        new TotalHeatGainCalculationOptions(eq62, InternalGainScenarioBasis.ScenarioAdjusted, true));
    var total = RequireResult(totalCalc.Result, totalCalc.Diagnostics, "Total gains");

    var storageCalc = new B8110ThermalStorageCalculator().Calculate(prepared, transmission, ventilation);
    var storage = RequireResult(storageCalc.Result, storageCalc.Diagnostics, "Thermal storage");

    var cooling = Enum.Parse<CoolingDemandBalancePolicy>(ReadPolicy(p, "ANOM-009.cooling", "Iso52016Reconciled"), true);
    var eq95 = Enum.Parse<Equation95ZeroPolicy>(ReadPolicy(p, "ANOM-005.eq95", "RejectUndefined"), true);
    var monthlyCalc = new B8110MonthlyDemandCalculator().Calculate(
        prepared, losses, total, storage,
        new MonthlyDemandCalculationOptions(cooling, eq95, true, 1e-12));
    var monthly = RequireResult(monthlyCalc.Result, monthlyCalc.Diagnostics, "Monthly demand");

    var hwb = monthly.AnnualHeatingDemandKilowattHours / geometry.ConditionedGrossFloorAreaSquareMetres;
    var h5050ReferenceHwb = isReferenceHeatingState && referenceView?.IsNwgResidentialAnalogue == true
        ? hwb * referenceView.ComputedReferenceHeatingDemandHeightFactor
        : hwb;
    var kb = monthly.AnnualCoolingDemandKilowattHours / geometry.ConditionedGrossFloorAreaSquareMetres;

    IVANCALC.Eaw.Core.Calculation.Indicators.ExternalCoolingDemandResult? external = null;
    double? kbStar = null;
    if (string.Equals(scenarioType, "externalCooling", StringComparison.Ordinal))
    {
        var externalCalc = new B8110ExternalCoolingDemandCalculator(profiles).Calculate(
            prepared, climate, geometry, transmission, solar,
            new IVANCALC.Eaw.Core.Calculation.Indicators.ExternalCoolingDemandCalculationOptions(
                cooling, eq95, true, 1e-12,
                IVANCALC.Eaw.Core.Calculation.Indicators.ExternalCoolingScenarioDefinition.Normative,
                false, timePolicy));
        external = RequireResult(externalCalc.Result, externalCalc.Diagnostics, "External cooling");
        kbStar = external.AnnualCoolingDemandKilowattHours / geometry.ConditionedGrossVolumeCubicMetres;
    }

    // An explicitly requested synthetic counterfactual, never fed back into a demand result.
    object? annexAReceipt = annexAProbe && scenarioType == "heating" ? Ref6lAnnexAAudit.Probe(losses, transmission, climate) : null;
    var pipeline = new
    {
        annexAReceipt,
        h5050State = new
        {
            scenarioId,
            isReferenceHeatingState,
            physicalBuildingCategory = physicalProject.RegulatoryContext.BuildingCategory.ToString(),
            calculationBuildingCategory = project.RegulatoryContext.BuildingCategory.ToString(),
            referenceUsageProfile = referenceView?.ReferenceUsageProfileId?.Value,
            referenceHeatingShadingFactor = referenceView?.ReferenceHeatingShadingFactor,
            rawHwbKWhPerM2A = hwb,
            h5050NormalizedReferenceHwbKWhPerM2A = h5050ReferenceHwb,
            computedReferenceHeightFactor = referenceView?.ComputedReferenceHeatingDemandHeightFactor ?? 1.0,
            allowableBenchmarkHeightFactor = referenceView?.AllowableBenchmarkHeightFactor ?? 1.0,
            interpretationId = referenceView?.InterpretationId,
        },
        geometry = new
        {
            bgfM2 = geometry.ConditionedGrossFloorAreaSquareMetres,
            volumeM3 = geometry.ConditionedGrossVolumeCubicMetres,
            envelopeAreaM2 = geometry.ResolvedThermalEnvelopeAreaSquareMetres,
            referenceFloorAreaM2 = geometry.ReferenceFloorAreaSquareMetres,
            characteristicLengthM = geometry.CharacteristicLengthMetres,
        },
        transmission = new
        {
            totalHeatingWPerK = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
            totalCoolingWPerK = transmission.TotalTransmissionConductanceCoolingWattsPerKelvin,
            baseHeatingWPerK = transmission.BaseEnvelopeConductanceHeatingWattsPerKelvin,
            baseCoolingWPerK = transmission.BaseEnvelopeConductanceCoolingWattsPerKelvin,
            bridgesHeatingWPerK = transmission.ThermalBridgeConductanceHeatingWattsPerKelvin,
            bridgesCoolingWPerK = transmission.ThermalBridgeConductanceCoolingWattsPerKelvin,
            meanUHeatingWPerM2K = transmission.MeanThermalTransmittanceHeatingWattsPerSquareMetreKelvin,
            meanUCoolingWPerM2K = transmission.MeanThermalTransmittanceCoolingWattsPerSquareMetreKelvin,
        },
        ventilation = new
        {
            effectiveAirVolumeM3 = ventilation.EffectiveAirVolumeCubicMetres,
            conductanceHeatingWPerK = ventilation.TotalConductanceHeating.ToArray(),
            conductanceCoolingWPerK = ventilation.TotalConductanceCooling.ToArray(),
        },
        heatLoss = new
        {
            monthHours = losses.MonthDurationHours.ToArray(),
            transmissionHeatingKWh = losses.TransmissionHeatTransferHeating.ToArray(),
            ventilationHeatingKWh = losses.VentilationHeatTransferHeating.ToArray(),
            totalHeatingKWh = losses.TotalHeatTransferHeating.ToArray(),
            transmissionCoolingKWh = losses.TransmissionHeatTransferCooling.ToArray(),
            ventilationCoolingKWh = losses.VentilationHeatTransferCooling.ToArray(),
            totalCoolingKWh = losses.TotalHeatTransferCooling.ToArray(),
        },
        internalGains = new
        {
            baseHeatingKWh = internalGains.OccupancyEquipmentAndBaseGainsHeating.ToArray(),
            baseCoolingKWh = internalGains.OccupancyEquipmentAndBaseGainsCooling.ToArray(),
            lightingHeatingKWh = internalGains.LightingGainsHeating.ToArray(),
            lightingCoolingKWh = internalGains.LightingGainsCooling.ToArray(),
            normativeHeatingKWh = internalGains.NormativeInternalGainsHeating.ToArray(),
            normativeCoolingKWh = internalGains.NormativeInternalGainsCooling.ToArray(),
            adjustedHeatingKWh = internalGains.AdjustedInternalGainsHeating.ToArray(),
            adjustedCoolingKWh = internalGains.AdjustedInternalGainsCooling.ToArray(),
            recoverableDhwKWh = internalGains.RecoverableDomesticHotWaterGains.ToArray(),
        },
        solar = new
        {
            permanentShadingMethod = solar.PermanentShadingFactorMethod.ToString(),
            transparentHeatingKWh = solar.TransparentSolarGainsHeating.ToArray(),
            transparentCoolingKWh = solar.TransparentSolarGainsCooling.ToArray(),
            opaqueCoolingKWh = solar.OpaqueSolarGainsCooling.ToArray(),
            totalHeatingKWh = solar.TotalSolarGainsHeating.ToArray(),
            totalCoolingKWh = solar.TotalSolarGainsCooling.ToArray(),
            preparedWindowFactors = project.TransparentElements.Select(x => new
            {
                elementId = x.Id.Value,
                fsHeating = x.Shading.FixedShadingFactorHeating,
                fsCooling = x.Shading.FixedShadingFactorCooling,
            }).ToArray(),
        },
        totalGains = new
        {
            internalHeatingKWh = total.InternalGainsHeating.ToArray(),
            solarHeatingKWh = total.SolarGainsHeating.ToArray(),
            eq62SignedTransmissionKWh = total.Equation62SignedTransmissionTerm.ToArray(),
            appliedTransmissionGainHeatingKWh = total.AppliedTransmissionGainHeating.ToArray(),
            totalHeatingKWh = total.TotalGainsHeating.ToArray(),
            totalCoolingKWh = total.TotalGainsCooling.ToArray(),
        },
        storage = new
        {
            effectiveHeatCapacityWhPerK = storage.EffectiveHeatCapacityWattHoursPerKelvin,
            tauHeatingHours = storage.AggregateTimeConstantHeatingHours.ToArray(),
            tauCoolingHours = storage.AggregateTimeConstantCoolingHours.ToArray(),
        },
        demand = new
        {
            heatingKWh = monthly.HeatingDemand.ToArray(),
            coolingKWh = monthly.CoolingDemand.ToArray(),
            annualHeatingKWh = monthly.AnnualHeatingDemandKilowattHours,
            annualCoolingKWh = monthly.AnnualCoolingDemandKilowattHours,
            zones = monthly.Zones.Select(z => new
            {
                zoneId = z.ZoneId.Value,
                gammaHeating = z.GainLossRatioHeating.ToArray(),
                numericalParameterHeating = z.NumericalParameterHeating.ToArray(),
                etaHeating = z.UtilizationFactorHeating.ToArray(),
                heatingBranch = z.HeatingBranchByMonth,
            }).ToArray(),
        },
    };

    return new ScenarioExecutionResult(monthly, external, hwb, h5050ReferenceHwb, kb, kbStar, pipeline);
}

static T RequireResult<T>(T? result, IReadOnlyList<Diagnostic> diagnostics, string stage) where T : class
{
    if (result is not null) return result;
    throw new InvalidOperationException(stage + " failed: " + FormatDiagnostics(diagnostics));
}

static string FormatDiagnostics(IEnumerable<Diagnostic> diagnostics)
{
    var text = string.Join(" | ", diagnostics.Select(x => x.Code + ":" + x.Message));
    return string.IsNullOrWhiteSpace(text) ? "no diagnostics returned" : text;
}

static string ReadPolicy(JsonElement root, string key, string fallback) =>
    root.TryGetProperty(key, out var x) ? x.GetString() ?? fallback : fallback;

string Required(string n) => Read(n) ?? throw new ArgumentException(n + " is required.");
string? Read(string n)
{
    var i = Array.FindIndex(args, x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase));
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
bool HasFlag(string n) => args.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase));

static SiteClimateOverride? ResolveSiteOverride(JsonElement manifestRoot, string id)
{
    if (!manifestRoot.TryGetProperty("siteClimateOverrides", out var overrides)) return null;
    foreach (var item in overrides.EnumerateArray())
        if (string.Equals(item.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            return new SiteClimateOverride(
                item.GetProperty("climateRegionCode").GetString()!,
                item.GetProperty("elevationMetres").GetDouble(),
                item.GetProperty("normalOutdoorTemperatureCelsius").GetDouble());
    throw new InvalidOperationException($"Unknown site climate override '{id}'.");
}


static RawUpstreamReplay RebuildExternalTransfersFromProduction(EawProject materializedProject, string caseId, JsonElement scenario, bool historicalNwgInsulation, string? ref6mInsulation)
{
    var rawProject = materializedProject with { ExternalBalanceTransfers = ExternalBalanceTransfers.Empty };
    var required = scenario.TryGetProperty("requiredExternalTransfers", out var transfers)
        ? transfers.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(x => x.Length > 0).ToHashSet(StringComparer.Ordinal)
        : new HashSet<string>(StringComparer.Ordinal);
    if (required.Count == 0)
        return new RawUpstreamReplay(rawProject, new { required = Array.Empty<string>(), mode = "raw-no-external-transfer-required" });

    var repo = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repo);
    var zone = rawProject.UseZones.Single();
    var h5056 = MonthlyValues<EnergyKWh>.Zero;
    var h5059 = MonthlyValues<EnergyKWh>.Zero;
    object? h5056Summary = null;
    object? h5059Summary = null;

    if (required.Contains("H5056_QTW_beh"))
    {
        var preset = caseId.Contains("_EFH_", StringComparison.Ordinal)
            ? H5056HeatingDhwPreset.EfhPelletLowTemperature70_55
            : caseId.Contains("_MFH_", StringComparison.Ordinal)
                ? H5056HeatingDhwPreset.MfhPelletCondensing70_55
                : caseId.Contains("_NWG_", StringComparison.Ordinal)
                    ? H5056HeatingDhwPreset.NwgDistrictHeating60_35
                    : throw new InvalidOperationException($"No raw H5056 Ausstattung-1 selector for B8110 case '{caseId}'.");
        var definition = new H5056HeatingDhwDefinition(zone.Id, preset, "B8110-6-2 raw production replay");
        var diagnosticOverrideApplied = historicalNwgInsulation && preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35;
        if (diagnosticOverrideApplied)
        {
            const string note = "Diagnostic only: H5056-1 Table 10 equal-diameter pre-2025 row; Table 42 does not declare installation era";
            var row = H5056DhwLossCatalog.Resolve(preset) with
            {
                DistributionInsulation = H5056PipeInsulationRatio.EqualDiameterPre2025,
                RiserInsulation = H5056PipeInsulationRatio.EqualDiameterPre2025,
                Source = note, SourceTranscribed = false
            };
            definition = definition with { DhwTopology = new H5056DhwPhysicalTopology(row,
                H5056DhwGeneratorConnection.SharedHeatingGenerator, "NWG_DIAGNOSTIC_ONLY", note) };
        }
        if (ref6mInsulation is not null && preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35)
            definition = Ref6mDhwInsulationAudit.Apply(definition, ref6mInsulation);
        var pre = new H5056HeatingDhwCalculator().CalculatePreBalance(rawProject, new[] { definition }, profiles);
        if (!pre.IsCalculated || pre.Zones.Count != 1)
            throw new InvalidOperationException("Raw production H5056 pre-balance failed: " + string.Join(" | ", pre.Diagnostics.Select(x => x.Code + ":" + x.Message)));
        var z = pre.Zones.Single();
        h5056 = z.RecoverableDhwLossesKilowattHours;
        h5056Summary = new
        {
            preset = preset.ToString(),
            annualUsefulDhwKWh = z.AnnualUsefulDhwHeatDemandKilowattHours,
            annualRecoverableDhwLossesKWh = z.AnnualRecoverableDhwLossesKilowattHours,
            monthlyRecoverableDhwLossesKWh = h5056.ToArray(),
            source = z.SourceId,
            diagnosticOverrideApplied = diagnosticOverrideApplied || (ref6mInsulation is not null && preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35),
            insulationAuthority = preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35 ? "HOLD_TABLE42_3_3_ERA_UNDECLARED" : null,
            ref6mInsulation = preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35 ? ref6mInsulation : null,
            recoverableBreakdown = z.RecoverableDhwBreakdown,
            monthlyUsefulDhwKWh = z.UsefulDhwHeatDemandKilowattHours.ToArray(),
            grossFloorAreaM2 = z.GrossFloorAreaSquareMetres,
            referenceFloorAreaM2 = z.ReferenceFloorAreaSquareMetres,
        };
    }

    if (required.Contains("H5059_lighting"))
    {
        if (!caseId.Contains("_NWG_", StringComparison.Ordinal))
            throw new InvalidOperationException($"H5059 raw transfer requested for non-NWG case '{caseId}'.");
        H5059LightingDefinition definition;
        if (caseId.EndsWith("_NWG_V1", StringComparison.Ordinal))
        {
            definition = new H5059LightingDefinition(
                zone.Id, H5059LightingMethod.Benchmark, 1.0,
                H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified,
                H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable,
                false, null, null, "B8110-6-2 raw H5059 Table-7 benchmark replay");
        }
        else
        {
            definition = new H5059LightingDefinition(
                zone.Id, H5059LightingMethod.FastTrack, 1.0,
                H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified,
                H5059OccupancyControl.AutoOnDimmed, H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,
                true, null, null, "B8110-6-2 raw H5059-2 variant-2 replay");
        }
        var result = new H5059LightingCalculator().Calculate(rawProject, new[] { definition }, profiles);
        if (!result.IsCalculated || result.Zones.Count != 1)
            throw new InvalidOperationException("Raw production H5059 lighting failed: " + string.Join(" | ", result.Diagnostics.Select(x => x.Code + ":" + x.Message)));
        var z = result.Zones.Single();
        h5059 = z.MonthlyLightingEnergyKilowattHours;
        h5059Summary = new
        {
            method = definition.Method.ToString(),
            annualSpecificLightingKWhPerM2A = z.BelEbKilowattHoursPerSquareMetreYear,
            annualLightingKWh = z.AnnualLightingEnergyKilowattHours,
            monthlyLightingHeatGainsCoolingCaseKWh = h5059.ToArray(),
            source = definition.SourceId,
        };
    }

    var embedded = materializedProject.ExternalBalanceTransfers.ZoneTransfers.SingleOrDefault(x => x.ZoneId == zone.Id);
    var h5056Embedded = embedded?.RecoverableDomesticHotWaterLosses ?? MonthlyValues<EnergyKWh>.Zero;
    var h5059Embedded = embedded?.LightingHeatGains ?? MonthlyValues<EnergyKWh>.Zero;
    var rebuilt = new ExternalBalanceTransfers(new[]
    {
        new ZoneExternalBalanceTransfer(zone.Id, h5056, h5059, "RAW_PRODUCTION_H5056_H5059_REPLAY")
    });
    var summary = new
    {
        required = required.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        h5056 = h5056Summary,
        h5059 = h5059Summary,
        comparisonToPreviouslyMaterializedFixtureTransfer = new
        {
            h5056AnnualRawKWh = h5056.AnnualSum,
            h5056AnnualEmbeddedKWh = h5056Embedded.AnnualSum,
            h5056AnnualDeltaKWh = h5056.AnnualSum - h5056Embedded.AnnualSum,
            h5056MaxMonthlyAbsDeltaKWh = h5056.ToArray().Zip(h5056Embedded.ToArray()).Max(x => Math.Abs(x.First - x.Second)),
            h5059AnnualRawKWh = h5059.AnnualSum,
            h5059AnnualEmbeddedKWh = h5059Embedded.AnnualSum,
            h5059AnnualDeltaKWh = h5059.AnnualSum - h5059Embedded.AnnualSum,
            h5059MaxMonthlyAbsDeltaKWh = h5059.ToArray().Zip(h5059Embedded.ToArray()).Max(x => Math.Abs(x.First - x.Second)),
        },
    };
    return new RawUpstreamReplay(rawProject with { ExternalBalanceTransfers = rebuilt }, summary);
}

sealed record RawUpstreamReplay(EawProject Project, object Summary);

sealed record SiteClimateOverride(string ClimateRegionCode, double ElevationMetres, double NormalOutdoorTemperatureCelsius);

sealed record ScenarioExecutionResult(
    MonthlyDemandResult Monthly,
    IVANCALC.Eaw.Core.Calculation.Indicators.ExternalCoolingDemandResult? External,
    double AnnualSpecificHeatingDemandKilowattHoursPerSquareMetre,
    double H5050ReferenceHeatingDemandKilowattHoursPerSquareMetre,
    double AnnualSpecificCoolingDemandKilowattHoursPerSquareMetre,
    double? AnnualSpecificExternalCoolingDemandKilowattHoursPerCubicMetre,
    object PipelineSnapshot);
