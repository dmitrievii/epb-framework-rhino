using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 4C research-only, signed effective-setpoint coupling. Physically, an inefficient cooling
/// emitter lowers the effective COOLING criterion, while inefficient heating raises the HEATING
/// criterion. No normative energy result is inserted into the Stage3C/H505x physical energy ledger.
/// Annex B is INFORMATIVE, the table keys must be exact and source-backed; no sign-flip branch.
/// </summary>
public static class En15316Part2HourlyRuntime
{
    public const string Boundary="RESEARCH_ISO52016_TWO_PASS_NON_ADDITIVE_TO_STAGE3C_H505X";
    public sealed record TableResolution(double ShiftK,string Source);
    public sealed record ZoneDelta(string ZoneId,double HeatingShiftK,double CoolingShiftK,
        double BaselineHeatingKwh,double AdjustedHeatingKwh,double BaselineCoolingKwh,double AdjustedCoolingKwh,
        IReadOnlyList<double> MonthlyHeatingDifferenceKwh,IReadOnlyList<double> MonthlyCoolingDifferenceKwh,
        string HeatingSource,string CoolingSource);
    public sealed record Projection(string Boundary,IReadOnlyList<ZoneDelta> Zones,double AnnualHeatingDifferenceKwh,
        double AnnualCoolingDifferenceKwh,string Status,IReadOnlyList<string> Diagnostics)
    {
        public bool IsNumericallyComplete => Status=="RESEARCH_TWO_PASS_COMPLETE_NOT_NORMATIVE_CERTIFICATION";
        public double? KnownAnnualHeatingDifferenceKwh => IsNumericallyComplete?AnnualHeatingDifferenceKwh:null;
        public double? KnownAnnualCoolingDifferenceKwh => IsNumericallyComplete?AnnualCoolingDifferenceKwh:null;
    }

