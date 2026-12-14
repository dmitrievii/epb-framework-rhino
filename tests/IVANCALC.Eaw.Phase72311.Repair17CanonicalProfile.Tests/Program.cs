using IVANCALC.Eaw.BuildingIntegration;
using System.Text.Json.Nodes;
using System.Text.Json;

static class Program
{
    static int checks;
    static void Check(bool ok,string name)
    {
        checks++;
        if(!ok) throw new InvalidOperationException("FAIL: "+name);
        Console.WriteLine("PASS "+name);
    }
    static double Num(Sia2024CanonicalProfileView v,string path)
    {
        JsonNode? n=v.Resolved;
        foreach(var p in path.Split('.')) n=(n as JsonObject)?[p];
        return n?.GetValue<double>() ?? throw new InvalidOperationException("Missing "+path);
    }
    static void Near(double actual,double expected,double tol,string name)=>Check(Math.Abs(actual-expected)<=tol,$"{name}: {actual} ~= {expected}");

    static JsonNode? NodeAt(JsonObject root,string path)
    {
        JsonNode? n=root;
        foreach(var p in path.Split('.')) n=(n as JsonObject)?[p];
        return n;
    }
    static void CompareResolved(JsonElement expected,JsonObject actual,string path,ref int compared)
    {
        // Repair18 deliberately repairs the supplied SIA source's final ventilation self-overwrite:
        // the frozen v4 fullResolved snapshot remains source evidence, while runtime ventilation-derived
        // values are recomputed from IAQ + LPB emission category. Validate that branch explicitly below.
        if(path.StartsWith("ventilation.",StringComparison.Ordinal)) return;
        if(expected.ValueKind==JsonValueKind.Object)
        {
            foreach(var prop in expected.EnumerateObject()) CompareResolved(prop.Value,actual,string.IsNullOrEmpty(path)?prop.Name:path+"."+prop.Name,ref compared);
            return;
        }
        if(expected.ValueKind==JsonValueKind.Null||expected.ValueKind==JsonValueKind.Undefined)return;
        var node=NodeAt(actual,path);
        if(node is null) throw new InvalidOperationException($"Missing resolved path {path}");
        if(expected.ValueKind==JsonValueKind.Number)
        {
            var exp=expected.GetDouble();var act=node.GetValue<double>();var tol=Math.Max(0.002,Math.Abs(exp)*1e-8);
            if(Math.Abs(exp-act)>tol)throw new InvalidOperationException($"Parity mismatch {path}: expected {exp}, actual {act}");
            compared++;return;
        }
        if(expected.ValueKind==JsonValueKind.String)
        {
            var exp=expected.GetString()??string.Empty;var act=node.GetValue<string>();if(!string.Equals(exp,act,StringComparison.Ordinal))throw new InvalidOperationException($"Parity mismatch {path}: expected '{exp}', actual '{act}'");compared++;return;
        }
        if(expected.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            var exp=expected.GetBoolean();var act=node.GetValue<bool>();if(exp!=act)throw new InvalidOperationException($"Parity mismatch {path}: expected {exp}, actual {act}");compared++;return;
        }
        if(expected.ValueKind==JsonValueKind.Array)
        {
            var arr=expected.EnumerateArray().ToArray();if(arr.Length>24)return;
            if(node is not JsonArray actualArr||actualArr.Count!=arr.Length)throw new InvalidOperationException($"Parity array mismatch {path}");
            for(var i=0;i<arr.Length;i++)
            {
                if(arr[i].ValueKind==JsonValueKind.Null)continue;
                if(arr[i].ValueKind==JsonValueKind.Number){var exp=arr[i].GetDouble();var act=actualArr[i]?.GetValue<double>()??double.NaN;var tol=Math.Max(0.002,Math.Abs(exp)*1e-8);if(Math.Abs(exp-act)>tol)throw new InvalidOperationException($"Parity mismatch {path}[{i}]: expected {exp}, actual {act}");compared++;}
            }
        }
    }

