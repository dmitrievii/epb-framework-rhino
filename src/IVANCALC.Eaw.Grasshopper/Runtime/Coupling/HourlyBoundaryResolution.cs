using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core;
using IVANCALC.Epb.Core.Climate;
using Hydro=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicMaterializer;
using Env=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnvironmentalMaterializer;
using Native=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Independent reporting-year inputs. Static equipment remains in the frozen Zone Manager snapshot.
/// Compact profile passports are opt-in; missing source values are not inferred. Calendar replay uses native ISO preparation.</summary>
public static class HourlyBoundaryResolution
{
    public sealed record Boundary([property:JsonRequired] string SnapshotFingerprint,[property:JsonRequired] string Evidence,
        [property:JsonRequired] IReadOnlyList<DateTimeOffset> WeatherTimestamps,
        [property:JsonRequired] IReadOnlyList<Hydro.DhwProfile> Dhw,
        IReadOnlyList<Hydro.Hour>? HydronicHours=null,
        Env.Passport? Environmental=null, Native.Sources? Supplemental=null,
        bool RatedPowerAllocation=false,IReadOnlyDictionary<string,double>? ExplicitWeights=null,ResourcePolicy? Resources=null,ProfileBoundaries.Passport? Profiles=null);
    // JSON supports compact E5C2 profile passports in addition to the E5C1 hydronic data.
    private sealed record FileBoundary([property:JsonRequired] string SnapshotFingerprint,[property:JsonRequired] string Evidence,
        [property:JsonRequired] DateTimeOffset[] WeatherTimestamps,[property:JsonRequired] FileDhw[] Dhw,FileHour[]? HydronicHours=null,ResourcePolicy? Resources=null,ProfileBoundaries.Passport? Profiles=null);
    private sealed record FileDhw([property:JsonRequired] string TankId,[property:JsonRequired] double[] LitresByLocalHour,
        [property:JsonRequired] double ColdCelsius,[property:JsonRequired] double TapCelsius,[property:JsonRequired] string Evidence);
    private sealed record FileHour([property:JsonRequired] int LocalHour,[property:JsonRequired] double[] StepHours,
        Dictionary<string,double>? DewPoints=null,Dictionary<string,double>? ExternalChargeKw=null);
    private static readonly JsonSerializerOptions Json=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    private static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException("E5C1-HOLD: "+message);}
    private static bool Source(string? value)=>value is not null&&(value.StartsWith("MODEL:",StringComparison.Ordinal)&&value.Length>6||value.StartsWith("MEASURED:",StringComparison.Ordinal)&&value.Length>9);
    public static Boundary Parse(string text)
    {
        // No implicit file access from GH panel strings: only literal JSON is accepted.
        using var document=JsonDocument.Parse(text);
        void Unique(JsonElement node)
        {
            if(node.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.Ordinal);foreach(var property in node.EnumerateObject()){Need(names.Add(property.Name),"Duplicate JSON field: "+property.Name);Unique(property.Value);}}
            else if(node.ValueKind==JsonValueKind.Array)foreach(var item in node.EnumerateArray())Unique(item);
        }
        Unique(document.RootElement);
        // The historical exterior input predates required JSON annotations. Never silently default a missing coefficient.
        if(document.RootElement.TryGetProperty("Profiles",out var profile)&&profile.ValueKind==JsonValueKind.Object&&profile.TryGetProperty("Air",out var air)&&air.ValueKind==JsonValueKind.Array)
        {
            void Fields(JsonElement row,params string[] names){Need(row.ValueKind==JsonValueKind.Object&&names.All(n=>row.TryGetProperty(n,out var value)&&value.ValueKind!=JsonValueKind.Null),"Incomplete exterior source fields: "+string.Join(",",names));}
            foreach(var unit in air.EnumerateArray())if(unit.ValueKind==JsonValueKind.Object&&unit.TryGetProperty("Zones",out var zones)&&zones.ValueKind==JsonValueKind.Array)foreach(var zone in zones.EnumerateArray())if(zone.ValueKind==JsonValueKind.Object&&zone.TryGetProperty("ExteriorTemplate",out var frame))
            {
                Fields(frame,"ZoneId","Scenario","Hour","ReferenceDensityKgM3","ReferenceOutdoorTemperatureK","OutdoorTemperatureK","ZoneTemperatureK","OutdoorDensityKgM3","ZoneDensityKgM3","SiteWindSpeedMS","PressurePaths","Windows","PrescribedPaths","BracketLowerPa","BracketUpperPa","MassToleranceKgH","PressureTolerancePa","MaxIterations");
                if(frame.GetProperty("PressurePaths").ValueKind==JsonValueKind.Array)foreach(var row in frame.GetProperty("PressurePaths").EnumerateArray())Fields(row,"Id","Category","HeightM","WindCp","CoefficientM3HPerPaPowN","Exponent","Source");
                if(frame.GetProperty("Windows").ValueKind==JsonValueKind.Array)foreach(var row in frame.GetProperty("Windows").EnumerateArray())Fields(row,"Id","MidHeightM","FreeOpeningHeightM","Divisions","WindCp","CoefficientM3HPerPaPowN","Exponent","Source");
            }
        }
        // State properties have no implicit physical zero: zero solar/visible transmission is a valid explicit value.
        if(document.RootElement.TryGetProperty("Profiles",out var advancedProfile)&&advancedProfile.ValueKind==JsonValueKind.Object&&advancedProfile.TryGetProperty("Advanced",out var advanced)&&advanced.ValueKind==JsonValueKind.Object&&advanced.TryGetProperty("Adaptive",out var adaptive)&&adaptive.ValueKind==JsonValueKind.Array)
        {
            void RequiredFields(JsonElement row,params string[] names)=>Need(row.ValueKind==JsonValueKind.Object&&names.All(n=>row.TryGetProperty(n,out var v)&&v.ValueKind!=JsonValueKind.Null),"Incomplete adaptive source fields: "+string.Join(",",names));
            foreach(var row in adaptive.EnumerateArray())
            {
                RequiredFields(row,"Settings","States","Signals24");
                RequiredFields(row.GetProperty("Settings"),"ControlType","ElementFamily","SpaceCategory");
                var states=row.GetProperty("States");Need(states.ValueKind==JsonValueKind.Array,"Adaptive states must be an array");
                foreach(var state in states.EnumerateArray())
                {
                    RequiredFields(state,"ElementId","StateNumber","StateExtensionNumber","State");
                    RequiredFields(state.GetProperty("State"),"StateId","ThermalTransmittanceWattsPerSquareMetreKelvin","TotalSolarEnergyTransmittance","DaylightTransmittance","ControlProvenance");
                }
            }
        }
        var x=JsonSerializer.Deserialize<FileBoundary>(text,Json)??throw new InvalidOperationException("E5C1-HOLD: missing boundary object");
        Need(x.Dhw is not null&&x.Dhw.All(d=>d is not null&&d.LitresByLocalHour is not null)&&x.WeatherTimestamps is not null&& (x.HydronicHours is null||x.HydronicHours.All(h=>h is not null&&h.StepHours is not null)),"Null boundary row or axis");
        return new(x.SnapshotFingerprint,x.Evidence,x.WeatherTimestamps!,x.Dhw!.Select(d=>new Hydro.DhwProfile(d.TankId,d.LitresByLocalHour,d.ColdCelsius,d.TapCelsius,d.Evidence)).ToArray(),x.HydronicHours?.Select(h=>new Hydro.Hour(h.LocalHour,h.StepHours,h.DewPoints,h.ExternalChargeKw)).ToArray(),Resources:x.Resources,Profiles:x.Profiles);
    }
    public static T[] Replay<T>(IReadOnlyList<T> reporting,int initialization,int annual)
    {
        Need(annual>0&&initialization>=0&&initialization<=annual&&reporting.Count==annual,"Reporting-year coverage mismatch");
        var result=new T[checked(initialization+annual)];
        for(int h=0;h<result.Length;h++)result[h]=reporting[(h-initialization+annual)%annual];
        return result;
    }
    public static void ValidateAxis(IReadOnlyList<DateTimeOffset> reporting,IReadOnlyList<EpbWeatherSample> prepared,int initialization,int annual)
    {
        Need(reporting.Count==annual&&prepared.Count==checked(initialization+annual)&&initialization>=0&&initialization<=annual&&annual>0,"Reporting-year timestamp coverage mismatch");
        for(int h=0;h<annual;h++)Need(reporting[h].EqualsExact(prepared[h+initialization].Timestamp),"Weather timestamp/offset mismatch at reporting hour "+h);
        for(int h=0;h<initialization;h++)Need(prepared[h]==prepared[h+annual],"Prepared weather replay mismatch at initialization hour "+h);
    }
    public static Native.Request Resolve(EawModel model,Boundary? boundary,EawIso52016HourlyMaterialization material)
    {
        var binding=model.PhysicalEquipmentSnapshot??throw new InvalidOperationException("E5C1-HOLD: missing frozen snapshot");
        Need(binding.Plan.Systems?.StaticHydronicEquipment is not null,"Complete static hydronic passport required; otherwise connect a typed legacy physical request");
        Need(material.IsReady&&material.InputsByZoneId.Count>0,"Unresolved or empty thermal calendar");
        var first=material.InputsByZoneId.Values.First();int init=first.InitializationHours,annual=first.AnnualHours;
        var calendar=Env.Calendar.From(material,"MODEL:Native Calculate prepared weather and operating profiles");
        Need(material.IsReady&&material.InputsByZoneId.Values.All(z=>z.InitializationHours==init&&z.AnnualHours==annual),"Unresolved common thermal calendar");
        if(boundary is not null)
        {
            Need(boundary.SnapshotFingerprint==binding.Fingerprint&&Source(boundary.Evidence),"Foreign/stale boundary or missing MODEL/MEASURED provenance");
            Need(boundary.WeatherTimestamps is not null&&boundary.Dhw is not null,"Missing explicit reporting timestamps or DHW roster");
            ValidateAxis(boundary.WeatherTimestamps!,calendar.Weather,init,annual);
        }
        var dhw=boundary?.Dhw??[];
        var environment=boundary?.Environmental??new Env.Passport([],[],[],[],"MODEL:Zone Manager static environmental ownership; no independent optional controls supplied");
        var supplemental=boundary?.Supplemental;
        if(ProfileBoundaries.Merge(binding.Plan.Systems?.PhysicalProfileSources,boundary?.Profiles) is {} profiles)
        {
            var generated=ProfileBoundaries.Materialize(model,material,profiles,supplemental,environment,dhw);
            dhw=generated.Dhw;environment=generated.Environment;supplemental=generated.Supplemental;
        }
        Need(dhw.All(d=>d is not null&&d.LitresByLocalHour is not null&&d.LitresByLocalHour.Count==24&&d.LitresByLocalHour.All(v=>double.IsFinite(v)&&v>=0)&&double.IsFinite(d.ColdCelsius)&&double.IsFinite(d.TapCelsius)&&d.TapCelsius>=d.ColdCelsius&&Source(d.Evidence)),"Invalid or unsourced DHW daily profile");
        var expected=binding.Plan.EquipmentAdmissionSnapshot?.Storage?.Units.Where(t=>t.Kind==IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageKind.DhwCylinder).Select(t=>t.Id).OrderBy(x=>x,StringComparer.Ordinal).ToArray()??[];
        Need(dhw.Select(d=>d.TankId).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(expected),"Supply exactly one independent DHW profile per authored cylinder");
        var hours=boundary?.HydronicHours is {} h?Replay(h,init,annual):calendar.Weather.Select(w=>new Hydro.Hour(Env.SourceHour(w,calendar.TimestampMeaning)-1,[1d])).ToArray();
        Need(hours.Select((row,i)=>row is not null&&row.LocalHour==Env.SourceHour(calendar.Weather[i],calendar.TimestampMeaning)-1&&row.StepHours is {Count:>0}&&row.StepHours.All(s=>double.IsFinite(s)&&s>0)&&Math.Abs(row.StepHours.Sum()-1)<1e-10).All(x=>x),"Hydronic schedule clock or substep mismatch");
        // Typed independent environmental data are on the reporting-year axis; never replay an already prepared series.
        environment=environment with {Comfort=environment.Comfort.Select(c=>c with {CoolingClothing=Replay(c.CoolingClothing,init,annual),RelativeVelocityMS=Replay(c.RelativeVelocityMS,init,annual),VapourPressurePa=c.VapourPressurePa is null?null:Replay(c.VapourPressurePa,init,annual)}).ToArray(),Daylight=environment.Daylight.Select(d=>d with {Lux=Replay(d.Lux,init,annual)}).ToArray(),Adaptive=environment.Adaptive.Select(a=>a with {Signals=Replay(a.Signals,init,annual)}).ToArray()};
        return new(binding.Fingerprint,StaticHydronicAuthoring.IndependentRequest(dhw),environment,boundary?.Evidence??"MODEL:Automatic static equipment binding and native prepared calendar",hours,boundary?.RatedPowerAllocation??false,boundary?.ExplicitWeights,ExpandSupplemental(supplemental,calendar,init,annual));
    }
    private static Native.Sources? ExpandSupplemental(Native.Sources? source,Env.Calendar calendar,int init,int annual)
    {
        if(source is null)return null;
        Need(Source(source.Evidence),"Independent source provenance required");
        // Stage J2 consumes annual demands and source hours; EN7 and lighting consume prepared hours.
        var exterior=source.ExteriorAirflow?.ToDictionary(p=>p.Key,p=>{
            Need(p.Value.Count==annual&&p.Value.Select((v,h)=>v is not null&&v.Hour==h&&v.ZoneId==p.Key).All(x=>x),"Exterior airflow reporting-year identity mismatch: "+p.Key);
            return (IReadOnlyList<En16798Part7Method1Expanded.Input>)Replay(p.Value,init,annual).Select((v,h)=>v with {Hour=h}).ToArray();
        },StringComparer.Ordinal);
        var lighting=source.Lighting;
        if(lighting is not null)
        {
            var prepared=lighting.CircuitHoursByZoneId.ToDictionary(p=>p.Key,p=>{
                Need(p.Value.Count==annual&&p.Value.Select((v,h)=>v is not null&&v.ZoneId==p.Key&&v.IntervalStartUtc==calendar.Weather[h+init].Timestamp.ToUniversalTime()).All(x=>x),"Lighting reporting-year timestamp/zone mismatch: "+p.Key);
                return (IReadOnlyList<Ivancalc.Epb.En15193.LightingHourInput>)Replay(p.Value,init,annual);
            },StringComparer.Ordinal);
            lighting=lighting with {CircuitHoursByZoneId=prepared};
        }
        return source with {ExteriorAirflow=exterior,Lighting=lighting};
    }
    /// <summary>Existing D6 fixture-calibrated estimate, not a general upper bound. Uses prepared hours including initialization.</summary>
    public static EvidenceResourceAdmission.Estimate Estimate(int zones,int hours,int surfaces)
    {
        Need(zones>0&&hours>0&&surfaces>=0,"Invalid resource dimensions");
        checked {long zh=(long)zones*hours;long ram=3584*zh+256L*surfaces*hours;return new(ram,2*ram,640L*1024*1024+128*zh);}
    }
    /// <summary>Optional user caps never increase observed resources; both reserves remain fixed.</summary>
    public sealed record ResourcePolicy(long? MaximumRamBytes=null,long? MaximumDiskBytes=null,string? ScratchRoot=null);
    public sealed record ResourceReceipt(EvidenceResourceAdmission.Estimate Estimate,EvidenceResourceAdmission.Budget Observed,EvidenceResourceAdmission.Budget EffectiveBudget,EvidenceResourceAdmission.Decision Decision,long ReserveBytes,string Scope,long? ActualScratchBytes=null);
    public static string ScratchRoot(ResourcePolicy? policy)=>Path.GetFullPath(policy?.ScratchRoot??Path.GetTempPath());
    public static ResourceReceipt Admit(int zones,int hours,int surfaces,ResourcePolicy? policy=null)
    {
        Need(policy?.MaximumRamBytes is not <0&&policy?.MaximumDiskBytes is not <0,"Negative resource cap");
        var estimate=Estimate(zones,hours,surfaces);var budget=EvidenceResourceAdmission.Observe(ScratchRoot(policy));const long reserve=512L*1024*1024;
        var effective=new EvidenceResourceAdmission.Budget(Math.Min(budget.RamBytes,policy?.MaximumRamBytes??long.MaxValue),Math.Min(budget.DiskBytes,policy?.MaximumDiskBytes??long.MaxValue));
        var decision=EvidenceResourceAdmission.Select(estimate,effective.RamBytes,effective.DiskBytes,reserve,reserve);
        return new(estimate,budget,effective,decision,reserve,"D6 mixed-phase fixture calibration; advisory extrapolation, not a guaranteed memory bound. Binary disk receipts are ephemeral; export before closing the project.");
    }
}
