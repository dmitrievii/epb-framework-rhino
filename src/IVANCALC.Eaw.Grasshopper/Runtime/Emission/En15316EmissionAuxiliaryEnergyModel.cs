using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;

using IVANCALC.Eaw.Grasshopper.Runtime;
using FrozenAuxiliary = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime.FrozenAuxiliary;
using AuxiliaryMonth = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime.AuxiliaryMonth;
using AuxiliarySystemResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime.AuxiliarySystemResult;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Emission;

/// <summary>EN 15316-2:2017 Clause 6.4.4, Equations (13)-(14), or
/// Annex B.14 sourced decentralized-equipment fan/running auxiliaries.
/// Independently reported research electricity ONLY. NEVER an H5050/H5056 final-energy summand.
/// Static authoring and provenance freeze in Zone Manager; no implicit schedules.
/// Annex B.12 control-actuator power is reference-only, not invented energy.</summary>
public static class En15316EmissionAuxiliaryEnergyModel
{



    private static InvalidOperationException Fail(string code,string message)=>new("EN2-4B3-AUX-"+code+": "+message);
    public static IReadOnlyDictionary<string,string> Parse(string text)
    {
        var d=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var raw in text.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var i=raw.IndexOf('=');
            if(i<=0||i==raw.Length-1||!d.TryAdd(raw[..i].Trim(),raw[(i+1)..].Trim()))
                throw Fail("002","configuration entries must be distinct nonempty key=value pairs.");
        }
        return d;
    }
    private static string Need(IReadOnlyDictionary<string,string> d,string key)
    {
        if(!d.TryGetValue(key,out var v)||string.IsNullOrWhiteSpace(v))throw Fail("003","missing "+key);
        return v;
    }
    private static double Number(string v,string key)
    {
        if(!double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||n<0)
            throw Fail("004","finite nonnegative value expected: "+key);
        return n;
    }
    private static string Source(string v,string key)
    {
        if((!v.StartsWith("PRODUCT:",StringComparison.Ordinal)&&
             !v.StartsWith("NATIONAL:",StringComparison.Ordinal)&&
             !v.StartsWith("OPERATION:",StringComparison.Ordinal)) || v.EndsWith(':'))
            throw Fail("005","source must identify PRODUCT:, NATIONAL: or OPERATION: document for "+key);
        return v;
    }
    private static readonly Lazy<JsonDocument> Data = new(()=>
    {
        using var stream=typeof(En15316Part2AnnexBResolver).Assembly.GetManifestResourceStream(
            "IVANCALC.Eaw.EN15316_2_2017_Annex_B_v08.json")
            ??throw Fail("006","embedded reference JSON is missing");
        return JsonDocument.Parse(stream);
    });
    private static double Lookup(string table,params string[] path)
    {
        JsonElement node;
        try
        {
            node=Data.Value.RootElement.GetProperty("tables").GetProperty(table).GetProperty("data");
            foreach(var part in path)node=node.GetProperty(part);
        }
        catch(KeyNotFoundException){throw Fail("007","exact Annex B path not found: "+table+"/"+string.Join('/',path));}
        if(node.ValueKind!=JsonValueKind.Number || !node.TryGetDouble(out var n)||!double.IsFinite(n)||n<0)
            throw Fail("008","Annex B power requires finite nonnegative scalar");
        return n;
    }
    public static FrozenAuxiliary Freeze(string deviceId,string config,string applicability,string dataBasis,string authority)
    {
        if(string.IsNullOrWhiteSpace(deviceId))throw Fail("009","device ID required");
        var s=Parse(config);
        var basis=Need(s,"basis");var category=Need(s,"category");
        // Prevent silent allocation of central AHU, distribution pump or generator power
        // as EN15316-2 room-emission auxiliary electricity.
        if(Need(s,"equipment_boundary")!="EMISSION_ONLY")
            throw Fail("029","only explicitly emission-owned terminal equipment may be evaluated");
        if(!int.TryParse(Need(s,"count"),NumberStyles.None,CultureInfo.InvariantCulture,out var count)||count<=0)
            throw Fail("010","strict positive integer unit count required");
        if(!int.TryParse(Need(s,"calendar_year"),NumberStyles.None,CultureInfo.InvariantCulture,out var calendarYear)||calendarYear<1900||calendarYear>2200)
            throw Fail("031","explicit schedule calendar year between 1900 and 2200 required");
        var hourTokens=Need(s,"hours").Split(',',StringSplitOptions.TrimEntries);
        if(hourTokens.Length!=12)throw Fail("011","exactly twelve explicitly sourced operating-hour durations required");
        var hours=hourTokens.Select((v,i)=>Number(v,"hours month "+(i+1))).ToArray();
        for(var m=1;m<=12;m++)
            if(hours[m-1]>DateTime.DaysInMonth(calendarYear,m)*24)
                throw Fail("012","operating hours exceed maximum possible leap-calendar hours in month "+m);
        var hoursSource=Source(Need(s,"hours_source"),"hours_source");
        double power;string powerSource;
        if(basis=="B13")
        {
            if(applicability!="LOW_HEIGHT"||dataBasis!="ANNEX_B_INFORMATIVE"||
                !authority.Contains("INFORMATIVE",StringComparison.OrdinalIgnoreCase))
                throw Fail("013","B.13 only applies to explicit informative low-height source");
            if(category is not ("fan_coil_unit" or "electric_direct_fan_coil_unit" or
                "storage_dynamic_discharge" or "storage_continuous_dynamic_discharge"))
                throw Fail("014","unsupported B.13 category");
            power=Lookup("B.13",category);powerSource="EN15316-2:2017 INFORMATIVE TABLE B.13/data/"+category;
        }
        else if(basis=="B14")
        {
            if(applicability!="LARGE_ROOM"||dataBasis!="ANNEX_B_INFORMATIVE"||
                !authority.Contains("INFORMATIVE",StringComparison.OrdinalIgnoreCase))
                throw Fail("015","B.14 only applies to explicitly informative large-room source");
            var path=category switch{
                "luminous_heater"=>"luminous_heater_per_unit_w",
                "radiant_tube_le_50kw"=>"radiant_tube_le_50kw_per_unit_w",
                "radiant_tube_gt_50kw"=>"radiant_tube_gt_50kw_per_unit_w",
                "warm_air_atmospheric_axial_fan"=>"warm_air_atmospheric_axial_fan",
                "warm_air_fan_assisted_radial_fan"=>"warm_air_fan_assisted_radial_fan",
                _=>throw Fail("016","unknown B.14 category")};
            if(category.StartsWith("warm_air_",StringComparison.Ordinal))
            {
                if(Need(s,"design_load_scope")!="PER_UNIT")
                    throw Fail("030","EN12831-1 scaled design power must be declared PER_UNIT, not group total");
                var design=Number(Need(s,"design_load_w"),"EN12831-1 design load W");
                if(design<=0)throw Fail("017","positive design load mandatory for B.14 power scaling");
                var doc=Need(s,"design_load_source");
                if(!doc.StartsWith("EN12831-1:",StringComparison.Ordinal)||doc.EndsWith(':'))
                    throw Fail("018","design load must trace to an EN12831-1 result");
                power=Lookup("B.14",path,"coefficient_times_q_h_b")*design;
                powerSource="EN15316-2:2017 INFORMATIVE TABLE B.14/data/"+path+" * "+doc;
            }
            else
            {
                power=Lookup("B.14",path);
                powerSource="EN15316-2:2017 INFORMATIVE TABLE B.14/data/"+path;
            }
        }
        else if(basis=="PRODUCT")
        {
            power=Number(Need(s,"power_w"),"power_w");
            powerSource=Source(Need(s,"power_source"),"power_source");
            if(!powerSource.StartsWith("PRODUCT:",StringComparison.Ordinal))throw Fail("019","PRODUCT power requires product source");
        }
        else throw Fail("020","B13, B14 or PRODUCT power basis required");
        if(power>1_000_000)throw Fail("021","unreasonable equipment unit power: check W not kW");
        double? actuatorPower=null;string? actuatorSource=null;string? act=null;
        if(s.TryGetValue("actuator",out act))
        {
            if(dataBasis!="ANNEX_B_INFORMATIVE"||!authority.Contains("INFORMATIVE",StringComparison.OrdinalIgnoreCase))
                throw Fail("022","B.12 reference requires informative basis");
            if(act is not ("electric_motor_actuation" or "electrothermal_actuation" or "electromagnetic_actuation"))
                throw Fail("023","unknown B.12 control actuation");
            actuatorPower=Lookup("B.12",act);
            actuatorSource="TABLE_B.12_REFERENCE_POWER_ONLY_NOT_ENERGY";
        }
        var required=basis switch{
            "B13"=>new[]{"basis","category","count","hours","hours_source","actuator","equipment_boundary","calendar_year"},
            "B14"=>new[]{"basis","category","count","hours","hours_source","design_load_w","design_load_source","design_load_scope","actuator","equipment_boundary","calendar_year"},
            _=>new[]{"basis","category","count","hours","hours_source","power_w","power_source","actuator","equipment_boundary","calendar_year"}};
        if(s.Keys.Except(required,StringComparer.Ordinal).Any())throw Fail("024","unused or forbidden auxiliary configuration key");
        // B.14 fixed power must not carry fictitious EN12831 design parameters.
        if(basis=="B14"&&!category.StartsWith("warm_air_",StringComparison.Ordinal) &&
            (s.ContainsKey("design_load_w")||s.ContainsKey("design_load_source")))
            throw Fail("025","B.14 fixed-power category does not use an EN12831 design load");
        return new FrozenAuxiliary(deviceId,basis,category,power,count,Array.AsReadOnly(hours),
            powerSource,hoursSource,act,actuatorPower,actuatorSource);
    }
    public static AuxiliarySystemResult Compute(FrozenAuxiliary frozen)
    {
        var months=Enumerable.Range(1,12).Select(m=>new AuxiliaryMonth(m,frozen.MonthlyOperationHours[m-1],
            frozen.UnitPowerW*frozen.UnitCount*frozen.MonthlyOperationHours[m-1]/1000d,
            frozen.PowerSource+" | "+frozen.HoursSource+" | EQ(13)-(14)" )).ToArray();
        var sum=months.Sum(m=>m.EnergyKwh);
        if(!double.IsFinite(sum)||sum<0)throw Fail("026","monthly auxiliary electricity not finite/nonnegative");
        return new AuxiliarySystemResult(frozen.DeviceId,frozen.Category,frozen.PowerSource+"; "+frozen.HoursSource,
            Array.AsReadOnly(months),sum);
    }
}
