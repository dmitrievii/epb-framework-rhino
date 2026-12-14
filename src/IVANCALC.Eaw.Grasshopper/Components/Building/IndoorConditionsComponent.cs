using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Unified, area-independent B 8110-5 + external SIA user-code indoor/use context.</summary>
public sealed class IndoorConditionsComponent : GH_Component
{
    private static readonly At2025UsageProfileService Profiles=new(new At2025ClimateDataRepository());
    private string? _lastSource;

    private static readonly EawDynamicInputSpec SourceInput=new("Profile Source","Source","Profile provider: AT2025 or SIA2024. Source filters the Use Profile selector and is intentionally the first input.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec UseInput=new("Use Profile","Use","Use-profile ID from the currently selected Source only.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec ThermalInput=new("Thermal Mode","Thermal","MECHANICAL or ADAPTIVE.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec OverrideInput=new("Override","Override","Optional Indoor Conditions Override. Advanced n/Gh/Ci/Co/εv semantics are not routine inputs here.",GH_ParamAccess.item,EawDynamicInputKind.Generic);
    private static readonly EawDynamicInputSpec ScenarioInput=new("SIA Scenario","Scenario","SIA2024 only: Existing, Standard or Target. Reference metadata never overwrites actual constructions/systems.",GH_ParamAccess.item,EawDynamicInputKind.Text);

    public IndoorConditionsComponent():base("Indoor Conditions","Indoor Conditions","Unified use, occupancy and indoor-condition definition. Profile Source is the primary filter; Use Profile never mixes different normative/profile providers in one value list.","EAW","03 Profiles"){}
    public override Guid ComponentGuid=>new("93E149DF-C85A-453D-9F9E-6D03D39365A9");
    public override GH_Exposure Exposure=>GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
#if GRASSHOPPER_STUBS
        foreach(var spec in new[]{SourceInput,UseInput,ThermalInput,OverrideInput,ScenarioInput}) Add(p,spec);
#else
        foreach(var spec in DesiredInputs("AT2025")) Add(p,spec);
#endif
    }

    public override void AddedToDocument(GH_Document document){base.AddedToDocument(document);ScheduleControls(document,"AT2025",null);}

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Indoor Conditions","Conditions","Unified area-independent use/indoor context.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Normalized values, provider filter, hourly-profile status and provenance.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var source=Text(da,"Profile Source","AT2025").Trim().ToUpperInvariant();
        if(source=="SIA")source="SIA2024";
        if(source is not ("AT2025" or "SIA2024")) throw new ArgumentException("Profile Source must be AT2025 or SIA2024.");
        if(!DynamicInputs.Ensure(this,DesiredInputs(source),d=>ScheduleControls(d,source,null))) return;

        var requested=Text(da,"Use Profile",DefaultUse(source)).Trim();
        var filtered=UseSpecs(source,requested);
        var valid=source=="AT2025"
            ? Profiles.List().Any(x=>x.Id.Value.Equals(requested,StringComparison.OrdinalIgnoreCase))
            : Sia2024UserCodeProfileLibrary.Profiles.Any(x=>x.Id.Equals(requested,StringComparison.OrdinalIgnoreCase));
        var selectionReset=false;
        if(!valid){requested=DefaultUse(source);selectionReset=true;filtered=UseSpecs(source,requested);}
        if(!string.Equals(_lastSource,source,StringComparison.Ordinal)||selectionReset)
        {
            _lastSource=source;
            EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(),this,I("Use Profile"),"Use Profile",filtered);
        }

