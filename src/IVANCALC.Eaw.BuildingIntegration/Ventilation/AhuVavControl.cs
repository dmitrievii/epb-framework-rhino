using J = IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Source-backed proportional VAV controller and exact balanced parallel-branch
/// actuator for one full-outdoor AHU. Uses the existing pressure graph, not normative
/// H5057 monthly flow coefficients. The controller reads the previous accepted state.
/// No predictive control, independent latent-load setpoint solver or mixed-air admission.</summary>
public static class AhuVavControl
{
    public sealed record Control(double MaximumSupplyM3H,double TemperatureBandK,
        double MaximumHumidityKgKg,double HumidityBandKgKg,string Evidence);
    public sealed record ZoneCommand(Control Control,double HeatingCriterionC,double CoolingCriterionC);
    private static void Need(bool ok,string detail)
    { if(!ok)throw new InvalidOperationException("HF7HF3-VAV-HOLD: "+detail); }
    private static bool Positive(double v)=>double.IsFinite(v)&&v>0;
    public static void Validate(Control c,double minimum)
    {
        Need(c is not null&&Positive(minimum)&&Positive(c.MaximumSupplyM3H)&&c.MaximumSupplyM3H>=minimum&&
            Positive(c.TemperatureBandK)&&Positive(c.MaximumHumidityKgKg)&&c.MaximumHumidityKgKg<.1&&Positive(c.HumidityBandKgKg)&&
            !string.IsNullOrWhiteSpace(c.Evidence)&&(c.Evidence.StartsWith("MODEL:",StringComparison.Ordinal)||c.Evidence.StartsWith("PRODUCT:",StringComparison.Ordinal)||c.Evidence.StartsWith("MEASURED:",StringComparison.Ordinal)),"invalid physical VAV control envelope/provenance");
    }
    public static double Target(double minimum,ZoneCommand command,double previousAirC,double previousHumidity)
    {
        Validate(command.Control,minimum);
        Need(double.IsFinite(previousAirC)&&double.IsFinite(previousHumidity)&&previousHumidity>=0&&
            double.IsFinite(command.HeatingCriterionC)&&double.IsFinite(command.CoolingCriterionC)&&command.HeatingCriterionC<=command.CoolingCriterionC,"invalid accepted state or temperature criteria");
        var c=command.Control;
        var demand=Math.Clamp(Math.Max(Math.Max((command.HeatingCriterionC-previousAirC)/c.TemperatureBandK,
            (previousAirC-command.CoolingCriterionC)/c.TemperatureBandK),(previousHumidity-c.MaximumHumidityKgKg)/c.HumidityBandKgKg),0,1);
        return minimum+(c.MaximumSupplyM3H-minimum)*demand;
    }
    public static J.Demand Resolve(J.Demand source,IReadOnlyDictionary<string,double> previousAirC,IReadOnlyDictionary<string,double> previousHumidity)
    {
        var controls=source.PhysicalVav??throw new InvalidOperationException("HF7HF3-VAV-HOLD: missing control roster");
        Need(!source.FixedCavCalendar&&source.RequiredOutdoorFraction==1&&source.OpeningOverrides is null&&controls.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(source.ZoneMinimumSupplyM3H.Keys)&&controls.Keys.All(z=>previousAirC.ContainsKey(z)&&previousHumidity.ContainsKey(z)),"conflicting calendar, air path or missing accepted zone state");
        Need(source.VavAvailability is null||source.VavAvailability.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(controls.Keys),"incomplete VAV availability roster");
        var targets=source.ZoneMinimumSupplyM3H.ToDictionary(p=>p.Key,p=>{
            var target=Target(p.Value,controls[p.Key],previousAirC[p.Key],previousHumidity[p.Key]);
            return source.VavAvailability?.GetValueOrDefault(p.Key)==false?0:target;
        },StringComparer.Ordinal);
        return source with{RequiredTotalSupplyM3H=targets.Values.Sum(),ZoneMinimumSupplyM3H=targets};
    }
    /// <summary>All active branches share supply and return plenums. For branch i,
    /// Δp=(R_s/a²+R_r)q_i². Select the least common Δp compatible with the
    /// maximum physical openings, then solve the complete network at a common speed.
    /// Exact zone targets, fan curve/speed bounds and mass conservation are mandatory.</summary>
    public static J.Result OperatingPoint(J.FrozenNetwork n,J.Demand demand)
    {
        J.Validate(n);
        Need(demand.PhysicalVav is not null&&!demand.FixedCavCalendar&&demand.RequiredOutdoorFraction==1&&demand.OpeningOverrides is null&&demand.Scenario=="SITE"&&demand.DurationHours==1,"only explicit full-outdoor hourly VAV qualified");
        var zones=n.Nodes.Where(z=>z.Kind==J.NodeKind.Zone).ToArray();
        var targets=demand.ZoneMinimumSupplyM3H;
        Need(zones.Select(z=>z.ZoneId!).ToHashSet(StringComparer.Ordinal).SetEquals(targets.Keys)&&targets.Values.All(x=>double.IsFinite(x)&&x>=0)&&Math.Abs(targets.Values.Sum()-demand.RequiredTotalSupplyM3H)<1e-8,"exact target roster required");
        Need(n.Ducts.Single(d=>d.Id==n.RecirculationDuctId).DesignOpening==0,"recirculation path must be closed");
        var branches=zones.Select(z=>{
            var edges=n.Ducts.Where(d=>d.From==z.Id||d.To==z.Id).ToArray();
            Need(edges.Length==2&&edges.Count(d=>d.To==z.Id&&d.Kind==J.PathKind.TerminalVav&&d.DesignOpening>0)==1&&edges.Count(d=>d.From==z.Id&&d.Kind==J.PathKind.Return&&d.DesignOpening>0)==1&&!n.Fans.Any(f=>f.From==z.Id||f.To==z.Id),"paired supply and return branch required: "+z.ZoneId);
            var s=edges.Single(d=>d.To==z.Id);var r=edges.Single(d=>d.From==z.Id);var q=targets[z.ZoneId!]/3600;
            return (z,s,r,q,rs:s.ResistancePaPerM3sSquared/(s.DesignOpening*s.DesignOpening),rr:r.ResistancePaPerM3sSquared/(r.DesignOpening*r.DesignOpening));
        }).ToArray();
        Need(branches.Select(b=>b.s.From).Distinct().Count()==1&&branches.Select(b=>b.r.To).Distinct().Count()==1,"common supply and return plenums required");
        // Exclude parallel bypasses, leakage and extra mechanical paths inside this pressure model.
        Need(n.Ducts.Count==2*zones.Length+3&&n.Ducts.Count(d=>d.Kind==J.PathKind.Exhaust)==1&&n.Fans.All(f=>f.Mode==J.FanMode.FanCurve),"unsupported duct topology or non-curve fan");
        Need(demand.PhysicalVav!.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(targets.Keys),"VAV commands must cover network roster");
        Need(demand.VavAvailability is null||demand.VavAvailability.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(targets.Keys),"incomplete operating availability roster");
        Need(targets.All(t=>demand.VavAvailability is null?t.Value>0:(demand.VavAvailability[t.Key]?t.Value>0:t.Value==0)),"target inconsistent with availability");
        Need(targets.All(t=>t.Value<=demand.PhysicalVav[t.Key].Control.MaximumSupplyM3H+1e-8),"target exceeds declared maximum");
        var excluded=zones.Where(z=>targets[z.ZoneId!]==0).Select(z=>z.Id).ToHashSet(StringComparer.Ordinal);
        if(excluded.Count==zones.Length)
            return CavCalendar.ResolveOperatingPoint(n,demand with{FixedCavCalendar=true,PhysicalVav=null,VavAvailability=null}) with {Status="PHYSICAL_VAV_CALENDAR_OFF"};
        if(excluded.Count>0)
        {
            var reduced=n with{Nodes=n.Nodes.Where(z=>!excluded.Contains(z.Id)).ToArray(),Ducts=n.Ducts.Where(d=>!excluded.Contains(d.From)&&!excluded.Contains(d.To)).ToArray()};
            var active=targets.Where(t=>t.Value>0).ToDictionary(t=>t.Key,t=>t.Value,StringComparer.Ordinal);
            var r=OperatingPoint(reduced,demand with{ZoneMinimumSupplyM3H=active,PhysicalVav=demand.PhysicalVav.Where(p=>active.ContainsKey(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal),VavAvailability=null});
            return r with{CalendarIsolatedDuctIds=n.Ducts.Where(d=>excluded.Contains(d.From)||excluded.Contains(d.To)).Select(d=>d.Id).ToArray()};
        }
        var dp=branches.Max(b=>(b.rs+b.rr)*b.q*b.q);
        var openings=branches.ToDictionary(b=>b.s.Id,b=>Math.Min(b.s.DesignOpening,Math.Sqrt(b.s.ResistancePaPerM3sSquared/(dp/(b.q*b.q)-b.rr))),StringComparer.Ordinal);
        var sFan=n.Fans.Single(f=>f.Id==n.SupplyFanId);var eFan=n.Fans.Single(f=>f.Id==n.ExtractFanId);
        var min=Math.Max(sFan.MinSpeedFraction,eFan.MinSpeedFraction);var max=Math.Min(sFan.MaxSpeedFraction,eFan.MaxSpeedFraction);
        Need(min<=max,"empty speed envelope");
        var precise=demand with{MaximumContinuityResidualM3H=Math.Min(demand.MaximumContinuityResidualM3H??1e-7,1e-7)};
        var full=J.Solve(n,precise,max,max,openings);
        var speed=max*demand.RequiredTotalSupplyM3H/full.SupplyM3H;
        Need(speed>=min-1e-10&&speed<=max+1e-10,"exact target outside fan speed envelope");
        var actual=J.Solve(n,precise,Math.Clamp(speed,min,max),Math.Clamp(speed,min,max),openings);
        foreach(var b in branches)Need(Math.Abs(actual.Flow(b.s.Id)-targets[b.z.ZoneId!])<=1e-3&&Math.Abs(actual.Flow(b.r.Id)-targets[b.z.ZoneId!])<=1e-3,"terminal target not attained: "+b.z.ZoneId);
        Need(Math.Abs(actual.SupplyM3H-demand.RequiredTotalSupplyM3H)<=1e-3&&Math.Abs(actual.OutdoorIntakeM3H-actual.SupplyM3H)<=1e-6&&actual.RecirculationM3H==0,"full outdoor airflow balance not closed");
        return actual with{CalendarIsolatedDuctIds=Array.Empty<string>(),Status="PHYSICAL_VAV_EXACT_TARGETS; FAN_DEVICE_ENERGY_ONCE; H5057_H5050_POSTING_HOLD"};
    }
}
