using System.IO.Compression;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Analysis.Contracts;
using IVANCALC.Epb.Core.Building;

var checks = 0;
var failures = new List<string>();
void Check(bool ok, string name)
{
    checks++;
    if (!ok) failures.Add(name);
}

var legacy = new EawResultExportComponent();
var updated = new EawResultExportV2Component();
var newest = new EawResultExportV3Component();
Check(legacy.ComponentGuid == new Guid("61b34f69-9138-5c55-995f-84609f03baab"), "legacy GUID frozen");
Check(legacy.Params.Input[6].Name == "Model", "legacy slot 6 preserved");
Check(legacy.Exposure == GH_Exposure.hidden && updated.Exposure == GH_Exposure.hidden && newest.Exposure == GH_Exposure.primary, "new component replaces legacy in palette");
Check(updated.ComponentGuid == new Guid("7e0f20a9-b169-5ae8-9f38-90d53c5eb739"), "new stable GUID");
Check(updated.Params.Input[0].Name == "Result" && updated.Params.Input[1].Name == "Model" && updated.Params.Input[2].Name == "Format", "Model slot 1");
Check(updated.Params.Input[5].Name == "Run" && updated.Params.Input[6].Name == "Validation Trace", "V2 compatibility ports preserved");
Check(newest.ComponentGuid != updated.ComponentGuid && newest.ComponentGuid != legacy.ComponentGuid, "new V3 export GUID");
Check(newest.Params.Input.Count == 10 && newest.Params.Input[0].Name == "Result" &&
      newest.Params.Input[1].Name == "Model" && newest.Params.Input[2].Name == "Validation Trace", "V3 first three ports Result Model Trace");
Check(newest.Params.Input[3].Name == "Format" && newest.Params.Input[4].Name == "Path" &&
      newest.Params.Input[6].Name == "Run", "V3 Format Path and Run index");

// V3.3R1 regression: -1 is the actual Grasshopper PersistentData default,
// not merely a local value inside SolveInstance. Legacy unconnected ports are optional.
var traceSettings = new EawHourlyTraceSettingsComponent();
Check(traceSettings.Params.Input.Count == 8, "Trace Settings ports remain unchanged");
Check(traceSettings.Params.Input[4].Name == "Start Step" && traceSettings.Params.Input[5].Name == "End Step", "Trace step port ordering unchanged");
Check(traceSettings.Params.Input[4].Optional && traceSettings.Params.Input[5].Optional, "Trace step ports optional");
Check(traceSettings.Params.Input[4] is GH_BuiltinParam startP && Equals(startP.DefaultValue, -1) &&
      traceSettings.Params.Input[5] is GH_BuiltinParam endP && Equals(endP.DefaultValue, -1),
    "Trace Start/End PersistentData defaults are both -1");
var traceDa = new GH_TestDataAccess().WithInput(0, "BASIC").WithInput(1, "AUTO");
traceSettings.TestSolve(traceDa);
Check(traceDa.Data.TryGetValue(0, out var resolvedTrace) &&
      resolvedTrace is EawHourlyTraceSettings settingsDefault &&
      settingsDefault.StartStep is null && settingsDefault.EndStep is null,
    "Trace without connected bounds resolves to entire simulation");
var traceBounded = new GH_TestDataAccess().WithInput(0, "BASIC").WithInput(1, "AUTO")
    .WithInput(4, 2).WithInput(5, 15);
traceSettings.TestSolve(traceBounded);
Check(traceBounded.Data.TryGetValue(0, out var boundedTrace) &&
      boundedTrace is EawHourlyTraceSettings settingsBounded &&
      settingsBounded.StartStep == 2 && settingsBounded.EndStep == 15,
    "Trace explicit range preserved");


