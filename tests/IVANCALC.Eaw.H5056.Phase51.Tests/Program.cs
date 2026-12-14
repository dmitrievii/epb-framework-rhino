using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Contracts;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

var failures = new List<string>();
void Check(bool condition, string name, string detail = "")
{
    if (!condition) failures.Add($"FAIL {name}: {detail}");
}
void Throws<T>(Action action, string name) where T : Exception
{
    try { action(); failures.Add($"FAIL {name}: expected {typeof(T).Name}"); }
    catch (T) { }
    catch (Exception ex) { failures.Add($"FAIL {name}: expected {typeof(T).Name}, got {ex.GetType().Name}: {ex.Message}"); }
}

// W0/W1 fail-closed preset surface: generalized resolver is gone and only source-transcribed pre-balance routes execute.
var resolver = typeof(H5056HeatingDhwCatalog).GetMethod("ResolveForCalculation", BindingFlags.Public | BindingFlags.Static);
Check(resolver is null, "Generalized pre-balance resolver removed", resolver?.ToString() ?? "absent");
var compatibilityMethod = typeof(H5056HeatingDhwCalculator).GetMethod("CompleteUsefulDemandInterface", BindingFlags.Public | BindingFlags.Instance);
Check(compatibilityMethod is null, "Obsolete useful-demand compatibility API removed", compatibilityMethod?.ToString() ?? "absent");
var all = H5056HeatingDhwCatalog.All;
var executable = all.Where(x => x.Readiness.ExecutionAllowed).ToArray();
var blocked = all.Where(x => !x.Readiness.ExecutionAllowed).ToArray();
Check(all.Count == 22, "H5056 preset inventory", $"count={all.Count}");
Check(executable.Length == 14, "Current canonical pre-balance routes after Phase5.3/5.4 source blockers", $"count={executable.Length}");
Check(blocked.Length == 8, "Current fail-closed special/source-gap routes", $"count={blocked.Length}; {string.Join(',', blocked.Select(x => x.Preset))}");
var expectedBlocked = new HashSet<H5056HeatingDhwPreset>
{
    H5056HeatingDhwPreset.EfhSolarThermalWoodChip,
    H5056HeatingDhwPreset.EfhPvDirectElectric,
    H5056HeatingDhwPreset.EfhPvDirectElectricBattery,
    H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate,
    H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion,
    H5056HeatingDhwPreset.EfhHydrogenFuelCell,
    H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,
    H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,
};
Check(blocked.Select(x => x.Preset).ToHashSet().SetEquals(expectedBlocked), "Blocked preset identity", string.Join(',', blocked.Select(x => x.Preset)));
Check(all.All(x => x.Readiness.Level == H5056ClosureLevel.TypedContractComplete), "No preset promoted beyond typed-contract closure");
Check(all.All(x => !x.Readiness.NormativelyClosed), "No Phase5.1 preset normatively closed");

// Monotonic readiness semantics.
foreach (H5056ClosureLevel level in Enum.GetValues<H5056ClosureLevel>())
{
    var r = new H5056SourceReadiness(level, true, "phase51-test", Array.Empty<string>(), "test").Validate();
    Check(r.TypedContractComplete == (level >= H5056ClosureLevel.TypedContractComplete), $"Readiness typed monotonic {level}");
    Check(r.SourceInputsClosed == (level >= H5056ClosureLevel.SourceInputsClosed), $"Readiness source monotonic {level}");
    Check(r.EquationChainRecertified == (level >= H5056ClosureLevel.EquationChainRecertified), $"Readiness equation monotonic {level}");
    Check(r.Part2NumericallyAccepted == (level >= H5056ClosureLevel.Part2NumericallyAccepted), $"Readiness Part2 monotonic {level}");
}
var blockedExecution = new H5056SourceReadiness(H5056ClosureLevel.EquationChainRecertified, false, "phase51-test", new[] { "blocked" }, "test").Validate();
Check(!blockedExecution.NormativelyClosed, "ExecutionAllowed is independent and fail-closed");

