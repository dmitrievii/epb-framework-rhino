using System.Reflection;
using System.Text.Json;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Eaw.BuildingIntegration;

public enum Sia2024Scenario { Existing, Standard, Target }

public sealed record Sia2024ScenarioReference(
    string Scenario,
    double HeatingSetpointC,
    double CoolingSetpointC,
    double? OccupancyAreaM2PerPerson,
    double? ActivityMet,
    double? EquipmentPowerWm2,
    double? ProcessPowerWm2,
    double? LightingReferencePowerWm2,
    double? LightingTargetLux,
    string? LightingPresenceType,
    double? SourceTLightPresentHoursPerDay,
    double? VisibleTransmittanceReference,
    double? VentilationRateNonPersonM3hM2,
    double? ProcessOutdoorAirM3hM2,
    IReadOnlyList<double> SourceLighting24,
    IReadOnlyList<double> LightingUsageAvailability24,
    IReadOnlyList<double> SourceVentilation24,
    IReadOnlyDictionary<string,double?> ScenarioMetadata);

public sealed record Sia2024RoomProfile(
    string Id,
    string Code,
    string DisplayName,
    IReadOnlyList<double> Occupancy24,
    IReadOnlyList<double> Equipment24,
    int DaysOffPerWeek,
    IReadOnlyList<double> MonthlySimultaneousProfile,
    IReadOnlyDictionary<Sia2024Scenario,Sia2024ScenarioReference> Scenarios,
    EpbSourceReference Provenance)
{
    public Sia2024ScenarioReference Resolve(Sia2024Scenario scenario) =>
        Scenarios.TryGetValue(scenario,out var value) ? value : throw new KeyNotFoundException($"SIA2024 scenario {scenario} is not available for {Id}.");
}

public sealed record EawBuildingUseMixEntry(string ProfileId,string DisplayName,double FloorAreaPercent);
public sealed record EawBuildingUseMixTemplate(
    string Id,string DisplayName,IReadOnlyList<EawBuildingUseMixEntry> Entries,double TotalPercent,string Source,
    double SourceTotalPercent,string? CorrectionNote)
{
    public bool IsAreaClosed => Math.Abs(TotalPercent-100d)<=1e-9;
    public bool IsCorrected => !string.IsNullOrWhiteSpace(CorrectionNote);
}

/// <summary>
/// Source-preserving provider derived from the user-supplied SIA2024 profile generator. The source is an
/// ExternalDependency, not verified normative SIA text. Envelope/system scenario fields are reference metadata only.
/// </summary>
public static class Sia2024UserCodeProfileLibrary
{
    public const string DatasetId="SIA2024_USER_CODE_PROFILE_LIBRARY_V4";
    // Historical identifiers remain as frozen evidence for old package gates; runtime consumes V4.
    private const string PreviousDatasetId="SIA2024_USER_CODE_PROFILE_LIBRARY_V3";
    public const string SourceSha256="7f6225ed32a605aaa8244ef484972144665330449e86918df1da62d9a26f6761";
    public const string CorrectionSha256="e69e19c3388778ae198641f47ad71d9b5c23bf341b310b24ef38b01b1a5dccbd";
    private const string ResourceSuffix="sia2024_user_code_profile_library_v4.json";
    private const string PreviousResourceSuffix="sia2024_user_code_profile_library_v3.json";
    private static readonly Lazy<State> Loaded=new(Load,LazyThreadSafetyMode.ExecutionAndPublication);

    public static IReadOnlyList<Sia2024RoomProfile> Profiles => Loaded.Value.Profiles;
    public static IReadOnlyList<EawBuildingUseMixTemplate> BuildingTemplates => Loaded.Value.Buildings;

    public static Sia2024RoomProfile Resolve(string idOrName)
    {
        var text=(idOrName??string.Empty).Trim();
        var row=Profiles.FirstOrDefault(x=>string.Equals(x.Id,text,StringComparison.OrdinalIgnoreCase)||string.Equals(x.DisplayName,text,StringComparison.OrdinalIgnoreCase));
        return row??throw new KeyNotFoundException($"Unknown SIA2024 user-code room profile '{idOrName}'.");
    }

