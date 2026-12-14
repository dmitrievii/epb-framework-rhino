using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Public capture presets for opt-in calculation validation instrumentation.</summary>
public enum EawHourlyTraceMode
{
    Off=0,
    Basic=1,
    Thermal=2,
    Controls=3,
    EnergyBalance=4,
    FullValidation=5,
    Custom=6,
}

/// <summary>Backing storage for the validation trace. Auto selects memory only for deliberately short captures.</summary>
public enum EawHourlyTraceStorageMode
{
    Auto=0,
    Memory=1,
    StreamToDisk=2,
}

/// <summary>Temporal basis of the calculation being instrumented. The trace API is shared by hourly, monthly and legacy validation routes.</summary>
public enum EawValidationTraceTemporalBasis
{
    Auto=0,
    Hourly=1,
    Monthly=2,
    LegacyIso13790Hourly=3,
    HourlyWithMonthlyProjection=4,
}

/// <summary>Scope of one trace quantity.</summary>
public enum EawHourlyTraceScope
{
    Global=0,
    Zone=1,
    Surface=2,
    Opening=3,
    ThermalNode=4,
    Control=5,
    System=6,
    Diagnostic=7,
}

/// <summary>
/// Opt-in settings passed to Calculate. When Mode is Off (the default), no trace writer is created and the
/// ordinary solver/result memory path is unchanged.
/// </summary>
public sealed record EawHourlyTraceSettings
{
    public EawHourlyTraceMode Mode { get; init; } = EawHourlyTraceMode.Off;
    public EawHourlyTraceStorageMode StorageMode { get; init; } = EawHourlyTraceStorageMode.Auto;
    public IReadOnlyList<string> CustomCategories { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> CustomQuantities { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ZoneIds { get; init; } = Array.Empty<string>();
    public int? StartStep { get; init; }
    public int? EndStep { get; init; }
    public string? OutputDirectory { get; init; }
    public string Release { get; init; } = string.Empty;
    public string CalculationFingerprint { get; init; } = string.Empty;
    public string ModelFingerprint { get; init; } = string.Empty;
    public string ClimateFingerprint { get; init; } = string.Empty;
    /// <summary>Resolved calculation temporal basis. Normally assigned by Calculate rather than authored by the user.</summary>
    public EawValidationTraceTemporalBasis TemporalBasis { get; init; } = EawValidationTraceTemporalBasis.Auto;
    /// <summary>Stable calculation-method identifier recorded in the trace manifest.</summary>
    public string CalculationMethod { get; init; } = string.Empty;
    /// <summary>Method owner / authority label recorded in the trace manifest.</summary>
    public string MethodOwner { get; init; } = string.Empty;

    public bool Enabled => Mode!=EawHourlyTraceMode.Off;

    public void Validate()
    {
        if(StartStep is <0)throw new ArgumentOutOfRangeException(nameof(StartStep));
        if(EndStep is <0)throw new ArgumentOutOfRangeException(nameof(EndStep));
        if(StartStep is not null && EndStep is not null && EndStep<StartStep)
            throw new ArgumentException("Validation Trace End Step must be >= Start Step.");
        if(Mode==EawHourlyTraceMode.Custom && CustomCategories.Count==0 && CustomQuantities.Count==0)
            throw new ArgumentException("CUSTOM validation trace requires at least one category or quantity.");
    }
}

/// <summary>One generic quantity sample. Numeric and textual states share the same temporal/scope contract.</summary>
public sealed record EawHourlyTraceRecord(
    int Step,
    DateTimeOffset Timestamp,
    string Category,
    string Quantity,
    EawHourlyTraceScope Scope,
    string ZoneId,
    string ObjectId,
    int? NodeIndex,
    double? NumericValue,
    string? TextValue,
    string Unit,
    bool Initialization)
{
    /// <summary>Human-readable period label. Hourly traces normally leave this empty; monthly traces use Month 01..12.</summary>
    public string PeriodLabel { get; init; } = string.Empty;
}

/// <summary>Small Grasshopper-safe reference to trace payload stored outside the ordinary Result object.</summary>
public sealed record EawHourlyTraceHandle
{
    public const string CurrentFormatVersion="EAW_VALIDATION_TRACE_V2";
    public required string TraceId { get; init; }
    public string FormatVersion { get; init; } = CurrentFormatVersion;
    public string Release { get; init; } = string.Empty;
    // The capture fingerprint is assigned before the thermal solve. The final Result
    // fingerprint is bound by the same Calculate invocation, never by Result Export.
    public string CalculationFingerprint { get; init; } = string.Empty;
    public string ResultCalculationFingerprint { get; init; } = string.Empty;
    public string ModelFingerprint { get; init; } = string.Empty;
    public string ClimateFingerprint { get; init; } = string.Empty;
    public EawValidationTraceTemporalBasis TemporalBasis { get; init; } = EawValidationTraceTemporalBasis.Auto;
    public string CalculationMethod { get; init; } = string.Empty;
    public string MethodOwner { get; init; } = string.Empty;
    public required EawHourlyTraceMode Mode { get; init; }
    public required EawHourlyTraceStorageMode StorageMode { get; init; }
    public string StorageLocation { get; init; } = string.Empty;
    public int InitializationCount { get; init; }
    public int ReportingCount { get; init; }
    public DateTimeOffset? Start { get; init; }
    public DateTimeOffset? End { get; init; }
    public IReadOnlyList<string> ZoneIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ObjectIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> AvailableQuantities { get; init; } = Array.Empty<string>();
    public string ManifestFingerprint { get; init; } = string.Empty;

    public override string ToString()=> $"ValidationTrace[{TraceId}] {CalculationMethod}/{TemporalBasis} {Mode}/{StorageMode}; quantities={AvailableQuantities.Count}; steps={InitializationCount+ReportingCount}";
}

/// <summary>Reader selection for one signal or a wildcard browse query.</summary>
public sealed record EawHourlyTraceQuery
{
    public string? Category { get; init; }
    public string? Quantity { get; init; }
    public EawHourlyTraceScope? Scope { get; init; }
    public string? ZoneId { get; init; }
    public string? ObjectId { get; init; }
    public int? NodeIndex { get; init; }
    public int? StartStep { get; init; }
    public int? EndStep { get; init; }
}

/// <summary>Trace read response suitable for Grasshopper list/tree projection.</summary>
public sealed record EawHourlyTraceReadResult(
    IReadOnlyList<EawHourlyTraceRecord> Records,
    IReadOnlyList<string> Available,
    string Unit,
    string Report);

/// <summary>
/// Runtime writer. It deliberately exposes a narrow Record API so solver/executor instrumentation never depends on
/// serialization details. Disk mode writes NDJSON incrementally and therefore does not retain a full annual trace in RAM.
/// </summary>
public sealed class EawHourlyTraceSession : IDisposable
{
    private static readonly ConcurrentDictionary<string,IReadOnlyList<EawHourlyTraceRecord>> MemoryRegistry=new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOptions=new(){WriteIndented=false};
    private readonly EawHourlyTraceSettings _settings;
    private readonly EawHourlyTraceStorageMode _storage;
    private readonly List<EawHourlyTraceRecord>? _memory;
    private readonly StreamWriter? _stream;
    private readonly HashSet<string> _available=new(StringComparer.Ordinal);
    private readonly HashSet<string> _zones=new(StringComparer.Ordinal);
    private readonly HashSet<string> _objects=new(StringComparer.Ordinal);
    private readonly string _root;
    private bool _finalized;
    private int _initializationCount;
    private int _reportingCount;
    private DateTimeOffset? _start;
    private DateTimeOffset? _end;

    private EawHourlyTraceSession(EawHourlyTraceSettings settings,int expectedSteps)
    {
        settings.Validate();
        _settings=settings;
        TraceId=Guid.NewGuid().ToString("N");
        _storage=ResolveStorage(settings,expectedSteps);
        _root=ResolveRoot(settings,TraceId);
        Directory.CreateDirectory(_root);
        if(_storage==EawHourlyTraceStorageMode.Memory)_memory=new List<EawHourlyTraceRecord>(Math.Min(Math.Max(expectedSteps,64)*24,200_000));
        else
        {
            var fs=new FileStream(Path.Combine(_root,"records.ndjson"),FileMode.Create,FileAccess.Write,FileShare.Read,64*1024,FileOptions.SequentialScan);
            _stream=new StreamWriter(fs,new UTF8Encoding(false),64*1024){AutoFlush=false};
        }
    }

    public string TraceId { get; }
    public EawHourlyTraceMode Mode=>_settings.Mode;
    public EawHourlyTraceStorageMode StorageMode=>_storage;
    public string RootDirectory=>_root;

    public static EawHourlyTraceSession? Start(EawHourlyTraceSettings? settings,int expectedSteps)
        => settings is null || !settings.Enabled ? null : new EawHourlyTraceSession(settings,expectedSteps);

    public bool Includes(string category,string quantity,int step,string zoneId="")
    {
        if(_settings.Mode==EawHourlyTraceMode.Off)return false;
        if(_settings.StartStep is { } first && step<first)return false;
        if(_settings.EndStep is { } last && step>last)return false;
        if(_settings.ZoneIds.Count>0 && !string.IsNullOrWhiteSpace(zoneId) && !_settings.ZoneIds.Contains(zoneId,StringComparer.Ordinal))return false;
        if(_settings.Mode!=EawHourlyTraceMode.Custom)return PresetIncludes(_settings.Mode,category,quantity);
        return _settings.CustomQuantities.Contains(quantity,StringComparer.OrdinalIgnoreCase)
            || _settings.CustomQuantities.Contains($"{category}.{quantity}",StringComparer.OrdinalIgnoreCase)
            || _settings.CustomCategories.Contains(category,StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Cheap admission test before constructing the many per-hour trace quantities.
    /// An explicitly selected zone filters capture before any record objects are allocated.
    /// It does not suppress the physical solver or change its results.</summary>
    public bool ShouldCaptureZone(string zoneId,int step)
    {
        if(!_settings.Enabled)return false;
        if(_settings.StartStep is { } first && step<first)return false;
        if(_settings.EndStep is { } last && step>last)return false;
        return _settings.ZoneIds.Count==0 || _settings.ZoneIds.Contains(zoneId,StringComparer.Ordinal);
    }

    public bool NeedsSolverValidation(string zoneId,int step)
        => Includes("thermal","node.temperature_c",step,zoneId)
        || Includes("surface","inside_temperature_c",step,zoneId)
        || Includes("balance","residual_w",step,zoneId)
        || Includes("solver","property_iterations",step,zoneId)
        || Includes("surface","transmitted_solar_w",step,zoneId)
        || Includes("control","physical_state_id",step,zoneId);

    public void Record(int step,DateTimeOffset timestamp,string category,string quantity,EawHourlyTraceScope scope,string zoneId,string objectId,double value,string unit,bool initialization=false,int? nodeIndex=null,string periodLabel="")
        => RecordCore(new EawHourlyTraceRecord(step,timestamp,category,quantity,scope,zoneId??string.Empty,objectId??string.Empty,nodeIndex,value,null,unit??string.Empty,initialization){PeriodLabel=periodLabel??string.Empty});

    public void RecordText(int step,DateTimeOffset timestamp,string category,string quantity,EawHourlyTraceScope scope,string zoneId,string objectId,string? value,string unit="",bool initialization=false,int? nodeIndex=null,string periodLabel="")
        => RecordCore(new EawHourlyTraceRecord(step,timestamp,category,quantity,scope,zoneId??string.Empty,objectId??string.Empty,nodeIndex,null,value??string.Empty,unit??string.Empty,initialization){PeriodLabel=periodLabel??string.Empty});

    public void WriteSystemText(string relativePath,string content)
    {
        if(string.IsNullOrWhiteSpace(relativePath))throw new ArgumentException("System trace path is required.",nameof(relativePath));
        var path=Path.GetFullPath(Path.Combine(_root,relativePath.Replace('/',Path.DirectorySeparatorChar)));
        if(!path.StartsWith(Path.GetFullPath(_root)+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new InvalidOperationException("Trace attachment path escapes trace root.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,content??string.Empty,new UTF8Encoding(false));
    }

    public EawHourlyTraceHandle FinalizeTrace(int initializationCount,int reportingCount)
    {
        if(_finalized)throw new InvalidOperationException("Hourly trace session was already finalized.");
        _finalized=true;
        _initializationCount=initializationCount;_reportingCount=reportingCount;
        _stream?.Flush();_stream?.Dispose();
        if(_memory is not null)
        {
            MemoryRegistry[TraceId]=_memory.ToArray();
            // Persist a compact copy too: handles survive a Grasshopper document save even when the process registry does not.
            using var writer=new StreamWriter(Path.Combine(_root,"records.ndjson"),false,new UTF8Encoding(false));
            foreach(var record in _memory)writer.WriteLine(JsonSerializer.Serialize(record,JsonOptions));
        }
        var handle=new EawHourlyTraceHandle
        {
            TraceId=TraceId,Release=_settings.Release,CalculationFingerprint=_settings.CalculationFingerprint,
            ModelFingerprint=_settings.ModelFingerprint,ClimateFingerprint=_settings.ClimateFingerprint,
            TemporalBasis=_settings.TemporalBasis,CalculationMethod=_settings.CalculationMethod,MethodOwner=_settings.MethodOwner,
            Mode=_settings.Mode,StorageMode=_storage,StorageLocation=_root,
            InitializationCount=initializationCount,ReportingCount=reportingCount,Start=_start,End=_end,
            ZoneIds=_zones.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),ObjectIds=_objects.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
            AvailableQuantities=_available.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
        };
        var manifest=EawHourlyTraceSerializer.Manifest(handle);
        var json=JsonSerializer.Serialize(manifest,new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(Path.Combine(_root,"manifest.json"),json,new UTF8Encoding(false));
        var fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
        handle=handle with{ManifestFingerprint=fingerprint};
        File.WriteAllText(Path.Combine(_root,"manifest.json"),JsonSerializer.Serialize(EawHourlyTraceSerializer.Manifest(handle),new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
        return handle;
    }

    /// <summary>
    /// Appends already-calculated validation records to a finalized trace without reopening the solver.
    /// This is used only when a calculation has two legitimate temporal layers, for example an hourly
    /// ISO 52016 execution followed by a calendar-month reporting projection. Records are filtered by
    /// the same user settings as ordinary runtime capture; no values are reconstructed or interpolated.
    /// </summary>
    public static EawHourlyTraceHandle Augment(
        EawHourlyTraceHandle handle,
        IEnumerable<EawHourlyTraceRecord> records,
        EawHourlyTraceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        if(!settings.Enabled)return handle;
        if(string.IsNullOrWhiteSpace(handle.StorageLocation) || !Directory.Exists(handle.StorageLocation))
            throw new DirectoryNotFoundException($"Validation trace storage is unavailable: '{handle.StorageLocation}'.");

        var accepted=records.Where(r=>ShouldInclude(settings,r)).Where(IsFinite).ToArray();
        if(accepted.Length==0)return handle;

        var payloadPath=Path.Combine(handle.StorageLocation,"records.ndjson");
        Directory.CreateDirectory(handle.StorageLocation);
        using(var writer=new StreamWriter(payloadPath,true,new UTF8Encoding(false)))
            foreach(var record in accepted)writer.WriteLine(JsonSerializer.Serialize(record,JsonOptions));

        if(handle.StorageMode==EawHourlyTraceStorageMode.Memory)
        {
            var existing=MemoryRegistry.TryGetValue(handle.TraceId,out var memory)
                ? memory
                : EawHourlyTraceReader.EnumeratePersisted(handle).ToArray();
            // EnumeratePersisted includes the just-appended records when the in-process registry was lost.
            var combined=MemoryRegistry.ContainsKey(handle.TraceId)
                ? existing.Concat(accepted).ToArray()
                : existing.ToArray();
            MemoryRegistry[handle.TraceId]=combined;
        }

        var allAvailable=handle.AvailableQuantities.Concat(accepted.Select(r=>$"{r.Category}.{r.Quantity}"))
            .Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var allZones=handle.ZoneIds.Concat(accepted.Select(r=>r.ZoneId).Where(x=>!string.IsNullOrWhiteSpace(x)))
            .Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var allObjects=handle.ObjectIds.Concat(accepted.Select(r=>r.ObjectId).Where(x=>!string.IsNullOrWhiteSpace(x)))
            .Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var start=accepted.Select(x=>(DateTimeOffset?)x.Timestamp).Append(handle.Start).Where(x=>x is not null).Min();
        var end=accepted.Select(x=>(DateTimeOffset?)x.Timestamp).Append(handle.End).Where(x=>x is not null).Max();

        var updated=handle with
        {
            AvailableQuantities=allAvailable,ZoneIds=allZones,ObjectIds=allObjects,Start=start,End=end,
        };
        return RewriteManifest(updated);
    }

    /// <summary>Bind a finalized trace to the exact Result produced in the same Calculate invocation.
    /// The earlier capture fingerprint is preserved, and the on-disk manifest is
    /// updated atomically with the public handle. Export cannot perform this binding.
    /// </summary>
    public static EawHourlyTraceHandle BindToResult(
        EawHourlyTraceHandle handle, string resultFingerprint, string sourceModelFingerprint)
    {
        ArgumentNullException.ThrowIfNull(handle);
        if (string.IsNullOrWhiteSpace(resultFingerprint) || string.IsNullOrWhiteSpace(sourceModelFingerprint))
            throw new ArgumentException("A completed Result and originating model fingerprint are required for Trace binding.");
        if (!string.Equals(handle.ModelFingerprint, sourceModelFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("TRACE_RESULT_SOURCE_MISMATCH: Trace originated from a different frozen EPB Model.");
        if (!string.IsNullOrEmpty(handle.ResultCalculationFingerprint))
        {
            if (!string.Equals(handle.ResultCalculationFingerprint, resultFingerprint, StringComparison.Ordinal))
                throw new InvalidOperationException("TRACE_RESULT_REBIND_FORBIDDEN: a Trace already belongs to another calculation.");
            return handle;
        }
        if (string.IsNullOrWhiteSpace(handle.StorageLocation) ||
            !File.Exists(Path.Combine(handle.StorageLocation, "manifest.json")))
            throw new FileNotFoundException("TRACE_STORAGE_MISSING: finalized Trace manifest is not available.");
        // Confirm trace identity at its persistent source before publishing new lineage.
        using (var prior = JsonDocument.Parse(File.ReadAllText(Path.Combine(handle.StorageLocation, "manifest.json"))))
        {
            var root = prior.RootElement;
            if (!string.Equals(root.GetProperty("trace_id").GetString(), handle.TraceId, StringComparison.Ordinal) ||
                !string.Equals(root.GetProperty("calculation_fingerprint").GetString(), handle.CalculationFingerprint, StringComparison.Ordinal) ||
                !string.Equals(root.GetProperty("model_fingerprint").GetString(), sourceModelFingerprint, StringComparison.Ordinal))
                throw new InvalidOperationException("TRACE_MANIFEST_IDENTITY_MISMATCH: stored Trace does not match the runtime handle.");
        }
        return RewriteManifest(handle with { ResultCalculationFingerprint = resultFingerprint });
    }

    public static bool TryGetMemory(string traceId,out IReadOnlyList<EawHourlyTraceRecord> records)=>MemoryRegistry.TryGetValue(traceId,out records!);

    private void RecordCore(EawHourlyTraceRecord record)
    {
        if(!Includes(record.Category,record.Quantity,record.Step,record.ZoneId))return;
        if(record.NumericValue is { } v && !double.IsFinite(v))return;
        _available.Add($"{record.Category}.{record.Quantity}");
        if(!string.IsNullOrWhiteSpace(record.ZoneId))_zones.Add(record.ZoneId);
        if(!string.IsNullOrWhiteSpace(record.ObjectId))_objects.Add(record.ObjectId);
        _start=_start is null || record.Timestamp<_start?record.Timestamp:_start;
        _end=_end is null || record.Timestamp>_end?record.Timestamp:_end;
        if(_memory is not null)_memory.Add(record);
        else _stream!.WriteLine(JsonSerializer.Serialize(record,JsonOptions));
    }

    internal static bool PresetIncludes(EawHourlyTraceMode mode,string category,string quantity)
    {
        category=category.ToLowerInvariant();quantity=quantity.ToLowerInvariant();
        if(mode==EawHourlyTraceMode.FullValidation)return true;
        if(mode==EawHourlyTraceMode.Basic)
            return category is "time" or "climate"
                || (category=="thermal" && quantity is "air_c" or "operative_c" or "mrt_c" or "free_float_op_c")
                || (category=="load" && quantity is "signed_w" or "heating_w" or "cooling_w" or "required_signed_w")
                || category=="setpoint"
                || (category=="monthly" && quantity is "heating_need_kwh" or "cooling_need_kwh" or "heat_transfer_heating_kwh" or "heat_transfer_cooling_kwh" or "heat_gains_heating_kwh" or "heat_gains_cooling_kwh")
                || (category=="legacy13790" && quantity is "air_c" or "operative_c" or "free_float_op_c" or "applied_load_w" or "unrestricted_load_w");
        if(mode==EawHourlyTraceMode.Thermal)
            return PresetIncludes(EawHourlyTraceMode.Basic,category,quantity) || category is "surface" or "node" or "ground" or "monthly" or "monthly_physics" or "legacy13790" || (category=="balance" && quantity.Contains("storage",StringComparison.Ordinal));
        if(mode==EawHourlyTraceMode.Controls)
            return PresetIncludes(EawHourlyTraceMode.Basic,category,quantity) || category is "schedule" or "ventilation" or "gains" or "control" or "avf" or "lighting" or "legacy13790";
        if(mode==EawHourlyTraceMode.EnergyBalance)
            return PresetIncludes(EawHourlyTraceMode.Basic,category,quantity) || category is "balance" or "monthly" or "monthly_physics" or "legacy13790";
        return false;
    }

    private static EawHourlyTraceStorageMode ResolveStorage(EawHourlyTraceSettings s,int expectedSteps)
    {
        if(s.StorageMode!=EawHourlyTraceStorageMode.Auto)return s.StorageMode;
        var selected=s.StartStep is { } a && s.EndStep is { } b ? Math.Max(0,b-a+1) : expectedSteps;
        if(s.TemporalBasis==EawValidationTraceTemporalBasis.Monthly && selected<=24)return EawHourlyTraceStorageMode.Memory;
        var narrow=s.Mode is EawHourlyTraceMode.Basic or EawHourlyTraceMode.Controls;
        return selected<=24*31 && narrow?EawHourlyTraceStorageMode.Memory:EawHourlyTraceStorageMode.StreamToDisk;
    }

    private static string ResolveRoot(EawHourlyTraceSettings s,string traceId)
    {
        var parent=string.IsNullOrWhiteSpace(s.OutputDirectory)?Path.Combine(Path.GetTempPath(),"IVANCALC_Eaw","validation-traces"):s.OutputDirectory!;
        return Path.GetFullPath(Path.Combine(parent,$"trace-{traceId}"));
    }

    public void Dispose(){if(!_finalized){_stream?.Dispose();}}

    private static bool ShouldInclude(EawHourlyTraceSettings settings,EawHourlyTraceRecord record)
    {
        if(settings.Mode==EawHourlyTraceMode.Off)return false;
        if(settings.ZoneIds.Count>0 && !string.IsNullOrWhiteSpace(record.ZoneId) && !settings.ZoneIds.Contains(record.ZoneId,StringComparer.Ordinal))return false;
        // Start/End Step apply to the temporal basis authored by the user. A monthly projection appended to
        // an hourly trace has its own 0..11 period index and therefore must not be compared with hourly indices.
        var appendedMonthly=record.Category is "monthly" or "monthly_physics" or "annual" or "method";
        if(!appendedMonthly)
        {
            if(settings.StartStep is { } first && record.Step<first)return false;
            if(settings.EndStep is { } last && record.Step>last)return false;
        }
        if(settings.Mode!=EawHourlyTraceMode.Custom)return PresetIncludes(settings.Mode,record.Category,record.Quantity);
        return settings.CustomQuantities.Contains(record.Quantity,StringComparer.OrdinalIgnoreCase)
            || settings.CustomQuantities.Contains($"{record.Category}.{record.Quantity}",StringComparer.OrdinalIgnoreCase)
            || settings.CustomCategories.Contains(record.Category,StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsFinite(EawHourlyTraceRecord record)=>record.NumericValue is not { } value || double.IsFinite(value);

    private static EawHourlyTraceHandle RewriteManifest(EawHourlyTraceHandle handle)
    {
        var manifest=EawHourlyTraceSerializer.Manifest(handle with{ManifestFingerprint=string.Empty});
        var json=JsonSerializer.Serialize(manifest,new JsonSerializerOptions{WriteIndented=true});
        var fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
        var updated=handle with{ManifestFingerprint=fingerprint};
        File.WriteAllText(Path.Combine(handle.StorageLocation,"manifest.json"),JsonSerializer.Serialize(EawHourlyTraceSerializer.Manifest(updated),new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
        return updated;
    }
}

/// <summary>Read-only API for a trace handle; works for both in-process memory and persisted NDJSON traces.</summary>
public static class EawHourlyTraceReader
{
    public static EawHourlyTraceReadResult Read(EawHourlyTraceHandle handle,EawHourlyTraceQuery? query=null)
    {
        ArgumentNullException.ThrowIfNull(handle);query??=new();
        var rows=Enumerate(handle).Where(r=>Matches(r,query)).ToArray();
        var units=rows.Select(x=>x.Unit).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToArray();
        var unit=units.Length switch{0=>string.Empty,1=>units[0],_=>"mixed"};
        return new(rows,handle.AvailableQuantities,unit,$"Trace {handle.TraceId}: {rows.Length} records; query={(query.Quantity??query.Category??"*")}; storage={handle.StorageMode}.");
    }

    public static IEnumerable<EawHourlyTraceRecord> Enumerate(EawHourlyTraceHandle handle)
    {
        if(handle.StorageMode==EawHourlyTraceStorageMode.Memory && EawHourlyTraceSession.TryGetMemory(handle.TraceId,out var memory))
        {foreach(var x in memory)yield return x;yield break;}
        foreach(var row in EnumeratePersisted(handle))yield return row;
    }

    internal static IEnumerable<EawHourlyTraceRecord> EnumeratePersisted(EawHourlyTraceHandle handle)
    {
        var path=Path.Combine(handle.StorageLocation,"records.ndjson");
        if(!File.Exists(path))throw new FileNotFoundException("Validation trace payload is not available.",path);
        foreach(var line in File.ReadLines(path))
        {
            if(string.IsNullOrWhiteSpace(line))continue;
            var row=JsonSerializer.Deserialize<EawHourlyTraceRecord>(line)??throw new InvalidDataException("Invalid validation trace record.");
            yield return row;
        }
    }

    private static bool Matches(EawHourlyTraceRecord r,EawHourlyTraceQuery q)
        => (string.IsNullOrWhiteSpace(q.Category)||string.Equals(r.Category,q.Category,StringComparison.OrdinalIgnoreCase))
        && (string.IsNullOrWhiteSpace(q.Quantity)||string.Equals(r.Quantity,q.Quantity,StringComparison.OrdinalIgnoreCase)||string.Equals($"{r.Category}.{r.Quantity}",q.Quantity,StringComparison.OrdinalIgnoreCase))
        && (q.Scope is null||r.Scope==q.Scope)
        && (string.IsNullOrWhiteSpace(q.ZoneId)||string.Equals(r.ZoneId,q.ZoneId,StringComparison.Ordinal))
        && (string.IsNullOrWhiteSpace(q.ObjectId)||string.Equals(r.ObjectId,q.ObjectId,StringComparison.Ordinal))
        && (q.NodeIndex is null||r.NodeIndex==q.NodeIndex)
        && (q.StartStep is null||r.Step>=q.StartStep)
        && (q.EndStep is null||r.Step<=q.EndStep);
}

/// <summary>Deterministic export of persisted trace evidence into a portable .eawtrace.zip bundle.</summary>
public static class EawHourlyTraceExporter
{
    private static readonly DateTimeOffset FixedTimestamp=new(2000,1,1,0,0,0,TimeSpan.Zero);

    public static string Export(EawHourlyTraceHandle handle,string targetPath)
    {
        ArgumentNullException.ThrowIfNull(handle);if(string.IsNullOrWhiteSpace(targetPath))throw new ArgumentException("Export path is required.",nameof(targetPath));
        if(!targetPath.EndsWith(".eawtrace.zip",StringComparison.OrdinalIgnoreCase))targetPath += ".eawtrace.zip";
        targetPath=Path.GetFullPath(targetPath);Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        var staging=Path.Combine(Path.GetTempPath(),"IVANCALC_Eaw","trace-export",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try
        {
            File.WriteAllText(Path.Combine(staging,"manifest.json"),JsonSerializer.Serialize(EawHourlyTraceSerializer.Manifest(handle),new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
            WriteGroupedCsv(handle,staging);
            CopyAttachments(handle,staging);
            if(File.Exists(targetPath))File.Delete(targetPath);
            using var fs=new FileStream(targetPath,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            using var zip=new ZipArchive(fs,ZipArchiveMode.Create,false,Encoding.UTF8);
            foreach(var path in Directory.EnumerateFiles(staging,"*",SearchOption.AllDirectories).OrderBy(x=>Path.GetRelativePath(staging,x).Replace('\\','/'),StringComparer.Ordinal))
            {
                var relative=Path.GetRelativePath(staging,path).Replace('\\','/');
                var entry=zip.CreateEntry(relative,CompressionLevel.Optimal);entry.LastWriteTime=FixedTimestamp;
                using var input=File.OpenRead(path);using var output=entry.Open();input.CopyTo(output);
            }
            return targetPath;
        }
        finally{try{Directory.Delete(staging,true);}catch{/* best-effort */}}
    }

    private static void WriteGroupedCsv(EawHourlyTraceHandle handle,string root)
    {
        var writers=new Dictionary<string,StreamWriter>(StringComparer.Ordinal);
        try
        {
            foreach(var row in EawHourlyTraceReader.Enumerate(handle))
            {
                var folder=Folder(row);var path=Path.Combine(root,folder,$"{Safe(row.Category)}.csv");
                if(!writers.TryGetValue(path,out var writer))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    writer=new StreamWriter(path,false,new UTF8Encoding(false));writers[path]=writer;
                    writer.WriteLine("step,time,period_label,initialization,zone_id,object_id,node,quantity,value,text,unit");
                }
                writer.Write(row.Step.ToString(CultureInfo.InvariantCulture));writer.Write(',');writer.Write(Csv(row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss zzz",CultureInfo.InvariantCulture)));writer.Write(',');writer.Write(Csv(row.PeriodLabel));writer.Write(',');writer.Write(row.Initialization?"true":"false");writer.Write(',');writer.Write(Csv(row.ZoneId));writer.Write(',');writer.Write(Csv(row.ObjectId));writer.Write(',');writer.Write(row.NodeIndex?.ToString(CultureInfo.InvariantCulture)??string.Empty);writer.Write(',');writer.Write(Csv(row.Quantity));writer.Write(',');writer.Write(row.NumericValue?.ToString("R",CultureInfo.InvariantCulture)??string.Empty);writer.Write(',');writer.Write(Csv(row.TextValue??string.Empty));writer.Write(',');writer.WriteLine(Csv(row.Unit));
            }
        }
        finally{foreach(var w in writers.Values)w.Dispose();}
    }

    private static void CopyAttachments(EawHourlyTraceHandle handle,string staging)
    {
        if(string.IsNullOrWhiteSpace(handle.StorageLocation)||!Directory.Exists(handle.StorageLocation))return;
        foreach(var top in new[]{"system","diagnostics"})
        {
            var source=Path.Combine(handle.StorageLocation,top);if(!Directory.Exists(source))continue;
            foreach(var file in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories))
            {
                var rel=Path.GetRelativePath(handle.StorageLocation,file);var dst=Path.Combine(staging,rel);Directory.CreateDirectory(Path.GetDirectoryName(dst)!);File.Copy(file,dst,true);
            }
        }
    }

    private static string Folder(EawHourlyTraceRecord r)=>r.Scope switch
    {
        EawHourlyTraceScope.Zone=>Path.Combine("zones",Safe(string.IsNullOrWhiteSpace(r.ZoneId)?"global":r.ZoneId)),
        EawHourlyTraceScope.Surface=>Path.Combine("surfaces",Safe(r.ObjectId)),
        EawHourlyTraceScope.Opening=>Path.Combine("windows",Safe(r.ObjectId)),
        EawHourlyTraceScope.ThermalNode=>Path.Combine("nodes",Safe(r.ObjectId)),
        EawHourlyTraceScope.Control=>Path.Combine("controls",Safe(string.IsNullOrWhiteSpace(r.ObjectId)?r.ZoneId:r.ObjectId)),
        EawHourlyTraceScope.System=>"system",
        EawHourlyTraceScope.Diagnostic=>"diagnostics",
        _=>"global",
    };
    private static string Safe(string value)=>string.Concat((value??string.Empty).Select(c=>char.IsLetterOrDigit(c)||c is '-' or '_' or '.'?c:'_')) is {Length:>0} s?s:"unnamed";
    private static string Csv(string value)=>'"'+(value??string.Empty).Replace("\"","\"\"")+'"';
}

internal static class EawHourlyTraceSerializer
{
    public static object Manifest(EawHourlyTraceHandle h)=>new
    {
        format=h.FormatVersion,trace_id=h.TraceId,release=h.Release,mode=h.Mode.ToString(),storage=h.StorageMode.ToString(),
        temporal_basis=h.TemporalBasis.ToString(),calculation_method=h.CalculationMethod,method_owner=h.MethodOwner,
        calculation_fingerprint=h.CalculationFingerprint,result_calculation_fingerprint=h.ResultCalculationFingerprint,model_fingerprint=h.ModelFingerprint,climate_fingerprint=h.ClimateFingerprint,
        manifest_fingerprint=h.ManifestFingerprint,initialization_steps=h.InitializationCount,reporting_steps=h.ReportingCount,
        initialization_hours=h.TemporalBasis is EawValidationTraceTemporalBasis.Hourly or EawValidationTraceTemporalBasis.LegacyIso13790Hourly or EawValidationTraceTemporalBasis.HourlyWithMonthlyProjection?h.InitializationCount:0,
        reporting_hours=h.TemporalBasis is EawValidationTraceTemporalBasis.Hourly or EawValidationTraceTemporalBasis.LegacyIso13790Hourly or EawValidationTraceTemporalBasis.HourlyWithMonthlyProjection?h.ReportingCount:0,
        start=h.Start,end=h.End,zones=h.ZoneIds,objects=h.ObjectIds,quantities=h.AvailableQuantities,
        temporal_authority=new
        {
            thermal_need=h.TemporalBasis switch
            {
                EawValidationTraceTemporalBasis.Monthly=>"MONTHLY_METHOD_NATIVE",
                EawValidationTraceTemporalBasis.LegacyIso13790Hourly=>"HOURLY_ISO13790_LEGACY",
                EawValidationTraceTemporalBasis.HourlyWithMonthlyProjection=>"HOURLY_ISO52016_WITH_MONTHLY_REPORTING_PROJECTION",
                _=>"HOURLY_ISO52016",
            },
            controller_auxiliary=h.TemporalBasis==EawValidationTraceTemporalBasis.Hourly?"HOURLY_WHEN_CALCULATED":"NOT_INFERRED",
            h5056_final_energy="MONTHLY_ONLY_WHEN_AT_SYSTEM_LAYER_EXECUTED",
            h5058_final_energy="MONTHLY_ONLY_WHEN_AT_SYSTEM_LAYER_EXECUTED",
            fabricated_hourly_final_energy=false,
        },
        note="Validation instrumentation shared by hourly, monthly and ISO 13790 legacy calculation routes. Trace capture does not change normative solver inputs or calculation ownership."
    };
}