        var ov=Unwrap(Object(da,"Override")) as EawIndoorConditionsOverrideDefinition;
        var ventilationMethod=NormalizeVentilationMethod(ov?.VentilationMethod);
        var pollutionClass=NormalizePollutionClass(ov?.PollutionClass);
        ValidateOverride(ov,ventilationMethod);
        if(source!="AT2025" && ov?.ResidentialCoolingInternalGainsWattsPerSquareMetre is not null)
            throw new ArgumentException("Residential Cooling Internal Gains is an explicit AT monthly project override and cannot be attached to a SIA2024 profile.");
        var diagnostics=new List<string>{"Area-independent definition: no Floor Area or absolute Persons are authored here.", $"Profile filter: {source}; Use list contains only {source} entries.", ov is null ? "IAQ routine path: METHOD1 / LPB2 is kept internal; advanced IAQ selection belongs to Indoor Conditions Override." : $"IAQ override: {ventilationMethod}; pollution class={pollutionClass}."};
        if(selectionReset) diagnostics.Add($"Use Profile selection was not valid for {source} and was reset to '{requested}'.");
        EawUseContextDefinition result;
        string display;
        if(source=="SIA2024")
        {
            var room=Sia2024UserCodeProfileLibrary.Resolve(requested);
            if(!Enum.TryParse<Sia2024Scenario>(Text(da,"SIA Scenario","Standard"),true,out var scenario)) throw new ArgumentException("SIA Scenario must be Existing, Standard or Target.");
            var scenarioData=room.Resolve(scenario);
            var op=ov?.OperatingProfile??Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,scenario);
            var h=ov?.HeatingSetpointCelsius??scenarioData.HeatingSetpointC;
            var c=ov?.CoolingSetpointCelsius??scenarioData.CoolingSetpointC;
            if(c<h) throw new ArgumentException("Cooling criterion cannot be below heating criterion.");
            diagnostics.Add($"SIA2024_USER_CODE_PROFILE: {room.Id}; scenario={scenario}; dataset={Sia2024UserCodeProfileLibrary.DatasetId}.");
            diagnostics.Add("SIA profile source is ExternalDependency; no SIA→AT2025/B8110-5 certification equivalence is invented.");
            diagnostics.Add("Existing/Standard/Target U/g/infiltration/fan/HR/lamp values remain reference metadata and do not overwrite Construction/System ownership.");
            if(op.ProcessLoadReference is { } process) diagnostics.Add($"SIA process electricity: {process.ConnectedElectricalPowerWm2:0.###} W/m²; schedule={process.ScheduleKind}; zone sensible fraction={(process.ZoneSensibleHeatGainFraction?.ToString("0.###")??"UNRESOLVED")}; process electricity is not silently converted to internal heat.");
            if(op.VentilationRequirementReference is { } ventRef) diagnostics.Add($"SIA ventilation requirement reference: non-person={(ventRef.NonPersonOutdoorAirLpsM2?.ToString("0.###")??"n/a")} + process={(ventRef.ProcessOutdoorAirLpsM2?.ToString("0.###")??"n/a")} l/(s·m²); actual airflow still requires an Airflow/System owner.");
            result=new EawUseContextDefinition(room.Id,h,c,"SIA2024_USER_CODE_PROFILE_LIBRARY",diagnostics,op,ov?.OperatingProfile is not null?ov.Source:$"{Sia2024UserCodeProfileLibrary.DatasetId}:{scenario}",ov?.HeatingSetpointCelsius is not null,ov?.CoolingSetpointCelsius is not null)
            {
                Profile=null,
                OccupancyAreaSquareMetresPerPerson=ov?.OccupancyAreaSquareMetresPerPerson??scenarioData.OccupancyAreaM2PerPerson,
                PollutantGenerationMicrogramsPerSecondPerSquareMetre=ov?.PollutantGenerationMicrogramsPerSecondPerSquareMetre,
                IndoorGuidelineMicrogramsPerCubicMetre=ov?.IndoorGuidelineMicrogramsPerCubicMetre,
                SupplyConcentrationMicrogramsPerCubicMetre=ov?.SupplyConcentrationMicrogramsPerCubicMetre,
                VentilationEffectiveness=ov?.VentilationEffectiveness,
                IndoorEnvironmentCategory=NormalizeIeq(ov?.IndoorEnvironmentCategory),ThermalMode=Text(da,"Thermal Mode","MECHANICAL"),VentilationMethod=ventilationMethod,PollutionClass=pollutionClass,
                ResidentialCoolingInternalGainsWattsPerSquareMetre=ov?.ResidentialCoolingInternalGainsWattsPerSquareMetre
            };
            display=room.DisplayName;
        }
        else
        {
            var id=requested.Trim().ToUpperInvariant();var profile=Profiles.Resolve(new UsageProfileId(id));
            if(ov?.ResidentialCoolingInternalGainsWattsPerSquareMetre is not null && profile.Group!=UsageProfileGroup.Residential)
                throw new ArgumentException("Residential Cooling Internal Gains is allowed only for a residential AT2025 use profile; non-residential q_i,c remains profile/normative data.");
            var h=ov?.HeatingSetpointCelsius??profile.HeatingSetpointCelsius;var c=ov?.CoolingSetpointCelsius??profile.CoolingSetpointCelsius;
            if(c is { } cc&&cc<h)throw new ArgumentException("Cooling criterion cannot be below heating criterion.");
            EpbOccupancyOperatingProfile? op=ov?.OperatingProfile;string opSource;
            if(op is not null)opSource=ov!.Source;
            else if(EawHourlyOperatingProfileResolver.TryResolveDefault(profile.Id.Value,out var auto,out opSource)){op=auto;diagnostics.Add("Hourly operating profile resolved by existing EAW source-backed bridge.");}
            else{opSource="UNRESOLVED";diagnostics.Add($"HOURLY_OPERATING_PROFILE_UNRESOLVED: {profile.Id.Value}; no mapping is invented.");}
            result=new EawUseContextDefinition(profile.Id.Value,h,c,"AT2025_B8110_5_USAGE_PROFILE",diagnostics,op,opSource,ov?.HeatingSetpointCelsius is not null,ov?.CoolingSetpointCelsius is not null)
            {
                Profile=profile,OccupancyAreaSquareMetresPerPerson=ov?.OccupancyAreaSquareMetresPerPerson,
                PollutantGenerationMicrogramsPerSecondPerSquareMetre=ov?.PollutantGenerationMicrogramsPerSecondPerSquareMetre,
                IndoorGuidelineMicrogramsPerCubicMetre=ov?.IndoorGuidelineMicrogramsPerCubicMetre,SupplyConcentrationMicrogramsPerCubicMetre=ov?.SupplyConcentrationMicrogramsPerCubicMetre,
                VentilationEffectiveness=ov?.VentilationEffectiveness,IndoorEnvironmentCategory=NormalizeIeq(ov?.IndoorEnvironmentCategory),ThermalMode=Text(da,"Thermal Mode","MECHANICAL"),VentilationMethod=ventilationMethod,PollutionClass=pollutionClass,
                ResidentialCoolingInternalGainsWattsPerSquareMetre=ov?.ResidentialCoolingInternalGainsWattsPerSquareMetre
            };
            display=profile.Name;
        }
        da.SetData(0,result);
        da.SetData(1,string.Join(Environment.NewLine,new[]{"Indoor Conditions — filtered Profile Library",$"Profile Source: {source}",$"Use: {result.ProfileId} — {display}",$"Heating criterion: {result.HeatingSetpointCelsius:0.###} °C",$"Cooling criterion: {(result.CoolingSetpointCelsius?.ToString("0.###")??"N/A")}",$"Hourly operating: {result.OperatingProfile?.Id??"UNRESOLVED"}",$"Operating source: {result.OperatingProfileSource??"UNRESOLVED"}",$"IAQ: {result.VentilationMethod}; pollution class={result.PollutionClass}",$"Residential cooling internal gains override: {(result.ResidentialCoolingInternalGainsWattsPerSquareMetre?.ToString("0.###")??"none")} W/m²"}.Concat(result.Diagnostics??Array.Empty<string>())));
    }

    public static IReadOnlyList<string> InputNamesForSource(string source)=>DesiredInputs((source??"AT2025").Trim().ToUpperInvariant()=="SIA"?"SIA2024":(source??"AT2025").Trim().ToUpperInvariant()).Select(x=>x.Name).ToArray();

    private static IReadOnlyList<EawDynamicInputSpec> DesiredInputs(string source)
    {
        var list=new List<EawDynamicInputSpec>{SourceInput,UseInput,ThermalInput,OverrideInput};
        if(source=="SIA2024")list.Add(ScenarioInput);
        return list;
    }

    private void ScheduleControls(GH_Document d,string source,string? selected)
    {
        var src=I("Profile Source");if(src>=0)EawCanvasControlFactory.ScheduleValueList(d,this,src,"Profile Source",new[]{new EawValueListItemSpec("AT2025 / B 8110-5","\"AT2025\"",source=="AT2025"),new EawValueListItemSpec("SIA2024 · user-code library","\"SIA2024\"",source=="SIA2024")});
        var use=I("Use Profile");if(use>=0)EawCanvasControlFactory.ScheduleValueList(d,this,use,"Use Profile",UseSpecs(source,selected??DefaultUse(source)));
        var thermal=I("Thermal Mode");if(thermal>=0)EawCanvasControlFactory.ScheduleValueList(d,this,thermal,"Thermal Mode",new[]{new EawValueListItemSpec("Mechanical","\"MECHANICAL\"",true),new EawValueListItemSpec("Adaptive","\"ADAPTIVE\"",false)});
        var scenario=I("SIA Scenario");if(source=="SIA2024"&&scenario>=0)EawCanvasControlFactory.ScheduleValueList(d,this,scenario,"SIA Scenario",new[]{new EawValueListItemSpec("Standard","\"Standard\"",true),new EawValueListItemSpec("Target","\"Target\"",false),new EawValueListItemSpec("Existing","\"Existing\"",false)});
    }

    private static string NormalizeIeq(string? value)
    {
        var x=(value??"II").Trim().ToUpperInvariant();
        return x switch { "I"=>"I", "II"=>"II", "III"=>"III", "IV"=>"IV", _=>throw new ArgumentException("Indoor Conditions Override IEQ Category must be I, II, III or IV.") };
    }

    private static string NormalizeVentilationMethod(string? value)
    {
        var method=(value??"METHOD1").Trim().ToUpperInvariant().Replace(" ",string.Empty).Replace("_",string.Empty).Replace("-",string.Empty);
        return method switch { "METHOD1" or "M1"=>"METHOD1", "METHOD2" or "M2"=>"METHOD2", "METHOD3" or "M3"=>"METHOD3", _=>throw new ArgumentException("Indoor Conditions Override IAQ Method must be METHOD1, METHOD2 or METHOD3.") };
    }

    private static string NormalizePollutionClass(string? value)
    {
        var pollution=(value??"LPB2").Trim().ToUpperInvariant().Replace(" ",string.Empty).Replace("_",string.Empty).Replace("-",string.Empty);
        return pollution switch { "LPB1"=>"LPB1", "LPB2"=>"LPB2", "LPB3"=>"LPB3", _=>throw new ArgumentException("Indoor Conditions Override Pollution Class must be LPB1, LPB2 or LPB3.") };
    }

    private static void ValidateOverride(EawIndoorConditionsOverrideDefinition? ov,string method)
    {
        if(ov is null) return;
        if(ov.OccupancyAreaSquareMetresPerPerson is { } area && (!double.IsFinite(area)||area<=0d)) throw new ArgumentOutOfRangeException("Area per Person","Area per Person must be finite and > 0 m²/person.");
        if(ov.ResidentialCoolingInternalGainsWattsPerSquareMetre is { } qi && (!double.IsFinite(qi)||qi<0d)) throw new ArgumentOutOfRangeException("Residential Cooling Internal Gains","Residential Cooling Internal Gains must be finite and >= 0 W/m².");
        var method2Values=new[]{ov.PollutantGenerationMicrogramsPerSecondPerSquareMetre,ov.IndoorGuidelineMicrogramsPerCubicMetre,ov.SupplyConcentrationMicrogramsPerCubicMetre,ov.VentilationEffectiveness};
        if(method=="METHOD2")
        {
            if(method2Values.Any(x=>x is null)) throw new ArgumentException("IAQ METHOD2 requires Pollutant Generation Density, Indoor Guideline, Supply Concentration and Ventilation Effectiveness.");
            var gh=ov.PollutantGenerationMicrogramsPerSecondPerSquareMetre!.Value;var ci=ov.IndoorGuidelineMicrogramsPerCubicMetre!.Value;var co=ov.SupplyConcentrationMicrogramsPerCubicMetre!.Value;var ev=ov.VentilationEffectiveness!.Value;
            if(!double.IsFinite(gh)||gh<0d||!double.IsFinite(ci)||ci<=0d||!double.IsFinite(co)||co<0d||!double.IsFinite(ev)||ev<=0d) throw new ArgumentOutOfRangeException("IAQ METHOD2","METHOD2 values must be finite; Gh/Co >= 0 and Ci/εv > 0.");
            if(!(ci>co)) throw new ArgumentException("IAQ METHOD2 requires Indoor Guideline Ci > Supply Concentration Co.");
        }
        else if(method2Values.Any(x=>x is not null)) throw new ArgumentException("Gh/Ci/Co/εv are METHOD2-only. Select METHOD2 in Indoor Conditions Override or disconnect these values.");
    }

    private static EawValueListItemSpec[] UseSpecs(string source,string selected)=>source=="SIA2024"
        ? Sia2024UserCodeProfileLibrary.Profiles.Select(x=>new EawValueListItemSpec(x.DisplayName,"\""+x.Id+"\"",x.Id.Equals(selected,StringComparison.OrdinalIgnoreCase))).ToArray()
        : Profiles.List().Select(x=>new EawValueListItemSpec(x.Name,"\""+x.Id.Value+"\"",x.Id.Value.Equals(selected,StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(selected)&&x.Id.Value=="OFFICE")).ToArray();
    private static string DefaultUse(string source)=>source=="SIA2024"?Sia2024UserCodeProfileLibrary.Profiles.First().Id:"OFFICE";
    private int I(string name)=>DynamicInputs.IndexOf(this,name);
    private string Text(IGH_DataAccess da,string name,string fallback){var i=I(name);return i<0?fallback:EawDataAccess.Text(da,i,fallback);}
    private object? Object(IGH_DataAccess da,string name){var i=I(name);return i<0?null:EawDataAccess.Object(da,i);}
    private static object? Unwrap(object? v){object? c=v;for(var i=0;i<5&&c is not null;i++){if(c is IGH_Goo g){var n=g.ScriptVariable();if(n is not null&&!ReferenceEquals(n,c)){c=n;continue;}}break;}return c;}
    private static void Add(GH_InputParamManager p,EawDynamicInputSpec s){var i=s.Kind switch{EawDynamicInputKind.Text=>p.AddTextParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Number=>p.AddNumberParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Integer=>p.AddIntegerParameter(s.Name,s.NickName,s.Description,s.Access),_=>p.AddGenericParameter(s.Name,s.NickName,s.Description,s.Access)};p[i].Optional=s.Optional;}
}
