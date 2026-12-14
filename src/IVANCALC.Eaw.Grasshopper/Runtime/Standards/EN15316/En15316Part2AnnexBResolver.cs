using IVANCALC.Eaw.Grasshopper.Runtime.Physics;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit, strictly sourced EN 15316-2:2017 Annex B informative defaults. The
/// 2017 v0.8 normalized table data are embedded inside the GHA (no external deployment file).
/// B.2/B.3, sourced-partial B.4/B.10 and bounded large-room B.7/B.8/B.9
/// heating are executable; missing fields REQUIRE
/// field-level product/national provenance. Other B families deliberately fail closed.</summary>
public static class En15316Part2AnnexBResolver
{
    private const string Resource = "IVANCALC.Eaw.EN15316_2_2017_Annex_B_v08.json";
    private static readonly Lazy<JsonDocument> Tables = new(() =>
    {
        using var stream=typeof(En15316Part2AnnexBResolver).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("EN2-4B2-001: embedded Annex B source dataset is absent.");
        return JsonDocument.Parse(stream);
    });
    public sealed record Resolution(string ComponentsK,string Provenance,double TotalK,string Family);
    private static InvalidOperationException Fail(string s)=>new((int.TryParse(s[..3],out var code) && code>=40 ? "EN2-4B4-" : "EN2-4B2-")+s);
    private static JsonElement Field(JsonElement j,string key)
    {
        if(!j.TryGetProperty(key,out var r))throw Fail("002: unavailable exact Annex B path: "+key);
        return r;
    }
    private static JsonElement PathValue(string table,params string[] keys)
    {
        var t=Field(Field(Tables.Value.RootElement,"tables"),table);
        var data=Field(t,"data");
        foreach(var k in keys)data=Field(data,k);
        return data;
    }
    private static double Read(string table,string path)
    {
        var v=PathValue(table,path.Split('/'));
        if(v.ValueKind!=JsonValueKind.Number || !v.TryGetDouble(out var n) || !double.IsFinite(n))
            throw Fail("003: Annex B path is not a finite scalar: "+table+" "+path);
        return n;
    }
    /// <summary>One embedded normative-data owner for Stage4C exact category lookups.
    /// Exposes finite scalar keys only from the audited 2017 INFORMATIVE B.5/B.6/B.11 tables.
    /// No separate executable hardcoded coefficients or fallback values.</summary>
    internal static double CanonicalSourceScalar(string table,params string[] keys)
    {
        if(table is not ("B.5" or "B.6" or "B.11") || keys.Length<1 || keys.Any(string.IsNullOrWhiteSpace))
            throw Fail("055: unsupported Stage4C source table/path.");
        return Read(table,string.Join('/',keys));
    }
    private static string Need(IReadOnlyDictionary<string,string> selection,string key)
    {
        if(!selection.TryGetValue(key,out var v)||string.IsNullOrWhiteSpace(v))
            throw Fail("004: explicit Annex B selection required: "+key);
        return v;
    }
    public static IReadOnlyDictionary<string,string> ParseSelection(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw))throw Fail("004: explicit Annex B selection required.");
        var d=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var item in raw.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var ix=item.IndexOf('=');
            if(ix<=0||ix==item.Length-1||!d.TryAdd(item[..ix].Trim(),item[(ix+1)..].Trim()))
                throw Fail("005: Annex B selection must be unique nonempty key=value entries.");
        }
        return d;
    }
    public static Resolution Resolve(EawEn15316Part2EmissionAuthoring a,IReadOnlyList<string> zoneIds)
    {
        if(a.DataBasis!="ANNEX_B_INFORMATIVE"||a.Method!="MONTHLY_YEARLY"||
           a.Applicability is not ("LOW_HEIGHT" or "LARGE_ROOM")||a.Mode!="HEATING_MONTHLY")
            throw Fail("006: Annex B resolver requires opted-in monthly heating and INFORMATIVE basis.");
        if(!a.AuthorityReference.Contains("INFORMATIVE",StringComparison.OrdinalIgnoreCase))
            throw Fail("007: cannot label informative Annex B values as mandatory national defaults.");
        if(!string.IsNullOrWhiteSpace(a.MonthlyHeatingComponentsK))
            throw Fail("008: Annex B category resolution cannot coexist with manually authored eight coefficients.");
        var heights=EawEn15316Part2EmissionAuthoring.ParseHeights(a.RoomHeightByZone);
        var s=ParseSelection(a.AnnexBCategorySelection);
        if(a.Applicability=="LARGE_ROOM")
        {
            // Preserve the Stage 4B.2 invalid-applicability signal for its low-height
            // B.2/B.3 families, while admitting only the new bounded large-room path.
            if(a.EmitterCategory is "radiator" or "embedded_surface")
                throw Fail("006: low-height B.2/B.3 categories cannot be executed as large-room categories.");
            return ResolveLargeRoom(a,zoneIds,heights,s);
        }
        foreach(var zone in zoneIds)
            if(!heights.TryGetValue(zone,out var h)||h<2||h>4)
                throw Fail("009: Annex B B.2/B.3 requires explicit zone heights in [2,4] m.");
        // B.4/B.10 contain partial rather than complete eight-component information.
        // Freeze exact table components and require independent evidence for all unspecified
        // terms. Never map an unsourced term to zero.
        if(a.EmitterCategory is "tabs" or "solid_fuel_local")
            return ResolveExtended(a,s);
        var supported=a.EmitterCategory switch {"radiator"=>"B.2","embedded_surface"=>"B.3",_=>throw Fail("010: no executable decomposition for emitter family: "+a.EmitterCategory)};
        string cert=Need(s,"cert");
        if(cert is not ("certified" or "not_certified"))throw Fail("011: certification must be certified or not_certified.");
        var control=Read(supported,"control/"+a.ControllerCategory+"/"+(cert=="certified"?"ctr2_k":"ctr1_k"));
        var hydType=Need(s,"hyd_system");
        string hydPath;
        if(hydType=="two_pipe")
        {
            if(!int.TryParse(Need(s,"emitters"),NumberStyles.None,CultureInfo.InvariantCulture,out var n)||n<=0)
                throw Fail("012: two-pipe Annex B.1 requires physically declared positive emitter count.");
            hydPath="two_pipe/"+a.HydraulicCategory+"/"+(n<=10?"n_le_10":"n_gt_10");
        }
        else if(hydType=="one_pipe")
        {
            if(s.ContainsKey("emitters"))throw Fail("013: one-pipe table does not depend on emitter count; remove duplicate selector.");
            hydPath="one_pipe/"+a.HydraulicCategory;
        }
        else throw Fail("014: Annex B.1 system must be one_pipe or two_pipe.");
        var hydr=Read("B.1",hydPath);
        double str,ctr=control,emb,rad,imc,ime,aut;
        var sources=new List<string>{"B.1:data."+hydPath,""+supported+":data.control."+a.ControllerCategory+"."+(cert=="certified"?"ctr2_k":"ctr1_k")};
        if(a.EmitterCategory=="radiator")
        {
            var overKey=Need(s,"over");
            var overPath=overKey switch
            {
                "two_pipe_or_renovated_one_pipe_60"=>"stratification_overtemperature/two_pipe_or_renovated_one_pipe/60",
                "two_pipe_or_renovated_one_pipe_42_5"=>"stratification_overtemperature/two_pipe_or_renovated_one_pipe/42.5",
                "two_pipe_or_renovated_one_pipe_30"=>"stratification_overtemperature/two_pipe_or_renovated_one_pipe/30",
                "two_pipe_or_renovated_one_pipe_20"=>"stratification_overtemperature/two_pipe_or_renovated_one_pipe/20",
                "one_pipe_not_renovated_60"=>"stratification_overtemperature/one_pipe_not_renovated/60",
                "one_pipe_not_renovated_42_5"=>"stratification_overtemperature/one_pipe_not_renovated/42.5",
                "combined_mechanical_ventilation"=>"stratification_overtemperature/combined_mechanical_ventilation",
                "fan_assisted_radiator_or_fan_coil"=>"stratification_overtemperature/fan_assisted_radiator_or_fan_coil",
                _=>throw Fail("015: unsupported B.2 radiator overtemperature category.")
            };
            var ext=Need(s,"external");
            if(ext is not ("radiator_internal_wall" or "external_wall_glazing_no_radiation_protection" or
                "external_wall_glazing_with_radiation_protection" or "external_wall_opaque"))
                throw Fail("016: unsupported B.2 external component category.");
            str=(Read("B.2",overPath)+Read("B.2","stratification_external_components/"+ext))/2d; // Eq (32)
            emb=Read("B.2","embedded_variation_k");
            rad=Read("B.2","associated_defaults/radiation_k");
            imc=Read("B.2","associated_defaults/intermittent_control_k");
            ime=Read("B.2","associated_defaults/intermittent_emitter_k");
            aut=Read("B.2","associated_defaults/room_automation/"+a.AutomationCategory+"_k");
            sources.Add("B.2:Eq32(data."+overPath+",data.stratification_external_components/"+ext+")");
            sources.Add("B.2:data.associated_defaults.*;data.embedded_variation_k;data.associated_defaults.room_automation."+a.AutomationCategory+"_k");
            if(s.Keys.Except(new[]{"cert","hyd_system","emitters","over","external"},StringComparer.Ordinal).Any())
                throw Fail("017: unused B.2 selector would create ambiguous provenance.");
        }
        else
        {
            var system=Need(s,"system");
            if(system is not ("floor_screed" or "floor_dry" or "floor_low_cover" or "wall_heating" or "ceiling_heating" or "combined_mechanical_ventilation"))
                throw Fail("018: unsupported B.3 embedded system.");
            var laying=Need(s,"laying");
            var path=laying switch {
                "without_en1264_minimum_insulation"=>"without_en1264_minimum_insulation_emb2_k",
                "with_en1264_minimum_insulation"=>"with_en1264_minimum_insulation_emb2_k",
                "with_100_percent_better_insulation"=>"with_100_percent_better_insulation_emb2_k",
                _=>throw Fail("019: unsupported B.3 laying surface.")};
            str=Read("B.3","system/"+system+"/str_k");
            emb=(Read("B.3","system/"+system+"/emb1_k")+Read("B.3","laying_surface/"+path))/2d; // Eq (33)
            // B.3 does NOT contain unambiguous values for these four components.
            // Explicit manufacturer or national source ID attached PER component is mandatory.
            rad=Supplement(s,"rad",sources);aut=Supplement(s,"aut",sources);
            imc=Supplement(s,"im_ctr",sources);ime=Supplement(s,"im_emit",sources);
            sources.Add("B.3:Eq33(data.system."+system+".emb1_k,data.laying_surface."+path+")");
            if(s.Keys.Except(new[]{"cert","hyd_system","emitters","system","laying","rad","rad_source","aut","aut_source","im_ctr","im_ctr_source","im_emit","im_emit_source"},StringComparer.Ordinal).Any())
                throw Fail("020: unused B.3 selector would create ambiguous provenance.");
        }
        var vals=new[]{str,ctr,emb,rad,imc,ime,hydr,aut};
        var names=new[]{"str","ctr","emb","rad","im_ctr","im_emit","hydr","aut"};
        var text=string.Join(';',vals.Select((v,i)=>names[i]+"="+v.ToString("R",CultureInfo.InvariantCulture)));
        var c=En15316Part2MonthlyHeatingRuntime.ParseComponents(text);
        if(a.DeclaredTemperatureVariationK is { } declared && Math.Abs(declared-c.TotalK)>1e-9*Math.Max(1,Math.Abs(declared)))
            throw Fail("021: declared total differs from exact Annex B resolution.");
        var prov="BS EN 15316-2:2017 ANNEX B INFORMATIVE | user explicit category resolution | "+string.Join(" | ",sources);
        return new Resolution(text,prov,c.TotalK,a.EmitterCategory);
    }

    /// <summary>Clause 6.4.3 Eq (6)/(7) on the user-selected source heights and
    /// B.8 gradients. This is a monthly research performance mapping, never an
    /// hourly M2-2 or an already-accounted Stage 3C physical source loss.</summary>
    private static Resolution ResolveLargeRoom(EawEn15316Part2EmissionAuthoring a,
        IReadOnlyList<string> zoneIds,IReadOnlyDictionary<string,double> heights,
        IReadOnlyDictionary<string,string> s)
    {
        if(zoneIds.Count==0 || zoneIds.Any(z=>!heights.ContainsKey(z) || heights[z]<4 || heights[z]>50))
            throw Fail("040: large-room requires explicit 4..50 m height for every assigned zone.");
        var height=heights[zoneIds[0]];
        if(zoneIds.Any(z=>Math.Abs(heights[z]-height)>1e-9))
            throw Fail("041: different heights require independently authored frozen coefficient sets, not one shared system snapshot.");
        if(a.EmitterCategory is not ("warm_air_large" or "radiant_tube_large" or "luminous_large"))
            throw Fail("042: no executable large-room mapping for this emitter family.");
        var variant=Need(s,"variant");
        string embeddedPath,gradientPath;
        string? radiantPath=null;
        bool lowTempNote=false;
        if(a.EmitterCategory=="warm_air_large")
        {
            (embeddedPath,gradientPath,lowTempNote)=variant switch
            {
                "horizontal_wall"=>("warm_air_horizontal_wall","warm_air_no_vertical_recirculation/horizontal_wall",false),
                "horizontal_wall_low_temp"=>("warm_air_horizontal_wall_low_temp","warm_air_no_vertical_recirculation/horizontal_wall_low_temp",true),
                "ceiling_outlet"=>("warm_air_ceiling_outlet","warm_air_no_vertical_recirculation/ceiling_outlet",false),
                "ceiling_low_temp"=>("warm_air_ceiling_low_temp","warm_air_no_vertical_recirculation/ceiling_low_temp",true),
                "vertical_recirculation_two_step"=>("vertical_recirculation_two_step","warm_air_vertical_recirculation/two_step",false),
                "vertical_recirculation_pi"=>("vertical_recirculation_pi","warm_air_vertical_recirculation/pi",false),
                _=>throw Fail("043: unsupported large-room warm-air emitter category.")
            };
        }
        else
        {
            if(variant is not ("standard" or "improved"))
                throw Fail("044: radiant tube/luminous variant must be standard or improved.");
            var tube=a.EmitterCategory=="radiant_tube_large";
            embeddedPath=(tube?"radiant_tube_":"luminous_")+variant;
            gradientPath=(tube?"radiant_tube/":"luminous/")+variant;
            radiantPath=(tube?"radiant_tube/":"radiant_luminous/")+variant;
        }
        var cert=Need(s,"cert");
        if(cert is not ("certified" or "not_certified"))
            throw Fail("045: explicit B.7 certification is required.");
        var control=Read("B.7","control/"+a.ControllerCategory+"/"+(cert=="certified"?"ctr2_k":"ctr1_k"));
        var embedded=Read("B.7","embedded/"+embeddedPath);
        var gradient=Read("B.8",gradientPath);
        var evidence=new List<string>{
            "B.7:data.control/"+a.ControllerCategory+"/"+(cert=="certified"?"ctr2_k":"ctr1_k"),
            "B.7:data.embedded/"+embeddedPath,
            "B.8:data."+gradientPath+" = "+gradient.ToString("R",CultureInfo.InvariantCulture)+" K/m",
            "CLAUSE_6.4.3:HEIGHT="+height.ToString("R",CultureInfo.InvariantCulture)+" m"
        };
        var method=s.TryGetValue("strat_method",out var selected)?selected:"EQ6_B8";
        double str;
        if(method=="EQ6_B8")
        {
            str=En15316LargeRoomTemperatureEquations.StratificationEq6(height,gradient);
            evidence.Add("CLAUSE_6.4.3_EQ6:B.8_EXACT_GRADIENT");
        }
        else if(method=="B7_LOW_TEMP_NOTE" && lowTempNote)
        {
            // Source note supplies the STRATIFICATION term directly, not a substitute
            // gradient. It must not be passed through Eq (6) a second time.
            str=variant=="horizontal_wall_low_temp"?(height<=6?1.03d:2.93d):(height<=6?1.03d:1.76d);
            evidence.Add("B.7:data.height_condition_notes/"+(variant=="horizontal_wall_low_temp"?"horizontal_low_temp":"ceiling_low_temp"));
        }
        else throw Fail("046: unsupported stratification method for this emitter and B.7 footnote.");
        double rad;
        if(radiantPath is null)
        {
            rad=Supplement(s,"rad",evidence); // Even a zero requires documentary evidence.
            if(s.ContainsKey("specific_power_w_m2")||s.ContainsKey("power_source"))
                throw Fail("047: radiant power must not be applied to warm-air heaters.");
        }
        else
        {
            var rated=Need(s,"specific_power_w_m2");
            var source=Need(s,"power_source");
            if(!source.StartsWith("PRODUCT:",StringComparison.Ordinal)||source.Length<=8||
               !double.TryParse(rated,NumberStyles.Float,CultureInfo.InvariantCulture,out var p)||
               !double.IsFinite(p)||p<=0)
                throw Fail("048: explicit positive radiant W/m² with product source ID required.");
            var rf=Read("B.9",radiantPath);
            rad=En15316LargeRoomTemperatureEquations.RadiantEq7(rf,height,p);
            evidence.Add("B.9:data."+radiantPath+" RF="+rf.ToString("R",CultureInfo.InvariantCulture));
            evidence.Add("CLAUSE_6.4.3_EQ7:specific_power="+p.ToString("R",CultureInfo.InvariantCulture)+" W/m2 @ "+source);
            if(s.ContainsKey("rad")||s.ContainsKey("rad_source"))
                throw Fail("049: Eq (7) owns the radiant term: duplicate supplement forbidden.");
        }
        var imc=Supplement(s,"im_ctr",evidence);
        var ime=Supplement(s,"im_emit",evidence);
        var hydr=Supplement(s,"hydr",evidence);
        var aut=Supplement(s,"aut",evidence);
        var valid=new HashSet<string>(new[]{"variant","cert","strat_method","im_ctr","im_ctr_source","im_emit","im_emit_source","hydr","hydr_source","aut","aut_source"},StringComparer.Ordinal);
        if(radiantPath is null){valid.Add("rad");valid.Add("rad_source");}
        else{valid.Add("specific_power_w_m2");valid.Add("power_source");}
        if(s.Keys.Any(k=>!valid.Contains(k)))throw Fail("050: unused large-room selector/parameter conflicts with exact source ownership.");
        var names=new[]{"str","ctr","emb","rad","im_ctr","im_emit","hydr","aut"};
        var values=new[]{str,control,embedded,rad,imc,ime,hydr,aut};
        var text=string.Join(';',values.Select((v,i)=>names[i]+"="+v.ToString("R",CultureInfo.InvariantCulture)));
        var parsed=En15316Part2MonthlyHeatingRuntime.ParseComponents(text);
        if(a.DeclaredTemperatureVariationK is { } claimed &&
            Math.Abs(parsed.TotalK-claimed)>1e-9*Math.Max(1,Math.Abs(claimed)))
            throw Fail("051: declared total conflicts with calculated B.7/B.8/B.9 + sourced terms.");
        return new Resolution(text,"BS EN 15316-2:2017 ANNEX B INFORMATIVE; RESEARCH ONLY; "+
            string.Join(" | ",evidence),parsed.TotalK,a.EmitterCategory);
    }

    private static Resolution ResolveExtended(EawEn15316Part2EmissionAuthoring a,IReadOnlyDictionary<string,string> s)
    {
        var sources=new List<string>();
        double str,ctr,emb,rad,imc,ime,hydr,aut;
        string table;
        if(a.EmitterCategory=="tabs")
        {
            table="B.4";
            var control=Need(s,"control");
            if(control is not ("constant_supply_temperature" or "central_supply_temperature_regulation"))
                throw Fail("030: unknown TABS B.4 control category");
            ctr=Read(table,"control_overall_variation/"+control);
            // The B.4 published scalar is a combined/control variation; no extra hidden
            // emittance correction is inserted. Unsourced terms must come with an explicit
            // compatible method/source, not inferred zero.
            imc=Read(table,"associated_defaults/intermittent_control_k");
            ime=Read(table,"associated_defaults/intermittent_emitter_k");
            rad=Read(table,"associated_defaults/radiation_k");
            aut=Read(table,"associated_defaults/room_automation/"+a.AutomationCategory+"_k");
            str=Supplement(s,"str",sources);emb=Supplement(s,"emb",sources);hydr=Supplement(s,"hydr",sources);
            sources.Add("B.4:data.control_overall_variation/"+control+";data.associated_defaults.*");
            if(s.Keys.Except(new[]{"control","str","str_source","emb","emb_source","hydr","hydr_source"},StringComparer.Ordinal).Any())
                throw Fail("031: ambiguous TABS category selection");
        }
        else
        {
            table="B.10";
            var room=Need(s,"room");
            if(room is not ("single_floor" or "two_floors"))throw Fail("032: unknown B.10 room stratum");
            var cert=Need(s,"cert");
            if(cert is not ("certified" or "not_certified"))throw Fail("033: B.10 certification required");
            str=Read(table,"system_stratification/"+room);
            ctr=Read(table,"control/"+a.ControllerCategory+"/"+(cert=="certified"?"ctr2_k":"ctr1_k"));
            emb=Supplement(s,"emb",sources);rad=Supplement(s,"rad",sources);
            imc=Supplement(s,"im_ctr",sources);ime=Supplement(s,"im_emit",sources);
            hydr=Supplement(s,"hydr",sources);aut=Supplement(s,"aut",sources);
            sources.Add("B.10:data.system_stratification/"+room+";data.control/"+a.ControllerCategory);
            if(s.Keys.Except(new[]{"room","cert","emb","emb_source","rad","rad_source","im_ctr","im_ctr_source","im_emit","im_emit_source","hydr","hydr_source","aut","aut_source"},StringComparer.Ordinal).Any())
                throw Fail("034: ambiguous B.10 category selection");
        }
        var names=new[]{"str","ctr","emb","rad","im_ctr","im_emit","hydr","aut"};
        var values=new[]{str,ctr,emb,rad,imc,ime,hydr,aut};
        var text=string.Join(';',values.Select((v,i)=>names[i]+"="+v.ToString("R",CultureInfo.InvariantCulture)));
        var c=En15316Part2MonthlyHeatingRuntime.ParseComponents(text);
        if(a.DeclaredTemperatureVariationK is { } claimed && Math.Abs(claimed-c.TotalK)>1e-9*Math.Max(1,Math.Abs(claimed)))
            throw Fail("035: declared total and exact B.4/B.10 + sourced components conflict");
        return new Resolution(text,"BS EN 15316-2:2017 ANNEX B INFORMATIVE | "+
            string.Join(" | ",sources),c.TotalK,a.EmitterCategory);
    }
    private static double Supplement(IReadOnlyDictionary<string,string> s,string key,List<string> provenance)
    {
        var str=Need(s,key);var source=Need(s,key+"_source");
        if(!source.StartsWith("PRODUCT:",StringComparison.Ordinal) && !source.StartsWith("NATIONAL:",StringComparison.Ordinal))
            throw Fail("022: B.3 missing "+key+" requires PRODUCT: or NATIONAL: source reference.");
        if(source.Length<10)throw Fail("022: empty field-level supplement evidence.");
        if(!double.TryParse(str,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||n< (key=="hydr"?0:-5)||n> (key=="hydr"?1:5))
            throw Fail("023: invalid sourced B.3 supplemental K: "+key);
        provenance.Add(key+"="+n.ToString("R",CultureInfo.InvariantCulture)+" K @ "+source);
        return n;
    }
}
