using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Grasshopper.Kernel;

static void Fail(string message)
{
    Console.Error.WriteLine("MONOLITHIC GHA TEST FAIL: " + message);
    Environment.Exit(1);
}

// E5A HF1: Roslyn versions disagree on the CompilerGeneratedAttribute of this
// C# collection-expression lowering helper. No other type may be normalized.
static bool MatchesD9CompiledCensus(string[] rawNames, int assemblyCount, bool helperShapeValid,
    int expectedAssemblyCount, int expectedRawCount, string expectedRawHash)
{
    const string helper = "<>z__ReadOnlySingleElementList`1";
    const string normalizedHash = "c39a7f3211230568e942e3b6b3bd30adbd6e4e51d2d7bc749cc37a60c835d25b";
    if (!helperShapeValid || expectedAssemblyCount != 5585 || assemblyCount != expectedAssemblyCount || expectedRawCount != 3084 ||
        expectedRawHash != "7aa5115526b0a8b66d35bcf6ee093052c874b8689e92952a032ab75fd6aa62ae") return false;
    if (rawNames.Length != 3084 && rawNames.Length != 3083) return false;
    if (rawNames.Count(x => x == helper) != rawNames.Length - 3083) return false;
    var normalized = rawNames.Where(x => x != helper).OrderBy(x => x, StringComparer.Ordinal).ToArray();
    if (normalized.Length != 3083 || normalized.Distinct(StringComparer.Ordinal).Count() != normalized.Length) return false;
    var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", normalized)))).ToLowerInvariant();
    return actual == normalizedHash;
}

static string FindRepositoryRoot()
{
    var current = new DirectoryInfo(Environment.CurrentDirectory);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "Directory.Build.props")) &&
            Directory.Exists(Path.Combine(current.FullName, "src", "IVANCALC.Eaw.Grasshopper")))
        {
            return current.FullName;
        }
        current = current.Parent;
    }
    throw new InvalidOperationException("Repository root not found from current directory.");
}