    public static EawBuildingUseMixTemplate ResolveBuildingTemplate(string idOrName)
    {
        var text=(idOrName??string.Empty).Trim();
        var row=BuildingTemplates.FirstOrDefault(x=>string.Equals(x.Id,text,StringComparison.OrdinalIgnoreCase)||string.Equals(x.DisplayName,text,StringComparison.OrdinalIgnoreCase));
        return row??throw new KeyNotFoundException($"Unknown SIA2024 user-code building template '{idOrName}'.");
    }

    public static EpbOccupancyOperatingProfile MaterializeOperatingProfile(Sia2024RoomProfile room,Sia2024Scenario scenario)
        => MaterializeOperatingProfile(room,scenario,new Sia2024CanonicalOverrides());

    public static EpbOccupancyOperatingProfile MaterializeOperatingProfile(Sia2024RoomProfile room,Sia2024Scenario scenario,Sia2024CanonicalOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(overrides);
        // Repair18: the v4 canonical dependency resolver is now the single SIA materialization path.
        // This guarantees that default profiles and project overrides use the same recalculated
        // occupancy/lighting/IAQ/LPB/ventilation/DHW dependency graph and provenance semantics.
        return Sia2024CanonicalProfileRuntime.MaterializeOperatingProfile(room,scenario,overrides);
    }