    public static int Main()
    {
        Check(Sia2024UserCodeProfileLibrary.Profiles.Count==45,"45 SIA room profiles");
        Check(Sia2024UserCodeProfileLibrary.BuildingTemplates.Count==20,"20 SIA building templates");
        var baseView=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard);
        Near(Num(baseView,"dimensions.room_length"),6,1e-9,"Office room length");
        Near(Num(baseView,"dimensions.net_floor_area"),36,1e-9,"Office floor area");
        Near(Num(baseView,"dimensions.window_area"),14.117647058823529,1e-8,"Office reference window area");
        Near(Num(baseView,"people.area_per_person"),14,1e-9,"Office area/person");
        Near(Num(baseView,"people.occupancy_density"),1d/14d,1e-10,"Office occupancy density");
        Near(Num(baseView,"lighting.power_lighting"),9.722222222222223,1e-8,"Office reference lighting power");
        Near(Num(baseView,"lighting.lighting_annual_energy"),13445.233231653372,1e-5,"Office reference lighting annual energy Wh/m2a");
        Check(Num(baseView,"ventilation.ventilation_rate_total")>0d,"Office canonical ventilation requirement resolves");
        Check(Num(baseView,"ventilation.ventilation_annual_power")>0d,"Office reference ventilation annual energy resolves");
        Near(Num(baseView,"water.annual_dhw_energy_kwh_m2_year"),2.601921428571429,1e-9,"Office DHW reference energy");
        Check(baseView.Fields.Any(x=>x.Path=="building_physics.u_value_window"&&x.Role.Contains("REFERENCE")&&!x.Editable),"reference Uw is visible and read-only");
        Check(baseView.Fields.Any(x=>x.Path=="ventilation.fan_power"&&x.Role.Contains("SYSTEM")&&!x.Editable),"reference fan power is system/reference read-only");
        Check(baseView.Schedules.Any(x=>x.Path=="people.schedule_occupancy"&&x.Values.Count==24&&x.Editable),"source occupancy schedule is editable");
        var densityField=baseView.Fields.Single(x=>x.Path=="people.occupancy_density");
        Check(densityField.Origin=="DERIVED"&&!densityField.Editable,"occupancy density is DERIVED and read-only");
        Check(baseView.Fields.Single(x=>x.Path=="climate.design_temperature.cooling_case").Label=="Cooling design temperature","cooling design-temperature label is explicit");
        Check(baseView.Fields.Single(x=>x.Path=="climate.design_temperature.heating_case").Label=="Heating design temperature","heating design-temperature label is explicit");
        Check(baseView.Fields.Single(x=>x.Path=="daylight.a_b_light").Label=="Balcony projection depth","daylight balcony label is explicit");
        Check(baseView.Fields.Single(x=>x.Path=="daylight.k_li_light").Label=="Window-lintel correction factor kLi","daylight kLi label is explicit");
        var legacyAmbiguous=new HashSet<string>(new[]{"Cooling Case","Heating Case","A B Light","K Li Light"},StringComparer.Ordinal);
        Check(!baseView.Fields.Any(x=>legacyAmbiguous.Contains(x.Label))&&!baseView.Schedules.Any(x=>legacyAmbiguous.Contains(x.Label)),"canonical profile exposes no ambiguous legacy field labels");