static string FindStubMonolith(string root)
{
    var bin = Path.Combine(root, "src", "IVANCALC.Eaw.Grasshopper", "bin");
    var candidates = Directory.Exists(bin)
        ? Directory.GetFiles(bin, "IVANCALC.Eaw.Grasshopper.dll", SearchOption.AllDirectories)
            .Where(path => path.Contains($"{Path.DirectorySeparatorChar}net8.0{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToArray()
        : [];
    if (candidates.Length == 0) throw new FileNotFoundException("Monolithic stub GHA surrogate was not found under the Grasshopper bin directory.");
    return candidates[0];
}

static Assembly LoadAssembly(string path) => AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(path));

static void VerifyShape(Assembly assembly)
{
    var forbidden = assembly.GetReferencedAssemblies()
        .Where(x => (x.Name ?? string.Empty).StartsWith("IVANCALC.Eaw.", StringComparison.Ordinal) &&
                    !string.Equals(x.Name, "IVANCALC.Eaw.Grasshopper.ApiStubs", StringComparison.Ordinal))
        .Select(x => x.FullName)
        .ToArray();
    if (forbidden.Length != 0) Fail("external IVANCALC assembly references remain: " + string.Join("; ", forbidden));

    var resources = assembly.GetManifestResourceNames();
    foreach (var suffix in new[]
    {
        "normative-package-manifest.json",
        "equation-specification.json",
        "component.json",
        "goo.json",
        "enums.json",
        "serialization.json",
        "clean-policy.json"
    })
    {
        if (!resources.Any(x => x.EndsWith(suffix, StringComparison.Ordinal))) Fail("required embedded resource missing: " + suffix);
    }
}

if (args.Length < 1) Fail("mode is required: --shape-only <gha>, --cold-load [stub-monolith], --publish <built-gha> <dist-gha>, or --finalize <gha>");

if (string.Equals(args[0], "--publish", StringComparison.Ordinal))
{
    if (args.Length < 3) Fail("--publish requires source and destination GHA paths");
    var source = Path.GetFullPath(args[1]);
    var destination = Path.GetFullPath(args[2]);
    if (!File.Exists(source)) Fail("built GHA not found: " + source);
    var sourceInfo = new FileInfo(source);
    if (sourceInfo.Length <= 0) Fail("built GHA is empty: " + source);
    if (!string.Equals(Path.GetExtension(destination), ".gha", StringComparison.OrdinalIgnoreCase) || Directory.Exists(destination))
        Fail("distribution destination must be a .gha FILE, not a folder: " + destination);
    var destinationDirectory = Path.GetDirectoryName(destination);
    if (string.IsNullOrWhiteSpace(destinationDirectory)) Fail("distribution parent directory is empty: " + destination);
    try
    {
        Directory.CreateDirectory(destinationDirectory!);
        File.Copy(source, destination, overwrite: true);
    }
    catch (IOException ex) { Fail("cannot publish GHA: " + ex.Message); }
    catch (UnauthorizedAccessException ex) { Fail("cannot publish GHA: " + ex.Message); }
    if (!File.Exists(destination)) Fail("distribution GHA was not published: " + destination);
    var destinationInfo = new FileInfo(destination);
    if (destinationInfo.Length != sourceInfo.Length) Fail("published GHA size differs from built GHA");
    Console.WriteLine("MONOLITHIC GHA PUBLISH PASS");
    Console.WriteLine("Bytes: " + destinationInfo.Length);
    Console.WriteLine("Distribution GHA: " + destination);
    return;
}

if (string.Equals(args[0], "--finalize", StringComparison.Ordinal))
{
    if (args.Length < 2) Fail("--finalize requires a GHA path");
    var path = Path.GetFullPath(args[1]);
    if (!string.Equals(Path.GetExtension(path), ".gha", StringComparison.OrdinalIgnoreCase) || Directory.Exists(path))
        Fail("checksum target must be a .gha FILE, not a folder: " + path);
    if (!File.Exists(path)) Fail("GHA not found: " + path);
    var info = new FileInfo(path);
    if (info.Length <= 0) Fail("distribution GHA is empty: " + path);
    string hash;
    using (var stream = File.OpenRead(path))
    {
        hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    var sidecar = path + ".sha256";
    File.WriteAllBytes(sidecar, Encoding.ASCII.GetBytes(hash + Environment.NewLine));
    if (!File.Exists(sidecar)) Fail("SHA-256 sidecar was not written: " + sidecar);
    Console.WriteLine("MONOLITHIC GHA DISTRIBUTION FINALIZE PASS");
    Console.WriteLine("Bytes: " + info.Length);
    Console.WriteLine("GHA SHA-256: " + hash);
    Console.WriteLine("SHA-256 sidecar: " + sidecar);
    return;
}

if (string.Equals(args[0], "--shape-only", StringComparison.Ordinal))
{
    if (args.Length < 2) Fail("--shape-only requires a GHA path");
    var path = Path.GetFullPath(args[1]);
    if (!File.Exists(path)) Fail("GHA not found: " + path);
    var assembly = LoadAssembly(path);
    VerifyShape(assembly);
    Console.WriteLine("MONOLITHIC GHA SHAPE PASS");
    Console.WriteLine("Assembly: " + assembly.FullName);
    Console.WriteLine("External IVANCALC assembly references: 0");
    Console.WriteLine("Embedded resources: " + assembly.GetManifestResourceNames().Length);
    return;
}

if (string.Equals(args[0], "--cold-load", StringComparison.Ordinal))
{
    _ = typeof(GH_Component).Assembly;
    var root = FindRepositoryRoot();
    var path = args.Length >= 2 ? Path.GetFullPath(args[1]) : FindStubMonolith(root);
    if (!File.Exists(path)) Fail("stub monolith not found: " + path);
    var assembly = LoadAssembly(path);
    VerifyShape(assembly);

    Type[] types;
    try { types = assembly.GetTypes(); }
    catch (ReflectionTypeLoadException ex)
    {
        Fail("GetTypes failed: " + string.Join(" | ", ex.LoaderExceptions.Where(x => x is not null).Select(x => x!.Message).Distinct()));
        return;
    }

    var componentTypes = types
        .Where(x => !x.IsAbstract && typeof(GH_Component).IsAssignableFrom(x))
        .Select(x => x.FullName ?? x.Name)
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
    var componentCount = componentTypes.Length;
    Console.WriteLine("Assembly types discovered: " + types.Length);
    if (string.Equals(Environment.GetEnvironmentVariable("EAW_DUMP_COMPONENTS"), "1", StringComparison.Ordinal))
    {
        foreach (var componentType in componentTypes) Console.WriteLine("COMPONENT " + componentType);
    }

    // The cumulative Grasshopper assembly intentionally retains hidden compatibility components
    // so legacy .gh documents keep their frozen GUIDs. Every remediation stage owns a checked-in
    // exact concrete-component census; use the newest available cumulative census rather than a
    // stale magic count.
    var requiredPhase7Components = new[]
    {
        "IVANCALC.Eaw.Grasshopper.Components.ExternalClimateComponent",
        "IVANCALC.Eaw.Grasshopper.Components.OccupancyProfileComponent",
        "IVANCALC.Eaw.Grasshopper.Components.IndoorConditionsComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ThermalBridgeModelComponent",
        "IVANCALC.Eaw.Grasshopper.Components.GroundModelComponent",
        "IVANCALC.Eaw.Grasshopper.Components.WeatherDataComponent",
        "IVANCALC.Eaw.Grasshopper.Components.DynamicConstructionComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EpbThermalBalanceComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ThermalBalanceResultsComponent",
        "IVANCALC.Eaw.Grasshopper.Components.AdaptiveEnvelopeStatesComponent",
        "IVANCALC.Eaw.Grasshopper.Components.AdaptiveEnvelopeControlComponent",
        "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlSettingsComponent",
        "IVANCALC.Eaw.Grasshopper.Components.DetailedAdaptiveEnvelopeStateComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ActivelyVentilatedFacadeStateComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ActivelyVentilatedFacadeControlComponent",
        "IVANCALC.Eaw.Grasshopper.Components.AdaptiveProductStatesComponent",
        "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlSignalsComponent",
        "IVANCALC.Eaw.Grasshopper.Components.AdaptiveEnvelopeAutoControlComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ClimateComponent",
        "IVANCALC.Eaw.Grasshopper.Components.UseContextComponent",
        "IVANCALC.Eaw.Grasshopper.Components.SoilComponent",
        "IVANCALC.Eaw.Grasshopper.Components.GroundEdgeInsulationComponent",
        "IVANCALC.Eaw.Grasshopper.Components.GroundOverrideComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ConstructionAssignmentComponent",
        "IVANCALC.Eaw.Grasshopper.Components.GroundAuditComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EnergyViewSettingsComponent",
        "IVANCALC.Eaw.Grasshopper.Components.ResolvedEpbModelComponent",
        "IVANCALC.Eaw.Grasshopper.Components.HourlySystemContextComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EawSolarGeometryExchangeComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EawSolarIrradiationComponent",
        "IVANCALC.Eaw.Grasshopper.Components.BuildingUseTemplateComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EawHourlyTraceSettingsComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EawHourlyTraceReaderComponent",
        "IVANCALC.Eaw.Grasshopper.Components.EawHourlyTraceExportComponent"
    };
    foreach (var expectedType in requiredPhase7Components)
    {
        if (!types.Any(x => string.Equals(x.FullName, expectedType, StringComparison.Ordinal)))
            Fail("required Phase 7 GH component missing: " + expectedType);
    }

    // Newest immutable release census first. Historical Repair18 expectations remain intact.
    var en16798StageJ1Census = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_j1_pressure_iso_calculate_partial_monolithic_snapshot.json");
    // Performance P3 is a new monthly M2 research path. Never rewrite the frozen J6 census.
    var performanceP4Census = Path.Combine(root, "specification", "phase7_23", "performance_p4_thermal_matrix_monolithic_snapshot.json");
    var performanceP3Census = Path.Combine(root, "specification", "phase7_23", "performance_p3_sia_canonical_monthly_monolithic_snapshot.json");
    var en16798StageJ6Census = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_j6_native_cooling_humidification_latent_partial_monolithic_snapshot.json");
    var en16798StageJ4Census = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_j4_unified_ventilation_national_posting_monolithic_snapshot.json");
    var en16798StageJ3Census = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_j3_atomic_h5050_device_posting_partial_monolithic_snapshot.json");
    var en16798StageJ2Census = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_j2_annual_device_reconciliation_monolithic_snapshot.json");
    var en16798StageJCensus = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_j_air_network_native_validation_monolithic_snapshot.json");
    var en16798StageICensus = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_i_co2_causal_dispatch_monolithic_snapshot.json");
    var en16798StageHCensus = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_h_native_ahu_control_monolithic_snapshot.json");
    var en16798StageGCensus = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_g_shared_ahu_monolithic_snapshot.json");
    var en16798StageFCensus = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_f_ahu_state_chain_monolithic_snapshot.json");
    var en16798StageECensus = Path.Combine(root, "specification", "phase7_23", "en16798_5_1_stage_e_native_ahu_energy_monolithic_snapshot.json");
    var en16798StageCCensus = Path.Combine(root, "specification", "phase7_23", "en16798_7_stage_c_physical_iso_coupling_monolithic_snapshot.json");
    var en16798StageBCensus = Path.Combine(root, "specification", "phase7_23", "en16798_7_stage_b_sdk8_numeric_qualification_monolithic_snapshot.json");
    var phase72R14Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r14_native_direct_generation_partial_monolithic_component_snapshot.json");
    var phase72R13Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r13_native_hvac_graph_partial_monolithic_component_snapshot.json");
    var phase72R12Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r12_production_heating_circuit_partial_monolithic_component_snapshot.json");
    var phase72R11Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r11_coupled_hourly_iteration_partial_monolithic_component_snapshot.json");
    var phase72R10Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r10_post_pump_iso_feedback_partial_monolithic_component_snapshot.json");
    var phase72R9Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r9_native_circuit_feedback_partial_monolithic_component_snapshot.json");
    var phase72R8Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r8_native_hourly_hydraulic_solver_partial_monolithic_component_snapshot.json");
    var phase72R7Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r7_native_hourly_hydraulic_partial_monolithic_component_snapshot.json");
    var phase72R6Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r6_native_pump_source_partial_monolithic_component_snapshot.json");
    var phase72R5Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r5_complete_electrical_device_ownership_monolithic_component_snapshot.json");
    var phase72R4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r4_shared_pump_identity_auxiliary_ownership_monolithic_component_snapshot.json");
    var phase72R3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r3_clause_distribution_pump_migration_monolithic_component_snapshot.json");
    var phase72R2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r2_effective_equation_native_migration_monolithic_component_snapshot.json");
    var phase72R1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72r1_unified_complementary_ledger_monolithic_component_snapshot.json");
    var phase72Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage72_shared_thermal_service_profiles_monolithic_component_snapshot.json");
    var phase71Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage71_en15316_3_cross_zone_closure_monolithic_component_snapshot.json");
    var phase7Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage7_integrated_physical_closure_monolithic_component_snapshot.json");
    var phase6G3R1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_10_stage6g3r1_hourly_electrical_dispatch_monolithic_component_snapshot.json");
    var phase6G3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_10_stage6g3_unified_electrical_bus_monolithic_component_snapshot.json");
    var phase6G2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_10_stage6g2_numerical_wind_monolithic_component_snapshot.json");
    var phase6G1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_10_stage6g1_frozen_wind_monolithic_component_snapshot.json");
    var phase6F4R3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f4r3_native_h5056_h5050_monolithic_component_snapshot.json");
    var phase6F4R2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f4r2_native_source_atomic_monolithic_component_snapshot.json");
    var phase6F4R1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f4r1_shared_storage_native_replay_monolithic_component_snapshot.json");
    var phase6F4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f4_partial_physical_ownership_monolithic_component_snapshot.json");
    var phase6F3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f3_hourly_energy_ownership_monolithic_component_snapshot.json");
    var phase6F2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f2_numerical_python_parity_monolithic_component_snapshot.json");
    var phase6F1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_8_stage6f1_frozen_air_radiant_local_monolithic_component_snapshot.json");
    var phase6E5Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_5_stage6e5_cooling_physical_hold_monolithic_component_snapshot.json");
    var phase6E5R1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_5_stage6e5r1_approved_cooling_monolithic_component_snapshot.json");
    var phase6E1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_5_stage6e1_frozen_district_monolithic_component_snapshot.json");
    var phase6D3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_4_stage6d3_storage_h505x_monolithic_component_snapshot.json");
    var phase6D2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_4_stage6d2_numerical_chp_monolithic_component_snapshot.json");
    var phase6D1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_4_stage6d1_frozen_chp_monolithic_component_snapshot.json");
    var phase6C9Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_5_stage6c9_shared_plant_atomic_monolithic_component_snapshot.json");
    var phase6C8Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_5_stage6c8_atomic_h5056_h5050_monolithic_component_snapshot.json");
    var phase6C7Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_5_stage6c7_unified_storage_physical_ledger_monolithic_component_snapshot.json");
    var phase6C6Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_5_stage6c6_multisource_stratified_monolithic_component_snapshot.json");
    var phase6C5FinalCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_3_stage6c5_1_physical_finalization_monolithic_component_snapshot.json");
    var phase6C5Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_3_stage6c5_hourly_storage_coupling_monolithic_component_snapshot.json");
    var phase6C4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_3_stage6c4_native_posting_monolithic_component_snapshot.json");
    var phase6C3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_3_stage6c3_unified_renewable_monolithic_component_snapshot.json");
    var phase6C2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_3_stage6c2_numerical_monolithic_component_snapshot.json");
    var phaseP2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_performance_p2_en15316_4_3_stage6c1_monolithic_component_snapshot.json");
    var phasePerformanceP1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage6b6_performance_p1_monolithic_component_snapshot.json");
    var phaseEn42Stage6B6Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_4_2_stage6b6_epw_rose_monolithic_component_snapshot.json");
    var phaseEn2Stage4CCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_2_stage4c_hourly_cooling_monolithic_component_snapshot.json");
    var phaseEn2Stage4B4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_2_stage4b4_large_room_independent_validation_monolithic_component_snapshot.json");
    var phaseEn2Stage4B3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_2_stage4b3_remaining_categories_auxiliary_results_monolithic_component_snapshot.json");
    var phaseEn2Stage4B2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_2_stage4b2_annex_b_native_monthly_monolithic_component_snapshot.json");
    var phaseEn2Stage4B1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_2_stage4b1_monthly_heating_monolithic_component_snapshot.json");
    var phaseEn2Stage4ACensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_2_stage4a_normative_frozen_emission_monolithic_component_snapshot.json");
    var phaseC4Stage3CCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_1_stage3c_integrated_conservation_monolithic_component_snapshot.json");
    var phaseC4Stage3B1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_1_stage3b1_storage_distribution_emission_monolithic_component_snapshot.json");
    var phaseC4Stage3BCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_1_stage3b_hourly_physical_coupling_monolithic_component_snapshot.json");
    var phaseC4Stage3ACensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_1_stage3a_frozen_emission_monolithic_component_snapshot.json");
    var phaseC4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_1_stage2_c4_physical_monolithic_component_snapshot.json");
    var phaseEn1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_en15316_1_initial_integration_monolithic_component_snapshot.json");
    var phase72312Repair9_5Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair9_5_dhw_authoring_occupancy_monolithic_component_snapshot.json");
    var phase72312Repair9_4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair9_4_tank_in_tank_monolithic_component_snapshot.json");
    var phase72312Repair9_3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair9_3_finite_exchanger_monolithic_component_snapshot.json");
    var phase72312Repair9_2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair9_2_storage_calculate_zone_manager_monolithic_component_snapshot.json");
    var phase72312Repair9PhysicsCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair9_physics_core_research_monolithic_component_snapshot.json");
    var phase72312Repair8Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair8_zone_manager_heating_pipe_ui_monolithic_component_snapshot.json");
    var phase72312Repair7CircuitCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair7_hourly_heating_circuit_postsolve_monolithic_component_snapshot.json");
    var phase72312Repair6ProjectionCensus = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair6_hourly_generation_calculate_projection_monolithic_component_snapshot.json");
    var phase72312Repair5Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair5_universal_generation_monolithic_component_snapshot.json");
    var phase72312Repair4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair4_early_static_bivalent_monolithic_component_snapshot.json");
    var phase72312Repair3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair3_complete_static_system_resolution_monolithic_component_snapshot.json");
    var phase72312Repair11Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair11_unified_systems_parameters_monolithic_component_snapshot.json");
    var phase72312Repair10Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair10_complete_dhw_authoring_monolithic_component_snapshot.json");
    var phase72312Repair9Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair9_dhw_joint_hp_monolithic_component_snapshot.json");
    var phase72312Repair6Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_repair6_reference_equipment_monolithic_component_snapshot.json");
    var phase72312StageERc1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_12_stage_e_rc1_palette_coldload_monolithic_component_snapshot.json");
    var phase72311Repair18Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair18_sia_climate_ventilation_results_ui_monolithic_component_snapshot.json");
    var phase72311Repair17Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair17_full_profile_workspace_epw_at_monthly_monolithic_component_snapshot.json");
    var phase72311Repair16Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair16_canonical_profile_solar_protection_monolithic_component_snapshot.json");
    var phase72311Repair14Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair14_profile_id_overrides_monolithic_component_snapshot.json");
    var phase72311Repair13Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair13_profile_override_calculation_monolithic_component_snapshot.json");
    var phase72311Repair12Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair12_functional_profile_overrides_monolithic_component_snapshot.json");
    var phase72311Repair11Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair11_zone_manager_ui_default_activation_monolithic_component_snapshot.json");
    var phase72311Repair8Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair8_pv_live_snapshot_at2025_inactive_defaults_monolithic_component_snapshot.json");
    var phase72311Repair6Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair6_pv_orientation_invalidation_monolithic_component_snapshot.json");
    var phase72311Repair5Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair5_zone_list_pv_diagnostics_monolithic_component_snapshot.json");
    var phase72311Repair4Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair4_pv_live_reference_orientation_monolithic_component_snapshot.json");
    var phase72311Repair3Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair3_pv_raw_goo_orientation_monolithic_component_snapshot.json");
    var phase72311Repair2Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair2_pv_active_face_orientation_monolithic_component_snapshot.json");
    var phase72311Repair1Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_repair1_zone_manager_ventilation_labels_h5056_physical_monolithic_component_snapshot.json");
    var phase72311Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_11_zone_manager_ventilation_solar_shared_energy_monolithic_component_snapshot.json");
    var phase72310Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_10_zone_manager_physical_preset_editor_ux_monolithic_component_snapshot.json");
    var phase7239Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_9_physical_system_library_monolithic_component_snapshot.json");
    var phase7238Census = Path.Combine(root, "specification", "phase7_23", "phase7_23_8_h505x_compiled_equivalence_monolithic_component_snapshot.json");
    var hotfix23Census = Path.Combine(root, "specification", "phase7_22", "hotfix23_zone_manager_functional_system_sets_monolithic_component_snapshot.json");
    var hotfix22Census = Path.Combine(root, "specification", "phase7_22", "hotfix22_zone_manager_multiset_provider_binding_monolithic_component_snapshot.json");
    var hotfix21Repair1Census = Path.Combine(root, "specification", "phase7_22", "hotfix21_repair1_coldload_census_monolithic_component_snapshot.json");
    var hotfix15Census = Path.Combine(root, "specification", "phase7_22", "hotfix15_concave_curved_orientation_rose_monolithic_component_snapshot.json");
    var hotfix11Census = Path.Combine(root, "specification", "phase7_22", "hotfix11_atrium_window_geometry_monolithic_component_snapshot.json");
    var repair6Census = Path.Combine(root, "specification", "phase7_22", "hotfix10_native_build_repair6_monolithic_component_snapshot.json");
    var hotfix10Census = Path.Combine(root, "specification", "phase7_22", "hotfix10_shading_hourly_external_solar_monolithic_component_snapshot.json");
    var alpha40Census = Path.Combine(root, "specification", "phase7_22", "multimethod_validation_trace_alpha40_monolithic_component_snapshot.json");
    var alpha39Census = Path.Combine(root, "specification", "phase7_22", "system_flow_sia_runtime_shading_geometry_closure_alpha39_monolithic_component_snapshot.json");
    var alpha38Census = Path.Combine(root, "specification", "phase7_22", "thermal_capacity_annexa_epw_monthly_workflow_closure_alpha38_monolithic_component_snapshot.json");
    var alpha37Census = Path.Combine(root, "specification", "phase7_22", "calc_shading_iaq_cooling_closure_alpha37_monolithic_component_snapshot.json");
    var alpha35Census = Path.Combine(root, "specification", "phase7_22", "nonres_lighting_qa_system_defaults_alpha35_monolithic_component_snapshot.json");
    var nativeAlpha34Census = Path.Combine(root, "specification", "phase7_22", "native_rhino_build_hotfix1_alpha34_monolithic_component_snapshot.json");
    var authoringAlpha33Census = Path.Combine(root, "specification", "phase7_22", "authoring_preview_calculation_repair_alpha33_monolithic_component_snapshot.json");
    var envelopeAlpha32Census = Path.Combine(root, "specification", "phase7_22", "envelope_presets_bestest_window_qa_alpha32_monolithic_component_snapshot.json");
    var workflowAlpha31Census = Path.Combine(root, "specification", "phase7_22", "task_based_workflows_alpha31_monolithic_component_snapshot.json");
    var commonContractsAlpha30Census = Path.Combine(root, "specification", "phase7_22", "common_contracts_alpha30_monolithic_component_snapshot.json");
    var ple4Hotfix5Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple4_native_rhino_hotfix5_alpha29_monolithic_component_snapshot.json");
    var ple4Hotfix4Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple4_native_rhino_hotfix4_alpha28_monolithic_component_snapshot.json");
    var ple4Hotfix3Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple4_native_rhino_hotfix3_alpha27_monolithic_component_snapshot.json");
    var ple4Hotfix2Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple4_native_rhino_hotfix2_alpha26_monolithic_component_snapshot.json");
    var ple4Hotfix1Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple4_native_rhino_hotfix1_alpha25_monolithic_component_snapshot.json");
    var ple4Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple4_alpha24_monolithic_component_snapshot.json");
    var ple3Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple3_alpha23_monolithic_component_snapshot.json");
    var ple2Census = Path.Combine(root, "specification", "phase7_22", "profile_library_expansion_ple2_alpha22_monolithic_component_snapshot.json");
    var stageHSolarCensus = Path.Combine(root, "specification", "phase7_22", "stage_hsolar_external_irradiance_alpha20_monolithic_component_snapshot.json");
    var stageHCensus = Path.Combine(root, "specification", "phase7_22", "stage_h_monolithic_component_snapshot.json");
    var stageG2Census = Path.Combine(root, "specification", "phase7_22", "stage_g_g2_monolithic_component_snapshot.json");
    var stageG1Census = Path.Combine(root, "specification", "phase7_22", "stage_g_g1_monolithic_component_snapshot.json");
    var stageFF2Census = Path.Combine(root, "specification", "phase7_22", "stage_f_f2_monolithic_component_snapshot.json");
    var stageFF1Census = Path.Combine(root, "specification", "phase7_22", "stage_f_f1_monolithic_component_snapshot.json");
    var stageEFinalCensus = Path.Combine(root, "specification", "phase7_22", "stage_e_final_monolithic_component_snapshot.json");
    var stageE3Census = Path.Combine(root, "specification", "phase7_22", "stage_e_e3_monolithic_component_snapshot.json");
    var stageE2Census = Path.Combine(root, "specification", "phase7_22", "stage_e_e2_monolithic_component_snapshot.json");
    var stageE1Census = Path.Combine(root, "specification", "phase7_22", "stage_e_e1_monolithic_component_snapshot.json");
    var stageDCensus = Path.Combine(root, "specification", "phase7_22", "stage_d_monolithic_component_snapshot.json");
    var censusPath = File.Exists(performanceP4Census) ? performanceP4Census : File.Exists(performanceP3Census) ? performanceP3Census : File.Exists(en16798StageJ6Census) ? en16798StageJ6Census : File.Exists(en16798StageJ4Census) ? en16798StageJ4Census : File.Exists(en16798StageJ3Census) ? en16798StageJ3Census : File.Exists(en16798StageJ2Census) ? en16798StageJ2Census : File.Exists(en16798StageJ1Census) ? en16798StageJ1Census : File.Exists(en16798StageJCensus) ? en16798StageJCensus : File.Exists(en16798StageICensus) ? en16798StageICensus : File.Exists(en16798StageHCensus) ? en16798StageHCensus : File.Exists(en16798StageGCensus) ? en16798StageGCensus : File.Exists(en16798StageFCensus) ? en16798StageFCensus : File.Exists(en16798StageECensus) ? en16798StageECensus : File.Exists(en16798StageCCensus) ? en16798StageCCensus : File.Exists(en16798StageBCensus) ? en16798StageBCensus : File.Exists(phase72R14Census) ? phase72R14Census : File.Exists(phase72R13Census) ? phase72R13Census : File.Exists(phase72R12Census) ? phase72R12Census : File.Exists(phase72R11Census) ? phase72R11Census : File.Exists(phase72R10Census) ? phase72R10Census : File.Exists(phase72R9Census) ? phase72R9Census : File.Exists(phase72R8Census) ? phase72R8Census : File.Exists(phase72R7Census) ? phase72R7Census : File.Exists(phase72R6Census) ? phase72R6Census : File.Exists(phase72R5Census) ? phase72R5Census : File.Exists(phase72R4Census) ? phase72R4Census : File.Exists(phase72R3Census) ? phase72R3Census : File.Exists(phase72R2Census) ? phase72R2Census : File.Exists(phase72R1Census) ? phase72R1Census : File.Exists(phase72Census) ? phase72Census : File.Exists(phase71Census) ? phase71Census : File.Exists(phase7Census) ? phase7Census : File.Exists(phase6G3R1Census) ? phase6G3R1Census : File.Exists(phase6G3Census) ? phase6G3Census : File.Exists(phase6G2Census) ? phase6G2Census : File.Exists(phase6G1Census) ? phase6G1Census : File.Exists(phase6F4R3Census) ? phase6F4R3Census : File.Exists(phase6F4R2Census) ? phase6F4R2Census : File.Exists(phase6F4R1Census) ? phase6F4R1Census : File.Exists(phase6F4Census) ? phase6F4Census : File.Exists(phase6F3Census) ? phase6F3Census : File.Exists(phase6F2Census) ? phase6F2Census : File.Exists(phase6F1Census) ? phase6F1Census : File.Exists(phase6E5R1Census) ? phase6E5R1Census : File.Exists(phase6E5Census) ? phase6E5Census : File.Exists(phase6E1Census) ? phase6E1Census : File.Exists(phase6D3Census) ? phase6D3Census : File.Exists(phase6D2Census) ? phase6D2Census : File.Exists(phase6D1Census) ? phase6D1Census : File.Exists(phase6C9Census) ? phase6C9Census : File.Exists(phase6C8Census) ? phase6C8Census : File.Exists(phase6C7Census) ? phase6C7Census : File.Exists(phase6C6Census) ? phase6C6Census : File.Exists(phase6C5FinalCensus) ? phase6C5FinalCensus : File.Exists(phase6C5Census) ? phase6C5Census : File.Exists(phase6C4Census) ? phase6C4Census : File.Exists(phase6C3Census) ? phase6C3Census
        : File.Exists(phase6C2Census) ? phase6C2Census
        : File.Exists(phaseP2Census) ? phaseP2Census
        : File.Exists(phasePerformanceP1Census) ? phasePerformanceP1Census
        : File.Exists(phaseEn42Stage6B6Census) ? phaseEn42Stage6B6Census
        : File.Exists(phaseEn2Stage4CCensus) ? phaseEn2Stage4CCensus
        : File.Exists(phaseEn2Stage4B4Census) ? phaseEn2Stage4B4Census
        : File.Exists(phaseEn2Stage4B3Census) ? phaseEn2Stage4B3Census
        : File.Exists(phaseEn2Stage4B2Census) ? phaseEn2Stage4B2Census
        : File.Exists(phaseEn2Stage4B1Census) ? phaseEn2Stage4B1Census
        : File.Exists(phaseEn2Stage4ACensus) ? phaseEn2Stage4ACensus
        : File.Exists(phaseC4Stage3CCensus) ? phaseC4Stage3CCensus
        : File.Exists(phaseC4Stage3B1Census) ? phaseC4Stage3B1Census
        : File.Exists(phaseC4Stage3BCensus) ? phaseC4Stage3BCensus
        : File.Exists(phaseC4Stage3ACensus) ? phaseC4Stage3ACensus
        : File.Exists(phaseC4Census) ? phaseC4Census
        : File.Exists(phaseEn1Census) ? phaseEn1Census
        : File.Exists(phase72312Repair9_5Census) ? phase72312Repair9_5Census
        : File.Exists(phase72312Repair9_4Census) ? phase72312Repair9_4Census
        : File.Exists(phase72312Repair9_3Census) ? phase72312Repair9_3Census
        : File.Exists(phase72312Repair9_2Census) ? phase72312Repair9_2Census
        : File.Exists(phase72312Repair9PhysicsCensus) ? phase72312Repair9PhysicsCensus
        : File.Exists(phase72312Repair8Census) ? phase72312Repair8Census
        : File.Exists(phase72312Repair7CircuitCensus) ? phase72312Repair7CircuitCensus
        : File.Exists(phase72312Repair6ProjectionCensus) ? phase72312Repair6ProjectionCensus
        : File.Exists(phase72312Repair5Census) ? phase72312Repair5Census
        : File.Exists(phase72312Repair4Census) ? phase72312Repair4Census
        : File.Exists(phase72312Repair3Census) ? phase72312Repair3Census
        : File.Exists(phase72312Repair11Census) ? phase72312Repair11Census
        : File.Exists(phase72312Repair10Census) ? phase72312Repair10Census
        : File.Exists(phase72312Repair9Census) ? phase72312Repair9Census
        : File.Exists(phase72312Repair6Census) ? phase72312Repair6Census
        : File.Exists(phase72312StageERc1Census) ? phase72312StageERc1Census
        : File.Exists(phase72311Repair18Census) ? phase72311Repair18Census
        : File.Exists(phase72311Repair17Census) ? phase72311Repair17Census
        : File.Exists(phase72311Repair16Census) ? phase72311Repair16Census
        : File.Exists(phase72311Repair14Census) ? phase72311Repair14Census
        : File.Exists(phase72311Repair13Census) ? phase72311Repair13Census
        : File.Exists(phase72311Repair12Census) ? phase72311Repair12Census
        : File.Exists(phase72311Repair11Census) ? phase72311Repair11Census
        : File.Exists(phase72311Repair8Census) ? phase72311Repair8Census
        : File.Exists(phase72311Repair6Census) ? phase72311Repair6Census
        : File.Exists(phase72311Repair5Census) ? phase72311Repair5Census
        : File.Exists(phase72311Repair4Census) ? phase72311Repair4Census
        : File.Exists(phase72311Repair3Census) ? phase72311Repair3Census
        : File.Exists(phase72311Repair2Census) ? phase72311Repair2Census
        : File.Exists(phase72311Repair1Census) ? phase72311Repair1Census
        : File.Exists(phase72311Census) ? phase72311Census
        : File.Exists(phase72310Census) ? phase72310Census
        : File.Exists(phase7239Census) ? phase7239Census
        : File.Exists(phase7238Census) ? phase7238Census
        : File.Exists(hotfix23Census) ? hotfix23Census
        : File.Exists(hotfix22Census) ? hotfix22Census
        : File.Exists(hotfix21Repair1Census) ? hotfix21Repair1Census
        : File.Exists(hotfix15Census) ? hotfix15Census
        : File.Exists(hotfix11Census) ? hotfix11Census
        : File.Exists(repair6Census) ? repair6Census
        : File.Exists(hotfix10Census) ? hotfix10Census
        : File.Exists(alpha40Census) ? alpha40Census
        : File.Exists(alpha39Census) ? alpha39Census
        : File.Exists(alpha38Census) ? alpha38Census
        : File.Exists(alpha37Census) ? alpha37Census
        : File.Exists(alpha35Census) ? alpha35Census
        : File.Exists(nativeAlpha34Census) ? nativeAlpha34Census
        : File.Exists(authoringAlpha33Census) ? authoringAlpha33Census
        : File.Exists(envelopeAlpha32Census) ? envelopeAlpha32Census
        : File.Exists(workflowAlpha31Census) ? workflowAlpha31Census
        : File.Exists(commonContractsAlpha30Census) ? commonContractsAlpha30Census
        : File.Exists(ple4Hotfix5Census) ? ple4Hotfix5Census
        : File.Exists(ple4Hotfix4Census) ? ple4Hotfix4Census
        : File.Exists(ple4Hotfix3Census) ? ple4Hotfix3Census
        : File.Exists(ple4Hotfix2Census) ? ple4Hotfix2Census
        : File.Exists(ple4Hotfix1Census) ? ple4Hotfix1Census : File.Exists(ple4Census) ? ple4Census : File.Exists(ple3Census) ? ple3Census : File.Exists(ple2Census) ? ple2Census : File.Exists(stageHSolarCensus) ? stageHSolarCensus : File.Exists(stageHCensus) ? stageHCensus : File.Exists(stageG2Census) ? stageG2Census : File.Exists(stageG1Census) ? stageG1Census : File.Exists(stageFF2Census) ? stageFF2Census : File.Exists(stageFF1Census) ? stageFF1Census : File.Exists(stageEFinalCensus) ? stageEFinalCensus : File.Exists(stageE3Census) ? stageE3Census : File.Exists(stageE2Census) ? stageE2Census : File.Exists(stageE1Census) ? stageE1Census : stageDCensus;
    if (!File.Exists(censusPath)) Fail("cumulative monolithic component census missing: " + censusPath);
    var latestStageE = string.Equals(censusPath, en16798StageECensus, StringComparison.Ordinal) || string.Equals(censusPath, en16798StageCCensus, StringComparison.Ordinal) || string.Equals(censusPath, en16798StageBCensus, StringComparison.Ordinal) || string.Equals(censusPath, phase6F4R3Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6F4R2Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6F4R1Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6F4Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6F3Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6F2Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6F1Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6E5R1Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6E5Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6E1Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6D3Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6D2Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6D1Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6C9Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6C8Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6C6Census, StringComparison.Ordinal) || string.Equals(censusPath, phase6C5FinalCensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase6C5Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase6C4Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase6C3Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase6C2Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseP2Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phasePerformanceP1Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn42Stage6B6Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn2Stage4CCensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn2Stage4B4Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn2Stage4B3Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn2Stage4B2Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn2Stage4B1Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn2Stage4ACensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseC4Stage3CCensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseC4Stage3B1Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseC4Stage3BCensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseC4Stage3ACensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseC4Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phaseEn1Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair9_5Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair9_4Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair9_3Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair9_2Census, StringComparison.Ordinal) || string.Equals(censusPath, phase72312Repair8Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair7CircuitCensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair6ProjectionCensus, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair5Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair4Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair3Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair11Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair10Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair9Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312Repair6Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72312StageERc1Census, StringComparison.Ordinal);
    var alpha40 = latestStageE || string.Equals(censusPath, phase72311Repair18Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair17Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair16Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair14Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair13Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair12Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair11Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair8Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair6Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair5Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair4Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair3Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair2Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Repair1Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72311Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase72310Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase7239Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, phase7238Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, hotfix23Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, hotfix22Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, hotfix21Repair1Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, hotfix11Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, hotfix15Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, repair6Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, hotfix10Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, alpha40Census, StringComparison.Ordinal);
    var alpha39 = string.Equals(censusPath, alpha39Census, StringComparison.Ordinal);
    var alpha38 = string.Equals(censusPath, alpha38Census, StringComparison.Ordinal);
    var alpha37 = string.Equals(censusPath, alpha37Census, StringComparison.Ordinal);
    var alpha35 = string.Equals(censusPath, alpha35Census, StringComparison.Ordinal);
    var nativeAlpha34 = string.Equals(censusPath, nativeAlpha34Census, StringComparison.Ordinal);
    var authoringAlpha33 = string.Equals(censusPath, authoringAlpha33Census, StringComparison.Ordinal);
    var envelopeAlpha32 = string.Equals(censusPath, envelopeAlpha32Census, StringComparison.Ordinal);
    var workflowAlpha31 = string.Equals(censusPath, workflowAlpha31Census, StringComparison.Ordinal);
    var commonContractsAlpha30 = string.Equals(censusPath, commonContractsAlpha30Census, StringComparison.Ordinal);
    var ple4Hotfix5 = string.Equals(censusPath, ple4Hotfix5Census, StringComparison.Ordinal);
    var ple4Hotfix4 = string.Equals(censusPath, ple4Hotfix4Census, StringComparison.Ordinal);
    var ple4Hotfix3 = string.Equals(censusPath, ple4Hotfix3Census, StringComparison.Ordinal);
    var ple4Hotfix2 = string.Equals(censusPath, ple4Hotfix2Census, StringComparison.Ordinal);
    var ple4Hotfix1 = string.Equals(censusPath, ple4Hotfix1Census, StringComparison.Ordinal);
    var ple4 = string.Equals(censusPath, ple4Census, StringComparison.Ordinal);
    var ple3 = string.Equals(censusPath, ple3Census, StringComparison.Ordinal);
    var ple2 = string.Equals(censusPath, ple2Census, StringComparison.Ordinal);
    var stageHSolar = string.Equals(censusPath, stageHSolarCensus, StringComparison.Ordinal);
    var stageH = string.Equals(censusPath, stageHCensus, StringComparison.Ordinal);
    var stageG2 = string.Equals(censusPath, stageG2Census, StringComparison.Ordinal);
    var stageG1 = string.Equals(censusPath, stageG1Census, StringComparison.Ordinal);
    var stageFF2 = string.Equals(censusPath, stageFF2Census, StringComparison.Ordinal);
    var stageFF1 = string.Equals(censusPath, stageFF1Census, StringComparison.Ordinal);
    var stageEFinal = string.Equals(censusPath, stageEFinalCensus, StringComparison.Ordinal);
    var stageE3 = string.Equals(censusPath, stageE3Census, StringComparison.Ordinal);
    var stageE2 = string.Equals(censusPath, stageE2Census, StringComparison.Ordinal);
    var stageE1 = string.Equals(censusPath, stageE1Census, StringComparison.Ordinal);
    if(alpha40 || alpha39 || alpha38 || alpha37 || alpha35 || nativeAlpha34 || authoringAlpha33 || envelopeAlpha32 || workflowAlpha31 || commonContractsAlpha30 || ple4Hotfix5 || ple4Hotfix4 || ple4Hotfix3 || ple4Hotfix2 || ple4Hotfix1 || ple4 || ple3 || ple2 || stageHSolar || stageH || stageG2 || stageG1 || stageFF2 || stageFF1 || stageEFinal || stageE3 || stageE2 || stageE1)
    {
        var expectedStageETypes = (alpha40 || alpha39 || alpha38 || alpha37 || alpha35 || nativeAlpha34 || authoringAlpha33 || envelopeAlpha32 || workflowAlpha31 || commonContractsAlpha30 || ple4Hotfix5 || ple4Hotfix4 || ple4Hotfix3 || ple4Hotfix2 || ple4Hotfix1 || ple4 || ple3 || ple2 || stageHSolar || stageH || stageG2 || stageG1 || stageFF2 || stageFF1 || stageEFinal)
            ? new[]{
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveProductComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlStrategyComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlComponent",
                "IVANCALC.Eaw.Grasshopper.Components.ActiveFacadeComponent",
                "IVANCALC.Eaw.Grasshopper.Components.ActiveFacadeControlComponent"}
            : stageE3
            ? new[]{
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveProductComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlStrategyComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlComponent",
                "IVANCALC.Eaw.Grasshopper.Components.ActiveFacadeComponent"}
            : stageE2
            ? new[]{
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveProductComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlStrategyComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlComponent"}
            : new[]{
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveProductComponent",
                "IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlStrategyComponent"};
        foreach(var expectedType in expectedStageETypes)
            if (!types.Any(x => string.Equals(x.FullName, expectedType, StringComparison.Ordinal))) Fail("required Stage-E GH component missing: " + expectedType);
    }
    if(alpha40 || alpha39 || alpha38 || alpha37 || alpha35 || nativeAlpha34 || authoringAlpha33 || envelopeAlpha32 || workflowAlpha31 || commonContractsAlpha30 || ple4Hotfix5 || ple4Hotfix4 || ple4Hotfix3 || ple4Hotfix2 || ple4Hotfix1 || ple4 || ple3 || ple2 || stageHSolar || stageH || stageG2 || stageG1)
    {
        var expectedStageGTypes = new[]{
            "IVANCALC.Eaw.Grasshopper.Components.ExplicitZoneGroupComponent",
            "IVANCALC.Eaw.Grasshopper.Components.ZoneSetComponent",
            "IVANCALC.Eaw.Grasshopper.Components.ZoneOverrideComponent",
            "IVANCALC.Eaw.Grasshopper.Components.ZoneAssignmentsComponent",
            "IVANCALC.Eaw.Grasshopper.Components.ZoneManagerComponent"};
        foreach(var expectedType in expectedStageGTypes)
            if (!types.Any(x => string.Equals(x.FullName, expectedType, StringComparison.Ordinal))) Fail("required Stage-G GH component missing: " + expectedType);
    }
    if(alpha40 || alpha39 || alpha38 || alpha37 || alpha35 || nativeAlpha34 || authoringAlpha33 || envelopeAlpha32 || workflowAlpha31 || commonContractsAlpha30 || ple4Hotfix5 || ple4Hotfix4 || ple4Hotfix3 || ple4Hotfix2 || ple4Hotfix1 || ple4 || ple3 || ple2 || stageHSolar || stageH || stageG2)
    {
        var expectedStageG2Types = new[]{
            "IVANCALC.Eaw.Grasshopper.Components.WindowManagerComponent",
            "IVANCALC.Eaw.Grasshopper.Components.WindowSetComponent",
            "IVANCALC.Eaw.Grasshopper.Components.WindowOverrideComponent",
            "IVANCALC.Eaw.Grasshopper.Components.OpaqueManagerComponent",
            "IVANCALC.Eaw.Grasshopper.Components.OpaqueSetComponent",
            "IVANCALC.Eaw.Grasshopper.Components.OpaqueOverrideComponent"};
        foreach(var expectedType in expectedStageG2Types)
            if (!types.Any(x => string.Equals(x.FullName, expectedType, StringComparison.Ordinal))) Fail("required Stage-G2 GH component missing: " + expectedType);
    }
    using var censusDoc = JsonDocument.Parse(File.ReadAllText(censusPath));
    var censusRoot = censusDoc.RootElement;
    var expectedRelease = censusRoot.GetProperty("release").GetString() ?? string.Empty;
    var expectedPrefix = string.Equals(censusPath, performanceP4Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+PERFORMANCE-P4-THERMAL-MATRIX"
        : string.Equals(censusPath, performanceP3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+PERFORMANCE-P3-SIA-CANONICAL-MONTHLY"
        : string.Equals(censusPath, en16798StageJ6Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-J6-NATIVE-SOURCE-AND-LATENT-PARTIAL"
        : string.Equals(censusPath, en16798StageJ4Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-J4-UNIFIED-VENTILATION-PARTIAL"
        : string.Equals(censusPath, en16798StageJ3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-J3-ATOMIC-H5050-PARTIAL"
        : string.Equals(censusPath, en16798StageJ2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-J2-ANNUAL-DEVICE-RECONCILIATION-PARTIAL"
        : string.Equals(censusPath, en16798StageJ1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-J1-PHYSICAL-THERMAL-COUPLING-PARTIAL"
        : string.Equals(censusPath, en16798StageJCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-J-NATIVE-VALIDATED-PARTIAL"
        : string.Equals(censusPath, en16798StageICensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-I-CO2-CAUSAL-PARTIAL"
        : string.Equals(censusPath, en16798StageHCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-H-AHU-AUTHORING-PARTIAL"
        : string.Equals(censusPath, en16798StageGCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-G-SHARED-AHU-PARTIAL"
        : string.Equals(censusPath, en16798StageFCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-F-SOURCE-STATE-PARTIAL"
        : string.Equals(censusPath, en16798StageECensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-5-1-STAGE-E-NATIVE-AHU-PARTIAL"
        : string.Equals(censusPath, en16798StageCCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-7-STAGE-C-PHYSICAL-ISO-COUPLING"
        : string.Equals(censusPath, en16798StageBCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN16798-7-STAGE-B-NUMERIC-QUALIFICATION"
        : string.Equals(censusPath, phase72R14Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R14-NATIVE-DIRECT-GENERATION-PARTIAL"
        : string.Equals(censusPath, phase72R13Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R13-HVAC-GRAPH-VALIDATION-PARTIAL"
        : string.Equals(censusPath, phase72R12Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R12-PRODUCTION-HEATING-RECALCULATION-PARTIAL"
        : string.Equals(censusPath, phase72R11Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R11-COUPLED-HOURLY-ITERATION-PARTIAL"
        : string.Equals(censusPath, phase72R10Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R10-ACTUAL-POST-PUMP-ISO-PARTIAL"
        : string.Equals(censusPath, phase72R9Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R9-NATIVE-CIRCUIT-FEEDBACK-PARTIAL"
        : string.Equals(censusPath, phase72R8Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R8-NATIVE-HOURLY-SOLVER-PARTIAL"
        : string.Equals(censusPath, phase72R7Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R7-NATIVE-HOURLY-PUMP-PARTIAL"
        : string.Equals(censusPath, phase72R6Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R6-NATIVE-PUMP-PARTIAL"
        : string.Equals(censusPath, phase72R5Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R5-ELECTRICAL-DEVICE-OWNERSHIP"
        : string.Equals(censusPath, phase72R4Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R4-PUMP-OWNERSHIP"
        : string.Equals(censusPath, phase72R3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R3-CLAUSE-DISTRIBUTION-PUMP"
        : string.Equals(censusPath, phase72R2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R2-EFFECTIVE-EQUATION-MIGRATION"
        : string.Equals(censusPath, phase72R1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2R1-UNIFIED-COMPLEMENTARY"
        : string.Equals(censusPath, phase72Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.2-SHARED-THERMAL-PROFILES"
        : string.Equals(censusPath, phase71Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7.1-CROSSZONE-PHYSICAL-HARDENING"
        : string.Equals(censusPath, phase7Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-STAGE7-INTEGRATED-PHYSICAL-AUDIT"
        : string.Equals(censusPath, phase6G3R1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-10-STAGE6G3R1-HOURLY-ELECTRICAL-DISPATCH"
        : string.Equals(censusPath, phase6G3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-10-STAGE6G3-UNIFIED-ELECTRICAL-BUS"
        : string.Equals(censusPath, phase6G2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-10-STAGE6G2-NUMERICAL-WIND"
        : string.Equals(censusPath, phase6G1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-10-STAGE6G1-FROZEN-WIND"
        : string.Equals(censusPath, phase6F4R3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F4R3-NATIVE-EN48-H505X"
        : string.Equals(censusPath, phase6F4R2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F4R2-NATIVE-SOURCE-ATOMIC"
        : string.Equals(censusPath, phase6F4R1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F4R1-SHARED-STORAGE-NATIVE-REPLAY"
        : string.Equals(censusPath, phase6F4Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F4-PARTIAL-PHYSICAL-OWNERSHIP"
        : string.Equals(censusPath, phase6F3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F3-NATIVE-HOURLY-OWNERSHIP"
        : string.Equals(censusPath, phase6F2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F2-NUMERICAL-PYTHON-PARITY"
        : string.Equals(censusPath, phase6F1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-8-STAGE6F1-FROZEN-AIR-RADIANT-LOCAL"
        : string.Equals(censusPath, phase6E5R1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-5-STAGE6E5R1-AUTHORIZED-COOLING"
        : string.Equals(censusPath, phase6E5Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-5-STAGE6E5-DISTRICT-COOLING-HOLD"
        : string.Equals(censusPath, phase6E1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-5-STAGE6E1-FROZEN-DISTRICT"
        : string.Equals(censusPath, phase6D3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-4-STAGE6D3-CHP-STORAGE-H505X"
        : string.Equals(censusPath, phase6D2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-4-STAGE6D2-NUMERICAL-CHP"
        : string.Equals(censusPath, phase6D1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-4-STAGE6D1-FROZEN-CHP"
        : string.Equals(censusPath, phase6C9Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-5-STAGE6C9-SHARED-PLANT"
        : string.Equals(censusPath, phase6C8Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-5-STAGE6C8-ATOMIC-H505X"
        : string.Equals(censusPath, phase6C7Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-5-STAGE6C7-UNIFIED-LEDGER"
        : string.Equals(censusPath, phase6C6Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-5-STAGE6C6-MULTISOURCE"
        : string.Equals(censusPath, phase6C5FinalCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-3-STAGE6C5.1-PHYSICAL-CORRECTION"
        : string.Equals(censusPath, phase6C5Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-3-STAGE6C5-HOURLY-STORAGE-COUPLING"
        : string.Equals(censusPath, phase6C4Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-3-STAGE6C4-NATIVE-POSTING"
        : string.Equals(censusPath, phase6C3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-3-STAGE6C3-UNIFIED"
        : string.Equals(censusPath, phase6C2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-3-STAGE6C2-NUMERICAL"
        : string.Equals(censusPath, phaseP2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+PERFORMANCE-P2+EN15316-4-3-STAGE6C1"
        : string.Equals(censusPath, phasePerformanceP1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+STAGE6B6-PERFORMANCE-P1"
        : string.Equals(censusPath, phaseEn42Stage6B6Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-4-2-STAGE6B6-EPW-ROSE-COLDLOAD"
        : string.Equals(censusPath, phaseEn2Stage4CCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-2-STAGE4C-HOURLY-COOLING"
        : string.Equals(censusPath, phaseEn2Stage4B4Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-2-STAGE4B4-LARGE-ROOM-INDEPENDENT-VALIDATION"
        : string.Equals(censusPath, phaseEn2Stage4B3Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-2-STAGE4B3-EMISSION-AUXILIARY-RESULTS"
        : string.Equals(censusPath, phaseEn2Stage4B2Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-2-STAGE4B2-ANNEX-B-NATIVE-MONTHLY"
        : string.Equals(censusPath, phaseEn2Stage4B1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-2-STAGE4B1-MONTHLY-HEATING"
        : string.Equals(censusPath, phaseEn2Stage4ACensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-2-STAGE4A-FROZEN-EMISSION"
        : string.Equals(censusPath, phaseC4Stage3CCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-1-STAGE3C-INTEGRATED-CONSERVATION"
        : string.Equals(censusPath, phaseC4Stage3B1Census, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-1-STAGE3B1-STORAGE-DISTRIBUTION-EMISSION"
        : string.Equals(censusPath, phaseC4Stage3BCensus, StringComparison.Ordinal)
        ? "0.7.23-stageE-RC1+EN15316-1-STAGE3B-HOURLY-COUPLING"
        : string.Equals(censusPath, phaseC4Stage3ACensus, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-EN15316-1-STAGE3A-FROZEN-EMISSION"
        : string.Equals(censusPath, phaseC4Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-EN15316-1-STAGE2-C4-PHYSICAL"
        : string.Equals(censusPath, phaseEn1Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-EN15316-1-INITIAL-SYSTEM-LEDGER"
        : string.Equals(censusPath, phase72312Repair9_5Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR9-5-DHW-DRAW-PRECEDENCE"
        : string.Equals(censusPath, phase72312Repair9_4Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR9-4-TANK-IN-TANK"
        : string.Equals(censusPath, phase72312Repair9_3Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR9-3-FINITE-HEAT-EXCHANGER"
        : string.Equals(censusPath, phase72312Repair9_2Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR9-2-ZONE-MANAGER-STORAGE"
        : string.Equals(censusPath, phase72312Repair9PhysicsCensus, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR9-PHYSICS-CORE"
        : string.Equals(censusPath, phase72312Repair8Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR8-PIPE-UI"
        : string.Equals(censusPath, phase72312Repair7CircuitCensus, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR7-HOURLY-CIRCUIT"
        : string.Equals(censusPath, phase72312Repair6ProjectionCensus, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR6-HOURLY-GENERATION-PROJECTION"
        : string.Equals(censusPath, phase72312Repair5Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR5-UNIVERSAL-GENERATION"
        : string.Equals(censusPath, phase72312Repair4Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR4-EARLY-STATIC-FINAL-BIVALENT-CAPACITY"
        : string.Equals(censusPath, phase72312Repair3Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR3-STATIC-SYSTEM-RESOLUTION"
        : string.Equals(censusPath, phase72312Repair11Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR11-UNIFIED-SYSTEM-PARAMETERS-SOURCE-CANDIDATE"
        : string.Equals(censusPath, phase72312Repair10Census, StringComparison.Ordinal)
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-REPAIR10-DHW-EDITOR-SOURCE-CANDIDATE"
        : latestStageE
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace+AT2025+SIA2024+PHASE7.23.12-STAGE-E-RC1-PALETTE-COLDLOAD"
        : alpha40
        ? "0.7.22-alpha.40-phase7.22-multimethod-validation-trace"
        : alpha39
        ? "0.7.22-alpha.39-phase7.22-system-flow-sia-runtime-shading-geometry-closure"
        : alpha38
        ? "0.7.22-alpha.38-phase7.22-thermal-capacity-annexa-epw-monthly-workflow-closure"
        : alpha37
        ? "0.7.22-alpha.37-phase7.22-calc-shading-iaq-cooling-technical-closure"
        : alpha35
        ? "0.7.22-alpha.35-phase7.22-nonres-lighting-qa-system-defaults"
        : nativeAlpha34
        ? "0.7.22-alpha.34-phase7.22-native-rhino-build-hotfix1"
        : authoringAlpha33
        ? "0.7.22-alpha.33-phase7.22-authoring-preview-calculation-repair"
        : envelopeAlpha32
        ? "0.7.22-alpha.32-phase7.22-envelope-presets-bestest-window-qa"
        : workflowAlpha31
        ? "0.7.22-alpha.31-phase7.22-task-based-workflow-authoring"
        : commonContractsAlpha30
        ? "0.7.22-alpha.30-phase7.22-common-contracts-climate-reader-epb-model"
        : ple4Hotfix5
        ? "0.7.22-alpha.29-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix5-zonegenerator-goo-namespace"
        : ple4Hotfix4
        ? "0.7.22-alpha.28-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix4-sdk8-preferred-sdk9-fallback"
        : ple4Hotfix3
        ? "0.7.22-alpha.27-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix3-sdk8pin"
        : ple4Hotfix2
        ? "0.7.22-alpha.26-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix2"
        : ple4Hotfix1
        ? "0.7.22-alpha.25-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix1"
        : ple4
        ? "0.7.22-alpha.24-phase7.22-profile-library-expansion-ple4"
        : ple3
        ? "0.7.22-alpha.23-phase7.22-profile-library-expansion-ple3"
        : ple2
        ? "0.7.22-alpha.22-phase7.22-profile-library-expansion-ple2"
        : stageHSolar
        ? "0.7.22-alpha.20-phase7.22-stage-hsolar-external-irradiance-exchange"
        : stageH
        ? "0.7.22-alpha.19-phase7.22-stage-h1-hourly-ventilation-runtime-control"
        : stageG2
        ? "0.7.22-alpha.17-phase7.22-stage-g-envelope-selection-overrides"
        : stageG1
        ? "0.7.22-alpha.16-phase7.22-stage-g-zone-authoring-assignments"
        : stageFF2
        ? "0.7.22-alpha.14-phase7.22-stage-f-climate-unification"
        : stageFF1
        ? "0.7.22-alpha.12-phase7.22-stage-f-f1-ui-normalization"
        : stageEFinal
        ? "0.7.22-alpha.11-phase7.22-stage-e-final-adaptive-control-closure"
        : stageE3
        ? "0.7.22-alpha.10-phase7.22-stage-e-e3-avf-physical-authoring"
        : stageE2
            ? "0.7.22-alpha.9-phase7.22-stage-e-e2-automatic-runtime-signals"
            : stageE1
            ? "0.7.22-alpha.8-phase7.22-stage-e-e1-adaptive-authoring-scenario-resolution"
            : "0.7.22-alpha.7-phase7.22-stage-d-final-architecture";
    if (!expectedRelease.StartsWith(expectedPrefix, StringComparison.Ordinal))
        Fail("unexpected cumulative monolithic census release: " + expectedRelease);
    var expectedComponentTypes = censusRoot.GetProperty("concreteComponentTypes")
        .EnumerateArray()
        .Select(x => x.GetString() ?? string.Empty)
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
    var declaredAssemblyTypeCount = censusRoot.GetProperty("assemblyTypeCount").GetInt32();
    var sourceDefinedTypes = types
        .Where(type => !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), inherit: false))
        .ToArray();
    // Freeze the full source-defined type-name inventory; a matching count alone
    // could conceal accidental addition/removal of different classes.
    var sourceTypeNames = sourceDefinedTypes
        .Select(type => type.FullName ?? type.Name)
        .OrderBy(name => name, StringComparer.Ordinal)
        .ToArray();
    var sourceTypeNameHash = Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", sourceTypeNames))))
        .ToLowerInvariant();
    Console.WriteLine($"R7E CENSUS assembly={types.Length} source={sourceTypeNames.Length} hash={sourceTypeNameHash} components={componentTypes.Length}");
    if (string.Equals(Environment.GetEnvironmentVariable("EAW_DUMP_SOURCE_TYPES"), "1", StringComparison.Ordinal))
        foreach (var sourceType in sourceDefinedTypes.OrderBy(x => x.FullName ?? x.Name, StringComparer.Ordinal))
            Console.WriteLine("SOURCE_TYPE " + (sourceType.FullName ?? sourceType.Name));
    // Hotfix P4.1: version-specific, source-locked roster qualification. The initial
    // P3 snapshot predates subsequent P3 Hotfix3/4/5.1 source changes; preserve it
    // untouched, and NEVER authorize a new roster unless the entire checked-in
    // production C# source tree is byte-for-byte the preaudited P4.1 candidate.
    // A changed .cs file fails BEFORE any alternative snapshot can be considered.
    string? qualifiedP41P3Hash = null;
    // V3.2R2 extends V3.1 with three reviewed source edits, while keeping the
    // historical V3.1 source lock immutable. Never silently reuse an older hash.
    const string v33NewComponentType = "IVANCALC.Eaw.Grasshopper.Components.EawResultExportV2Component";
    const string v33r2NewComponentType = "IVANCALC.Eaw.Grasshopper.Components.EawResultExportV3Component";
    var v34r2Qualification = Path.Combine(root, "specification", "phase7_23", "buildingcreator_v3_4r2_curved_wwr_mask_source_locked.json");
    var v34r2VersionQualified = File.Exists(v34r2Qualification);
    var v34Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_4_partitioned_export_source_locked.json");
    var v34VersionQualified = File.Exists(v34Qualification);
    var v33r2Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_3_r2_trace_result_lineage_source_locked.json");
    var v33r2VersionQualified = File.Exists(v33r2Qualification);
    var v33r1Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_3_r1_trace_defaults_source_locked.json");
    var v33r1VersionQualified = File.Exists(v33r1Qualification);
    var v33Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_3_export_source_lineage_source_locked.json");
    var v33VersionQualified = File.Exists(v33Qualification);
    var v32r3Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_2_r3_epw_climate_readiness_source_locked.json");
    var v32r3VersionQualified = File.Exists(v32r3Qualification);
    var v32r2Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_2_r2_zone_manager_trace_source_locked.json");
    var v32r2VersionQualified = File.Exists(v32r2Qualification);
    var v31Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_1_trace_canvas_model_transport_source_locked.json");
    var v31VersionQualified = File.Exists(v31Qualification);
    var v3Hotfix1Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_hotfix1_source_locked_coldload_candidate.json");
    var v3Hotfix1VersionQualified = File.Exists(v3Hotfix1Qualification);
    var v3Qualification = Path.Combine(root, "specification", "phase7_23", "visualization_v3_source_locked_coldload_candidate.json");
    var v3VersionQualified = v34r2VersionQualified || v34VersionQualified || v33r2VersionQualified || v33r1VersionQualified || v33VersionQualified || v32r3VersionQualified || v32r2VersionQualified || v31VersionQualified || v3Hotfix1VersionQualified || File.Exists(v3Qualification);
    var p42Qualification = Path.Combine(root, "specification", "phase7_23", "performance_p42_source_locked_coldload_candidate.json");
    var p42VersionQualified = File.Exists(p42Qualification);
    var p41Qualification = v34r2VersionQualified ? v34r2Qualification : v34VersionQualified ? v34Qualification : v33r2VersionQualified ? v33r2Qualification : v33r1VersionQualified ? v33r1Qualification : v33VersionQualified ? v33Qualification : v32r3VersionQualified ? v32r3Qualification : v32r2VersionQualified ? v32r2Qualification : v31VersionQualified ? v31Qualification : v3Hotfix1VersionQualified ? v3Hotfix1Qualification
        : v3VersionQualified ? v3Qualification : p42VersionQualified ? p42Qualification
        : Path.Combine(root, "specification", "phase7_23", "performance_p41_source_locked_coldload_hotfix1.json");
    // WP-23 R5 HF2: qualify the current cumulative runtime against its own exact
    // source fingerprint AND exact compiled type / GH component rosters. Historical
    // V3.4R2 snapshots remain untouched, and the original historical path below
    // is retained for packages without the newer WP-23 source lock.
    var wp23R7f4Hf3LockPath = Path.Combine(root, "specification", "phase7_23", "wp23_r7f4_hf3_manual_boundary_source_lock.json");
    var wp23R7f4Hf2LockPath = Path.Combine(root, "specification", "phase7_23", "wp23_r7f4_hf2_junction_source_lock.json");
    var wp23R7f4Hf1LockPath = Path.Combine(root, "specification", "phase7_23", "wp23_r7f4_hf1_horizontal_source_lock.json");
    var wp23R7f4LockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7f4_source_lock.json");
    var wp23R7eHf1LockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7e_hf1_storage_quick_add_source_lock.json");
    var wp23R7eLockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7e_unified_storage_source_lock.json");
    var wp23R7dLockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7d_native_generator_table_source_lock.json");
    var wp23R7cLockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7c_unified_generation_source_lock.json");
    var wp23R7bLockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7b_unified_distribution_source_lock.json");
    var wp23R7aLockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r7a_emission_table_source_lock.json");
    var wp23R6LockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r6_equipment_first_zone_manager_source_lock.json");
    var wp23UiLockPath = Path.Combine(root, "specification", "phase7_23",
        "wp23_r5_hf3_zone_manager_ui_source_lock.json");
    var wp23CurrentLockPath = File.Exists(wp23R7f4Hf3LockPath) ? wp23R7f4Hf3LockPath
        : File.Exists(wp23R7f4Hf2LockPath) ? wp23R7f4Hf2LockPath
        : File.Exists(wp23R7f4Hf1LockPath) ? wp23R7f4Hf1LockPath
        : File.Exists(wp23R7f4LockPath) ? wp23R7f4LockPath
        : File.Exists(wp23R7eHf1LockPath) ? wp23R7eHf1LockPath
        : File.Exists(wp23R7eLockPath) ? wp23R7eLockPath
        : File.Exists(wp23R7dLockPath) ? wp23R7dLockPath
        : File.Exists(wp23R7cLockPath) ? wp23R7cLockPath
        : File.Exists(wp23R7bLockPath) ? wp23R7bLockPath
        : File.Exists(wp23R7aLockPath) ? wp23R7aLockPath
        : File.Exists(wp23R6LockPath) ? wp23R6LockPath
        : File.Exists(wp23UiLockPath) ? wp23UiLockPath
        : Path.Combine(root, "specification", "phase7_23", "wp23_r5_hf2_coldload_current_source_lock.json");
    if (File.Exists(wp23CurrentLockPath))
    {
        if (!v34r2VersionQualified || !v34VersionQualified)
            Fail("WP23 source lock requires both frozen V3.4/V3.4R2 provenance records");
        using var currentLockDocument = JsonDocument.Parse(File.ReadAllText(wp23CurrentLockPath));
        var currentLock = currentLockDocument.RootElement;
        var requiredBaseline = File.Exists(wp23R7f4Hf3LockPath) ? "WP23_R7F4_HF2" : File.Exists(wp23R7f4Hf2LockPath) ? "WP23_R7F4_HF1" : File.Exists(wp23R7f4Hf1LockPath) ? "WP23_R7F4" : File.Exists(wp23R7f4LockPath) ? "WP23_R7F3B" : File.Exists(wp23R7eHf1LockPath) ? "WP23_R7E" : File.Exists(wp23R7eLockPath) ? "WP23_R7D" : File.Exists(wp23R7dLockPath) ? "WP23_R7C" : File.Exists(wp23R7cLockPath) ? "WP23_R7B" : File.Exists(wp23R7bLockPath) ? "WP23_R7A" : File.Exists(wp23R7aLockPath) ? "WP23_R6" : File.Exists(wp23R6LockPath) ? "WP23_R5_HF3" : File.Exists(wp23UiLockPath) ? "WP23_R5_HF2" : "WP23_R5_HF1";
        if (currentLock.GetProperty("sourceBaseline").GetString() != requiredBaseline)
            Fail("WP23 current source lock identifies an unexpected baseline");
        using var archivedDocument = JsonDocument.Parse(File.ReadAllText(v34r2Qualification));
        var frozenR2 = archivedDocument.RootElement;
        foreach (var reviewed in frozenR2.GetProperty("approvedModifiedFiles").EnumerateArray())
        {
            var relative = reviewed.GetProperty("path").GetString() ?? "";
            var qualified = reviewed.GetProperty("qualifiedSha256").GetString() ?? "";
            var pathToReview = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(pathToReview)) Fail("missing historical V3.4R2 reviewed source: " + relative);
            var reviewedActual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pathToReview))).ToLowerInvariant();
            if (!string.Equals(reviewedActual, qualified, StringComparison.OrdinalIgnoreCase))
            {
                // Explicit forward supersession of the historical engine hash, only for
                // HF1's reviewed geometry delta. Parent hash must match the frozen archive,
                // candidate hash must match the new lock AND the complete source fingerprint below.
                bool exactHf1Delta = File.Exists(wp23R7f4Hf1LockPath) && File.Exists(wp23R7f4LockPath) &&
                    relative == "src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs" &&
                    currentLock.GetProperty("changedFiles").EnumerateArray().Any(x =>
                        x.GetProperty("path").GetString() == relative &&
                        string.Equals(x.GetProperty("parentSha256").GetString(), qualified, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.GetProperty("candidateSha256").GetString(), reviewedActual, StringComparison.OrdinalIgnoreCase));
                bool exactHf2Delta = false;
                if (File.Exists(wp23R7f4Hf2LockPath) && File.Exists(wp23R7f4Hf1LockPath) && File.Exists(wp23R7f4LockPath) &&
                    relative == "src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs")
                {
                    using var hf1Doc = JsonDocument.Parse(File.ReadAllText(wp23R7f4Hf1LockPath));
                    exactHf2Delta = hf1Doc.RootElement.GetProperty("changedFiles").EnumerateArray().Any(h =>
                        h.GetProperty("path").GetString() == relative &&
                        string.Equals(h.GetProperty("parentSha256").GetString(), qualified, StringComparison.OrdinalIgnoreCase) &&
                        currentLock.GetProperty("changedFiles").EnumerateArray().Any(x =>
                            x.GetProperty("path").GetString() == relative &&
                            string.Equals(x.GetProperty("parentSha256").GetString(), h.GetProperty("candidateSha256").GetString(), StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(x.GetProperty("candidateSha256").GetString(), reviewedActual, StringComparison.OrdinalIgnoreCase)));
                }
                bool exactHf3Delta=false;
                if(File.Exists(wp23R7f4Hf3LockPath)&&File.Exists(wp23R7f4Hf2LockPath)&&File.Exists(wp23R7f4Hf1LockPath)&&File.Exists(wp23R7f4LockPath) && relative=="src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs")
                {
                    using var h1=JsonDocument.Parse(File.ReadAllText(wp23R7f4Hf1LockPath));
                    using var h2=JsonDocument.Parse(File.ReadAllText(wp23R7f4Hf2LockPath));
                    var hash=qualified;
                    bool chain=true;
                    foreach(var doc in new[]{h1.RootElement,h2.RootElement,currentLock})
                    {
                        var delta=doc.GetProperty("changedFiles").EnumerateArray().Where(x=>x.GetProperty("path").GetString()==relative).ToArray();
                        if(delta.Length!=1||!string.Equals(delta[0].GetProperty("parentSha256").GetString(),hash,StringComparison.OrdinalIgnoreCase)){chain=false;break;}
                        hash=delta[0].GetProperty("candidateSha256").GetString()??"";
                    }
                    exactHf3Delta=chain&&string.Equals(hash,reviewedActual,StringComparison.OrdinalIgnoreCase);
                }
                if (!exactHf1Delta && !exactHf2Delta && !exactHf3Delta) Fail("historical V3.4R2 reviewed source has changed: " + relative);
            }
        }
        // D9 supersedes only the full-source and compiled-roster lock. The historical
        // V3.4R2 -> R7F4 HF3 geometry provenance checks above remain unchanged.
        var d9Path = Path.Combine(root, "specification", "phase7_23", "wp23_r7h6e4e3d9_monolithic_census.json");
        using var d9Document = File.Exists(d9Path) ? JsonDocument.Parse(File.ReadAllText(d9Path)) : null;
        var effectiveLock = d9Document is null ? currentLock : d9Document.RootElement;
        if (d9Document is not null)
        {
            const string d8Relative = "specification/phase7_23/wp23_r7h6e4e3d8_bulk_air_source_lock.json";
            var d8Path = Path.Combine(root, d8Relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(d8Path) || effectiveLock.GetProperty("sourceBaseline").GetString() != "WP23_R7H6_E4E3D8" ||
                effectiveLock.GetProperty("parentLockPath").GetString() != d8Relative ||
                !string.Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(d8Path))).ToLowerInvariant(),
                    effectiveLock.GetProperty("parentLockSha256").GetString(), StringComparison.Ordinal))
                Fail("D9 monolithic lock does not identify the frozen D8 source archive");
            using var d8Document = JsonDocument.Parse(File.ReadAllText(d8Path));
            var d8 = d8Document.RootElement;
            if (effectiveLock.GetProperty("sourceCsFileCount").GetInt32() != d8.GetProperty("sourceCsFileCount").GetInt32() ||
                effectiveLock.GetProperty("sourceCsFingerprintSha256").GetString() != d8.GetProperty("sourceCsFingerprintSha256").GetString() ||
                effectiveLock.GetProperty("concreteComponentCount").GetInt32() != d8.GetProperty("concreteComponentCount").GetInt32() ||
                !effectiveLock.GetProperty("concreteComponentTypes").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(d8.GetProperty("concreteComponentTypes").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal))
                Fail("D9 monolithic lock changes the frozen D8 source or component roster");
        }
        var b3Path = Path.Combine(root,"specification/phase7_23/wp23_r7h6e5b3_authoring_source_lock.json");
        using var b3Document = File.Exists(b3Path) ? JsonDocument.Parse(File.ReadAllText(b3Path)) : null;
        if (b3Document is not null)
        {
            var candidate=b3Document.RootElement;
            if(d9Document is null || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(b3Path))).ToLowerInvariant()!="9fc2f620c4400ed72cf226155c0bbe1318e289d3db7f41824c5369816ce81979" ||
                candidate.GetProperty("parentCensusSha256").GetString()!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(d9Path))).ToLowerInvariant() ||
                candidate.GetProperty("parentLockSha256").GetString()!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"specification/phase7_23/wp23_r7h6e4e3d9_calculation_freeze_source_lock.json")))).ToLowerInvariant() ||
                candidate.GetProperty("concreteComponentTypesSha256").GetString()!=effectiveLock.GetProperty("concreteComponentTypesSha256").GetString())
                Fail("E5B3 reviewed source/census lineage mismatch");
            effectiveLock=candidate;
        }
        var e5dPath = Path.Combine(root,"specification/phase7_23/wp23_r7h6e5d1_reporting_source_lock.json");
        using var e5dDocument = File.Exists(e5dPath) ? JsonDocument.Parse(File.ReadAllText(e5dPath)) : null;
        if (e5dDocument is not null)
        {
            var candidate=e5dDocument.RootElement;
            if(b3Document is null || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(e5dPath))).ToLowerInvariant()!="08c2e0c239816e68b0cfa74d82a920ccae3e46aab75a6d26445619b06ffabc80" ||
                candidate.GetProperty("parentAuthoringLockSha256").GetString()!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(b3Path))).ToLowerInvariant() ||
                candidate.GetProperty("parentLockSha256").GetString()!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"specification/phase7_23/wp23_r7h6e4e3d9_calculation_freeze_source_lock.json")))).ToLowerInvariant() ||
                candidate.GetProperty("concreteComponentTypesSha256").GetString()!=effectiveLock.GetProperty("concreteComponentTypesSha256").GetString() ||
                candidate.GetProperty("reviewedReportingProbeSha256").GetString()!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"tests/IVANCALC.Eaw.R7H3.Topology.Tests/Program.cs")))).ToLowerInvariant())
                Fail("E5D1 reviewed source/census/test lineage mismatch");
            effectiveLock=candidate;
        }
        var currentCsFiles = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(file => !file.Relative.Split('/').Any(segment =>
                string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(file => file.Relative, StringComparer.Ordinal).ToArray();
        var fingerprint = new StringBuilder();
        foreach (var entry in currentCsFiles)
            fingerprint.Append(entry.Relative).Append('\t')
                .Append(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.Path))).ToLowerInvariant())
                .Append('\n');
        var actualSourceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint.ToString())))
            .ToLowerInvariant();
        if (currentCsFiles.Length != effectiveLock.GetProperty("sourceCsFileCount").GetInt32() ||
            !string.Equals(actualSourceHash, effectiveLock.GetProperty("sourceCsFingerprintSha256").GetString(),
                StringComparison.OrdinalIgnoreCase))
            Fail("WP23 full production C# source fingerprint mismatch; no unreviewed changes allowed");
        if (b3Document is not null)
        {
            const string helper="<>z__ReadOnlySingleElementList`1";
            var lowered=types.Where(t=>t.FullName==helper).ToArray();
            bool shape=lowered.Length==1&&lowered[0].IsNotPublic&&lowered[0].IsSealed&&lowered[0].DeclaringType is null&&lowered[0].IsGenericTypeDefinition&&lowered[0].GetGenericArguments().Length==1;
            var expected=effectiveLock.GetProperty("sourceDefinedTypeCount").GetInt32();var expectedAssembly=effectiveLock.GetProperty("assemblyTypeCount").GetInt32();var expectedHash=effectiveLock.GetProperty("sourceTypeNamesSha256").GetString();
            bool Match(string[] raw,int count,bool helperShape){var names=raw.Where(n=>n!=helper).OrderBy(n=>n,StringComparer.Ordinal).ToArray();return helperShape&&count==expectedAssembly&&raw.Length-names.Length<=1&&names.Length==expected&&names.Distinct(StringComparer.Ordinal).Count()==expected&&Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",names)))).ToLowerInvariant()==expectedHash;}
            if(!Match(sourceTypeNames,types.Length,shape))Fail("E5B3/E5D1 normalized compiled type inventory mismatch");
            var without=sourceTypeNames.Where(n=>n!=helper).ToArray();
            if(!Match(without,expectedAssembly,true)||!Match(without.Append(helper).ToArray(),expectedAssembly,true)||Match(without.Skip(1).ToArray(),expectedAssembly,true)||Match(without.Skip(1).Append("Unexpected.Type").ToArray(),expectedAssembly,true)||Match(without.Append(helper).Append(helper).ToArray(),expectedAssembly,true)||Match(without,expectedAssembly-1,true)||Match(without,expectedAssembly,false))Fail("E5B3 census self-test failed");
            Console.WriteLine($"{(e5dDocument is null?"E5B3":"E5D1")} NORMALIZED CENSUS PASS: {expected} source names; {expectedAssembly} assembly types; negative cases PASS");
        }
        else if (d9Document is not null)
        {
            const string helper = "<>z__ReadOnlySingleElementList`1";
            var loweredHelpers = types.Where(t => t.FullName == helper).ToArray();
            var helperShapeValid = loweredHelpers.Length == 1 && loweredHelpers[0].IsNotPublic &&
                loweredHelpers[0].IsSealed && loweredHelpers[0].DeclaringType is null &&
                loweredHelpers[0].IsGenericTypeDefinition && loweredHelpers[0].GetGenericArguments().Length == 1;
            var expectedAssemblyCount = effectiveLock.GetProperty("assemblyTypeCount").GetInt32();
            var expectedRawCount = effectiveLock.GetProperty("sourceDefinedTypeCount").GetInt32();
            var expectedRawHash = effectiveLock.GetProperty("sourceTypeNamesSha256").GetString() ?? "";
            if (!MatchesD9CompiledCensus(sourceTypeNames, types.Length, helperShapeValid,
                expectedAssemblyCount, expectedRawCount, expectedRawHash))
                Fail("WP23 D9 normalized compiled type inventory mismatch; set EAW_DUMP_SOURCE_TYPES=1 for diagnostics");
            var helperMarkedGenerated = loweredHelpers[0].IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false);
            Console.WriteLine($"E5A HF1 LOWERING HELPER: {helper}; CompilerGeneratedAttribute={helperMarkedGenerated}; shape=PASS");
            Console.WriteLine("E5A HF1 NORMALIZED CENSUS PASS: 3083 names; SHA256=c39a7f3211230568e942e3b6b3bd30adbd6e4e51d2d7bc749cc37a60c835d25b");
            // Targeted regression against both observed raw classifier outcomes and
            // deliberate tampering; runs on the real compiled D9 inventory.
            var withoutHelper = sourceTypeNames.Where(n => n != helper).ToArray();
            var withHelper = withoutHelper.Append(helper).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            bool Check(string[] names, int count = 5585, bool shape = true) =>
                MatchesD9CompiledCensus(names, count, shape, expectedAssemblyCount, expectedRawCount, expectedRawHash);
            var renamed = withoutHelper.Skip(1).Append("Unexpected.Type").ToArray();
            var duplicated = withoutHelper.Skip(1).Append(withoutHelper[1]).ToArray();
            if (!Check(withHelper) || !Check(withoutHelper) || Check(renamed) || Check(duplicated) ||
                Check(withoutHelper.Skip(1).ToArray()) || Check(withoutHelper.Append("Unexpected.Type").ToArray()) ||
                Check(withoutHelper, 5584) || Check(withoutHelper, shape: false))
                Fail("E5A HF1 compiled census normalization self-test failed");
            Console.WriteLine("E5A HF1 CENSUS SELF-TEST PASS: 2 accepted classification variants; 6 rejected tamper cases");
        }
        else if (types.Length != effectiveLock.GetProperty("assemblyTypeCount").GetInt32() ||
            sourceTypeNames.Length != effectiveLock.GetProperty("sourceDefinedTypeCount").GetInt32() ||
            !string.Equals(sourceTypeNameHash, effectiveLock.GetProperty("sourceTypeNamesSha256").GetString(),
                StringComparison.OrdinalIgnoreCase))
            Fail("WP23 source-defined compiled type inventory mismatch");
        var approvedComponents = effectiveLock.GetProperty("concreteComponentTypes")
            .EnumerateArray().Select(item => item.GetString() ?? "")
            .OrderBy(item => item, StringComparer.Ordinal).ToArray();
        if (approvedComponents.Length != effectiveLock.GetProperty("concreteComponentCount").GetInt32() ||
            approvedComponents.Distinct(StringComparer.Ordinal).Count() != approvedComponents.Length ||
            !approvedComponents.SequenceEqual(componentTypes, StringComparer.Ordinal))
            Fail("WP23 exact Grasshopper component roster mismatch");
        var actualComponentHash = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(string.Join("\n", componentTypes)))).ToLowerInvariant();
        if (!string.Equals(actualComponentHash, effectiveLock.GetProperty("concreteComponentTypesSha256").GetString(),
            StringComparison.OrdinalIgnoreCase))
            Fail("WP23 Grasshopper component roster checksum mismatch");
        if (sourceTypeNames.Count(x => x == v33NewComponentType) != 1 ||
            sourceTypeNames.Count(x => x == v33r2NewComponentType) != 1)
            Fail("legacy V3.3/V3.3R2 export component identity has changed");
        var currentStage = effectiveLock.GetProperty("stage").GetString() ?? "WP23";
        Console.WriteLine(currentStage + " FULL SOURCE FINGERPRINT PASS: " + currentCsFiles.Length + " C# files");
        Console.WriteLine(currentStage + " COMPILED ROSTER PASS: " + sourceTypeNames.Length +
            " source-defined types; " + componentTypes.Length + " Grasshopper components");
    }
    else
    {
    if (string.Equals(censusPath, performanceP4Census, StringComparison.Ordinal) &&
        File.Exists(p41Qualification))
    {
        using var qualificationDoc = JsonDocument.Parse(File.ReadAllText(p41Qualification));
        var q = qualificationDoc.RootElement;
        if (v34r2VersionQualified)
        {
            // V3.4R2 extends frozen V3.4 with exactly one reviewed production
            // source edit: curved WWR bands no longer block one another by
            // previous automatically generated preview Brep bounding boxes.
            if (!v34VersionQualified)
                Fail("V3.4R2 requires the frozen V3.4 source qualification");
            using var previousDoc = JsonDocument.Parse(File.ReadAllText(v34Qualification));
            if (!string.Equals(previousDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString(),
                    q.GetProperty("previousSourceCsFingerprintSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.4R2 source provenance must match frozen V3.4");
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            const string engineRelative = "src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs";
            if (deltas.Length != 1 || deltas[0].GetProperty("path").GetString() != engineRelative)
                Fail("V3.4R2 must approve exactly the Building Creator curved-band mask fix");
            var enginePath = Path.Combine(root, engineRelative.Replace('/', Path.DirectorySeparatorChar));
            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(enginePath))).ToLowerInvariant();
            if (!string.Equals(actual, deltas[0].GetProperty("qualifiedSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.4R2 reviewed curved-window source changed");
            var engineSource = File.ReadAllText(enginePath);
            if (!engineSource.Contains("x.HostBoundaryId == facade.Id && x.Manual &&", StringComparison.Ordinal) ||
                engineSource.Contains("blockers.Add(patch.PreviewGeometry)", StringComparison.Ordinal) ||
                !engineSource.Contains("BC_WINDOW_MASK_CAPACITY_SHORTFALL", StringComparison.Ordinal) ||
                !engineSource.Contains("BC_WINDOW_ZONE_ALLOCATION_MISMATCH", StringComparison.Ordinal))
                Fail("V3.4R2 must retain true manual blockers and fail-closed spatial capacity diagnostics");
            if (sourceTypeNames.Length != 2585 || componentTypes.Count(x => x == v33r2NewComponentType) != 1)
                Fail("V3.4R2 changed source-defined GH component roster");
        }
        else if (v34VersionQualified)
        {
            // V3.4 extends V3.3R2 with exactly one reviewed production source
            // edit. The entire historical V3.3R2 qualification remains frozen.
            if (!v33r2VersionQualified || !v33r1VersionQualified || !v33VersionQualified)
                Fail("V3.4 requires all historical source qualifications through V3.3R2");
            using var priorDoc = JsonDocument.Parse(File.ReadAllText(v33r2Qualification));
            if (!string.Equals(priorDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString(),
                    q.GetProperty("previousSourceCsFingerprintSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.4 provenance does not reference the V3.3R2 frozen source lock");
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            const string sourcePath = "src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs";
            if (deltas.Length != 1 || deltas[0].GetProperty("path").GetString() != sourcePath)
                Fail("V3.4 must approve only the Result Export source modification");
            var reviewedFilePath = Path.Combine(root, sourcePath.Replace('/', Path.DirectorySeparatorChar));
            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(reviewedFilePath))).ToLowerInvariant();
            if (!string.Equals(actual, deltas[0].GetProperty("qualifiedSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.4 reviewed production source SHA-256 mismatch");
            if (!string.Equals(q.GetProperty("approvedV33AddedType").GetString(), v33NewComponentType, StringComparison.Ordinal) ||
                !string.Equals(q.GetProperty("approvedV33R2AddedType").GetString(), v33r2NewComponentType, StringComparison.Ordinal))
                Fail("V3.4 changed approved GH component identities");
            if (sourceTypeNames.Length != 2585 ||
                componentTypes.Count(x => x == v33r2NewComponentType) != 1)
                Fail("V3.4 unexpectedly changed source-defined component roster");
        }
        else if (v33r2VersionQualified)
        {
            // V3.3R2 keeps all historical source qualifications immutable, while
            // adding exactly one new visible GH component and five reviewed edits.
            if (!v33r1VersionQualified || !v33VersionQualified || !v32r3VersionQualified ||
                !v32r2VersionQualified || !v31VersionQualified)
                Fail("V3.3R2 requires all frozen historical qualifications through V3.3R1");
            using var priorDoc = JsonDocument.Parse(File.ReadAllText(v33r1Qualification));
            if (!string.Equals(priorDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString(),
                    q.GetProperty("previousSourceCsFingerprintSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.3R2 provenance does not match the frozen V3.3R1 source lock");
            if (!string.Equals(q.GetProperty("approvedV33AddedType").GetString(), v33NewComponentType, StringComparison.Ordinal) ||
                !string.Equals(q.GetProperty("approvedV33R2AddedType").GetString(), v33r2NewComponentType, StringComparison.Ordinal))
                Fail("V3.3R2 changed the approved export component identities");
            var expected = new[]
            {
                "src/IVANCALC.Eaw.BuildingIntegration/Validation/HourlyValidationTrace.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs",
                "src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs",
                "src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs",
            };
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            var declared = deltas.Select(x=>x.GetProperty("path").GetString() ?? string.Empty).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if (!declared.SequenceEqual(expected, StringComparer.Ordinal))
                Fail("V3.3R2 must enumerate exactly five reviewed source edits");
            foreach (var delta in deltas)
            {
                var relative = delta.GetProperty("path").GetString() ?? string.Empty;
                var reviewedFilePath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(reviewedFilePath)) Fail("Missing V3.3R2 reviewed source: " + relative);
                var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(reviewedFilePath))).ToLowerInvariant();
                if (!string.Equals(actual, delta.GetProperty("qualifiedSha256").GetString(), StringComparison.Ordinal))
                    Fail("V3.3R2 altered a reviewed source without qualification: " + relative);
            }
            if (sourceTypeNames.Length != 2585 ||
                sourceTypeNames.Count(x => x==v33NewComponentType)!=1 ||
                sourceTypeNames.Count(x => x==v33r2NewComponentType)!=1 ||
                componentTypes.Count(x => x==v33r2NewComponentType)!=1)
                Fail("V3.3R2 must add exactly one new Result Export V3 component type");
        }
        else if (v33r1VersionQualified)
        {
            // V3.3R1 changes only the two Trace Settings input defaults.
            // The previous V3.3 qualification remains byte-for-byte immutable.
            if (!v33VersionQualified || !v32r3VersionQualified || !v32r2VersionQualified || !v31VersionQualified)
                Fail("V3.3R1 requires all frozen V3.3/V3.2R3/V3.2R2/V3.1 qualifications");
            using var priorDoc = JsonDocument.Parse(File.ReadAllText(v33Qualification));
            if (!string.Equals(priorDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString(),
                    q.GetProperty("previousSourceCsFingerprintSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.3R1 source qualification does not match frozen V3.3 provenance");
            if (!string.Equals(q.GetProperty("approvedV33AddedType").GetString(), v33NewComponentType, StringComparison.Ordinal))
                Fail("V3.3R1 must preserve the V3.3 Result Export V2 type");
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            const string traceSourcePath = "src/IVANCALC.Eaw.Grasshopper/Components/Results/HourlyTraceComponents.cs";
            if (deltas.Length != 1 || !string.Equals(deltas[0].GetProperty("path").GetString(), traceSourcePath, StringComparison.Ordinal))
                Fail("V3.3R1 must approve only the Trace Settings source file");
            // The original V3.3 approved production files must remain frozen.
            foreach (var delta in priorDoc.RootElement.GetProperty("approvedModifiedFiles").EnumerateArray())
            {
                var relative = delta.GetProperty("path").GetString() ?? string.Empty;
                var sourcePath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath))).ToLowerInvariant();
                if (!string.Equals(actual, delta.GetProperty("qualifiedSha256").GetString(), StringComparison.Ordinal))
                    Fail("V3.3R1 altered an immutable V3.3 source file: " + relative);
            }
            var traceFile = Path.Combine(root, traceSourcePath.Replace('/', Path.DirectorySeparatorChar));
            var observed = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(traceFile))).ToLowerInvariant();
            if (!string.Equals(observed, deltas[0].GetProperty("qualifiedSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.3R1 Trace Settings source changed outside approved qualification");
            if (sourceTypeNames.Length != 2584 || sourceTypeNames.Count(x => x == v33NewComponentType) != 1 ||
                componentTypes.Count(x => x == v33NewComponentType) != 1)
                Fail("V3.3R1 must preserve V3.3 source types and component roster");
        }
        else if (v33VersionQualified)
        {
            // V3.3 is strictly additive to the frozen V3.2R3 source qualification;
            // it may introduce exactly one new GH export component type and only
            // the four reviewed production files listed in its manifest.
            if (!v32r3VersionQualified || !v32r2VersionQualified || !v31VersionQualified)
                Fail("V3.3 requires the historical V3.2R3, V3.2R2 and V3.1 source qualifications");
            using var priorDoc = JsonDocument.Parse(File.ReadAllText(v32r3Qualification));
            if (!string.Equals(priorDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString(),
                    q.GetProperty("previousSourceCsFingerprintSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.3 source qualification does not match frozen V3.2R3 provenance");
            if (!string.Equals(q.GetProperty("approvedV33AddedType").GetString(), v33NewComponentType, StringComparison.Ordinal))
                Fail("V3.3 new component type is not the approved export component");
            var expectedModifiedFiles = new[]
            {
                "src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs",
                "src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs",
                "src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs"
            };
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            var declared = deltas.Select(x => x.GetProperty("path").GetString() ?? string.Empty)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (!declared.SequenceEqual(expectedModifiedFiles, StringComparer.Ordinal))
                Fail("V3.3 source qualification requires exactly four reviewed source edits");
            foreach (var delta in deltas)
            {
                var relative = delta.GetProperty("path").GetString() ?? string.Empty;
                var sourcePath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(sourcePath)) Fail("V3.3 reviewed source missing: " + relative);
                var actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath))).ToLowerInvariant();
                if (!string.Equals(actualHash, delta.GetProperty("qualifiedSha256").GetString(), StringComparison.Ordinal))
                    Fail("V3.3 reviewed source changed: " + relative);
            }
            if (sourceTypeNames.Length != 2584 || sourceTypeNames.Count(x => x == v33NewComponentType) != 1)
                Fail("V3.3 must add exactly the approved Result Export V2 source-defined type");
            if (componentTypes.Count(x => x == v33NewComponentType) != 1)
                Fail("V3.3 approved Result Export V2 component not in Grasshopper census");
        }
        else if (v32r3VersionQualified)
        {
            // V3.2R3 is a new reviewed source baseline. V3.2R2 and V3.1 remain immutable.
            if (!v32r2VersionQualified || !v31VersionQualified)
                Fail("V3.2R3 requires the historical V3.2R2 and V3.1 source qualifications");
            using var priorDoc = JsonDocument.Parse(File.ReadAllText(v32r2Qualification));
            if (!string.Equals(priorDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString(),
                    q.GetProperty("previousSourceCsFingerprintSha256").GetString(), StringComparison.Ordinal))
                Fail("V3.2R3 source qualification does not match frozen V3.2R2 provenance");
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            var expectedModifiedFiles = new[]
            {
                "src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs",
                "src/IVANCALC.Eaw.Grasshopper.Contracts/GrasshopperContractCatalog.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Results/HourlyTraceComponents.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs",
                "src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs"
            };
            var declaredFiles = deltas.Select(x => x.GetProperty("path").GetString() ?? string.Empty)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (!declaredFiles.SequenceEqual(expectedModifiedFiles, StringComparer.Ordinal))
                Fail("V3.2R3 source qualification must enumerate exactly six reviewed changes relative to V3.1");
            foreach (var delta in deltas)
            {
                var relative = delta.GetProperty("path").GetString() ?? string.Empty;
                var sourcePath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(sourcePath)) Fail("V3.2R3 reviewed source missing: " + relative);
                var qualifiedHash = delta.GetProperty("qualifiedSha256").GetString();
                var actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath))).ToLowerInvariant();
                if (!string.Equals(qualifiedHash, actualHash, StringComparison.Ordinal))
                    Fail("V3.2R3 reviewed source changed: " + relative);
            }
        }
        else if (v32r2VersionQualified)
        {
            // Validate provenance against the historical lock, without editing it.
            if (!v31VersionQualified)
                Fail("V3.2R2 requires the historical V3.1 source qualification");
            using var priorDoc = JsonDocument.Parse(File.ReadAllText(v31Qualification));
            var originalFingerprint = priorDoc.RootElement.GetProperty("sourceCsFingerprintSha256").GetString();
            var declaredBaseline = q.GetProperty("previousSourceCsFingerprintSha256").GetString();
            if (!string.Equals(originalFingerprint, declaredBaseline, StringComparison.Ordinal))
                Fail("V3.2R2 source qualification does not match frozen V3.1 provenance");
            var deltas = q.GetProperty("approvedModifiedFiles").EnumerateArray().ToArray();
            var expectedModifiedFiles = new[]
            {
                "src/IVANCALC.Eaw.Grasshopper.Contracts/GrasshopperContractCatalog.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Results/HourlyTraceComponents.cs",
                "src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs"
            };
            var declaredFiles = deltas.Select(x => x.GetProperty("path").GetString() ?? string.Empty)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (!declaredFiles.SequenceEqual(expectedModifiedFiles, StringComparer.Ordinal))
                Fail("V3.2R2 source qualification must enumerate exactly the three reviewed edits");
            foreach (var delta in deltas)
            {
                var relative = delta.GetProperty("path").GetString() ?? string.Empty;
                var sourcePath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(sourcePath)) Fail("V3.2R2 reviewed source is missing: " + relative);
                var qualifiedHash = delta.GetProperty("qualifiedSha256").GetString();
                var actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath))).ToLowerInvariant();
                if (!string.Equals(qualifiedHash, actualHash, StringComparison.Ordinal))
                    Fail("V3.2R2 reviewed source changed: " + relative);
            }
        }
        var srcRoot = Path.Combine(root, "src");
        var csFiles = Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(item => !item.Relative.Split('/').Any(segment =>
                string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(item => item.Relative, StringComparer.Ordinal)
            .ToArray();
        if (csFiles.Length != q.GetProperty("sourceCsFileCount").GetInt32())
            Fail($"P4 source-locked census file count differs: expected {q.GetProperty("sourceCsFileCount").GetInt32()}, found {csFiles.Length}");
        var text = new StringBuilder();
        foreach (var file in csFiles)
        {
            var fileHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file.Path))).ToLowerInvariant();
            text.Append(file.Relative).Append('\t').Append(fileHash).Append('\n');
        }
        var actualFingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
        var expectedFingerprint = q.GetProperty("sourceCsFingerprintSha256").GetString() ?? string.Empty;
        if (!string.Equals(actualFingerprint, expectedFingerprint, StringComparison.Ordinal))
            Fail($"P4 source-locked C# fingerprint differs: expected {expectedFingerprint}, found {actualFingerprint}; no unreviewed source changes permitted");
        // V3 adds anonymous JSON projections inside existing types. These create
        // CompilerGenerated metadata types, but must not add ANY user-defined types.
        // The exact source fingerprint + exact named-type roster remain mandatory.
        if ((!v3VersionQualified && types.Length != q.GetProperty("p4ExpectedAssemblyTypeCount").GetInt32()) ||
            sourceTypeNames.Length != q.GetProperty("p4ExpectedSourceTypeCount").GetInt32())
            Fail("P4 source-locked compiled type counts changed");
        qualifiedP41P3Hash = q.GetProperty("p3Hf51ObservedRosterSha256").GetString();
        if (q.GetProperty("p3Hf51ObservedRosterCount").GetInt32() != 2582 ||
            !string.Equals(q.GetProperty("approvedP4AddedType").GetString(),
                "IVANCALC.Epb.Iso52016.Iso52016HourlySolver+MatrixWorkspace", StringComparison.Ordinal))
            Fail("P4 source-locked qualification manifest is inconsistent");
        Console.WriteLine((v34r2VersionQualified ? "V3.4R2" : v34VersionQualified ? "V3.4" : v33r2VersionQualified ? "V3.3R2" : v33r1VersionQualified ? "V3.3R1" : v33VersionQualified ? "V3.3" : v32r3VersionQualified ? "V3.2R3" : v32r2VersionQualified ? "V3.2R2" : v31VersionQualified ? "V3.1" : v3VersionQualified ? "V3.0" : p42VersionQualified ? "P4.2" : "P4.1") + " FULL SOURCE FINGERPRINT PASS: " + csFiles.Length + " production C# files; version-qualified inventory enabled");
    }
    // P4 adds exactly one source-defined per-zone workspace. Its type is frozen
    // as an additive delta to the already accepted P3 inventory. The complete
    // P3 SHA, and then the J6 SHA after subtracting the four P3 types, must
    // be recovered. This is stronger than updating a count or trusting a new
    // hash without checking which type names actually changed.
    if (string.Equals(censusPath, performanceP3Census, StringComparison.Ordinal) ||
        string.Equals(censusPath, performanceP4Census, StringComparison.Ordinal))
    {
        using var p3CensusDoc = JsonDocument.Parse(File.ReadAllText(performanceP3Census));
        var p3Root = p3CensusDoc.RootElement;
        var p3SourceTypeNames = v33VersionQualified
            ? sourceTypeNames.Where(x => x != v33NewComponentType &&
                                         (!v33r2VersionQualified || x != v33r2NewComponentType)).ToArray()
            : sourceTypeNames;
        if (string.Equals(censusPath, performanceP4Census, StringComparison.Ordinal))
        {
            var approvedP4 = censusRoot.GetProperty("addedP4SourceTypeNames")
                .EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray();
            if (approvedP4.Length != 1 || string.IsNullOrWhiteSpace(approvedP4[0]) ||
                !string.Equals(approvedP4[0], "IVANCALC.Epb.Iso52016.Iso52016HourlySolver+MatrixWorkspace", StringComparison.Ordinal))
                Fail("P4 source delta must contain exactly the approved per-zone LU workspace type");
            if (sourceTypeNames.Count(x => string.Equals(x, approvedP4[0], StringComparison.Ordinal)) != 1)
                Fail("P4 per-zone LU workspace missing or duplicated");
            p3SourceTypeNames = p3SourceTypeNames.Where(x => !string.Equals(x, approvedP4[0], StringComparison.Ordinal)).ToArray();
            var p3ExpectedCount = p3Root.GetProperty("sourceTypeCount").GetInt32();
            var p3ExpectedHash = qualifiedP41P3Hash ?? (p3Root.GetProperty("sourceTypeNamesSha256").GetString() ?? string.Empty);
            var actualP3Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", p3SourceTypeNames)))).ToLowerInvariant();
            if (p3SourceTypeNames.Length != p3ExpectedCount ||
                !string.Equals(actualP3Hash, p3ExpectedHash, StringComparison.OrdinalIgnoreCase))
                Fail($"P4 delta is not exactly one new type: P3 expected count={p3ExpectedCount}, SHA={p3ExpectedHash}; recovered count={p3SourceTypeNames.Length}, SHA={actualP3Hash}");
            Console.WriteLine(qualifiedP41P3Hash is null ? "P4 THERMAL SOURCE DELTA PASS: one workspace type; exact P3 historical roster preserved" : (v34r2VersionQualified ? "V3.4R2" : v34VersionQualified ? "V3.4" : v33r2VersionQualified ? "V3.3R2" : v33r1VersionQualified ? "V3.3R1" : v33VersionQualified ? "V3.3" : v32r3VersionQualified ? "V3.2R3" : v32r2VersionQualified ? "V3.2R2" : v31VersionQualified ? "V3.1" : v3VersionQualified ? "V3.0" : p42VersionQualified ? "P4.2" : "P4.1") + " THERMAL SOURCE DELTA PASS: one workspace type; exact P3 Hotfix5.1 version-qualified roster preserved");
        }
        var p3Types = p3Root.GetProperty("addedSourceTypeNames")
            .EnumerateArray()
            .Select(x => x.GetString() ?? string.Empty)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        if (p3Types.Length != 4 || p3Types.Any(string.IsNullOrWhiteSpace) ||
            p3Types.Distinct(StringComparer.Ordinal).Count() != p3Types.Length)
            Fail("P3 frozen source-type delta must contain exactly four unique names");
        foreach (var expectedType in p3Types)
            if (p3SourceTypeNames.Count(x => string.Equals(x, expectedType, StringComparison.Ordinal)) != 1)
                Fail("P3 required monthly source type missing/duplicated: " + expectedType);
        var p3Set = new HashSet<string>(p3Types, StringComparer.Ordinal);
        var legacyTypeNames = p3SourceTypeNames.Where(x => !p3Set.Contains(x)).ToArray();
        var baselineCount = p3Root.GetProperty("baselineSourceTypeCount").GetInt32();
        var baselineHash = p3Root.GetProperty("baselineSourceTypeNamesSha256").GetString() ?? string.Empty;
        var legacyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", legacyTypeNames)))).ToLowerInvariant();
        if (legacyTypeNames.Length != baselineCount)
            Fail($"P3/J6 source roster count mismatch: expected {baselineCount}, found {legacyTypeNames.Length}");
        if (qualifiedP41P3Hash is null)
        {
            if (!string.Equals(legacyHash, baselineHash, StringComparison.OrdinalIgnoreCase))
                Fail($"P3/J6 frozen source roster mismatch: expected count={baselineCount}, SHA={baselineHash}; found count={legacyTypeNames.Length}, SHA={legacyHash}; run EAW_DUMP_SOURCE_TYPES=1");
            Console.WriteLine("P3 MONTHLY SOURCE DELTA PASS: 4 approved types; J6 source roster preserved (" + baselineCount + " types)");
        }
        else
        {
            // Historical J6 and P3 inventories are archival immutable records of a
            // different earlier source revision. The current full P3-HF5.1 roster
            // SHA and all checked-in P4.1 source bytes have been verified instead.
            // Do not claim that the historical SHA was recovered.
            Console.WriteLine((v34r2VersionQualified ? "V3.4R2" : v34VersionQualified ? "V3.4" : v33r2VersionQualified ? "V3.3R2" : v33r1VersionQualified ? "V3.3R1" : v33VersionQualified ? "V3.3" : v32r3VersionQualified ? "V3.2R3" : v32r2VersionQualified ? "V3.2R2" : v31VersionQualified ? "V3.1" : v3VersionQualified ? "V3.0" : p42VersionQualified ? "P4.2" : "P4.1") + " VERSIONED SOURCE INVENTORY PASS: four P3 types and one P4 workspace; " +
                baselineCount + " legacy types; historical J6 checksum remains archival (" + baselineHash + ")");
        }
    }

    if (censusRoot.TryGetProperty("sourceTypeNamesSha256", out var inventoryHashProperty))
    {
        var expectedHash = inventoryHashProperty.GetString() ?? string.Empty;
        var historicalNames = v33VersionQualified
            ? sourceTypeNames.Where(x => x != v33NewComponentType &&
                                         (!v33r2VersionQualified || x != v33r2NewComponentType)).ToArray()
            : sourceTypeNames;
        var historicalHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", historicalNames)))).ToLowerInvariant();
        if (!string.Equals(expectedHash, historicalHash, StringComparison.OrdinalIgnoreCase))
            Fail($"source-defined historic roster SHA256 differs: expected {expectedHash}, found {historicalHash}; set EAW_DUMP_SOURCE_TYPES=1 for diagnostics");
    }

    if (censusRoot.TryGetProperty("sourceTypeCount", out var sourceTypeCountProperty))
    {
        var declaredSourceTypeCount = sourceTypeCountProperty.GetInt32() + (v33VersionQualified ? 1 : 0) + (v33r2VersionQualified ? 1 : 0);
        if (sourceDefinedTypes.Length != declaredSourceTypeCount)
            Fail($"cumulative monolithic source-defined type count differs: expected {declaredSourceTypeCount}, found {sourceDefinedTypes.Length} (raw assembly types: {types.Length})");
    }
    else if (types.Length != declaredAssemblyTypeCount)
    {
        Fail($"cumulative monolithic assembly type count differs: expected {declaredAssemblyTypeCount}, found {types.Length}");
    }
    var originalDeclaredCount = censusRoot.GetProperty("concreteComponentCount").GetInt32();
    if (originalDeclaredCount != expectedComponentTypes.Length)
        Fail($"cumulative monolithic census count mismatch: declared {originalDeclaredCount}, listed {expectedComponentTypes.Length}");
    if (v33VersionQualified)
        expectedComponentTypes = expectedComponentTypes.Append(v33NewComponentType)
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
    if (v33r2VersionQualified)
        expectedComponentTypes = expectedComponentTypes.Append(v33r2NewComponentType)
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
    var declaredCount = originalDeclaredCount + (v33VersionQualified ? 1 : 0) + (v33r2VersionQualified ? 1 : 0);
    if (expectedComponentTypes.Distinct(StringComparer.Ordinal).Count() != expectedComponentTypes.Length)
        Fail("cumulative monolithic census contains duplicate component type names");

    var missing = expectedComponentTypes.Except(componentTypes, StringComparer.Ordinal).ToArray();
    var unexpected = componentTypes.Except(expectedComponentTypes, StringComparer.Ordinal).ToArray();
    if (missing.Length != 0 || unexpected.Length != 0)
        Fail($"cumulative monolithic component census differs. Missing=[{string.Join(", ", missing)}]; Unexpected=[{string.Join(", ", unexpected)}]");
    if (componentCount != declaredCount)
        Fail($"cumulative monolithic component count differs: expected {declaredCount}, found {componentCount}");

    } // End historical source qualification path.

    // The palette can hide compatibility nodes, but cannot remove their types or frozen GUIDs.
    foreach (var (fullName, expectedGuid) in new (string FullName, Guid Guid)[]
    {
        ("IVANCALC.Eaw.Grasshopper.Components.BuildingPhysicsPresetComponent", new Guid("F31A35E9-7E65-4A53-9E1C-D92A20BB2D01")),
        ("IVANCALC.Eaw.Grasshopper.Components.PhysicsOverrideComponent", new Guid("B7ABAC33-92F4-45FA-9F19-8F9888446575")),
        ("IVANCALC.Eaw.Grasshopper.Components.ActivelyVentilatedFacadeStateComponent", new Guid("A719B7E3-9E4C-4B7F-9C49-719000000001")),
        ("IVANCALC.Eaw.Grasshopper.Components.ActivelyVentilatedFacadeControlComponent", new Guid("A719B7E3-9E4C-4B7F-9C49-719000000002")),
        ("IVANCALC.Eaw.Grasshopper.Components.AdaptiveControlSignalsComponent", new Guid("A7200002-9E4C-4B7F-9C49-720000000002")),
    })
    {
        var componentType = types.SingleOrDefault(x => x.FullName == fullName);
        if (componentType is null) Fail("hidden compatibility component missing: " + fullName);
        var component = Activator.CreateInstance(componentType!) as GH_Component;
        if (component is null) Fail("hidden compatibility component cannot be created: " + fullName);
        if (component!.Exposure != GH_Exposure.hidden)
            Fail("component must be hidden from palette: " + fullName);
        if (component!.ComponentGuid != expectedGuid)
            Fail("compatibility GUID changed: " + fullName);
    }
    var managerType = types.SingleOrDefault(x => x.FullName == "IVANCALC.Eaw.Grasshopper.Components.ZoneManagerComponent");
    if (managerType is null || Activator.CreateInstance(managerType) is not GH_Component manager || manager.Exposure == GH_Exposure.hidden)
        Fail("Zone Manager must remain directly available in GH palette");

    var priorityType = types.SingleOrDefault(x => x.FullName == "IVANCALC.Eaw.Grasshopper.Assembly.EawAssemblyPriority");
    if (priorityType is null) Fail("EawAssemblyPriority type missing");
    var priority = Activator.CreateInstance(priorityType!);
    var result = priorityType!.GetMethod("PriorityLoad")!.Invoke(priority, null)?.ToString();
    if (!string.Equals(result, "Proceed", StringComparison.Ordinal)) Fail("PriorityLoad returned " + (result ?? "<null>"));

    Console.WriteLine("MONOLITHIC GHA COLD-LOAD PASS");
    Console.WriteLine("Types: " + types.Length);
    Console.WriteLine("Source-defined types: " + sourceDefinedTypes.Length);
    Console.WriteLine("Source-defined roster SHA-256: " + sourceTypeNameHash);
    Console.WriteLine("Concrete GH components: " + componentCount);
    Console.WriteLine("External IVANCALC assembly references: 0");
    Console.WriteLine("PriorityLoad: " + result);
    return;
}

Fail("unknown mode: " + args[0]);
