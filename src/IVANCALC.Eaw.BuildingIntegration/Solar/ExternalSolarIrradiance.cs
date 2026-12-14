using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IVANCALC.Analysis.Contracts;
using IVANCALC.Epb.Core.Climate;

namespace IVANCALC.Eaw.BuildingIntegration;

public enum EawSolarIrradianceMethod
{
    Iso52010,
    ExternalRaytracing,
}

/// <summary>
/// Stable, solver-neutral description of one exported target. The external raytracer is deliberately
/// not referenced by this assembly. TargetIndex is the zero-based input index supplied to the external solver.
/// </summary>
public sealed record EawSolarExchangeTarget(
    int TargetIndex,
    string SurfaceElementId,
    string ParentBoundaryId,
    string ZoneId,
    string SurfaceDomainId,
    string GeometryRevision,
    SurfaceElementKind Kind,
    double AreaM2,
    double ExportedAreaM2,
    bool IsTransparent,
    IReadOnlyList<string> SubtractedSurfaceElementIds)
{
    public bool RequiresNetOpaqueReconstruction => SubtractedSurfaceElementIds.Count > 0;
}

/// <summary>Country-neutral handoff contract from BuildingCreator geometry to any external irradiation solver.</summary>
public sealed record EawSolarExchangeManifest(
    string ModelId,
    string GeometryFingerprint,
    IReadOnlyList<EawSolarExchangeTarget> Targets,
    bool FixedShadingGeometryIncluded,
    IReadOnlyList<string> FixedShadingElementIds,
    IReadOnlyList<string> Diagnostics)
{
    public bool IsReady => !Diagnostics.Any(x => x.StartsWith("ERROR:", StringComparison.Ordinal))
                           && Targets.Count > 0
                           && Targets.Select(x => x.TargetIndex).SequenceEqual(Enumerable.Range(0, Targets.Count))
                           && Targets.Select(x => x.SurfaceElementId).Distinct(StringComparer.Ordinal).Count() == Targets.Count;

    public EawSolarExchangeTarget Target(int targetIndex) =>
        Targets.FirstOrDefault(x => x.TargetIndex == targetIndex)
        ?? throw new KeyNotFoundException($"External-solar target index {targetIndex} is not present in manifest.");

    public static string Fingerprint(string modelId, IEnumerable<EawSolarExchangeTarget> targets)
    {
        var payload = modelId + "|" + string.Join("|", targets.OrderBy(x => x.TargetIndex).Select(x =>
            string.Join(";", x.TargetIndex.ToString(CultureInfo.InvariantCulture), x.SurfaceElementId,
                x.ParentBoundaryId, x.SurfaceDomainId, x.GeometryRevision, x.Kind,
                x.AreaM2.ToString("R", CultureInfo.InvariantCulture),
                x.ExportedAreaM2.ToString("R", CultureInfo.InvariantCulture),
                x.IsTransparent ? "T" : "O",
                string.Join(",", x.SubtractedSurfaceElementIds.OrderBy(id => id, StringComparer.Ordinal)))));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}

public sealed record EawSolarIrradiationSelection(
    EawSolarIrradianceMethod Method,
    EawIncidentSolarField? IncidentField,
    IReadOnlyList<string> Diagnostics)
{
    public bool IsReady => Method switch
    {
        EawSolarIrradianceMethod.Iso52010 => IncidentField is null && !Diagnostics.Any(x => x.StartsWith("ERROR:", StringComparison.Ordinal)),
        EawSolarIrradianceMethod.ExternalRaytracing => IncidentField?.IsReady == true && !Diagnostics.Any(x => x.StartsWith("ERROR:", StringComparison.Ordinal)),
        _ => false,
    };

    public static EawSolarIrradiationSelection Iso52010() => new(
        EawSolarIrradianceMethod.Iso52010,
        null,
        new[] { "SOLAR_IRRADIATION_METHOD:ISO_52010_INTERNAL" });

    public static EawSolarIrradiationSelection External(EawIncidentSolarField field) => new(
        EawSolarIrradianceMethod.ExternalRaytracing,
        field ?? throw new ArgumentNullException(nameof(field)),
        field.Diagnostics);
}

public sealed record EawIncidentSolarElementSeries(
    string SurfaceElementId,
    double AreaM2,
    IReadOnlyList<double> TotalIncidentWattsPerSquareMetre,
    IReadOnlyList<double>? DirectIncidentWattsPerSquareMetre = null,
    IReadOnlyList<double>? DiffuseIncidentWattsPerSquareMetre = null,
    IReadOnlyList<double>? ReflectedIncidentWattsPerSquareMetre = null,
    int ExternalTargetIndex = -1,
    string Source = "EXTERNAL_RAYTRACING")
{
    public void Validate(int expectedCount)
    {
        if (string.IsNullOrWhiteSpace(SurfaceElementId)) throw new InvalidOperationException("External solar element has no SurfaceElementId.");
        if (!(AreaM2 > 0d) || !double.IsFinite(AreaM2)) throw new InvalidOperationException($"External solar element {SurfaceElementId} has invalid area {AreaM2} m².");
        ValidateSeries(TotalIncidentWattsPerSquareMetre, expectedCount, "total");
        if (DirectIncidentWattsPerSquareMetre is not null) ValidateSeries(DirectIncidentWattsPerSquareMetre, expectedCount, "direct");
        if (DiffuseIncidentWattsPerSquareMetre is not null) ValidateSeries(DiffuseIncidentWattsPerSquareMetre, expectedCount, "diffuse");
        if (ReflectedIncidentWattsPerSquareMetre is not null) ValidateSeries(ReflectedIncidentWattsPerSquareMetre, expectedCount, "reflected");
        return;

        void ValidateSeries(IReadOnlyList<double> values, int count, string label)
        {
            if (values.Count != count)
                throw new InvalidOperationException($"External solar element {SurfaceElementId} {label} series has {values.Count} values; expected {count}.");
            for (var i = 0; i < values.Count; i++)
                if (!double.IsFinite(values[i]) || values[i] < -1e-8)
                    throw new InvalidOperationException($"External solar element {SurfaceElementId} {label} series contains invalid irradiance {values[i]} W/m² at index {i}.");
        }
    }
}

/// <summary>
/// Canonical incident short-wave field consumed by ISO 52016 materialization. It owns incident irradiation only;
/// absorptance, g-value, ISO 52022 product state and ISO 52016-3 control remain downstream owners.
/// </summary>
public sealed record EawIncidentSolarField(
    EawSolarIrradianceMethod Method,
    string ModelId,
    string GeometryFingerprint,
    string ClimateFingerprint,
    int AnnualSampleCount,
    double IntervalHours,
    IReadOnlyDictionary<string, EawIncidentSolarElementSeries> BySurfaceElementId,
    bool FixedShadingGeometryIncluded,
    IReadOnlyList<string> Diagnostics)
{
    public bool IsReady => Method == EawSolarIrradianceMethod.ExternalRaytracing
                           && AnnualSampleCount > 0
                           && IntervalHours > 0d
                           && BySurfaceElementId.Count > 0
                           && !Diagnostics.Any(x => x.StartsWith("ERROR:", StringComparison.Ordinal));

    public EawIncidentSolarElementSeries Require(string surfaceElementId) =>
        BySurfaceElementId.TryGetValue(surfaceElementId, out var series)
            ? series
            : throw new InvalidOperationException($"External solar field has no series for SurfaceElementId '{surfaceElementId}'.");
}

public static class EawExternalSolarIrradianceImporter
{
    private const double AreaRelativeTolerance = 0.02d;
    private const double AreaAbsoluteToleranceM2 = 1e-4d;

    public static EawIncidentSolarField Import(object results, EawSolarExchangeManifest manifest, EpbClimateDataset climate)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(climate);
        if (!manifest.IsReady)
            throw new InvalidOperationException("External-solar manifest is not ready: " + string.Join("; ", manifest.Diagnostics));

        var diagnostics = new List<string>();
        var data = ExtractDataDictionary(results)
            ?? throw new InvalidOperationException("External solar Results must be an IVANCALC SolarRadiation legacy-compatible results package or dictionary exposing Data/targetSummaries.");

        var packageType = GetString(data, "packageType");
        if (!string.IsNullOrWhiteSpace(packageType) && !string.Equals(packageType, "ivancalc_solar_radiation_results", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"External solar result packageType '{packageType}' is not supported.");
        var schema = GetString(data, "schemaVersion");
        diagnostics.Add($"EXTERNAL_SOLAR_RESULT_SCHEMA:{(string.IsNullOrWhiteSpace(schema) ? "UNDECLARED" : schema)}");

        var summaries = ToDictionaryList(GetValue(data, "targetSummaries"));
        if (summaries.Count == 0)
            throw new InvalidOperationException("External solar Results contain no targetSummaries. Hourly target-level output is required.");

        var declaredTargetCount = GetInt(data, "targetCount", summaries.Count);
        if (declaredTargetCount != summaries.Count)
            throw new InvalidOperationException($"External solar targetCount={declaredTargetCount} but targetSummaries contains {summaries.Count} entries.");
        if (declaredTargetCount != manifest.Targets.Count)
            throw new InvalidOperationException($"External solar result has {declaredTargetCount} targets but exchange manifest requires {manifest.Targets.Count}. Refuse stale/reordered geometry. Connect Solar Geometry Exchange → Targets directly to IVANCALC Solar Radiation → targets; do not replace them with one Building Brep, join them into one geometry item, or reorder the target list.");

        var bySource = new Dictionary<int, IDictionary<string, object?>>(manifest.Targets.Count);
        foreach (var summary in summaries)
        {
            var sourceIndex = GetInt(summary, "sourceIndex", -1);
            if (sourceIndex < 0) throw new InvalidOperationException("External solar target summary is missing sourceIndex.");
            if (!bySource.TryAdd(sourceIndex, summary))
                throw new InvalidOperationException($"External solar result contains duplicate sourceIndex {sourceIndex}.");
        }

        var intervalHours = ResolveUniformIntervalHours(climate);
        var expected = climate.Samples.Count;
        var rawById = new Dictionary<string, RawTargetSeries>(StringComparer.Ordinal);
        foreach (var target in manifest.Targets.OrderBy(x => x.TargetIndex))
        {
            if (!bySource.TryGetValue(target.TargetIndex, out var summary))
                throw new InvalidOperationException($"External solar result is missing sourceIndex {target.TargetIndex} for {target.SurfaceElementId}.");

            if (!(target.AreaM2 > 0d) || !double.IsFinite(target.AreaM2))
                throw new InvalidOperationException($"External solar manifest target {target.SurfaceElementId} has invalid analytical area {target.AreaM2} m².");
            if (!(target.ExportedAreaM2 > 0d) || !double.IsFinite(target.ExportedAreaM2))
                throw new InvalidOperationException($"External solar manifest target {target.SurfaceElementId} has invalid exported area {target.ExportedAreaM2} m².");

            var resultArea = GetDouble(summary, "areaM2", double.NaN);
            if (!double.IsFinite(resultArea) || resultArea <= 0d)
                throw new InvalidOperationException($"External solar target {target.TargetIndex}/{target.SurfaceElementId} has invalid result area {resultArea} m².");
            var allowedAreaError = Math.Max(AreaAbsoluteToleranceM2, AreaRelativeTolerance * Math.Max(target.ExportedAreaM2, resultArea));
            if (Math.Abs(resultArea - target.ExportedAreaM2) > allowedAreaError)
                throw new InvalidOperationException($"External solar exported-area closure failed for {target.SurfaceElementId}: manifest-exported={target.ExportedAreaM2:R} m², result={resultArea:R} m², tolerance={allowedAreaError:R} m². Geometry is stale/reordered or was altered between exchange and raytracing.");

            var totalWh = GetDoubleArray(summary, "hourlyTotalWhM2");
            if (totalWh.Length != expected)
                throw new InvalidOperationException($"External solar target {target.SurfaceElementId} hourlyTotalWhM2 has {totalWh.Length} records; connected climate has {expected}. Full hourly output on the same time basis is required.");
            var directWh = GetOptionalDoubleArray(summary, "hourlyDirectWhM2", expected);
            var diffuseWh = GetOptionalDoubleArray(summary, "hourlyDiffuseWhM2", expected);
            var reflectedWh = GetOptionalDoubleArray(summary, "hourlyReflectedWhM2", expected);

            rawById.Add(target.SurfaceElementId, new RawTargetSeries(
                target,
                ToPower(totalWh, intervalHours, target.SurfaceElementId, "total"),
                directWh is null ? null : ToPower(directWh, intervalHours, target.SurfaceElementId, "direct"),
                diffuseWh is null ? null : ToPower(diffuseWh, intervalHours, target.SurfaceElementId, "diffuse"),
                reflectedWh is null ? null : ToPower(reflectedWh, intervalHours, target.SurfaceElementId, "reflected")));
        }

        var seriesById = new Dictionary<string, EawIncidentSolarElementSeries>(StringComparer.Ordinal);
        foreach (var target in manifest.Targets.OrderBy(x => x.TargetIndex))
        {
            var raw = rawById[target.SurfaceElementId];
            IReadOnlyList<double> total = raw.Total;
            IReadOnlyList<double>? direct = raw.Direct;
            IReadOnlyList<double>? diffuse = raw.Diffuse;
            IReadOnlyList<double>? reflected = raw.Reflected;

            if (target.RequiresNetOpaqueReconstruction)
            {
                if (target.IsTransparent)
                    throw new InvalidOperationException($"Transparent external-solar target {target.SurfaceElementId} cannot declare subtraction targets.");
                if (target.ExportedAreaM2 + AreaAbsoluteToleranceM2 < target.AreaM2)
                    throw new InvalidOperationException($"External-solar target {target.SurfaceElementId} exported area {target.ExportedAreaM2:R} m² is smaller than analytical net area {target.AreaM2:R} m².");

                var children = new List<RawTargetSeries>();
                foreach (var childId in target.SubtractedSurfaceElementIds.Distinct(StringComparer.Ordinal))
                {
                    if (!rawById.TryGetValue(childId, out var child))
                        throw new InvalidOperationException($"External-solar target {target.SurfaceElementId} requires subtraction target {childId}, but it is absent from the exchange/results set.");
                    if (!child.Target.IsTransparent)
                        throw new InvalidOperationException($"External-solar target {target.SurfaceElementId} subtraction target {childId} is not transparent/opening geometry.");
                    if (child.Target.RequiresNetOpaqueReconstruction)
                        throw new InvalidOperationException($"External-solar subtraction target {childId} may not itself require net-area reconstruction.");
                    children.Add(child);
                }

                var reconstructedArea = target.ExportedAreaM2 - children.Sum(x => x.Target.ExportedAreaM2);
                var closureTolerance = Math.Max(AreaAbsoluteToleranceM2, AreaRelativeTolerance * Math.Max(target.AreaM2, target.ExportedAreaM2));
                if (Math.Abs(reconstructedArea - target.AreaM2) > closureTolerance)
                    throw new InvalidOperationException($"External-solar net-area closure failed for {target.SurfaceElementId}: exported gross {target.ExportedAreaM2:R} - openings {children.Sum(x => x.Target.ExportedAreaM2):R} = {reconstructedArea:R} m², analytical net={target.AreaM2:R} m², tolerance={closureTolerance:R} m².");

                total = ReconstructNet(target, raw.Total, children.Select(x => (x.Total, x.Target.ExportedAreaM2)).ToArray(), "total");
                direct = ReconstructOptionalNet(target, raw.Direct, children.Select(x => (x.Direct, x.Target.ExportedAreaM2)).ToArray(), "direct");
                diffuse = ReconstructOptionalNet(target, raw.Diffuse, children.Select(x => (x.Diffuse, x.Target.ExportedAreaM2)).ToArray(), "diffuse");
                reflected = ReconstructOptionalNet(target, raw.Reflected, children.Select(x => (x.Reflected, x.Target.ExportedAreaM2)).ToArray(), "reflected");
                diagnostics.Add($"EXTERNAL_SOLAR_NET_OPAQUE_RECONSTRUCTED:{target.SurfaceElementId}:gross={target.ExportedAreaM2:R}:net={target.AreaM2:R}:openings={children.Count}");
            }

            var elementSeries = new EawIncidentSolarElementSeries(target.SurfaceElementId, target.AreaM2, total, direct, diffuse, reflected, target.TargetIndex);
            elementSeries.Validate(expected);
            seriesById.Add(target.SurfaceElementId, elementSeries);
        }

        diagnostics.Add($"EXTERNAL_SOLAR_TARGETS_MAPPED:{seriesById.Count}");
        diagnostics.Add($"EXTERNAL_SOLAR_TIME_BASIS:{expected}x{intervalHours.ToString("0.######", CultureInfo.InvariantCulture)}h");
        diagnostics.Add(manifest.FixedShadingGeometryIncluded
            ? "EXTERNAL_SOLAR_FIXED_SHADING_OWNER:RAYTRACING_GEOMETRY"
            : "EXTERNAL_SOLAR_FIXED_SHADING_OWNER:NONE_DECLARED");
        diagnostics.Add("EXTERNAL_SOLAR_PHYSICS_OWNERSHIP: incident short-wave irradiation only; alpha_sol/g/ISO52022/ISO52016-3 remain downstream.");

        return new EawIncidentSolarField(
            EawSolarIrradianceMethod.ExternalRaytracing,
            manifest.ModelId,
            manifest.GeometryFingerprint,
            ClimateFingerprint(climate),
            expected,
            intervalHours,
            seriesById,
            manifest.FixedShadingGeometryIncluded,
            diagnostics);
    }

    private sealed record RawTargetSeries(
        EawSolarExchangeTarget Target,
        IReadOnlyList<double> Total,
        IReadOnlyList<double>? Direct,
        IReadOnlyList<double>? Diffuse,
        IReadOnlyList<double>? Reflected);

    private static IReadOnlyList<double> ReconstructNet(
        EawSolarExchangeTarget target,
        IReadOnlyList<double> gross,
        IReadOnlyList<(IReadOnlyList<double> Series, double AreaM2)> children,
        string label)
    {
        var result = new double[gross.Count];
        for (var i = 0; i < result.Length; i++)
        {
            var power = gross[i] * target.ExportedAreaM2;
            foreach (var child in children) power -= child.Series[i] * child.AreaM2;
            var value = power / target.AreaM2;
            var tolerance = Math.Max(1e-6, 1e-8 * Math.Max(1d, Math.Abs(gross[i])));
            if (value < -tolerance)
                throw new InvalidOperationException($"External-solar {label} net reconstruction for {target.SurfaceElementId} became negative ({value:R} W/m²) at index {i}. Gross/opening targets are inconsistent or geometrically misaligned.");
            result[i] = Math.Max(0d, value);
        }
        return result;
    }

    private static IReadOnlyList<double>? ReconstructOptionalNet(
        EawSolarExchangeTarget target,
        IReadOnlyList<double>? gross,
        IReadOnlyList<(IReadOnlyList<double>? Series, double AreaM2)> children,
        string label)
    {
        var any = gross is not null || children.Any(x => x.Series is not null);
        if (!any) return null;
        if (gross is null || children.Any(x => x.Series is null))
            throw new InvalidOperationException($"External-solar {label} decomposition is incomplete for gross/opening target set of {target.SurfaceElementId}. Either provide the component for every participating target or omit it for all.");
        return ReconstructNet(target, gross, children.Select(x => (x.Series!, x.AreaM2)).ToArray(), label);
    }

    public static string ClimateFingerprint(EpbClimateDataset climate)
    {
        ArgumentNullException.ThrowIfNull(climate);
        var first = climate.Samples.Count > 0 ? climate.Samples[0].Timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) : "NONE";
        var last = climate.Samples.Count > 0 ? climate.Samples[^1].Timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) : "NONE";
        var payload = string.Join("|", climate.Id, climate.SourceKind,
            climate.LatitudeDeg.ToString("R", CultureInfo.InvariantCulture),
            climate.LongitudeDeg.ToString("R", CultureInfo.InvariantCulture),
            climate.ElevationM.ToString("R", CultureInfo.InvariantCulture),
            climate.Samples.Count.ToString(CultureInfo.InvariantCulture), first, last,
            climate.Metadata?.TimeZoneHours.ToString("R", CultureInfo.InvariantCulture) ?? "",
            climate.Metadata?.TimestampMeaning.ToString() ?? "");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    private static IReadOnlyDictionary<string, object?>? ExtractDataDictionary(object value)
    {
        if (value is IReadOnlyDictionary<string, object?> ro) return ro;
        if (value is IDictionary<string, object> dso) return dso.ToDictionary(x => x.Key, x => (object?)x.Value, StringComparer.Ordinal);
        if (value is IDictionary raw) return RawDictionary(raw);

        var type = value.GetType();
        var legacyProperty = type.GetProperty("LegacyPackage");
        if (legacyProperty?.GetValue(value) is { } legacy) return ExtractDataDictionary(legacy);
        var dataProperty = type.GetProperty("Data");
        if (dataProperty?.GetValue(value) is { } data && !ReferenceEquals(data, value)) return ExtractDataDictionary(data);
        return null;
    }

    private static IReadOnlyDictionary<string, object?> RawDictionary(IDictionary raw)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in raw)
            if (entry.Key is not null) result[Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty] = entry.Value;
        return result;
    }

    private static IReadOnlyList<IDictionary<string, object?>> ToDictionaryList(object? value)
    {
        if (value is null || value is string) return Array.Empty<IDictionary<string, object?>>();
        if (value is not IEnumerable items) return Array.Empty<IDictionary<string, object?>>();
        var result = new List<IDictionary<string, object?>>();
        foreach (var item in items)
        {
            if (item is IDictionary<string, object> dso)
                result.Add(dso.ToDictionary(x => x.Key, x => (object?)x.Value, StringComparer.Ordinal));
            else if (item is IDictionary raw)
                result.Add(new Dictionary<string, object?>(RawDictionary(raw), StringComparer.Ordinal));
        }
        return result;
    }

    private static object? GetValue(IReadOnlyDictionary<string, object?> data, string key) => data.TryGetValue(key, out var value) ? value : null;
    private static object? GetValue(IDictionary<string, object?> data, string key) => data.TryGetValue(key, out var value) ? value : null;
    private static string GetString(IReadOnlyDictionary<string, object?> data, string key) => Convert.ToString(GetValue(data, key), CultureInfo.InvariantCulture) ?? string.Empty;
    private static int GetInt(IReadOnlyDictionary<string, object?> data, string key, int fallback) => ToInt(GetValue(data, key), fallback);
    private static int GetInt(IDictionary<string, object?> data, string key, int fallback) => ToInt(GetValue(data, key), fallback);
    private static double GetDouble(IDictionary<string, object?> data, string key, double fallback)
    {
        try { return GetValue(data, key) is { } v ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : fallback; }
        catch { return fallback; }
    }
    private static int ToInt(object? value, int fallback)
    {
        try { return value is null ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
        catch { return fallback; }
    }

    private static double[] GetDoubleArray(IDictionary<string, object?> data, string key) => ToDoubleArray(GetValue(data, key));
    private static double[]? GetOptionalDoubleArray(IDictionary<string, object?> data, string key, int expected)
    {
        var array = ToDoubleArray(GetValue(data, key));
        if (array.Length == 0) return null;
        if (array.Length != expected) throw new InvalidOperationException($"External solar {key} has {array.Length} values; expected {expected}.");
        return array;
    }
    private static double[] ToDoubleArray(object? value)
    {
        if (value is null || value is string) return Array.Empty<double>();
        if (value is double[] d) return d.ToArray();
        if (value is float[] f) return f.Select(x => (double)x).ToArray();
        if (value is IEnumerable items)
        {
            var list = new List<double>();
            foreach (var item in items)
            {
                try { list.Add(Convert.ToDouble(item, CultureInfo.InvariantCulture)); }
                catch { throw new InvalidOperationException("External solar hourly array contains a non-numeric value."); }
            }
            return list.ToArray();
        }
        return Array.Empty<double>();
    }

    private static double[] ToPower(IReadOnlyList<double> energyWhPerM2, double intervalHours, string id, string label)
    {
        var values = new double[energyWhPerM2.Count];
        for (var i = 0; i < values.Length; i++)
        {
            var e = energyWhPerM2[i];
            if (!double.IsFinite(e) || e < -1e-8)
                throw new InvalidOperationException($"External solar {id} {label} energy contains invalid value {e} Wh/m² at index {i}.");
            values[i] = Math.Max(0d, e) / intervalHours;
        }
        return values;
    }

    private static double ResolveUniformIntervalHours(EpbClimateDataset climate)
    {
        if (climate.Samples.Count <= 1) return 1d;
        var deltas = new List<double>(climate.Samples.Count - 1);
        for (var i = 1; i < climate.Samples.Count; i++)
        {
            var hours = (climate.Samples[i].Timestamp - climate.Samples[i - 1].Timestamp).TotalHours;
            if (!(hours > 0d) || !double.IsFinite(hours))
                throw new InvalidOperationException($"Connected climate has non-positive/invalid interval at index {i}.");
            deltas.Add(hours);
        }
        var reference = deltas.OrderBy(x => x).ElementAt(deltas.Count / 2);
        if (deltas.Any(x => Math.Abs(x - reference) > 1e-6))
            throw new InvalidOperationException("External raytracing import currently requires a uniform climate time step; connected climate timestamps are irregular.");
        return reference;
    }
}