    private static Dictionary<string,string> Parse(string selector)
    {
        var values=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var piece in selector.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var p=piece.Split('=',2,StringSplitOptions.TrimEntries);
            if(p.Length!=2 || p[0].Length==0 || p[1].Length==0 || !values.TryAdd(p[0],p[1]))
                throw new InvalidOperationException("EN2-4C-SELECTOR-001: malformed/duplicated Annex B category selector.");
        }
        return values;
    }
    private static string Get(Dictionary<string,string> values,string key)
        =>values.TryGetValue(key,out var v)?v:throw new InvalidOperationException("EN2-4C-SELECTOR-002: missing selector "+key);
    private static void Exact(Dictionary<string,string> values,params string[] keys)
    {
        if(values.Keys.Except(keys,StringComparer.Ordinal).Any() || values.Count!=keys.Length)
            throw new InvalidOperationException("EN2-4C-SELECTOR-003: missing or unused category selector keys.");
    }
    private static double FromTable(string table,params string[] keys)
    {
        try{return En15316Part2AnnexBResolver.CanonicalSourceScalar(table,keys);}
        catch(InvalidOperationException e)
        {
            throw new InvalidOperationException("EN2-4C-SELECTOR-004: exact Annex B source category unavailable: "+table+"/"+string.Join('/',keys),e);
        }
    }
    public static TableResolution ResolveB11(string selector)
    {
        var s=Parse(selector);
        Exact(s,"table","control","cert","system","automation");
        if(Get(s,"table")!="B11")throw new InvalidOperationException("EN2-4C-B11-001: only explicit B11 selection can resolve cooling.");
        var ctrl=Get(s,"control");var cert=Get(s,"cert");
        if(cert is not ("certified" or "uncertified"))throw new InvalidOperationException("EN2-4C-B11-002: certification class required.");
        var control=FromTable("B.11","control",ctrl,cert=="certified"?"ctr2_k":"ctr1_k");
        var system=Get(s,"system");
        var emitter=FromTable("B.11","system",system,"str_k")+FromTable("B.11","system",system,"emb_k");
        var aut=Get(s,"automation");
        var automation=FromTable("B.11","associated_defaults","room_automation",aut+"_k");
        var intermittent=FromTable("B.11","associated_defaults","intermittent_control_k");
        // B.11: control + stratification + embedded + intermittent control (-0.3)
        // + automation. Solar gain adjustment (8/12 K) is not an emission offset and
        // MUST NOT be added as an unexplained room-setpoint change.
        var total=control+emitter+intermittent+automation;
        if(total>0||!double.IsFinite(total))throw new InvalidOperationException("EN2-4C-B11-003: invalid cooling signed total.");
        return new TableResolution(total,"EN15316-2:2017 Annex B.11 INFORMATIVE:control="+ctrl+
            ";cert="+cert+";system="+system+";automation="+aut+";signed sum=control+str+emb+im_ctr+aut");
    }
    public static TableResolution ResolveB56(string selector)
    {
        var s=Parse(selector);var table=Get(s,"table");
        if(table=="B5")
        {
            var region=Get(s,"region");var cat=Get(s,"category");
            if(region is not ("external_wall_region" or "internal_wall_region"))
                throw new InvalidOperationException("EN2-4C-B5-001: unsupported region.");
            var shift=FromTable("B.5",region,cat);
            var intermittent=Get(s,"intermittent");
            if(intermittent=="integrated_feedback")
            {
                Exact(s,"table","region","category","intermittent");
                shift+=FromTable("B.5","associated_defaults","intermittent_integrated_feedback_k");
            }
            else if(intermittent=="not_applicable_sourced")
            {
                Exact(s,"table","region","category","intermittent","intermittent_source");
                var reference=Get(s,"intermittent_source");
                if(!reference.StartsWith("PRODUCT:",StringComparison.Ordinal) &&
                   !reference.StartsWith("NATIONAL:",StringComparison.Ordinal))
                    throw new InvalidOperationException("EN2-4C-B5-003: zero intermittent contribution requires independent identified source.");
            }
            else throw new InvalidOperationException("EN2-4C-B5-002: declare integrated feedback or sourced inapplicability.");
            return new TableResolution(shift,"EN15316-2:2017 Annex B.5 INFORMATIVE:"+region+"/"+cat+";intermittent="+intermittent);
        }
        if(table=="B6")
        {
            Exact(s,"table","system","control");var sys=Get(s,"system");var quality=Get(s,"control");
            if(quality is not ("low_control_quality" or "high_control_quality"))
                throw new InvalidOperationException("EN2-4C-B6-001: invalid control quality.");
            var shift= sys=="recirculation_air_heating_room_temperature"
                ? FromTable("B.6",sys,quality)
                : FromTable("B.6","additional_heating_in_incoming_air",sys,quality);
            return new TableResolution(shift,"EN15316-2:2017 Annex B.6 INFORMATIVE:"+sys+"/"+quality);
        }
        throw new InvalidOperationException("EN2-4C-B56-001: only B5 or B6 heating categories executable.");
    }

    /// <summary>Post-solve, explicitly opted-in and fail-closed. Adaptive controls are not
    /// silently dropped from the second run; if selected they block this research projection.</summary>
    public static Projection? TryFromCalculate(EawModel model,EawIso52016HourlyMaterialization materialization,
        EpbThermalBalanceResult baseline,bool hasAdaptiveControls)
    {
        if(model.Systems is not { } systems)return null;
        var snapshots=systems.Heating.Select(x=>x.Data?.Emission?.FrozenEn15316Part2Emission)
            .Concat(systems.Cooling.Select(x=>x.Data?.FrozenEn15316Part2Emission))
            .OfType<EawFrozenEn15316Part2Emission>()
            .Where(x=>x.ExecutionMode=="HOURLY_PERFORMANCE").ToArray();
        if(snapshots.Length==0)return null;
        if(hasAdaptiveControls)return new Projection(Boundary,Array.Empty<ZoneDelta>(),0,0,
            "UNRESOLVED",new[]{"EN2-4C-110: adaptive controls require matched two-pass controller replay; zero/control-free replacement is forbidden."});
        try{return Execute(materialization,baseline,snapshots);}
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException)
        {
            return new Projection(Boundary,Array.Empty<ZoneDelta>(),0,0,"UNRESOLVED",new[]{ex.Message});
        }
    }

    public static Projection Execute(EawIso52016HourlyMaterialization materialization,EpbThermalBalanceResult baseline,
        IReadOnlyList<EawFrozenEn15316Part2Emission> selected)
    {
        ArgumentNullException.ThrowIfNull(materialization);ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(selected);
        if(!materialization.IsReady||baseline.Method!=EpbThermalBalanceMethod.Hourly)
            throw new InvalidOperationException("EN2-4C-101: ready ISO52016 hourly model and matching baseline required.");
        if(selected.Count==0)throw new InvalidOperationException("EN2-4C-102: no frozen emission snapshot declared.");
        var h=new Dictionary<string,(double shift,string source)>(StringComparer.Ordinal);
        var c=new Dictionary<string,(double shift,string source)>(StringComparer.Ordinal);
        foreach(var item in selected)
        {
            if(item.ExecutionMode!="HOURLY_PERFORMANCE"||item.Method!="HOURLY"||item.Applicability!="LOW_HEIGHT"||
                item.DeclaredTemperatureVariationK is not double delta||!double.IsFinite(delta)||
                string.IsNullOrWhiteSpace(item.VariationSourceReference))
                throw new InvalidOperationException("EN2-4C-103: complete frozen hourly source, signed shift, low height mandatory.");
            var dest=item.Service=="HEATING"?h:item.Service=="COOLING"?c:
                throw new InvalidOperationException("EN2-4C-104: unsupported service.");
            if(item.Service=="HEATING"&&delta<0 || item.Service=="COOLING"&&delta>0)
                throw new InvalidOperationException("EN2-4C-105: wrong signed correction for service.");
            foreach(var zone in item.ZoneHeights)
                if(!materialization.InputsByZoneId.ContainsKey(zone.ZoneId)||!dest.TryAdd(zone.ZoneId,(delta,item.VariationSourceReference)))
                    throw new InvalidOperationException("EN2-4C-106: unknown or duplicate source owner for zone/service.");
        }
        if(baseline.Zones.Count!=materialization.InputsByZoneId.Count ||
            baseline.Zones.Any(z=>!materialization.InputsByZoneId.ContainsKey(z.ZoneId)))
            throw new InvalidOperationException("EN2-4C-107: baseline/model zone sets differ.");
        if(materialization.InputsByZoneId.Values.Any(i=>i.InteractiveTransparentStateController is not null ||
            i.InteractiveDetailedTransparentStateController is not null || i.InteractiveInternalGainsController is not null))
            throw new InvalidOperationException("EN2-4C-111: interactive runtime control must be replayed with identical state; no silent controller reset.");
        var adjustedInputs=new Dictionary<string,Iso52016HourlySolverInput>(StringComparer.Ordinal);
        foreach(var (zone,input) in materialization.InputsByZoneId)
        {
            var hi=h.TryGetValue(zone,out var hshift)?hshift.shift:0d;
            var ci=c.TryGetValue(zone,out var cshift)?cshift.shift:0d;
            var b=input.Boundary;
            var heating=b.HeatingSetpointCelsius.Select(v=>v+hi).ToArray();
            var cooling=b.CoolingSetpointCelsius.Select(v=>v+ci).ToArray();
            if(heating.Length!=cooling.Length||heating.Length!=b.Count||heating.Zip(cooling,(x,y)=>!double.IsFinite(x)||!double.IsFinite(y)||x>=y).Any(x=>x))
                throw new InvalidOperationException("EN2-4C-108: signed corrections cross heating/cooling setpoint deadband.");
            adjustedInputs.Add(zone,input with {Boundary=b with {HeatingSetpointCelsius=Array.AsReadOnly(heating),CoolingSetpointCelsius=Array.AsReadOnly(cooling)}});
        }
        var altered=materialization with { InputsByZoneId=adjustedInputs };
        // Same thermal inputs and initialization as baseline; no changed physical equipment
        // capacities or additional electrical/fuel consumption is inferred from the difference.
        var second=EawIso52016HourlyExecutor.Execute(altered,"ISO52016");
        var months=new List<ZoneDelta>();
        foreach(var zone in baseline.Zones)
        {
            var z=second.Zones.Single(x=>x.ZoneId==zone.ZoneId);
            var mh=Enumerable.Range(1,12).Select(m=>z.Months.Single(x=>x.Month==m).HeatingNeedKilowattHours-
                zone.Months.Single(x=>x.Month==m).HeatingNeedKilowattHours).ToArray();
            var mc=Enumerable.Range(1,12).Select(m=>z.Months.Single(x=>x.Month==m).CoolingNeedKilowattHours-
                zone.Months.Single(x=>x.Month==m).CoolingNeedKilowattHours).ToArray();
            if(Math.Abs(mh.Sum()-(z.AnnualHeatingNeedKilowattHours-zone.AnnualHeatingNeedKilowattHours))>1e-6 ||
                Math.Abs(mc.Sum()-(z.AnnualCoolingNeedKilowattHours-zone.AnnualCoolingNeedKilowattHours))>1e-6)
                throw new InvalidOperationException("EN2-4C-109: annual/monthly difference not conserved.");
            months.Add(new ZoneDelta(zone.ZoneId,h.GetValueOrDefault(zone.ZoneId).shift,c.GetValueOrDefault(zone.ZoneId).shift,
                zone.AnnualHeatingNeedKilowattHours,z.AnnualHeatingNeedKilowattHours,
                zone.AnnualCoolingNeedKilowattHours,z.AnnualCoolingNeedKilowattHours,
                Array.AsReadOnly(mh),Array.AsReadOnly(mc),h.GetValueOrDefault(zone.ZoneId).source??"NOT_SELECTED",
                c.GetValueOrDefault(zone.ZoneId).source??"NOT_SELECTED"));
        }
        return new Projection(Boundary,Array.AsReadOnly(months.ToArray()),
            months.Sum(x=>x.AdjustedHeatingKwh-x.BaselineHeatingKwh),
            months.Sum(x=>x.AdjustedCoolingKwh-x.BaselineCoolingKwh),
            "RESEARCH_TWO_PASS_COMPLETE_NOT_NORMATIVE_CERTIFICATION",new[]{
                "Source-owned signed effective setpoints only; no additional thermal/final energy added to Stage3C/H505x.",
                "EN15316-2 hourly terminal/auxiliary delivery is not inferred from ISO52016 ideal load."});
    }
}
