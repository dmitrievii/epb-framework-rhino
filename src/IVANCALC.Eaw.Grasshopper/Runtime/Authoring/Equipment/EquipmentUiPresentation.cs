using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Presentation only. No defaults, equipment authority, or calculation data is authored here.</summary>
public static class EquipmentUiPresentation
{
    public static string Capacity(string status,double? emitter,double? generator)
    {
        static string Rating(double? n)=>n is double w&&double.IsFinite(w)?(w/1000).ToString("0.###")+" kW":"not declared / not comparable";
        var result=status switch{"SUFFICIENT"=>"Sufficient", "UNDERSIZED"=>"Insufficient generator capacity",_=>"Nameplate check not evaluated"};
        return result+" · emitters: "+Rating(emitter)+" / generator: "+Rating(generator);
    }
    public static string EquipmentSummary(string source)=>source=="No local monthly plant"?"Current System Set / connected equipment · no separate plant declared":source;
    public static string Summary(IEnumerable<(string Key,string Value,string Origin)> rows)
    {
        var usable=rows.Where(r=>r.Origin is not ("INACTIVE" or "CALCULATED" or "DERIVED")&&!r.Key.StartsWith("Static:",StringComparison.Ordinal)&&!r.Key.StartsWith("Stage",StringComparison.Ordinal)&&!r.Key.StartsWith(EquipmentActionKeys.BuildingPropertyLinkPrefix,StringComparison.Ordinal)&&!r.Key.StartsWith(EquipmentActionKeys.HistoricalPhysicalFamilyPrefix,StringComparison.Ordinal))
            .Select(r=>r.Value).Where(v=>!string.IsNullOrWhiteSpace(v)&&v is not ("Not declared" or "Not supplied" or "UNDECLARED" or "Not configured" or "Not sourced")&&!v.StartsWith("Unresolved",StringComparison.OrdinalIgnoreCase)).Distinct().Take(2).ToArray();
        return usable.Length==0?"See equipment properties":string.Join(" · ",usable.Select(v=>v.Length>75?v[..74]+"…":v));
    }
    public static bool ShowProperty(string key,string origin,string effective,bool editable)
    {
        if(origin=="INACTIVE")return false;
        if(key.StartsWith("Stage",StringComparison.Ordinal)||key.StartsWith("Static:",StringComparison.Ordinal)||key.StartsWith(EquipmentActionKeys.HistoricalPhysicalFamilyPrefix,StringComparison.Ordinal)&&!editable)return false;
        return editable||effective is not ("Not declared" or "Not supplied" or "UNDECLARED" or "Not configured" or "Not sourced" or "null");
    }
    public static string PropertyName(string name)=>name switch
    {
        "C.4: nominal rated emitter power Φn"=>"Rated heating power",
        "C.4: nominal arithmetic mean water/room ΔTn"=>"Nominal water/room temperature difference",
        "C.4: nominal supply-return δTn"=>"Nominal supply/return temperature difference",
        "C.4: rated emitter exponent n"=>"Heat emission exponent",
        "HeatingGeneratorNominal"=>"Rated heating generator power",
        "HeatingGeneratorMaxAvailable"=>"Maximum available heating power",
        "HeatingGeneratorEfficiency"=>"Generator full-load efficiency",
        "HeatingHeatPumpF0"=>"Heat pump thermodynamic quality factor",
        "HeatingStorageVolume"=>"Heating storage volume",
        "DhwStorageVolume"=>"DHW storage volume",
        "DhwDistributionLength"=>"DHW distribution length",
        "DhwRiserLength"=>"DHW riser length",
        "DhwBranchLength"=>"DHW branch length",
        "DhwCirculationDistributionLength"=>"DHW circulation distribution length",
        "DhwCirculationRiserLength"=>"DHW circulation riser length",
        "CoolingNominalCapacity"=>"Rated cooling capacity",
        "CoolingGenerationEer"=>"Cooling EER",
        _=>name
    };
    public sealed record BuildingRow(string Item,string Configuration);
    // Source projection only. Unknown ownership is never replaced with an inferred physical device ID.
    public static IReadOnlyList<BuildingRow> BuildingRows(EawZoneAssignmentPlan plan,string section,string saved)
    {
        var rows=new List<BuildingRow>();
        string Power(double? kw)=>kw is double w&&double.IsFinite(w)?w.ToString("0.###")+" kW":"Rating not declared";
        if(!string.IsNullOrWhiteSpace(saved)){
            try{
                var graph=PhysicalGraphExecution.DescribeSaved(plan,saved);
                var kind=section switch{"Generation"=>"Generator","Distribution"=>"Circuit","Storage"=>"Storage",_=>""};
                foreach(var n in graph.Nodes.Where(n=>n.Kind==kind||(kind=="Circuit"&&n.Kind=="DistributionCircuit"))){
                    var zones=graph.Links.Where(l=>l.NodeId==n.Id).Select(l=>l.ZoneId).Distinct().Count();
                    rows.Add(new(n.Technology,$"{zones} connected zone(s)"));
                }
            }catch(InvalidOperationException){rows.Add(new("Equipment draft","Resolve equipment declaration before inspection"));}
            catch(ArgumentException){rows.Add(new("Equipment draft","Resolve equipment declaration before inspection"));}
            if(rows.Count>0)return rows;
        }
        if(plan.Systems is not {} systems)return rows;
        var heating=systems.Heating.Where(h=>!h.IsPlaceholder&&h.Data is not null).Select(h=>h.Data!).ToArray();
        var dhw=systems.Dhw.Where(h=>!h.IsPlaceholder&&h.Data is not null).Select(h=>h.Data!).ToArray();
        var cooling=systems.Cooling.Where(c=>!c.IsPlaceholder&&c.Data is not null).Select(c=>c.Data!).ToArray();
        string Length(double? value)=>value is double m?m.ToString("0.###")+" m":"Auto / unresolved";
        string Distribution(EawHeatingDistributionData d)=>d.CoreDefinition is {} c?$"Main: {Length(c.DistributionLengthMetres)} · Riser: {Length(c.RiserLengthMetres)} · Branch: {Length(c.BranchLengthMetres)} · Insulation: {c.DistributionInsulation?.ToString()??"Auto"}/{c.RiserInsulation?.ToString()??"Auto"}/{c.BranchInsulation?.ToString()??"Auto"}":"Automatic or external length authority";
        if(section=="Generation"){
            foreach(var h in heating)rows.Add(new("Heating · "+h.Generator.TypeId,$"{Power(h.Generator.RatedPowerKilowatts)} · {h.ZoneIds.Count} zone(s) · "+(h.Generator.OperatingMode??"Operating mode from source")));
            foreach(var d in dhw){
                bool explicitSame=!string.IsNullOrWhiteSpace(d.Generator.PhysicalOwnerId)&&heating.Any(h=>h.Generator.PhysicalOwnerId==d.Generator.PhysicalOwnerId);
                rows.Add(new("DHW · "+d.Generator.TypeId,explicitSame?$"{d.ZoneIds.Count} zone(s) · linked heating generator":$"{Power(d.Generator.RatedPowerKilowatts)} · {d.ZoneIds.Count} zone(s) · service source (ownership not inferred)"));
            }
            foreach(var c in cooling)rows.Add(new("Cooling · "+c.Generator.SystemKind,$"{Power(c.Generator.RatedCapacityKilowatts)} · {c.ZoneIds.Count} zone(s)"));
        }else if(section=="Distribution"){
            foreach(var h in heating.Where(h=>h.Distribution is not null))rows.Add(new("Heating · "+h.Distribution!.DistributionTypeId,$"{h.ZoneIds.Count} zone(s) · "+Distribution(h.Distribution)));
            foreach(var d in dhw.Where(d=>d.Distribution is not null))rows.Add(new("DHW · "+d.Distribution!.DistributionTypeId,$"{d.ZoneIds.Count} zone(s) · "+Distribution(d.Distribution)));
            foreach(var c in cooling.Where(c=>c.Distribution is not null))rows.Add(new("Cooling · "+c.Distribution!.DistributionTypeId,$"{c.ZoneIds.Count} zone(s) · hydraulic source"));
        }else if(section=="Storage"){
            foreach(var h in heating.Where(h=>h.Storage is not null))rows.Add(new("Heating · "+h.Storage!.StorageTypeId,$"{h.Storage.VolumeLitres:0.###} L · service source"));
            foreach(var d in dhw.Where(d=>d.Storage is not null))rows.Add(new("DHW · "+d.Storage!.StorageTypeId,$"{d.Storage.VolumeLitres:0.###} L · service source"));
            foreach(var c in cooling.Where(c=>c.Storage is not null))rows.Add(new("Cooling · "+c.Storage!.StorageTypeId,$"{c.Storage.VolumeLitres:0.###} L · service source"));
        }
        return rows;
    }
}