// Canonical topology contracts needed by later numerical waves.
new H5056DwellingUnitContext(10).Validate();
new H5056DwellingUnitContext(null, true, 125.0).Validate();
Throws<ArgumentOutOfRangeException>(() => new H5056DwellingUnitContext(0).Validate(), "Dwelling count rejects zero");
new H5056StorageTopologyDescriptor(H5056StorageServiceRole.SpaceHeating, "BUFFER", 500.0, "CONDITIONED", "test").Validate();
Throws<ArgumentOutOfRangeException>(() => new H5056StorageTopologyDescriptor(H5056StorageServiceRole.SpaceHeating, "BUFFER", 0.0, "CONDITIONED", "test").Validate(), "Storage volume rejects zero");
Check(typeof(H5056HeatingDhwDefinition).GetProperty(nameof(H5056HeatingDhwDefinition.DwellingUnitContext)) is not null, "Definition carries dwelling context");
Check(typeof(H5056HeatingDhwDefinition).GetProperty(nameof(H5056HeatingDhwDefinition.StorageTopology)) is not null, "Definition carries storage topology");
Check(typeof(H5056HeatingDhwDefinition).GetProperty(nameof(H5056HeatingDhwDefinition.SurfaceHeatingEnvelopeAssociations)) is not null, "Definition carries Annex-A surface association");
Check(typeof(H5056HeatingDhwDefinition).GetProperty(nameof(H5056HeatingDhwDefinition.GeneratorClassification)) is not null, "Definition carries §18 generator classification");

// H 5056 §12 Eq.(197) three-part physical PV contract.
var partition = new H5056PhotovoltaicPeakPowerPartition(3.0, 2.0, 1.0).Validate();
Check(Math.Abs(partition.TotalPeakPowerKilowatts - 6.0) < 1e-12 && partition.HasSolargebot, "PV partition identity", $"total={partition.TotalPeakPowerKilowatts}");
Throws<ArgumentOutOfRangeException>(() => new H5056PhotovoltaicPeakPowerPartition(0, 0, 0).Validate(), "PV partition rejects all-zero");
Throws<ArgumentOutOfRangeException>(() => new H5056PhotovoltaicPeakPowerPartition(-1, 1, 1).Validate(), "PV partition rejects negative");
Check(typeof(H5056MonthlySystemLedger).GetProperty(nameof(H5056MonthlySystemLedger.PhotovoltaicAllocation)) is not null, "Monthly ledger carries typed PV allocation boundary");
Check(typeof(H5056SystemOverrides).GetProperty("PvPeakPowerKilowatts") is null, "Scalar PV peak-power override removed from canonical H5056 contract");

// H 5057 canonical constructor no longer preserves the superseded coarse humidifier parameter shape.
var rltConstructorNames = typeof(H5057RltDefinition).GetConstructors().Single().GetParameters().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
Check(rltConstructorNames.Contains("Humidifier") && !rltConstructorNames.Contains("HumidityRequirement") && !rltConstructorNames.Contains("HumidifierKind"),
    "Obsolete coarse H5057 humidifier constructor shape removed");

// H 5057 -> H 5056 transfer contract contains both QH,RLT,SO and Qcorr,h before Phase5.6 arithmetic repair.
Check(typeof(H5057CrossStandardTransfers).GetProperty(nameof(H5057CrossStandardTransfers.HeatingConditioningToH5056)) is not null, "Typed QH,RLT,SO transfer");
Check(typeof(H5057CrossStandardTransfers).GetProperty(nameof(H5057CrossStandardTransfers.AirHeatingDemandCorrectionToH5056)) is not null, "Typed Qcorr,h transfer");

// Tables 61/62 humidifier topology is representable without forcing all steam technologies to electricity.
Check(Enum.GetValues<H5057SteamHumidifierTechnology>().Length == 5, "Five Table62 steam technology classes");
foreach (var tech in Enum.GetValues<H5057SteamHumidifierTechnology>())
    new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance, SteamTechnology: tech).Validate();
new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance,
    H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled, 6.0).Validate();
Throws<ArgumentException>(() => new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance).Validate(), "Evaporative topology requires Table61 fields");
Throws<ArgumentException>(() => new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance).Validate(), "Steam topology requires Table62 technology");