foreach (var workflowId in new[] { "AT2025_ENERGIEAUSWEIS", "HOURLY_BUILDING_SIMULATION" })
{
    var def = EawWorkflowBuilder.Resolve(workflowId);
    Check(EawWorkflowBuilder.Validate(def).IsValid, $"{workflowId} structurally valid");
    Check(def.Nodes.Count(n => n.ComponentId == "eaw.result.export.v3") == 1, $"{workflowId} new export node");
    Check(def.Links.Any(l => l.From == "model" && l.To == "export" && l.Input == "Model"), $"{workflowId} source model wire");
    Check(def.Links.Any(l => l.From == "calculate" && l.To == "export" && l.Input == "Result"), $"{workflowId} result wire");
    Check(def.Links.Any(l => l.From == "calculate" && l.To == "export" &&
          l.Output == "Validation Trace" && l.Input == "Validation Trace"), $"{workflowId} optional Calculate trace wire");
    Check(!def.Nodes.Any(n => n.ComponentId.Contains("trace-settings", StringComparison.OrdinalIgnoreCase)), $"{workflowId} no Trace Settings");
}

var output = Path.Combine(Path.GetTempPath(), "epb-v33-export-" + Guid.NewGuid().ToString("N"));
var file = Path.Combine(output, "eaw-evidence-bundle.zip");
try
{
    var source = new EawModel("Source model", "SOURCE_EPB_FINGERPRINT", false);
    var data = new EawCalculationResultData("0.7.23", "DERIVED_EPWMONTHLY_EXECUTION", "CALC_RUN_001",
        "Completed", DateTimeOffset.UtcNow, false, false, "NWG", "NewBuilding",
        Array.Empty<EawScenarioResultData>(),
        new EawSourceClosureData(false, "Research", Array.Empty<EawModuleClosureData>(), Array.Empty<string>(), "Test"),
        Array.Empty<EawDiagnosticEntry>(), "MONTHLY_EPW_BRIDGE")
    {
        SourceModelFingerprint = source.ValueFingerprint,
    };
    var result = new EawResult("Completed", data.CalculationFingerprint, false) { Data = data };
    var da = new GH_TestDataAccess()
        .WithInput(0, result).WithInput(1, source).WithInput(2, "ZipEvidenceBundle")
        .WithInput(3, output).WithInput(4, true).WithInput(5, true);
    updated.TestSolve(da);
    Check(File.Exists(file), "bridge execution exports with connected source model");
    if (File.Exists(file))
    {
        using var zip = ZipFile.OpenRead(file);
        Check(zip.GetEntry("result.json") is not null && zip.GetEntry("visualization/manifest.json") is not null,
            "native and visualization ZIP entries retained");
        using var manifestStream = zip.GetEntry("visualization/manifest.json")!.Open();
        using var manifest = JsonDocument.Parse(manifestStream);
        Check(manifest.RootElement.GetProperty("source_model_fingerprint").GetString() == source.ValueFingerprint,
            "ZIP source fingerprint authoritative");
        Check(manifest.RootElement.GetProperty("execution_model_fingerprint").GetString() == data.ModelFingerprint,
            "ZIP derived execution fingerprint authoritative");
    }
    var v3file = Path.Combine(output, "v3", "eaw-evidence-bundle.zip");
    var prepared = new EawHourlyTraceSettings
    {
        Mode=EawHourlyTraceMode.Basic,
        StorageMode=EawHourlyTraceStorageMode.StreamToDisk,
        ModelFingerprint=source.ValueFingerprint,
        CalculationFingerprint="CAPTURE_SOLVE_ID_001",
        CalculationMethod="ISO52016_HOURLY",
    };
    using var session = EawHourlyTraceSession.Start(prepared, 1)!;
    session.Record(0, DateTimeOffset.UtcNow, "thermal", "air_c", EawHourlyTraceScope.Zone,
        "Z1", "", 21.0, "C");
    var unboundTrace = session.FinalizeTrace(0, 1);
    var boundTrace = EawHourlyTraceSession.BindToResult(unboundTrace, data.CalculationFingerprint, source.ValueFingerprint);
    var wrongCaptureModelRejected = false;
    try { EawHourlyTraceSession.BindToResult(unboundTrace, data.CalculationFingerprint, "WRONG_MODEL"); }
    catch (InvalidOperationException) { wrongCaptureModelRejected = true; }
    Check(wrongCaptureModelRejected, "Calculate cannot bind foreign-model trace");
    var rebindRejected=false;
    try { EawHourlyTraceSession.BindToResult(boundTrace, "OTHER_RESULT", source.ValueFingerprint); }
    catch (InvalidOperationException) { rebindRejected=true; }
    Check(rebindRejected, "Trace cannot be rebound to a different Result");
    Check(boundTrace.CalculationFingerprint == "CAPTURE_SOLVE_ID_001" &&
          boundTrace.ResultCalculationFingerprint == data.CalculationFingerprint,
          "Trace preserves capture provenance and binds actual Result fingerprint");
    Check(File.ReadAllText(Path.Combine(boundTrace.StorageLocation, "manifest.json"))
          .Contains("result_calculation_fingerprint", StringComparison.Ordinal), "bound manifest persisted");
    newest.TestSolve(new GH_TestDataAccess()
        .WithInput(0, result).WithInput(1, source).WithInput(2, boundTrace)
        .WithInput(3, "ZipEvidenceBundle").WithInput(4, Path.GetDirectoryName(v3file)!)
        .WithInput(5, true).WithInput(6, true));
    Check(File.Exists(v3file), "V3 ZIP accepts same-run bound Trace with different capture fingerprint");
    if (File.Exists(v3file))
    {
        using var zip = ZipFile.OpenRead(v3file);
        Check(zip.GetEntry("visualization/validation-trace.csv") is not null,
            "V3 exports trace evidence for Streamlit");
        using var traceIndexReader = new StreamReader(zip.GetEntry("visualization/trace-zone-index.csv")!.Open());
        var traceZoneIndex = traceIndexReader.ReadToEnd();
        Check(traceZoneIndex.Contains("Z1,visualization/zones/", StringComparison.Ordinal),
            "V3.4 trace index maps exact zone to partition file");
        var partitionPath = traceZoneIndex.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Skip(1).FirstOrDefault()?.Split(',')[1];
        Check(partitionPath is not null && zip.GetEntry(partitionPath) is not null,
            "V3.4 trace partition readable without full trace CSV");
        if (partitionPath is not null && zip.GetEntry(partitionPath) is { } partition)
        {
            using var partReader = new StreamReader(partition.Open());
            Check(partReader.ReadToEnd().Contains("1,thermal,air_c,21", StringComparison.Ordinal),
                "V3.4 trace partition preserves native value and removes zero initialization hours");
        }
    }
    var v3Before=File.ReadAllBytes(v3file);
    var fakeOtherResult=boundTrace with { ResultCalculationFingerprint="ANOTHER_CALCULATION" };
    var v3Mismatch=new GH_TestDataAccess().WithInput(0,result).WithInput(1,source)
        .WithInput(2,fakeOtherResult).WithInput(3,"ZipEvidenceBundle")
        .WithInput(4,Path.GetDirectoryName(v3file)!).WithInput(5,true).WithInput(6,true);
    newest.TestSolve(v3Mismatch);
    Check(v3Before.SequenceEqual(File.ReadAllBytes(v3file)), "mismatched Trace cannot overwrite accepted ZIP");
    Check(v3Mismatch.Data.TryGetValue(1,out var v3Diagnostic) &&
          v3Diagnostic is EawDiagnosticsGoo d3 && d3.Value.Entries.Any(e=>e.Message.Contains("V3_EXPORT_TRACE_MISMATCH", StringComparison.Ordinal)),
          "V3 reports result-bound trace mismatch");
    var v3Unbound=new GH_TestDataAccess().WithInput(0,result).WithInput(1,source)
        .WithInput(2,unboundTrace).WithInput(3,"ZipEvidenceBundle")
        .WithInput(4,Path.GetDirectoryName(v3file)!).WithInput(5,true).WithInput(6,true);
    newest.TestSolve(v3Unbound);
    Check(v3Before.SequenceEqual(File.ReadAllBytes(v3file)), "legacy unbound trace remains fail-closed");
    Check(v3Unbound.Data.TryGetValue(1,out var unboundDiagnostic) &&
          unboundDiagnostic is EawDiagnosticsGoo du && du.Value.Entries.Any(e=>e.Message.Contains("V3_EXPORT_TRACE_MISMATCH", StringComparison.Ordinal)),
          "legacy trace clearly requests Calculate recomputation");

    // EPW authoring has no AT CoreProject. The actual BuildingCreator
    // source geometry must nevertheless be exported without inventing
    // missing window thermal/solar coefficients or repeating source areas.
    var sourceOpening = new OpeningRecord
    {
        OpeningId = "OPN_FRAGMENT_001", SourceOpeningId = "SRCWIN_001", ZoneId = "ZN_001",
        SurfaceElementId = "HOST_001", HostBoundaryId = "BOUND_001",
        SourceAreaM2 = 20.0, AreaM2 = 8.0,
        WidthM = 4.0, HeightM = 2.0, AzimuthDegrees = 180.0, TiltDegrees = 90.0,
    };
    var sourceHost = new BoundaryRecord
    {
        BoundaryId = "BOUND_001", ZoneId = "ZN_001",
        Condition = BoundaryConditionKind.Outdoors,
        GrossAreaM2 = 20.0, OpeningAreaM2 = 8.0, NetOpaqueAreaM2 = 12.0,
        TiltDegrees = 90.0, AzimuthDegrees = 180.0,
        OpeningAreaByOrientationM2 = new Dictionary<OrientationSector, double> { [OrientationSector.S] = 8.0 },
        NetOpaqueAreaByOrientationM2 = new Dictionary<OrientationSector, double> { [OrientationSector.S] = 12.0 },
    };
    var sourceOpaque = new SurfaceElementRecord
    {
        SurfaceElementId = "OPAQUE_001", ParentBoundaryId = "BOUND_001", ZoneId = "ZN_001",
        Kind = SurfaceElementKind.OpaqueWall, Condition = BoundaryConditionKind.Outdoors,
        AreaM2 = 12.0, TiltDegrees = 90.0, AzimuthDegrees = 180.0,
    };
    var sourceTransparent = new SurfaceElementRecord
    {
        SurfaceElementId = "HOST_001", ParentBoundaryId = "BOUND_001", ZoneId = "ZN_001",
        Kind = SurfaceElementKind.Window, Condition = BoundaryConditionKind.Outdoors,
        AreaM2 = 8.0, TiltDegrees = 90.0, AzimuthDegrees = 180.0,
    };
    var epwSource = source with
    {
        ResolvedEpbModel = new EawResolvedEpbModel(
            "RESOLVED_EPW_MODEL", new BuildingModelSnapshot {
                ModelId = "BC_001", IsValid = true,
                Zones = new[] { new ZoneRecord { ZoneId = "ZN_001", FloorAreaM2 = 100.0, VolumeM3 = 300.0 } },
                Boundaries = new[] { sourceHost },
                SurfaceElements = new[] { sourceOpaque, sourceTransparent },
                Openings = new[] { sourceOpening },
            },
            null!, null!, null!, null, null!, null!, null!, null!, null!),
    };
    var epwDirectory = Path.Combine(output, "epw");
    var epwZipPath = Path.Combine(epwDirectory, "eaw-evidence-bundle.zip");
    updated.TestSolve(new GH_TestDataAccess()
        .WithInput(0, result).WithInput(1, epwSource).WithInput(2, "ZipEvidenceBundle")
        .WithInput(3, epwDirectory).WithInput(4, true).WithInput(5, true));
    Check(File.Exists(epwZipPath), "EPW source model exports as ZIP");
    if (File.Exists(epwZipPath))
    {
        using var epwZip = ZipFile.OpenRead(epwZipPath);
        Check(epwZip.GetEntry("visualization/building-creator-model.json") is not null,
            "authoritative EPW BuildingCreator geometry snapshot retained");
        using var csvReader = new StreamReader(epwZip.GetEntry("visualization/opening-inventory.csv")!.Open());
        var openingCsv = csvReader.ReadToEnd();
        Check(openingCsv.Contains("OPN_FRAGMENT_001,HOST_001,ZN_001,8", StringComparison.Ordinal) &&
              !openingCsv.Contains("OPN_FRAGMENT_001,HOST_001,ZN_001,20", StringComparison.Ordinal),
            "EPW opening fragment uses actual area rather than source area");
        Check(openingCsv.Contains("building_creator_resolved_construction", StringComparison.Ordinal),
            "EPW opening export marks resolved geometry provenance");
        using var orientationReader = new StreamReader(epwZip.GetEntry("visualization/orientation-buckets.csv")!.Open());
        var orientationCsv = orientationReader.ReadToEnd();
        Check(orientationCsv.Contains("ZN_001,S,,12,8,20,0.4", StringComparison.Ordinal),
            "V3.4 orientation uses exact frozen net-opaque/opening areas without double counting");
        using var surfaceReader = new StreamReader(epwZip.GetEntry("visualization/surface-inventory.csv")!.Open());
        var surfaceCsv = surfaceReader.ReadToEnd();
        Check(surfaceCsv.Contains("OPAQUE_001,ZN_001,OpaqueWall", StringComparison.Ordinal) &&
              !surfaceCsv.Contains("HOST_001,ZN_001,Window", StringComparison.Ordinal),
            "V3.4 final opaque fragments exported and transparent area not counted twice");
        using var buildingReader = new StreamReader(epwZip.GetEntry("visualization/building.json")!.Open());
        var buildingJson = buildingReader.ReadToEnd();
        using var buildingDoc = JsonDocument.Parse(buildingJson);
        Check(Math.Abs(buildingDoc.RootElement.GetProperty("conditioned_gross_floor_area_m2").GetDouble() - 100.0) < 1e-9 &&
              buildingDoc.RootElement.GetProperty("floor_area_basis").GetString() == "building_creator_zone_floor_area_sum",
            "V3.4 building area is direct sum of documented BuildingCreator zone areas");
        Check(epwZip.GetEntry("visualization/zone-index.csv") is not null,
            "V3.4 emits zone index, even when no hourly data is available");
    }

    // V3.4: full-year native M2 results create per-zone random-access
    // files, a building-wide physical flow summary, and monthly M2 channels
    // without inventing a national H505x certificate or surface fluxes.
    var reportingHours = 8760;
    var initHours = 2;
    var axisLength = reportingHours + initHours;
    var hoursByMonth = Enumerable.Range(0, axisLength)
        .Select(i => new DateTime(2001, 1, 1).AddHours(Math.Max(0, i-initHours)).Month).ToArray();
    EpbThermalBalanceZoneResult MakeM2Zone(string id, double signed, double solar)
    {
        var months = Enumerable.Range(1, 12).Select(m =>
        {
            var energy = DateTime.DaysInMonth(2001, m) * 24.0 / 1000.0;
            return new EpbThermalBalanceMonthResult(m, energy*Math.Max(0,signed),
                energy*Math.Max(0,-signed), null,null,null,null,null,null,null,null,null,null);
        }).ToArray();
        var series = new EpbThermalBalanceHourlyResult(
            Enumerable.Repeat(signed, axisLength).ToArray(),
            Enumerable.Repeat(22d, axisLength).ToArray(),
            Enumerable.Repeat(21d, axisLength).ToArray(),
            Enumerable.Repeat(23d, axisLength).ToArray(),
            Enumerable.Repeat(solar, axisLength).ToArray(), initHours, reportingHours)
        { MonthIndexOneBased = hoursByMonth };
        return new EpbThermalBalanceZoneResult(id, months,
            months.Sum(x => x.HeatingNeedKilowattHours),
            months.Sum(x => x.CoolingNeedKilowattHours), Hourly:series);
    }
    var testZones = new[] { MakeM2Zone("ZONE_HEAT", 100d, 10d), MakeM2Zone("ZONE_COOL", -50d, 20d) };
    var nativeM2 = new EpbThermalBalanceResult("ISO52016-HOURLY-TEST",
        EpbThermalBalanceMethod.Hourly, "Hourly", "ISO52016",
        testZones, testZones.Sum(z => z.AnnualHeatingNeedKilowattHours),
        testZones.Sum(z => z.AnnualCoolingNeedKilowattHours),
        Array.Empty<string>(), Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
    nativeM2.Validate();
    var hourlyData = data with { ThermalBalance = nativeM2 };
    var hourlyResult = result with { Data = hourlyData };
    var hourlyDirectory = Path.Combine(output, "hourly-test");
    var nativeExportDa = new GH_TestDataAccess()
        .WithInput(0, hourlyResult).WithInput(1, source).WithInput(2, "ZipEvidenceBundle")
        .WithInput(3, hourlyDirectory).WithInput(4, true).WithInput(5, true);
    updated.TestSolve(nativeExportDa);
    if (nativeExportDa.Data.TryGetValue(1, out var nativeError) && nativeError is EawDiagnosticsGoo nativeDiag)
        foreach (var diagnostic in nativeDiag.Value.Entries)
            Console.Error.WriteLine("NATIVE M2 EXPORT DEBUG " + diagnostic.Message);
    var nativePath = Path.Combine(hourlyDirectory, "eaw-evidence-bundle.zip");
    Check(File.Exists(nativePath), "V3.4 M2-only source ZIP generated");
    if (File.Exists(nativePath))
    {
        using var nativeZip = ZipFile.OpenRead(nativePath);
        string TextOf(string name)
        {
            using var reader = new StreamReader(nativeZip.GetEntry("visualization/"+name)!.Open());
            return reader.ReadToEnd();
        }
        var indexCsv = TextOf("zone-index.csv");
        Check(indexCsv.Split('\n').Count(x => x.Contains("visualization/zones/", StringComparison.Ordinal)) == 2,
            "V3.4 zone index points to exactly two partitioned native hourly series");
        var zonePaths = indexCsv.Split('\n').Where(x => x.Contains("visualization/zones/", StringComparison.Ordinal))
            .Select(x => x.Split(',')[1]).ToArray();
        Check(zonePaths.All(path => nativeZip.GetEntry(path) is not null),
            "V3.4 direct-access zone partitions present in ZIP");
        var buildingSeries = TextOf("building-hourly.csv");
        Check(buildingSeries.Contains("1,100,50,30,2,exact_sum_completed_zone_hourly_M2", StringComparison.Ordinal),
            "V3.4 heating/cooling/solar aggregate independently, with no signed cancellation");
        Check(buildingSeries.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length == 8761,
            "V3.4 building hourly summary contains exactly 8760 reported hours");
        var monthlyPhysics = TextOf("monthly-physical-zones.csv");
        Check(monthlyPhysics.Contains("ZONE_HEAT,1,heating_demand,", StringComparison.Ordinal) &&
              monthlyPhysics.Contains("ZONE_HEAT,1,solar_gains_hourly_integrated,", StringComparison.Ordinal),
            "V3.4 native M2 demands and solar integral exposed as physical monthly provenance");
        Check(TextOf("monthly-physical-surfaces.csv").Trim() ==
              "surface_id,zone_id,surface_class,month,quantity,value,unit,source",
            "V3.4 M2-only does not invent uncalculated per-surface heat fluxes");
    }

    var previous = File.ReadAllBytes(file);
    var unrelated = source with { ValueFingerprint = "UNRELATED_MODEL" };
    var mismatch = new GH_TestDataAccess()
        .WithInput(0, result).WithInput(1, unrelated).WithInput(2, "ZipEvidenceBundle")
        .WithInput(3, output).WithInput(4, true).WithInput(5, true);
    updated.TestSolve(mismatch);
    Check(previous.SequenceEqual(File.ReadAllBytes(file)), "unrelated model cannot overwrite prior valid ZIP");
    Check(mismatch.Data.TryGetValue(1, out var diagRaw) && diagRaw is EawDiagnosticsGoo dg &&
          dg.Value.Entries.Any(e => e.Message.Contains("V3_EXPORT_MODEL_MISMATCH", StringComparison.Ordinal)),
        "explicit provenance mismatch diagnostic");

    var noBridgeLineage = result with { Data = data with { SourceModelFingerprint = null } };
    var unknown = new GH_TestDataAccess()
        .WithInput(0, noBridgeLineage).WithInput(1, source).WithInput(2, "ZipEvidenceBundle")
        .WithInput(3, output).WithInput(4, true).WithInput(5, true);
    updated.TestSolve(unknown);
    Check(previous.SequenceEqual(File.ReadAllBytes(file)), "missing source lineage cannot bypass bridge mismatch");

    var passive = new GH_TestDataAccess()
        .WithInput(0, result).WithInput(1, source).WithInput(2, "ZipEvidenceBundle")
        .WithInput(3, output).WithInput(4, true).WithInput(5, false);
    updated.TestSolve(passive);
    Check(previous.SequenceEqual(File.ReadAllBytes(file)), "Run=false leaves ZIP untouched");
}
finally
{
    try { Directory.Delete(output, true); } catch { }
}
if (failures.Count > 0)
{
    Console.Error.WriteLine("V3.3 Result Export tests FAILED " + string.Join(" | ", failures));
    return 1;
}
Console.WriteLine($"V3.3 RESULT EXPORT TESTS PASS {checks}/{checks}");
return 0;
