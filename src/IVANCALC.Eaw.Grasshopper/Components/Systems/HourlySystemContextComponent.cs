using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Explicit technical-system owner for the generic hourly EPB path. Availability, installed capacity, lighting
/// connected power, ventilation supply/heat-recovery control and energy-performance evidence remain separate from
/// comfort criteria. Final-energy conversion is intentionally downstream from the zone thermal balance.
/// </summary>
public sealed class HourlySystemContextComponent : GH_Component
{
    public HourlySystemContextComponent() : base(
        "System Context", "Systems",
        "Creates explicit generic-hourly system ownership for all stable ZoneIds. Uses one installed-capacity rule (uninstalled=0 W, unspecified installed=1 MW numerical ceiling), connected lighting power, mechanical ventilation supply/heat-recovery control, and H/C performance/carrier evidence. Heating/cooling availability is never inferred from setpoint criteria.",
        "EAW", "04 Systems") { }

    public override Guid ComponentGuid => new("8B9E3168-A8ED-58F7-8EAA-F4BE19B1C221");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; runtime-only authoring inputs are not production UI

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model", "Building", "BuildingCreator BuildingModelSnapshot with stable ZoneIds.", GH_ParamAccess.item);
        p.AddTextParameter("Heating", "Heating", "AVAILABLE or UNAVAILABLE. Installed-system availability, not the heating criterion.", GH_ParamAccess.item);
        p.AddTextParameter("Cooling", "Cooling", "AVAILABLE or UNAVAILABLE. Installed-system availability, not the cooling criterion.", GH_ParamAccess.item);
        p.AddTextParameter("Ventilation", "Ventilation", "REQUIREMENT_FALLBACK or MECHANICAL_DESIGN_FLOW.", GH_ParamAccess.item);
        p.AddNumberParameter("Mechanical Airflow", "qV", "Total mechanical outdoor airflow [m³/h] for all zones. Required only for MECHANICAL_DESIGN_FLOW; allocated by zone volume.", GH_ParamAccess.item);
        p.AddNumberParameter("Heat Recovery", "ηHR", "Optional sensible heat-recovery efficiency 0..1 for mechanical ventilation.", GH_ParamAccess.item);
        p.AddBooleanParameter("Lighting", "Lighting", "Whether an installed lighting system is assigned.", GH_ParamAccess.item);
        p.AddNumberParameter("Lighting Power", "pL", "Optional connected lighting power [W/m²]. When supplied it is the physical lighting sensible-gain basis before the hourly lighting factor.", GH_ParamAccess.item);
        p.AddTextParameter("Legacy Capacity Mode", "Legacy", "Deprecated compatibility input (ignored). Hourly HVAC always uses the single installed/not-installed capacity rule.", GH_ParamAccess.item);
        p.AddNumberParameter("Heating Capacity", "PH", "Optional total heating capacity [kW] across all zones. Unspecified means a 1 MW numerical ceiling per installed zone; entered value allocated by zone floor area.", GH_ParamAccess.item);
        p.AddNumberParameter("Cooling Capacity", "PC", "Optional total cooling capacity [kW] across all zones. Unspecified means a 1 MW numerical ceiling per installed zone; entered value allocated by zone floor area.", GH_ParamAccess.item);
        p.AddNumberParameter("Heating Performance", "η/COP H", "Optional positive heating efficiency/COP evidence. Does not change zone heat need; retained for downstream final-energy conversion.", GH_ParamAccess.item);
        p.AddTextParameter("Heating Performance Type", "H Perf", "NONE, EFFICIENCY or COP.", GH_ParamAccess.item);
        p.AddTextParameter("Heating Carrier", "H Carrier", "Optional final-energy carrier identifier, e.g. ELECTRICITY, NATURAL_GAS, DISTRICT_HEAT.", GH_ParamAccess.item);
        p.AddNumberParameter("Cooling Performance", "EER/COP C", "Optional positive cooling EER/COP evidence. Does not change zone heat need; retained for downstream final-energy conversion.", GH_ParamAccess.item);
        p.AddTextParameter("Cooling Performance Type", "C Perf", "NONE, EER, COP or DECLARED_RATIO.", GH_ParamAccess.item);
        p.AddTextParameter("Cooling Carrier", "C Carrier", "Optional final-energy carrier identifier.", GH_ParamAccess.item);
        p.AddTextParameter("Supply Control", "Supply", "OUTDOOR_AIR, HEAT_RECOVERY or FIXED_SUPPLY_TEMPERATURE.", GH_ParamAccess.item);
        p.AddTextParameter("Heat Recovery Control", "HR Control", "OFF, ALWAYS or AUTO_BYPASS. AUTO_BYPASS requires Summer Bypass availability.", GH_ParamAccess.item);
        p.AddNumberParameter("Fixed Supply Temperature", "θsup", "Fixed mechanical supply-air temperature [°C], required only for FIXED_SUPPLY_TEMPERATURE.", GH_ParamAccess.item);
        p.AddBooleanParameter("Summer Bypass", "Bypass", "Whether a heat-recovery bypass is physically available. Availability does not itself activate bypass.", GH_ParamAccess.item);
        for(var i=1;i<21;i++) p[i].Optional=true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Heating",new[]{
            new EawValueListItemSpec("Available","\"AVAILABLE\"",true),
            new EawValueListItemSpec("Unavailable","\"UNAVAILABLE\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Cooling",new[]{
            new EawValueListItemSpec("Unavailable","\"UNAVAILABLE\"",true),
            new EawValueListItemSpec("Available","\"AVAILABLE\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,3,"Ventilation",new[]{
            new EawValueListItemSpec("EN 16798 requirement fallback","\"REQUIREMENT_FALLBACK\"",true),
            new EawValueListItemSpec("Mechanical design flow","\"MECHANICAL_DESIGN_FLOW\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,12,"Heating Performance Type",new[]{
            new EawValueListItemSpec("None","\"NONE\"",true),
            new EawValueListItemSpec("Efficiency","\"EFFICIENCY\"",false),
            new EawValueListItemSpec("COP","\"COP\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,15,"Cooling Performance Type",new[]{
            new EawValueListItemSpec("None","\"NONE\"",true),
            new EawValueListItemSpec("EER","\"EER\"",false),
            new EawValueListItemSpec("COP","\"COP\"",false),
            new EawValueListItemSpec("Declared ratio","\"DECLARED_RATIO\"",false),
        });
        var carriers=new[]{
            new EawValueListItemSpec("Unspecified","\"\"",true),
            new EawValueListItemSpec("Electricity","\"ELECTRICITY\"",false),
            new EawValueListItemSpec("Natural gas","\"NATURAL_GAS\"",false),
            new EawValueListItemSpec("District heat","\"DISTRICT_HEAT\"",false),
            new EawValueListItemSpec("Biomass","\"BIOMASS\"",false),
            new EawValueListItemSpec("Heating oil","\"HEATING_OIL\"",false),
            new EawValueListItemSpec("Hydrogen","\"HYDROGEN\"",false),
        };
        EawCanvasControlFactory.ScheduleValueList(document,this,13,"Heating Carrier",carriers);
        EawCanvasControlFactory.ScheduleValueList(document,this,16,"Cooling Carrier",carriers);
        EawCanvasControlFactory.ScheduleValueList(document,this,17,"Supply Control",new[]{
            new EawValueListItemSpec("Outdoor air","\"OUTDOOR_AIR\"",true),
            new EawValueListItemSpec("Heat recovery","\"HEAT_RECOVERY\"",false),
            new EawValueListItemSpec("Fixed supply temperature","\"FIXED_SUPPLY_TEMPERATURE\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,18,"Heat Recovery Control",new[]{
            new EawValueListItemSpec("Off","\"OFF\"",true),
            new EawValueListItemSpec("Always recover","\"ALWAYS\"",false),
            new EawValueListItemSpec("Automatic bypass","\"AUTO_BYPASS\"",false),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("System Context", "Systems", "EawHourlySystemOwnershipSet with one stable owner per ZoneId.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Installed service, capacity, lighting, ventilation-control and performance/carrier provenance report.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Hourly System Context", "Systems"));
        var model=Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot ?? throw new ArgumentException("Building Model is required.");
        var heating=ParseAvailability(EawDataAccess.Text(da,1,"AVAILABLE"),"Heating");
        var cooling=ParseAvailability(EawDataAccess.Text(da,2,"UNAVAILABLE"),"Cooling");
        var vent=EawDataAccess.Text(da,3,"REQUIREMENT_FALLBACK").Trim().Replace(" ","_",StringComparison.Ordinal).ToUpperInvariant();
        var mechanical=vent is "MECHANICAL_DESIGN_FLOW" or "MECHANICAL";
        if(!mechanical && vent is not "REQUIREMENT_FALLBACK" and not "EN16798_REQUIREMENT_FALLBACK")
            throw new ArgumentException("Ventilation must be REQUIREMENT_FALLBACK or MECHANICAL_DESIGN_FLOW.");

        var airflow=EawDataAccess.NullableNumber(da,4);
        var eta=EawDataAccess.NullableNumber(da,5);
        var lighting=EawDataAccess.Boolean(da,6,true);
        var lightingPower=EawDataAccess.NullableNumber(da,7);
        // Input #8 remains in place for old Grasshopper documents but is ignored.
        var capacityMode=EawHvacCapacityMode.InstalledCapacity;
        var heatingCapacityKw=EawDataAccess.NullableNumber(da,9);
        var coolingCapacityKw=EawDataAccess.NullableNumber(da,10);
        var heatingPerformance=EawDataAccess.NullableNumber(da,11);
        var heatingPerformanceKind=ParsePerformanceKind(EawDataAccess.Text(da,12,"NONE"),true);
        var heatingCarrier=NormalizeOptionalId(EawDataAccess.Text(da,13,""));
        var coolingPerformance=EawDataAccess.NullableNumber(da,14);
        var coolingPerformanceKind=ParsePerformanceKind(EawDataAccess.Text(da,15,"NONE"),false);
        var coolingCarrier=NormalizeOptionalId(EawDataAccess.Text(da,16,""));
        var supplyControl=ParseSupplyControl(EawDataAccess.Text(da,17,"OUTDOOR_AIR"));
        var heatRecoveryControl=ParseHeatRecoveryControl(EawDataAccess.Text(da,18,"OFF"));
        var fixedSupply=EawDataAccess.NullableNumber(da,19);
        var summerBypass=EawDataAccess.Boolean(da,20,false);

        if(mechanical && (!(airflow is >0d) || !double.IsFinite(airflow.Value))) throw new ArgumentException("MECHANICAL_DESIGN_FLOW requires a finite positive Mechanical Airflow [m³/h].");
        if(eta is { } e && (!double.IsFinite(e)||e<0||e>1)) throw new ArgumentOutOfRangeException("Heat Recovery","Heat Recovery must be in 0..1.");
        if(lightingPower is { } lp && (!double.IsFinite(lp)||lp<=0)) throw new ArgumentOutOfRangeException("Lighting Power","Lighting Power must be finite and > 0 W/m².");
        if(heatingPerformance is { } hp && (!double.IsFinite(hp)||hp<=0)) throw new ArgumentOutOfRangeException("Heating Performance","Heating Performance must be finite and > 0.");
        if(coolingPerformance is { } cp && (!double.IsFinite(cp)||cp<=0)) throw new ArgumentOutOfRangeException("Cooling Performance","Cooling Performance must be finite and > 0.");
        if(!mechanical && airflow is >0d) AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Mechanical Airflow is ignored unless Ventilation=MECHANICAL_DESIGN_FLOW.");
        if(!mechanical && (eta is >0d || supplyControl!=EawVentilationSupplyControlMode.OutdoorAir))
            AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Mechanical supply/heat-recovery controls are ignored unless Ventilation=MECHANICAL_DESIGN_FLOW.");
        if(!lighting && lightingPower is >0d) AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Lighting Power is ignored because Lighting=false.");
        if(heating && heatingCapacityKw is { } hc && (!double.IsFinite(hc) || hc<=0d))
            throw new ArgumentException("Installed Heating Capacity must be >0 kW; leave blank for a non-binding numerical ceiling.");
        if(cooling && coolingCapacityKw is { } cc && (!double.IsFinite(cc) || cc<=0d))
            throw new ArgumentException("Installed Cooling Capacity must be >0 kW; leave blank for a non-binding numerical ceiling.");
        ValidatePerformance(heatingPerformanceKind,heatingPerformance,"Heating");
        ValidatePerformance(coolingPerformanceKind,coolingPerformance,"Cooling");
        ValidateVentilationControl(mechanical,eta,summerBypass,supplyControl,heatRecoveryControl,fixedSupply);

        var totalVolume=model.Zones.Sum(z=>Math.Max(0d,z.VolumeM3));
        var totalArea=model.Zones.Sum(z=>Math.Max(0d,z.FloorAreaM2));
        if(mechanical && totalVolume<=1e-9) throw new InvalidOperationException("Mechanical airflow cannot be allocated because total zone volume is zero.");
        if((heatingCapacityKw.HasValue || coolingCapacityKw.HasValue) && totalArea<=1e-9)
            throw new InvalidOperationException("Installed HVAC capacity cannot be allocated because total zone floor area is zero.");

        var owners=model.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal).ToDictionary(z=>z.ZoneId,z=>
        {
            var q=mechanical?airflow!.Value*(Math.Max(0d,z.VolumeM3)/totalVolume)/3600d:(double?)null;
            var areaShare=totalArea>1e-9?Math.Max(0d,z.FloorAreaM2)/totalArea:0d;
            var maxH=EawHvacCapacityLimits.Resolve(heating,heatingCapacityKw.HasValue?heatingCapacityKw.Value*1000d*areaShare:null,z.ZoneId,"Heating");
            var maxC=EawHvacCapacityLimits.Resolve(cooling,coolingCapacityKw.HasValue?coolingCapacityKw.Value*1000d*areaShare:null,z.ZoneId,"Cooling");
            var local=new List<string>{mechanical?"Mechanical design airflow allocated by zone-volume share.":"No authored actual mechanical airflow; EN 16798 requirement fallback is permitted only with explicit provenance."};
            local.Add($"Unified H/C capacities: PH={maxH:0.###} W; PC={maxC:0.###} W; declared total power is allocated by floor-area share={areaShare:0.######}; missing installed capacity defaults to 1 MW per zone.");
            if(lighting && lightingPower is null) local.Add("Lighting system assigned without explicit connected power; operating-profile lighting gain may be used only where the selected profile supplies a physical gain density.");
            return new EawHourlyZoneSystemOwnership(
                z.ZoneId,heating,cooling,lighting,mechanical,q,mechanical?eta:null,mechanical&&summerBypass,
                "GENERIC_HOURLY_SYSTEM_CONTEXT",local,
                lighting?lightingPower:null,capacityMode,maxH,maxC,
                heatingPerformanceKind,heatingPerformance,heatingCarrier,
                coolingPerformanceKind,coolingPerformance,coolingCarrier,
                mechanical?supplyControl:EawVentilationSupplyControlMode.OutdoorAir,
                mechanical?heatRecoveryControl:EawHeatRecoveryControlMode.Off,
                mechanical?fixedSupply:null);
        },StringComparer.Ordinal);

        var set=new EawHourlySystemOwnershipSet(owners,new[]{"Generic hourly system context. Zone thermal need, installed-capacity limits and downstream final-energy performance/carrier evidence are explicit and separate."});
        if(!set.Covers(model.Zones.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal)))
            throw new InvalidOperationException("Resolved System Context is internally invalid; inspect capacity/ventilation-control inputs.");
        da.SetData(0,set);
        da.SetData(1,string.Join(Environment.NewLine,new[]{
            "System Context — generic hourly ownership",
            $"Zones: {owners.Count}",
            $"Heating installed: {heating}",
            $"Cooling installed: {cooling}",
            "Capacity policy: unified installed capacity; unspecified installed = 1 MW per zone, Not installed = 0 W",
            $"Heating total capacity: {(heatingCapacityKw.HasValue?heatingCapacityKw.Value.ToString("0.###")+" kW":"N/A")}",
            $"Cooling total capacity: {(coolingCapacityKw.HasValue?coolingCapacityKw.Value.ToString("0.###")+" kW":"N/A")}",
            $"Heating performance: {(heatingPerformance.HasValue?$"{heatingPerformanceKind} {heatingPerformance.Value:0.###}":"N/A")}",
            $"Heating carrier: {heatingCarrier??"N/A"}",
            $"Cooling performance: {(coolingPerformance.HasValue?$"{coolingPerformanceKind} {coolingPerformance.Value:0.###}":"N/A")}",
            $"Cooling carrier: {coolingCarrier??"N/A"}",
            $"Lighting assigned: {lighting}",
            $"Lighting connected power: {(lightingPower.HasValue?lightingPower.Value.ToString("0.###")+" W/m²":"N/A")}",
            $"Ventilation: {(mechanical?"MECHANICAL_DESIGN_FLOW":"EN16798_REQUIREMENT_FALLBACK")}",
            $"Mechanical total airflow: {(mechanical?airflow!.Value.ToString("0.###")+" m³/h":"N/A")}",
            $"Supply control: {(mechanical?supplyControl:EawVentilationSupplyControlMode.OutdoorAir)}",
            $"Heat recovery η: {(mechanical&&eta.HasValue?eta.Value.ToString("0.###"):"N/A")}",
            $"Heat recovery control: {(mechanical?heatRecoveryControl:EawHeatRecoveryControlMode.Off)}",
            $"Summer bypass available: {mechanical&&summerBypass}",
            $"Fixed supply temperature: {(mechanical&&fixedSupply.HasValue?fixedSupply.Value.ToString("0.###")+" °C":"N/A")}",
            "Heating/cooling availability is not inferred from use-profile criteria.",
            "COP/EER/efficiency and carrier evidence are retained for downstream final-energy conversion; they do not divide the zone thermal need inside ISO 52016."
        }));
    }

    private static bool ParseAvailability(string value,string name)=>value.Trim().ToUpperInvariant() switch
    {
        "AVAILABLE" or "YES" or "TRUE" or "ON"=>true,
        "UNAVAILABLE" or "NO" or "FALSE" or "OFF"=>false,
        _=>throw new ArgumentException($"{name} must be AVAILABLE or UNAVAILABLE."),
    };

    private static EawSystemPerformanceKind ParsePerformanceKind(string value,bool heating)=>value.Trim().Replace(" ","_",StringComparison.Ordinal).ToUpperInvariant() switch
    {
        "" or "NONE"=>EawSystemPerformanceKind.None,
        "EFFICIENCY" or "ETA"=>EawSystemPerformanceKind.Efficiency,
        "COP"=>EawSystemPerformanceKind.Cop,
        "EER" when !heating=>EawSystemPerformanceKind.Eer,
        "DECLARED_RATIO" when !heating=>EawSystemPerformanceKind.DeclaredRatio,
        _=>throw new ArgumentException(heating?"Heating Performance Type must be NONE, EFFICIENCY or COP.":"Cooling Performance Type must be NONE, EER, COP or DECLARED_RATIO."),
    };

    private static EawVentilationSupplyControlMode ParseSupplyControl(string value)=>value.Trim().Replace(" ","_",StringComparison.Ordinal).ToUpperInvariant() switch
    {
        "OUTDOOR_AIR" or "OUTDOOR"=>EawVentilationSupplyControlMode.OutdoorAir,
        "HEAT_RECOVERY" or "HR"=>EawVentilationSupplyControlMode.HeatRecovery,
        "FIXED_SUPPLY_TEMPERATURE" or "FIXED_SUPPLY"=>EawVentilationSupplyControlMode.FixedSupplyTemperature,
        _=>throw new ArgumentException("Supply Control must be OUTDOOR_AIR, HEAT_RECOVERY or FIXED_SUPPLY_TEMPERATURE."),
    };

    private static EawHeatRecoveryControlMode ParseHeatRecoveryControl(string value)=>value.Trim().Replace(" ","_",StringComparison.Ordinal).ToUpperInvariant() switch
    {
        "OFF" or "NONE"=>EawHeatRecoveryControlMode.Off,
        "ALWAYS" or "ON"=>EawHeatRecoveryControlMode.Always,
        "AUTO_BYPASS" or "AUTOMATIC_BYPASS"=>EawHeatRecoveryControlMode.AutoBypass,
        _=>throw new ArgumentException("Heat Recovery Control must be OFF, ALWAYS or AUTO_BYPASS."),
    };

    private static void ValidatePerformance(EawSystemPerformanceKind kind,double? value,string name)
    {
        if(kind==EawSystemPerformanceKind.None && value is not null) throw new ArgumentException($"{name} Performance was supplied but Performance Type is NONE.");
        if(kind!=EawSystemPerformanceKind.None && value is null) throw new ArgumentException($"{name} Performance Type {kind} requires a positive performance value.");
        if(kind==EawSystemPerformanceKind.Efficiency && value is >1d) throw new ArgumentOutOfRangeException(name+" Performance","Efficiency must be <= 1. COP/EER values require the corresponding performance type.");
    }

    private static void ValidateVentilationControl(bool mechanical,double? eta,bool bypass,EawVentilationSupplyControlMode supply,EawHeatRecoveryControlMode hr,double? fixedSupply)
    {
        if(!mechanical) return;
        if(supply==EawVentilationSupplyControlMode.HeatRecovery)
        {
            if(eta is not >0d) throw new ArgumentException("HEAT_RECOVERY supply control requires Heat Recovery η > 0.");
            if(hr==EawHeatRecoveryControlMode.Off) throw new ArgumentException("HEAT_RECOVERY supply control requires Heat Recovery Control ALWAYS or AUTO_BYPASS.");
            if(hr==EawHeatRecoveryControlMode.AutoBypass && !bypass) throw new ArgumentException("AUTO_BYPASS requires Summer Bypass=true.");
        }
        else if(hr!=EawHeatRecoveryControlMode.Off)
            throw new ArgumentException("Heat Recovery Control can be active only when Supply Control=HEAT_RECOVERY.");
        if(supply==EawVentilationSupplyControlMode.FixedSupplyTemperature && (fixedSupply is null || !double.IsFinite(fixedSupply.Value)))
            throw new ArgumentException("FIXED_SUPPLY_TEMPERATURE requires a finite Fixed Supply Temperature.");
    }

    private static string? NormalizeOptionalId(string value)
    {
        var v=value.Trim();
        return v.Length==0?null:v.Replace(" ","_",StringComparison.Ordinal).ToUpperInvariant();
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(var i=0;i<5 && current is not null;i++)
        {
            if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}
            break;
        }
        return current;
    }
}