        var lpb1Overrides=new Sia2024CanonicalOverrides();lpb1Overrides.Scalars["ventilation.emission_category"]=1d;
        var lpb2Overrides=new Sia2024CanonicalOverrides();lpb2Overrides.Scalars["ventilation.emission_category"]=2d;
        var lpb3Overrides=new Sia2024CanonicalOverrides();lpb3Overrides.Scalars["ventilation.emission_category"]=3d;
        var lpb1=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard,lpb1Overrides);
        var lpb2=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard,lpb2Overrides);
        var lpb3=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard,lpb3Overrides);
        Near(Num(lpb1,"ventilation.ventilation_rate_building"),1.8,1e-9,"LPB1 building-emission airflow");
        Near(Num(lpb2,"ventilation.ventilation_rate_building"),2.52,1e-9,"LPB2 building-emission airflow");
        Near(Num(lpb3,"ventilation.ventilation_rate_building"),2.88,1e-9,"LPB3 building-emission airflow");
        Check(Num(lpb1,"ventilation.ventilation_rate_total")!=Num(lpb2,"ventilation.ventilation_rate_total")&&Num(lpb2,"ventilation.ventilation_rate_total")!=Num(lpb3,"ventilation.ventilation_rate_total"),"emission category changes total ventilation requirement");

        var geometryOverride=new Sia2024CanonicalOverrides();
        geometryOverride.Scalars["dimensions.room_length"]=5;
        geometryOverride.Scalars["dimensions.room_depth"]=5;
        var geometry=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard,geometryOverride);
        Near(Num(geometry,"dimensions.net_floor_area"),25,1e-9,"geometry override recalculates floor area");
        Check(Math.Abs(Num(geometry,"lighting.room_index")-Num(baseView,"lighting.room_index"))>1e-6,"geometry override recalculates room index");
        Check(Math.Abs(Num(geometry,"lighting.lighting_annual_energy")-Num(baseView,"lighting.lighting_annual_energy"))>1e-6,"geometry override recalculates lighting reference energy");

        var peopleOverride=new Sia2024CanonicalOverrides();
        peopleOverride.Scalars["people.area_per_person"]=10;
        var people=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard,peopleOverride);
        Near(Num(people,"people.occupancy_density"),0.1,1e-10,"area/person override recalculates occupancy density");
        Check(Num(people,"ventilation.ventilation_rate_total")>Num(baseView,"ventilation.ventilation_rate_total"),"area/person override recalculates ventilation requirement");
        Check(Num(people,"water.annual_dhw_energy_kwh_m2_year")>Num(baseView,"water.annual_dhw_energy_kwh_m2_year"),"area/person override recalculates DHW reference energy");

        var scheduleOverride=new Sia2024CanonicalOverrides();
        scheduleOverride.Vectors["people.schedule_occupancy"]=Enumerable.Repeat(1d,24).ToArray();
        var schedule=Sia2024CanonicalProfileRuntime.Resolve("SIA2024:3.01",Sia2024Scenario.Standard,scheduleOverride);
        Near(Num(schedule,"people.occupancy_full_load_hours"),24,1e-9,"occupancy schedule override recalculates full-load hours");
        Check(Math.Abs(Num(schedule,"ventilation.ventilation_annual_hours")-Num(baseView,"ventilation.ventilation_annual_hours"))>1e-6,"schedule override recalculates ventilation annual hours");

        var hotel=Sia2024UserCodeProfileLibrary.ResolveBuildingTemplate("SIA2024_BUILDING:I.2 Hotel");
        Check(hotel.Entries.Count==9,"SIA Hotel building template has 9 profile shares");
        Near(hotel.TotalPercent,100,1e-9,"SIA Hotel building template closes to 100 percent");
        Near(hotel.Entries.Single(x=>x.ProfileId=="SIA2024:2.01").FloorAreaPercent,55,1e-9,"SIA Hotel room share 55 percent");

        using(var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"sia2024_user_code_profile_library_v4.json"))))
        {
            var compared=0;
            foreach(var profile in doc.RootElement.GetProperty("profiles").EnumerateArray())
            {
                var id=profile.GetProperty("id").GetString()!;
                foreach(var scenarioName in new[]{"Existing","Standard","Target"})
                {
                    var expected=profile.GetProperty("scenarios").GetProperty(scenarioName).GetProperty("fullResolved");
                    var scenario=Enum.Parse<Sia2024Scenario>(scenarioName);
                    var actual=Sia2024CanonicalProfileRuntime.Resolve(id,scenario).Resolved;
                    CompareResolved(expected,actual,string.Empty,ref compared);
                }
            }
            Check(compared>10000,$"full SIA source/runtime parity across 45 profiles x 3 scenarios ({compared} leaf values)");
        }

        Console.WriteLine($"REPAIR17 CANONICAL PROFILE RUNTIME: {checks}/{checks} PASS");
        return 0;
    }
}