// Fail-closed integration guards: zero-QSt evaporative must not bypass Eq.(258), and non-electric Table62 must not use the old global electric factor.
var zid = new ZoneId("PH51-Z1");
var vid = new VentilationId("PH51-V1");
var heatingFixture = HeatingFixture(zid);
var evap = new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance,
    H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled, 6.0,
    SourceInputsClosed: true).Validate();
var zeroHumRlt = RltFixture(zid, vid, MonthlyValues<EnergyKWh>.Zero);
var evapDef = new H5057RltDefinition(vid, H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling, "phase51-test", Humidifier: evap);
Throws<InvalidOperationException>(() => H5056RltCoupling.Apply(heatingFixture, zeroHumRlt, new[] { evapDef }), "Zero-QSt evaporative route fails closed");
var gasSteam = new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance,
    SteamTechnology: H5057SteamHumidifierTechnology.GasRawWaterCondensingBased, SourceInputsClosed: true).Validate();
var positiveHum = new MonthlyValues<EnergyKWh>(new[] { 10.0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
var gasRlt = RltFixture(zid, vid, positiveHum);
var gasDef = new H5057RltDefinition(vid, H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling, "phase51-test", Humidifier: gasSteam);
Throws<InvalidOperationException>(() => H5056RltCoupling.Apply(heatingFixture, gasRlt, new[] { gasDef }), "Non-electric Table62 route cannot fall back to electric 1.16");

// Grasshopper canonical surface changed directly; no legacy adapter.
var catalog = GrasshopperContractCatalog.LoadFrozenV1();
var validation = catalog.Validate();
Check(validation.IsValid, "Grasshopper contract validates", string.Join(" | ", validation.Issues.Select(x => x.Code + ":" + x.Message)));
Check(catalog.Components.Components.Count == 51 && catalog.Goo.GooTypes.Count == 43 && catalog.Enums.Enums.Count == 50,
    "Canonical GH counts", $"components={catalog.Components.Components.Count}, goo={catalog.Goo.GooTypes.Count}, enums={catalog.Enums.Enums.Count}");
Check(!catalog.CleanRuntimePolicy.LegacyComponentSupport && !catalog.CleanRuntimePolicy.MigrationAdapters && catalog.CleanRuntimePolicy.LegacyGuidReservationCount == 0,
    "No legacy runtime support");
var pv = catalog.Components.Components.Single(x => x.ContractId == "eaw.renewable.photovoltaic");
Check(pv.Inputs.Select(x => x.Name).SequenceEqual(new[] { "PV Surfaces", "Installation Type", "Solargebot Peak Power", "Compensation Peak Power", "Optimization Peak Power" }),
    "GH PV three-part contract", string.Join(',', pv.Inputs.Select(x => x.Name)));
var rlt = catalog.Components.Components.Single(x => x.ContractId == "eaw.system.advanced.rlt-unit");
Check(rlt.Inputs.Count == 14, "GH RLT humidifier contract input count", $"count={rlt.Inputs.Count}");
Check(rlt.Inputs.Skip(8).Select(x => x.Name).SequenceEqual(new[] { "Humidity Requirement", "Humidifier Kind", "Evaporative Type", "Evaporative Control", "Humidity Setpoint", "Steam Technology" }),
    "GH RLT canonical humidifier inputs", string.Join(',', rlt.Inputs.Skip(8).Select(x => x.Name)));
var emission = catalog.Components.Components.Single(x => x.ContractId == "eaw.system.advanced.heat-emission");
Check(emission.Inputs.Count == 6 && emission.Inputs[5].Name == "Heated Envelope Surfaces" && emission.Inputs[5].GooTypeId == "eaw.gh.opaque-surface",
    "GH Annex-A heated-surface association input", string.Join(',', emission.Inputs.Select(x => x.Name)));

// Coverage/release claims remain deliberately downgraded until numerical repair/re-certification.
Check(!H5056NormativeCoverage.IsExecutableSourceSurfaceClosed && !H5056NormativeCoverage.IsFullNormativeCoverage && !H5056NormativeCoverage.IsAuditedHeatingDhwReleaseProfileClosed,
    "Coverage claims fail closed");
Check(H5056NormativeCoverage.ImplementedCount == 4, "Current cumulative implemented/parametric coverage count", $"implemented={H5056NormativeCoverage.ImplementedCount}");
Check(!H5056ExecutionProfiles.ReleaseContract.AuditedHeatingDhwProfileClosed && !H5056ExecutionProfiles.ReleaseContract.FullH5056TechnologySurfaceClaimed,
    "Release contract does not overclaim H5056 closure");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 5.1 CANONICAL CONTRACT / FAIL-CLOSED TESTS FAILED: {failures.Count}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}

var root = FindRepositoryRoot();
var artifactDir = Path.Combine(root, "artifacts", "phase5.1-h5056-canonical-contracts-fail-closed");
Directory.CreateDirectory(artifactDir);
static string Csv(object? value)
{
    var text = value?.ToString() ?? "";
    return '"' + text.Replace("\"", "\"\"") + '"';
}
var presetCsv = new List<string>
{
    "preset,display_name,normative_source,generator,carrier,features,canonical_prebalance,execution_allowed,closure_level,normatively_closed,open_findings"
};
foreach (var item in all.OrderBy(x => x.Preset.ToString(), StringComparer.Ordinal))
{
    presetCsv.Add(string.Join(',', new[]
    {
        Csv(item.Preset), Csv(item.DisplayName), Csv(item.NormativeSource), Csv(item.GeneratorKind), Csv(item.EnergyCarrier), Csv(item.Features),
        Csv(H5056HeatingDhwCatalog.HasCanonicalPreBalanceRoute(item.Preset)), Csv(item.Readiness.ExecutionAllowed), Csv(item.Readiness.Level),
        Csv(item.Readiness.NormativelyClosed), Csv(string.Join(";", item.Readiness.OpenFindings))
    }));
}
File.WriteAllLines(Path.Combine(artifactDir, "H5056_PHASE5_1_FAIL_CLOSED_PRESET_MATRIX.csv"), presetCsv);
var contractRows = new[]
{
    new[] { "DwellingUnitContext", "Annex D actual/virtual dwelling count", "IMPLEMENTED_TYPED_CONTRACT", "5.2", "Arithmetic repair pending" },
    new[] { "StorageTopology", "Physical RH/DHW/combined storage identity", "IMPLEMENTED_TYPED_CONTRACT", "5.2", "Eq.71/Tables29-34 numerical repair pending" },
    new[] { "H5057_QH_RLT_SO", "Useful air-heating transfer H5057→H5056", "IMPLEMENTED_TYPED_TRANSFER", "5.6", "§11 arithmetic pending" },
    new[] { "H5057_Qcorr_h", "Air-heating correction transfer H5057→H5056", "IMPLEMENTED_TYPED_TRANSFER", "5.6", "Ambiguous sign/allocation remains blocked" },
    new[] { "PV_SolG_Komp_Opt", "Eq.197 PV peak-power partition", "IMPLEMENTED_TYPED_CONTRACT", "5.7", "Allocation/xmax/battery arithmetic pending" },
    new[] { "PV_AllocationLedger", "Monthly H5056→H5050 PV/electricity ledger boundary", "IMPLEMENTED_EMPTY_BOUNDARY", "5.7", "Numerical ledger materialization pending" },
    new[] { "Humidifier_Table61_62", "Evaporative/steam physical technology and carrier", "IMPLEMENTED_TYPED_CONTRACT", "5.6", "Full Eq.258-260 route pending; unsafe fallbacks blocked" },
    new[] { "AnnexA_SurfaceAssociation", "Surface-heating emitter→envelope-surface association", "IMPLEMENTED_TYPED_CONTRACT", "5.9", "Annex A arithmetic/integration pending" },
    new[] { "GeneratorClassification_Section18", "Fuel/type/year selector boundary", "IMPLEMENTED_TYPED_CONTRACT", "5.3/5.8/5.9", "§18 row-selection recertification pending" },
    new[] { "SourceReadiness", "Monotonic closure-state lattice", "IMPLEMENTED", "5.1", "No Phase5.1 route may exceed TypedContractComplete" },
    new[] { "NoLegacyCompatibilityAPI", "Remove obsolete CompleteUsefulDemandInterface binary/source compatibility method", "IMPLEMENTED", "5.1", "Current API only" },
    new[] { "NoScalarPvPeakPowerOverride", "Remove total-only PV override from H5056SystemOverrides", "IMPLEMENTED", "5.1", "§12 must consume typed SolG/Komp/Opt partition" },
};
var contractCsv = new List<string> { "contract_id,purpose,phase51_status,numerical_repair_phase,boundary" };
contractCsv.AddRange(contractRows.Select(row => string.Join(',', row.Select(Csv))));
File.WriteAllLines(Path.Combine(artifactDir, "H5056_PHASE5_1_CANONICAL_CONTRACT_MATRIX.csv"), contractCsv);
var marker = new
{
    release = "0.6.0-alpha.79-phase5.1-h5056-canonical-contracts-fail-closed",
    status = "PASS_CANONICAL_CONTRACTS_FAIL_CLOSED_FOUNDATION_NOT_NUMERICAL_RECERTIFICATION",
    presets = new { total = all.Count, canonicalPreBalance = executable.Length, blocked = blocked.Length, blockedIds = blocked.Select(x => x.Preset.ToString()).ToArray() },
    readiness = new { maximumPhase51Level = H5056ClosureLevel.TypedContractComplete.ToString(), normativelyClosedPresets = all.Count(x => x.Readiness.NormativelyClosed) },
    grasshopper = new { components = catalog.Components.Components.Count, goo = catalog.Goo.GooTypes.Count, enums = catalog.Enums.Enums.Count, legacy = false },
    canonicalContracts = new[] { "DwellingUnitContext", "StorageTopology", "H5057_QH_RLT_SO", "H5057_Qcorr_h", "PV_SolG_Komp_Opt", "PV_AllocationLedger", "Humidifier_Table61_62", "AnnexA_SurfaceAssociation", "GeneratorClassification_Section18", "NoLegacyCompatibilityAPI", "NoScalarPvPeakPowerOverride" },
    numericalEquationChanges = "NONE_BY_PHASE5_1_DESIGN",
    nextPhase = "5.2 — Base Chain, Storage & Distribution",
};
File.WriteAllText(Path.Combine(artifactDir, "FORMAL_PHASE5_1_FOUNDATION_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
Console.WriteLine("PHASE 5.1 CANONICAL CONTRACT / FAIL-CLOSED TESTS PASS");
Console.WriteLine($"Presets: {all.Count}; canonical pre-balance: {executable.Length}; blocked: {blocked.Length}; GH: {catalog.Components.Components.Count}/43/50");
return 0;

static H5056HeatingDhwResult HeatingFixture(ZoneId zoneId)
{
    var z = MonthlyValues<EnergyKWh>.Zero;
    var ledger = new H5056MonthlySystemLedger(z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z);
    var zone = new H5056ZoneHeatingDhwSystemResult(zoneId, H5056HeatingDhwPreset.NwgDistrictHeating60_35,
        z,z,z,z,z,ledger,true,false,"phase51 test")
    {
        Readiness = H5056SourceReadiness.BaseChainSourceCandidate(true, "phase51-test")
    };
    return new H5056HeatingDhwResult(new H5056DhwPreBalanceResult(Array.Empty<H5056ZonePreBalanceResult>(), Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),
        new[] { zone }, Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
}

static H5057RltResult RltFixture(ZoneId zoneId, VentilationId ventilationId, MonthlyValues<EnergyKWh> humidification)
{
    var a = MonthlyValues<AirChangeRatePerHour>.Zero;
    var e = MonthlyValues<EnergyKWh>.Zero;
    var zone = new H5057ZoneResult(zoneId, ventilationId, H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling,
        a,a,e,e,e,e,humidification,e,false,"phase51 test");
    return new H5057RltResult(new[] { zone }, Array.Empty<IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer>(),
        Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(), false, false);
}

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root not found.");
}
