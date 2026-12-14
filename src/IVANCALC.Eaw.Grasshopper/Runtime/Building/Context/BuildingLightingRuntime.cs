using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;
using Ivancalc.Epb.En15193;
using Gain=IVANCALC.Epb.Iso52016.Iso52016UnifiedMultizoneMatrix.LightingGain;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Explicit lighting ownership for the prepared thermal calendar. No national ledger posting.</summary>
public static class BuildingLightingRuntime
{
    public sealed record Event(LightingHourInput Input,bool? Occupied=null,double? DeskDaylightLux=null,string? DaylightSourceId=null);
    public sealed record Circuit(IReadOnlyList<Event> Hours,EpbLightingRuntimeControl? Control=null,bool DimmingAvailable=false,bool InitialOn=false);
    public sealed record Configuration(IReadOnlyList<Circuit> Circuits,IReadOnlyDictionary<string,IReadOnlyList<double>> ReplacedProfileWattsByZone,string ProfileSourceId);
    public sealed record Receipt(int Hour,bool Initialization,LightingHourResult Energy,double? DaylightLux,double? ArtificialLux,bool? On,double? PowerFraction,string? DaylightSourceId);
    internal sealed record Prepared(string Fingerprint,IReadOnlyList<IReadOnlyList<Receipt>> Hours,IReadOnlyList<IReadOnlyDictionary<string,Gain>> Gains);
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("D2B-HOLD: "+message);}
    private static bool Sourced(string? s)=>s is not null&&(s.StartsWith("MODEL:",StringComparison.Ordinal)&&s.Length>6||s.StartsWith("MEASURED:",StringComparison.Ordinal)&&s.Length>9);
    internal static Prepared Prepare(Configuration cfg,IReadOnlyList<Iso52016HourlySolverInput> zones)
    {
        using var phase=CoupledHourlyPerformance.Measure("lighting_prepare");
        int count=zones[0].Boundary.Count;
        Require(cfg.Circuits.Count>0&&Sourced(cfg.ProfileSourceId),"Explicit lighting/profile source required");
        Require(cfg.Circuits.All(c=>c.Hours.Count==count&&count>0),"One event per circuit and prepared hour required");
        var circuits=cfg.Circuits.OrderBy(c=>c.Hours[0].Input.CircuitId,StringComparer.Ordinal).ToArray();
        Require(circuits.Select(c=>c.Hours[0].Input.CircuitId).Distinct(StringComparer.Ordinal).Count()==circuits.Length,"Duplicate physical lighting circuit ID");
        var owners=circuits.Select(c=>c.Hours[0].Input.ZoneId).ToHashSet(StringComparer.Ordinal);
        Require(owners.SetEquals(cfg.ReplacedProfileWattsByZone.Keys)&&owners.All(id=>zones.Any(z=>z.Zone.ZoneId==id)),"Exact replacement coverage for controlled lighting zones required");
        foreach(var (id,series) in cfg.ReplacedProfileWattsByZone)
        {
            var z=zones.Single(z=>z.Zone.ZoneId==id);
            Require(series.Count==count&&Enumerable.Range(0,count).All(h=>double.IsFinite(series[h])&&series[h]>=0&&series[h]<=z.Boundary.InternalHeatGainsWatts[h]),"Invalid profile lighting replacement");
        }
        var rows=Enumerable.Range(0,count).Select(_=>new List<Receipt>()).ToArray();
        var start=circuits[0].Hours[0].Input.IntervalStartUtc;
        Require(start.Offset==TimeSpan.Zero,"UTC start required");
        foreach(var c in circuits)
        {
            var first=c.Hours[0].Input;var zone=zones.Single(z=>z.Zone.ZoneId==first.ZoneId);bool previousOn=c.InitialOn;
            if(c.Control is {} control)
            {
                control.Validate();
                Require(control.Kind==EpbLightingRuntimeControlKind.IlluminanceClosedLoop&&control.SourceAvailability24 is null,"Explicit hourly occupancy/availability required; no second availability profile");
                Require(c.DimmingAvailable==(control.DimmingCurve is not null)&&!(c.DimmingAvailable&&control.SwitchingGroups is not null),"Incompatible lighting actuator");
            }
            else Require(!c.DimmingAvailable&&!c.InitialOn,"Factor mode has no dynamic actuator state");
            for(int h=0;h<count;h++)
            {
                var e=c.Hours[h];var i=e.Input;
                Require(i.CircuitId==first.CircuitId&&i.ZoneId==first.ZoneId&&i.InstalledPowerW==first.InstalledPowerW&&i.ControlStandbyPowerW==first.ControlStandbyPowerW&&i.EmergencyStandbyPowerW==first.EmergencyStandbyPowerW&&i.RadiantHeatFraction==first.RadiantHeatFraction&&i.OperationHeatRetainedInZoneFraction==first.OperationHeatRetainedInZoneFraction&&i.StandbyHeatRetainedInZoneFraction==first.StandbyHeatRetainedInZoneFraction,"Lighting device identity/rating/heat partition changes during calendar");
                Require(Sourced(i.FactorSourceId)&&i.IntervalStartUtc.Offset==TimeSpan.Zero&&i.IntervalStartUtc==start.AddHours(h)&&Math.Abs(i.TimeStepHours-1)<1e-12&&Math.Abs(zone.Boundary.DurationSeconds[h]-3600)<1e-9,"Lighting event time/source mismatch");
                var result=EpbLightingBridge.CalculateHours(new[]{i}).Single();double? artificial=null,power=null;bool? on=null;
                if(c.Control is {} ctl)
                {
                    Require(i.ConstantLightFactor==1&&i.OccupancyFactor==1&&i.DaylightFactor==1&&Math.Abs(i.DaylightHours+i.NightHours-1)<1e-12,"Dynamic operation requires neutral prepared factors, not double derating");
                    Require(e.Occupied.HasValue&&e.DeskDaylightLux is double lux&&double.IsFinite(lux)&&lux>=0&&Sourced(e.DaylightSourceId),"Sourced task-plane lux and occupancy required");
                    var resolved=EawLuxClosedLoopLightingController.ResolvePower(ctl,c.DimmingAvailable,e.Occupied!.Value,previousOn,e.DeskDaylightLux!.Value);
                    power=resolved.PowerFraction;artificial=resolved.ArtificialLux;on=power>1e-12;previousOn=on.Value;
                    // Keep the native EN energy and heat split calculation; actual actuator fraction replaces ALL operation factors.
                    result=EpbLightingBridge.CalculateHours(new[]{i with {DaylightHours=1,NightHours=0,DaylightFactor=power.Value}}).Single() with {MethodId="R7H6-ACTUAL-TASK-LUX",FactorQualification="ENGINEERING_CONTROL_NOT_EN15193_ANNEX_F9"};
                }
                else Require(e.Occupied is null&&e.DeskDaylightLux is null&&e.DaylightSourceId is null,"Competing factor and lux ownership");
                rows[h].Add(new(h,h<zone.InitializationHours,result,e.DeskDaylightLux,artificial,on,power,e.DaylightSourceId));
            }
        }
        var gains=rows.Select((r,h)=>(IReadOnlyDictionary<string,Gain>)new ReadOnlyDictionary<string,Gain>(r.GroupBy(x=>x.Energy.ZoneId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>new Gain(cfg.ReplacedProfileWattsByZone[g.Key][h],g.Sum(x=>x.Energy.ConvectiveHeatGainW),g.Sum(x=>x.Energy.RadiantHeatGainW)),StringComparer.Ordinal))).ToArray();
        var fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {circuits,profile=cfg.ReplacedProfileWattsByZone.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray(),cfg.ProfileSourceId})));
        return new(fingerprint,rows.Select(r=>(IReadOnlyList<Receipt>)r.AsReadOnly()).ToArray(),gains);
    }
}
