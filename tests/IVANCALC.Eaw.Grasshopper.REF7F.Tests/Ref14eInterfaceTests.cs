using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;

internal static class Ref14eInterfaceTests
{
    public static void Run(BuildingModelSnapshot model)
    {
        var m=new ZoneManagerComponent();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        int n=0;void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);Console.WriteLine("PASS "+name);n++;}
        object? Call(string method,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(m,args);
        EawZoneAssignmentPlan Plan(){var da=new GH_TestDataAccess().WithInput(0,model);m.TestSolve(da);var p=(EawZoneAssignmentPlan)da.Data[0]!;if(p.IsPlaceholder)throw new InvalidOperationException("Assignment placeholder");return p;}
        string[] Rows(string w,string s,bool search=false)=>((System.Collections.IEnumerable)Call("EquipmentPresentationRows",w,s,search)!).Cast<object>().Select(r=>(string)r.GetType().GetProperty("Key")!.GetValue(r)!).ToArray();
        string? Route(string w,string k)=>(string?)Call("EquipmentPropertyDestination",w,k);
        _=Plan();Call("SetMode","Functional");Call("ActivateSet","Default");Call("SetProfile","OFFICE");Call("SetMode","Systems");Call("ActivateSet","Default");Call("SetSystemService","Heating","GAS_CONDENSING_BOILER");Call("SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Call("SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Call("SetDhwOption","DhwMode","SHARED_HEATING");var initial=Plan();
        Check(Route("Heating","HeatingGeneratorMaxAvailable")=="Generation"&&Route("Heating","HeatingGeneratorEfficiency")=="Generation","Qualified generator and boiler scalar routes share Building table");
        var gen=Rows("Heating","Generation");Check(gen.Count(r=>r.StartsWith("REF14E:Generation:"))==1&&gen.All(r=>r is not ("HeatingGeneratorMaxAvailable" or "HeatingGeneratorEfficiency")),"Normal generation view removes both duplicate scalar actions");
        var aliases=Rows("Heating","Generation",true);Check(aliases.Any(r=>r=="REF14E:Generation:HeatingGeneratorMaxAvailable")&&aliases.Any(r=>r=="REF14E:Generation:HeatingGeneratorEfficiency"),"Advanced search retains exact property aliases");
        Check(Rows("DHW","Distribution").Any(r=>r=="REF14E:Distribution:DhwBranchLength")&&Rows("DHW","Distribution").All(r=>r!="DhwBranchLength"),"DHW branch routes to Building property editor");
        Check(Rows("DHW","Distribution").Any(r=>r=="DhwCirculation")&&Rows("DHW","Distribution").Any(r=>r=="DhwDistributionLength"),"Non-migrated DHW controls retained");
        Check(Rows("Ventilation","System").Length==0&&Rows("Ventilation","System",true).Any(r=>r=="VentPreset"),"Duplicate ventilation preset removed from normal table; searchable alias retained");
        Check(Rows("Ventilation","Fans").Any(r=>r=="VentFans")&&Rows("Cooling","Generation").Any(r=>r=="CoolingEquipment"),"Compound fan and cooling controls retained");
        Check(Rows("Building","Monthly Equipment").Any(r=>r=="InstalledMonthlyEquipment"),"Compatibility import/export remains accessible");
        Check(Rows("Building","Production Generation").Any(r=>r=="REF14D2:Generation"),"Canonical destination accessible in Building");
        Check(Plan().ValueFingerprint==initial.ValueFingerprint,"Presentation and search do not change calculation fingerprint");
        Call("EditEquipmentProperty","Generation","HeatingGeneratorMaxAvailable",17d);Check(Route("Heating","HeatingGeneratorMaxAvailable")==null&&Rows("Heating","Generation").Any(r=>r=="HeatingGeneratorMaxAvailable"),"Stale snapshot does not suppress existing edit control");
        _=Plan();Call("EditEquipmentProperty","Generation","HeatingGeneratorMaxAvailable",null);Check(Plan().ValueFingerprint==initial.ValueFingerprint,"Canonical edit reset restores original assignment exactly");
        void Equivalent(string section,string key,string setter,double value,string baseline)
        {
            Call(setter,key,value);var old=Plan().ValueFingerprint;
            Call(setter,key,null);Check(Plan().ValueFingerprint==baseline,key+" legacy reset exact");
            Call("EditEquipmentProperty",section,key,value);Check(Plan().ValueFingerprint==old,key+" canonical and legacy effective fingerprint identical");
            Call("EditEquipmentProperty",section,key,null);Check(Plan().ValueFingerprint==baseline,key+" canonical reset exact");
        }
        Equivalent("Generation","HeatingGeneratorMaxAvailable","SetHeatingNumeric",17d,initial.ValueFingerprint);
        Equivalent("Generation","HeatingGeneratorEfficiency","SetHeatingNumeric",.95d,initial.ValueFingerprint);
        Equivalent("Distribution","DhwBranchLength","SetDhwDimension",0d,initial.ValueFingerprint);
        Call("SetSystemService","Heating","AIR_WATER_HEAT_PUMP");var hp=Plan();Check(Route("Heating","HeatingHeatPumpF0")=="Generation"&&Route("Heating","HeatingGeneratorEfficiency")==null,"Technology-specific heat pump route does not redirect boiler efficiency");
        Equivalent("Generation","HeatingHeatPumpF0","SetHeatingNumeric",.45d,hp.ValueFingerprint);
        Check(Rows("Heating","Generation").Any(r=>r=="REF14E:Generation:")&&Rows("Heating","Generation",true).Any(r=>r=="REF14E:Generation:HeatingHeatPumpF0"),"Heat pump group and direct search link use canonical property table");
        Call("AddSet","Other");_=Plan();Check(Route("Heating","HeatingGeneratorMaxAvailable")==null&&Rows("Heating","Generation").All(r=>!r.StartsWith("REF14E:")),"Multiple owners retain existing zone authoring");
        Call("ActivateSet","Default");_=Plan();Check(Route("Heating","HeatingHeatPumpF0")==null,"Default selection alone does not bypass multi-owner guard");
        Console.WriteLine($"REF14E INTERFACE {n}/{n} PASS");
    }
}