    private sealed record State(IReadOnlyList<Sia2024RoomProfile> Profiles,IReadOnlyList<EawBuildingUseMixTemplate> Buildings,JsonDocument Raw);
    private static State Load()
    {
        var asm=typeof(Sia2024UserCodeProfileLibrary).Assembly;
        var resource=asm.GetManifestResourceNames().SingleOrDefault(x=>x.EndsWith(ResourceSuffix,StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Embedded SIA profile resource '*{ResourceSuffix}' is missing.");
        using var stream=asm.GetManifestResourceStream(resource)??throw new InvalidOperationException("Could not open SIA profile resource.");
        var doc=JsonDocument.Parse(stream);
        var root=doc.RootElement;
        if(root.GetProperty("profileCount").GetInt32()!=45||root.GetProperty("buildingTemplateCount").GetInt32()!=20)
            throw new InvalidOperationException("SIA profile resource census mismatch; expected 45 room profiles and 20 building templates.");
        if(!string.Equals(root.GetProperty("sourceSha256").GetString(),SourceSha256,StringComparison.Ordinal))
            throw new InvalidOperationException("SIA profile source SHA-256 does not match the frozen user-code dependency.");
        if(!string.Equals(root.GetProperty("correctionSha256").GetString(),CorrectionSha256,StringComparison.Ordinal))
            throw new InvalidOperationException("SIA profile correction overlay SHA-256 does not match the frozen user correction dependency.");
        var source=new EpbSourceReference("SIA2024_USER_CODE_PROFILE_LIBRARY",null,EvidenceStatus:EpbSourceEvidenceStatus.ExternalDependency,
            Note:$"{DatasetId}; source SHA-256={SourceSha256}; correction overlay SHA-256={CorrectionSha256}; user-supplied code plus explicit user corrections; not verified normative SIA text.");
        var profiles=new List<Sia2024RoomProfile>();
        foreach(var p in root.GetProperty("profiles").EnumerateArray())
        {
            var scenarios=new Dictionary<Sia2024Scenario,Sia2024ScenarioReference>();
            foreach(var scenario in Enum.GetValues<Sia2024Scenario>())
            {
                var j=p.GetProperty("scenarios").GetProperty(scenario.ToString());
                var meta=j.GetProperty("scenarioReference").EnumerateObject().ToDictionary(x=>x.Name,x=>NullableDouble(x.Value),StringComparer.Ordinal);
                scenarios[scenario]=new(
                    scenario.ToString(),RequiredDouble(j,"heatingSetpointC"),RequiredDouble(j,"coolingSetpointC"),NullableDouble(j,"occupancyAreaM2PerPerson"),NullableDouble(j,"activityMet"),
                    NullableDouble(j,"equipmentPowerWm2"),NullableDouble(j,"processPowerWm2"),NullableDouble(j,"lightingReferencePowerWm2"),NullableDouble(j,"lightingTargetLux"),
                    Text(j,"lightingPresenceType"),NullableDouble(j,"sourceTLightPresentHoursPerDay"),NullableDouble(j,"visibleTransmittanceReference"),NullableDouble(j,"ventilationRateNonPersonM3hM2"),NullableDouble(j,"processOutdoorAirM3hM2"),
                    Array(j,"sourceLighting24",24),Array(j,"lightingUsageAvailability24",24),Array(j,"sourceVentilation24",24),meta);
            }
            profiles.Add(new(
                p.GetProperty("id").GetString()!,p.GetProperty("code").GetString()!,p.GetProperty("sourceName").GetString()!,
                Array(p,"occupancy24",24),Array(p,"equipment24",24),p.GetProperty("daysOffPerWeek").GetInt32(),Array(p,"monthlySimultaneousProfile",12),scenarios,source));
        }
        var buildings=root.GetProperty("buildingTemplates").EnumerateArray().Select(b=>new EawBuildingUseMixTemplate(
            b.GetProperty("id").GetString()!,b.GetProperty("sourceName").GetString()!,
            b.GetProperty("entries").EnumerateArray().Select(e=>new EawBuildingUseMixEntry(e.GetProperty("profileId").GetString()!,e.GetProperty("sourceName").GetString()!,e.GetProperty("floorAreaPercent").GetDouble())).ToArray(),
            b.GetProperty("totalPercent").GetDouble(),DatasetId,
            b.TryGetProperty("sourceTotalPercent",out var st)?st.GetDouble():b.GetProperty("totalPercent").GetDouble(),
            b.TryGetProperty("correctionNote",out var cn)&&cn.ValueKind==JsonValueKind.String?cn.GetString():null)).ToArray();
        return new(profiles,buildings,doc);
    }

    internal static JsonElement RawScenarioInput(string id,Sia2024Scenario scenario)
        => RawScenario(id,scenario).GetProperty("inputSnapshot");

    internal static JsonElement RawScenarioResolved(string id,Sia2024Scenario scenario)
        => RawScenario(id,scenario).GetProperty("fullResolved");

    private static JsonElement RawScenario(string id,Sia2024Scenario scenario)
    {
        var p=Loaded.Value.Raw.RootElement.GetProperty("profiles").EnumerateArray().Single(x=>string.Equals(x.GetProperty("id").GetString(),id,StringComparison.Ordinal));
        return p.GetProperty("scenarios").GetProperty(scenario.ToString());
    }
    private static double? Get(JsonElement e,string name)=>NullableDouble(e,name);
    private static double? MeanNullable(double? a,double? b)=>a.HasValue&&b.HasValue?(a.Value+b.Value)/2d:a??b;
    private static double RequiredDouble(JsonElement e,string name)=>NullableDouble(e,name)??throw new InvalidOperationException($"Required SIA field '{name}' is null.");
    private static double? NullableDouble(JsonElement e,string name)=>e.TryGetProperty(name,out var v)?NullableDouble(v):null;
    private static double? NullableDouble(JsonElement v)=>v.ValueKind==JsonValueKind.Number?v.GetDouble():null;
    private static string? Text(JsonElement e,string name)=>e.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
    private static IReadOnlyList<double> Array(JsonElement e,string name,int expected)
    {
        if(!e.TryGetProperty(name,out var v)||v.ValueKind!=JsonValueKind.Array) return Enumerable.Repeat(0d,expected).ToArray();
        var a=v.EnumerateArray().Select(x=>x.ValueKind==JsonValueKind.Number?x.GetDouble():0d).ToArray();
        if(a.Length!=expected)throw new InvalidOperationException($"SIA field '{name}' must contain {expected} values, got {a.Length}.");
        if(a.Any(x=>!double.IsFinite(x)||x<0d))throw new InvalidOperationException($"SIA field '{name}' contains invalid schedule values.");
        return a;
    }
}
