using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using ProfileAuthoring=IVANCALC.Eaw.Grasshopper.Runtime.Generation.ProfileBoundaries;
using System.Text;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using HydroAuthoring=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring;
using EnvAuthoring=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticEnvironmentalAuthoring;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel.Attributes;
using Rhino.Display;
using Rhino.Geometry;
#endif

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Components;

internal static class ZoneAssignmentComponentHelpers
{
    public static object? Unwrap(object? value)
    {
        object? current=value;
        for(var i=0;i<5&&current is not null;i++)
        {
            if(current is IGH_Goo goo)
            {
                var next=goo.ScriptVariable();
                if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}
            }
            break;
        }
        return current;
    }

    public static EawZoneSet ResolveSet(BuildingModelSnapshot model,string name,IReadOnlyList<object?> rawSelectors,string sourceGroup,IReadOnlyList<int> storeys,bool invert,string source="ZONE_SET")
    {
        if(string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Zone Set Name is required.");
        var refs=model.Zones.ToDictionary(z=>z.ZoneId,z=>EawZoneReference.From(model,z),StringComparer.Ordinal);
        var display=refs.Values
            .GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.Select(x=>x.ZoneId).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),StringComparer.OrdinalIgnoreCase);
        var selected=new HashSet<string>(StringComparer.Ordinal);
        var selectors=rawSelectors.Select(Unwrap).Where(x=>x is not null).ToArray();
        if(selectors.Length==0) selected.UnionWith(refs.Keys);
        else
        {
            foreach(var selector in selectors)
            {
                switch(selector)
                {
                    case EawZoneReference z when string.Equals(z.ModelId,model.ModelId,StringComparison.Ordinal): selected.Add(z.ZoneId); break;
                    case EawZoneSet set when string.Equals(set.ModelId,model.ModelId,StringComparison.Ordinal): selected.UnionWith(set.ZoneIds); break;
                    case EawZone zone when zone.CoreZone is not null: selected.Add(zone.CoreZone.Id.Value); break;
                    case ZoneRecord record: selected.Add(record.ZoneId); break;
                    case string text:
                    {
                        var token=text.Trim();
                        if(refs.ContainsKey(token)) selected.Add(token);
                        else if(display.TryGetValue(token,out var ids))
                        {
                            if(ids.Length!=1) throw new ArgumentException($"Zone selector '{token}' is ambiguous and matches {ids.Length} zones. Use a stable ZoneId or a Zone Manager/Zone Set reference.");
                            selected.Add(ids[0]);
                        }
                        else
                        {
                            var byGroup=model.Zones.Where(z=>string.Equals(z.SourceGroup,token,StringComparison.OrdinalIgnoreCase)).Select(z=>z.ZoneId).ToArray();
                            if(byGroup.Length==0) throw new ArgumentException($"Zone selector '{token}' matches no ZoneId, display name or Source Group.");
                            selected.UnionWith(byGroup);
                        }
                        break;
                    }
                    default: throw new ArgumentException($"Unsupported Zone Set selector type '{selector!.GetType().FullName}'. Use Zone Manager references, another Zone Set, ZoneId/name text or EawZone values.");
                }
            }
        }
        selected.RemoveWhere(id=>!refs.ContainsKey(id));
        if(!string.IsNullOrWhiteSpace(sourceGroup))
        {
            var allowed=model.Zones.Where(z=>string.Equals(z.SourceGroup,sourceGroup.Trim(),StringComparison.OrdinalIgnoreCase)).Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
            selected.IntersectWith(allowed);
        }
        if(storeys.Count>0)
        {
            var wanted=storeys.ToHashSet();
            var allowed=model.Zones.Where(z=>wanted.Contains(z.LevelIndex)).Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
            selected.IntersectWith(allowed);
        }
        if(invert)
        {
            var all=refs.Keys.ToHashSet(StringComparer.Ordinal); all.ExceptWith(selected); selected=all;
        }
        var ordered=model.Zones.Where(z=>selected.Contains(z.ZoneId)).OrderBy(z=>z.LevelIndex).ThenBy(z=>z.ComponentIndex).ThenBy(z=>z.ZoneId,StringComparer.Ordinal).Select(z=>refs[z.ZoneId]).ToArray();
        return new EawZoneSet($"{name}: {ordered.Length} zones",EawFingerprint.Of(new{model.ModelId,Name=name,ZoneIds=ordered.Select(x=>x.ZoneId).ToArray()}),false)
        {ModelId=model.ModelId,Name=name.Trim(),ZoneIds=ordered.Select(x=>x.ZoneId).ToArray(),Zones=ordered,Source=source};
    }

    public static EawZoneServiceSelection? ParseService(string service,object? raw)
    {
        raw=Unwrap(raw);
        if(raw is null) return null;
        if(raw is EawZoneServiceSelection direct) return direct;
        if(raw is string text)
        {
            var token=SystemPresetCatalog.Normalize(text);
            if(token is "" or "INHERIT" or "DEFAULT" or "UNCHANGED") return null;
            if(SystemPresetCatalog.IsNotInstalled(token)) return new(service,EawSubsystemAuthoringMode.NotInstalled,null,null,"ZONE_OVERRIDE");
            var allowed=service switch
            {
                "Heating"=>SystemPresetCatalog.HeatingIds,
                "Cooling"=>SystemPresetCatalog.CoolingIds,
                "Ventilation"=>SystemPresetCatalog.VentilationIds,
                _=>throw new ArgumentOutOfRangeException(nameof(service))
            };
            if(!allowed.Contains(token)) throw new ArgumentException($"Unknown {service} Zone Override preset '{text}'.");
            return new(service,EawSubsystemAuthoringMode.PresetReference,token,null,"ZONE_OVERRIDE");
        }
        if(service=="Heating"&&raw is EawHeatingSystem h) return new(service,EawSubsystemAuthoringMode.Custom,null,h,"ZONE_OVERRIDE_CUSTOM");
        if(service=="Cooling"&&raw is EawCoolingSystem c) return new(service,EawSubsystemAuthoringMode.Custom,null,c,"ZONE_OVERRIDE_CUSTOM");
        if(service=="Ventilation"&&(raw is EawVentilation||raw is EawRltSystem)) return new(service,EawSubsystemAuthoringMode.Custom,null,(EawContractValue)raw,"ZONE_OVERRIDE_CUSTOM");
        throw new ArgumentException($"Unsupported {service} override type '{raw.GetType().FullName}'.");
    }
}

public sealed class ZoneSetComponent : GH_Component
{
    public ZoneSetComponent():base("Zone Set","Zone Set","Creates an immutable named set of analytical zones. A set stores stable ZoneIds, not Brep ownership, and may overlap other sets freely.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("c4872ea2-a619-51e3-941e-5918b4046346");
    public override GH_Exposure Exposure=>GH_Exposure.septenary; // Expert zone selection and overrides; ordinary editing happens in Zone Manager.
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);
        p.AddTextParameter("Name","Name","Set name, e.g. COOLED, MECH_VENT or OLD_LIGHTING.",GH_ParamAccess.item);
        var i=p.AddGenericParameter("Zones","Zones","Optional Zone Manager references, Zone Sets, EawZones, ZoneIds or display names. Empty starts from all model zones.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddTextParameter("Source Group","Group","Optional Exact Explicit Zone Group name; intersects the current selection.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddIntegerParameter("Storey Index","Storey","Optional zero-based BuildingCreator storey indices; intersects the current selection.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddBooleanParameter("Invert","Invert","Invert the final set against all zones in Building Model.",GH_ParamAccess.item);p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Zone Set","Set","Named analytical Zone Set.",GH_ParamAccess.item);
        p.AddGenericParameter("Zones","Zones","Resolved analytical zone references.",GH_ParamAccess.list);
        p.AddTextParameter("Zone IDs","IDs","Stable ZoneIds, mainly for audit/debugging.",GH_ParamAccess.list);
        p.AddIntegerParameter("Count","Count","Zone count.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Readable set membership.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var model=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");
        var name=EawDataAccess.Text(da,1,string.Empty)??string.Empty;
        var raw=EawDataAccess.ObjectList(da,2).Select(ZoneAssignmentComponentHelpers.Unwrap).ToArray();
        var group=EawDataAccess.Text(da,3,string.Empty)??string.Empty;
        var storeyValues=new List<int>();
        da.GetDataList(4,storeyValues);
        var storeys=(IReadOnlyList<int>)storeyValues;
        var set=ZoneAssignmentComponentHelpers.ResolveSet(model,name,raw,group,storeys,EawDataAccess.Boolean(da,5,false));
        da.SetData(0,set);da.SetDataList(1,set.Zones);da.SetDataList(2,set.ZoneIds);da.SetData(3,set.ZoneIds.Count);
        da.SetData(4,$"Zone Set {set.Name}\nModel={set.ModelId}\nCount={set.ZoneIds.Count}\n"+string.Join(Environment.NewLine,set.Zones.Select(x=>$"- {x.Name} | L{x.StoreyIndex} | {x.ZoneId}")));
    }
}

public sealed class ZoneOverrideComponent : GH_Component
{
    public ZoneOverrideComponent():base("Zone Override","Zone Override","Sparse per-zone/per-set override. Only connected properties are changed; unconnected properties inherit Building Defaults. Overlapping sets are allowed across independent properties.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("0c77ed51-ef1c-5655-9341-904b3ed04678");
    public override GH_Exposure Exposure=>GH_Exposure.septenary; // Expert zone selection and overrides; ordinary editing happens in Zone Manager.
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Zone Set","Zone Set","Zone Set to receive this override.",GH_ParamAccess.item);
        var i=p.AddGenericParameter("Indoor Conditions","Indoor Conditions","Optional Indoor Conditions definition.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("Heating","Heating","Optional Heating preset/custom system. Unconnected/INHERIT keeps Building Default; NOT_INSTALLED is explicit.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("Cooling","Cooling","Optional Cooling preset/custom system. Unconnected/INHERIT keeps Building Default; NOT_INSTALLED is explicit.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("Ventilation","Ventilation","Optional Ventilation preset. NATURAL and MECHANICAL_AIR_RENEWAL are independent of use assignment.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("Lighting","Lighting","Optional reusable Lighting definition template.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddIntegerParameter("Priority","Priority","Conflict priority for the same property on overlapping sets. Higher wins; different values at equal priority fail closed.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddBooleanParameter("Enabled","Enabled","Enable this override. Default true.",GH_ParamAccess.item);p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Zone Override","Override","Typed sparse zone override.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Override summary.",GH_ParamAccess.item);}
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Heating",new[]{V("Inherit","INHERIT",true),V("Not installed","NOT_INSTALLED"),V("District heating","DISTRICT_HEATING"),V("Direct electric","DIRECT_ELECTRIC"),V("Air/water heat pump","AIR_WATER_HEAT_PUMP"),V("Gas condensing boiler","GAS_CONDENSING_BOILER")});
        EawCanvasControlFactory.ScheduleValueList(document,this,3,"Cooling",new[]{V("Inherit","INHERIT",true),V("Not installed","NOT_INSTALLED"),V("Air-cooled room compression","AIR_COOLED_ROOM_COMPRESSION"),V("Water-cooled central compression","WATER_COOLED_CENTRAL_COMPRESSION"),V("District cooling","DISTRICT_COOLING")});
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Ventilation",new[]{V("Inherit","INHERIT",true),V("Natural","NATURAL"),V("Mechanical + HR","MECHANICAL_AIR_RENEWAL"),V("Mechanical · no HR","MECHANICAL_AIR_RENEWAL_NO_HR"),V("Not installed","NOT_INSTALLED")});
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var target=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as EawZoneSet??throw new ArgumentException("Target Zone Set is required.");
        var indoor=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,1)) as EawUseContextDefinition;
        var heating=ZoneAssignmentComponentHelpers.ParseService("Heating",EawDataAccess.Object(da,2));
        var cooling=ZoneAssignmentComponentHelpers.ParseService("Cooling",EawDataAccess.Object(da,3));
        var ventilation=ZoneAssignmentComponentHelpers.ParseService("Ventilation",EawDataAccess.Object(da,4));
        var lighting=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,5)) as EawLightingDefinitionTemplate;
        var priority=EawDataAccess.Integer(da,6,0);var enabled=EawDataAccess.Boolean(da,7,true);
        if(indoor is null&&heating is null&&cooling is null&&ventilation is null&&lighting is null) throw new ArgumentException("Zone Override changes no property. Connect at least one of Indoor Conditions, Heating, Cooling, Ventilation or Lighting.");
        var ov=new EawZoneOverride($"{target.Name}: priority={priority}",EawFingerprint.Of(new{target.ValueFingerprint,Indoor=indoor?.ProfileId,Heating=heating?.Signature,Cooling=cooling?.Signature,Ventilation=ventilation?.Signature,Lighting=lighting is null?null:EawFingerprint.Of(lighting),priority,enabled}),false)
        {Target=target,IndoorConditions=indoor,Heating=heating,Cooling=cooling,Ventilation=ventilation,Lighting=lighting,Priority=priority,Enabled=enabled};
        da.SetData(0,ov);da.SetData(1,$"Target={target.Name} ({target.ZoneIds.Count})\nUse={indoor?.ProfileId??"inherit"}\nHeating={heating?.Signature??"inherit"}\nCooling={cooling?.Signature??"inherit"}\nVentilation={ventilation?.Signature??"inherit"}\nLighting={(lighting is null?"inherit":lighting.Lamp.ToString())}\nPriority={priority}; Enabled={enabled}");
    }
    private static EawValueListItemSpec V(string label,string token,bool selected=false)=>new(label,$"\"{token}\"",selected);
}

public sealed class ZoneAssignmentsComponent : GH_Component
{
    public ZoneAssignmentsComponent():base("Zone Assignments","Zone Assign","Resolves functional Use Bindings, Building Defaults, overlapping System Bindings and explicit sparse Zone Overrides into per-zone Indoor Conditions and technical-system ownership for EPB Model.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("22f8e55f-22bb-56db-8d8d-a9a8a464c0f1");
    public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);
        var i=p.AddGenericParameter("Use Bindings","Use Bindings","Optional provider-neutral functional Use Bindings from Zone Manager. When they cover every zone, Default Indoor Conditions may remain unconnected.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddGenericParameter("Default Indoor Conditions","Default Indoor Conditions","Optional fallback Indoor Conditions used only for zones not covered by Use Bindings or explicit Zone Overrides. Required only when uncovered zones remain.",GH_ParamAccess.item);p[i].Optional=true;
        p.AddGenericParameter("Default Systems","Default Systems","Building-wide canonical Systems definition. System Bindings and Zone Overrides may sparsely replace Heating/Cooling/Ventilation by zone.",GH_ParamAccess.item);
        i=p.AddGenericParameter("Default Lighting","Default Lighting","Optional reusable Lighting definition for all zones unless overridden.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("System Bindings","System Bindings","Optional overlapping sparse System Bindings from Zone Manager. INHERIT means the set does not participate in that property.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddGenericParameter("Zone Overrides","Overrides","Explicit sparse Zone Override objects. This layer has precedence over Zone Manager System Bindings.",GH_ParamAccess.list);p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Indoor Conditions","Indoor Conditions","Explicit assignments retained for advanced/headless inspection.",GH_ParamAccess.list);
        p.AddGenericParameter("Systems","Systems","Zone-owned resolved EawBuildingSystems retained for advanced/headless inspection.",GH_ParamAccess.item);
        p.AddGenericParameter("Assignment Plan","Plan","Calculation-ready per-zone ownership map; may be connected directly to EPB Model when using this advanced/headless route.",GH_ParamAccess.item);
        p.AddTextParameter("Table","Table","Readable per-zone Use/System/Lighting table.",GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics","Diagnostics","Conflict/materialization diagnostics.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        try
        {
            var model=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");
            var bindings=EawDataAccess.ObjectList(da,1).Select(ZoneAssignmentComponentHelpers.Unwrap).OfType<EawZoneUseBinding>().ToArray();
            var indoor=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,2)) as EawUseContextDefinition;
            var systems=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,3)) as EawBuildingSystems??throw new ArgumentException("Default Systems is required.");
            var lighting=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,4)) as EawLightingDefinitionTemplate;
            var systemBindings=EawDataAccess.ObjectList(da,5).Select(ZoneAssignmentComponentHelpers.Unwrap).OfType<EawZoneSystemBinding>().ToArray();
            var overrides=EawDataAccess.ObjectList(da,6).Select(ZoneAssignmentComponentHelpers.Unwrap).OfType<EawZoneOverride>().ToArray();
            var r=ZoneAssignmentRuntime.Resolve(model,indoor,systems,lighting,overrides,bindings,systemBindings);
            da.SetDataList(0,r.IndoorConditions);da.SetData(1,new EawBuildingSystemsGoo(r.Systems));da.SetData(2,r.Plan);da.SetData(3,FormatTable(r.Plan));da.SetData(4,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Zone Assignments",r.Diagnostics)));
            if(!r.Ready) AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Zone Assignments is fail-closed. Inspect Diagnostics.");
        }
        catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}
    }
    private static string FormatTable(EawZoneAssignmentPlan plan)
    {
        var sb=new StringBuilder();sb.AppendLine("Zone | Storey | Group | Use | Heating | Cooling | Ventilation | Lighting");
        foreach(var r in plan.Rows) sb.AppendLine($"{r.ZoneName} | {r.StoreyIndex} | {r.SourceGroup} | {r.UseProfileId} | {r.Heating} | {r.Cooling} | {r.Ventilation} | {r.Lighting}");
        return sb.ToString().TrimEnd();
    }
}

public sealed class ZoneManagerComponent : GH_Component
{
    // The public surface is intentionally compact, but the serialized parameter
    // slots remain stable for existing .gh documents.  Advanced inputs are hidden
    // presentation-only; connected values are never removed or ignored.
    private bool _showAdvancedInputs = false;
    private int InputIndex(string name) => Params.Input
        .Select((p,i)=>(p,i))
        .FirstOrDefault(x => string.Equals(x.p.Name,name,StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(x.p.NickName,name,StringComparison.OrdinalIgnoreCase)).i;
    private void ApplyInputVisibility()
    {
        UiNormalization.SetInputVisible(this, InputIndex("Model"), true);
        UiNormalization.SetInputVisible(this, InputIndex("Solar Thermal"), true);
        UiNormalization.SetInputVisible(this, InputIndex("Photovoltaic"), true);
        UiNormalization.SetInputVisible(this, InputIndex("Preview View"), true);
        foreach (var name in new[]{"District Energy Networks","HEB Study","Installed Physical Equipment","Shared Monthly Equipment","Automatic Reference Topology"})
            UiNormalization.SetInputVisible(this, InputIndex(name), _showAdvancedInputs || Params.Input[InputIndex(name)].Sources.Count > 0);
    }
#if !GRASSHOPPER_STUBS
    protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
    {
        base.AppendAdditionalComponentMenuItems(menu);
        var item=new ToolStripMenuItem("Show advanced authoring inputs") { Checked=_showAdvancedInputs };
        item.Click+=(_,_)=>{_showAdvancedInputs=!_showAdvancedInputs;ApplyInputVisibility();ExpireSolution(true);};
        menu.Items.Add(item);
        var profiles=new ToolStripMenuItem("Building → Usage Profiles");
        profiles.Click+=(_,_)=>{SetMode("Functional");SetFunctionalWorkspace("Profiles");};
        menu.Items.Add(profiles);
    }
#endif
    // UI-only visibility rule; actual static system authoring and physical ownership are unchanged.
    // WP-23 R6: equipment-first Systems editor. These allow-lists only control visible
    // presentation; they never resolve a numerical default or change a calculation DTO.
    // All source-backed fields remain available in Advanced and in the full-text search.
    // HF2 overview: the dormant EN 15316-2 source passport must not fill
    // Advanced with 18/19 unrelated rows. Detailed inputs remain reachable
    // through the opt-in technical expander; no frozen contract is modified.
    internal static bool IsEn2OverviewFieldForUi(string key,string mode)
    {
        if(key.EndsWith("En2Mode",StringComparison.Ordinal))return true;
        if(mode=="OFF")return false;
        return key.EndsWith("En2Method",StringComparison.Ordinal)
        || key.EndsWith("En2DataBasis",StringComparison.Ordinal)
        || key.EndsWith("En2AuthorityReference",StringComparison.Ordinal)
        || key.EndsWith("En2Readiness",StringComparison.Ordinal);
    }


    // R7F1: UI only. These fields have no admission to the accepted Calculate path.
    internal static bool IsResearchOnlySystemParameterForUi(string key) =>
        key is not ("HeatingEmitterPower" or "CoolingEmitterPower") && (key==EquipmentActionKeys.GeneratorPlantOverview || key==EquipmentActionKeys.GeneratorAdmission || key.StartsWith(EquipmentActionKeys.GeneratorFamilyPrefix,StringComparison.Ordinal) ||
        key.StartsWith(EquipmentActionKeys.StorageFamilyPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.EmitterCircuitFamilyPrefix,StringComparison.Ordinal) ||
        key is "HeatingSupplyCurve" or "CoolingSupplyCurve" or "HeatingSupplyControl" or "HeatingPumpControl" or "CoolingSupplyControl" or "CoolingPumpControl" ||
        key is "CoolingFlowDesign" or "CoolingReturnDesign" or "CoolingDistributionLength" or "CoolingRiserLength" or "CoolingBranchLength" or
        "CoolingPipeInsulation" or "CoolingDistributionLocation" or "CoolingRiserLocation" or "CoolingExternalPipeAmbient" or "CoolingCondensationProtection" ||
        ((key.StartsWith("HeatingEmitter",StringComparison.Ordinal) || key.StartsWith("CoolingEmitter",StringComparison.Ordinal)) &&
          !key.EndsWith("Circuit",StringComparison.Ordinal) && !key.EndsWith("Setpoint",StringComparison.Ordinal)));

    internal static string CompactHeatingSourceValue(string key,string source)
    {
        // Preserve full diagnostic in Info; never manufacture static efficiency.
        if(key is not ("HeatingGeneratorEfficiency" or "HeatingHeatPumpF0"))return source;
        if(source.StartsWith("Generator §18",StringComparison.Ordinal))return "Pending nominal power / source";
        if(source.StartsWith("Construction year required",StringComparison.Ordinal))return "Pending construction year";
        var prefix=source.Split(" · ",StringSplitOptions.None)[0];
        return prefix;
    }

    // R7F4: existing draft objects must stay repairable even when the accepted service is disabled.
    internal static bool IsExistingDraftEquipmentForUi(string key) =>
        key.StartsWith(EquipmentActionKeys.EmitterRowPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.CircuitRowPrefix,StringComparison.Ordinal) ||
        key.StartsWith(EquipmentActionKeys.GeneratorRowPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.GeneratorTogglePrefix,StringComparison.Ordinal) ||
        key.StartsWith(EquipmentActionKeys.StorageRowPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.StorageTogglePrefix,StringComparison.Ordinal);

    internal static bool IsBasicSystemParameterForUi(string workspace,string key,string origin,
        string heatingEn2Mode,string coolingEn2Mode,string heatingC4Mode,string storageMode)
    {
        if (key.StartsWith("Static:",StringComparison.Ordinal) ||
            key.StartsWith("Stage",StringComparison.Ordinal)) return false;
        if (origin=="INACTIVE") return false;
        if(key==EquipmentActionKeys.EquipmentAdmission)return true;
        if(key.StartsWith(EquipmentActionKeys.BuildingPropertyLinkPrefix,StringComparison.Ordinal))return workspace is "Heating" or "DHW";
        if(key.StartsWith(EquipmentActionKeys.BuildingEquipmentEditorPrefix,StringComparison.Ordinal)||key.StartsWith(EquipmentActionKeys.BuildingPropertyEditorPrefix,StringComparison.Ordinal))return workspace=="Building";
        if(key.StartsWith(EquipmentActionKeys.ZoneServicePrefix,StringComparison.Ordinal)||key==EquipmentActionKeys.HeatingCurve)return true;
        if(key=="InstalledMonthlyEquipment")return false;
        // R7H2 uses one editable building-wide table, including native R7D/R7E
        // physical objects. No duplicates appear in the per-zone service editors.
        if(workspace=="Building")return false;
        // One calculation-scope row in Basic; keep detailed subsystem notices in Advanced / search.
        if(key is EquipmentActionKeys.GeneratorAdmission or EquipmentActionKeys.StorageAdmission or EquipmentActionKeys.EmitterCircuitAdmission)return false;
        // Standard UI owns one rated emitter power. Keep experimental Add
        // emitter/circuit actions in Advanced instead of offering duplicate
        // thermal-capacity authoring in Basic.
        if(key is EquipmentActionKeys.AddEmitter or EquipmentActionKeys.AddCircuit)return false;
        if(key.StartsWith(EquipmentActionKeys.EmitterCircuitFamilyPrefix,StringComparison.Ordinal))return workspace is "Heating" or "Cooling";
        if(workspace is "Heating" or "Cooling" or "DHW" &&
            (key==EquipmentActionKeys.StorageOverview || key.StartsWith(EquipmentActionKeys.StoragePlantPrefix,StringComparison.Ordinal) ||
             key.StartsWith(EquipmentActionKeys.StorageTogglePrefix,StringComparison.Ordinal) ||
             key.StartsWith(EquipmentActionKeys.StorageRowPrefix,StringComparison.Ordinal)))
            return !key.Contains(":Advanced",StringComparison.Ordinal);
        if(workspace is "Heating" or "Cooling" or "DHW" &&
           (key==EquipmentActionKeys.GeneratorPlantOverview || key.StartsWith(EquipmentActionKeys.GeneratorPlantPrefix,StringComparison.Ordinal) ||
            key.StartsWith(EquipmentActionKeys.GeneratorTogglePrefix,StringComparison.Ordinal) ||
            key.StartsWith(EquipmentActionKeys.GeneratorRowPrefix,StringComparison.Ordinal)))
            return key.EndsWith(":AdvancedDelete",StringComparison.Ordinal) ||
                   (!key.StartsWith(EquipmentActionKeys.GeneratorPlantAdvancedPrefix,StringComparison.Ordinal) && !key.Contains("Advanced",StringComparison.Ordinal));
        return workspace switch
        {
            "Heating" => key switch
            {
                "HeatingPreset" or "HeatingEmission" or "HeatingDistribution"
                    or "HeatingEmitterSubtype" or "HeatingEmitterPower" or "HeatingEmitterReference"
                    or "HeatingEmitterExponent" or "HeatingEmitterConvective" or "HeatingEmitterCircuit"
                    or "HeatingEmitterSensor" or "HeatingEmitterControl" or "HeatingEmitterActuator"
                    or "HeatingEmitterSetpoint" or "HeatingEmitterPBand" or "HeatingEmitterIntegralMinutes" or "HeatingEmitterHysteresis"
                    or "HeatingFlowDesign" or "HeatingReturnDesign" or "HeatingPipeInsulation" or "HeatingBranchInsulation" or "HeatingFittingsInsulated"
                    or "HeatingDistributionLength" or "HeatingDistributionLocation"
                    or "HeatingSupplyControl" or "HeatingPumpControl" or "HeatingSupplyCurve"
                    or "HeatingBoilerSourceMetadata" or "HeatingGeneratorMaxAvailable" or "HeatingGeneratorEfficiency"
                    or "HeatingHeatPumpF0" or "HeatingStorageVolume" or "HeatingStorageHourlyMode"
                    or EquipmentActionKeys.GeneratorPlantOverview => true,
                "HeatingEn2Mode" => heatingEn2Mode!="OFF",
                "HeatingC4Mode" => heatingC4Mode!="OFF",
                "HeatingStorageUa" or "HeatingStorageTarget" => storageMode!="OFF",
                _ => false
            },
            "Cooling" => key is "CoolingPreset" or "CoolingEmission" or "CoolingDistribution"
                or "CoolingEmitterSubtype" or "CoolingEmitterPower" or "CoolingEmitterReference"
                or "CoolingEmitterExponent" or "CoolingEmitterConvective" or "CoolingEmitterCircuit"
                or "CoolingEmitterSensor" or "CoolingEmitterControl" or "CoolingEmitterActuator"
                or "CoolingEmitterSetpoint" or "CoolingEmitterPBand" or "CoolingEmitterIntegralMinutes" or "CoolingEmitterHysteresis" or "CoolingEquipment" or "CoolingGenerationEer" or EquipmentActionKeys.GeneratorPlantOverview
                or "CoolingFlowDesign" or "CoolingReturnDesign" or "CoolingSupplyControl" or "CoolingSupplyCurve"
                or "CoolingDistributionLength" or "CoolingPipeInsulation" or "CoolingDistributionLocation"
                or "CoolingPumpControl" or "CoolingCondensationProtection"
                || key=="CoolingEn2Mode" && coolingEn2Mode!="OFF",
            "DHW" => key is "Ref15b3Hf2Dhw" or EquipmentActionKeys.GeneratorPlantOverview or "DhwMode" or "DhwFitting" or "DhwStorageType"
                or "DhwStorageVolume" or "DhwCirculation" or "DhwInsulation"
                or "DhwDistributionLength" or "DhwStorageLocation",
            "Ventilation" => key is "VentPreset" or "VentAirflow" or "VentRecovery"
                or "VentFans" or "VentBypass" or "VentTreatment",
            "Lighting" => key is "LightingMethod" or "LightingLuminaire" or "LightingLamp"
                or "LightingPower" or "LightingOccupancy" or "LightingConstant"
                or "LightingDimming" or "LightingEmergency",
            _ => false
        };
    }

    internal static bool IsAdvancedSystemParameterForUi(string key,string status,string heatingEn2Mode,string coolingEn2Mode,string heatingC4Mode)
    {
        if(key is "HeatingEn2Mode" or "CoolingEn2Mode" or "HeatingC4Mode") return false;
        if(key.StartsWith("HeatingEn2",StringComparison.Ordinal)) return heatingEn2Mode=="OFF";
        if(key.StartsWith("CoolingEn2",StringComparison.Ordinal)) return coolingEn2Mode=="OFF";
        if(key.StartsWith("HeatingC4",StringComparison.Ordinal)) return heatingC4Mode!="ON_OFF";
        if(status=="OVERRIDE") return false;
        return key.StartsWith("Static:",StringComparison.Ordinal)||key.StartsWith("Stage",StringComparison.Ordinal)||status=="INACTIVE";
    }
    private const string DefaultSetName = "Default";
    private const string DefaultFunctionalProfile = "HOTEL";
    private const string DefaultHeating = "DISTRICT_HEATING";
    private const string DefaultCooling = "AIR_COOLED_ROOM_COMPRESSION";
    private const string DefaultVentilation = "NATURAL";
    private const string DefaultDhwUi = "SAME_AS_HEATING";
    private const string DefaultDhwCanonical = "SHARED_HEATING_GENERATOR";
    private static readonly string[] CanonicalProfileSections =
    {
        "GENERAL & PROVENANCE",
        "REFERENCE ROOM & GEOMETRY",
        "REFERENCE BUILDING PHYSICS",
        "INDOOR CLIMATE & COMFORT",
        "OCCUPANCY & CALENDAR",
        "EQUIPMENT & INTERNAL GAINS",
        "LIGHTING & DAYLIGHT",
        "VENTILATION & IAQ",
        "DHW & WATER",
        "SCHEDULES",
        "DERIVED REFERENCE ENERGY",
        "HEATING",
        "COOLING"
    };

    private sealed class ManagedFunctionalSetState
    {
        public string Name { get; set; } = "SET";
        public string ProviderId { get; set; } = "AT2025";
        public string ProfileId { get; set; } = DefaultFunctionalProfile;
        public string ScenarioId { get; set; } = string.Empty;
        public UsageProfileOverrides ProfileOverrides { get; set; } = new();
        public Sia2024CanonicalOverrides SiaOverrides { get; set; } = new();
        public HashSet<string> ZoneIds { get; } = new(StringComparer.Ordinal);
        public bool IsDefault => string.Equals(Name,DefaultSetName,StringComparison.Ordinal);
    }
    private sealed record FunctionalProfileParameterRow(
        string Section,
        string Key,
        string Label,
        double? EffectiveValue,
        double? DefaultValue,
        string Unit,
        bool Editable,
        bool Overridden,
        string Status,
        string? DisabledReason = null,
        string? TextValue = null,
        string Role = "ACTIVE PROFILE");

    private sealed record FunctionalProfileScheduleRow(
        string Section,
        string Key,
        string Label,
        IReadOnlyList<double>? EffectiveValues,
        IReadOnlyList<double>? SourceValues,
        int RequiredCount,
        bool Editable,
        bool Overridden,
        string Status,
        string? DisabledReason = null,
        string Role = "ACTIVE PROFILE");

    private sealed class ManagedBuildingMixEntry
    {
        public string ProviderId { get; set; } = "AT2025";
        public string ProfileId { get; set; } = DefaultFunctionalProfile;
        public string ScenarioId { get; set; } = string.Empty;
        public double FloorAreaPercent { get; set; } = 100d;
        public string Signature => $"{ProviderId}|{ProfileId}|{ScenarioId}";
    }

    private sealed class ManagedProjectProfileState
    {
        public string Name { get; set; } = "Project Profile";
        public string BaseProviderId { get; set; } = "AT2025";
        public string BaseProfileId { get; set; } = DefaultFunctionalProfile;
        public string BaseScenarioId { get; set; } = string.Empty;
        public UsageProfileOverrides Overrides { get; set; } = new();
        public Sia2024CanonicalOverrides SiaOverrides { get; set; } = new();
    }

    private sealed class ManagedSystemSetState
    {
        public string Name { get; set; } = "SYSTEM SET";
        public string StableId { get; set; } = SystemSetIdentityFacade.CreateProjectId();
        public int Priority { get; set; } = 10;
        [global::System.Text.Json.Serialization.JsonPropertyName("Stage5EDeviceInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5EDeviceInventory")] public string? PhysicalDeviceInventoryJson { get; set; }
        [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R6PumpInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R6PumpInventory")] public string? PhysicalPumpInventoryJson { get; set; }
        [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R8HydraulicInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R8HydraulicInventory")] public string? HydraulicInventoryJson { get; set; }
        [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R9PumpRoutingInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R9PumpRoutingInventory")] public string? PumpRoutingInventoryJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("StageHNativeAhuInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageHNativeAhuInventory")] public string? NativeAhuInventoryJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("R7H6StaticEnvironmentJson"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6StaticEnvironmentJson")] public string? StaticEnvironmentalEquipmentJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("R7H6StaticHydronicJson"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6StaticHydronicJson")] public string? StaticHydronicEquipmentJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("R7H6ProfileSourcesJson"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6ProfileSourcesJson")] public string? PhysicalProfileSourcesJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("StageINativeCo2ZoneInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageINativeCo2ZoneInventory")] public string? NativeCo2ZoneInventoryJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("StageJNativeNetworkInventory"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageJNativeNetworkInventory")] public string? NativeAirNetworkInventoryJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("Stage5EHeatBasisPolicy"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5EHeatBasisPolicy")] public string PhysicalHeatBasisPolicy { get; set; } = "AUDIT_ONLY";
        public string Heating { get; set; } = "INHERIT";
        public string Cooling { get; set; } = "INHERIT";
        public string Ventilation { get; set; } = "INHERIT";
        public string Dhw { get; set; } = "INHERIT";
        // Repair10: independent project DHW service inputs. Empty/null inherits the
        // H5056 source row; they are not stand-alone fictitious calculated values.
        public string DhwMode { get; set; } = "INHERIT";
        [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b3Hf2DirectDhw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b3Hf2DirectDhw")] public string? DirectDhwInventoryJson {get;set;}
        [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf1fSharedCooling"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf1fSharedCooling")] public string? SharedCoolingInventoryJson {get;set;}
        public string? HourlyAhuSections {get;set;}
        public bool? DhwCirculation { get; set; }
        public string DhwFitting { get; set; } = "TEMPLATE";
        public string DhwAccounting { get; set; } = "TEMPLATE";
        public string DhwDistributionLocation { get; set; } = "TEMPLATE";
        public string DhwInsulation { get; set; } = "TEMPLATE";
        public double? DhwDistributionLength { get; set; }
        public double? DhwRiserLength { get; set; }
        public double? DhwBranchLength { get; set; }
        public double? DhwCirculationDistributionLength { get; set; }
        public double? DhwCirculationRiserLength { get; set; }
        public string DhwBranchMaterial { get; set; } = "TEMPLATE";
        public string DhwStorageType { get; set; } = "TEMPLATE";
        public double? DhwStorageVolume { get; set; }
        public string DhwStorageLocation { get; set; } = "TEMPLATE";
        public bool? DhwConnectionsInsulated { get; set; }

        // A project System Set may explicitly override the H5059 lighting provider for its assigned zones.
        // INHERIT delegates to the pre-existing AT2025 lighting definition; no implicit override.
        public string LightingMethod { get; set; } = "INHERIT";
        public string LightingLuminaire { get; set; } = "RasterPrismatic";
        public string LightingLamp { get; set; } = "LedUnspecified";
        public string LightingOccupancy { get; set; } = "ManualOnOff";
        public string LightingConstant { get; set; } = "NonDimmable";
        // Separate physical Yes/No capability, not the H5059 constant-light factor.
        public bool LightingDimmingAvailable { get; set; } = false;
        // Optional source-calibrated ISO 52016-3 Eq.(2)/(4) model and luminaire curve.
        public string LightingDeskModelJson { get; set; } = string.Empty;
        public bool LightingEmergency { get; set; }
        public double? LightingPower { get; set; }

        // Project-owned physical composition overrides. TEMPLATE means the immutable Stage-D preset owns that layer.
        public string HeatingEmission { get; set; } = "TEMPLATE";
        public string HeatingDistribution { get; set; } = "TEMPLATE";
        public string HeatingControl { get; set; } = "TEMPLATE";
        public string HeatingAccounting { get; set; } = "TEMPLATE";
        public string HeatingPipeInsulation { get; set; } = "TEMPLATE";
        public string HeatingBranchInsulation { get; set; } = "TEMPLATE";
        public bool? HeatingFittingsInsulated { get; set; }
        public double? HeatingGeneratorEfficiency { get; set; }
        public double? HeatingGeneratorNominal { get; set; }
        public double? SharedHourlyHeatingNominal { get; set; }
        public string? SharedHeatingInstallation { get; set; }
        public Dictionary<string,double> SharedHourlyHeatingWeights { get; set; } = new(StringComparer.Ordinal);
        public double? HeatingGeneratorMaxAvailable { get; set; }
        public double? HeatingHeatPumpF0 { get; set; }
        // R7C opt-in plant authored once per System Set, shared by H/C/DHW tabs.
        // Not projected into the accepted R7B hourly or H505x routes.
        public string GenerationPlantUiJson { get; set; } = string.Empty;
        public double? HeatingStorageVolume { get; set; }
        public string HeatingStorageHourlyMode { get; set; } = "OFF";
        // Stable physical device identity, persisted per System Set, never synthesized in Calculate.
        public string HeatingStoragePhysicalId { get; set; } = StorageIdentity.CreateNew();
        public double? HeatingStorageDensity { get; set; }
        public double? HeatingStorageHeatCapacity { get; set; }
        public double? HeatingStorageUa { get; set; }
        public double? HeatingStorageAmbient { get; set; }
        public double? HeatingStorageMinimum { get; set; }
        public double? HeatingStorageMaximum { get; set; }
        public double? HeatingStorageInitial { get; set; }
        public double? HeatingStorageTarget { get; set; }
        public double? HeatingStorageSource { get; set; }
        public double? HeatingStorageChargePower { get; set; }
        public double? HeatingStorageDischargePower { get; set; }
        public double? HeatingStorageHxUa { get; set; }
        public double? HeatingStorageHxHotCapacity { get; set; }
        public double? HeatingStorageHxColdCapacity { get; set; }
        // Repair9.4: physically separate potable inner tank; no implicit DHW defaults.
        public double? HeatingDhwInnerVolume { get; set; }
        public double? HeatingDhwInnerDensity { get; set; }
        public double? HeatingDhwInnerCp { get; set; }
        public double? HeatingDhwInnerWallUa { get; set; }
        public double? HeatingDhwInnerInitial { get; set; }
        public double? HeatingDhwColdInlet { get; set; }
        public double? HeatingDhwServiceOutlet { get; set; }
        public string? HeatingDhwAuthored24hLitres { get; set; }

        // Repair8: optional frozen hourly circuit and physical pipe lengths.
        public double? HeatingDistributionLength { get; set; }
        public double? HeatingRiserLength { get; set; }
        public double? HeatingBranchLength { get; set; }
        public double? HeatingCurveIndoor { get; set; }
        public double? HeatingCurveOutdoorDesign { get; set; }
        public double? HeatingCurveLimit { get; set; }
        public double? HeatingExternalPipeAmbient { get; set; }
        // Stage 3A: all C.4 passport fields stay nullable and independent of H5056.
        public EawEn15316Part2EmissionAuthoring HeatingEn2 { get; set; } = new();
        public EawEn15316Part2EmissionAuthoring CoolingEn2 { get; set; } = new();
        public string HeatingC4Mode { get; set; } = "OFF";
        public double? HeatingC4NominalPower { get; set; }
        public double? HeatingC4MeanDelta { get; set; }
        public double? HeatingC4WaterDelta { get; set; }
        public double? HeatingC4Exponent { get; set; }
        public double? HeatingC4VolumetricHeatCapacity { get; set; }
        public double? HeatingC4MaximumFlow { get; set; }
        public double? HeatingC4DutyFraction { get; set; }
        public string HeatingC4Hydraulics { get; set; } = "UNDECLARED";
        public string HeatingC4PowerScope { get; set; } = "UNDECLARED";
        public string? HeatingC4Branches { get; set; }
        public string HeatingC4StorageOutlet { get; set; } = "UNDECLARED";
        public string HeatingC4DistributionPlacement { get; set; } = "UNDECLARED";
        public double? HeatingFlowDesign { get; set; }
        public double? HeatingReturnDesign { get; set; }
        public string HeatingDistributionLocation { get; set; } = "TEMPLATE";
        public string HeatingRiserLocation { get; set; } = "TEMPLATE";
        public string CoolingEmission { get; set; } = "TEMPLATE";
        public string CoolingDistribution { get; set; } = "TEMPLATE";
        // WP23 R7B: symmetric distribution table authoring. Existing Heating
        // H5056/hourly fields stay in their accepted source contract. New Cooling
        // fields and control selections are NOT projected into the physical
        // solver until qualified type-specific coupling exists.
        public double? CoolingFlowDesign { get; set; }
        public double? CoolingReturnDesign { get; set; }
        public double? CoolingDistributionLength { get; set; }
        public double? CoolingRiserLength { get; set; }
        public double? CoolingBranchLength { get; set; }
        public double? CoolingExternalPipeAmbient { get; set; }
        public string CoolingPipeInsulation { get; set; } = "UNDECLARED";
        public string CoolingDistributionLocation { get; set; } = "UNDECLARED";
        public string CoolingRiserLocation { get; set; } = "UNDECLARED";
        public string HeatingSupplyCurveJson { get; set; } = string.Empty;
        public string CoolingSupplyCurveJson { get; set; } = string.Empty;
        public string HeatingSupplyControl { get; set; } = "SOURCE_DEFINED";
        public string CoolingSupplyControl { get; set; } = "SOURCE_DEFINED";
        public string HeatingPumpControl { get; set; } = "SOURCE_DEFINED";
        public string CoolingPumpControl { get; set; } = "SOURCE_DEFINED";
        public string CoolingCondensationProtection { get; set; } = "AUTO_REQUIRED";
        // WP23 R7A: UI-authored emitter characteristic. This is intentionally not
        // interpreted as an accepted physical hourly source until a typed solver
        // connection is explicitly qualified. Exactly ONE power value + unit.
        public string HeatingEmitterSubtype { get; set; } = "AUTO";
        public string CoolingEmitterSubtype { get; set; } = "AUTO";
        public double? HeatingEmitterPower { get; set; }
        public double? CoolingEmitterPower { get; set; }
        public string HeatingEmitterPowerUnit { get; set; } = "W";
        public string CoolingEmitterPowerUnit { get; set; } = "W";
        public string HeatingEmitterReference { get; set; } = "AUTO";
        public string CoolingEmitterReference { get; set; } = "AUTO";
        public double? HeatingEmitterExponent { get; set; }
        public double? CoolingEmitterExponent { get; set; }
        public double? HeatingEmitterConvective { get; set; }
        public double? CoolingEmitterConvective { get; set; }
        public string HeatingEmitterSensor { get; set; } = "AIR";
        public string CoolingEmitterSensor { get; set; } = "OPERATIVE";
        public string HeatingEmitterControl { get; set; } = "P";
        public string CoolingEmitterControl { get; set; } = "PI";
        public string HeatingEmitterActuator { get; set; } = "AUTO";
        public string CoolingEmitterActuator { get; set; } = "AUTO";
        public double? HeatingEmitterPBand { get; set; }
        public double? CoolingEmitterPBand { get; set; }
        public double? HeatingEmitterIntegralMinutes { get; set; }
        public double? CoolingEmitterIntegralMinutes { get; set; }
        public double? HeatingEmitterHysteresis { get; set; }
        public double? CoolingEmitterHysteresis { get; set; }
        // Ventilation physical authoring. Functional-owned hygienic ACH, schedules, n50 and zone volume are intentionally not stored here.
        public string VentAirflowMode { get; set; } = "AUTOMATIC";
        public double? VentDesignAirflow { get; set; }
        public double VentMechanicalCoverage { get; set; } = 1.0;
        public string VentHeatRecoveryMode { get; set; } = "TEMPLATE";
        public double? VentHeatRecoveryTemperatureEfficiency { get; set; }
        public double? VentHeatRecoveryMoistureEfficiency { get; set; }
        public double? VentHeatRecoveryDuctCorrection { get; set; }
        public string VentFanDefinitionMode { get; set; } = "NORMATIVE_SFP";
        public double? VentSupplySfp { get; set; }
        public double? VentExtractSfp { get; set; }
        public double? VentSupplyPressureRise { get; set; }
        public double? VentExtractPressureRise { get; set; }
        public double? VentSupplyFanEfficiency { get; set; }
        public double? VentExtractFanEfficiency { get; set; }
        public bool? VentSummerBypass { get; set; }
        public bool? VentNightAvailable { get; set; }
        public double VentGroundHeatExchangerHeating { get; set; }
        public double VentGroundHeatExchangerCooling { get; set; }
        public string VentAirTreatmentMode { get; set; } = "TEMPLATE";
        public double? VentHeatingSupplyTemperatureLimit { get; set; }
        public double? VentCoolingSupplyTemperatureLimit { get; set; }
        public H5057SystemKind? VentSystemKind { get; set; }
        public EawCoolingPhysicalEquipment? CoolingEquipment { get; set; }
        public H5057HumidifierDefinition? VentHumidifier { get; set; }
        public H5057AirHeatingDefinition? VentAirHeating { get; set; }
        public HashSet<string> ZoneIds { get; private set; } = new(StringComparer.Ordinal);
        public bool IsDefault => string.Equals(Name,DefaultSetName,StringComparison.Ordinal);
        internal ManagedSystemSetState CopyEquipmentDraft()
        {
            var copy=(ManagedSystemSetState)MemberwiseClone();
            copy.ZoneIds=new HashSet<string>(ZoneIds,StringComparer.Ordinal);
            copy.SharedHourlyHeatingWeights=new Dictionary<string,double>(SharedHourlyHeatingWeights,StringComparer.Ordinal);
            return copy;
        }
    }

    // One read-only, canonical UI projection. Does not duplicate or own the numerical payload.
    internal sealed record SystemParameterRow(string Key,string Label,string Template,string Effective,string Status,bool HasOverride) { public PropertyValue? Property {get;init;} }

    private readonly List<ManagedFunctionalSetState> _sets=new();
    private readonly List<ManagedProjectProfileState> _projectProfiles=new();
    private readonly List<ManagedSystemSetState> _systemSets=new();
    private string? _activeSetName=null;
    private string? _activeSystemSetName=null;
    private string _managerMode="Functional";
    private string _functionalWorkspace="Assignments";
    private string _systemsWorkspace="Assignments";
    // Stage 6E.4: internal Zone Manager JSON authoring, persisted in the .gh file.
    // It is validated before snapshot freeze, and is independent of all dynamic meter receipts.
    private string _districtNetworkAuthoringJson="";
    // R7F2: shared circuit inventory and per-System-Set terminal templates. No Calculate admission.
    private string _multiEmitterUiJson="";
    // R7H2: ONE project-wide generation registry. The legacy System Set JSON is
    // read exactly once for migration and then cleared; never dual-author it.
    private BuildingGenerationRegistry _generationRegistry = BuildingGenerationRegistry.Empty;
    private string? _selectedGenerationPlantId;
    private bool _createGenerationPlant;
    private string? _generationMigrationHold;
    internal IReadOnlyList<BuildingPlantGroup> BuildingPlantGroups => _generationRegistry.Groups;
    internal string? SelectedBuildingPlantId => _selectedGenerationPlantId;
    internal void SelectBuildingPlant(string id)
    {
        if (!_generationRegistry.Groups.Any(g => g.Id == id))
            throw new InvalidOperationException("EAW-R7H2-PLANT: unknown building plant " + id);
        _selectedGenerationPlantId=id;_createGenerationPlant=false;RefreshEditorViewOnly();
    }
    internal void BeginBuildingPlant()
    {
        _selectedGenerationPlantId=null;_createGenerationPlant=true;RefreshEditorViewOnly();
    }
    internal void MigrateLegacyBuildingPlants()
    {
        // Preserve the original GH legacy fields if migration detects a conflict.
        // A conflicting generator must never be silently overwritten or deleted.
        try
        {
            var migrated=BuildingGenerationRegistry.Migrate(_systemSets.Select(s=>(s.StableId,s.GenerationPlantUiJson)));
            _generationRegistry=migrated;
            foreach(var set in _systemSets) set.GenerationPlantUiJson=string.Empty;
            _selectedGenerationPlantId=migrated.Groups.FirstOrDefault()?.Id;
            _createGenerationPlant=false;
            _generationMigrationHold=null;
        }
        catch(InvalidOperationException ex)
        {
            _generationRegistry=BuildingGenerationRegistry.Empty;
            _selectedGenerationPlantId=null;
            _generationMigrationHold=ex.Message;
            // Legacy JSON is deliberately retained for non-destructive save/recovery.
        }
    }
    internal void LoadBuildingPlants(string? json)
    {
        // Versioned project registry is authoritative. Old per-Set fields in a
        // newer document are compatibility remnants, never a second source.
        _generationRegistry=BuildingGenerationRegistry.Read(json);
        _generationMigrationHold=null;
        foreach(var set in _systemSets) set.GenerationPlantUiJson=string.Empty;
        _selectedGenerationPlantId=_generationRegistry.Groups.FirstOrDefault()?.Id;
        _createGenerationPlant=false;
    }
    private string _acceptedOnlyFingerprint="";
    // Legacy R7G checkbox is intentionally removed. The unified hourly
    // capacity rule is always active; old GH documents are read compatibly.
    private OrdinaryTerminals.AirAllocation[] _ref14c4AirAllocations=[];
    private void WriteTerminalAllocations(GH_IWriter writer)
    {if(_ref14c4AirAllocations.Length>0)writer.SetString("REF14C4AirAllocations",JsonSerializer.Serialize(_ref14c4AirAllocations));}
    private void ReadTerminalAllocations(GH_IReader reader)
    {
        var a=reader.ItemExists("REF14C4AirAllocations")?JsonSerializer.Deserialize<OrdinaryTerminals.AirAllocation[]>(reader.GetString("REF14C4AirAllocations"))??throw new InvalidOperationException("Missing terminal allocations."):Array.Empty<OrdinaryTerminals.AirAllocation>();
        if(a.Any(x=>x is null||string.IsNullOrWhiteSpace(x.OwnerKey)||!double.IsFinite(x.DesignM3h)||x.DesignM3h<=0||x.FlowM3h is null||x.FlowM3h.Count<2||x.FlowM3h.Any(y=>string.IsNullOrWhiteSpace(y.Key)||!double.IsFinite(y.Value)||y.Value<=0))||a.Select(x=>x.OwnerKey).Distinct().Count()!=a.Length||a.SelectMany(x=>x.FlowM3h.Keys).Distinct().Count()!=a.Sum(x=>x.FlowM3h.Count))throw new InvalidOperationException("Invalid terminal allocation records.");
        _ref14c4AirAllocations=a;
    }
    internal void SetZoneTerminalFlow(string zone,double? flow)
    {
        if(flow is null){_ref14c4AirAllocations=_ref14c4AirAllocations.Where(a=>!a.FlowM3h.ContainsKey(zone)).ToArray();RefreshSelection();return;}
        if(_plan is null||_model is null||!OrdinaryTerminals.Eligible(_plan))throw new InvalidOperationException("Ordinary hourly mechanical airflow owner required.");
        var g=OrdinaryTerminals.Groups(_plan.Systems!).SingleOrDefault(x=>x.Zones.Contains(zone))??throw new InvalidOperationException("No unambiguous mechanical terminal owner.");
        var a=OrdinaryTerminals.Edit(g,_model,_ref14c4AirAllocations.SingleOrDefault(x=>x.OwnerKey==g.Key),zone,flow.Value);
        var next=_ref14c4AirAllocations.Where(x=>x.OwnerKey!=g.Key).Append(a).OrderBy(x=>x.OwnerKey,StringComparer.Ordinal).ToArray();
        _=OrdinaryTerminals.Resolve(_plan.Systems!,_model,next);_ref14c4AirAllocations=next;RefreshSelection();
    }
    private (ManagedSystemSetState State,EawCoolingSystemData Data)? CoolingOwner(string zone)
    {
        if(_plan is null||!OrdinaryTerminals.Eligible(_plan))return null;
        var all=_plan.Systems!.Cooling.Where(c=>!c.IsPlaceholder&&c.Data is not null).Select(c=>c.Data!).ToArray();
        var matches=all.Where(c=>c.ZoneIds.Any(z=>z.Value==zone)).ToArray();if(matches.Length!=1)return null;
        var data=matches[0];if(data.CoreDefinition.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly||data.CoreDefinition.StaticCoolingSystem==H5058StaticCoolingSystemKind.None)return null;
        ManagedSystemSetState? Owner(EawZoneAssignmentRow r)=>r.CoolingSource=="Building Default"?_systemSets.Single(x=>x.IsDefault):_systemSets.SingleOrDefault(x=>r.CoolingSource==$"System Set '{x.Name}' (priority {x.Priority})");
        var state=Owner(_plan.Rows.Single(r=>r.ZoneId==zone));
        if(state is null||state.Cooling is "INHERIT" or "NOT_INSTALLED"||state.CoolingEquipment?.RltOnlyBranch is not null)return null;
        var scope=_plan.Rows.Where(r=>ReferenceEquals(Owner(r),state)).Select(r=>r.ZoneId).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(!scope.SequenceEqual(data.ZoneIds.Select(z=>z.Value).OrderBy(x=>x,StringComparer.Ordinal))||scope.Any(id=>all.Count(c=>c.ZoneIds.Any(z=>z.Value==id))!=1))return null;
        return (state,data);
    }
    internal string[] CoolingOptions(string zone)
    {
        if(CoolingOwner(zone) is not {} owner)return [];
        return PhysicalSystemUiCatalog.EmissionOptions("Cooling",owner.State.Cooling).Where(o=>o.Enabled&&o.Id is "TEMPLATE" or "DIRECT_EXPANSION" or "ROOM_UNIT" or "FAN_COIL" or "COOLING_CEILING" or "ACTIVATED_SLAB" or "INDUCTION").Select(o=>o.Id).ToArray();
    }
    internal void SetCoolingTerminal(string zone,string token)
    {
        if(CoolingOwner(zone) is not {} owner||!CoolingOptions(zone).Contains(token,StringComparer.Ordinal))throw new InvalidOperationException("No admitted static cooling terminal edit for this owner.");
        // Existing H5058 System Set payload remains authoritative; never create a second emitter.
        owner.State.CoolingEmission=token;RefreshSelection();
    }
    private sealed record ZoneCapacity(string ZoneId,string Service,double? Watts);
    private ZoneCapacity[] _ref14c3ZoneCapacity=Array.Empty<ZoneCapacity>();
    private static bool CapacityRoute(EawZoneAssignmentPlan? p)=>p is not null&&!ZoneServiceAuthoring.HasPlant(p)&&p.EquipmentAdmissionSnapshot?.HasDraft!=true&&p.HebStudy is null&&p.InstalledCatalogInputs is null;
    private void WriteZoneCapacityOverrides(GH_IWriter writer)
    {
        if(_ref14c3ZoneCapacity.Length>0)writer.SetString("REF14C3ZoneCapacityOverrides",JsonSerializer.Serialize(_ref14c3ZoneCapacity));
    }
    private void ReadZoneCapacityOverrides(GH_IReader reader)
    {
        var rows=reader.ItemExists("REF14C3ZoneCapacityOverrides")?JsonSerializer.Deserialize<ZoneCapacity[]>(reader.GetString("REF14C3ZoneCapacityOverrides"))??throw new InvalidOperationException("Missing zone capacity records."):Array.Empty<ZoneCapacity>();
        if(rows.Any(x=>x is null||string.IsNullOrWhiteSpace(x.ZoneId)||x.Service is not ("Heating" or "Cooling")||x.Watts is {} w&&(!double.IsFinite(w)||w<0||w>1e9))||rows.Select(x=>(x.ZoneId,x.Service)).Distinct().Count()!=rows.Length)throw new InvalidOperationException("Invalid or duplicated zone capacity records.");
        _ref14c3ZoneCapacity=rows;
    }
    internal void SetZoneCapacityOverride(string zone,string service,string mode,double? watts)
    {
        if(service is not ("Heating" or "Cooling")||mode is not ("Inherit" or "Unlimited" or "Rated")||mode=="Rated"&&(watts is not {} w||!double.IsFinite(w)||w<0||w>1e9)||mode!="Rated"&&watts is not null)throw new ArgumentException("Invalid zone rated capacity.");
        if(_plan is null||!_plan.ZoneHvacLimits.TryGetValue(zone,out var limit))throw new ArgumentException("Unknown resolved zone.");
        if(mode!="Inherit"&&(!CapacityRoute(_plan)||(service=="Heating"?limit.HeatingInstalled:limit.CoolingInstalled)!=true))throw new InvalidOperationException("Local rated capacity requires an installed service in the accepted ordinary hourly route, without a competing plant contract.");
        var rows=_ref14c3ZoneCapacity.Where(x=>x.ZoneId!=zone||x.Service!=service);
        if(mode!="Inherit")rows=rows.Append(new ZoneCapacity(zone,service,watts));
        var candidate=rows.OrderBy(x=>x.ZoneId,StringComparer.Ordinal).ThenBy(x=>x.Service,StringComparer.Ordinal).ToArray();
        if(candidate.SequenceEqual(_ref14c3ZoneCapacity))return;
#if !GRASSHOPPER_STUBS
        RecordUndoEvent("Edit zone rated capacity");
#endif
        _ref14c3ZoneCapacity=candidate;
        RefreshSelection();
    }
    internal sealed record EmitterRow(string ZoneId,string ZoneName,string Emitter,string Capacity,string SpecificCapacity,bool CanEditCapacity,bool CanEditEmitter);
    internal IReadOnlyList<EmitterRow> EmitterRows(string service,string? onlyZone=null)
    {
        if(service is not ("Heating" or "Cooling"))throw new ArgumentException("Unknown emitter service.");
        if(_plan is not {IsPlaceholder:false} p)return Array.Empty<EmitterRow>();
        return p.Rows.Where(z=>onlyZone is null||z.ZoneId==onlyZone).Select(z=>{
            var limit=p.ZoneHvacLimits.GetValueOrDefault(z.ZoneId);
            var installed=service=="Heating"?limit?.HeatingInstalled:limit?.CoolingInstalled;
            var watts=service=="Heating"?limit?.HeatingEmitterCapWatts:limit?.CoolingEmitterCapWatts;
            var ordinary=CapacityRoute(p);
            var local=_ref14c3ZoneCapacity.Any(x=>x.ZoneId==z.ZoneId&&x.Service==service);
            var owner=ResolvedSystemState(z.ZoneId,service);
            var source=service=="Heating"?z.HeatingSource:z.CoolingSource;
            bool named=owner is not null&&(source=="Building Default"&&owner.IsDefault||source==$"System Set '{owner.Name}' (priority {owner.Priority})");
            var definitions=p.Systems?.Heating.Where(h=>h.Data is not null).SelectMany(h=>h.Data!.CoreDefinitions).Where(d=>d.ZoneId.Value==z.ZoneId).ToArray()??Array.Empty<H5056HeatingDhwDefinition>();
            var cooling=p.Systems?.Cooling.Where(c=>c.Data?.ZoneIds.Any(id=>id.Value==z.ZoneId)==true).Select(c=>c.Data!).ToArray()??Array.Empty<EawCoolingSystemData>();
            string emitter="Unresolved";
            if(service=="Heating"){
                H5056EmitterType? resolved=null;
                try{resolved=ZoneServiceAuthoring.Emission(p,z.ZoneId)?.EmitterType??(definitions.Length==1?H5056ResolvedHeatingEquipment.Emission(definitions[0]).EmitterType:(H5056EmitterType?)null);}catch(InvalidOperationException){/* unresolved source: inspection remains safe */}
                if(resolved is {} kind)emitter=kind switch{H5056EmitterType.RadiatorOrIndividualHeater=>ordinary&&named?PhysicalSystemUiCatalog.Human(owner!.HeatingEmitterSubtype=="AUTO"?"DOUBLE_PANEL":owner.HeatingEmitterSubtype):"Radiator / individual heater",H5056EmitterType.SurfaceHeating=>"Surface heating",H5056EmitterType.FanCoil=>"Fan coil",_=>kind.ToString()};
            }else if(cooling.Length==1)emitter=PhysicalSystemUiCatalog.Human(cooling[0].EmissionTypeId);
            if(installed==false&&ordinary)emitter="Not installed";
            var area=_model?.Zones.FirstOrDefault(x=>x.ZoneId==z.ZoneId)?.FloorAreaM2;
            var cap=installed==false&&ordinary?"0":!ordinary||installed!=true?"—":watts is {} w?w.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture):"Unlimited";
            var specific=installed==false&&ordinary?"0":ordinary&&installed==true&&watts is {} value&&area is >0?(value/area.Value).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture):"—";
            // Legacy System Set setters cannot author independent zone properties when a set is shared.
            bool isolated=ordinary&&named&&installed==true&&p.Rows.Count(x=>(service=="Heating"?x.HeatingSource:x.CoolingSource)==source)==1&&
                (owner!.IsDefault?_systemSets.Count==1&&p.Rows.Count==1:owner.ZoneIds.Count==1&&owner.ZoneIds.Contains(z.ZoneId));
            bool typedLocal=service=="Heating"&&!ordinary&&CanSaveBuildingEquipment&&!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)&&ZoneServiceAuthoring.Emission(p,z.ZoneId) is not null;
            return new EmitterRow(z.ZoneId,z.ZoneName,emitter,cap,specific,ordinary&&installed==true||local,isolated||typedLocal);
        }).ToArray();
    }
    internal sealed record HeatingTemplate(string Emission,string Controller,string Accounting,string Preset);
    internal HeatingTemplate? ReadHeatingTemplate(string zone)
    {
        var row=EmitterRows("Heating",zone).SingleOrDefault();
        if(row?.CanEditEmitter!=true||!CapacityRoute(_plan)||_plan is null)return null;
        var owner=ResolvedSystemState(zone,"Heating");
        if(owner is null||owner.Heating=="INHERIT")return null;
        var emission=PhysicalSystemUiCatalog.EmissionOptions("Heating",owner.Heating);
        var control=PhysicalSystemUiCatalog.ControlOptions("Heating",owner.Heating,owner.HeatingEmission=="TEMPLATE"?null:owner.HeatingEmission);
        if(!emission.Any(x=>x.Enabled&&x.Id==owner.HeatingEmission)||!control.Any(x=>x.Enabled&&x.Id==owner.HeatingControl)||
           owner.HeatingAccounting!="TEMPLATE"&&(!Enum.TryParse<H5056HeatingCostAccountingType>(owner.HeatingAccounting,out var accounting)||!Enum.IsDefined(accounting)||accounting==H5056HeatingCostAccountingType.NotApplicable))return null;
        // These are the existing typed normative inputs. Physical subtypes, convection
        // and P/PI engineering parameters remain outside accepted-source admission.
        return new(owner.HeatingEmission,owner.HeatingControl,owner.HeatingAccounting,owner.Heating);
    }
    internal void SaveHeatingTemplate(string zone,string emission,string controller,string accounting)
    {
        var original=ReadHeatingTemplate(zone)??throw new InvalidOperationException("Independent heating template editing requires one exclusively owned ordinary emitter.");
        if(!PhysicalSystemUiCatalog.EmissionOptions("Heating",original.Preset).Any(x=>x.Enabled&&x.Id==emission)||
           !PhysicalSystemUiCatalog.ControlOptions("Heating",original.Preset,emission=="TEMPLATE"?null:emission).Any(x=>x.Enabled&&x.Id==controller)||
           accounting!="TEMPLATE"&&(!Enum.TryParse<H5056HeatingCostAccountingType>(accounting,out var a)||!Enum.IsDefined(a)||a==H5056HeatingCostAccountingType.NotApplicable))
            throw new ArgumentException("Choose applicable normative emission, room control and accounting options.");
        var owner=ResolvedSystemState(zone,"Heating")!;var transaction=BeginEquipmentDraft(owner);var active=_activeSystemSetName;var workspace=_systemsWorkspace;
        try{
            _activeSystemSetName=owner.Name;_systemsWorkspace="Heating";
            transaction.Edit(candidate=>InEquipmentDraft(candidate,()=>{
                if(original.Emission!=emission)SetPhysicalOption("Emission",emission);
                if(original.Controller!=controller)SetPhysicalOption("Control",controller);
                if(original.Accounting!=accounting)SetHeatingAccounting(accounting);
                if(candidate.HeatingEmission!=emission||candidate.HeatingControl!=controller||candidate.HeatingAccounting!=accounting)
                    throw new InvalidOperationException("The existing emitter setter did not admit the selected template; no changes committed.");
            }));
        }finally{_activeSystemSetName=active;_systemsWorkspace=workspace;}
        PublishEquipmentDraft(transaction);
    }
    private IReadOnlyDictionary<string,EawZoneHvacLimit> ResolveZoneHvacLimits(EawZoneAssignmentPlan plan,bool ignoreLocal=false,string? onlyZone=null)
    {
        var result=new Dictionary<string,EawZoneHvacLimit>(StringComparer.Ordinal);
        var defaultSet=_systemSets.Single(s=>s.IsDefault);
        foreach(var row in plan.Rows)
        {
            if(onlyZone is not null&&row.ZoneId!=onlyZone)continue;
            double? Cap(string service,string source,out string owner)
            {
                ManagedSystemSetState? set=source=="Building Default"?defaultSet:
                    _systemSets.FirstOrDefault(s=>source== $"System Set '{s.Name}' (priority {s.Priority})");
                if(set is null)
                {
                    owner="ACCEPTED_TYPED_OWNER_ONLY:"+source;
                    return null;
                }
                var selected=service=="Heating"?set.Heating:set.Cooling;
                if(selected=="INHERIT")selected=service=="Heating"?defaultSet.Heating:defaultSet.Cooling;
                if(SystemPresetCatalog.IsNotInstalled(SystemPresetCatalog.Normalize(selected)))
                {
                    owner="NOT_INSTALLED:"+set.Name;
                    return null;
                }
                if(!ignoreLocal&&CapacityRoute(plan)&&_ref14c3ZoneCapacity.SingleOrDefault(x=>x.ZoneId==row.ZoneId&&x.Service==service) is {} local)
                {
                    owner="ZONE_MANAGER_ZONE_EMITTER_CEILING:"+row.ZoneId+":"+service;
                    return local.Watts;
                }
                var number=service=="Heating"?set.HeatingEmitterPower:set.CoolingEmitterPower;
                var unit=service=="Heating"?set.HeatingEmitterPowerUnit:set.CoolingEmitterPowerUnit;
                if(number is null)
                {
                    owner="UNSPECIFIED_NUMERICAL_CEILING:"+set.Name;
                    return null;
                }
                if(!double.IsFinite(number.Value)||number.Value<0d || number.Value>1e9)
                    throw new InvalidOperationException($"EAW-R7G-CAPACITY-INVALID: {service} in System Set {set.Name} must be finite and non-negative.");
                var area=_model?.Zones.Single(z=>z.ZoneId==row.ZoneId).FloorAreaM2??0d;
                if(!(area>0d)&&unit=="W_M2")
                    throw new InvalidOperationException("EAW-R7G-ZONE-AREA: invalid area for W/m2 capacity: "+row.ZoneId);
                var watts=unit switch {"W"=>number.Value,"W_M2"=>number.Value*area,_=>throw new InvalidOperationException("EAW-R7G-CAPACITY-UNIT: "+unit)};
                if(!double.IsFinite(watts)||watts<0d||watts>1e9)
                    throw new InvalidOperationException("EAW-R7G-CAPACITY-RANGE: "+row.ZoneId+" "+service);
                owner="ZONE_MANAGER_EMITTER_CEILING:"+set.StableId+":"+unit;
                return watts;
            }
            var h=Cap("Heating",row.HeatingSource,out var hs);
            var c=Cap("Cooling",row.CoolingSource,out var cs);
            result.Add(row.ZoneId,new EawZoneHvacLimit(row.ZoneId,h,c,hs,cs)
            {
                HeatingInstalled=hs.StartsWith("ACCEPTED_TYPED_OWNER_ONLY:",StringComparison.Ordinal)
                    ? row.Heating.Contains("not installed",StringComparison.OrdinalIgnoreCase)?false:null
                    : !hs.StartsWith("NOT_INSTALLED:",StringComparison.Ordinal),
                CoolingInstalled=cs.StartsWith("ACCEPTED_TYPED_OWNER_ONLY:",StringComparison.Ordinal)
                    ? row.Cooling.Contains("not installed",StringComparison.OrdinalIgnoreCase)?false:null
                    : !cs.StartsWith("NOT_INSTALLED:",StringComparison.Ordinal),
            });
        }
        return result;
    }
    private EquipmentAdmission.SetPlant[] DraftPlants()=>_generationRegistry.Groups
        .Select(group=>new EquipmentAdmission.SetPlant(group.Id,group.Plant)).ToArray();
    // HF4: keep inactive service authoring in the .gh document, but do not treat its
    // scalar overrides or temperature curve as a request to execute that service.
    // Custom INHERIT uses the actual Default preset; a custom NOT_INSTALLED wins.
    private bool IsServiceInactiveForDraft(ManagedSystemSetState state,string service)
    {
        var token=service=="Cooling"?state.Cooling:state.Heating;
        if(!state.IsDefault && string.Equals(token,"INHERIT",StringComparison.OrdinalIgnoreCase))
        {
            var baseline=_systemSets.FirstOrDefault(x=>x.IsDefault);
            if(baseline is not null)token=service=="Cooling"?baseline.Cooling:baseline.Heating;
        }
        return SystemPresetCatalog.IsNotInstalled(SystemPresetCatalog.Normalize(token));
    }
    private EquipmentAdmission.Curve[] DraftCurves()=>_systemSets.SelectMany(set=>new[]{
        new EquipmentAdmission.Curve(set.StableId,"Heating",IsServiceInactiveForDraft(set,"Heating")?Array.Empty<TemperatureCurveAuthoring.Point>():TemperatureCurveAuthoring.Read(set.HeatingSupplyCurveJson,true)),
        new EquipmentAdmission.Curve(set.StableId,"Cooling",IsServiceInactiveForDraft(set,"Cooling")?Array.Empty<TemperatureCurveAuthoring.Point>():TemperatureCurveAuthoring.Read(set.CoolingSupplyCurveJson,false))}).Where(c=>c.Points.Length>0).ToArray();
    // Explicit R7A/B settings outside the accepted source contract. Defaults alone do not create a hold.
    private EquipmentAdmission.Setting[] DraftSettings()
    {
        var list=new List<EquipmentAdmission.Setting>();
        foreach(var a in _systemSets)
        {
            var heatingInactive=IsServiceInactiveForDraft(a,"Heating");
            var coolingInactive=IsServiceInactiveForDraft(a,"Cooling");
            void Entry<T>(string key,T value,T baseline)
            {
                if(key.StartsWith("Heating",StringComparison.Ordinal) && heatingInactive ||
                   key.StartsWith("Cooling",StringComparison.Ordinal) && coolingInactive)return;
                if(!EqualityComparer<T>.Default.Equals(value,baseline))list.Add(new(a.StableId,key,JsonSerializer.Serialize(value)));
            }
            Entry("HeatingEmitterSubtype",a.HeatingEmitterSubtype,"AUTO");Entry("CoolingEmitterSubtype",a.CoolingEmitterSubtype,"AUTO");
            // The one per-service emitter rated-power input is always admitted
            // to the hourly zone balance. Other draft plant/curve/control
            // settings remain protected by R7F3 admission.
            Entry("HeatingEmitterReference",a.HeatingEmitterReference,"AUTO");Entry("CoolingEmitterReference",a.CoolingEmitterReference,"AUTO");
            Entry<double?>("HeatingEmitterExponent",a.HeatingEmitterExponent,null);Entry<double?>("CoolingEmitterExponent",a.CoolingEmitterExponent,null);
            Entry<double?>("HeatingEmitterConvective",a.HeatingEmitterConvective,null);Entry<double?>("CoolingEmitterConvective",a.CoolingEmitterConvective,null);
            Entry("HeatingEmitterSensor",a.HeatingEmitterSensor,"AIR");Entry("CoolingEmitterSensor",a.CoolingEmitterSensor,"OPERATIVE");
            Entry("HeatingEmitterControl",a.HeatingEmitterControl,"P");Entry("CoolingEmitterControl",a.CoolingEmitterControl,"PI");
            Entry("HeatingEmitterActuator",a.HeatingEmitterActuator,"AUTO");Entry("CoolingEmitterActuator",a.CoolingEmitterActuator,"AUTO");
            Entry<double?>("HeatingEmitterPBand",a.HeatingEmitterPBand,null);Entry<double?>("CoolingEmitterPBand",a.CoolingEmitterPBand,null);
            Entry<double?>("HeatingEmitterIntegralMinutes",a.HeatingEmitterIntegralMinutes,null);Entry<double?>("CoolingEmitterIntegralMinutes",a.CoolingEmitterIntegralMinutes,null);
            Entry<double?>("HeatingEmitterHysteresis",a.HeatingEmitterHysteresis,null);Entry<double?>("CoolingEmitterHysteresis",a.CoolingEmitterHysteresis,null);
            Entry("HeatingSupplyControl",a.HeatingSupplyControl,"SOURCE_DEFINED");Entry("CoolingSupplyControl",a.CoolingSupplyControl,"SOURCE_DEFINED");
            Entry("HeatingPumpControl",a.HeatingPumpControl,"SOURCE_DEFINED");Entry("CoolingPumpControl",a.CoolingPumpControl,"SOURCE_DEFINED");
            Entry<double?>("CoolingFlowDesign",a.CoolingFlowDesign,null);Entry<double?>("CoolingReturnDesign",a.CoolingReturnDesign,null);
            Entry<double?>("CoolingDistributionLength",a.CoolingDistributionLength,null);Entry<double?>("CoolingRiserLength",a.CoolingRiserLength,null);Entry<double?>("CoolingBranchLength",a.CoolingBranchLength,null);
            Entry<double?>("CoolingExternalPipeAmbient",a.CoolingExternalPipeAmbient,null);
            Entry("CoolingPipeInsulation",a.CoolingPipeInsulation,"UNDECLARED");Entry("CoolingDistributionLocation",a.CoolingDistributionLocation,"UNDECLARED");Entry("CoolingRiserLocation",a.CoolingRiserLocation,"UNDECLARED");
            Entry("CoolingCondensationProtection",a.CoolingCondensationProtection,"AUTO_REQUIRED");
        }
        return list.ToArray();
    }
    private static int ServiceMask(EawTechnicalService service)=>
        ((service&EawTechnicalService.SpaceHeating)!=0?1:0)|((service&EawTechnicalService.SpaceCooling)!=0?2:0)|((service&EawTechnicalService.DomesticHotWater)!=0?4:0);
    private static EquipmentAdmission.Equipment[] AcceptedCircuitInventory(EawZoneAssignmentPlan? plan)=>
        (plan?.PhysicalSystemEditor?.Circuits??Array.Empty<EawPhysicalSystemEditorNode>())
        .Where(n=>ServiceMask(n.Services)!=0 && n.Medium==EawTransferMedium.Water.ToString()).Select(n=>new EquipmentAdmission.Equipment(n.Id,"Accepted circuit","Accepted source",ServiceMask(n.Services))).ToArray();
    internal void SelectAcceptedEquipmentOnly(bool acceptedOnly)
    {
        _acceptedOnlyFingerprint=acceptedOnly?(_plan?.EquipmentAdmissionSnapshot?.Fingerprint??throw new InvalidOperationException("Resolve the Zone Manager first.")):"";
        RefreshSelection();
    }
    private EquipmentAdmission.Snapshot InspectEquipmentAdmission(EawZoneAssignmentPlan plan,MultiEmitterAuthoring.Graph graph,MultiEmitterAuthoring.Projection projection)
    {
        // HF4: disabled services retain draft objects for later editing, but an
        // emitter serving only a NOT_INSTALLED system is not an active execution request.
        // Shared circuits remain active when another enabled service or a declared
        // generator/storage connection still depends on them.
        var inactiveTerminals=graph.Terminals.Where(t=>_systemSets.Any(s=>s.StableId==t.SetId && IsServiceInactiveForDraft(s,t.Service)))
            .Select(t=>t.Id).ToHashSet(StringComparer.Ordinal);
        var activeTerminals=graph.Terminals.Where(t=>!inactiveTerminals.Contains(t.Id)).ToArray();
        var plants=DraftPlants();
        var storage=ActivePhysicalStorage();
        var attachedCircuits=activeTerminals.Where(t=>t.CircuitId is not null).Select(t=>t.CircuitId!)
            .Concat(plants.SelectMany(p=>p.Plant.Generators.SelectMany(g=>g.CircuitIds(GeneratorService.Heating).Concat(g.CircuitIds(GeneratorService.Cooling)))))
            .Concat((storage?.Units??Array.Empty<PhysicalStorageUnit>()).SelectMany(u=>u.DischargeCircuitIds??Array.Empty<string>()))
            .Concat(plan.Systems?.StaticEnvironmentalEquipment?.Coils.Select(c=>c.CircuitId)??[])
            .ToHashSet(StringComparer.Ordinal);
        var activeCircuits=graph.Circuits.Where(c=>attachedCircuits.Contains(c.Id)||
            _systemSets.Any(s=>!IsServiceInactiveForDraft(s,c.Service))).ToArray();
        var effectiveGraph=graph with {Terminals=activeTerminals,Circuits=activeCircuits};
        var effectiveProjection=new MultiEmitterAuthoring.Projection(
            projection.Instances.Where(i=>!inactiveTerminals.Contains(i.Definition.Id)).ToArray(),
            projection.Issues.Where(issue=>!inactiveTerminals.Any(id=>issue.StartsWith(id+":",StringComparison.Ordinal))).ToArray());
        return EquipmentAdmission.Inspect(effectiveGraph,effectiveProjection,plants,storage,DraftCurves(),AcceptedCircuitInventory(plan),
            plan.ValueFingerprint,_acceptedOnlyFingerprint,DraftSettings());
    }
    private void RejectNewIdentityConflicts(MultiEmitterAuthoring.Graph graph,EquipmentAdmission.SetPlant[] plants,PhysicalStoragePlant? storage)
    {
        static HashSet<string> Conflicts(MultiEmitterAuthoring.Graph g,EquipmentAdmission.SetPlant[] ps,PhysicalStoragePlant? st)=>
            g.Circuits.Select(c=>c.Id).Concat(g.Terminals.Select(t=>t.Id)).Concat(ps.SelectMany(p=>p.Plant.Generators.Select(x=>x.Id)))
                .Concat((st?.Units??Array.Empty<PhysicalStorageUnit>()).Select(u=>u.Id)).GroupBy(x=>x,StringComparer.Ordinal).Where(x=>x.Count()>1).Select(x=>x.Key).ToHashSet(StringComparer.Ordinal);
        var old=Conflicts(ActiveMultiEmitterGraph(),DraftPlants(),ActivePhysicalStorage());
        var added=Conflicts(graph,plants,storage).Except(old,StringComparer.Ordinal).ToArray();
        if(added.Length>0)throw new ArgumentException("Duplicate physical equipment ID: "+string.Join(", ",added));
    }
    private void ProtectRemovedGenerators(PhysicalGenerationPlant? previous,PhysicalGenerationPlant? next)
    {
        foreach(var id in (previous?.Generators??Array.Empty<PhysicalGenerator>()).Select(g=>g.Id).Except((next?.Generators??Array.Empty<PhysicalGenerator>()).Select(g=>g.Id),StringComparer.Ordinal))
            if(StorageDependentsForGenerator(id).Count>0)throw new InvalidOperationException("Disconnect storage from generator "+id+" before removing its owner.");
    }
    internal IReadOnlyList<StorageConnectionChoice> AdmissionCircuitChoices(int mask)
    {
        var graph=ActiveMultiEmitterGraph();var all=AcceptedCircuitInventory(_plan).Select(e=>(e.Id,Label:e.Id+" — accepted circuit",e.Services))
            .Concat(graph.Circuits.Select(c=>(c.Id,Label:c.Name+" — draft circuit",Services:c.Service=="Heating"?1:2)));
        return all.GroupBy(e=>e.Id,StringComparer.Ordinal).Where(g=>g.Count()==1&&(g.First().Services&mask)!=0)
            .Select(g=>new StorageConnectionChoice(g.Key,g.First().Label)).OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray();
    }

    internal MultiEmitterAuthoring.Graph ActiveMultiEmitterGraph()=>MultiEmitterAuthoring.Read(_multiEmitterUiJson,_systemSets.Select(x=>x.StableId));
    internal void ApplyMultiEmitterGraph(MultiEmitterAuthoring.Graph graph)
    {
        var next=MultiEmitterAuthoring.Save(graph,_systemSets.Select(x=>x.StableId));
        RejectNewIdentityConflicts(graph,DraftPlants(),ActivePhysicalStorage());
        var removed=ActiveMultiEmitterGraph().Circuits.Select(c=>c.Id).Except(graph.Circuits.Select(c=>c.Id),StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if(DraftPlants().SelectMany(p=>p.Plant.Generators).Any(g=>g.CircuitIds(GeneratorService.Heating).Concat(g.CircuitIds(GeneratorService.Cooling)).Any(removed.Contains))||
           (ActivePhysicalStorage()?.Units??Array.Empty<PhysicalStorageUnit>()).Any(u=>(u.DischargeCircuitIds??[]).Any(removed.Contains)))
            throw new InvalidOperationException("Disconnect generator and storage circuit links before deleting the circuit.");
        var pumpOwner=_systemSets.First(x=>x.IsDefault);
        var pumps=FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(pumpOwner.PhysicalPumpInventoryJson,pumpOwner.StableId);
        var fluid=FrozenTopologyHeatBasisRuntime.ParseZoneManagerR8Hydraulics(pumpOwner.HydraulicInventoryJson,pumps).Circuits;
        foreach(var old in ActiveMultiEmitterGraph().Circuits.Where(c=>pumps.Any(p=>p.CircuitIds.Contains(c.Id))))
        {
            var successor=graph.Circuits.SingleOrDefault(c=>c.Id==old.Id);
            if(successor is null||successor.Service!=old.Service||fluid.Any(f=>f.CircuitId==old.Id&&Math.Abs(f.DesignDeltaTemperatureK-Math.Abs(successor.Supply-successor.Return))>1e-8))
                throw new InvalidOperationException("E5B3-HOLD: Disconnect or reconcile the physical pump passport before changing circuit service/design delta T: "+old.Id);
        }
        HydroAuthoring.Validate(HydroAuthoring.Parse(StaticHydronicEquipmentText),graph,ActivePhysicalStorage()?.Units??[],EnvironmentZoneChoices());
        var environment=EnvAuthoring.RebindCircuitSupply(EnvAuthoring.Parse(StaticEnvironmentalEquipmentText),graph);
        EnvAuthoring.Validate(environment,EnvironmentZoneChoices(),IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(_systemSets.First(x=>x.IsDefault).NativeAhuInventoryJson),graph);
        _systemSets.First(x=>x.IsDefault).StaticEnvironmentalEquipmentJson=environment is null?null:EnvAuthoring.Save(environment);
        _multiEmitterUiJson=next;RefreshSelection();
    }
    internal MultiEmitterAuthoring.Projection ResolveMultiEmitter(EawZoneAssignmentPlan plan)
    {
        var graph=ActiveMultiEmitterGraph();
        var owners=new List<MultiEmitterAuthoring.ZoneOwner>();
        var issues=new List<string>();
        foreach(var row in plan.Rows)
            foreach(var service in new[]{"Heating","Cooling"})
            {
                var source=service=="Heating"?row.HeatingSource:row.CoolingSource;
                var set=source=="Building Default"?_systemSets.FirstOrDefault(x=>x.IsDefault):
                    _systemSets.FirstOrDefault(x=>source==$"System Set '{x.Name}' (priority {x.Priority})");
                var preset=set is null?"NOT_INSTALLED":service=="Heating"?set.Heating:set.Cooling;
                if(preset=="INHERIT")preset=service=="Heating"?_systemSets.First(x=>x.IsDefault).Heating:_systemSets.First(x=>x.IsDefault).Cooling;
                // Equal-priority source presets can be equal while the physical terminal definitions differ.
                // Do not silently choose one research topology by resolver sort order.
                if(set is not null&&!set.IsDefault)
                {
                    var candidates=_resolvedSystemBindings.Where(b=>b.Priority==set.Priority && b.ZoneSet.ZoneIds.Contains(row.ZoneId,StringComparer.Ordinal) &&
                        (service=="Heating"?b.Heating is not null:b.Cooling is not null)).Select(b=>b.SystemSetId).Distinct(StringComparer.Ordinal).ToArray();
                    if(candidates.Length>1&&graph.Terminals.Any(t=>t.Service==service&&candidates.Contains(t.SetId,StringComparer.Ordinal)))
                    {
                        issues.Add($"{row.ZoneId}: {service} terminal owner has equal-priority System Sets; resolve priorities before projection.");
                        owners.Add(new(row.ZoneId,service,null));continue;
                    }
                }
                owners.Add(new(row.ZoneId,service,set is null||SystemPresetCatalog.IsNotInstalled(preset)?null:set.StableId));
            }
        var resolved=MultiEmitterAuthoring.Resolve(graph,owners);
        return resolved with {Issues=resolved.Issues.Concat(issues).ToArray()};
    }
    // R7E: one building-level physical storage registry, NOT one copy per
    // service/System Set. Authoring-only, deliberately not projected to Calculate.
    private string _physicalStorageUiJson="";
    internal PhysicalStoragePlant? ActivePhysicalStorage()=>StorageValidator.Read(_physicalStorageUiJson);
    internal void ApplyPhysicalStorage(PhysicalStoragePlant? plant)
    {
        var next=plant is null?"":StorageValidator.Save(plant);
        RejectNewIdentityConflicts(ActiveMultiEmitterGraph(),DraftPlants(),plant);
        foreach(var id in (ActivePhysicalStorage()?.Units??Array.Empty<PhysicalStorageUnit>()).Select(u=>u.Id).Except((plant?.Units??Array.Empty<PhysicalStorageUnit>()).Select(u=>u.Id),StringComparer.Ordinal))
            if(GeneratorDependentsForStorage(id).Count>0)throw new InvalidOperationException("Disconnect generator from storage "+id+" before removal.");
        HydroAuthoring.Validate(HydroAuthoring.Parse(StaticHydronicEquipmentText),ActiveMultiEmitterGraph(),plant?.Units??[],EnvironmentZoneChoices());
        ProfileAuthoring.ValidateAuthoring(ProfileAuthoring.Parse(PhysicalProfileSourcesText),EnvironmentZoneChoices(),IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(AhuInventoryText),(plant?.Units??[]).Where(t=>t.Kind==StorageKind.DhwCylinder).Select(t=>t.Id));
        _physicalStorageUiJson=next;
        RefreshSelection();
    }
    internal string DistrictNetworkAuthoringJson=>_districtNetworkAuthoringJson;
    internal IReadOnlyList<(string Carrier,string Supplier,string Meter,string Boundary,string Evidence)> DistrictNetworkOverview()
        => ParseDistrictNetworkAuthoring(_districtNetworkAuthoringJson)
            .Select(n => (n.Authoring.DeliveredCarrier.ToString(),n.Authoring.SupplierId,
                n.Authoring.BuildingDeliveryMeterId,n.Authoring.DistrictNetworkBoundaryId,
                n.Authoring.EvidencePeriodOrDesignReference)).ToArray();
    private IReadOnlyList<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract> ParseDistrictNetworkAuthoring(string? json)
    {
        if(string.IsNullOrWhiteSpace(json)) return Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract>();
        var parsed=JsonSerializer.Deserialize<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45DistrictAuthoring[]>(json)
            ??throw new InvalidOperationException("EN45-6E4-ZONE_MANAGER_JSON: supply authoring array is null");
        return Array.AsReadOnly(parsed.Select(IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyValidator.Freeze).ToArray());
    }
    internal void SetDistrictNetworkAuthoringJson(string json)
    {
        // An empty list is deliberate OFF. No placeholder network or coefficient is generated.
        ParseDistrictNetworkAuthoring(json);
        _districtNetworkAuthoringJson=json?.Trim()??string.Empty;
        RefreshSelection();
    }

    // A single building-level Airtightness authoring value, not a per-System-Set copy.
    // Null preserves the existing Phase46 normative default (n50=1.0 h-1).
    private double? _buildingN50Override;
    private readonly List<ManagedBuildingMixEntry> _buildingMix=new();
    private string _buildingMixTemplateId=string.Empty;
    private string _buildingMixTemplateScenario="Standard";
    private BuildingModelSnapshot? _model;
    private EawZoneAssignmentPlan? _plan;
    private bool _ref14dSnapshotCurrent;
    private EawBuildingSystems? _ref14d2BaseSystems;
    private EawUseContextDefinition? _ref14d2BaseIndoor;
    private string _view="Use";
    private string _previewView="None";
    private string _filterMode="All";
    private string _filterScope="Current View";
    // UI-only inspection: selecting a zone is not the same as assigning it to a set.
    private string? _inspectedZoneId;
    private IReadOnlyList<EawZoneReference> _visible=Array.Empty<EawZoneReference>();
    private IReadOnlySet<string> _effectiveSelection=new HashSet<string>(StringComparer.Ordinal);
    private IReadOnlyList<EawZoneSet> _resolvedSets=Array.Empty<EawZoneSet>();
    private IReadOnlyList<EawZoneUseBinding> _resolvedBindings=Array.Empty<EawZoneUseBinding>();
    private IReadOnlyList<EawZoneSet> _resolvedSystemSets=Array.Empty<EawZoneSet>();
    private IReadOnlyList<EawZoneSystemBinding> _resolvedSystemBindings=Array.Empty<EawZoneSystemBinding>();
#if !GRASSHOPPER_STUBS
    private readonly List<(Brep Geometry,DisplayMaterial Material,bool Selected)> _previewItems=new();
    private BoundingBox _box=BoundingBox.Empty;
#endif

    // One saved building-level monthly owner. Old document key retained for compatibility.
    private string _installedMonthlyEquipmentJson="";
    private string _ordinaryDistrictEvidenceJson="";
    private H5050OrdinaryDistrictProduction.Evidence? ReadOrdinaryDistrictDraft()=>string.IsNullOrWhiteSpace(_ordinaryDistrictEvidenceJson)?null:
        JsonSerializer.Deserialize<H5050OrdinaryDistrictProduction.Evidence>(_ordinaryDistrictEvidenceJson)??throw new InvalidOperationException("Missing saved district physical evidence.");
    private void WriteOrdinaryDistrictEvidence(GH_IWriter writer)=>writer.SetString("REF18DistrictPhysicalEvidence",_ordinaryDistrictEvidenceJson);
    private void ReadOrdinaryDistrictEvidence(GH_IReader reader)=>_ordinaryDistrictEvidenceJson=reader.ItemExists("REF18DistrictPhysicalEvidence")?reader.GetString("REF18DistrictPhysicalEvidence"):"";
    private void SaveOrdinaryDistrictEvidence(H5050OrdinaryDistrictProduction.Evidence? evidence)
    {
        if(!CanSaveBuildingEquipment)throw new InvalidOperationException("District boundary requires a locally editable building owner.");
        if(evidence is not null)DistrictBoundaryAuthoring.Validate(_plan!,evidence);
        var candidate=evidence is null?"":JsonSerializer.Serialize(evidence.Freeze());
        if(candidate==_ordinaryDistrictEvidenceJson)return;
#if !GRASSHOPPER_STUBS
        RecordUndoEvent("Edit common district distribution boundary");
#endif
        _ordinaryDistrictEvidenceJson=candidate;RefreshSelection();
    }
    private void WriteMonthlyEquipment(GH_IWriter writer)=>writer.SetString("REF10BInstalledMonthlyEquipment",_installedMonthlyEquipmentJson);
    private void ReadMonthlyEquipment(GH_IReader reader)=>_installedMonthlyEquipmentJson=reader.ItemExists("REF10BInstalledMonthlyEquipment")?reader.GetString("REF10BInstalledMonthlyEquipment"):"";
    internal string InstalledMonthlyEquipmentEditSeed()=>!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)
        ?_installedMonthlyEquipmentJson:MonthlyEquipmentAuthoring.Seed(_plan);
    internal void SetInstalledMonthlyEquipment(string? text)
    {
        if(string.IsNullOrWhiteSpace(text)){
            if(string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson))return;
#if !GRASSHOPPER_STUBS
            RecordUndoEvent("Remove physical plant");
#endif
            _installedMonthlyEquipmentJson="";RefreshSelection();return;}
        if(_plan is not {IsPlaceholder:false} current)throw new InvalidOperationException("Resolve Zone Manager before saving monthly equipment.");
        if(Params.Input[InputIndex("Installed Physical Equipment")].Sources.Count>0||Params.Input[InputIndex("Shared Monthly Equipment")].Sources.Count>0)throw new InvalidOperationException("Disconnect the external monthly equipment input before saving locally.");
        if(current.HebStudy is not null||current.InstalledCatalogInputs is not null)throw new InvalidOperationException("Remove the competing monthly calculation owner before saving.");
        // Only replace the currently saved owner, not a stale external contract.
        if(string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)&&(current.InstalledPhysicalSelection is not null||current.InstalledT59ApSelection is not null||current.SharedMonthlyPlan is not null||current.IndependentMonthlyPlantGroups is not null))throw new InvalidOperationException("Resolve the disconnected external equipment input before saving locally.");
        var candidate=CanonicalEquipment.NormalizeLegacy(EquipmentFieldEditor.Apply(text,new Dictionary<string,string>()));
        var unowned=current with{InstalledPhysicalSelection=null,InstalledT59ApSelection=null,SharedMonthlyPlan=null,IndependentMonthlyPlantGroups=null,BuildingOwnershipView=current.SharedMonthlyPlan is not null||current.IndependentMonthlyPlantGroups is not null?null:current.BuildingOwnershipView};
        _=CanonicalEquipment.AttachLegacy(unowned,candidate);
        if(_installedMonthlyEquipmentJson==candidate)return;
#if !GRASSHOPPER_STUBS
        RecordUndoEvent("Edit physical plant");
#endif
        _installedMonthlyEquipmentJson=candidate;RefreshSelection();
    }

    public ZoneManagerComponent():base("Zone Manager","Zone Manager","Primary Stage-G authoring surface. Mandatory Functional > Default and Systems > Default provide fallback ownership; custom Functional Sets are exclusive, System Sets overlap sparsely, and the component resolves a calculation-ready Assignment Plan through the common Stage-G resolver.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("f76cbe18-491f-58bd-b0a4-b3fc57b3bc22");
    public override GH_Exposure Exposure=>GH_Exposure.primary;
#if !GRASSHOPPER_STUBS
    public override BoundingBox ClippingBox=>_box;
    public override void CreateAttributes()=>m_attributes=new ZoneManagerAttributes(this);
#endif
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);
        var i=p.AddGenericParameter("Solar Thermal","Solar Thermal","Optional building-level typed Solar Thermal subsystem(s). These are carried by the calculation-ready Assignment Plan and do not participate in per-zone System Set ownership.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddGenericParameter("Photovoltaic","Photovoltaic","Optional building-level typed Photovoltaic subsystem(s). These are carried by the calculation-ready Assignment Plan and do not participate in per-zone System Set ownership.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddTextParameter("Preview View","Preview View","Rhino preview colouring/legend mode. None is the default and draws no Zone Manager preview. An automatic Grasshopper Value List is created when Zone Manager is added to a document.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("District Energy Networks","District Networks","Explicit frozen EN15316-4-5 supplier/network/meter contracts, from District Energy Network Authoring. Static Zone Manager input; monthly receipts belong to EPB Model, never Calculate authoring.",GH_ParamAccess.list);p[i].Optional=true;
        i=p.AddGenericParameter("HEB Study","HEB Study","Optional typed HEB Study; no JSON. Carried in Assignment Plan to EPB Model and Calculate.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("Installed Physical Equipment","Equipment","Optional typed physical equipment contract or heat-led CHP. Exclusive of saved monthly equipment in Zone Manager. No fixture ID, study or result target.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddGenericParameter("Shared Monthly Equipment","Shared Equipment","Optional exclusive typed building-level monthly physical plan. Paired reference ventilation enables REF9N allowable building design for new buildings/major renovation. REF9O can also compute comparative Zul energy for EFH new buildings with independently authored reference pipe fractions. No statutory admission or fixture selector.",GH_ParamAccess.item);p[i].Optional=true;
        i=p.AddBooleanParameter("Automatic Reference Topology","Auto Ref Topology","Override the comparative zone-local reference pipe length model from existing BF defaults. Saved paired equipment defaults to automatic unless a manual allocation is supplied. Not an as-built pipe survey or statutory allocation. Requires a shared monthly plan; conflicts with manually authored reference pipe fractions.",GH_ParamAccess.item);p[i].Optional=true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,3,"Preview View",PreviewViewItems(_previewView));
        ApplyInputVisibility();
    }

    private static readonly string[] PublicPreviewViews={"Functional Set","Use","Heating","Cooling","Ventilation","Lighting","Heating Emission","Heating Circuit","Heating Plant","Heating Generator","Cooling Emission","Cooling Circuit","Cooling Plant","Cooling Generator","Heating capacity [W]","Heating capacity [W/m²]","Heating emitter type","Cooling capacity [W]","Cooling capacity [W/m²]","Cooling terminal type","Storey","Source Group"};
    private static EawValueListItemSpec[] PreviewViewItems(string selected)
    {
        var values=new[]{"None"}.Concat(PublicPreviewViews);
        return values.Select(x=>new EawValueListItemSpec(x,$"\"{x}\"",string.Equals(x,selected,StringComparison.OrdinalIgnoreCase))).ToArray();
    }
    private static bool IsInternalPhysicalView(string view) =>
        view.StartsWith("Ventilation ",StringComparison.OrdinalIgnoreCase);
    private static bool IsValidView(string view) => PublicPreviewViews.Contains(view,StringComparer.OrdinalIgnoreCase) || IsInternalPhysicalView(view);
    private static bool IsValidPreviewView(string view) => string.Equals(view,"None",StringComparison.OrdinalIgnoreCase) || PublicPreviewViews.Contains(view,StringComparer.OrdinalIgnoreCase);
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        // 7.23.11: the calculation-ready contract is the primary Zone Manager output.
        // ComponentGuid remains stable, but this intentionally establishes the new canonical output order.
        p.AddGenericParameter("Assignment Plan","Assignment Plan","Calculation-ready Stage-G Assignment Plan for EPB Model. Contains resolved Indoor Conditions and technical Systems.",GH_ParamAccess.item);
        p.AddGenericParameter("Zones","Zones","All model analytical zone references.",GH_ParamAccess.list);
        p.AddGenericParameter("Selected Zones","Selected","Zones in the active Functional/System Set.",GH_ParamAccess.list);
        p.AddGenericParameter("Selected Set","Set","Active Functional/System Zone Set.",GH_ParamAccess.item);
        p.AddTextParameter("Table","Table","Zone overview table respecting the internal filter.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Functional/system-set, default, resolver and assignment overview.",GH_ParamAccess.item);
        p.AddGenericParameter("Functional Sets","Functional Sets","Mandatory Default plus all exclusive custom functional Zone Sets.",GH_ParamAccess.list);
        p.AddGenericParameter("Use Bindings","Use Bindings","Custom provider-neutral AT2025/SIA2024 bindings; Default is carried as the resolver fallback.",GH_ParamAccess.list);
        p.AddGenericParameter("Unassigned Set","Unassigned","Compatibility output. Default ownership means this set is normally empty.",GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics","Diagnostics","Zone Manager and canonical Stage-G resolver diagnostics.",GH_ParamAccess.item);
        p.AddGenericParameter("System Sets","System Sets","Mandatory Default plus all overlapping technical System Sets.",GH_ParamAccess.list);
        p.AddGenericParameter("System Bindings","System Bindings","Custom sparse H/C/V bindings; Systems > Default is the resolver baseline.",GH_ParamAccess.list);
        p.AddGenericParameter("District Networks","District Networks","Zone Manager frozen EN15316-4-5 networks, internal JSON and explicitly connected static networks. Connect to District Energy Monthly Receipt for SAME-object source identity.",GH_ParamAccess.list);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        ApplyInputVisibility();
        _ref14dSnapshotCurrent=false;
        var modelSlot=InputIndex("Model");
        var previewSlot=InputIndex("Preview View");
        _model=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,modelSlot)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");
        var requestedPreview=EawDataAccess.Text(da,previewSlot,_previewView);
        if(IsValidPreviewView(requestedPreview))_previewView=requestedPreview;
        var all=_model.Zones.OrderBy(z=>z.LevelIndex).ThenBy(z=>z.ComponentIndex).ThenBy(z=>z.ZoneId,StringComparer.Ordinal).Select(z=>EawZoneReference.From(_model,z)).ToArray();
        var known=all.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal);
        EnsureDefaults();
        if(_generationMigrationHold is not null)
            throw new InvalidOperationException("EAW-R7H2-MIGRATION-HOLD: " + _generationMigrationHold +
                ". Legacy generation JSON is preserved; resolve the contradictory physical IDs before Calculate.");
        foreach(var set in _sets)set.ZoneIds.RemoveWhere(id=>!known.Contains(id));
        foreach(var set in _systemSets)set.ZoneIds.RemoveWhere(id=>!known.Contains(id));
        SynchronizeVirtualDefaults(all);
        NormalizeActiveSets();

        _resolvedSets=_sets.Select(x=>BuildFunctionalSet(x,all)).ToArray();
        _resolvedSystemSets=_systemSets.Select(x=>BuildSystemSet(x,all)).ToArray();
        var diagnostics=new List<EawDiagnosticEntry>();
        var bindings=new List<EawZoneUseBinding>();
        foreach(var state in _sets.Where(x=>!x.IsDefault))
        {
            var set=_resolvedSets.First(x=>x.Name==state.Name);
            try
            {
                var conditions=ResolveFunctionalState(state,out var provenance,out var capabilities);
                var authoredOverrides=EffectiveProfileOverrides(state);
                var bindingProfileId=state.ProviderId=="PROJECT"?state.ProfileId:conditions.ProfileId;
                bindings.Add(new EawZoneUseBinding($"{state.Name}: {state.ProviderId}/{bindingProfileId}",EawFingerprint.Of(new{set.ValueFingerprint,state.ProviderId,bindingProfileId,state.ScenarioId,provenance,ProfileOverrides=authoredOverrides.Signature}),false)
                {ZoneSet=set,FunctionalLabel=state.Name,ProviderId=state.ProviderId,ProfileId=bindingProfileId,ScenarioId=state.ProviderId=="SIA2024"?state.ScenarioId:null,IndoorConditions=conditions,Provenance=provenance,Capabilities=capabilities});
                if(authoredOverrides.HasAny)diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneManagerFunctionalOverrides,$"Functional set '{state.Name}' uses project profile overrides on top of {state.ProviderId}/{bindingProfileId}: {authoredOverrides.Signature}."));
            }
            catch(Exception ex){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneManagerFunctionalBindingUnresolved,$"Functional set '{state.Name}' profile binding is unresolved: {ex.Message}"));}
        }
        _resolvedBindings=bindings;

        var sysBindings=new List<EawZoneSystemBinding>();
        // Project Default is the lowest-priority authoring layer. It is not an immutable
        // reference building; it inherits the immutable library and may be edited in place.
        // Explicit service selection is necessary to trigger the same numerical materializer
        // when the user changes only a physical property of Default.
        var defaultState=_systemSets.First(x=>x.IsDefault);
        var defaultHp=PhysicalCustomization(defaultState,"Heating");
        var defaultCp=PhysicalCustomization(defaultState,"Cooling");
        EawVentilationPhysicalCustomization? defaultVp=null;bool defaultAhuProjectionInvalid=false;
        try{defaultVp=VentilationCustomization(defaultState);}
        catch(Exception e) when(defaultState.HourlyAhuSections is not null&&(e is ArgumentException or InvalidOperationException or JsonException))
        {defaultAhuProjectionInvalid=true;diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuCanonicalAuthoringFailed,e.Message));}
        // Dormant Default DHW properties must not resurrect an explicitly absent service.
        // Retain authoring values for later reactivation; independent explicit service modes still resolve normally.
        var defaultDp=(defaultState.Dhw=="NOT_INSTALLED"&&defaultState.DhwMode=="INHERIT"||defaultState.Dhw==IndependentDhwSystems.Mode||defaultState.Dhw==LocalElectricDhwAuthoring.Mode)?null:DhwCustomization(defaultState);
        var defaultLp=LightingCustomization(defaultState);
        if(defaultHp is not null||defaultCp is not null||defaultVp is not null||defaultDp is not null||defaultLp is not null)
        {
            var defaultSet=_resolvedSystemSets.First(x=>string.Equals(x.Name,defaultState.Name,StringComparison.Ordinal));
            var dh=defaultHp is not null?ManagedService("Heating",defaultState.Heating):null;
            var dc=defaultCp is not null?ManagedService("Cooling",defaultState.Cooling):null;
            var dv=defaultVp is not null?ManagedService("Ventilation",defaultState.Ventilation):null;
            sysBindings.Add(new EawZoneSystemBinding("Default: project physical overrides",
                EawFingerprint.Of(new{Id=defaultState.StableId,H=dh?.Signature,C=dc?.Signature,V=dv?.Signature,HP=defaultHp?.Fingerprint,CP=defaultCp?.Fingerprint,VP=defaultVp?.Fingerprint,DP=defaultDp is null?null:EawFingerprint.Of(defaultDp),L=defaultLp is null?null:EawFingerprint.Of(defaultLp)}),false)
            {ZoneSet=defaultSet,SystemLabel=defaultState.Name,SystemSetId=defaultState.StableId,Heating=dh,Cooling=dc,Ventilation=dv,Lighting=defaultLp,
                HeatingPhysical=defaultHp,CoolingPhysical=defaultCp,VentilationPhysical=defaultVp,DhwPhysical=defaultDp,
                Priority=int.MinValue,Provenance="ZONE_MANAGER_DEFAULT_PROJECT_OVERRIDES"});
        }
        foreach(var state in _systemSets.Where(x=>!x.IsDefault))
        {
            var set=_resolvedSystemSets.First(x=>x.Name==state.Name);
            try
            {
                var hp=PhysicalCustomization(state,"Heating");
                var cp=PhysicalCustomization(state,"Cooling");
                var vp=VentilationCustomization(state);
                // Physical-only custom System Sets inherit the Default service preset while
                // retaining their own physical overrides. An explicit custom service still wins.
                var h=ManagedService("Heating",state.Heating)??(hp is not null?ManagedService("Heating",defaultState.Heating):null);
                var c=ManagedService("Cooling",state.Cooling)??(cp is not null?ManagedService("Cooling",defaultState.Cooling):null);
                var v=ManagedService("Ventilation",state.Ventilation)??(vp is not null?ManagedService("Ventilation",defaultState.Ventilation):null);
                var lp=LightingCustomization(state);
                var dp=DhwCustomization(state);
                sysBindings.Add(new EawZoneSystemBinding($"{state.Name}: P={state.Priority}",EawFingerprint.Of(new{set.ValueFingerprint,state.Priority,H=h?.Signature,C=c?.Signature,V=v?.Signature,L=lp is null?null:EawFingerprint.Of(lp),HP=hp?.Fingerprint,CP=cp?.Fingerprint,VP=vp?.Fingerprint,DP=dp is null?null:EawFingerprint.Of(dp)}),false)
                {ZoneSet=set,SystemLabel=state.Name,SystemSetId=state.StableId,Heating=h,Cooling=c,Ventilation=v,Lighting=lp,HeatingPhysical=hp,CoolingPhysical=cp,VentilationPhysical=vp,DhwPhysical=dp,Priority=state.Priority,Provenance="ZONE_MANAGER_SYSTEM_SET"});
                if(h is null&&c is null&&v is null&&lp is null&&dp is null)diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneManagerSystemSetAllInherited,$"System set '{state.Name}' changes no H/C/V/DHW/Lighting property; all values are INHERIT."));
            }
            catch(Exception ex){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneManagerSystemBindingUnresolved,$"System set '{state.Name}' binding is unresolved: {ex.Message}"));}
        }
        _resolvedSystemBindings=sysBindings;

        EawUseContextDefinition? defaultIndoor=null;
        try
        {
            var d=_sets.First(x=>x.IsDefault);
            defaultIndoor=ResolveFunctionalState(d,out _,out _);
            if(d.ProfileOverrides.HasAny)diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneManagerDefaultFunctionalOverrides,$"Functional > Default uses project profile overrides on top of {d.ProviderId}/{defaultIndoor.ProfileId}: {d.ProfileOverrides.Signature}."));
        }
        catch(Exception ex){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneManagerDefaultFunctionalUnresolved,$"Functional > Default is unresolved: {ex.Message}"));}
        var solarThermal=EawDataAccess.ContractList<EawSolarThermalSystem>(da,1);
        var photovoltaic=EawDataAccess.ContractList<EawPhotovoltaicSystem>(da,2);
        foreach(var item in solarThermal.Cast<EawContractValue>().Concat(photovoltaic))
            if(item.IsPlaceholder)diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneManagerRenewablePlaceholder,$"Connected renewable object '{item.ContractTypeId}' is a placeholder."));
        // Stage 6E.4 — explicitly authored external networks are immutable Zone Manager static data.
        // No default supply is synthesized merely because a heating preset says DISTRICT_HEATING.
        var rawDistrict=EawDataAccess.ObjectList(da,4).Select(ZoneAssignmentComponentHelpers.Unwrap).ToArray();
        if(rawDistrict.Any(x=>x is not IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract))
            throw new InvalidOperationException("EN45-6E4-AUTHORING_TYPE: District Networks accepts frozen EN15316-4-5 contracts only");
        var districtNetworks=ParseDistrictNetworkAuthoring(_districtNetworkAuthoringJson).Concat(
            rawDistrict.Cast<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract>()).ToArray();
        foreach(var network in districtNetworks)
            IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyValidator.Validate(network);
        // Many independently metered zones may legitimately share the SAME physical
        // district energy system and external network. Only the physical building
        // meter ID must be globally unique; do NOT reject repeated network IDs.
        if(districtNetworks.GroupBy(x=>x.Authoring.BuildingDeliveryMeterId,StringComparer.Ordinal).Any(g=>g.Count()>1))
            throw new InvalidOperationException("EN45-6E4-DUPLICATE_METER: every physical building meter has one frozen Zone Manager owner");
        var installed=Params.Input.Count>6?ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,6)):null;
        IReadOnlyList<EawChpSystem> cogeneration=installed switch
        {
            EawChpSystemGoo wrapper=>[wrapper.Value],
            EawChpSystem system=>[system],
            _=>[]
        };
        if(cogeneration.Any(x=>x.IsPlaceholder || x.Data?.Plant is null))
            throw new InvalidOperationException("Installed CHP requires a complete heat-led operating declaration.");
        var defaultSystems=BuildDefaultSystems(solarThermal,photovoltaic) with {
            Chp=cogeneration,
            FrozenDistrictEnergyNetworks=Array.AsReadOnly(districtNetworks)
        };
        defaultSystems=defaultSystems with {
            ValueFingerprint=EawFingerprint.Of(new{Base=defaultSystems.ValueFingerprint,
                DistrictNetworks=districtNetworks.Select(n=>n.Authoring).ToArray()})
        };
        if(cogeneration.Count>0)
            defaultSystems=defaultSystems with {ValueFingerprint=EawFingerprint.Of(new {defaultSystems.ValueFingerprint,cogeneration})};
        if(defaultAhuProjectionInvalid)defaultSystems=defaultSystems with{IsPlaceholder=true};
        if(defaultState.HourlyAhuSections is not null)
        {
            try
            {
                _=AhuNormativeProjection.Resolve(AhuAuthoring.Read(defaultState.HourlyAhuSections),defaultState.VentHumidifier,defaultState.VentAirHeating);
                defaultSystems=AhuAuthoring.Apply(defaultSystems,AhuAuthoring.Read(defaultState.HourlyAhuSections),defaultState.VentHeatingSupplyTemperatureLimit,defaultState.VentCoolingSupplyTemperatureLimit,defaultState.Ventilation!="NATURAL",known,defaultState.StableId);
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException or JsonException)
            { diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuPhysicalAuthoringFailed,e.Message));defaultSystems=defaultSystems with{IsPlaceholder=true}; }
        }
        if(AhuSourceRegistry.Present(defaultSystems.PhysicalProfileSources))
        {
            try{defaultSystems=AhuSourceRegistry.BindFanOwners(defaultSystems,known,defaultState.StableId);}
            catch(InvalidOperationException e){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuFanAuthoringFailed,e.Message));defaultSystems=defaultSystems with{IsPlaceholder=true};}
        }
        var ahuIssues=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.InspectZoneManagerInventory(
            defaultSystems.NativeAhus,defaultSystems.NativeAirNetworks,defaultSystems.NativeCo2Zones,known);
        foreach(var issue in ahuIssues)diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-E5B-AHU-DRAFT",issue));
        try {ProfileAuthoring.ValidateAuthoring(defaultSystems.PhysicalProfileSources,known,defaultSystems.NativeAhus,ProfileCylinderChoices());}
        catch(InvalidOperationException e){diagnostics.Add(EawDiagnosticsFactory.Error("EAW-E5C3-PROFILES",e.Message));defaultSystems=defaultSystems with {IsPlaceholder=true};}
        try {HydroAuthoring.Validate(defaultSystems.StaticHydronicEquipment,ActiveMultiEmitterGraph(),ActivePhysicalStorage()?.Units??[],known);}
        catch(InvalidOperationException e){diagnostics.Add(EawDiagnosticsFactory.Error("EAW-E5B3-HYDRONIC",e.Message));defaultSystems=defaultSystems with {IsPlaceholder=true};}
        try {EnvAuthoring.Validate(defaultSystems.StaticEnvironmentalEquipment,known,defaultSystems.NativeAhus,ActiveMultiEmitterGraph());}
        catch(InvalidOperationException e){diagnostics.Add(EawDiagnosticsFactory.Error("EAW-E5B2-ENVIRONMENT",e.Message));defaultSystems=defaultSystems with {IsPlaceholder=true};}
        _ref14d2BaseSystems=defaultSystems;_ref14d2BaseIndoor=defaultIndoor;
        var resolution=ZoneAssignmentRuntime.Resolve(_model,defaultIndoor,defaultSystems,null,Array.Empty<EawZoneOverride>(),bindings,sysBindings,_buildingN50Override,_zoneProfileOverrides);
        diagnostics.AddRange(resolution.Diagnostics);
        _plan=resolution.Plan;
        var multi=ActiveMultiEmitterGraph();
        if(multi.Terminals.Length>0||multi.Circuits.Length>0)
        {
            var preview=resolution.Ready?ResolveMultiEmitter(_plan):new MultiEmitterAuthoring.Projection([], ["Accepted zone assignment unresolved; no terminal instances projected."]);
            _plan=_plan with { MultiEmitterGraph=multi,MultiEmitterProjection=preview,MultiEmitterFingerprint=EawFingerprint.Of(new{Graph=multi,Projection=preview}) };
            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EmitterDraftNotAdmitted,$"Multi-emitter authoring: {preview.Instances.Length} per-zone terminal instances; {preview.Issues.Length} incomplete declarations. NOT used by accepted Calculate; existing source-path equipment remains authoritative."));
            foreach(var issue in preview.Issues)diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EmitterDraftIssue,issue));
            AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"R7F2 multi-emitter/circuit authoring is configuration only; see Calculation scope for admission.");
        }
        var admission=InspectEquipmentAdmission(_plan,multi,_plan.MultiEmitterProjection??new MultiEmitterAuthoring.Projection([],[]));
        // R7F4: once a different resolved snapshot is seen, an old approval cannot revive.
        if(!admission.AcceptedOnlyAcknowledged)_acceptedOnlyFingerprint="";
        _plan=_plan with {EquipmentAdmissionSnapshot=admission};
        if(admission.HasDraft&&admission.AuthoredGraph is {} hydronicGraph&&admission.AuthoredProjection is {} hydronicProjection&&_plan.CanonicalH505xNumericalAdapter is {} national)
        {
            var comparison=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicEquipmentContracts.CompareNationalHeating(hydronicGraph,hydronicProjection.Instances,national.FinalHeatingDhwDefinitions??national.HeatingDhwDefinitions);
            foreach(var row in comparison.Where(x=>!x.Comparable||!x.EmitterClassMatches||!x.TemperaturesMatch))
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.TerminalBindingComparison,$"{row.ZoneId}: {row.Reason}; class-match={row.EmitterClassMatches}; design-temperature-match={row.TemperaturesMatch}. No production route changed."));
        }

        if(admission.HasDraft&&admission.Issues.Length==0&&admission.CanonicalDraft?.Model is {} installedModel&&_plan.CanonicalH505xNumericalAdapter is {} installedNational)
        {
            try {
                var installedBindings=IVANCALC.Eaw.Grasshopper.Runtime.Generation.InstalledEquipmentContracts.CompareNational(admission,installedModel,installedNational.FinalHeatingDhwDefinitions??installedNational.HeatingDhwDefinitions);
                foreach(var binding in installedBindings.Where(x=>!x.IdentityMatched))
                    diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentIdentityBinding,$"{binding.ZoneId}/{binding.Role}: {binding.Detail}. No energy allocation inferred."));
                var nationalRows=installedNational.FinalHeatingDhwDefinitions??installedNational.HeatingDhwDefinitions;
                var references=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CrossMethodEquipmentProjection.Capture(nationalRows);
                var projections=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CrossMethodEquipmentProjection.Project(admission,installedModel,nationalRows,references);
                foreach(var projection in projections.Where(x=>x.Receipts.Count>0))
                    diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalParameterProjection,$"{projection.Candidate.ZoneId.Value}: {projection.Receipts.Count} physical parameters projected to non-admitted candidate; accepted source remains unchanged."));
                foreach(var projection in projections)
                    foreach(var issue in projection.Issues)
                        diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.PhysicalParameterProjection,$"{projection.Candidate.ZoneId.Value}: {issue}"));
            } catch(InvalidOperationException e){diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentIdentityBinding,e.Message));}
        }

        // Always materialize one capacity policy per zone and per service.
        // The former ideal/actual selection is removed from Zone Manager.
        {
            var frozen=ResolveZoneHvacLimits(_plan);
            _plan=_plan with
            {
                LegacyActualHourlyRequested=true, // compatibility marker only
                ZoneHvacLimits=frozen,
                ValueFingerprint=EawFingerprint.Of(new { Base=_plan.ValueFingerprint,Policy="R7G_UNIFIED",Limits=frozen.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Value).ToArray() }),
            };
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.HourlyZoneCapacityPolicy,$"HOURLY_EPW: {frozen.Count} zones; Not installed=0 W; installed with no rated emitter=1,000,000 W numerical ceiling; installed with rated power=declared W."));
        }
        if(admission.HasDraft && resolution.Ready)
        {
            try
            {
                var graph=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(_plan,_plan.ModelId);
                _plan=_plan with {BuildingOwnershipView=graph.Ownership, ValueFingerprint=EawFingerprint.Of(new{_plan.ValueFingerprint,BuildingGraph=graph.Fingerprint})};
                foreach(var receipt in graph.PlantCapacity)
                {
                    var message=$"{receipt.PlantId}/{receipt.Service}: zone emitter sum {receipt.EmitterRatedWatts:R} W; plant rating {receipt.GeneratorRatedWatts?.ToString("R")??"UNRESOLVED"} W; {receipt.Status}. {receipt.Detail}";
                    diagnostics.Add(receipt.Status==IVANCALC.Eaw.Grasshopper.Runtime.Generation.PlantCapacity.State.Sufficient?EawDiagnosticsFactory.Info(DiagnosticCodes.EquipmentCapacityIssue,message):EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentCapacityIssue,message));
                }
            }
            catch(InvalidOperationException e){diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentOwnershipFailed,e.Message));}
        }
        if(admission.HasDraft)
        {
            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentAdmissionStatus,admission.Status));
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.EquipmentActiveDraft,admission.DraftExplanation(20)));
            foreach(var issue in (admission.CanonicalDraft?.Issues??admission.Issues))diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentOwnershipIssue,issue));
            AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,admission.Status);
        }
        if(!resolution.Ready)AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Zone Manager Assignment Plan is fail-closed. Inspect Diagnostics before EPB Model.");

        var activeFunctional=ActiveFunctionalState();
        var activeSystem=ActiveSystemState();
        var selected=IsSystemMode
            ? (activeSystem?.ZoneIds.ToHashSet(StringComparer.Ordinal)??new HashSet<string>(StringComparer.Ordinal))
            : (activeFunctional?.ZoneIds.ToHashSet(StringComparer.Ordinal)??new HashSet<string>(StringComparer.Ordinal));
        _effectiveSelection=selected;
        _visible=all.Where(MatchesFilter).ToArray();
        var selectedRefs=all.Where(x=>selected.Contains(x.ZoneId)).ToArray();
        var compatibilitySet=IsSystemMode&&activeSystem is not null
            ? _resolvedSystemSets.First(x=>x.Name==activeSystem.Name)
            : !IsSystemMode&&activeFunctional is not null
                ? _resolvedSets.First(x=>x.Name==activeFunctional.Name)
                : new EawZoneSet("Zone Manager: no active set",EawFingerprint.Of(new{_model.ModelId}),false){ModelId=_model.ModelId,Name="NONE",Source="ZONE_MANAGER"};
        var unassigned=new EawZoneSet("UNASSIGNED: 0",EawFingerprint.Of(new{_model.ModelId,Ids=Array.Empty<string>()}),false){ModelId=_model.ModelId,Name="UNASSIGNED",ZoneIds=Array.Empty<string>(),Zones=Array.Empty<EawZoneReference>(),Source="ZONE_MANAGER_FUNCTIONAL_DEFAULT"};
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneManagerSetsResolved,$"Functional sets={_sets.Count} including mandatory Default; system sets={_systemSets.Count} including mandatory Default; custom use bindings={bindings.Count}; custom system bindings={sysBindings.Count}; plan-ready={resolution.Ready}."));

        var authoredHebStudy=HebStudyAuthoringComponent.Optional<IVANCALC.Eaw.Orchestration.EawHebStudy>(da,InputIndex("HEB Study"));
        if(authoredHebStudy is null && Params.Input[InputIndex("HEB Study")].Sources.Count>0)throw new InvalidOperationException("Connected HEB Study produced no typed data.");
        _plan=HebAuthoringRuntime.Attach(_plan,authoredHebStudy);
        var equipment=installed as IVANCALC.Eaw.Orchestration.H5056InstalledPhysicalSelection;
        if(installed is not null && equipment is null && cogeneration.Count==0)
            throw new InvalidOperationException("Expected a typed installed physical selection or heat-led CHP.");
        var shared=Params.Input.Count>InputIndex("Shared Monthly Equipment")?HebStudyAuthoringComponent.Optional<IVANCALC.Eaw.Orchestration.H5056SharedMonthlyPlan>(da,InputIndex("Shared Monthly Equipment")):null;
        bool externalEquipment=Params.Input.Count>InputIndex("Installed Physical Equipment")&&Params.Input[InputIndex("Installed Physical Equipment")].Sources.Count>0;
        bool externalShared=Params.Input.Count>InputIndex("Shared Monthly Equipment")&&Params.Input[InputIndex("Shared Monthly Equipment")].Sources.Count>0;
        if(equipment is null&&externalEquipment&&cogeneration.Count==0)throw new InvalidOperationException("Connected Installed Physical Equipment produced no typed data.");
        if(shared is null&&externalShared)throw new InvalidOperationException("Connected Shared Monthly Equipment produced no typed data.");
        bool saved=!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson);
        if((cogeneration.Count>0&&(saved||shared is not null))||(saved&&(equipment is not null||shared is not null||externalEquipment||externalShared))||(equipment is not null&&shared is not null))throw new InvalidOperationException("Competing monthly equipment owners; clear one explicitly.");
        bool automatic=false;
        bool hasAutomatic=Params.Input.Count>InputIndex("Automatic Reference Topology")&&da.GetData(InputIndex("Automatic Reference Topology"),ref automatic);
        if(!hasAutomatic&&Params.Input.Count>InputIndex("Automatic Reference Topology")&&Params.Input[InputIndex("Automatic Reference Topology")].Sources.Count>0)throw new InvalidOperationException("Connected Automatic Reference Topology produced no boolean data.");
        _plan=CanonicalEquipment.AttachLegacy(_plan,saved?_installedMonthlyEquipmentJson:null,equipment,shared,hasAutomatic?automatic:null);
        if(_ref14c4AirAllocations.Length>0)_plan=_plan with{AirTerminalAllocations=_ref14c4AirAllocations,ValueFingerprint=EawFingerprint.Of(new{Base=_plan.ValueFingerprint,TerminalAllocations=_ref14c4AirAllocations})};
        // A shared district connection must have its one physical nameplate and zone allocation
        // resolved before attaching a potable outlet referencing that same source.
        bool districtSharedAttached=false;
        if(!_plan.IsPlaceholder && _systemSets.Count==1 && _plan.Systems is {} districtSystems && AhuSharedHeating.IsPhysicalRatingApplicable(districtSystems) &&
            HeatingCoil.IsDistrictImport(districtSystems.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single()) &&
            districtSystems.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().ServesDhw)
        {
            try{_plan=AhuSharedHeating.Attach(_plan,defaultState.SharedHourlyHeatingNominal,defaultState.SharedHourlyHeatingWeights);districtSharedAttached=true;}
            catch(Exception e) when(e is ArgumentException or InvalidOperationException){_plan=_plan with{IsPlaceholder=true};diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.DistrictSourceAuthoringFailed,e.Message));}
        }
        if(defaultState.DirectDhwInventoryJson is {} potable && defaultState.Dhw=="SAME_AS_HEATING")
        {
            try
            {
                _plan=DhwAuthoring.Attach(_plan,potable);
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SharedPotableDhwAuthored,"Direct shared potable demand authored; optional external once-through pipe; monthly normative demand unchanged. External circulation requires matching explicit loop contract."));
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException)
            {
                _plan=_plan with{IsPlaceholder=true};
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SharedPotableDhwAuthoringHold,e.Message));
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);
            }
        }
        if(defaultState.Dhw==IndependentDhwSystems.Mode)
        {
            try
            {
                if(string.IsNullOrWhiteSpace(defaultState.DirectDhwInventoryJson))throw new InvalidOperationException("Independent DHW generator and demand not declared");
                _plan=IndependentDhwSystems.Attach(_plan,defaultState.DirectDhwInventoryJson);
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.IndependentElectricDhwAuthored,"Independent direct electric physical DHW; separate generator rating and carrier; H5056 adapter HOLD."));
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException)
            { _plan=_plan with{IsPlaceholder=true};diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.IndependentElectricDhwAuthoringHold,e.Message));AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message); }
        }
        if(!string.IsNullOrWhiteSpace(defaultState.SharedCoolingInventoryJson) && defaultState.Cooling is ("WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION"))
        {
            try
            {
                if(_systemSets.Count!=1)throw new InvalidOperationException("Shared cooling requires one default system owner.");
                if(FanCoilAuthoring.IsDeclaration(defaultState.SharedCoolingInventoryJson))
                    _plan=FanCoilAuthoring.Attach(_plan,FanCoilAuthoring.Parse(defaultState.SharedCoolingInventoryJson));
                else
                {
                    if(defaultState.Cooling!="WATER_COOLED_CENTRAL_COMPRESSION"||defaultState.CoolingEquipment is not null)throw new InvalidOperationException("Dry shared cooling requires central water cooling without competing overrides.");
                    _plan=SharedCoolingAuthoring.Attach(_plan,SharedCoolingAuthoring.Parse(defaultState.SharedCoolingInventoryJson));
                }
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SharedPhysicalChillerAuthored,"One building-owned physical chiller; original H5058 use partitions retained; calculation admission HOLD for new fan coil declarations."));
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException)
            { _plan=_plan with{IsPlaceholder=true};diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SharedPhysicalChillerAuthoringHold,e.Message));AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message); }
        }
        if(_plan.Systems is {PassiveAhuCoupling:true} ahuSystems&&!_plan.IsPlaceholder)
        {
            try{
                if(!districtSharedAttached && _systemSets.Count==1 && AhuSharedHeating.IsPhysicalRatingApplicable(ahuSystems))
                    _plan=AhuSharedHeating.Attach(_plan,defaultState.SharedHourlyHeatingNominal,defaultState.SharedHourlyHeatingWeights);
                AhuAuthoring.ValidateConnectedSections(_plan.Systems!);
                var coolingProjection=CoolingProjection.Resolve(_plan.Systems!,AhuAuthoring.Read(defaultState.HourlyAhuSections));
                if(coolingProjection is not null){var projectedSystems=_plan.Systems! with{AhuMonthlyCooling=coolingProjection,ValueFingerprint=EawFingerprint.Of(new{Base=_plan.Systems!.ValueFingerprint,coolingProjection})};_plan=_plan with{Systems=projectedSystems,ValueFingerprint=EawFingerprint.Of(new{Base=_plan.ValueFingerprint,coolingProjection})};}

                AhuNormativeProjection.ValidateResolvedOwner(_plan,AhuNormativeProjection.Resolve(AhuAuthoring.Read(defaultState.HourlyAhuSections),defaultState.VentHumidifier,defaultState.VentAirHeating));
                if(_plan.Systems!.Rlt.Any(x=>x.Data?.CanonicalSharedProcessProjection==true))
                {
                    var installation=AhuHeatingSources.Read(defaultState.SharedHeatingInstallation);
                    if(installation is not null&&defaultState.HeatingSupplyControl!="SOURCE_DEFINED")installation=installation with{SupplyControlSource="COMPETING_HOURLY_CONTROL"};
                    var heatingSources=AhuMonthlySources.Resolve(_plan.Systems,installation);
                    var projectedSystems=_plan.Systems with{AhuMonthlyHeatingSources=heatingSources,ValueFingerprint=EawFingerprint.Of(new{Base=_plan.Systems.ValueFingerprint,heatingSources})};
                    _plan=_plan with{Systems=projectedSystems,ValueFingerprint=EawFingerprint.Of(new{Base=_plan.ValueFingerprint,heatingSources})};
                    diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.MonthlyHeatingSourceHold,heatingSources.HoldMessage));
                }
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException)
            { diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuConnectionFailed,e.Message));_plan=_plan with{IsPlaceholder=true}; }
        }
        if(!_plan.IsPlaceholder&&_plan.Systems is {} groupSystems&&AhuSourceRegistry.Present(groupSystems.PhysicalProfileSources))
        {
            try{
                if(!districtSharedAttached && _systemSets.Count==1 && AhuSharedHeating.IsPhysicalRatingApplicable(groupSystems))
                    _plan=AhuSharedHeating.Attach(_plan,defaultState.SharedHourlyHeatingNominal,defaultState.SharedHourlyHeatingWeights);
                _=AhuSourceRegistry.ValidateAuthoringResolved(_plan.Systems!,_plan.Rows.Select(z=>z.ZoneId).ToArray());
                _=AhuNormativeProjection.BindOrdinaryOwners(_plan.Systems!);
                _plan=ZoneAssignmentRuntime.FinalizeGroupedStaticContext(_model,_plan,diagnostics,sysBindings,defaultSystems);
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.MultiAhuOwnerRosterResolved,"Multi-AHU owner-keyed source roster resolved; ordinary hourly admission is checked by EPB Model and Calculate. National settlement remains HOLD."));}
            catch(Exception e) when(e is ArgumentException or InvalidOperationException){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.MultiAhuOwnerRosterResolved,e.Message));_plan=_plan with{IsPlaceholder=true};}
        }
        if(!string.IsNullOrWhiteSpace(_ordinaryDistrictEvidenceJson)&&!_plan.IsPlaceholder)
        {
            try
            {
                var evidence=ReadOrdinaryDistrictDraft()!;
                DistrictBoundaryAuthoring.Validate(_plan,evidence);
                _plan=_plan with{OrdinaryDistrictEvidence=evidence.Freeze(),ValueFingerprint=EawFingerprint.Of(new{Base=_plan.ValueFingerprint,District=evidence})};
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException or JsonException)
            {
                // Preserve stale data and keep the editor accessible for repair; the model must
                // never silently fall through to a competing owner.
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.DistrictBoundaryInvalid,e.Message));
                _plan=_plan with{OrdinaryDistrictEvidenceHold=e.Message,ValueFingerprint=EawFingerprint.Of(new{Base=_plan.ValueFingerprint,InvalidDistrict=_ordinaryDistrictEvidenceJson})};
            }
        }
        _ref14dSnapshotCurrent=!_plan.IsPlaceholder&&resolution.Ready;
        da.SetData(0,_plan);
        da.SetDataList(1,all);
        da.SetDataList(2,selectedRefs);
        da.SetData(3,compatibilitySet);
        da.SetData(4,BuildTable(_visible,selected));
        var defaultSystem=_systemSets.First(x=>x.IsDefault);
        var mixRows=BuildingMixRows();var mixTarget=mixRows.Sum(x=>x.TargetPercent);var mixActual=mixRows.Sum(x=>x.ActualPercent);
        da.SetData(5,$"Model={_model.ModelId}\nZones={all.Length}\nFunctional Sets={_sets.Count} (Default mandatory)\nSystem Sets={_systemSets.Count} (Default mandatory)\nFunctional Default=AT2025/{_sets.First(x=>x.IsDefault).ProfileId}\nSystems Default=Heating: {SystemPresetCatalog.DisplayName(defaultSystem.Heating)}; Cooling: {SystemPresetCatalog.DisplayName(defaultSystem.Cooling)}; Ventilation: {SystemPresetCatalog.DisplayName(defaultSystem.Ventilation)}; DHW: {SystemPresetCatalog.DisplayName(defaultSystem.Dhw)}; SolarThermal={solarThermal.Count}; PV={photovoltaic.Count}\nActive={(IsSystemMode?activeSystem?.Name:activeFunctional?.Name)??"—"}\nMode={_managerMode}\nFunctional Workspace={_functionalWorkspace}\nBuilding Mix={mixRows.Count} profile(s); target total={mixTarget:0.###}%; actual covered={mixActual:0.###}% (floor-area weighted)\nView={_view}\nPreview View={_previewView}\nFilter={_filterScope} / {_filterMode}\nAssignment Plan={(resolution.Ready&&!_plan.IsPlaceholder?"READY":"FAIL-CLOSED")}");
        da.SetDataList(6,_resolvedSets);
        da.SetDataList(7,bindings);
        da.SetData(8,unassigned);
        da.SetData(9,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Zone Manager",diagnostics)));
        da.SetDataList(10,_resolvedSystemSets);
        da.SetDataList(11,sysBindings);
        da.SetDataList(12,districtNetworks);
#if !GRASSHOPPER_STUBS
        BuildPreview(!string.Equals(_previewView,"None",StringComparison.OrdinalIgnoreCase),selected);
#endif
    }

    private void EnsureDefaults()
    {
        var functional=_sets.FirstOrDefault(x=>x.IsDefault);
        if(functional is null)
        {
            functional=new ManagedFunctionalSetState{Name=DefaultSetName,ProviderId="AT2025",ProfileId=DefaultFunctionalProfile};
            _sets.Insert(0,functional);
        }
        functional.Name=DefaultSetName;
        if(string.IsNullOrWhiteSpace(functional.ProviderId))functional.ProviderId="AT2025";
        if(string.IsNullOrWhiteSpace(functional.ProfileId))functional.ProfileId=DefaultFunctionalProfile;
        if(_buildingMix.Count==0)_buildingMix.Add(new ManagedBuildingMixEntry{ProviderId="AT2025",ProfileId=DefaultFunctionalProfile,ScenarioId=string.Empty,FloorAreaPercent=100d});
        var systems=_systemSets.FirstOrDefault(x=>x.IsDefault);
        if(systems is null)
        {
            systems=new ManagedSystemSetState{Name=DefaultSetName,StableId=SystemSetIdentityFacade.Default,Priority=int.MinValue,Heating=DefaultHeating,Cooling=DefaultCooling,Ventilation=DefaultVentilation,Dhw=DefaultDhwUi};
            _systemSets.Insert(0,systems);
        }
        systems.Name=DefaultSetName;
        systems.StableId=SystemSetIdentityFacade.Default;
        systems.Priority=int.MinValue;
        if(string.IsNullOrWhiteSpace(systems.Heating)||systems.Heating=="INHERIT")systems.Heating=DefaultHeating;
        if(string.IsNullOrWhiteSpace(systems.Cooling)||systems.Cooling=="INHERIT")systems.Cooling=DefaultCooling;
        if(string.IsNullOrWhiteSpace(systems.Ventilation)||systems.Ventilation=="INHERIT")systems.Ventilation=DefaultVentilation;
        if(string.IsNullOrWhiteSpace(systems.Dhw)||systems.Dhw=="INHERIT")systems.Dhw=DefaultDhwUi;
    }
    private void SynchronizeVirtualDefaults(IReadOnlyList<EawZoneReference> all)
    {
        var claimed=_sets.Where(x=>!x.IsDefault).SelectMany(x=>x.ZoneIds).ToHashSet(StringComparer.Ordinal);
        var f=_sets.First(x=>x.IsDefault);f.ZoneIds.Clear();foreach(var z in all.Where(x=>!claimed.Contains(x.ZoneId)))f.ZoneIds.Add(z.ZoneId);
        var s=_systemSets.First(x=>x.IsDefault);s.ZoneIds.Clear();foreach(var z in all)s.ZoneIds.Add(z.ZoneId);
    }
    private EawUseContextDefinition ResolveFunctionalSource(
        ManagedFunctionalSetState state,
        out UsageProfileOverrides authoredOverrides,
        out string sourceProvider,
        out string sourceProfile,
        out string sourceScenario,
        out string provenance,
        out IReadOnlyList<string> capabilities)
    {
        if(string.Equals(state.ProviderId,"PROJECT",StringComparison.Ordinal))
        {
            var project=_projectProfiles.FirstOrDefault(x=>string.Equals(x.Name,state.ProfileId,StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"Project profile '{state.ProfileId}' no longer exists.");
            sourceProvider=project.BaseProviderId;sourceProfile=project.BaseProfileId;sourceScenario=project.BaseScenarioId;
            authoredOverrides=project.Overrides;
            var projectSia=BuildSiaResolverOverrides(sourceProvider,project.SiaOverrides,authoredOverrides);
            var source=IndoorConditionsProviders.Resolve(sourceProvider,sourceProfile,sourceScenario,projectSia,out provenance,out capabilities);
            provenance += $"|PROJECT_PROFILE:{project.Name}|BASE:{sourceProvider}/{sourceProfile}{(string.IsNullOrWhiteSpace(sourceScenario)?string.Empty:"/"+sourceScenario)}";
            capabilities=capabilities.Concat(new[]{"PROJECT_PROFILE"}).Distinct(StringComparer.Ordinal).ToArray();
            return source;
        }
        sourceProvider=state.ProviderId;sourceProfile=state.ProfileId;sourceScenario=state.ScenarioId;
        authoredOverrides=state.ProfileOverrides;
        var sia=BuildSiaResolverOverrides(sourceProvider,state.SiaOverrides,authoredOverrides);
        return IndoorConditionsProviders.Resolve(sourceProvider,sourceProfile,sourceScenario,sia,out provenance,out capabilities);
    }

    private static Sia2024CanonicalOverrides? BuildSiaResolverOverrides(string provider,Sia2024CanonicalOverrides authored,UsageProfileOverrides common)
    {
        if(!string.Equals(provider,"SIA2024",StringComparison.OrdinalIgnoreCase))return null;
        var o=authored?.Clone()??new Sia2024CanonicalOverrides();
        void S(string path,double? value){if(value.HasValue)o.Scalars[path]=value.Value;}
        void V(string path,IReadOnlyList<double>? values){if(values is not null)o.Vectors[path]=values.ToArray();}
        S("climate.design_temperature.heating_case",common.HeatingSetpointCelsius);
        S("climate.design_temperature.cooling_case",common.CoolingSetpointCelsius);
        S("people.area_per_person",common.OccupancyAreaSquareMetresPerPerson);
        S("equipment.electrical_power_equipment",common.EquipmentPowerWattsPerSquareMetre);
        S("equipment.process_systems_power",common.ProcessPowerWattsPerSquareMetre);
        S("lighting.illuminance",common.LightingTargetLux??common.MaintainedIlluminanceLux);
        V("people.schedule_occupancy",common.Occupancy24);V("equipment.schedule_equipment",common.Equipment24);V("calendar.monthly_simultaneous_profile",common.MonthlyScheduleModifiers);
        return o.HasAny?o:null;
    }

    private Sia2024CanonicalOverrides EffectiveSiaOverrides(ManagedFunctionalSetState state)
        => string.Equals(state.ProviderId,"PROJECT",StringComparison.Ordinal)
            ? _projectProfiles.FirstOrDefault(x=>string.Equals(x.Name,state.ProfileId,StringComparison.Ordinal))?.SiaOverrides??new Sia2024CanonicalOverrides()
            : state.SiaOverrides;

    private void SetEffectiveSiaOverrides(ManagedFunctionalSetState state,Sia2024CanonicalOverrides overrides)
    {
        if(string.Equals(state.ProviderId,"PROJECT",StringComparison.Ordinal))
        {
            var project=_projectProfiles.FirstOrDefault(x=>string.Equals(x.Name,state.ProfileId,StringComparison.Ordinal))??throw new InvalidOperationException($"Project profile '{state.ProfileId}' no longer exists.");
            project.SiaOverrides=overrides;return;
        }
        state.SiaOverrides=overrides;
    }

    private UsageProfileOverrides EffectiveProfileOverrides(ManagedFunctionalSetState state)
        => string.Equals(state.ProviderId,"PROJECT",StringComparison.Ordinal)
            ? _projectProfiles.FirstOrDefault(x=>string.Equals(x.Name,state.ProfileId,StringComparison.Ordinal))?.Overrides??new UsageProfileOverrides()
            : state.ProfileOverrides;

    private void SetEffectiveProfileOverrides(ManagedFunctionalSetState state,UsageProfileOverrides overrides)
    {
        if(string.Equals(state.ProviderId,"PROJECT",StringComparison.Ordinal))
        {
            var project=_projectProfiles.FirstOrDefault(x=>string.Equals(x.Name,state.ProfileId,StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"Project profile '{state.ProfileId}' no longer exists.");
            project.Overrides=overrides;
            return;
        }
        state.ProfileOverrides=overrides;
    }

    private EawUseContextDefinition ResolveFunctionalState(ManagedFunctionalSetState state,out string provenance,out IReadOnlyList<string> capabilities)
    {
        var source=ResolveFunctionalSource(state,out var overrides,out _,out _,out _,out provenance,out capabilities);
        var effective=IndoorConditionsProviders.ApplyOverrides(source,overrides);
        if(overrides.HasAny)
        {
            provenance += $"|ZONE_MANAGER_PROJECT_PROFILE_OVERRIDE:{overrides.Signature}";
            capabilities=capabilities.Concat(new[]{"PROJECT_PROFILE_OVERRIDES"}).Distinct(StringComparer.Ordinal).ToArray();
        }
        return effective;
    }

    private EawBuildingSystems BuildDefaultSystems(IReadOnlyList<EawSolarThermalSystem> solarThermal,IReadOnlyList<EawPhotovoltaicSystem> photovoltaic)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var h=DefaultSelection("Heating",state.Heating);
        var c=DefaultSelection("Cooling",state.Cooling);
        var v=DefaultSelection("Ventilation",state.Ventilation);
        var d=DefaultDhwSelection(state.Dhw);
        var localDhw=state.Dhw==LocalElectricDhwAuthoring.Mode?LocalElectricDhwAuthoring.Materialize(state.DirectDhwInventoryJson,EnvironmentZoneChoices()):Array.Empty<EawDhwSystem>();
        var selections=new EawSystemsSelectionSet(h,c,v,d);
        var result=new EawBuildingSystems(
            $"Zone Manager Systems > Default: Heating={SystemPresetCatalog.DisplayName(state.Heating)}; Cooling={SystemPresetCatalog.DisplayName(state.Cooling)}; Ventilation={SystemPresetCatalog.DisplayName(state.Ventilation)}; DHW={SystemPresetCatalog.DisplayName(state.Dhw)}; SolarThermal={solarThermal.Count}; PV={photovoltaic.Count}",
            EawFingerprint.Of(new{Selections=selections,DeviceInventory=state.PhysicalDeviceInventoryJson,PhysicalPumpInventory=state.PhysicalPumpInventoryJson,HydraulicControls=state.HydraulicInventoryJson,PumpRouting=state.PumpRoutingInventoryJson,NativeAhu=state.NativeAhuInventoryJson,NativeCo2=state.NativeCo2ZoneInventoryJson,NativeNetwork=state.NativeAirNetworkInventoryJson,HeatBasis=state.PhysicalHeatBasisPolicy,Solar=solarThermal.Select(x=>x.ValueFingerprint).ToArray(),Pv=photovoltaic.Select(x=>x.ValueFingerprint).ToArray()}),false)
        {
            StaticEnvironmentalEquipment=EnvAuthoring.Parse(state.StaticEnvironmentalEquipmentJson),
            StaticHydronicEquipment=HydroAuthoring.Parse(state.StaticHydronicEquipmentJson),
            PhysicalProfileSources=ProfileAuthoring.Parse(state.PhysicalProfileSourcesJson),
            NativeAhus=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(state.NativeAhuInventoryJson),
            NativeCo2Zones=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport.ParseZoneManagerZones(state.NativeCo2ZoneInventoryJson),
            NativeAirNetworks=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.ParseZoneManagerInventory(state.NativeAirNetworkInventoryJson),
            FrozenPumps=FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(
                state.PhysicalPumpInventoryJson,state.StableId),
            PumpControls=FrozenTopologyHeatBasisRuntime.ParseZoneManagerR8Hydraulics(
                state.HydraulicInventoryJson,FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(
                state.PhysicalPumpInventoryJson,state.StableId)).Pumps,
            CircuitControls=FrozenTopologyHeatBasisRuntime.ParseZoneManagerR8Hydraulics(
                state.HydraulicInventoryJson,FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(
                state.PhysicalPumpInventoryJson,state.StableId)).Circuits,
            PumpRoutings=FrozenTopologyHeatBasisRuntime.ParseZoneManagerR9PumpRouting(
                state.PumpRoutingInventoryJson,FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(
                state.PhysicalPumpInventoryJson,state.StableId)),
            PhysicalDeviceNodes=FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
                state.PhysicalDeviceInventoryJson,state.StableId),
            PhysicalHeatBasisPolicy=state.PhysicalHeatBasisPolicy,
            TechnicalSystemSelections=selections,
            Dhw=localDhw,
            SolarThermal=solarThermal,
            Photovoltaic=photovoltaic
        };
        if(localDhw.Count>0)result=result with{ValueFingerprint=EawFingerprint.Of(new{Base=result.ValueFingerprint,LocalDhw=localDhw.Select(x=>x.ValueFingerprint).ToArray()})};
        if(result.PhysicalProfileSources is not null)result=result with {ValueFingerprint=EawFingerprint.Of(new{Base=result.ValueFingerprint,FingerprintPhysicalProfileSources = result.PhysicalProfileSources})};
        if(result.StaticHydronicEquipment is not null)result=result with {ValueFingerprint=EawFingerprint.Of(new{Base=result.ValueFingerprint,FingerprintStaticHydronicEquipment = result.StaticHydronicEquipment})};
        return result.StaticEnvironmentalEquipment is null?result:result with {ValueFingerprint=EawFingerprint.Of(new{Base=result.ValueFingerprint,FingerprintStaticEnvironmentalEquipment = result.StaticEnvironmentalEquipment})};
    }
    private static EawSubsystemSelection DefaultDhwSelection(string token)
    {
        token=SystemPresetCatalog.Normalize(token);
        if(token==LocalElectricDhwAuthoring.Mode)return new EawSubsystemSelection("DHW",EawSubsystemAuthoringMode.Custom,null,null,null,LocalElectricDhwAuthoring.Source);
        if(token==IndependentDhwSystems.Mode)return new EawSubsystemSelection("DHW",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"ZONE_MANAGER_DEFAULT:INDEPENDENT_PHYSICAL_PENDING");
        if(SystemPresetCatalog.IsNotInstalled(token))return new EawSubsystemSelection("DHW",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"ZONE_MANAGER_DEFAULT");
        if(token is "SAME_AS_HEATING" or "SHARED_HEATING_GENERATOR")return new EawSubsystemSelection("DHW",EawSubsystemAuthoringMode.PresetReference,DefaultDhwCanonical,null,null,"ZONE_MANAGER_DEFAULT:SAME_AS_HEATING");
        throw new ArgumentException($"Systems > Default has unknown DHW mode '{token}'.");
    }
    private static EawSubsystemSelection DefaultSelection(string service,string token)
    {
        token=SystemPresetCatalog.Normalize(token);
        if(SystemPresetCatalog.IsNotInstalled(token))return new EawSubsystemSelection(service,EawSubsystemAuthoringMode.NotInstalled,null,null,null,"ZONE_MANAGER_DEFAULT");
        var allowed=service switch{"Heating"=>SystemPresetCatalog.HeatingIds,"Cooling"=>SystemPresetCatalog.CoolingIds,"Ventilation"=>SystemPresetCatalog.VentilationIds,_=>throw new ArgumentOutOfRangeException(nameof(service))};
        if(!allowed.Contains(token))throw new ArgumentException($"Systems > Default has unknown {service} preset '{token}'.");
        return new EawSubsystemSelection(service,EawSubsystemAuthoringMode.PresetReference,token,null,null,"ZONE_MANAGER_DEFAULT");
    }
    private EawZoneSet BuildFunctionalSet(ManagedFunctionalSetState state,IReadOnlyList<EawZoneReference> all)
    {
        var zones=all.Where(x=>state.ZoneIds.Contains(x.ZoneId)).ToArray();
        return new EawZoneSet($"{state.Name}: {zones.Length} zones",EawFingerprint.Of(new{_model!.ModelId,state.Name,Ids=zones.Select(x=>x.ZoneId).ToArray()}),false){ModelId=_model!.ModelId,Name=state.Name,ZoneIds=zones.Select(x=>x.ZoneId).ToArray(),Zones=zones,Source=state.IsDefault?"ZONE_MANAGER_FUNCTIONAL_DEFAULT":"ZONE_MANAGER_FUNCTIONAL"};
    }
    private EawZoneSet BuildSystemSet(ManagedSystemSetState state,IReadOnlyList<EawZoneReference> all)
    {
        var zones=all.Where(x=>state.ZoneIds.Contains(x.ZoneId)).ToArray();
        return new EawZoneSet($"{state.Name}: {zones.Length} zones",EawFingerprint.Of(new{_model!.ModelId,state.Name,Ids=zones.Select(x=>x.ZoneId).ToArray()}),false){ModelId=_model!.ModelId,Name=state.Name,ZoneIds=zones.Select(x=>x.ZoneId).ToArray(),Zones=zones,Source=state.IsDefault?"ZONE_MANAGER_SYSTEM_DEFAULT":"ZONE_MANAGER_SYSTEM"};
    }
    private ManagedFunctionalSetState? ActiveFunctionalState()=>_sets.FirstOrDefault(x=>string.Equals(x.Name,_activeSetName,StringComparison.Ordinal));
    private ManagedSystemSetState? _ref17DraftOwner;
    private ManagedSystemSetState? ActiveSystemState()=>_ref17DraftOwner is {} draft&&draft.Name==_activeSystemSetName?draft:_systemSets.FirstOrDefault(x=>string.Equals(x.Name,_activeSystemSetName,StringComparison.Ordinal));
    // Only the explicit HF2 allowlist can execute existing setters against this temporary owner.
    // Do not change _systemSets, the frozen plan, the document or downstream solution until Apply.
    private void InEquipmentDraft(ManagedSystemSetState draft,Action edit)
    {
        if(_ref17DraftOwner is not null)throw new InvalidOperationException("Nested equipment draft scope is not supported.");
        _ref17DraftOwner=draft;
        try{edit();}finally{_ref17DraftOwner=null;}
    }
    private EquipmentEditTransaction<ManagedSystemSetState> BeginEquipmentDraft(ManagedSystemSetState owner)=>new(owner,x=>x.CopyEquipmentDraft(),x=>JsonSerializer.Serialize(x));
    private void PublishEquipmentDraft(EquipmentEditTransaction<ManagedSystemSetState> draft)
    {
        var index=_systemSets.FindIndex(x=>x.StableId==draft.Original.StableId);
        if(index<0)throw new InvalidOperationException("The selected System Set no longer exists.");
        var current=_systemSets[index];
        if(!draft.HasChanges)return;
        draft.Commit(current,next=>{
#if !GRASSHOPPER_STUBS
            RecordUndoEvent("Edit equipment properties");
#endif
            _systemSets[index]=next;
        });
        RefreshSelection();
    }
    private static bool DraftEquipmentProperty(string key)=>key is
        "HeatingEmission" or "CoolingEmission" or "HeatingDistribution" or "CoolingDistribution" or "HeatingControl" or "HeatingAccounting" or
        "HeatingEmitterSubtype" or "CoolingEmitterSubtype" or "HeatingEmitterPower" or "CoolingEmitterPower" or
        "HeatingEmitterReference" or "CoolingEmitterReference" or "HeatingEmitterExponent" or "CoolingEmitterExponent" or
        "HeatingEmitterConvective" or "CoolingEmitterConvective" or "HeatingEmitterSensor" or "CoolingEmitterSensor" or
        "HeatingEmitterControl" or "CoolingEmitterControl" or "HeatingEmitterActuator" or "CoolingEmitterActuator" or
        "HeatingEmitterPBand" or "CoolingEmitterPBand" or "HeatingEmitterIntegralMinutes" or "CoolingEmitterIntegralMinutes" or
        "HeatingEmitterHysteresis" or "CoolingEmitterHysteresis" or
        "HeatingPipeInsulation" or "HeatingBranchInsulation" or "HeatingFittingsInsulated" or "HeatingDistributionLocation" or "HeatingRiserLocation" or
        "HeatingDistributionLength" or "HeatingRiserLength" or "HeatingBranchLength" or "HeatingFlowDesign" or "HeatingReturnDesign" or
        "CoolingDistributionLength" or "CoolingRiserLength" or "CoolingBranchLength" or "CoolingFlowDesign" or "CoolingReturnDesign" or
        "HeatingGeneratorEfficiency" or "HeatingGeneratorMaxAvailable" or "HeatingHeatPumpF0" or "HeatingStorageVolume" or
        "DhwFitting" or "DhwAccounting" or "DhwDistributionLocation" or "DhwInsulation" or "DhwBranchMaterial" or "DhwStorageType" or "DhwStorageLocation" or
        "DhwCirculation" or "DhwConnectionsInsulated" or "DhwDistributionLength" or "DhwRiserLength" or "DhwBranchLength" or "DhwCirculationDistributionLength" or "DhwCirculationRiserLength" or "DhwStorageVolume" or
        "HeatingC4Mode" or "HeatingC4Hydraulics" or "HeatingC4PowerScope" or "HeatingC4StorageOutlet" or "HeatingC4DistributionPlacement" or "HeatingC4Branches" or
        "HeatingC4NominalPower" or "HeatingC4MeanDelta" or "HeatingC4WaterDelta" or "HeatingC4Exponent" or "HeatingC4VolumetricHeatCapacity" or "HeatingC4MaximumFlow" or "HeatingC4DutyFraction" or
        "LightingLuminaire" or "LightingLamp" or "LightingPower" or "LightingOccupancy" or "LightingConstant" or "LightingDimming";
    private void BatchEffectiveEquipmentValues(string section,IReadOnlyDictionary<string,double?> edits)
    {
        if(edits.Count==0)return;
        var owner=RequireBuildingServiceOwner();var draft=BeginEquipmentDraft(owner);
        // Precheck all keys against the committed, resolved source. Each setter retains its domain guards.
        foreach(var key in edits.Keys)if(!CanEditEquipmentProperty(section,key))throw new InvalidOperationException("Property is not editable: "+key);
        draft.Edit(candidate=>InEquipmentDraft(candidate,()=>{foreach(var pair in edits)EditEquipmentProperty(section,pair.Key,pair.Value);}));
        PublishEquipmentDraft(draft);
    }
    private bool IsSystemMode=>string.Equals(_managerMode,"Systems",StringComparison.OrdinalIgnoreCase);
    private void NormalizeActiveSets()
    {
        // Repair11: Default is inactive on a fresh component, but it remains a valid explicit
        // editor selection. Only stale/missing persisted references are normalized to no selection.
        if(_activeSetName is not null&&ActiveFunctionalState() is null)_activeSetName=null;
        if(_activeSystemSetName is not null&&ActiveSystemState() is null)_activeSystemSetName=null;
    }
    private string FunctionalSetFor(string zoneId)=>_sets.FirstOrDefault(x=>!x.IsDefault&&x.ZoneIds.Contains(zoneId))?.Name??DefaultSetName;
    private IReadOnlyList<string> SystemSetNamesFor(string zoneId)
    {
        var names=_systemSets.Where(x=>!x.IsDefault&&x.ZoneIds.Contains(zoneId)).OrderByDescending(x=>x.Priority).ThenBy(x=>x.Name,StringComparer.Ordinal).Select(x=>x.Name).ToList();
        names.Add(DefaultSetName);return names;
    }
    private string SystemSetsFor(string zoneId)=>string.Join("; ",SystemSetNamesFor(zoneId));
    private string SystemSetChipsFor(string zoneId)
    {
        var custom=SystemSetNamesFor(zoneId).Where(x=>x!=DefaultSetName).ToArray();
        if(custom.Length==0)return DefaultSetName;
        if(custom.Length==1)return custom[0];
        if(custom.Length==2)return $"{custom[0]} · {custom[1]}";
        return $"{custom[0]} · {custom[1]} · +{custom.Length-2}";
    }
    private EawZoneAssignmentRow? PlanRow(string zoneId)=>_plan?.Rows.FirstOrDefault(x=>string.Equals(x.ZoneId,zoneId,StringComparison.Ordinal));
    private string ValueFor(EawZoneReference z)=>ValueForView(z,_view);
    private string ValueForView(EawZoneReference z,string view)
    {
        var r=PlanRow(z.ZoneId);
        if(view is "Heating capacity [W]" or "Heating capacity [W/m²]" or "Heating emitter type" or "Cooling capacity [W]" or "Cooling capacity [W/m²]" or "Cooling terminal type")
        {
            var item=EmitterRows(view.StartsWith("Heating",StringComparison.Ordinal)?"Heating":"Cooling",z.ZoneId).SingleOrDefault();
            if(item is null)return "Unresolved";
            if(view.EndsWith("type",StringComparison.Ordinal))return item.Emitter;
            var specific=view.EndsWith("[W/m²]",StringComparison.Ordinal);var value=specific?item.SpecificCapacity:item.Capacity;
            return value is "Unlimited" or "—"?value:value+(specific?" W/m²":" W");
        }
        return view.Trim().ToUpperInvariant() switch
        {
            "FUNCTIONAL SET" or "SET"=>FunctionalSetFor(z.ZoneId),
            "HEATING"=>r?.Heating??"Unresolved",
            "COOLING"=>r?.Cooling??"Unresolved",
            "VENTILATION"=>r?.Ventilation??"Unresolved",
            "LIGHTING"=>r?.Lighting??"Unresolved",
            "HEATING EMISSION"=>PhysicalValue(z.ZoneId,"Heating",x=>x.EmissionIds),
            "HEATING CIRCUIT"=>PhysicalValue(z.ZoneId,"Heating",x=>x.CircuitIds),
            "HEATING PLANT"=>PhysicalValue(z.ZoneId,"Heating",x=>x.PlantIds),
            "HEATING GENERATOR"=>PhysicalValue(z.ZoneId,"Heating",x=>x.GeneratorUnitIds),
            "COOLING EMISSION"=>PhysicalValue(z.ZoneId,"Cooling",x=>x.EmissionIds),
            "COOLING CIRCUIT"=>PhysicalValue(z.ZoneId,"Cooling",x=>x.CircuitIds),
            "COOLING PLANT"=>PhysicalValue(z.ZoneId,"Cooling",x=>x.PlantIds),
            "COOLING GENERATOR"=>PhysicalValue(z.ZoneId,"Cooling",x=>x.GeneratorUnitIds),
            "VENTILATION SYSTEM"=>VentilationPhysicalValue(z.ZoneId,"System"),
            "VENTILATION AIRFLOW"=>VentilationPhysicalValue(z.ZoneId,"Airflow"),
            "VENTILATION HEAT RECOVERY"=>VentilationPhysicalValue(z.ZoneId,"Heat Recovery"),
            "VENTILATION FANS"=>VentilationPhysicalValue(z.ZoneId,"Fans"),
            "VENTILATION AIR TREATMENT"=>VentilationPhysicalValue(z.ZoneId,"Air Treatment"),
            "VENTILATION ADVANCED"=>VentilationPhysicalValue(z.ZoneId,"Advanced"),
            "STOREY"=>$"Storey {z.StoreyIndex}",
            "SOURCE GROUP" or "GROUP"=>string.IsNullOrWhiteSpace(z.SourceGroup)?"Ungrouped":z.SourceGroup,
            _=>r?.UseProfileId??"Unresolved"
        };
    }
    private ManagedSystemSetState? ResolvedSystemState(string zoneId,string service)
    {
        var row=PlanRow(zoneId);if(row is null)return _systemSets.FirstOrDefault(x=>x.IsDefault);
        var source=service switch{"Heating"=>row.HeatingSource,"Cooling"=>row.CoolingSource,"Ventilation"=>row.VentilationSource,_=>string.Empty};
        foreach(var state in _systemSets)
        {
            var expected=$"System Set '{state.Name}' (priority {state.Priority})";
            if(string.Equals(source,expected,StringComparison.Ordinal))return state;
        }
        return _systemSets.FirstOrDefault(x=>x.IsDefault);
    }
    private string VentilationPhysicalValue(string zoneId,string section)
    {
        var state=ResolvedSystemState(zoneId,"Ventilation");if(state is null)return "Unresolved";
        return section switch
        {
            "System"=>SystemPresetCatalog.DisplayName(state.Ventilation),
            "Airflow"=>state.VentAirflowMode=="CUSTOM"?$"{state.VentDesignAirflow?.ToString("0.#")??"—"} m³/h · {state.VentMechanicalCoverage:P0}":$"{PhysicalSystemUiCatalog.Human(state.VentAirflowMode)} · {state.VentMechanicalCoverage:P0}",
            "Heat Recovery"=>state.VentHeatRecoveryMode=="NONE"?"No heat recovery":$"{PhysicalSystemUiCatalog.Human(state.VentHeatRecoveryMode)} · ηT={(state.VentHeatRecoveryTemperatureEfficiency?.ToString("0.##")??"template")}",
            "Fans"=>PhysicalSystemUiCatalog.Human(state.VentFanDefinitionMode),
            "Air Treatment"=>PhysicalSystemUiCatalog.Human(state.VentAirTreatmentMode),
            "Advanced"=>$"Bypass={(state.VentSummerBypass.HasValue?(state.VentSummerBypass.Value?"on":"off"):"template")} · GHE {state.VentGroundHeatExchangerHeating:0.##}/{state.VentGroundHeatExchangerCooling:0.##}",
            _=>SystemPresetCatalog.DisplayName(state.Ventilation)
        };
    }

    private string PhysicalValue(string zoneId,string service,Func<EawZoneTechnicalServiceOwnership,IReadOnlyList<string>> selector)
    {
        var ownership=_plan?.CanonicalTechnicalSystems?.ZoneServices.FirstOrDefault(x=>string.Equals(x.ZoneId.Value,zoneId,StringComparison.Ordinal)&&string.Equals(x.AuthoringService,service,StringComparison.OrdinalIgnoreCase));
        if(ownership is null)return "Unresolved";
        if(ownership.State==EawTechnicalSystemAuthoringState.NotInstalled)return "Not installed";
        var ids=selector(ownership);
        if(ids.Count==0)return FriendlyAuthoringState(ownership.State);
        var values=PhysicalTechnologyForIds(ids).Select(PhysicalSystemUiCatalog.FriendlyTechnology).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return values.Length==0?FriendlyAuthoringState(ownership.State):string.Join(" · ",values);
    }
    private IReadOnlyList<string> PhysicalTechnologyForIds(IReadOnlyList<string> ids)
    {
        if(_plan?.PhysicalSystemEditor is null)return ids;
        var editor=_plan.PhysicalSystemEditor;
        var nodes=editor.Emissions.Concat(editor.Circuits).Concat(editor.Plants).Concat(editor.Generators).ToArray();
        return nodes.Where(x=>ids.Contains(x.Id,StringComparer.Ordinal)).Select(x=>x.TechnologyId).Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();
    }
    private static string FriendlyAuthoringState(EawTechnicalSystemAuthoringState state)=>state switch
    {
        EawTechnicalSystemAuthoringState.CanonicalResolved=>"Resolved",
        EawTechnicalSystemAuthoringState.CanonicalIncomplete=>"Incomplete physical path",
        EawTechnicalSystemAuthoringState.ProviderOnly=>"Provider-owned",
        EawTechnicalSystemAuthoringState.NotInstalled=>"Not installed",
        _=>"Unresolved"
    };
    internal string PhysicalService => IsSystemMode && _systemsWorkspace is "Heating" or "Cooling" or "Ventilation" ? _systemsWorkspace : _view.StartsWith("Ventilation",StringComparison.OrdinalIgnoreCase) ? "Ventilation" : _view.StartsWith("Cooling",StringComparison.OrdinalIgnoreCase) ? "Cooling" : "Heating";
    internal string PhysicalLayerTechnology(string layer)
    {
        if(_plan?.PhysicalSystemEditor is null)return "Unresolved";
        var service=PhysicalService;
        var candidateZones=(IsSystemMode?ActiveSystemState()?.ZoneIds:ActiveFunctionalState()?.ZoneIds)?.ToArray()??Array.Empty<string>();
        if(candidateZones.Length==0)candidateZones=_visible.Select(x=>x.ZoneId).Take(1).ToArray();
        var ownership=_plan.CanonicalTechnicalSystems?.ZoneServices.FirstOrDefault(x=>candidateZones.Contains(x.ZoneId.Value,StringComparer.Ordinal)&&string.Equals(x.AuthoringService,service,StringComparison.OrdinalIgnoreCase));
        if(ownership is null)return "Unresolved";
        IReadOnlyList<string> ids=layer switch{"Emission"=>ownership.EmissionIds,"Circuit"=>ownership.CircuitIds,"Plant"=>ownership.PlantIds,"Generator"=>ownership.GeneratorUnitIds,_=>Array.Empty<string>()};
        if(ids.Count==0)return ownership.State==EawTechnicalSystemAuthoringState.NotInstalled?"Not installed":ownership.State.ToString();
        var editor=_plan.PhysicalSystemEditor;
        var nodes=layer switch{"Emission"=>editor.Emissions,"Circuit"=>editor.Circuits,"Plant"=>editor.Plants,"Generator"=>editor.Generators,_=>Array.Empty<EawPhysicalSystemEditorNode>()};
        var tech=nodes.Where(x=>ids.Contains(x.Id,StringComparer.Ordinal)).Select(x=>x.TechnologyId).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(PhysicalSystemUiCatalog.FriendlyTechnology).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return tech.Length==0?string.Join(" · ",ids.Select(PhysicalSystemUiCatalog.FriendlyTechnology)):string.Join(" · ",tech);
    }
    private string SourceForCurrentView(EawZoneAssignmentRow? r)=>_view.Trim().ToUpperInvariant() switch{"HEATING"=>r?.HeatingSource??"Unresolved","COOLING"=>r?.CoolingSource??"Unresolved","VENTILATION"=>r?.VentilationSource??"Unresolved","LIGHTING"=>r?.LightingSource??"Unresolved",_=>r?.UseSource??"Unresolved"};
    private bool IsUnresolved(EawZoneReference z)
    {
        if(_plan is null||_plan.IsPlaceholder)return true;var value=ValueFor(z).ToUpperInvariant();return value.Contains("UNRESOLVED",StringComparison.Ordinal)||value.Contains("CONFLICT",StringComparison.Ordinal)||value.Contains("UNASSIGNED",StringComparison.Ordinal)||value.Contains("NO PLAN",StringComparison.Ordinal);
    }
    private bool IsUsingDefault(EawZoneReference z)
    {
        if(string.Equals(_filterScope,"Functional",StringComparison.OrdinalIgnoreCase))return FunctionalSetFor(z.ZoneId)==DefaultSetName;
        if(string.Equals(_filterScope,"Systems",StringComparison.OrdinalIgnoreCase))return !SystemSetNamesFor(z.ZoneId).Any(x=>x!=DefaultSetName);
        var source=SourceForCurrentView(PlanRow(z.ZoneId));return source.Contains("Building Default",StringComparison.OrdinalIgnoreCase);
    }
    private bool MatchesFilter(EawZoneReference z)=>_filterMode.ToUpperInvariant() switch{"ASSIGNED"=>!IsUnresolved(z)&&!IsUsingDefault(z),"USING DEFAULT"=>!IsUnresolved(z)&&IsUsingDefault(z),"UNRESOLVED"=>IsUnresolved(z),_=>true};
    private string BuildTable(IEnumerable<EawZoneReference> zones,IReadOnlySet<string> selected)
    {
        var sb=new StringBuilder();sb.AppendLine("Active | Zone | Storey | Functional Set | System Sets | Current View");
        foreach(var z in zones)sb.AppendLine($"{(selected.Contains(z.ZoneId)?"X":" ")} | {z.Name} | {z.StoreyIndex} | {FunctionalSetFor(z.ZoneId)} | {SystemSetsFor(z.ZoneId)} | {ValueFor(z)}");return sb.ToString().TrimEnd();
    }
    private static EawZoneServiceSelection? ManagedService(string service,string token){var parsed=ZoneAssignmentComponentHelpers.ParseService(service,token);return parsed is null?null:parsed with{Source="ZONE_MANAGER_SYSTEM_SET"};}
    private EawPhysicalServiceCustomization? PhysicalCustomization(ManagedSystemSetState state,string service)
    {
        string emission,distribution,control,preset;
        if(string.Equals(service,"Cooling",StringComparison.OrdinalIgnoreCase))
        {
            emission=state.CoolingEmission;distribution=state.CoolingDistribution;control="TEMPLATE";preset=state.Cooling;
        }
        else
        {
            emission=state.HeatingEmission;distribution=state.HeatingDistribution;control=state.HeatingControl;preset=state.Heating;
        }
        string? Value(string x)=>string.IsNullOrWhiteSpace(x)||string.Equals(x,"TEMPLATE",StringComparison.OrdinalIgnoreCase)?null:SystemPresetCatalog.Normalize(x);
        // Keep project overrides when changing preset, but never feed incompatible settings to H505x.
        if(preset=="NOT_INSTALLED" || SystemPresetCatalog.IsNotInstalled(preset))return null;
        if(preset=="INHERIT")
        {
            var baseSystem=_systemSets.FirstOrDefault(x=>x.IsDefault);
            preset=baseSystem is null ? preset : (service=="Cooling"?baseSystem.Cooling:baseSystem.Heating);
        }
        if(preset=="INHERIT" || SystemPresetCatalog.IsNotInstalled(preset))return null;
        string? Compatible(string layer,string raw,string? effectiveEmission)
        {
            var id=Value(raw);
            return id is not null && PhysicalSystemUiCatalog.Capability(service,layer,id,preset,effectiveEmission).Enabled ? id : null;
        }
        var e=Compatible("Emission",emission,null);
        var d=Compatible("Distribution",distribution,e);
        // An explicitly authored AHU branch supplies the physical emitter/circuit identity.
        if(service=="Cooling" && state.IsDefault && state.CoolingEquipment?.RltOnlyBranch is not null && preset=="WATER_COOLED_CENTRAL_COMPRESSION")
        { e="RLT"; d="RLT_CHILLED_WATER"; }
        var ctrl=Compatible("Control",control,e);
        var result=new EawPhysicalServiceCustomization(service,e,d,ctrl,$"ZONE_MANAGER_SYSTEM_SET:{state.Name}")
        {
            CoolingEquipment = service=="Cooling" && state.IsDefault?state.CoolingEquipment:null,
            HeatingAccounting = service=="Heating" && Enum.TryParse<H5056HeatingCostAccountingType>(state.HeatingAccounting,true,out var accounting)?accounting:null,
            HeatingPipeInsulation = service=="Heating" && Enum.TryParse<H5056PipeInsulationRatio>(state.HeatingPipeInsulation,true,out var pipe)?pipe:null,
            HeatingBranchInsulation = service=="Heating" && Enum.TryParse<H5056PipeInsulationRatio>(state.HeatingBranchInsulation,true,out var branchPipe)?branchPipe:null,
            HeatingFittingsInsulated = service=="Heating"?state.HeatingFittingsInsulated:null,
            GeneratorEfficiency = service=="Heating"?state.HeatingGeneratorEfficiency:null,
            NominalGeneratorPowerKilowatts = service=="Heating"?state.HeatingGeneratorNominal:null,
            MaximumAvailableThermalPowerKilowatts = service=="Heating"?state.HeatingGeneratorMaxAvailable:null,
            HeatPumpQualityFactor = service=="Heating"?state.HeatingHeatPumpF0:null,
            HeatingStorageLitres = service=="Heating"?state.HeatingStorageVolume:null,
            HourlyStorageMode = service=="Heating" && state.HeatingStorageHourlyMode!="OFF" ?state.HeatingStorageHourlyMode:null,
            HourlyPhysicalStorageId = service=="Heating" && state.HeatingStorageHourlyMode!="OFF" ? StorageIdentity.GetOrCreate(state.StableId,state.HeatingStoragePhysicalId):null,
            HourlyStorageDensityKgPerL = service=="Heating"?state.HeatingStorageDensity:null,
            HourlyStorageHeatCapacityKwhPerKgKelvin = service=="Heating"?state.HeatingStorageHeatCapacity:null,
            HourlyStorageStandbyUaWattsPerKelvin = service=="Heating"?state.HeatingStorageUa:null,
            HourlyStorageAmbientTemperatureCelsius = service=="Heating"?state.HeatingStorageAmbient:null,
            HourlyStorageMinimumTemperatureCelsius = service=="Heating"?state.HeatingStorageMinimum:null,
            HourlyStorageMaximumTemperatureCelsius = service=="Heating"?state.HeatingStorageMaximum:null,
            HourlyStorageInitialTemperatureCelsius = service=="Heating"?state.HeatingStorageInitial:null,
            HourlyStorageChargeTargetTemperatureCelsius = service=="Heating"?state.HeatingStorageTarget:null,
            HourlyStorageChargeSourceTemperatureCelsius = service=="Heating"?state.HeatingStorageSource:null,
            HourlyStorageMaximumChargePowerKilowatts = service=="Heating"?state.HeatingStorageChargePower:null,
            HourlyStorageMaximumDischargePowerKilowatts = service=="Heating"?state.HeatingStorageDischargePower:null,
            HourlyStorageExchangerUaWattsPerKelvin = service=="Heating" && (state.HeatingStorageHourlyMode is "INDIRECT_CHARGE_DIRECT_DISCHARGE_HX" or "TANK_IN_TANK_INDIRECT_HX_CHARGE") ?state.HeatingStorageHxUa:null,
            HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin = service=="Heating" && (state.HeatingStorageHourlyMode is "INDIRECT_CHARGE_DIRECT_DISCHARGE_HX" or "TANK_IN_TANK_INDIRECT_HX_CHARGE") ?state.HeatingStorageHxHotCapacity:null,
            HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin = service=="Heating" && (state.HeatingStorageHourlyMode is "INDIRECT_CHARGE_DIRECT_DISCHARGE_HX" or "TANK_IN_TANK_INDIRECT_HX_CHARGE") ?state.HeatingStorageHxColdCapacity:null,
            HourlyDhwInnerTankLitres=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwInnerVolume:null,
            HourlyDhwInnerDensityKgPerL=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwInnerDensity:null,
            HourlyDhwInnerHeatCapacityKwhPerKgKelvin=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwInnerCp:null,
            HourlyDhwTankWallUaWattsPerKelvin=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwInnerWallUa:null,
            HourlyDhwInnerInitialTemperatureCelsius=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwInnerInitial:null,
            HourlyDhwColdInletCelsius=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwColdInlet:null,
            HourlyDhwRequiredOutletCelsius=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwServiceOutlet:null,
            HourlyDhwAuthored24hDrawLitres=service=="Heating" && IsCombinedTankMode(state.HeatingStorageHourlyMode)?state.HeatingDhwAuthored24hLitres:null,

            HeatingDistributionLengthMetres = service=="Heating"?state.HeatingDistributionLength:null,
            HeatingRiserLengthMetres = service=="Heating"?state.HeatingRiserLength:null,
            HeatingBranchLengthMetres = service=="Heating"?state.HeatingBranchLength:null,
            HourlyIndoorDesignTemperatureCelsius = service=="Heating"?state.HeatingCurveIndoor:null,
            HourlyOutdoorDesignTemperatureCelsius = service=="Heating"?state.HeatingCurveOutdoorDesign:null,
            HourlyHeatingLimitTemperatureCelsius = service=="Heating"?state.HeatingCurveLimit:null,
            HourlyExternalPipeAmbientCelsius = service=="Heating"?state.HeatingExternalPipeAmbient:null,
            En15316Part2Authoring = service=="Heating"?state.HeatingEn2:state.CoolingEn2,
            En15316C4Mode = service=="Heating"?state.HeatingC4Mode:null,
            En15316C4NominalPowerKw = service=="Heating"?state.HeatingC4NominalPower:null,
            En15316C4NominalMeanWaterToAirDeltaK = service=="Heating"?state.HeatingC4MeanDelta:null,
            En15316C4NominalWaterDeltaK = service=="Heating"?state.HeatingC4WaterDelta:null,
            En15316C4Exponent = service=="Heating"?state.HeatingC4Exponent:null,
            En15316C4VolumetricHeatCapacityKwhM3K = service=="Heating"?state.HeatingC4VolumetricHeatCapacity:null,
            En15316C4MaximumFlowTemperatureC = service=="Heating"?state.HeatingC4MaximumFlow:null,
            En15316C4DesiredOnDutyFraction = service=="Heating"?state.HeatingC4DutyFraction:null,
            En15316C4HydraulicConnection = service=="Heating" && state.HeatingC4Hydraulics!="UNDECLARED"?state.HeatingC4Hydraulics:null,
            En15316C4RatedPowerScope = service=="Heating" && state.HeatingC4PowerScope!="UNDECLARED"?state.HeatingC4PowerScope:null,
            En15316C4Branches = service=="Heating"?state.HeatingC4Branches:null,
            En15316C4StorageOutletControl = service=="Heating" && state.HeatingC4StorageOutlet!="UNDECLARED"?state.HeatingC4StorageOutlet:null,
            En15316C4DistributionPlacement = service=="Heating" && state.HeatingC4DistributionPlacement!="UNDECLARED"?state.HeatingC4DistributionPlacement:null,
            HeatingDesignSupplyCelsius = service=="Heating"?state.HeatingFlowDesign:null,
            HeatingDesignReturnCelsius = service=="Heating"?state.HeatingReturnDesign:null,
            HeatingDistributionLocation = service=="Heating" && Enum.TryParse<H5056PipeLocation>(state.HeatingDistributionLocation,true,out var locD) ? locD:null,
            HeatingRiserLocation = service=="Heating" && Enum.TryParse<H5056PipeLocation>(state.HeatingRiserLocation,true,out var locR) ? locR:null
        };
        return result.HasOverrides?result:null;
    }
    private static EawLightingDefinitionTemplate? LightingCustomization(ManagedSystemSetState state)
    {
        if(state.LightingMethod=="INHERIT")return null;
        if(!Enum.TryParse<H5059LightingMethod>(state.LightingMethod,true,out var method) || method is not (H5059LightingMethod.FastTrack or H5059LightingMethod.Benchmark))
            throw new InvalidOperationException("Only normative H5059 FastTrack and Benchmark are supported in Zone Manager.");
        var lum=Enum.Parse<H5059LuminaireType>(state.LightingLuminaire,true);
        var lamp=Enum.Parse<H5059LampType>(state.LightingLamp,true);
        var occ=Enum.Parse<H5059OccupancyControl>(state.LightingOccupancy,true);
        var constant=Enum.Parse<H5059ConstantLightSystem>(state.LightingConstant,true);
        if(state.LightingPower.HasValue&&(!double.IsFinite(state.LightingPower.Value)||state.LightingPower.Value<=0))
            throw new InvalidOperationException("Specific connected lighting power must be finite and >0 W/m2.");
        var (desk,rated,curve,groups)=ParseLightingDeskModel(state.LightingDeskModelJson,$"MODEL:ZONE_MANAGER_SYSTEM_SET:{state.StableId}");
        return new EawLightingDefinitionTemplate(method,lum,lamp,occ,constant,state.LightingEmergency,state.LightingPower,"STANDARD",null,null,$"ZONE_MANAGER_SYSTEM_SET:{state.StableId}")
        {DimmingAvailable=state.LightingDimmingAvailable,DaylightDeskModel=desk,
         RatedArtificialIlluminanceLux=rated,DimmingCurve=curve,SwitchingGroups=groups};
    }
    private static (IVANCALC.Epb.Core.Occupancy.EpbLightingDaylightDeskModel?, double?,
        IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbLightingDimmingPoint>?,
        IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbLightingSwitchGroup>?)
        ParseLightingDeskModel(string? json,string source)
    {
        if(string.IsNullOrWhiteSpace(json))return (null,null,null,null);
        using var doc=JsonDocument.Parse(json);
        var o=doc.RootElement;
        var m=new IVANCALC.Epb.Core.Occupancy.EpbLightingDaylightDeskModel(
            o.GetProperty("windowElementId").GetString()??string.Empty,
            o.GetProperty("luminousEfficacyLmW").GetDouble(),
            o.GetProperty("heightAboveOneMetre").GetDouble(),
            o.GetProperty("daylightCoefficientPerMetre").GetDouble(),
            o.GetProperty("daylightOffsetLux").GetDouble(),source);
        m.Validate();
        var rated=o.GetProperty("ratedArtificialIlluminanceLux").GetDouble();
        IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbLightingDimmingPoint>? curve=null;
        if(o.TryGetProperty("dimmingCurve",out var c))
            curve=c.EnumerateArray().Select(e=>new IVANCALC.Epb.Core.Occupancy.EpbLightingDimmingPoint(e[0].GetDouble(),e[1].GetDouble())).ToArray();
        IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbLightingSwitchGroup>? groups=null;
        if(o.TryGetProperty("switchGroups",out var g))
            groups=g.EnumerateArray().Select(e=>new IVANCALC.Epb.Core.Occupancy.EpbLightingSwitchGroup(
                e.GetProperty("id").GetString()??string.Empty,
                e.GetProperty("luxContribution").GetDouble(),
                e.GetProperty("electricalCapacityFraction").GetDouble())).ToArray();
        return (m,rated,curve,groups);
    }
    internal bool? ActiveLightingDimming() => ActiveSystemState()?.LightingDimmingAvailable;
    internal string? ActiveLightingDeskModelJson() => ActiveSystemState()?.LightingDeskModelJson;
    internal void SetLightingDimming(bool enabled)
    {
        var a=ActiveSystemState();if(a is null||a.LightingMethod=="INHERIT")return;
        a.LightingDimmingAvailable=enabled;RefreshSelection();
    }
    internal void SetLightingDeskModelJson(string json)
    {
        var a=ActiveSystemState();if(a is null||a.LightingMethod=="INHERIT")return;
        _=ParseLightingDeskModel(json,$"MODEL:ZONE_MANAGER_SYSTEM_SET:{a.StableId}");
        a.LightingDeskModelJson=json;RefreshSelection();
    }
    internal (string Method,string Luminaire,string Lamp,string Occupancy,string Constant,bool Emergency,double? Power,bool Editable)? ActiveLightingConfiguration()
    {
        var state=ActiveSystemState();return state is null?null:(state.LightingMethod,state.LightingLuminaire,state.LightingLamp,state.LightingOccupancy,state.LightingConstant,state.LightingEmergency,state.LightingPower,true);
    }
    internal void SetLightingMethod(string method)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(method!="INHERIT"&&!Enum.TryParse<H5059LightingMethod>(method,true,out var parsed))return;
        if(method=="Declared")return; // Not a H5059-1 fast-procedure route.
        a.LightingMethod=method;RefreshSelection();
    }
    internal void SetLightingParameter(string field,string token)
    {
        var a=ActiveSystemState();if(a is null||a.LightingMethod=="INHERIT")return;
        bool valid=field switch
        {
            "Luminaire"=>Enum.TryParse<H5059LuminaireType>(token,true,out _),
            "Lamp"=>Enum.TryParse<H5059LampType>(token,true,out _),
            "Occupancy"=>Enum.TryParse<H5059OccupancyControl>(token,true,out _),
            "Constant"=>Enum.TryParse<H5059ConstantLightSystem>(token,true,out _),
            _=>false
        };
        if(!valid)return;
        if(field=="Luminaire")a.LightingLuminaire=token;
        else if(field=="Lamp")a.LightingLamp=token;
        else if(field=="Occupancy")a.LightingOccupancy=token;
        else if(field=="Constant")a.LightingConstant=token;
        RefreshSelection();
    }
    internal void SetLightingEmergency(bool state){var a=ActiveSystemState();if(a is null||a.LightingMethod=="INHERIT")return;a.LightingEmergency=state;RefreshSelection();}
    internal void SetLightingPower(double? value)
    {
        var a=ActiveSystemState();if(a is null||a.LightingMethod=="INHERIT")return;
        if(value.HasValue&&(!double.IsFinite(value.Value)||value.Value<=0))return;
        a.LightingPower=value;RefreshSelection();
    }

    private static EawVentilationPhysicalCustomization? VentilationCustomization(ManagedSystemSetState state)
    {
        if(state.Ventilation=="NATURAL")return state.VentNightAvailable.HasValue
            ?new EawVentilationPhysicalCustomization("NATURAL","AUTOMATIC",null,1,"TEMPLATE",null,null,"NORMATIVE_SFP",null,null,null,null,null,null,null,0,0,"TEMPLATE",null,null,$"ZONE_MANAGER_SYSTEM_SET:{state.Name}"){NightVentilationAvailable=state.VentNightAvailable}:null;
        if(state.Ventilation is "INHERIT" or "NOT_INSTALLED" ||
            !SystemPresetCatalog.IsMechanicalVentilation(state.Ventilation))return null;
        var physical=AhuAuthoring.Read(state.HourlyAhuSections);
        var projected=AhuNormativeProjection.Resolve(physical,state.VentHumidifier,state.VentAirHeating);
        if(physical.Enabled)AhuNormativeProjection.ValidateConditioning(projected,state.VentSystemKind,state.VentAirTreatmentMode);
        var result=new EawVentilationPhysicalCustomization(
            state.Ventilation,state.VentAirflowMode,state.VentDesignAirflow,state.VentMechanicalCoverage,
            state.VentHeatRecoveryMode,state.VentHeatRecoveryTemperatureEfficiency,state.VentHeatRecoveryMoistureEfficiency,
            state.VentFanDefinitionMode,state.VentSupplySfp,state.VentExtractSfp,state.VentSupplyPressureRise,state.VentExtractPressureRise,
            state.VentSupplyFanEfficiency,state.VentExtractFanEfficiency,state.VentSummerBypass,state.VentGroundHeatExchangerHeating,state.VentGroundHeatExchangerCooling,
            state.VentAirTreatmentMode,state.VentHeatingSupplyTemperatureLimit,state.VentCoolingSupplyTemperatureLimit,$"ZONE_MANAGER_SYSTEM_SET:{state.Name}"){SystemKind=state.VentSystemKind,Humidifier=projected.Humidifier,AirHeating=projected.AirHeating,CanonicalAhuProjection=physical.Enabled&&projected.Active,NightVentilationAvailable=state.VentNightAvailable,HeatRecoveryDuctCorrectionFactor=state.VentHeatRecoveryDuctCorrection};
        if(result.CanonicalAhuProjection)
            result=AhuNormativeProjection.BindRecovery(result,ProfileAuthoring.Parse(state.PhysicalProfileSourcesJson),IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(state.NativeAhuInventoryJson));
        return result.HasOverrides?result:null;
    }

    internal IReadOnlyList<EawZoneReference> VisibleRows=>_visible;
    internal bool SystemMode=>IsSystemMode;
    internal string ManagerMode=>_managerMode;
    internal string SystemsWorkspace=>_systemsWorkspace;
    internal double? BuildingN50Override=>_buildingN50Override;
    internal void SetBuildingN50(double? value)
    {
        if(value.HasValue&&(!double.IsFinite(value.Value)||value.Value<=0.0))return;
        _buildingN50Override=value;RefreshSelection();
    }
    internal static readonly string[] SystemsWorkspaces = { "Assignments", "Building", "Heating", "Cooling", "DHW", "Ventilation", "Lighting", "District" };
    internal void SetSystemsWorkspace(string workspace)
    {
        if (!SystemsWorkspaces.Contains(workspace, StringComparer.Ordinal)) return;
        if (string.Equals(_systemsWorkspace,workspace,StringComparison.Ordinal))return;
        _systemsWorkspace = workspace;
        // Preserve old preview and provider contracts: the _view remains a canonical view token.
        if (workspace is "Heating" or "Cooling") _view = workspace + " Emission";
        else if (workspace == "Ventilation") _view = "Ventilation System";
        RefreshEditorViewOnly();
    }
    internal string ActiveWorkspaceTemplate()
    {
        var s = ActiveSystemState();
        if (s is null) return "No System Set selected";
        return _systemsWorkspace switch
        {
            "Heating" => PhysicalSystemUiCatalog.Human(s.Heating),
            "Cooling" => PhysicalSystemUiCatalog.Human(s.Cooling),
            "Ventilation" => PhysicalSystemUiCatalog.Human(s.Ventilation),
            "DHW" => PhysicalSystemUiCatalog.Human(s.Dhw),
            "Lighting" => s.LightingMethod=="INHERIT"?"AT2025 / H5059 provider-owned":$"H5059 / {s.LightingMethod} / {s.LightingLamp}",
            "District" => "EN 15316-4-5:2017 / explicit frozen external suppliers",
            _ => s.Name
        };
    }
    internal void SetDeviceInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var parsed=FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(text,state.StableId);
        var zones=_model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(zones is not null && parsed.Any(d=>d.ZoneIds.Any(z=>!zones.Contains(z))))
            throw new InvalidOperationException("EN3-5E-112: device inventory references unknown ZoneId");
        state.PhysicalDeviceInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    internal void SetPumpInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var parsed=FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(text,state.StableId);
        var zones=_model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(zones is not null && parsed.Any(p=>!zones.Contains(p.InstallationZoneId)))
            throw new InvalidOperationException("EN15316-STAGE72R6-PUMP_INSTALLATION_ZONE_UNKNOWN");
        var frozenHeatBasisAndTopology=FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
            state.PhysicalDeviceInventoryJson,state.StableId);
        foreach(var pump in parsed)
        {
            var matched=frozenHeatBasisAndTopology.Where(d=>d.DeviceId==pump.PumpId).ToArray();
            if(matched.Length>0 && (matched.Length!=1 ||
                matched[0].EquipmentNodeId!=pump.EquipmentNodeId ||
                matched[0].Owner!="DISTRIBUTION"))
                throw new InvalidOperationException("EN15316-STAGE72R6-PUMP_STAGE5E_IDENTITY_CONFLICT");
        }
        state.PhysicalPumpInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    // E5B3: apply the three dependent pump passports as one transaction. The
    // original persisted fields remain the only owners of these declarations.
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6PumpInventoryText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6PumpInventoryText")] internal string? PumpInventoryText=>_systemSets.First(x=>x.IsDefault).PhysicalPumpInventoryJson;
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6HydraulicInventoryText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6HydraulicInventoryText")] internal string? HydraulicInventoryText=>_systemSets.First(x=>x.IsDefault).HydraulicInventoryJson;
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6PumpRoutingText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6PumpRoutingText")] internal string? PumpRoutingText=>_systemSets.First(x=>x.IsDefault).PumpRoutingInventoryJson;
    internal string[] PumpCircuitChoices()=>AdmissionCircuitChoices(7).Select(c=>c.Id).ToArray();
    internal void SetPumpPassports(string? pumpText,string? hydraulicText,string? routingText)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var roster=FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(pumpText,state.StableId);
        var hydraulics=FrozenTopologyHeatBasisRuntime.ParseZoneManagerR8Hydraulics(hydraulicText,roster);
        var routing=FrozenTopologyHeatBasisRuntime.ParseZoneManagerR9PumpRouting(routingText,roster);
        if(roster.Count>0&&(hydraulics.Pumps.Count!=roster.Count||routing.Count!=roster.Count))
            throw new InvalidOperationException("E5B3-HOLD: Each pump requires hydraulic controls and heat routing in the complete passport.");
        var known=EnvironmentZoneChoices().ToHashSet(StringComparer.Ordinal);
        var graph=ActiveMultiEmitterGraph();
        var accepted=AcceptedCircuitInventory(_plan);
        var real=FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(state.PhysicalDeviceInventoryJson,state.StableId);
        foreach(var pump in roster)
        {
            if(!known.Contains(pump.InstallationZoneId))throw new InvalidOperationException("E5B3-HOLD: Unknown pump installation zone: "+pump.PumpId);
            var services=0;
            foreach(var id in pump.CircuitIds)
            {
                var explicitCircuit=graph.Circuits.SingleOrDefault(c=>c.Id==id);
                var resolved=accepted.Where(c=>c.Id==id).ToArray();
                if(explicitCircuit is null&&resolved.Length!=1)throw new InvalidOperationException("E5B3-HOLD: Unknown or ambiguous pump circuit: "+id);
                var mask=explicitCircuit is not null?(explicitCircuit.Service=="Heating"?1:2):resolved[0].Services;
                services|=mask;
                if(explicitCircuit is not null)
                {
                    var fluid=hydraulics.Circuits.Single(c=>c.CircuitId==id);
                    if(Math.Abs(fluid.DesignDeltaTemperatureK-Math.Abs(explicitCircuit.Supply-explicitCircuit.Return))>1e-8)
                        throw new InvalidOperationException("E5B3-HOLD: Pump design delta T must match the connected circuit: "+id);
                }
            }
            var declared=pump.Services.Aggregate(0,(m,x)=>m|(x.ToString()=="Heating"?1:x.ToString()=="Cooling"?2:4));
            if((services&declared)!=declared||(services&declared)==0||pump.CircuitIds.Any(id=>{
                var c=graph.Circuits.SingleOrDefault(x=>x.Id==id);var mask=c is not null?(c.Service=="Heating"?1:2):accepted.Single(x=>x.Id==id).Services;return (mask&declared)==0;}))
                throw new InvalidOperationException("E5B3-HOLD: Pump service does not match circuit ownership: "+pump.PumpId);
            if(real.Any(d=>d.DeviceId==pump.PumpId&&(d.EquipmentNodeId!=pump.EquipmentNodeId||d.Owner!="DISTRIBUTION")))
                throw new InvalidOperationException("E5B3-HOLD: Conflicting physical pump identity: "+pump.PumpId);
        }
        state.PhysicalPumpInventoryJson=string.IsNullOrWhiteSpace(pumpText)?null:pumpText.Trim();
        state.HydraulicInventoryJson=string.IsNullOrWhiteSpace(hydraulicText)?null:hydraulicText.Trim();
        state.PumpRoutingInventoryJson=string.IsNullOrWhiteSpace(routingText)?null:routingText.Trim();
        RefreshSelection();
    }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6ProfileSourcesText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6ProfileSourcesText")] internal string? PhysicalProfileSourcesText=>_systemSets.First(x=>x.IsDefault).PhysicalProfileSourcesJson;
    internal string[] ProfileCylinderChoices()=>ActivePhysicalStorage()?.Units.Where(t=>t.Kind==IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageKind.DhwCylinder).Select(t=>t.Id).ToArray()??[];
    internal void SetProfileSources(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);var draft=ProfileAuthoring.Parse(text);
        ValidateAirProfile(draft,state.NativeAhuInventoryJson);
        state.PhysicalProfileSourcesJson=draft is null?null:ProfileAuthoring.Save(draft);RefreshSelection();
    }
    private void ValidateAirProfile(ProfileAuthoring.Passport? draft,string? ahus)
    {
        var state=_systemSets.Single(x=>x.IsDefault);
        ProfileAuthoring.ValidateAuthoring(draft,EnvironmentZoneChoices(),IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(ahus),ProfileCylinderChoices());
        var grouped=AhuSourceRegistry.Present(draft);
        if(grouped&&AhuAuthoring.Read(state.HourlyAhuSections).Enabled)
            throw new InvalidOperationException("HF7HF4HF1-HOLD: clear the single-AHU sections before authoring the owner-keyed roster");
        if(!grouped&&draft?.Air?.Any(a=>a.CommonCavCalendar is not null)==true)
        {
            var physical=AhuAuthoring.Read(state.HourlyAhuSections);
            if(!physical.Enabled||!AhuNormativeProjection.Resolve(physical,state.VentHumidifier,state.VentAirHeating).Active||state.VentSystemKind!=H5057SystemKind.ConstantVolumeProcess)
                throw new InvalidOperationException("HF2A-HF3: a common CAV calendar requires the existing canonical CAV installation.");
        }
        if(!grouped&&draft?.Air?.Any(a=>a.Zones.Any(z=>z.Vav is not null))==true)
        {
            var physical=AhuAuthoring.Read(state.HourlyAhuSections);
            if(!physical.Enabled||!AhuNormativeProjection.Resolve(physical,state.VentHumidifier,state.VentAirHeating).Active||state.VentSystemKind!=H5057SystemKind.VariableVolumeProcess)
                throw new InvalidOperationException("HF7HF3: physical VAV requires existing canonical VAV installation.");
        }
    }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6StaticHydronicText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6StaticHydronicText")] internal string? StaticHydronicEquipmentText=>_systemSets.First(x=>x.IsDefault).StaticHydronicEquipmentJson;
    internal void SetStaticHydronic(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);var draft=HydroAuthoring.Parse(text);
        HydroAuthoring.Validate(draft,ActiveMultiEmitterGraph(),ActivePhysicalStorage()?.Units??[],EnvironmentZoneChoices());
        state.StaticHydronicEquipmentJson=draft is null?null:HydroAuthoring.Save(draft);RefreshSelection();
    }
    internal void SetStaticEnvironment(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var draft=EnvAuthoring.Parse(text);
        EnvAuthoring.Validate(draft,EnvironmentZoneChoices(),
            IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(state.NativeAhuInventoryJson),ActiveMultiEmitterGraph());
        state.StaticEnvironmentalEquipmentJson=draft is null?null:EnvAuthoring.Save(draft);
        RefreshSelection();
    }
    internal void RequireLocalAirAuthoring()
    {
        if(_model is null||EnvironmentZoneChoices().Length==0||Params.Input[InputIndex("HEB Study")].Sources.Count>0||Params.Input[InputIndex("Installed Physical Equipment")].Sources.Count>0||Params.Input[InputIndex("Shared Monthly Equipment")].Sources.Count>0||_plan?.HebStudy is not null||_plan?.InstalledCatalogInputs is not null)
            throw new InvalidOperationException("Physical air inventory requires a local building model without competing external equipment or HEB ownership.");
    }
    // Current physical plan candidates only; an unresolved plan falls back to
    // explicit ID authoring. The existing ordinary route validates the links.
    internal string[] AhuGeneratorChoices(bool heating)
    {
        if(_plan?.Systems is not {} systems)return [];
        return (heating
            ? systems.Heating.Where(h=>!h.IsPlaceholder&&h.Data?.ResolvedGenerationPlant is not null).SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators).Where(g=>g.ServesHeating&&HeatingCoil.SupportsSource(g)).Select(g=>g.Id)
            : systems.Cooling.Where(c=>!c.IsPlaceholder&&c.Data is not null).Select(c=>c.Data!.Generator.Machine.Id))
            .Where(id=>!string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
    }
    internal AhuWorkspace.Inventory ReadAhuInventory()=>new(AhuInventoryText,AirInventoryText,Co2InventoryText,PhysicalProfileSourcesText,StaticEnvironmentalEquipmentText);
    internal void SaveAhuInventory(AhuWorkspace.Inventory original,AhuWorkspace.Inventory edited)
    {
        RequireLocalAirAuthoring();
        if(ReadAhuInventory()!=original)throw new InvalidOperationException("Air inventory changed externally; reopen the editor.");
        if(original==edited)return;
        var state=_systemSets.Single(x=>x.IsDefault);var zones=EnvironmentZoneChoices();
        AhuWorkspace.ValidateTopology(edited,zones);
        var frozen=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(edited.Ahus);
        var env=EnvAuthoring.Parse(edited.Environment);var profiles=ProfileAuthoring.Parse(edited.Profiles);
        EnvAuthoring.Validate(env,zones,frozen,ActiveMultiEmitterGraph());
        ValidateAirProfile(profiles,edited.Ahus);
        if((original.Ahus!=edited.Ahus||original.Networks!=edited.Networks)&&(!string.IsNullOrWhiteSpace(state.PhysicalDeviceInventoryJson)||AhuAuthoring.Read(state.HourlyAhuSections).Enabled))
            throw new InvalidOperationException("Existing explicitly connected fan/physical-section owners require their own migration. Clear the competing declarations before changing the air inventory topology.");
        string? Clean(string? v)=>string.IsNullOrWhiteSpace(v)?null:v.Trim();
        var tx=BeginEquipmentDraft(state);tx.Edit(next=>{next.NativeAhuInventoryJson=Clean(edited.Ahus);next.NativeAirNetworkInventoryJson=Clean(edited.Networks);next.NativeCo2ZoneInventoryJson=Clean(edited.Co2);if(original.Profiles!=edited.Profiles)next.PhysicalProfileSourcesJson=profiles is null?null:ProfileAuthoring.Save(profiles);if(original.Environment!=edited.Environment)next.StaticEnvironmentalEquipmentJson=env is null?null:EnvAuthoring.Save(env);});PublishEquipmentDraft(tx);
    }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6AhuInventoryText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6AhuInventoryText")] internal string? AhuInventoryText=>_systemSets.First(x=>x.IsDefault).NativeAhuInventoryJson;
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6AirInventoryText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6AirInventoryText")] internal string? AirInventoryText=>_systemSets.First(x=>x.IsDefault).NativeAirNetworkInventoryJson;
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6Co2InventoryText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6Co2InventoryText")] internal string? Co2InventoryText=>_systemSets.First(x=>x.IsDefault).NativeCo2ZoneInventoryJson;
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6StaticEnvironmentText"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6StaticEnvironmentText")] internal string? StaticEnvironmentalEquipmentText=>_systemSets.First(x=>x.IsDefault).StaticEnvironmentalEquipmentJson;
    internal IVANCALC.Eaw.Grasshopper.Runtime.Generation.SurfaceAuthoring.Choice[] SurfaceChoices()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.SurfaceAuthoring.Choices(_model);
    internal string[] EnvironmentZoneChoices()=>_model?.Zones.Select(z=>z.ZoneId).ToArray()??[];
    internal string[] EnvironmentAhuChoices()=>IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(_systemSets.First(x=>x.IsDefault).NativeAhuInventoryJson).Select(x=>x.Plant.AhuId).ToArray();
    internal void SetNativeAhuInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var frozen=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(text);
        var zones=_model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(zones is not null&&frozen.Any(a=>a.Plant.ZoneIds.Any(z=>!zones.Contains(z))))
            throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: AHU references unknown ZoneId");
        EnvAuthoring.Validate(EnvAuthoring.Parse(state.StaticEnvironmentalEquipmentJson),EnvironmentZoneChoices(),frozen,ActiveMultiEmitterGraph());
        var existingNetworks=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.ParseZoneManagerInventory(state.NativeAirNetworkInventoryJson);
        var previousPlants=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(state.NativeAhuInventoryJson);
        foreach(var network in existingNetworks)
        {
            bool Matches(IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.FrozenAhu x)=>x.Plant.AhuId==network.AhuId&&x.Plant.EquipmentSource==network.EquipmentSource&&x.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(network.Nodes.Where(n=>n.Kind==IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.NodeKind.Zone).Select(n=>n.ZoneId!));
            if(previousPlants.Any(Matches)&&!frozen.Any(Matches))throw new InvalidOperationException("E5B3-HOLD: Disconnect the pressure graph before modifying its AHU owner: "+network.AhuId);
        }
        ProfileAuthoring.ValidateAuthoring(ProfileAuthoring.Parse(state.PhysicalProfileSourcesJson),EnvironmentZoneChoices(),frozen,ProfileCylinderChoices());
        state.NativeAhuInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    internal void SetNativeNetworkInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var networks=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.ParseZoneManagerInventory(text);
        var zones=_model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(zones is not null && networks.Any(n=>n.Nodes.Any(x=>x.Kind==
            IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.NodeKind.Zone&&!zones.Contains(x.ZoneId!))))
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: network references unknown ZoneId");
        var plants=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(state.NativeAhuInventoryJson);
        if(plants.Count>0 && networks.Any(network=>!plants.Any(x=>x.Plant.AhuId==network.AhuId &&
            x.Plant.EquipmentSource==network.EquipmentSource && x.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(
                network.Nodes.Where(n=>n.Kind==IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.NodeKind.Zone).Select(n=>n.ZoneId!)))))
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: network and AHU frozen identity differ");
        // Incomplete drafts are visible in SolveInstance diagnostics; D9 retains
        // the full physical admission gate.
        state.NativeAirNetworkInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    internal void SetNativeCo2ZoneInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var frozen=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport.ParseZoneManagerZones(text);
        var zones=_model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(zones is not null&&frozen.Any(z=>!zones.Contains(z.ZoneId)))
            throw new InvalidOperationException("EN16798-5-1-STAGE-I HOLD: CO2 zone passport references unknown ZoneId");
        state.NativeCo2ZoneInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    internal void SetHydraulicInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var roster=FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(
            state.PhysicalPumpInventoryJson,state.StableId);
        FrozenTopologyHeatBasisRuntime.ParseZoneManagerR8Hydraulics(text,roster);
        state.HydraulicInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    internal void SetPumpRoutingInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        var roster=FrozenTopologyHeatBasisRuntime.ParseZoneManagerPumps(
            state.PhysicalPumpInventoryJson,state.StableId);
        FrozenTopologyHeatBasisRuntime.ParseZoneManagerR9PumpRouting(text,roster);
        state.PumpRoutingInventoryJson=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
    internal void SetHeatBasisPolicy(string policy)
    {
        if(policy is not ("AUDIT_ONLY" or "REBASE_VERIFIED"))
            throw new InvalidOperationException("EN3-5E-111: unsupported heat-basis policy");
        _systemSets.First(x=>x.IsDefault).PhysicalHeatBasisPolicy=policy;
        RefreshSelection();
    }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7HBuildingOwnership"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7HBuildingOwnership")] internal EawBuildingOwnershipView? BuildingOwnershipView => _plan?.BuildingOwnershipView;
    internal bool IsActiveSystemEditable => ActiveSystemState() is not null;
    internal bool CanInspectBuildingEquipment => _plan is {IsPlaceholder:false};
    internal bool CanSaveBuildingEquipment => CanInspectBuildingEquipment && Params.Input[InputIndex("HEB Study")].Sources.Count==0 && Params.Input[InputIndex("Installed Physical Equipment")].Sources.Count==0 && Params.Input[InputIndex("Shared Monthly Equipment")].Sources.Count==0 && _plan?.HebStudy is null && _plan?.InstalledCatalogInputs is null && (!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson) || (_plan?.InstalledPhysicalSelection is null && _plan?.SharedMonthlyPlan is null && _plan?.IndependentMonthlyPlantGroups is null && _plan?.InstalledT59ApSelection is null));
    private bool EmptyMonthlyEquipmentGraph => _plan?.BuildingOwnershipView is {BuildingEquipment.Count:0,ZoneEmitters.Count:0,Circuits.Count:0,Findings.Count:0};
    // Deliberate, user-confirmed replacement of a simple ordinary residential preset.
    // Never auto-merge competing owners, discard authored overrides, or infer capacities.
    internal bool CanReplaceOrdinaryMonthlyPlant
    {
        get
        {
            if(!CanSaveBuildingEquipment || !_ref14dSnapshotCurrent || _systemSets.Count!=1 || !_systemSets[0].IsDefault ||
               _plan is not {IsPlaceholder:false} p || p.Rows.Count<1 || p.Rows.Any(z=>z.UseProfileId!="WG_1_2") ||
               p.Rows.Select(z=>z.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1 || p.EquipmentAdmissionSnapshot?.HasDraft==true ||
               p.BuildingOwnershipView is not {Findings.Count:0} || _ref14c3ZoneCapacity.Length>0 || _ref14c4AirAllocations.Length>0 ||
               !string.IsNullOrWhiteSpace(_multiEmitterUiJson) || _generationRegistry.Groups.Any() || _resolvedSystemBindings.Count!=0 || _ref14d2BaseSystems?.TechnicalSystemSelections is null ||
               !string.IsNullOrWhiteSpace(InstalledMonthlyEquipmentEditSeed()) || EmptyMonthlyEquipmentGraph ||
               new[]{1,2,4,5,6,7,8}.Any(i=>Params.Input[i].Sources.Count!=0))return false;
            var a=_systemSets[0];
            if(SystemPresetCatalog.IsNotInstalled(a.Heating) || a.Dhw!="SAME_AS_HEATING" || a.Cooling!="NOT_INSTALLED" || a.Ventilation!="NATURAL" ||
               PhysicalCustomization(a,"Heating") is not null || DhwCustomization(a) is not null || LightingCustomization(a) is not null ||
               a.SharedHourlyHeatingNominal.HasValue || a.SharedHourlyHeatingWeights.Count>0 || a.HeatingEmitterPower.HasValue ||
               a.CoolingEmitterPower.HasValue || !string.IsNullOrWhiteSpace(a.SharedHeatingInstallation) ||
               new[]{a.PhysicalDeviceInventoryJson,a.PhysicalPumpInventoryJson,a.HydraulicInventoryJson,a.PumpRoutingInventoryJson,a.NativeAhuInventoryJson,a.NativeCo2ZoneInventoryJson,a.NativeAirNetworkInventoryJson,a.StaticEnvironmentalEquipmentJson,a.StaticHydronicEquipmentJson,a.PhysicalProfileSourcesJson,a.HourlyAhuSections,a.DirectDhwInventoryJson,a.SharedCoolingInventoryJson}.Any(x=>!string.IsNullOrWhiteSpace(x)))return false;
            return p.Systems is {} s && s.Heating.Count>0 && s.Dhw.Count>0 && s.Cooling.Count==0 && s.Rlt.Count==0 && s.Lighting.Count==0 &&
                s.SolarThermal.Count==0 && s.Photovoltaic.Count==0 && s.Battery.Count==0 && s.Chp.Count==0 && s.FrozenDistrictEnergyNetworks.Count==0 && s.FrozenEn48Heaters.Count==0;
        }
    }
    internal bool CanCreateBuildingEquipment => CanSaveBuildingEquipment && string.IsNullOrWhiteSpace(InstalledMonthlyEquipmentEditSeed()) && _plan?.EquipmentAdmissionSnapshot?.HasDraft!=true && (EmptyMonthlyEquipmentGraph || CanReplaceOrdinaryMonthlyPlant);
    internal EawZoneAssignmentPlan BuildingAhuPlan(){_=RequireBuildingServiceOwner(true,true);return _plan!;}
    internal EawZoneAssignmentPlan BuildingEquipmentPlan()=>_plan is {IsPlaceholder:false} p?p:throw new InvalidOperationException("Resolve Zone Manager first.");
    internal void SaveBuildingEquipment(string? text)
    {
        if(!CanSaveBuildingEquipment)throw new InvalidOperationException("Resolve or disconnect competing external/legacy equipment before editing the local building owner.");
        if(!string.IsNullOrWhiteSpace(text)&&string.IsNullOrWhiteSpace(InstalledMonthlyEquipmentEditSeed())&&!CanCreateBuildingEquipment)throw new InvalidOperationException("An existing physical or draft graph is present. Resolve its ownership before creating another plant.");
        if(!string.IsNullOrWhiteSpace(text) && CanReplaceOrdinaryMonthlyPlant)
        {
            var candidate=CanonicalEquipment.NormalizeLegacy(EquipmentFieldEditor.Apply(text,new Dictionary<string,string>()));
            if(_plan!.Rows.Count==1&&IndependentPlantAuthoring.IsContract(candidate))
            {
                // A fully materialized HP plant is already an exclusive physical owner.
                // Authenticate its roster before detaching the ordinary preset.
                var plantSet=IndependentPlantAuthoring.Parse(candidate);
                plantSet.ValidateTopology(_plan.Rows.Select(r=>new IVANCALC.Eaw.Core.Primitives.ZoneId(r.ZoneId)));
                if(plantSet.HeatPumps is not {Count:1}||plantSet.Groups.Count!=0||plantSet.ResolveBuildingId()!=_plan.Rows[0].BuildingId)
                    throw new InvalidOperationException("Select one complete physical heat pump plant for this zone.");
            }
            else if(_plan.Rows.Count==1)
            {
                // Reuse the already admitted conventional local contract. Do not migrate
                // shared, compatibility or renewable inventories through this preset replacement.
                if(MonthlyEquipmentAuthoring.IsShared(candidate)||IndependentPlantAuthoring.IsContract(candidate)||T59AuthoringRuntime.IsContract(candidate))
                    throw new InvalidOperationException("Select a conventional local heating/DHW plant for this single zone.");
                var local=InstalledEquipmentAuthoring.Parse(candidate);
                if(local.ZoneId.Value!=_plan.Rows[0].ZoneId||!local.Equipment.Services.HasFlag(H5056SystemFeature.SpaceHeating)||!local.Equipment.Services.HasFlag(H5056SystemFeature.DomesticHotWater))
                    throw new InvalidOperationException("The replacement must serve this zone with heating and DHW.");
                H5056PhysicalOperatorResolution.ValidateBoundRows(local.Materialize());
            }
            else if(!MonthlyEquipmentAuthoring.IsShared(candidate) && !IndependentPlantAuthoring.IsContract(candidate))
                throw new InvalidOperationException("Replacement requires a supported shared or independent residential heating/DHW plant.");
            var original=_ref14d2BaseSystems!;
            var selections=original.TechnicalSystemSelections! with {Heating=DefaultSelection("Heating","NOT_INSTALLED"),Dhw=DefaultDhwSelection("NOT_INSTALLED")};
            var detached=original with {TechnicalSystemSelections=selections,ValueFingerprint=EawFingerprint.Of(new{Base=original.ValueFingerprint,Selections=selections})};
            var preview=ZoneAssignmentRuntime.Resolve(_model!,_ref14d2BaseIndoor,detached,null,Array.Empty<EawZoneOverride>(),_resolvedBindings,_resolvedSystemBindings,_buildingN50Override,_zoneProfileOverrides);
            if(!preview.Ready || preview.Plan.IsPlaceholder || preview.Plan.BuildingOwnershipView is not {BuildingEquipment.Count:0,ZoneEmitters.Count:0,Circuits.Count:0,Findings.Count:0})
                throw new InvalidOperationException("Ordinary plant replacement did not resolve an exclusive empty equipment graph; original model retained.");
            _=CanonicalEquipment.AttachLegacy(preview.Plan,candidate);
#if !GRASSHOPPER_STUBS
            RecordUndoEvent("Replace ordinary heating/DHW with physical plant");
#endif
            var owner=_systemSets[0];owner.Heating="NOT_INSTALLED";owner.Dhw="NOT_INSTALLED";
            _installedMonthlyEquipmentJson=candidate;RefreshSelection();return;
        }
        SetInstalledMonthlyEquipment(text);
    }
    // REF14B2: building edits target the unique default owner, never the active selection.
    private ManagedSystemSetState RequireBuildingServiceOwner(bool repairAhu=false,bool serviceScoped=false)
    {
        // Named heating-only sets do not own cooling or AHU. Keep the existing default owner
        // when both coupled service sources resolve to Default for every zone.
        var defaultState=_systemSets.SingleOrDefault(x=>x.IsDefault);
        bool IsDefaultSource(string source)=>defaultState is not null&&(source=="Building Default"||source==$"System Set '{defaultState.Name}' (priority {defaultState.Priority})");
        var inheritedServices=serviceScoped&&_plan is {IsPlaceholder:false} resolved&&
            resolved.Rows.All(r=>IsDefaultSource(r.CoolingSource)&&IsDefaultSource(r.VentilationSource))&&
            _systemSets.Where(x=>!x.IsDefault).All(x=>x.Cooling=="INHERIT"&&x.Ventilation=="INHERIT"&&PhysicalCustomization(x,"Cooling") is null&&x.HourlyAhuSections is null&&x.CoolingEquipment is null&&x.SharedCoolingInventoryJson is null&&x.NativeAhuInventoryJson is null&&x.NativeAirNetworkInventoryJson is null&&x.PhysicalProfileSourcesJson is null);
        if((!CanInspectBuildingEquipment&&!(repairAhu&&_plan is not null&&_systemSets.Count==1&&_systemSets[0].HourlyAhuSections is not null))||(_systemSets.Count!=1&&!inheritedServices)||_plan!.Rows.Select(z=>z.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1||_plan.EquipmentAdmissionSnapshot?.HasDraft==true||_generationRegistry.Groups.Count()!=0)
            throw new InvalidOperationException("Building service editing requires one resolved building and one default system owner without a competing draft. Multi-owner migration is not yet admitted.");
        if(_plan.InstalledPhysicalSelection is not null||_plan.SharedMonthlyPlan is not null||_plan.IndependentMonthlyPlantGroups is not null||_plan.InstalledT59ApSelection is not null||_plan.InstalledCatalogInputs is not null||_plan.HebStudy is not null)
            throw new InvalidOperationException("This legacy building service route cannot be combined with the exclusive monthly equipment owner.");
        var owner=_systemSets.Single(x=>x.IsDefault);
        return _ref17DraftOwner is {} draft&&draft.StableId==owner.StableId?draft:owner;
    }
    internal bool CanEditBuildingSharedHeatingInstallation()
    {
        try{var a=RequireBuildingServiceOwner();return CanSaveBuildingEquipment&&(_plan!.Systems is {} s&&AhuSharedHeating.IsApplicable(s)&&s.Rlt.Any(r=>r.Data?.CanonicalSharedProcessProjection==true)||a.SharedHeatingInstallation is not null);}
        catch(InvalidOperationException){return false;}
    }
    internal AhuHeatingSources.Installation? BuildingSharedHeatingInstallation()=>AhuHeatingSources.Read(RequireBuildingServiceOwner().SharedHeatingInstallation);
    internal string BuildingSharedHeatingSystemId()=>RequireBuildingServiceOwner().StableId;
    internal void SaveBuildingSharedHeatingInstallation(AhuHeatingSources.Installation? value)
    {
        var a=RequireBuildingServiceOwner();
        if(value is not null)
        {
            if(value.SystemId!=a.StableId)throw new InvalidOperationException("Stale heating system owner.");
            if(a.HeatingSupplyControl!="SOURCE_DEFINED")throw new InvalidOperationException("Competing unqualified hourly heating control. Reset it before authoring the normative installation.");
            _=AhuHeatingSources.Bind(_plan!.Systems!,value);
        }
        a.SharedHeatingInstallation=AhuHeatingSources.Save(value);RefreshSelection();
    }
    internal NormativeVentilationDraft BuildingAhuDraft()
    {
        var a=RequireBuildingServiceOwner(true,true);var effective=VentilationCustomization(a);var canonical=effective?.CanonicalAhuProjection==true;return new(){
            SystemTypeId=Enum.Parse<NormativeVentilationDraft.SystemTypeIdChoice>(a.Ventilation),
            AirflowMode=Enum.Parse<NormativeVentilationDraft.AirflowModeChoice>(a.VentAirflowMode),
            DesignAirFlowCubicMetresPerHour=a.VentDesignAirflow,
            MechanicalCoverageFraction=a.VentMechanicalCoverage,
            HeatRecoveryMode=Enum.Parse<NormativeVentilationDraft.HeatRecoveryModeChoice>(canonical?effective!.HeatRecoveryMode:a.VentHeatRecoveryMode),
            HeatRecoveryTemperatureEfficiency=canonical?effective!.HeatRecoveryTemperatureEfficiency:a.VentHeatRecoveryTemperatureEfficiency,
            HeatRecoveryMoistureEfficiency=canonical?effective!.HeatRecoveryMoistureEfficiency:a.VentHeatRecoveryMoistureEfficiency,
            HeatRecoveryDuctCorrectionFactor=a.VentHeatRecoveryDuctCorrection,
            FanDefinitionMode=Enum.Parse<NormativeVentilationDraft.FanDefinitionModeChoice>(a.VentFanDefinitionMode),
            SupplySpecificFanPower=a.VentSupplySfp,
            ExtractSpecificFanPower=a.VentExtractSfp,
            SupplyPressureRisePascal=a.VentSupplyPressureRise,
            ExtractPressureRisePascal=a.VentExtractPressureRise,
            SupplyFanEfficiency=a.VentSupplyFanEfficiency,
            ExtractFanEfficiency=a.VentExtractFanEfficiency,
            SummerBypassAvailable=a.VentSummerBypass,
            GroundHeatExchangerEfficiencyHeating=a.VentGroundHeatExchangerHeating,
            GroundHeatExchangerEfficiencyCooling=a.VentGroundHeatExchangerCooling,
            AirTreatmentMode=Enum.Parse<NormativeVentilationDraft.AirTreatmentModeChoice>(a.VentAirTreatmentMode),
            HeatingSupplyTemperatureLimitCelsius=a.VentHeatingSupplyTemperatureLimit,
            CoolingSupplyTemperatureLimitCelsius=a.VentCoolingSupplyTemperatureLimit,
            NightVentilationAvailable=a.VentNightAvailable,
            SystemKind=a.VentSystemKind,Humidifier=a.VentHumidifier,AirHeating=a.VentAirHeating,HourlySections=AhuAuthoring.Read(a.HourlyAhuSections)};
    }
    internal void SaveBuildingAhu(NormativeVentilationDraft draft)
    {
        if(_ref17DraftOwner is null)
        {
            var transaction=BeginEquipmentDraft(RequireBuildingServiceOwner(true,true));
            transaction.Edit(candidate=>InEquipmentDraft(candidate,()=>SaveBuildingAhu(draft)));
            PublishEquipmentDraft(transaction);return;
        }
        var a=RequireBuildingServiceOwner(true,true);var d=draft.Build("ZONE_MANAGER_SYSTEM_SET:"+a.Name);
        if(ProfileAuthoring.Parse(a.PhysicalProfileSourcesJson)?.Air?.Any(x=>x.CommonCavCalendar is not null)==true&&(!d.CanonicalAhuProjection||d.SystemKind!=H5057SystemKind.ConstantVolumeProcess))
            throw new InvalidOperationException("HF2A-HF3: remove the common CAV calendar before changing the canonical CAV classification.");
        if(ProfileAuthoring.Parse(a.PhysicalProfileSourcesJson)?.Air?.Any(x=>x.Zones.Any(z=>z.Vav is not null))==true&&(!d.CanonicalAhuProjection||d.SystemKind!=H5057SystemKind.VariableVolumeProcess))
            throw new InvalidOperationException("HF7HF3: remove physical VAV control before changing canonical VAV classification.");
        if(draft.HourlySections.Enabled)
        {
            var projected=AhuNormativeProjection.Resolve(draft.HourlySections,draft.Humidifier,draft.AirHeating);
            AhuNormativeProjection.ValidateNormativeOwner(_plan!.Systems!,projected);
            AhuNormativeProjection.ValidateSharedProjectionInputs(d,_plan!.Systems!.Ventilation);
            if(d.CanonicalAhuProjection)
            {
                var effective=AhuNormativeProjection.BindRecovery(d,ProfileAuthoring.Parse(a.PhysicalProfileSourcesJson),IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ParseZoneManager(a.NativeAhuInventoryJson));
                // On first activation the unchanged legacy draft can be migrated.
                // Thereafter reject edits of the derived properties rather than silently ignoring them.
                var old=VentilationCustomization(a);
                var sameSource=d.HeatRecoveryMode==effective.HeatRecoveryMode&&d.HeatRecoveryTemperatureEfficiency==effective.HeatRecoveryTemperatureEfficiency&&d.HeatRecoveryMoistureEfficiency==effective.HeatRecoveryMoistureEfficiency;
                var unchangedLegacy=old?.CanonicalAhuProjection!=true&&d.HeatRecoveryMode==a.VentHeatRecoveryMode&&d.HeatRecoveryTemperatureEfficiency==a.VentHeatRecoveryTemperatureEfficiency&&d.HeatRecoveryMoistureEfficiency==a.VentHeatRecoveryMoistureEfficiency;
                if(!sameSource&&!unchangedLegacy)throw new InvalidOperationException("HF2DQ-HF2-HOLD: edit recovery efficiency in the physical air passport, not the derived H5057 fields.");
                // Preserve previous legacy-only settings; do not persist a second physical authority.
                d=d with{HeatRecoveryMode=a.VentHeatRecoveryMode,HeatRecoveryTemperatureEfficiency=a.VentHeatRecoveryTemperatureEfficiency,HeatRecoveryMoistureEfficiency=a.VentHeatRecoveryMoistureEfficiency};
            }
            if(draft.Humidifier is not null)draft.HourlySections.MonthlyHumidityRequirement=H5057HumidityRequirement.None;
            if(draft.AirHeating is not null)draft.HourlySections.MonthlyHeatingTopology=H5057AirHeatingTopology.None;
            var candidate=AhuAuthoring.Apply(_plan!.Systems!,draft.HourlySections,d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,d.SystemTypeId!="NATURAL",_plan.Rows.Select(x=>x.ZoneId).ToArray(),a.StableId);
            AhuAuthoring.ValidateConnectedSections(candidate);
            _=CoolingProjection.Resolve(candidate,draft.HourlySections);
        }
        if(!draft.HourlySections.Enabled&&CoolingProjection.Declared(draft.HourlySections))throw new InvalidOperationException("Clear H5058 cooling classifications before disabling the physical AHU.");
        var hourly=AhuAuthoring.Save(draft.HourlySections);
        if(a.CoolingEquipment?.RltOnlyBranch is {} branch && (d.AirTreatmentMode!="HEATING_HUMIDIFICATION_COOLING"||d.SystemTypeId=="NATURAL"||d.HeatRecoveryMode=="TEMPLATE"||branch.HeatRecoveryPresent!=(d.HeatRecoveryMode!="NONE")))throw new InvalidOperationException("Keep the installed AHU-only cooling branch consistent with explicitly declared conditioning and recovery; edit cooling first if changing topology.");
        a.Ventilation=d.SystemTypeId;
        a.VentAirflowMode=d.AirflowMode;
        a.VentDesignAirflow=d.DesignAirFlowCubicMetresPerHour;
        a.VentMechanicalCoverage=d.MechanicalCoverageFraction;
        a.VentHeatRecoveryMode=d.HeatRecoveryMode;
        a.VentHeatRecoveryTemperatureEfficiency=d.HeatRecoveryTemperatureEfficiency;
        a.VentHeatRecoveryMoistureEfficiency=d.HeatRecoveryMoistureEfficiency;
        a.VentHeatRecoveryDuctCorrection=d.HeatRecoveryDuctCorrectionFactor;
        a.VentFanDefinitionMode=d.FanDefinitionMode;
        a.VentSupplySfp=d.SupplySpecificFanPower;
        a.VentExtractSfp=d.ExtractSpecificFanPower;
        a.VentSupplyPressureRise=d.SupplyPressureRisePascal;
        a.VentExtractPressureRise=d.ExtractPressureRisePascal;
        a.VentSupplyFanEfficiency=d.SupplyFanEfficiency;
        a.VentExtractFanEfficiency=d.ExtractFanEfficiency;
        a.VentSummerBypass=d.SummerBypassAvailable;
        a.VentGroundHeatExchangerHeating=d.GroundHeatExchangerEfficiencyHeating;
        a.VentGroundHeatExchangerCooling=d.GroundHeatExchangerEfficiencyCooling;
        a.VentAirTreatmentMode=d.AirTreatmentMode;
        a.VentHeatingSupplyTemperatureLimit=d.HeatingSupplyTemperatureLimitCelsius;
        a.VentCoolingSupplyTemperatureLimit=d.CoolingSupplyTemperatureLimitCelsius;
        a.VentNightAvailable=d.NightVentilationAvailable;
        a.VentSystemKind=d.SystemKind;
        a.VentHumidifier=draft.HourlySections.Enabled?null:d.Humidifier;a.VentAirHeating=draft.HourlySections.Enabled?null:d.AirHeating;a.HourlyAhuSections=hourly;RefreshSelection();
    }
    internal CoolingDraft BuildingCoolingDraft()
    {
        var a=RequireBuildingServiceOwner(serviceScoped:true);return new(){SystemType=Enum.Parse<CoolingDraft.Technology>(a.Cooling),NominalCapacityKilowatts=a.CoolingEquipment?.NominalCapacityKilowatts,MonthlyRatedEer=a.CoolingEquipment?.MonthlyRatedEer,DxCompressorEer=a.CoolingEquipment?.DxCompressorEer,DxIndoorFanWatts=a.CoolingEquipment?.DxIndoorFanWatts,Hydronic=new(a.CoolingEquipment?.HydronicHourly),SharedHydronicJson=a.Cooling is ("WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION")?a.SharedCoolingInventoryJson:null,AbsorptionHeatCarrier=a.CoolingEquipment?.AbsorptionHeatCarrier,AbsorptionDirectElectricEfficiency=a.CoolingEquipment?.AbsorptionDirectElectricEfficiency,Existing=a.CoolingEquipment};
    }
    internal void SaveBuildingCooling(CoolingDraft draft)
    {
        if(_ref17DraftOwner is null)
        {
            var transaction=BeginEquipmentDraft(RequireBuildingServiceOwner(serviceScoped:true));
            transaction.Edit(candidate=>InEquipmentDraft(candidate,()=>SaveBuildingCooling(draft)));
            PublishEquipmentDraft(transaction);return;
        }
        var a=RequireBuildingServiceOwner(serviceScoped:true);var token=draft.SystemType.ToString();
        if(!string.IsNullOrWhiteSpace(draft.SharedHydronicJson))
        {
            if(FanCoilAuthoring.IsDeclaration(draft.SharedHydronicJson))
            {
                if(token is not ("WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION")||a.Cooling!=token||draft.Build()!=a.CoolingEquipment)throw new InvalidOperationException("Resolve the existing cooling technology and rating first; do not edit another equipment owner simultaneously.");
                var fanCoils=FanCoilAuthoring.Parse(draft.SharedHydronicJson);
                _=FanCoilAuthoring.Attach(_plan!,fanCoils);
                a.SharedCoolingInventoryJson=FanCoilAuthoring.Serialize(fanCoils);RefreshSelection();return;
            }
            if(token!="WATER_COOLED_CENTRAL_COMPRESSION"||a.Cooling!=token||draft.Build() is not null||a.CoolingEquipment is not null)throw new InvalidOperationException("Select central water cooling first and clear all competing single-circuit equipment overrides.");
            var shared=SharedCoolingAuthoring.Parse(draft.SharedHydronicJson);
            _=SharedCoolingAuthoring.Attach(_plan!,shared); // validate before changing persistent state
            a.SharedCoolingInventoryJson=SharedCoolingAuthoring.Serialize(shared);RefreshSelection();return;
        }
        if(a.SharedCoolingInventoryJson is not null&&a.Cooling is ("WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION"))
        {
            if(draft.Build()!=a.CoolingEquipment)throw new InvalidOperationException("Clear shared cooling first, solve, then edit single-circuit equipment.");
            a.SharedCoolingInventoryJson=null;
        }
        var e=draft.Build();
        if(token!=a.Cooling && (e!=null||a.CoolingEquipment!=null))throw new InvalidOperationException("Clear existing overrides and save the new technology first; resolve its equipment before editing capacity or pumps.");
        if(e!=null){var c=_plan!.Systems!.Cooling.Where(x=>x.Data!=null).Select(x=>x.Data!).ToArray();if(c.Length!=1)throw new InvalidOperationException("Resolve one existing cooling installation before overriding its equipment.");
            if(e.RltOnlyBranch is {} branch){var air=_plan.Systems.Rlt.Where(x=>x.Data!=null&&x.Data.ZoneIds.Any(c[0].ZoneIds.Contains)).Select(x=>x.Data!).ToArray();if(!AhuOnlyCoolingBinding.MatchesAirOwners(c[0],air,branch.HeatRecoveryPresent))throw new InvalidOperationException("RLT-only cooling requires matching cooling-capable AHU and recovery.");}
            _=e.Apply(c[0].CoreDefinition);
        }
        _=DefaultSelection("Cooling",token);a.Cooling=token;a.CoolingEquipment=e;RefreshSelection();
    }
    internal string ActiveSystemStableId => ActiveSystemState()?.StableId ?? "—";
    internal string ActiveSystemWorkspaceStatus => _systemsWorkspace switch
    {
        "DHW" => "H5056: source-backed DHW physical authoring; shared heating or explicitly supported per-zone direct-electric generator. Other independent generators not yet available.",
        "Lighting" => "H5059 FastTrack/Benchmark: custom System Set overrides are passed to the existing numerical lighting provider.",
        "Ventilation" => "H5057/B8110: ventilation physical overrides plus a unique building-owned n50 value; functional hygienic demand remains upstream-owned.",
        "Building" => "Building-level installed physical equipment · admitted edits only; legacy migration remains available in Advanced.",
        "District" => "External supplier factors are non-additive; H5050 national carriers remain independently sourced. Cooling stays on normative HOLD.",
        "Heating" or "Cooling" => "Canonical physical emission and distribution and provider generation bound where supported.",
        _ => "Assignments and effective zone ownership"
    };
    internal string ViewName=>_view;
    internal string FilterMode=>_filterMode;
    internal string FilterScope=>_filterScope;
    internal int FunctionalSetCount=>_sets.Count;
    internal int SystemSetCount=>_systemSets.Count;
    internal IReadOnlyList<(string Name,int Count,bool Active,bool Locked)> VisibleSetRows=>IsSystemMode
        ?_systemSets.Select(x=>(x.Name,x.ZoneIds.Count,string.Equals(x.Name,_activeSystemSetName,StringComparison.Ordinal),x.IsDefault)).ToArray()
        :_sets.Select(x=>(x.Name,x.ZoneIds.Count,string.Equals(x.Name,_activeSetName,StringComparison.Ordinal),x.IsDefault)).ToArray();
    internal bool IsInspected(string zoneId) => string.Equals(_inspectedZoneId, zoneId, StringComparison.Ordinal);
    internal void InspectZone(string zoneId)
    {
        if (string.Equals(_inspectedZoneId, zoneId, StringComparison.Ordinal)) return;
        _inspectedZoneId = zoneId;
        RefreshEditorViewOnly();
    }
    internal bool IsPicked(string zoneId)=>_effectiveSelection.Contains(zoneId);
    internal string RowValue(EawZoneReference zone)=>ValueFor(zone);
    internal string RowSet(EawZoneReference zone)=>IsSystemMode?SystemSetChipsFor(zone.ZoneId):FunctionalSetFor(zone.ZoneId);
    internal string RowSetTooltip(EawZoneReference zone)=>IsSystemMode?SystemSetsFor(zone.ZoneId):FunctionalSetFor(zone.ZoneId);
    internal IReadOnlyList<string> LegendValues=>_visible.Select(ValueFor).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    internal void SetMode(string mode)
    {
        var next=string.Equals(mode,"Systems",StringComparison.OrdinalIgnoreCase)?"Systems":"Functional";
        if(string.Equals(_managerMode,next,StringComparison.Ordinal))return;
        _managerMode=next;
        RefreshSetEditorOnly();
    }
    internal void SetView(string view)
    {
        if(!IsValidView(view)||string.Equals(_view,view,StringComparison.Ordinal))return;
        _view=view;
        RefreshEditorViewOnly();
    }
    internal void SetFilterMode(string mode){_filterMode=mode;RefreshSetEditorOnly();}
    internal void SetFilterScope(string scope){_filterScope=scope;RefreshSetEditorOnly();}
    // HF4: leaving a custom editor selection returns to the explicit Default row,
    // rather than silently selecting NONE while its old GH output remains visible.
    internal void DeactivateActiveSet(){if(IsSystemMode)_activeSystemSetName=DefaultSetName;else _activeSetName=DefaultSetName;RefreshSelection();}
    internal string? ActiveZoneSetName => IsSystemMode ? _activeSystemSetName : _activeSetName;
    internal bool ZoneBelongsToSet(string zoneId, string setName)
    {
        if (IsSystemMode)
            return _systemSets.Any(s => string.Equals(s.Name, setName, StringComparison.Ordinal) && s.ZoneIds.Contains(zoneId));
        return string.Equals(FunctionalSetFor(zoneId), setName, StringComparison.Ordinal);
    }

    // V3.2: an explicit zone-to-set edit is independent of the inspection highlight.
    // Functional Sets are exclusive. Selecting Default removes all custom ownership;
    // the virtual Default membership is reconstructed on the next SolveInstance.
    // System Sets overlap. Selecting a custom System Set adds membership without
    // removing other memberships; selecting Default clears all custom memberships.
    internal void AssignZoneToSet(string zoneId, string setName)
    {
        if (_model is null || !_model.Zones.Any(z => string.Equals(z.ZoneId, zoneId, StringComparison.Ordinal))) return;
        var changed = false;
        if (IsSystemMode)
        {
            var target = _systemSets.FirstOrDefault(x => string.Equals(x.Name, setName, StringComparison.Ordinal));
            if (target is null) return;
            if (target.IsDefault)
            {
                foreach (var other in _systemSets.Where(x => !x.IsDefault)) changed |= other.ZoneIds.Remove(zoneId);
            }
            else changed = target.ZoneIds.Add(zoneId);
        }
        else
        {
            var target = _sets.FirstOrDefault(x => string.Equals(x.Name, setName, StringComparison.Ordinal));
            if (target is null) return;
            foreach (var other in _sets.Where(x => !x.IsDefault && !ReferenceEquals(x, target)))
                changed |= other.ZoneIds.Remove(zoneId);
            if (!target.IsDefault) changed |= target.ZoneIds.Add(zoneId);
        }
        if (changed) { _inspectedZoneId = null; RefreshSelection(); }
    }

    internal void ToggleZoneInSystemSet(string zoneId, string setName)
    {
        if (!IsSystemMode || _model is null || !_model.Zones.Any(z => string.Equals(z.ZoneId, zoneId, StringComparison.Ordinal))) return;
        var target = _systemSets.FirstOrDefault(x => string.Equals(x.Name, setName, StringComparison.Ordinal));
        if (target is null) return;
        if (target.IsDefault) { AssignZoneToSet(zoneId, setName); return; }
        if (!target.ZoneIds.Remove(zoneId)) target.ZoneIds.Add(zoneId);
        _inspectedZoneId = null;
        RefreshSelection();
    }

    internal void TogglePicked(string zoneId)
    {
        if(IsSystemMode)
        {
            var active=ActiveSystemState();if(active is null||active.IsDefault)return;
            if(!active.ZoneIds.Remove(zoneId))active.ZoneIds.Add(zoneId);
            _inspectedZoneId=null;
            RefreshSelection();
            return;
        }
        var f=ActiveFunctionalState();if(f is null||f.IsDefault)return;
        if(f.ZoneIds.Remove(zoneId))
        {
            _inspectedZoneId=null;
            RefreshSelection();
            return;
        }
        foreach(var other in _sets.Where(x=>!x.IsDefault&&!ReferenceEquals(x,f)))other.ZoneIds.Remove(zoneId);
        f.ZoneIds.Add(zoneId);
        _inspectedZoneId=null;
        RefreshSelection();
    }
    internal void SelectAllVisible()
    {
        if(IsSystemMode){var a=ActiveSystemState();if(a is null||a.IsDefault)return;foreach(var z in _visible)a.ZoneIds.Add(z.ZoneId);RefreshSelection();return;}
        var f=ActiveFunctionalState();if(f is null||f.IsDefault)return;foreach(var z in _visible){foreach(var other in _sets.Where(x=>!x.IsDefault&&!ReferenceEquals(x,f)))other.ZoneIds.Remove(z.ZoneId);f.ZoneIds.Add(z.ZoneId);}RefreshSelection();
    }
    internal void ClearPicked(){if(IsSystemMode){var a=ActiveSystemState();if(a is not null&&!a.IsDefault)a.ZoneIds.Clear();}else{var f=ActiveFunctionalState();if(f is not null&&!f.IsDefault)f.ZoneIds.Clear();}RefreshSelection();}
    internal void InvertVisible(){if(IsSystemMode){var a=ActiveSystemState();if(a is null||a.IsDefault)return;foreach(var z in _visible){if(!a.ZoneIds.Remove(z.ZoneId))a.ZoneIds.Add(z.ZoneId);}RefreshSelection();return;}var f=ActiveFunctionalState();if(f is null||f.IsDefault)return;foreach(var z in _visible){if(f.ZoneIds.Remove(z.ZoneId))continue;foreach(var other in _sets.Where(x=>!x.IsDefault&&!ReferenceEquals(x,f)))other.ZoneIds.Remove(z.ZoneId);f.ZoneIds.Add(z.ZoneId);}RefreshSelection();}
    internal void ActivateSet(string name)
    {
        // HF4: set rows are selectors, not toggle-off buttons. Re-clicking an active
        // set must not unexpectedly expose the Default complement or stale output.
        // A selected-zone GH output must reflect this choice after its real solution.
        if(IsSystemMode)
        {
            if(!_systemSets.Any(x=>x.Name==name) || _activeSystemSetName==name)return;
            _activeSystemSetName=name;
        }
        else
        {
            if(!_sets.Any(x=>x.Name==name) || _activeSetName==name)return;
            _activeSetName=name;
        }
        RefreshSelection();
    }
    internal void AddSet(string name)
    {
        name=(name??string.Empty).Trim();if(string.IsNullOrWhiteSpace(name)||string.Equals(name,DefaultSetName,StringComparison.OrdinalIgnoreCase))return;
        if(IsSystemMode){var baseName=name;var n=2;while(_systemSets.Any(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))name=$"{baseName} {n++:00}";_systemSets.Add(new ManagedSystemSetState{Name=name});_activeSystemSetName=name;}
        else{var baseName=name;var n=2;while(_sets.Any(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))name=$"{baseName} {n++:00}";_sets.Add(new ManagedFunctionalSetState{Name=name,ProviderId="AT2025",ProfileId=IndoorConditionsProviders.DefaultProfile("AT2025")});_activeSetName=name;}RefreshSelection();
    }
    internal void DeleteActiveSet(){if(IsSystemMode){var a=ActiveSystemState();if(a is null||a.IsDefault)return;var graph=ActiveMultiEmitterGraph();_multiEmitterUiJson=MultiEmitterAuthoring.Save(graph with {Terminals=graph.Terminals.Where(t=>t.SetId!=a.StableId).ToArray()});_systemSets.Remove(a);_activeSystemSetName=DefaultSetName;}else{var a=ActiveFunctionalState();if(a is null||a.IsDefault)return;_sets.Remove(a);_activeSetName=DefaultSetName;}RefreshSelection();}
    internal void RenameActiveSet(string name)
    {
        name=(name??string.Empty).Trim();if(string.IsNullOrWhiteSpace(name)||string.Equals(name,DefaultSetName,StringComparison.OrdinalIgnoreCase))return;
        if(IsSystemMode){var a=ActiveSystemState();if(a is null||a.IsDefault||_systemSets.Any(x=>!ReferenceEquals(x,a)&&string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))return;var old=a.Name;a.Name=name;if(_activeSystemSetName==old)_activeSystemSetName=name;}
        else{var a=ActiveFunctionalState();if(a is null||a.IsDefault||_sets.Any(x=>!ReferenceEquals(x,a)&&string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))return;var old=a.Name;a.Name=name;if(_activeSetName==old)_activeSetName=name;}RefreshSelection();
    }
    internal IReadOnlyList<string> FunctionalProviderIds => _projectProfiles.Count==0
        ? IndoorConditionsProviders.ProviderIds
        : IndoorConditionsProviders.ProviderIds.Concat(new[]{"PROJECT"}).ToArray();
    internal IReadOnlyList<IndoorConditionsProviders.ProfileOption> FunctionalProfiles(string provider)
        => string.Equals(provider,"PROJECT",StringComparison.OrdinalIgnoreCase)
            ? _projectProfiles.Select(x=>new IndoorConditionsProviders.ProfileOption(x.Name,$"{x.Name} · {x.BaseProviderId}/{x.BaseProfileId}")).ToArray()
            : IndoorConditionsProviders.Profiles(provider);
    internal string ActiveProfileSourceSummary()
    {
        var a=ActiveFunctionalState();if(a is null)return "—";
        if(a.ProviderId!="PROJECT")return $"{a.ProviderId}/{a.ProfileId}{(string.IsNullOrWhiteSpace(a.ScenarioId)?string.Empty:"/"+a.ScenarioId)}";
        var p=_projectProfiles.FirstOrDefault(x=>x.Name==a.ProfileId);return p is null?"PROJECT / unresolved":$"PROJECT / {p.Name} ← {p.BaseProviderId}/{p.BaseProfileId}{(string.IsNullOrWhiteSpace(p.BaseScenarioId)?string.Empty:"/"+p.BaseScenarioId)}";
    }
    internal void SetProvider(string provider)
    {
        var a=ActiveFunctionalState();if(a is null)return;
        if(string.Equals(provider,"PROJECT",StringComparison.OrdinalIgnoreCase))
        {
            var p=_projectProfiles.FirstOrDefault();if(p is null)return;
            a.ProviderId="PROJECT";a.ProfileId=p.Name;a.ScenarioId=string.Empty;a.ProfileOverrides=new();a.SiaOverrides=new();RefreshSelection();return;
        }
        a.ProviderId=IndoorConditionsProviders.NormalizeProvider(provider);a.ProfileId=a.IsDefault&&a.ProviderId=="AT2025"?DefaultFunctionalProfile:IndoorConditionsProviders.DefaultProfile(a.ProviderId);a.ScenarioId=a.ProviderId=="SIA2024"?"Standard":string.Empty;a.ProfileOverrides=new();a.SiaOverrides=new();RefreshSelection();
    }
    internal void SetProfile(string profile)
    {
        var a=ActiveFunctionalState();if(a is null)return;
        if(a.ProviderId=="PROJECT"&&!_projectProfiles.Any(x=>string.Equals(x.Name,profile,StringComparison.Ordinal)))return;
        a.ProfileId=profile;if(a.ProviderId!="PROJECT"){a.ProfileOverrides=new();a.SiaOverrides=new();}RefreshSelection();
    }
    internal void SetScenario(string scenario){var a=ActiveFunctionalState();if(a is null||a.ProviderId!="SIA2024")return;a.ScenarioId=scenario;a.ProfileOverrides=new();a.SiaOverrides=new();RefreshSelection();}
    internal (string Provider,string Profile,string Scenario)? ActiveBinding(){var a=ActiveFunctionalState();return a is null?null:(a.ProviderId,a.ProfileId,a.ScenarioId);}
    internal string CloneActiveAsProjectProfile(string requestedName)
    {
        var a=ActiveFunctionalState();if(a is null)throw new InvalidOperationException("No active Functional set.");
        var name=(requestedName??string.Empty).Trim();if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Project profile name is required.");
        var baseName=name;var n=2;while(_projectProfiles.Any(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))name=$"{baseName} {n++:00}";
        string baseProvider,baseProfile,baseScenario;UsageProfileOverrides overrides;Sia2024CanonicalOverrides siaOverrides;
        if(a.ProviderId=="PROJECT")
        {
            var p=_projectProfiles.FirstOrDefault(x=>string.Equals(x.Name,a.ProfileId,StringComparison.Ordinal))??throw new InvalidOperationException("Active project profile is unresolved.");
            baseProvider=p.BaseProviderId;baseProfile=p.BaseProfileId;baseScenario=p.BaseScenarioId;overrides=p.Overrides;siaOverrides=p.SiaOverrides.Clone();
        }
        else
        {
            baseProvider=a.ProviderId;baseProfile=a.ProfileId;baseScenario=a.ScenarioId;overrides=a.ProfileOverrides;siaOverrides=a.SiaOverrides.Clone();
        }
        _projectProfiles.Add(new ManagedProjectProfileState{Name=name,BaseProviderId=baseProvider,BaseProfileId=baseProfile,BaseScenarioId=baseScenario,Overrides=overrides,SiaOverrides=siaOverrides});
        a.ProviderId="PROJECT";a.ProfileId=name;a.ScenarioId=string.Empty;a.ProfileOverrides=new();RefreshSelection();return name;
    }

    private static bool OverrideIsSet(UsageProfileOverrides o,string key)=>key switch
    {
        "HeatingSetpoint"=>o.HeatingSetpointCelsius.HasValue,
        "CoolingSetpoint"=>o.CoolingSetpointCelsius.HasValue,
        "HygienicAch"=>o.HygienicAirChangePerHour.HasValue,
        "RltAch"=>o.RltAirChangePerHour.HasValue,
        "NightAch"=>o.NightAirChangePerHour.HasValue,
        "InternalGainsH"=>o.InternalGainsHeatingWattsPerSquareMetre.HasValue,
        "InternalGainsC"=>o.InternalGainsCoolingWattsPerSquareMetre.HasValue,
        "DhwDemand"=>o.DailyDhwHeatDemandWhPerSquareMetre.HasValue,
        "DailyUsageHours"=>o.DailyUsageHours.HasValue,
        "DailyRltHours"=>o.DailyRltHours.HasValue,
        "AnnualLightingDay"=>o.AnnualLightingHoursDay.HasValue,
        "AnnualLightingNight"=>o.AnnualLightingHoursNight.HasValue,
        "AnnualRltDays"=>o.AnnualRltDays.HasValue,
        "DailyHeatingHours"=>o.DailyHeatingHours.HasValue,
        "AnnualHeatingDays"=>o.AnnualHeatingDays.HasValue,
        "DailyCoolingHours"=>o.DailyCoolingHours.HasValue,
        "DailyNightVentHours"=>o.DailyNightVentilationHours.HasValue,
        "AnnualCoolingDays"=>o.AnnualCoolingDays.HasValue,
        "MaintainedIlluminance"=>o.MaintainedIlluminanceLux.HasValue,
        "PersonGainFraction"=>o.PersonGainFraction.HasValue,
        "OccupancyArea"=>o.OccupancyAreaSquareMetresPerPerson.HasValue,
        "EquipmentPower"=>o.EquipmentPowerWattsPerSquareMetre.HasValue,
        "ProcessPower"=>o.ProcessPowerWattsPerSquareMetre.HasValue,
        "LightingReferencePower"=>o.LightingReferencePowerWattsPerSquareMetre.HasValue,
        "LightingTargetLux"=>o.LightingTargetLux.HasValue,
        "MonthlyUsageDays"=>o.MonthlyUsageDays is not null,
        "Occupancy24"=>o.Occupancy24 is not null,
        "Equipment24"=>o.Equipment24 is not null,
        "Lighting24"=>o.Lighting24 is not null,
        "Ventilation24"=>o.Ventilation24 is not null,
        "MonthlyScheduleModifiers"=>o.MonthlyScheduleModifiers is not null,
        _=>false
    };

    private static UsageProfileOverrides WithFunctionalOverride(UsageProfileOverrides o,string key,double? value)=>key switch
    {
        "HeatingSetpoint"=>o with {HeatingSetpointCelsius=value},
        "CoolingSetpoint"=>o with {CoolingSetpointCelsius=value},
        "HygienicAch"=>o with {HygienicAirChangePerHour=value},
        "RltAch"=>o with {RltAirChangePerHour=value},
        "NightAch"=>o with {NightAirChangePerHour=value},
        "InternalGainsH"=>o with {InternalGainsHeatingWattsPerSquareMetre=value},
        "InternalGainsC"=>o with {InternalGainsCoolingWattsPerSquareMetre=value},
        "DhwDemand"=>o with {DailyDhwHeatDemandWhPerSquareMetre=value},
        "DailyUsageHours"=>o with {DailyUsageHours=value},
        "DailyRltHours"=>o with {DailyRltHours=value},
        "AnnualLightingDay"=>o with {AnnualLightingHoursDay=value},
        "AnnualLightingNight"=>o with {AnnualLightingHoursNight=value},
        "AnnualRltDays"=>o with {AnnualRltDays=value},
        "DailyHeatingHours"=>o with {DailyHeatingHours=value},
        "AnnualHeatingDays"=>o with {AnnualHeatingDays=value},
        "DailyCoolingHours"=>o with {DailyCoolingHours=value},
        "DailyNightVentHours"=>o with {DailyNightVentilationHours=value},
        "AnnualCoolingDays"=>o with {AnnualCoolingDays=value},
        "MaintainedIlluminance"=>o with {MaintainedIlluminanceLux=value},
        "PersonGainFraction"=>o with {PersonGainFraction=value,EquipmentGainFraction=value.HasValue?1d-value.Value:null},
        "OccupancyArea"=>o with {OccupancyAreaSquareMetresPerPerson=value},
        "EquipmentPower"=>o with {EquipmentPowerWattsPerSquareMetre=value},
        "ProcessPower"=>o with {ProcessPowerWattsPerSquareMetre=value},
        "LightingReferencePower"=>o with {LightingReferencePowerWattsPerSquareMetre=value},
        "LightingTargetLux"=>o with {LightingTargetLux=value},
        _=>throw new ArgumentOutOfRangeException(nameof(key),key,"Unknown Functional profile parameter.")
    };

    private static UsageProfileOverrides WithFunctionalScheduleOverride(UsageProfileOverrides o,string key,IReadOnlyList<double>? values)=>key switch
    {
        "MonthlyUsageDays"=>o with {MonthlyUsageDays=values?.ToArray()},
        "Occupancy24"=>o with {Occupancy24=values?.ToArray()},
        "Equipment24"=>o with {Equipment24=values?.ToArray()},
        "Lighting24"=>o with {Lighting24=values?.ToArray()},
        "Ventilation24"=>o with {Ventilation24=values?.ToArray()},
        "MonthlyScheduleModifiers"=>o with {MonthlyScheduleModifiers=values?.ToArray()},
        _=>throw new ArgumentOutOfRangeException(nameof(key),key,"Unknown Functional schedule parameter.")
    };

    private static string RowStatus(bool overridden,bool hasSource,bool editable,string missing="NOT PROVIDED")
        => overridden?"OVERRIDE":hasSource?"SOURCE":editable?"PROJECT":missing;

    private IReadOnlyList<FunctionalProfileParameterRow> ActiveFunctionalProfileParameters()=>FunctionalProfileParametersFor(ActiveFunctionalState());
    internal PropertyValue? FunctionalProperty(string key)
    {
        var row=ActiveFunctionalProfileParameters().FirstOrDefault(r=>r.Key==key);
        if(row is null||key.StartsWith("SIA:",StringComparison.Ordinal)||row.TextValue is not null||!row.Editable)return null;
        var state=ActiveFunctionalState()!;
        _=ResolveFunctionalSource(state,out _,out var provider,out var profile,out var scenario,out var provenance,out _);
        return PropertyValue.Numeric(key,row.Unit,row.DefaultValue,row.Overridden?row.EffectiveValue:null,row.EffectiveValue,
            $"{provider}/{profile}/{scenario}; {provenance}; Actual Functional Set {state.Name}; existing usage-profile resolver (not annual calculation result)");
    }
    internal PropertyValue? HeatingProperty(string key)
    {
        if(!PropertyProjection.IsHeatingPipeKey(key))return null;
        var a=ActiveSystemState();if(a is null)return null;
        var unit=key is "HeatingFlowDesign" or "HeatingReturnDesign"?"°C":"m";
        var authored=AuthoredNumericForEditor(key);
        var source="Actual H5056 distribution input; Tables 25–28; per-zone BF/BGF, system-unit basis; not Ref/Zul or annual consumption.";
        PropertyValue Unresolved(string reason)=>new(key,unit,"Unavailable",authored.HasValue?PropertyValue.Number(authored,unit):"—","Unavailable","UNRESOLVED",source+" "+reason);
        if(!_ref14dSnapshotCurrent)return Unresolved("Assignment snapshot stale or unavailable; solve Zone Manager first.");
        // Never reconstruct a source default by clearing a property on an imported physical
        // contract, or mix a default System Set with higher-priority zone overrides.
        if(!a.IsDefault||_systemSets.Count!=1||!CapacityRoute(_plan)||_model is null)
            return Unresolved("Independent or competing owner: reset default not established for this topology.");
        var defs=ActiveHeatingDefinitions();
        if(defs.Length==0||defs.Any(d=>d.DirectEquipmentRows is not null||d.AnnexCProjectPlant is not null))return Unresolved("No ordinary source-backed heating definitions.");
        try
        {
            var effective=new List<double>();var automatic=new List<double>();
            foreach(var d in defs)
            {
                var zone=_model.Zones.Single(z=>z.ZoneId==d.ZoneId.Value);
                var bgf=zone.FloorAreaM2;
                if(!double.IsFinite(bgf)||bgf<=0)return Unresolved("Zone geometry unresolved.");
                var bf=IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(bgf);
                effective.Add(PropertyProjection.PipeValue(d,key,bf,bgf));
                automatic.Add(PropertyProjection.PipeValue(authored.HasValue?PropertyProjection.WithoutPipeDeclaration(d,key):d,key,bf,bgf));
            }
            return new(key,unit,PropertyProjection.Uniform(automatic,unit),authored.HasValue?PropertyValue.Number(authored,unit):"—",
                PropertyProjection.Uniform(effective,unit),authored.HasValue?"OVERRIDE":"AUTO",source);
        }
        catch(Exception ex){return Unresolved(ex.Message);}
    }
    internal PropertyValue? SystemProperty(string key)
    {
        if(PropertyProjection.IsHeatingPipeKey(key))return HeatingProperty(key);
        var heatPrefix=EquipmentActionKeys.HourlyHeatingCapacityPrefix;var coolPrefix=EquipmentActionKeys.HourlyCoolingCapacityPrefix;var airPrefix=EquipmentActionKeys.HourlyTerminalFlowPrefix;
        var service=key.StartsWith(heatPrefix,StringComparison.Ordinal)?"Heating":key.StartsWith(coolPrefix,StringComparison.Ordinal)?"Cooling":key.StartsWith(airPrefix,StringComparison.Ordinal)?"Ventilation":null;
        if(service is null)return null;
        var zone=key[(service=="Heating"?heatPrefix.Length:service=="Cooling"?coolPrefix.Length:airPrefix.Length)..];
        var unit=service=="Ventilation"?"m³/h":"W";
        var source=service=="Ventilation"?"Actual common hourly airflow allocation; automatic volume-proportional baseline; reset affects entire group.":"Actual local hourly rated capacity; Auto inherits System Set rating; no rating is not a physical nameplate.";
        PropertyValue Missing(string why)=>new(key,unit,"Unavailable","—","Unavailable","UNRESOLVED",source+" "+why);
        if(!_ref14dSnapshotCurrent||_plan is null||_model is null)return Missing("Assignment snapshot stale or unavailable.");
        try
        {
            if(service=="Ventilation")
            {
                if(!OrdinaryTerminals.Eligible(_plan))return Missing("No eligible ordinary hourly owner.");
                var group=OrdinaryTerminals.Groups(_plan.Systems!).SingleOrDefault(g=>g.Zones.Contains(zone));
                if(group is null)return Missing("No unambiguous airflow owner.");
                var automatic=OrdinaryTerminals.Baseline(group,_model)[zone];
                var saved=_ref14c4AirAllocations.SingleOrDefault(a=>a.FlowM3h.ContainsKey(zone));
                var actual=saved is null?automatic:OrdinaryTerminals.Resolve(_plan.Systems!,_model,_ref14c4AirAllocations)[zone]*3600d;
                return PropertyValue.Numeric(key,unit,automatic,saved?.FlowM3h[zone],actual,source+" "+group.Key);
            }
            if(!CapacityRoute(_plan)||!_plan.ZoneHvacLimits.TryGetValue(zone,out var limit))return Missing("No eligible ordinary hourly owner.");
            var inherited=ResolveZoneHvacLimits(_plan,true,zone)[zone];
            var installed=service=="Heating"?limit.HeatingInstalled:limit.CoolingInstalled;
            if(installed==false)return new(key,unit,"Not installed","—","0 W","INACTIVE",source);
            if(installed!=true)return Missing("Installation unresolved.");
            var local=_ref14c3ZoneCapacity.SingleOrDefault(x=>x.ZoneId==zone&&x.Service==service);
            var auto=service=="Heating"?inherited.HeatingEmitterCapWatts:inherited.CoolingEmitterCapWatts;
            var eff=service=="Heating"?limit.HeatingEmitterCapWatts:limit.CoolingEmitterCapWatts;
            string Display(double? x)=>x.HasValue?PropertyValue.Number(x,unit):"No rating (1 MW solver ceiling)";
            return new(key,unit,Display(auto),local is null?"—":Display(local.Watts),Display(eff),local is null?"AUTO":"OVERRIDE",source);
        }
        catch(Exception ex){return Missing(ex.Message);}
    }
    // Detached re-resolution of a selected reset, without changing authored state.
    private EawBuildingSystems? AutoResolvedBuildingSystems(Func<EawZoneSystemBinding,EawZoneSystemBinding> reset)
    {
        if(!_ref14dSnapshotCurrent||_model is null||_ref14d2BaseSystems is null||_ref14d2BaseIndoor is null)return null;
        var bindings=_resolvedSystemBindings.Select(reset).Select(b=>b with {
            HeatingPhysical=b.HeatingPhysical?.HasOverrides==true?b.HeatingPhysical:null,
            CoolingPhysical=b.CoolingPhysical?.HasOverrides==true?b.CoolingPhysical:null,
            VentilationPhysical=b.VentilationPhysical?.HasOverrides==true?b.VentilationPhysical:null,
            DhwPhysical=b.DhwPhysical?.HasOverrides==true?b.DhwPhysical:null}).ToArray();
        var result=ZoneAssignmentRuntime.Resolve(_model,_ref14d2BaseIndoor,_ref14d2BaseSystems,null,Array.Empty<EawZoneOverride>(),_resolvedBindings,bindings,_buildingN50Override,_zoneProfileOverrides);
        return result.Ready&&!result.Plan.IsPlaceholder?result.Systems:null;
    }
    internal IReadOnlyList<PropertyValue> BuildingEquipmentProperties(string section)
    {
        var rows=new List<PropertyValue>();
        if(!_ref14dSnapshotCurrent||_plan?.Systems is not {} actual||_model is null)return rows;
        var seed=InstalledMonthlyEquipmentEditSeed();
        if(!string.IsNullOrWhiteSpace(seed)&&section is not ("AHU" or "Cooling"))return EquipmentInputProjection.DeclaredFields(seed,section);
        ManagedSystemSetState a;
        try{a=RequireBuildingServiceOwner();}catch(InvalidOperationException){return EquipmentResultProjection.Owners(actual,section);}
        var source="Actual ordinary frozen equipment input; Auto = existing resolver with selected override reset; before national sizing/settlement.";
        void Add(string key,string unit,double? ov,Func<EawBuildingSystems,double?> get,Func<EawZoneSystemBinding,EawZoneSystemBinding> reset)
        {
            try{var e=get(actual);var auto=ov.HasValue?AutoResolvedBuildingSystems(reset):actual;
                rows.Add(EquipmentInputProjection.Input(key,unit,auto is null?null:get(auto),ov,e,source));}
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or NotSupportedException)
            {rows.Add(EquipmentInputProjection.Input(key,unit,null,ov,null,source+" "+ex.Message));}
        }
        H5056HeatingDhwDefinition Heating(EawBuildingSystems s)=>s.Heating.SelectMany(h=>h.Data?.CoreDefinitions??Array.Empty<H5056HeatingDhwDefinition>()).Single();
        H5056DhwLossInput Dhw(EawBuildingSystems s)
        {
            var d=s.Dhw.Select(h=>h.Data).SingleOrDefault()??throw new InvalidOperationException("No unique DHW owner.");
            if(d.AuthoredLossInput is {} input)return input;
            var h=Heating(s);return h.DhwTopology?.LossInput??(H5056ResolvedHeatingEquipment.TryDhw(h,out var r)?r:throw new InvalidOperationException("DHW source unavailable."));
        }
        EawRltSystemData Air(EawBuildingSystems s)=>s.Rlt.Select(x=>x.Data).OfType<EawRltSystemData>().Single();
        H5058CoolingDefinition Cool(EawBuildingSystems s)=>s.Cooling.Select(x=>x.Data?.CoreDefinition).OfType<H5058CoolingDefinition>().Single();
        if(section=="Generation" && AhuSharedHeating.IsPhysicalRatingApplicable(actual))
        {
            var h=actual.Heating.Single().Data!;
            rows.Add(EquipmentInputProjection.Input("HeatingGeneratorNominal","kW",null,a.SharedHourlyHeatingNominal,h.ResolvedGenerationPlant!.Generators[0].RatedThermalPowerKilowatts,
                "One shared physical hourly generator nameplate; national per-zone sizing remains unchanged."));
            foreach(var z in (h.ZoneIds.Count>1?h.ZoneIds.Select(x=>x.Value):Enumerable.Empty<string>()).Concat(a.SharedHourlyHeatingWeights.Keys).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal))
            {
                double? w=a.SharedHourlyHeatingWeights.TryGetValue(z,out var v)?v:null;
                rows.Add(EquipmentInputProjection.Input("HeatingAllocation:"+z,"",null,w,w,
                    h.ZoneIds.Any(x=>x.Value==z)?"Explicit relative dispatch weight for connected heating circuit; normalized only when all zones declared.":"Stale zone: reset this weight before calculating."));
            }
        }
        if((section is "Generation" or "Storage") && _model.Zones.Count()==1)
        {
            if(section=="Generation")
            {
                Add("HeatingGeneratorEfficiency","",a.HeatingGeneratorEfficiency,s=>EquipmentInputProjection.HeatingValue(Heating(s),"HeatingGeneratorEfficiency"),b=>b.HeatingPhysical is {} h?b with{HeatingPhysical=h with{GeneratorEfficiency=null}}:b);
                Add("HeatingHeatPumpF0","",a.HeatingHeatPumpF0,s=>EquipmentInputProjection.HeatingValue(Heating(s),"HeatingHeatPumpF0"),b=>b.HeatingPhysical is {} h?b with{HeatingPhysical=h with{HeatPumpQualityFactor=null}}:b);
                if(actual.Heating.Select(h=>h.Data).OfType<EawHeatingSystemData>().SingleOrDefault() is {} nominalOwner && nominalOwner.CoreDefinitions.Count==1 && nominalOwner.CoreDefinitions[0].GeneratorClassification?.IndependentProductionGenerator==true && nominalOwner.Generator.Primary is null && nominalOwner.Generator.Secondary is null && nominalOwner.Generator.Section18BoilerSelector is null)
                    Add("HeatingGeneratorNominal","kW",a.HeatingGeneratorNominal,s=>s.Heating.Select(h=>h.Data).OfType<EawHeatingSystemData>().Single().Generator.RatedPowerKilowatts,b=>b.HeatingPhysical is {} h?b with{HeatingPhysical=h with{NominalGeneratorPowerKilowatts=null}}:b);
                Add("HeatingGeneratorMaxAvailable","kW",a.HeatingGeneratorMaxAvailable,s=>s.Heating.Select(h=>h.Data).OfType<EawHeatingSystemData>().Single().Generator.MaximumAvailableThermalPowerKilowatts,b=>b.HeatingPhysical is {} h?b with{HeatingPhysical=h with{MaximumAvailableThermalPowerKilowatts=null}}:b);
            }
            else {Add("HeatingStorageVolume","l",a.HeatingStorageVolume,s=>EquipmentInputProjection.HeatingValue(Heating(s),"HeatingStorageVolume"),b=>b.HeatingPhysical is {} h?b with{HeatingPhysical=h with{HeatingStorageLitres=null}}:b);
                try{rows.AddRange(EquipmentResultProjection.StorageDetails(Heating(actual)));}catch(InvalidOperationException){} }
        }
        if((section is "DHW" or "Storage" or "Distribution") && _model.Zones.Count()==1)
        {
            var bgf=_model.Zones.Single().FloorAreaM2;
            var bf=IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(bgf);
            void D(string key,string unit,double? ov,Func<EawDhwPhysicalCustomization,EawDhwPhysicalCustomization> reset)=>Add(key,unit,ov,s=>EquipmentInputProjection.DhwValue(Dhw(s),bf,bgf,key),b=>b.DhwPhysical is {} d?b with{DhwPhysical=reset(d)}:b);
            if(section is "DHW" or "Distribution"){
                D("DhwDistributionLength","m",a.DhwDistributionLength,d=>d with{DistributionLengthMetres=null});D("DhwRiserLength","m",a.DhwRiserLength,d=>d with{RiserLengthMetres=null});D("DhwBranchLength","m",a.DhwBranchLength,d=>d with{BranchLengthMetres=null});
                D("DhwCirculationDistributionLength","m",a.DhwCirculationDistributionLength,d=>d with{CirculationDistributionLengthMetres=null});D("DhwCirculationRiserLength","m",a.DhwCirculationRiserLength,d=>d with{CirculationRiserLengthMetres=null});}
            if(section is "DHW" or "Storage")D("DhwStorageVolume","l",a.DhwStorageVolume,d=>d with{StorageVolumeLitres=null});
        }
        if(section=="AHU")
        {
            double? Flow(EawBuildingSystems s){var v=s.Ventilation.Select(x=>x.CoreVentilation?.MechanicalAirFlowCubicMetresPerHour).ToArray();return v.Length>0&&v.All(x=>x.HasValue)?v.Sum(x=>x!.Value):null;}
            Add("VentDesignAirflow","m³/h",a.VentAirflowMode=="CUSTOM"?a.VentDesignAirflow:null,Flow,b=>b.VentilationPhysical is {} v?b with{VentilationPhysical=v with{AirflowMode="AUTOMATIC",DesignAirFlowCubicMetresPerHour=null}}:b);
            Add("VentMechanicalCoverage","",a.VentMechanicalCoverage!=1?a.VentMechanicalCoverage:null,s=>s.Ventilation.Select(v=>v.CoreVentilation!.MechanicalVentilatedVolumeFraction).Distinct().Single(),b=>b.VentilationPhysical is {} v?b with{VentilationPhysical=v with{MechanicalCoverageFraction=1}}:b);
            void V(string key,string unit,double? ov,Func<EawRltSystemData,double?> get,Func<EawVentilationPhysicalCustomization,EawVentilationPhysicalCustomization> reset)=>Add(key,unit,ov,s=>get(Air(s)),b=>b.VentilationPhysical is {} v?b with{VentilationPhysical=reset(v)}:b);
            V("VentHeatRecoveryTemperatureEfficiency","",a.VentHeatRecoveryMode=="NONE"?null:a.VentHeatRecoveryTemperatureEfficiency,v=>v.HeatRecoveryFraction,v=>v with{HeatRecoveryMode="TEMPLATE",HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null});
            V("VentHeatRecoveryMoistureEfficiency","",a.VentHeatRecoveryMode=="NONE"?null:a.VentHeatRecoveryMoistureEfficiency,v=>v.MoistureRecoveryFraction,v=>v with{HeatRecoveryMode="TEMPLATE",HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null});
            Add("VentHeatRecoveryDuctCorrection","",a.VentHeatRecoveryDuctCorrection,s=>s.Ventilation.Select(v=>v.CoreVentilation!.HeatRecoveryDuctCorrectionFactor).Distinct().Single(),b=>b.VentilationPhysical is {} v?b with{VentilationPhysical=v with{HeatRecoveryDuctCorrectionFactor=null}}:b);
            V("VentHeatingSupplyTemperatureLimit","°C",a.VentHeatingSupplyTemperatureLimit,v=>v.HeatingSupplyTemperatureLimitCelsius,v=>v with{HeatingSupplyTemperatureLimitCelsius=null});
            V("VentCoolingSupplyTemperatureLimit","°C",a.VentCoolingSupplyTemperatureLimit,v=>v.CoolingSupplyTemperatureLimitCelsius,v=>v with{CoolingSupplyTemperatureLimitCelsius=null});
            EawVentilationPhysicalCustomization FanAuto(EawVentilationPhysicalCustomization v)=>v with{FanDefinitionMode="NORMATIVE_SFP",SupplySpecificFanPower=null,ExtractSpecificFanPower=null,SupplyPressureRisePascal=null,ExtractPressureRisePascal=null,SupplyFanEfficiency=null,ExtractFanEfficiency=null};
            foreach(var extract in new[]{false,true})
            {
                var prefix=extract?"Extract":"Supply";
                if(a.VentFanDefinitionMode=="PRESSURE_EFFICIENCY"){
                    V("Vent"+prefix+"Sfp","W/(m³/s)",null,v=>EquipmentInputProjection.FanSfp(v,extract),FanAuto);
                    var r=rows[^1];var baseline=AutoResolvedBuildingSystems(b=>b.VentilationPhysical is {} v?b with{VentilationPhysical=FanAuto(v)}:b);
                    double? autoSfp=null;try{if(baseline is not null)autoSfp=EquipmentInputProjection.FanSfp(Air(baseline),extract);}catch(InvalidOperationException){}
                    rows[^1]=r with{Auto=autoSfp.HasValue?PropertyValue.Number(autoSfp,r.Unit):"Deferred / not declared",Override="Pressure / efficiency",Status=r.Status=="UNRESOLVED"?r.Status:"DERIVED"};
                }else V("Vent"+prefix+"Sfp","W/(m³/s)",a.VentFanDefinitionMode=="CUSTOM_SFP"?(extract?a.VentExtractSfp:a.VentSupplySfp):null,v=>EquipmentInputProjection.FanSfp(v,extract),FanAuto);
                if(a.VentFanDefinitionMode=="PRESSURE_EFFICIENCY"){
                    V("Vent"+prefix+"Pressure","Pa",extract?a.VentExtractPressureRise:a.VentSupplyPressureRise,v=>extract?v.ExtractPressureRisePascal:v.SupplyPressureRisePascal,FanAuto);
                    V("Vent"+prefix+"Efficiency","",extract?a.VentExtractFanEfficiency:a.VentSupplyFanEfficiency,v=>extract?v.ExtractFanEfficiency:v.SupplyFanEfficiency,FanAuto);
                }
            }
        }
        if(section=="Cooling")
        {
            Add("CoolingNominalCapacity","kW",a.CoolingEquipment?.NominalCapacityKilowatts,s=>Cool(s) is {} c&&c.CapacityResolutionMode!=H5058CoolingCapacityResolutionMode.AnnexAAuto&&c.NominalCoolingCapacityKilowatts>0?c.NominalCoolingCapacityKilowatts:null,
                b=>b.CoolingPhysical is {CoolingEquipment:{ } e} h?b with{CoolingPhysical=h with{CoolingEquipment=e with{NominalCapacityKilowatts=null}}}:b);
            Add("CoolingGenerationEer","",null,s=>EquipmentInputProjection.StaticDxEer(Cool(s)),b=>b);
        }
        return rows.Count>0?rows:EquipmentResultProjection.Owners(actual,section);
    }
    internal bool CanEditEquipmentProperty(string section,string key)
    {
        if(!_ref14dSnapshotCurrent||!CanSaveBuildingEquipment)return false;
        ManagedSystemSetState a;try{a=RequireBuildingServiceOwner();}catch(InvalidOperationException){return false;}
        var row=BuildingEquipmentProperties(section).SingleOrDefault(x=>x.Key==key);
        if(row is null||row.Status is "READ ONLY" or "DECLARED" or "DERIVED")return false;
        if(section=="Generation" && AhuSharedHeating.IsPhysicalRatingApplicable(_plan!.Systems!) && (key=="HeatingGeneratorNominal"||key.StartsWith("HeatingAllocation:",StringComparison.Ordinal)))return true;
        return key switch {
            "HeatingGeneratorNominal"=>_plan!.Systems!.Heating.Count==1 && _model?.Zones.Count()==1,
            "HeatingGeneratorMaxAvailable"=>_plan!.Systems!.Heating.Count==1,
            "HeatingGeneratorEfficiency"=>_plan!.Systems!.Heating.Select(h=>h.Data).OfType<EawHeatingSystemData>().SingleOrDefault()?.Generator.GeneratorKind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler,
            "HeatingHeatPumpF0"=>_plan!.Systems!.Heating.SelectMany(h=>h.Data?.CoreDefinitions??Array.Empty<H5056HeatingDhwDefinition>()).SingleOrDefault()?.GeneratorClassification?.HeatPumpSourceSinkFamily is not null,
            "HeatingStorageVolume"=>_plan!.Systems!.Heating.SelectMany(h=>h.Data?.CoreDefinitions??Array.Empty<H5056HeatingDhwDefinition>()).Any(d=>H5056ResolvedHeatingEquipment.TryStorage(d,out _)),
            "DhwCirculationDistributionLength" or "DhwCirculationRiserLength"=>PhysicalPotableCirculation(a)!=false&&row.Status!="UNRESOLVED",
            "DhwDistributionLength" or "DhwRiserLength" or "DhwBranchLength" or "DhwStorageVolume"=>row.Status!="UNRESOLVED",
            "CoolingNominalCapacity"=>_plan!.Systems!.Cooling.Count==1&&_plan.NormativeCoolingPartitions is null,
            "VentDesignAirflow" or "VentMechanicalCoverage"=>SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation),
            "VentHeatRecoveryDuctCorrection"=>SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation),
            "VentHeatRecoveryTemperatureEfficiency"=>a.VentHeatRecoveryMode is "SENSIBLE" or "HEAT_AND_MOISTURE",
            "VentHeatRecoveryMoistureEfficiency"=>a.VentHeatRecoveryMode=="HEAT_AND_MOISTURE",
            "VentSupplySfp" or "VentExtractSfp"=>a.VentFanDefinitionMode=="CUSTOM_SFP",
            _=>false};
    }
    internal void EditEquipmentProperty(string section,string key,double? value)
    {
        if(!CanEditEquipmentProperty(section,key))throw new InvalidOperationException("Property is not editable in this resolved owner/snapshot.");
        if(value.HasValue&&!double.IsFinite(value.Value))throw new ArgumentException("Finite numeric value required.");
        var a=RequireBuildingServiceOwner();
        if(section=="Generation" && AhuSharedHeating.IsPhysicalRatingApplicable(_plan!.Systems!) && (key=="HeatingGeneratorNominal"||key.StartsWith("HeatingAllocation:",StringComparison.Ordinal)))
        {
            if(value is double w && (w<=0||!double.IsFinite(w)))throw new ArgumentException("Positive finite shared nameplate or dispatch weight required.");
            if(key=="HeatingGeneratorNominal")a.SharedHourlyHeatingNominal=value;
            else {var z=key["HeatingAllocation:".Length..];if(value.HasValue){if(!_plan.Systems!.Heating.Single().Data!.ZoneIds.Any(x=>x.Value==z))throw new ArgumentException("Reset stale zone weight; it is no longer connected.");a.SharedHourlyHeatingWeights[z]=value.Value;}else a.SharedHourlyHeatingWeights.Remove(z);}
            RefreshSelection();return;
        }
        if(key.StartsWith("Heating",StringComparison.Ordinal)){
            if(value is double v&&(v<=0||key=="HeatingGeneratorEfficiency"&&v>1.2||key=="HeatingHeatPumpF0"&&v>1))throw new ArgumentException("Outside the existing heating property domain.");
            switch(key){case "HeatingGeneratorNominal":a.HeatingGeneratorNominal=value;break;case "HeatingGeneratorMaxAvailable":a.HeatingGeneratorMaxAvailable=value;break;case "HeatingGeneratorEfficiency":a.HeatingGeneratorEfficiency=value;break;case "HeatingHeatPumpF0":a.HeatingHeatPumpF0=value;break;case "HeatingStorageVolume":a.HeatingStorageVolume=value;break;default:throw new InvalidOperationException();}RefreshSelection();return;
        }
        if(key.StartsWith("Dhw",StringComparison.Ordinal)){
            if(value is double v&&(v<0||key=="DhwStorageVolume"&&v==0))throw new ArgumentException("Outside the existing DHW property domain.");
            switch(key){case "DhwDistributionLength":a.DhwDistributionLength=value;break;case "DhwRiserLength":a.DhwRiserLength=value;break;case "DhwBranchLength":a.DhwBranchLength=value;break;case "DhwCirculationDistributionLength":a.DhwCirculationDistributionLength=value;break;case "DhwCirculationRiserLength":a.DhwCirculationRiserLength=value;break;case "DhwStorageVolume":a.DhwStorageVolume=value;break;default:throw new InvalidOperationException();}RefreshSelection();return;
        }
        if(key=="CoolingNominalCapacity"){var d=BuildingCoolingDraft();d.NominalCapacityKilowatts=value;SaveBuildingCooling(d);return;}
        var air=BuildingAhuDraft();
        switch(key){
            case "VentDesignAirflow":air.DesignAirFlowCubicMetresPerHour=value;air.AirflowMode=value.HasValue?NormativeVentilationDraft.AirflowModeChoice.CUSTOM:NormativeVentilationDraft.AirflowModeChoice.AUTOMATIC;break;
            case "VentMechanicalCoverage":air.MechanicalCoverageFraction=value??1;break;
            case "VentHeatRecoveryDuctCorrection":air.HeatRecoveryDuctCorrectionFactor=value;break;
            case "VentHeatRecoveryTemperatureEfficiency":case "VentHeatRecoveryMoistureEfficiency":
                if(!value.HasValue){air.HeatRecoveryMode=NormativeVentilationDraft.HeatRecoveryModeChoice.TEMPLATE;air.HeatRecoveryTemperatureEfficiency=air.HeatRecoveryMoistureEfficiency=null;}
                else if(key=="VentHeatRecoveryTemperatureEfficiency")air.HeatRecoveryTemperatureEfficiency=value;else air.HeatRecoveryMoistureEfficiency=value;break;
            case "VentSupplySfp":case "VentExtractSfp":
                if(!value.HasValue){air.FanDefinitionMode=NormativeVentilationDraft.FanDefinitionModeChoice.NORMATIVE_SFP;air.SupplySpecificFanPower=air.ExtractSpecificFanPower=air.SupplyPressureRisePascal=air.ExtractPressureRisePascal=air.SupplyFanEfficiency=air.ExtractFanEfficiency=null;}
                else if(key=="VentSupplySfp")air.SupplySpecificFanPower=value;else air.ExtractSpecificFanPower=value;break;
            default:throw new InvalidOperationException("Unsupported property.");
        }
        SaveBuildingAhu(air);
    }
    internal IReadOnlyList<EquipmentInputProjection.Curve> BuildingEquipmentCurves(string section)
    {
        var curves=new List<EquipmentInputProjection.Curve>();
        if(!_ref14dSnapshotCurrent||_plan?.Systems is not {} systems||!string.IsNullOrWhiteSpace(InstalledMonthlyEquipmentEditSeed()))return curves;
        try{_=RequireBuildingServiceOwner();
            void Add(EquipmentInputProjection.Curve? c){if(c is not null)curves.Add(c);}
            if(section=="Generation"&&_model?.Zones.Count()==1)curves.AddRange(EquipmentResultProjection.HeatPumpCurves(systems.Heating.SelectMany(h=>h.Data?.CoreDefinitions??Array.Empty<H5056HeatingDhwDefinition>()).Single()));
            if(section=="Storage"&&_model?.Zones.Count()==1)Add(EquipmentInputProjection.StorageCurve(systems.Heating.SelectMany(h=>h.Data?.CoreDefinitions??Array.Empty<H5056HeatingDhwDefinition>()).Single()));
            if(section=="AHU"&&systems.Rlt.Count==1&&systems.Rlt[0].Data is {} air&&systems.Ventilation.Count==1&&systems.Ventilation[0].CoreVentilation?.MechanicalAirFlowCubicMetresPerHour is double q){Add(EquipmentInputProjection.FanCurve(air,q,false));Add(EquipmentInputProjection.FanCurve(air,q,true));}
            if(section=="Cooling"&&systems.Cooling.Count==1&&systems.Cooling[0].Data is {} c)Add(EquipmentResultProjection.CompressionCurve(c.CoreDefinition));
        }catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException){}
        return curves;
    }
    internal EawResolvedHourlyHeatingCircuit? HeatingCurve(out string reason)
    {
        reason="No current unambiguous resolved hourly heating circuit. Declare all three curve temperatures and solve Zone Manager.";
        if(!_ref14dSnapshotCurrent||!CapacityRoute(_plan)||ActiveSystemState() is not {IsDefault:true}||_systemSets.Count!=1)return null;
        var circuits=_plan!.Systems!.Heating.Where(x=>x.Data is not null).Select(x=>x.Data!.ResolvedHourlyHeatingCircuit).ToArray();
        if(circuits.Length!=1||circuits[0] is not {} circuit)return null;
        try{circuit.Validate();reason=circuit.Source;return circuit;}catch(InvalidOperationException ex){reason=ex.Message;return null;}
    }
    private IReadOnlyList<FunctionalProfileParameterRow> FunctionalProfileParametersFor(ManagedFunctionalSetState? state,string? zone=null)
    {
        if(state is null)return Array.Empty<FunctionalProfileParameterRow>();
        try
        {
            var source=ResolveFunctionalSource(state,out var authoredOverrides,out var sourceProvider,out var sourceProfile,out var sourceScenario,out _,out _);
            var effective=IndoorConditionsProviders.ApplyOverrides(source,authoredOverrides);
            if(zone is not null&&_zoneProfileOverrides.TryGetValue(zone,out var individual))
            {
                effective=IndoorConditionsProviders.ApplyZoneOverrides(effective,individual);
                authoredOverrides=effective.ProfileOverrides!;
            }
            var rows=new List<FunctionalProfileParameterRow>();

            if(string.Equals(sourceProvider,"SIA2024",StringComparison.OrdinalIgnoreCase))
            {
                if(!Enum.TryParse<Sia2024Scenario>(string.IsNullOrWhiteSpace(sourceScenario)?"Standard":sourceScenario,true,out var scenario))scenario=Sia2024Scenario.Standard;
                var merged=BuildSiaResolverOverrides(sourceProvider,EffectiveSiaOverrides(state),authoredOverrides)??new Sia2024CanonicalOverrides();
                var view=Sia2024CanonicalProfileRuntime.Resolve(sourceProfile,scenario,merged);
                rows.Add(new("GENERAL & PROVENANCE","SIA:Provider","Provider",null,null,string.Empty,false,false,"SOURCE",null,"SIA2024","REFERENCE"));
                rows.Add(new("GENERAL & PROVENANCE","SIA:Profile","Source profile",null,null,string.Empty,false,false,"SOURCE",null,sourceProfile,"REFERENCE"));
                rows.Add(new("GENERAL & PROVENANCE","SIA:Scenario","Scenario",null,null,string.Empty,false,false,"SOURCE",null,scenario.ToString(),"REFERENCE"));
                foreach(var f in view.Fields)
                {
                    var key="SIA:"+f.Path;
                    rows.Add(new(f.Section,key,f.Label,f.Value,null,f.Unit,f.Editable,string.Equals(f.Origin,"OVERRIDE",StringComparison.Ordinal),f.Origin,f.Note,f.TextValue,f.Role));
                }
                return rows;
            }

            void Add(string section,string key,string label,double? eff,double? src,string unit,bool editable=true,string missing="NOT PROVIDED",string? reason=null,string role="ACTIVE PROFILE")
            {
                var group=key switch
                {
                    "HeatingSetpoint" or "DailyHeatingHours" or "AnnualHeatingDays"=>"HEATING",
                    "CoolingSetpoint" or "DailyCoolingHours" or "AnnualCoolingDays"=>"COOLING",
                    _=>section
                };
                var overridden=OverrideIsSet(authoredOverrides,key);
                rows.Add(new(group,key,label,eff,src,unit,editable,overridden,RowStatus(overridden,src.HasValue,editable,missing),reason,null,role));
            }
            void Derived(string section,string key,string label,double? value,string unit,string? reason=null,string role="ACTIVE PROFILE")
                => rows.Add(new(section,key,label,value,value,unit,false,false,"DERIVED",reason,null,role));
            void SystemOwned(string section,string key,string label,string? reason=null)
                => rows.Add(new(section,key,label,null,null,string.Empty,false,false,"SYSTEM",reason??"Owned by the corresponding technical system, not the use profile.",null,"SYSTEM"));
            void Text(string section,string key,string label,string? value,string status="SOURCE",string? reason=null,string role="ACTIVE PROFILE")
                => rows.Add(new(section,key,label,null,null,string.Empty,false,false,string.IsNullOrWhiteSpace(value)?"NOT PROVIDED":status,reason,value,role));
            void Missing(string section,string key,string label,string reason)
                => rows.Add(new(section,key,label,null,null,string.Empty,false,false,"NOT PROVIDED",reason,null,"REFERENCE"));

            Text("GENERAL & PROVENANCE","AT:Provider","Provider","AT2025","SOURCE",null,"REFERENCE");
            Text("GENERAL & PROVENANCE","AT:Profile","Source profile",source.Profile?.Name??state.ProfileId,"SOURCE",null,"REFERENCE");
            Missing("REFERENCE ROOM & GEOMETRY","AT:ReferenceRoom","Typical room geometry","AT2025 usage profiles do not define a canonical typical-room geometry.");
            Missing("REFERENCE BUILDING PHYSICS","AT:ReferencePhysics","Typical envelope reference","AT2025 use profiles do not own envelope U/g-values; actual envelope is defined by Construction/Window/Solar Protection.");
            Add("INDOOR CLIMATE & COMFORT","HeatingSetpoint","Heating setpoint",effective.HeatingSetpointCelsius,source.HeatingSetpointCelsius,"°C");
            Add("INDOOR CLIMATE & COMFORT","CoolingSetpoint","Cooling setpoint",effective.CoolingSetpointCelsius,source.CoolingSetpointCelsius,"°C",source.CoolingSetpointCelsius.HasValue,"N/A",source.CoolingSetpointCelsius.HasValue?null:"Selected source profile has no cooling criterion.");

            if(source.Profile is { } p)
            {
                var e=UsageProfileOverrideResolution.Apply(p,authoredOverrides);
                Add("OCCUPANCY & CALENDAR","DailyUsageHours","Daily use",e.DailyUsageHours,p.DailyUsageHours,"h/d");
                Derived("OCCUPANCY & CALENDAR","AnnualUsageDays","Annual use days",e.AnnualUsageDays,"d/a","Sum of monthly use days.");
                Derived("OCCUPANCY & CALENDAR","AnnualUsageHours","Annual use hours",e.AnnualUsageHours,"h/a","Derived from monthly days × daily use hours.");
                Add("OCCUPANCY & CALENDAR","DailyHeatingHours","Heating availability",e.DailyHeatingHours,p.DailyHeatingHours,"h/d");
                Add("OCCUPANCY & CALENDAR","AnnualHeatingDays","Heating operating days",e.AnnualHeatingDays,p.AnnualHeatingDays,"d/a");
                Add("OCCUPANCY & CALENDAR","DailyCoolingHours","Cooling availability",e.DailyCoolingHours,p.DailyCoolingHours,"h/d",p.DailyCoolingHours.HasValue,"N/A");
                Derived("INDOOR CLIMATE & COMFORT","HumidityClass","Humidity class",e.HumidityClass,"-","Normative source classification; read-only in the canonical editor.");
                Derived("INDOOR CLIMATE & COMFORT","MoistureExcess","Moisture excess",e.MoistureExcessGramsPerCubicMetre,"g/m³","Normative source/reference value.");
                Text("INDOOR CLIMATE & COMFORT","HumidityRequirement","Humidity requirement",e.HumidityRequirement,"SOURCE","Normative source text; not project-editable in this release.");
                Add("VENTILATION & IAQ","HygienicAch","Hygienic ACH",e.HygienicAirChangePerHour,p.HygienicAirChangePerHour,"1/h");
                Add("VENTILATION & IAQ","RltAch","RLT ACH",e.RltAirChangePerHour,p.RltAirChangePerHour,"1/h",p.RltAirChangePerHour.HasValue,"N/A");
                Add("VENTILATION & IAQ","DailyRltHours","RLT operating time",e.DailyRltHours,p.DailyRltHours,"h/d",p.DailyRltHours.HasValue,"N/A");
                Add("VENTILATION & IAQ","AnnualRltDays","RLT operating days",e.AnnualRltDays,p.AnnualRltDays,"d/a",p.AnnualRltDays.HasValue,"N/A");
                Add("VENTILATION & IAQ","NightAch","Night ventilation ACH",e.NightAirChangePerHour,p.NightAirChangePerHour,"1/h",p.NightAirChangePerHour.HasValue,"N/A");
                Add("VENTILATION & IAQ","DailyNightVentHours","Night ventilation time",e.DailyNightVentilationHours,p.DailyNightVentilationHours,"h/d",p.DailyNightVentilationHours.HasValue,"N/A");
                Add("VENTILATION & IAQ","AnnualCoolingDays","Cooling/night-ventilation days",e.AnnualCoolingDays,p.AnnualCoolingDays,"d/a",p.AnnualCoolingDays.HasValue,"N/A");
                Add("EQUIPMENT & INTERNAL GAINS","InternalGainsH","Internal gains · heating",e.InternalGainsHeatingWattsPerSquareMetre,p.InternalGainsHeatingWattsPerSquareMetre,"W/m²");
                Add("EQUIPMENT & INTERNAL GAINS","InternalGainsC","Internal gains · cooling",e.InternalGainsCoolingWattsPerSquareMetre,p.InternalGainsCoolingWattsPerSquareMetre,"W/m²",p.InternalGainsCoolingWattsPerSquareMetre.HasValue,"N/A");
                Add("EQUIPMENT & INTERNAL GAINS","PersonGainFraction","People share",e.PersonGainFraction,p.PersonGainFraction,"-",true);
                rows.Add(new("EQUIPMENT & INTERNAL GAINS","EquipmentGainFraction","Equipment share",
                    e.EquipmentGainFraction,p.EquipmentGainFraction,"1",false,false,"DERIVED",
                    "Effective share follows the qualified gain split."));
                Derived("EQUIPMENT & INTERNAL GAINS","PersonInternalGainC","People gain – cooling",e.PersonInternalGainsCoolingWattsPerSquareMetre,"W/m²");
                Derived("EQUIPMENT & INTERNAL GAINS","EquipmentInternalGainC","Equipment gain – cooling",e.EquipmentInternalGainsCoolingWattsPerSquareMetre,"W/m²");
                Derived("EQUIPMENT & INTERNAL GAINS","PersonInternalGainH","People gain · heating",e.PersonInternalGainsHeatingWattsPerSquareMetre,"W/m²");
                Derived("EQUIPMENT & INTERNAL GAINS","EquipmentInternalGainH","Equipment gain · heating",e.EquipmentInternalGainsHeatingWattsPerSquareMetre,"W/m²");
                Add("LIGHTING & DAYLIGHT","MaintainedIlluminance","Maintained illuminance",e.MaintainedIlluminanceLux,p.MaintainedIlluminanceLux,"lx",p.MaintainedIlluminanceLux.HasValue,"N/A");
                Add("LIGHTING & DAYLIGHT","AnnualLightingDay","Lighting hours · daytime",e.AnnualLightingHoursDay,p.AnnualLightingHoursDay,"h/a",p.AnnualLightingHoursDay.HasValue,"N/A");
                Add("LIGHTING & DAYLIGHT","AnnualLightingNight","Lighting hours · nighttime",e.AnnualLightingHoursNight,p.AnnualLightingHoursNight,"h/a",p.AnnualLightingHoursNight.HasValue,"N/A");
                SystemOwned("LIGHTING & DAYLIGHT","LightingSystem","Installed lighting / control","Lamp, luminaire, installed power and controls are owned by the Lighting system; profile values remain requirements/reference data.");
                Add("DHW & WATER","DhwDemand","DHW demand",e.DailyDhwHeatDemandWhPerSquareMetre,p.DailyDhwHeatDemandWhPerSquareMetre,"Wh/(m²·d)");
                Missing("DERIVED REFERENCE ENERGY","AT:ReferenceEnergy","Reference annual energy summary","AT2025 usage profiles do not contain SIA-style archetype annual-energy reference results; building energy is calculated by the EAW runtime.");
            }
            return rows;
        }
        catch{return Array.Empty<FunctionalProfileParameterRow>();}
    }

    private IReadOnlyList<FunctionalProfileScheduleRow> ActiveFunctionalProfileSchedules()
    {
        var state=ActiveFunctionalState();if(state is null)return Array.Empty<FunctionalProfileScheduleRow>();
        try
        {
            var source=ResolveFunctionalSource(state,out var authoredOverrides,out var sourceProvider,out var sourceProfile,out var sourceScenario,out _,out _);
            if(string.Equals(sourceProvider,"SIA2024",StringComparison.OrdinalIgnoreCase))
            {
                if(!Enum.TryParse<Sia2024Scenario>(string.IsNullOrWhiteSpace(sourceScenario)?"Standard":sourceScenario,true,out var scenario))scenario=Sia2024Scenario.Standard;
                var merged=BuildSiaResolverOverrides(sourceProvider,EffectiveSiaOverrides(state),authoredOverrides)??new Sia2024CanonicalOverrides();
                var view=Sia2024CanonicalProfileRuntime.Resolve(sourceProfile,scenario,merged);
                return view.Schedules.Select(x=>new FunctionalProfileScheduleRow("SCHEDULES","SIA:"+x.Path,x.Label,x.Values,null,x.Values.Count,x.Editable,string.Equals(x.Origin,"OVERRIDE",StringComparison.Ordinal),x.Origin,x.Note,x.Role)).ToArray();
            }
            var effective=IndoorConditionsProviders.ApplyOverrides(source,authoredOverrides);
            var rows=new List<FunctionalProfileScheduleRow>();
            void Add(string key,string label,IReadOnlyList<double>? eff,IReadOnlyList<double>? src,int count,bool editable,string status,string? reason=null,string role="ACTIVE PROFILE")
                => rows.Add(new("SCHEDULES",key,label,eff,src,count,editable,OverrideIsSet(authoredOverrides,key),OverrideIsSet(authoredOverrides,key)?"OVERRIDE":status,reason,role));
            if(source.Profile is { } p)
            {
                var e=UsageProfileOverrideResolution.Apply(p,authoredOverrides);
                Add("MonthlyUsageDays","Monthly use days [d/month]",e.MonthlyUsageDays.ToArray(),p.MonthlyUsageDays.ToArray(),12,true,"SOURCE");
                Add("MonthlyUsageHours","Monthly use hours [h/month]",e.MonthlyUsageHours.ToArray(),p.MonthlyUsageHours.ToArray(),12,false,"DERIVED","Monthly use days × daily use hours.");
                Add("Occupancy24","Occupancy · 24 h",effective.OperatingProfile?.Weekday.Occupants,source.OperatingProfile?.Weekday.Occupants,24,false,source.OperatingProfile?.Weekday.Occupants is null?"NOT PROVIDED":"DERIVED","AT2025 does not own a normative editable hourly occupancy vector; use its monthly/daily calendar values or a provider with native hourly schedules.");
                Add("Equipment24","Equipment · 24 h",effective.OperatingProfile?.Weekday.Appliances,source.OperatingProfile?.Weekday.Appliances,24,false,source.OperatingProfile?.Weekday.Appliances is null?"NOT PROVIDED":"DERIVED");
                Add("Lighting24","Lighting · 24 h",effective.OperatingProfile?.Weekday.Lighting,source.OperatingProfile?.Weekday.Lighting,24,false,source.OperatingProfile?.Weekday.Lighting is null?"NOT PROVIDED":"DERIVED");
                Add("Ventilation24","Ventilation · 24 h",effective.OperatingProfile?.VentilationRuntimeProfile?.Weekday24,source.OperatingProfile?.VentilationRuntimeProfile?.Weekday24,24,false,source.OperatingProfile?.VentilationRuntimeProfile?.Weekday24 is null?"NOT PROVIDED":"DERIVED");
                Add("MonthlyScheduleModifiers","Monthly modifiers",null,null,12,false,"NOT PROVIDED","AT2025 exposes monthly use days directly rather than SIA-style monthly schedule modifiers.","REFERENCE");
            }
            return rows;
        }
        catch{return Array.Empty<FunctionalProfileScheduleRow>();}
    }

    internal bool TrySetFunctionalProfileOverride(string key,double value,out string error)=>TrySetFunctionalProfileOverrideFor(ActiveFunctionalState(),key,value,out error);
    private bool TrySetFunctionalProfileOverrideFor(ManagedFunctionalSetState? state,string key,double value,out string error)
    {
        error=string.Empty;
        if(state is null){error="No active Functional set.";return false;}
        if(!double.IsFinite(value)){error="A finite numerical override is required.";return false;}
        var row=FunctionalProfileParametersFor(state).FirstOrDefault(x=>x.Key==key);
        if(row is null){error=$"Unknown profile parameter '{key}'.";return false;}
        if(!row.Editable){error=row.DisabledReason??$"{row.Label} is not editable for the selected source profile.";return false;}
        if(key.StartsWith("SIA:",StringComparison.Ordinal))
        {
            var path=key[4..];var candidateSia=EffectiveSiaOverrides(state).Clone();candidateSia.Scalars[path]=value;
            try
            {
                _=ResolveFunctionalSource(state,out var common,out var provider,out var profile,out var scenarioText,out _,out _);
                if(!string.Equals(provider,"SIA2024",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("SIA profile override is active on a non-SIA source.");
                if(!Enum.TryParse<Sia2024Scenario>(string.IsNullOrWhiteSpace(scenarioText)?"Standard":scenarioText,true,out var scenario))scenario=Sia2024Scenario.Standard;
                var merged=BuildSiaResolverOverrides(provider,candidateSia,common)??candidateSia;_=Sia2024CanonicalProfileRuntime.Resolve(profile,scenario,merged);
            }
            catch(Exception ex){error=ex.Message;return false;}
            SetEffectiveSiaOverrides(state,candidateSia);RefreshSelection();return true;
        }
        var candidate=WithFunctionalOverride(EffectiveProfileOverrides(state),key,value);
        try
        {
            var source=ResolveFunctionalSource(state,out _,out _,out _,out _,out _,out _);
            _=IndoorConditionsProviders.ApplyOverrides(source,candidate);
        }
        catch(Exception ex){error=ex.Message;return false;}
        SetEffectiveProfileOverrides(state,candidate);
        RefreshSelection();
        return true;
    }

    internal bool TrySetFunctionalProfileSchedule(string key,IReadOnlyList<double> values,out string error)
    {
        error=string.Empty;var state=ActiveFunctionalState();if(state is null){error="No active Functional set.";return false;}
        var row=ActiveFunctionalProfileSchedules().FirstOrDefault(x=>x.Key==key);
        if(row is null){error=$"Unknown profile schedule '{key}'.";return false;}
        if(!row.Editable){error=row.DisabledReason??$"{row.Label} is not editable for the selected source profile.";return false;}
        if(values.Count!=row.RequiredCount){error=$"{row.Label} requires exactly {row.RequiredCount} values.";return false;}
        if(values.Any(x=>!double.IsFinite(x)||x<0d)){error=$"{row.Label} values must be finite and non-negative.";return false;}
        if(key!="MonthlyUsageDays"&&values.Any(x=>x>1d)){error=$"{row.Label} diversity/modifier values must be within 0..1.";return false;}
        if(key.StartsWith("SIA:",StringComparison.Ordinal))
        {
            var path=key[4..];var candidateSia=EffectiveSiaOverrides(state).Clone();candidateSia.Vectors[path]=values.ToArray();
            try
            {
                _=ResolveFunctionalSource(state,out var common,out var provider,out var profile,out var scenarioText,out _,out _);
                if(!string.Equals(provider,"SIA2024",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("SIA profile schedule override is active on a non-SIA source.");
                if(!Enum.TryParse<Sia2024Scenario>(string.IsNullOrWhiteSpace(scenarioText)?"Standard":scenarioText,true,out var scenario))scenario=Sia2024Scenario.Standard;
                var merged=BuildSiaResolverOverrides(provider,candidateSia,common)??candidateSia;_=Sia2024CanonicalProfileRuntime.Resolve(profile,scenario,merged);
            }
            catch(Exception ex){error=ex.Message;return false;}
            SetEffectiveSiaOverrides(state,candidateSia);RefreshSelection();return true;
        }
        var candidate=WithFunctionalScheduleOverride(EffectiveProfileOverrides(state),key,values);
        try{var source=ResolveFunctionalSource(state,out _,out _,out _,out _,out _,out _);_=IndoorConditionsProviders.ApplyOverrides(source,candidate);}catch(Exception ex){error=ex.Message;return false;}
        SetEffectiveProfileOverrides(state,candidate);RefreshSelection();return true;
    }
    internal void ResetFunctionalProfileOverride(string key)
    {
        var state=ActiveFunctionalState();if(state is null)return;
        if(key.StartsWith("SIA:",StringComparison.Ordinal))
        {
            var path=key[4..];var currentSia=EffectiveSiaOverrides(state).Clone();currentSia.Scalars.Remove(path);currentSia.Vectors.Remove(path);SetEffectiveSiaOverrides(state,currentSia);RefreshSelection();return;
        }
        var current=EffectiveProfileOverrides(state);
        var updated=OverrideIsSet(current,key)&&ActiveFunctionalProfileSchedules().Any(x=>x.Key==key)
            ?WithFunctionalScheduleOverride(current,key,null)
            :WithFunctionalOverride(current,key,null);
        SetEffectiveProfileOverrides(state,updated);
        RefreshSelection();
    }
    internal void ResetAllFunctionalProfileOverrides(){var state=ActiveFunctionalState();if(state is null)return;SetEffectiveProfileOverrides(state,new UsageProfileOverrides());SetEffectiveSiaOverrides(state,new Sia2024CanonicalOverrides());RefreshSelection();}

    internal string FunctionalWorkspace=>_functionalWorkspace;
    internal void SetFunctionalWorkspace(string workspace)
    {
        if(workspace is not("Assignments" or "Profiles" or "Building Mix"))return;
        if(string.Equals(_functionalWorkspace,workspace,StringComparison.Ordinal))return;
        _functionalWorkspace=workspace;RefreshEditorViewOnly();
    }
    internal string ActiveProfileParameterSource(string key)
    {
        var state=ActiveFunctionalState();
        if(state is null)return "No active Functional set.";
        var source=ResolveFunctionalSource(state,out _,out var provider,out var profile,out var scenario,out var provenance,out _);
        if(provider!="AT2025" || source.Profile is not {} at)
            return $"{provider}/{profile}/{scenario} · {key} · {provenance}";
        return $"{AtUsageProfileFields.Source(key)} · {at.DatasetId.Value}/{at.Id.Value}";
    }

    internal void AssignVisibleZonesToActiveProfile()
    {
        var target=ActiveFunctionalState();
        if(IsSystemMode || target is null)return;
        var ids=_visible.Select(z=>z.ZoneId).ToArray();
        foreach(var other in _sets.Where(x=>!x.IsDefault&&!ReferenceEquals(x,target)))
            other.ZoneIds.ExceptWith(ids);
        if(!target.IsDefault)target.ZoneIds.UnionWith(ids);
        _inspectedZoneId=null;
        RefreshSelection();
    }
    internal IReadOnlyList<EawBuildingUseMixTemplate> BuildingMixTemplates => Sia2024UserCodeProfileLibrary.BuildingTemplates;
    internal string BuildingMixTemplateId => _buildingMixTemplateId;
    internal string BuildingMixTemplateLabel => string.IsNullOrWhiteSpace(_buildingMixTemplateId)?"Custom / manual":Sia2024UserCodeProfileLibrary.ResolveBuildingTemplate(_buildingMixTemplateId).DisplayName;
    internal string BuildingMixTemplateScenario => _buildingMixTemplateScenario;
    internal void UseCustomBuildingMix(){MarkBuildingMixCustom();RefreshSelection();}
    internal void LoadBuildingMixTemplate(string templateId,string scenario)
    {
        var template=Sia2024UserCodeProfileLibrary.ResolveBuildingTemplate(templateId);
        if(!Enum.TryParse<Sia2024Scenario>(scenario,true,out var parsed))parsed=Sia2024Scenario.Standard;
        _buildingMix.Clear();
        foreach(var e in template.Entries)_buildingMix.Add(new ManagedBuildingMixEntry{ProviderId="SIA2024",ProfileId=e.ProfileId,ScenarioId=parsed.ToString(),FloorAreaPercent=e.FloorAreaPercent});
        _buildingMixTemplateId=template.Id;_buildingMixTemplateScenario=parsed.ToString();RefreshSelection();
    }
    private void MarkBuildingMixCustom(){_buildingMixTemplateId=string.Empty;}

    internal IReadOnlyList<(string Provider,string Profile,string Scenario,double TargetPercent,double ActualPercent)> BuildingMixRows()
    {
        var actual=new Dictionary<string,double>(StringComparer.Ordinal);double total=0d;
        if(_model is not null)
        {
            foreach(var zone in _model.Zones)
            {
                var setName=FunctionalSetFor(zone.ZoneId);
                var set=_sets.FirstOrDefault(x=>string.Equals(x.Name,setName,StringComparison.Ordinal));
                if(set is null)continue;
                var area=Math.Max(0d,zone.FloorAreaM2);total+=area;
                var sig=$"{set.ProviderId}|{set.ProfileId}|{set.ScenarioId}";
                actual[sig]=actual.GetValueOrDefault(sig)+area;
            }
        }
        var rows=new List<(string,string,string,double,double)>();
        foreach(var x in _buildingMix)
        {
            var a=total>0&&actual.TryGetValue(x.Signature,out var area)?100d*area/total:0d;
            rows.Add((x.ProviderId,x.ProfileId,x.ScenarioId,x.FloorAreaPercent,a));
        }
        foreach(var set in _sets)
        {
            var sig=$"{set.ProviderId}|{set.ProfileId}|{set.ScenarioId}";
            if(_buildingMix.Any(x=>x.Signature==sig))continue;
            if(total>0&&actual.TryGetValue(sig,out var area)&&area>1e-9)rows.Add((set.ProviderId,set.ProfileId,set.ScenarioId,0d,100d*area/total));
        }
        return rows;
    }
    internal void AddActiveProfileToBuildingMix()
    {
        var a=ActiveFunctionalState();if(a is null)return;var sig=$"{a.ProviderId}|{a.ProfileId}|{a.ScenarioId}";
        if(_buildingMix.Any(x=>x.Signature==sig))return;
        _buildingMix.Add(new ManagedBuildingMixEntry{ProviderId=a.ProviderId,ProfileId=a.ProfileId,ScenarioId=a.ScenarioId,FloorAreaPercent=_buildingMix.Count==0?100d:0d});MarkBuildingMixCustom();RefreshSelection();
    }
    internal void SetBuildingMixPercent(string provider,string profile,string scenario,double percent)
    {
        if(!double.IsFinite(percent)||percent<0||percent>100)return;var sig=$"{provider}|{profile}|{scenario}";var e=_buildingMix.FirstOrDefault(x=>x.Signature==sig);if(e is null)return;e.FloorAreaPercent=percent;MarkBuildingMixCustom();RefreshSelection();
    }
    internal void RemoveBuildingMixEntry(string provider,string profile,string scenario)
    {
        var sig=$"{provider}|{profile}|{scenario}";var e=_buildingMix.FirstOrDefault(x=>x.Signature==sig);if(e is not null){_buildingMix.Remove(e);MarkBuildingMixCustom();}RefreshSelection();
    }
    internal (int Priority,string Heating,string Cooling,string Ventilation,string Dhw,bool IsDefault)? ActiveSystemBinding(){var a=ActiveSystemState();return a is null?null:(a.Priority,a.Heating,a.Cooling,a.Ventilation,a.Dhw,a.IsDefault);}
    internal (string Service,string Preset,string Emission,string Distribution,string Plant,string Generator,string Control,bool IsDefault,bool Editable)? ActivePhysicalComposition()
    {
        var a=ActiveSystemState();if(a is null)return null;
        var service=PhysicalService;if(service=="Ventilation")return null;
        var preset=service=="Cooling"?a.Cooling:a.Heating;
        var emissionToken=service=="Cooling"?a.CoolingEmission:a.HeatingEmission;
        var distributionToken=service=="Cooling"?a.CoolingDistribution:a.HeatingDistribution;
        var controlToken=service=="Cooling"?"TEMPLATE":a.HeatingControl;
        var active=preset is not ("INHERIT" or "NOT_INSTALLED")&&!SystemPresetCatalog.IsNotInstalled(preset);
        var eOk=active&&emissionToken!="TEMPLATE"&&PhysicalSystemUiCatalog.Capability(service,"Emission",emissionToken,preset,null).Enabled;
        var dOk=active&&distributionToken!="TEMPLATE"&&PhysicalSystemUiCatalog.Capability(service,"Distribution",distributionToken,preset,eOk?emissionToken:null).Enabled;
        var resolvedSource=service=="Heating"?ResolvedHeatingBaseTemplate():null;
        var emission=eOk?PhysicalSystemUiCatalog.Human(emissionToken):resolvedSource?.Emission??PhysicalSystemUiCatalog.TemplateEmission(service,preset);
        var distribution=dOk?PhysicalSystemUiCatalog.Human(distributionToken):resolvedSource?.Distribution??PhysicalSystemUiCatalog.TemplateDistribution(service,preset);
        var plant=PhysicalSystemUiCatalog.TemplatePlant(service,preset);
        var generator=PhysicalSystemUiCatalog.GeneratorLabel(preset);
        var ctrlOk=active&&controlToken!="TEMPLATE"&&PhysicalSystemUiCatalog.Capability(service,"Control",controlToken,preset,eOk?emissionToken:null).Enabled;
        var control=ctrlOk?PhysicalSystemUiCatalog.Human(controlToken):resolvedSource?.Control??PhysicalSystemUiCatalog.TemplateControl(service,preset);
        return(service,preset,emission,distribution,plant,generator,control,a.IsDefault,preset is not "INHERIT" and not "NOT_INSTALLED");
    }
    internal IReadOnlyList<PhysicalSystemUiCatalog.Option> PhysicalOptions(string layer)
    {
        var a=ActiveSystemState();if(a is null)return Array.Empty<PhysicalSystemUiCatalog.Option>();
        var service=PhysicalService;var preset=service=="Cooling"?a.Cooling:a.Heating;
        var emission=service=="Cooling"?a.CoolingEmission:a.HeatingEmission;
        if(emission!="TEMPLATE"&&!PhysicalSystemUiCatalog.Capability(service,"Emission",emission,preset,null).Enabled)emission="TEMPLATE";
        return layer switch
        {
            "Emission"=>PhysicalSystemUiCatalog.EmissionOptions(service,preset),
            "Distribution"=>PhysicalSystemUiCatalog.DistributionOptions(service,preset,emission=="TEMPLATE"?null:emission),
            "Control"=>PhysicalSystemUiCatalog.ControlOptions(service,preset,emission=="TEMPLATE"?null:emission),
            _=>Array.Empty<PhysicalSystemUiCatalog.Option>()
        };
    }
    internal void SetPhysicalOption(string layer,string token)
    {
        var a=ActiveSystemState();if(a is null)return;
        token=string.IsNullOrWhiteSpace(token)?"TEMPLATE":SystemPresetCatalog.Normalize(token);
        var service=PhysicalService;var preset=service=="Cooling"?a.Cooling:a.Heating;
        var allowed=PhysicalOptions(layer).FirstOrDefault(x=>string.Equals(x.Id,token,StringComparison.OrdinalIgnoreCase));
        if(allowed is null||!allowed.Enabled)return;
        if(service=="Cooling")
        {
            if(layer=="Emission")a.CoolingEmission=token;
            else if(layer=="Distribution")a.CoolingDistribution=token;
        }
        else
        {
            if(layer=="Emission")a.HeatingEmission=token;
            else if(layer=="Distribution")a.HeatingDistribution=token;
            else if(layer=="Control")a.HeatingControl=token;
        }
        RefreshSelection();
    }
    internal void SetPhysicalServiceView(string service)
    {
        if(service is not ("Heating" or "Cooling" or "Ventilation"))return;
        if (IsSystemMode) { SetSystemsWorkspace(service); return; }
        if(service=="Ventilation"){SetView("Ventilation System");return;}
        var layer=_view.Contains("Circuit",StringComparison.OrdinalIgnoreCase)?"Circuit":_view.Contains("Plant",StringComparison.OrdinalIgnoreCase)?"Plant":_view.Contains("Generator",StringComparison.OrdinalIgnoreCase)?"Generator":"Emission";
        SetView($"{service} {layer}");
    }
    internal string ActivePhysicalTemplateOrigin()
    {
        var a=ActiveSystemState();if(a is null)return "—";
        var preset=PhysicalService=="Ventilation"?a.Ventilation:PhysicalService=="Cooling"?a.Cooling:a.Heating;
        if(string.IsNullOrWhiteSpace(preset)||preset=="INHERIT")return "Inherited";
        if(preset=="NOT_INSTALLED")return "Canonical / Not installed";
        return $"AT2025 / {PhysicalSystemUiCatalog.Human(preset)}";
    }
    internal (bool IsDefault,string Preset,string AirflowMode,double? Airflow,double Coverage,string HrMode,double? EtaT,double? EtaX,string FanMode,double? SupplySfp,double? ExtractSfp,double? SupplyPressure,double? ExtractPressure,double? SupplyEfficiency,double? ExtractEfficiency,bool? Bypass,double GheHeating,double GheCooling,string Treatment,double? HeatLimit,double? CoolLimit)? ActiveVentilationConfiguration()
    {
        var a=ActiveSystemState();if(a is null)return null;
        return(a.IsDefault,a.Ventilation,a.VentAirflowMode,a.VentDesignAirflow,a.VentMechanicalCoverage,a.VentHeatRecoveryMode,a.VentHeatRecoveryTemperatureEfficiency,a.VentHeatRecoveryMoistureEfficiency,a.VentFanDefinitionMode,a.VentSupplySfp,a.VentExtractSfp,a.VentSupplyPressureRise,a.VentExtractPressureRise,a.VentSupplyFanEfficiency,a.VentExtractFanEfficiency,a.VentSummerBypass,a.VentGroundHeatExchangerHeating,a.VentGroundHeatExchangerCooling,a.VentAirTreatmentMode,a.VentHeatingSupplyTemperatureLimit,a.VentCoolingSupplyTemperatureLimit);
    }
    internal void SetVentilationAirflow(string mode,double? airflow,double coverage)
    {
        var a=ActiveSystemState();if(a is null)return;a.VentAirflowMode=mode;a.VentDesignAirflow=airflow;a.VentMechanicalCoverage=Math.Clamp(coverage,0,1);RefreshSelection();
    }
    internal void SetVentilationHeatRecovery(string mode,double? etaT,double? etaX)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(VentilationCustomization(a)?.CanonicalAhuProjection==true)throw new InvalidOperationException("HF2DQ-HF2-HOLD: recovery is owned by the physical air passport.");
        a.VentHeatRecoveryMode=mode;a.VentHeatRecoveryTemperatureEfficiency=etaT;a.VentHeatRecoveryMoistureEfficiency=etaX;RefreshSelection();
    }
    internal void SetVentilationDuctCorrection(double? factor)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(factor is double f && (!SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation)||!double.IsFinite(f)||f<0||f>1))throw new ArgumentException("Duct correction requires mechanical ventilation and a fraction in [0,1].");
        a.VentHeatRecoveryDuctCorrection=factor;RefreshSelection();
    }
    internal void SetVentilationFans(string mode,double? supplySfp,double? extractSfp,double? supplyPressure,double? extractPressure,double? supplyEfficiency,double? extractEfficiency)
    {
        var a=ActiveSystemState();if(a is null)return;a.VentFanDefinitionMode=mode;a.VentSupplySfp=supplySfp;a.VentExtractSfp=extractSfp;a.VentSupplyPressureRise=supplyPressure;a.VentExtractPressureRise=extractPressure;a.VentSupplyFanEfficiency=supplyEfficiency;a.VentExtractFanEfficiency=extractEfficiency;RefreshSelection();
    }
    internal void SetVentilationAirTreatment(string mode,double? heatingLimit,double? coolingLimit)
    {
        var a=ActiveSystemState();if(a is null)return;if(a.HourlyAhuSections is not null)AhuNormativeProjection.ValidateConditioning(AhuNormativeProjection.Resolve(AhuAuthoring.Read(a.HourlyAhuSections)),a.VentSystemKind,mode);a.VentAirTreatmentMode=mode;a.VentHeatingSupplyTemperatureLimit=heatingLimit;a.VentCoolingSupplyTemperatureLimit=coolingLimit;RefreshSelection();
    }
    internal void SetNightVentilationAvailable(bool? available)
    {
        var a=ActiveSystemState();if(a is null||!(a.Ventilation=="NATURAL"||SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation)))return;
        a.VentNightAvailable=available;RefreshSelection();
    }
    internal void SetVentilationAdvanced(bool? bypass,double gheHeating,double gheCooling)
    {
        var a=ActiveSystemState();if(a is null)return;a.VentSummerBypass=bypass;a.VentGroundHeatExchangerHeating=gheHeating;a.VentGroundHeatExchangerCooling=gheCooling;RefreshSelection();
    }
    internal void ResetVentilationPhysical()
    {
        var a=ActiveSystemState();if(a is null)return;
        ResetVentilationValues(a);RefreshSelection();
    }

    internal void SetVentilationSystemKind(H5057SystemKind? kind)
    {
        var a=ActiveSystemState();if(a is null||!SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation))return;
        if(kind.HasValue&&(kind==H5057SystemKind.None||!Enum.IsDefined(kind.Value)))throw new ArgumentException("Choose a mechanical airflow technology.");
        if(a.HourlyAhuSections is not null)AhuNormativeProjection.ValidateConditioning(AhuNormativeProjection.Resolve(AhuAuthoring.Read(a.HourlyAhuSections)),kind,a.VentAirTreatmentMode);
        a.VentSystemKind=kind;RefreshSelection();
    }
    internal void SetCoolingPhysicalEquipment(EawCoolingPhysicalEquipment? equipment)
    {
        var a=ActiveSystemState();if(a is null||!a.IsDefault||_generationRegistry.Groups.Count()!=0)return;
        if(a.SharedCoolingInventoryJson is not null&&a.Cooling is ("WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION"))
        {
            if(equipment is not null)throw new InvalidOperationException("Edit the one shared cooling declaration; competing equipment override is inactive.");
            a.SharedCoolingInventoryJson=null;a.CoolingEquipment=null;RefreshSelection();return;
        }
        if(ActiveCoolingData().Length!=1)return;
        equipment?.Validate();
        if(equipment?.RltOnlyBranch is {} branch)
        {
            var cooling=ActiveCoolingData().Single();
            var air=ActiveRltData().Where(x=>x.ZoneIds.Any(cooling.ZoneIds.Contains)).ToArray();
            if(!AhuOnlyCoolingBinding.MatchesAirOwners(cooling,air,branch.HeatRecoveryPresent))
                throw new InvalidOperationException("RLT-only cooling requires the matching installed, cooling-capable AHU and consistent heat recovery.");
        }
        if(equipment?.RltOnlyBranch is not null || equipment?.AbsorptionHeatCarrier is not null || equipment?.DxCompressorEer is not null || equipment?.MonthlyRatedEer is not null || equipment?.HydronicHourly is not null)_=equipment.Apply(ActiveCoolingData().Single().CoreDefinition);
        a.CoolingEquipment=equipment;RefreshSelection();
    }
    internal void SetVentilationEquipment(H5057HumidifierDefinition? humidifier,H5057AirHeatingDefinition? heater)
    {
        var a=ActiveSystemState();if(a is null || !SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation))return;
        if(a.HourlyAhuSections is not null)throw new InvalidOperationException("Edit the existing physical AHU sections and supplementary H5057 classification in Building equipment; no second heater/humidifier owner.");
        humidifier?.Validate();heater?.Validate();
        a.VentHumidifier=humidifier;a.VentAirHeating=heater;RefreshSelection();
    }
    internal void SetSystemPriority(int priority){var a=ActiveSystemState();if(a is null||a.IsDefault)return;a.Priority=priority;RefreshSelection();}
    internal void ApplyPhysicalSystemConfiguration(string id)
    {
        var preset=BuildingWorkspace.Configurations().SingleOrDefault(x=>x.Id==id)??throw new ArgumentException("Unknown system configuration.");
        var owner=_systemSets.SingleOrDefault(x=>x.IsDefault)??throw new InvalidOperationException("Resolve the building first.");
        if(_systemSets.Count!=1||!CanSaveBuildingEquipment||!string.IsNullOrWhiteSpace(InstalledMonthlyEquipmentEditSeed())||_plan?.EquipmentAdmissionSnapshot?.HasDraft==true||!string.IsNullOrWhiteSpace(_ordinaryDistrictEvidenceJson)||_generationRegistry.Groups.Count()!=0)
            throw new InvalidOperationException("Existing equipment ownership must be resolved before applying a whole-system preset. Nothing was changed.");
        var baseline=new ManagedSystemSetState{Name=owner.Name,StableId=owner.StableId,Priority=owner.Priority,Heating=owner.Heating,Cooling=owner.Cooling,Ventilation=owner.Ventilation,Dhw=owner.Dhw,HeatingStoragePhysicalId=owner.HeatingStoragePhysicalId};
        baseline.ZoneIds.UnionWith(owner.ZoneIds);
        static string EquipmentOnly(ManagedSystemSetState state)
        {
            var json=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(state))!.AsObject();
            foreach(var key in json.Select(x=>x.Key).Where(x=>x.StartsWith("Lighting",StringComparison.Ordinal)).ToArray())json.Remove(key);
            return json.ToJsonString();
        }
        if(EquipmentOnly(owner)!=EquipmentOnly(baseline))throw new InvalidOperationException("This configuration has manually authored equipment parameters. Edit the equipment directly or reset its overrides before applying a whole-system preset. Nothing was changed.");
        var transaction=BeginEquipmentDraft(owner);var active=_activeSystemSetName;
        try{
            _activeSystemSetName=owner.Name;
            transaction.Edit(candidate=>InEquipmentDraft(candidate,()=>{
                SetSystemService("Heating",preset.Heating);SetSystemService("Cooling",preset.Cooling);SetSystemService("Ventilation",preset.Ventilation);SetDefaultDhw(preset.Dhw);
                candidate.HeatingEmission=candidate.HeatingDistribution=candidate.CoolingEmission=candidate.CoolingDistribution="TEMPLATE";
            }));
        }finally{_activeSystemSetName=active;}
        PublishEquipmentDraft(transaction);
    }

    // One-shot edit of existing source parameters, not a new physical equipment owner.
    internal void ApplyPhysicalSystemPreset(string service,string technology,string emission)
    {
        if(!BuildingWorkspace.Presets().Any(p=>p.Service==service&&p.Technology==technology&&p.Emission==emission))throw new ArgumentException("Unknown physical preset.");
        var owner=ActiveSystemState()??throw new InvalidOperationException("Select the default system first.");
        if(!owner.IsDefault||_systemSets.Count!=1||!CanSaveBuildingEquipment||!string.IsNullOrWhiteSpace(InstalledMonthlyEquipmentEditSeed())||_plan?.EquipmentAdmissionSnapshot?.HasDraft==true)
            throw new InvalidOperationException("Preset application requires one ordinary editable default system without a competing installed plant. Existing equipment was not changed.");
        if(!string.IsNullOrWhiteSpace(_ordinaryDistrictEvidenceJson)||!string.IsNullOrWhiteSpace(owner.SharedHeatingInstallation)||!string.IsNullOrWhiteSpace(owner.SharedCoolingInventoryJson)||service=="Cooling"&&owner.Cooling!=technology&&owner.CoolingEquipment is not null)
            throw new InvalidOperationException("An explicit physical declaration would conflict with this preset. Edit that equipment in Building instead; no changes were made.");
        var tx=BeginEquipmentDraft(owner);
        tx.Edit(candidate=>InEquipmentDraft(candidate,()=>{
            SetSystemService(service,technology);
            if(service=="Heating"){candidate.HeatingEmission=emission;candidate.HeatingDistribution="TEMPLATE";}
            else {candidate.CoolingEmission=emission;candidate.CoolingDistribution="TEMPLATE";}
        }));
        PublishEquipmentDraft(tx);
    }

    internal void SetSystemService(string service,string token)
    {
        var a=ActiveSystemState();if(a is null)return;
        token=string.IsNullOrWhiteSpace(token)?"INHERIT":SystemPresetCatalog.Normalize(token);
        if(a.IsDefault&&token=="INHERIT")return;
        if(a.IsDefault)_=DefaultSelection(service,token);else _=ManagedService(service,token);
        if(service=="Heating")
        {
            a.Heating=token;
            if(a.IsDefault&&SystemPresetCatalog.IsNotInstalled(token)&&SystemPresetCatalog.Normalize(a.Dhw)=="SAME_AS_HEATING")a.Dhw="NOT_INSTALLED";
            // Template switches do not destroy project overrides. Incompatible ones stay INACTIVE.
        }
        else if(service=="Cooling"){if(a.Cooling!=token)a.CoolingEquipment=null;a.Cooling=token;}
        else if(service=="Ventilation"){if(a.Ventilation!=token){a.VentSystemKind=null;a.VentHumidifier=null;a.VentAirHeating=null;}a.Ventilation=token;}
        RefreshSelection();
    }
    private static T? DhwEnum<T>(string value) where T : struct, Enum
        => value == "TEMPLATE" ? null : Enum.Parse<T>(value, true);

    private static bool? PhysicalPotableCirculation(ManagedSystemSetState state)=>
        state.IsDefault&&state.Dhw=="SAME_AS_HEATING"&&!string.IsNullOrWhiteSpace(state.DirectDhwInventoryJson)
            ? DhwAuthoring.Parse(state.DirectDhwInventoryJson).Circulation is not null : null;

    private static bool HasConditionedPotableRecovery(ManagedSystemSetState state)=>state.IsDefault&&state.Dhw=="SAME_AS_HEATING"&&
        !string.IsNullOrWhiteSpace(state.DirectDhwInventoryJson)&&DhwAuthoring.Parse(state.DirectDhwInventoryJson).Recovery is not null;

    private static EawDhwPhysicalCustomization? DhwCustomization(ManagedSystemSetState state)
    {
        var value=new EawDhwPhysicalCustomization(
            state.DhwMode, PhysicalPotableCirculation(state)??state.DhwCirculation,
            DhwEnum<H5056DhwFittingType>(state.DhwFitting),
            DhwEnum<H5056DhwAccountingType>(state.DhwAccounting),
            HasConditionedPotableRecovery(state)?H5056PipeLocation.Conditioned:DhwEnum<H5056PipeLocation>(state.DhwDistributionLocation),
            DhwEnum<H5056PipeInsulationRatio>(state.DhwInsulation),
            state.DhwDistributionLength,state.DhwRiserLength,state.DhwBranchLength,
            PhysicalPotableCirculation(state)==false?0:state.DhwCirculationDistributionLength,PhysicalPotableCirculation(state)==false?0:state.DhwCirculationRiserLength,
            DhwEnum<H5056DhwBranchMaterial>(state.DhwBranchMaterial),
            DhwEnum<H5056DhwStorageType>(state.DhwStorageType),state.DhwStorageVolume,
            DhwEnum<H5056PipeLocation>(state.DhwStorageLocation),state.DhwConnectionsInsulated,
            $"ZONE_MANAGER_DHW_SYSTEM_SET:{state.StableId}");
        return value.HasOverrides ? value : null;
    }

    private static void ResetDhwValues(ManagedSystemSetState a)
    {
        a.DhwMode="INHERIT";a.DhwCirculation=null;a.DirectDhwInventoryJson=null;
        a.DhwFitting=a.DhwAccounting=a.DhwDistributionLocation=a.DhwInsulation="TEMPLATE";
        a.DhwBranchMaterial=a.DhwStorageType=a.DhwStorageLocation="TEMPLATE";
        a.DhwDistributionLength=a.DhwRiserLength=a.DhwBranchLength=null;
        a.DhwCirculationDistributionLength=a.DhwCirculationRiserLength=a.DhwStorageVolume=null;
        a.DhwConnectionsInsulated=null;
    }

    internal string? DhwText()=>ActiveSystemState()?.DirectDhwInventoryJson;
    internal void SetLocalElectricDhw(string raw)
    {
        var a=ActiveSystemState();
        if(a is not {IsDefault:true}||a.Heating!="GAS_STANDARD_BOILER")throw new InvalidOperationException("Local electric DHW requires the ordinary standard gas heating owner.");
        _=LocalElectricDhwAuthoring.Materialize(raw,EnvironmentZoneChoices());
        a.Dhw=LocalElectricDhwAuthoring.Mode;a.DhwMode="INHERIT";a.DirectDhwInventoryJson=raw;RefreshSelection();
    }
    internal void SetDhw(string? raw)
    {
        var a=ActiveSystemState();if(a is not {IsDefault:true}||a.Dhw is not ("SAME_AS_HEATING" or IndependentDhwSystems.Mode))throw new InvalidOperationException("Select ordinary DHW in Default first.");
        if(!string.IsNullOrWhiteSpace(raw))_=a.Dhw==IndependentDhwSystems.Mode?IndependentDhwSystems.Parse(raw):DhwAuthoring.Parse(raw);
        a.DirectDhwInventoryJson=string.IsNullOrWhiteSpace(raw)?null:raw.Trim();RefreshSelection();
    }
    internal string DhwParameter(string key)
    {
        var a=ActiveSystemState();if(a is null)return "TEMPLATE";
        return key switch
        {
            "DhwMode"=>a.IsDefault?a.Dhw:a.DhwMode,
            "DhwCirculation"=>(PhysicalPotableCirculation(a)??a.DhwCirculation)?.ToString()??"TEMPLATE",
            "DhwFitting"=>a.DhwFitting,
            "DhwAccounting"=>a.DhwAccounting,
            "DhwDistributionLocation"=>HasConditionedPotableRecovery(a)?"Conditioned":a.DhwDistributionLocation,
            "DhwInsulation"=>a.DhwInsulation,
            "DhwBranchMaterial"=>a.DhwBranchMaterial,
            "DhwStorageType"=>a.DhwStorageType,
            "DhwStorageLocation"=>a.DhwStorageLocation,
            "DhwConnectionsInsulated"=>a.DhwConnectionsInsulated?.ToString()??"TEMPLATE",
            "DhwDistributionLength"=>a.DhwDistributionLength?.ToString("0.###")??"TEMPLATE",
            "DhwRiserLength"=>a.DhwRiserLength?.ToString("0.###")??"TEMPLATE",
            "DhwBranchLength"=>a.DhwBranchLength?.ToString("0.###")??"TEMPLATE",
            "DhwCirculationDistributionLength"=>a.DhwCirculationDistributionLength?.ToString("0.###")??"TEMPLATE",
            "DhwCirculationRiserLength"=>a.DhwCirculationRiserLength?.ToString("0.###")??"TEMPLATE",
            "DhwStorageVolume"=>a.DhwStorageVolume?.ToString("0.###")??"TEMPLATE",
            _=>"TEMPLATE"
        };
    }

    internal void SetDhwOption(string key,string token)
    {
        var a=ActiveSystemState();if(a is null)return;
        bool Valid<T>() where T:struct,Enum => token=="TEMPLATE"||Enum.TryParse<T>(token,true,out _);
        switch(key)
        {
            case "DhwMode":
                if(token is not ("INHERIT" or "SHARED_HEATING" or "INDEPENDENT_ELECTRIC" or "NOT_INSTALLED"))return;
                a.DhwMode=token;break;
            case "DhwFitting":if(!Valid<H5056DhwFittingType>())return;a.DhwFitting=token;break;
            case "DhwAccounting":if(!Valid<H5056DhwAccountingType>())return;a.DhwAccounting=token;break;
            case "DhwDistributionLocation":if(HasConditionedPotableRecovery(a)||!Valid<H5056PipeLocation>())return;a.DhwDistributionLocation=token;break;
            case "DhwInsulation":if(!Valid<H5056PipeInsulationRatio>())return;a.DhwInsulation=token;break;
            case "DhwBranchMaterial":if(!Valid<H5056DhwBranchMaterial>())return;a.DhwBranchMaterial=token;break;
            case "DhwStorageType":if(!Valid<H5056DhwStorageType>())return;a.DhwStorageType=token;break;
            case "DhwStorageLocation":if(!Valid<H5056PipeLocation>())return;a.DhwStorageLocation=token;break;
            case "DhwCirculation":if(PhysicalPotableCirculation(a).HasValue||token is not ("TEMPLATE" or "True" or "False"))return;a.DhwCirculation=token=="TEMPLATE"?null:token=="True";break;
            case "DhwConnectionsInsulated":if(token is not ("TEMPLATE" or "True" or "False"))return;a.DhwConnectionsInsulated=token=="TEMPLATE"?null:token=="True";break;
            default:return;
        }
        RefreshSelection();
    }
    internal void SetDhwDimension(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value.HasValue&&(!double.IsFinite(value.Value)||value.Value<0))return;
        switch(key)
        {
            case "DhwDistributionLength":a.DhwDistributionLength=value;break;
            case "DhwRiserLength":a.DhwRiserLength=value;break;
            case "DhwBranchLength":a.DhwBranchLength=value;break;
            case "DhwCirculationDistributionLength":a.DhwCirculationDistributionLength=value;break;
            case "DhwCirculationRiserLength":a.DhwCirculationRiserLength=value;break;
            case "DhwStorageVolume":a.DhwStorageVolume=value;break;
            default:return;
        }
        RefreshSelection();
    }

    internal void ResetAllSystemOverrides()
    {
        var a=ActiveSystemState();if(a is null)return;
        // Service template identity, zone assignment, priority, stable ID and building n50 remain untouched.
        a.HeatingEmission=a.HeatingDistribution=a.HeatingControl=a.HeatingAccounting=a.HeatingPipeInsulation=a.HeatingBranchInsulation="TEMPLATE";
        a.HeatingFittingsInsulated=null;
        a.HeatingGeneratorNominal=a.HeatingGeneratorEfficiency=a.HeatingGeneratorMaxAvailable=a.HeatingHeatPumpF0=a.HeatingStorageVolume=null;
        a.SharedHourlyHeatingNominal=null;a.SharedHourlyHeatingWeights.Clear();a.SharedHeatingInstallation=null;
        a.HeatingStorageHourlyMode="OFF";
        a.HeatingStorageDensity=null;
        a.HeatingStorageHeatCapacity=null;
        a.HeatingStorageUa=null;
        a.HeatingStorageAmbient=null;
        a.HeatingStorageMinimum=null;
        a.HeatingStorageMaximum=null;
        a.HeatingStorageInitial=null;
        a.HeatingStorageTarget=null;
        a.HeatingStorageSource=null;
        a.HeatingStorageChargePower=null;
        a.HeatingStorageDischargePower=null;
        a.HeatingStorageHxUa=a.HeatingStorageHxHotCapacity=a.HeatingStorageHxColdCapacity=null;
        a.HeatingDhwInnerVolume=a.HeatingDhwInnerDensity=a.HeatingDhwInnerCp=a.HeatingDhwInnerWallUa=a.HeatingDhwInnerInitial=a.HeatingDhwColdInlet=a.HeatingDhwServiceOutlet=null; a.HeatingDhwAuthored24hLitres=null;

        a.HeatingDistributionLength=a.HeatingRiserLength=a.HeatingBranchLength=null;
        a.HeatingCurveIndoor=a.HeatingCurveOutdoorDesign=a.HeatingCurveLimit=a.HeatingExternalPipeAmbient=null;
        a.HeatingEn2=new EawEn15316Part2EmissionAuthoring();
        a.CoolingEn2=new EawEn15316Part2EmissionAuthoring();
        a.HeatingC4Mode="OFF";
        a.HeatingC4NominalPower=a.HeatingC4MeanDelta=a.HeatingC4WaterDelta=a.HeatingC4Exponent=null;
        a.HeatingC4VolumetricHeatCapacity=a.HeatingC4MaximumFlow=a.HeatingC4DutyFraction=null;
        a.HeatingC4Hydraulics="UNDECLARED";a.HeatingC4PowerScope="UNDECLARED";
        a.HeatingC4Branches=null;a.HeatingC4StorageOutlet="UNDECLARED";a.HeatingC4DistributionPlacement="UNDECLARED";
        a.HeatingFlowDesign=a.HeatingReturnDesign=null;
        a.HeatingDistributionLocation=a.HeatingRiserLocation="TEMPLATE";
        a.CoolingEmission=a.CoolingDistribution="TEMPLATE";a.CoolingEquipment=null;a.SharedCoolingInventoryJson=null;
        a.CoolingFlowDesign=a.CoolingReturnDesign=null;
        a.CoolingDistributionLength=a.CoolingRiserLength=a.CoolingBranchLength=null;
        a.CoolingExternalPipeAmbient=null;
        a.CoolingPipeInsulation=a.CoolingDistributionLocation=a.CoolingRiserLocation="UNDECLARED";
        a.HeatingSupplyCurveJson=a.CoolingSupplyCurveJson=string.Empty;
        a.HeatingSupplyControl=a.CoolingSupplyControl="SOURCE_DEFINED";
        a.HeatingPumpControl=a.CoolingPumpControl="SOURCE_DEFINED";
        a.CoolingCondensationProtection="AUTO_REQUIRED";
        a.HeatingEmitterSubtype=a.CoolingEmitterSubtype="AUTO";
        a.HeatingEmitterPower=a.CoolingEmitterPower=null;
        a.HeatingEmitterPowerUnit=a.CoolingEmitterPowerUnit="W";
        a.HeatingEmitterReference=a.CoolingEmitterReference="AUTO";
        a.HeatingEmitterExponent=a.CoolingEmitterExponent=null;
        a.HeatingEmitterConvective=a.CoolingEmitterConvective=null;
        a.HeatingEmitterSensor="AIR";a.CoolingEmitterSensor="OPERATIVE";
        a.HeatingEmitterControl="P";a.CoolingEmitterControl="PI";
        a.HeatingEmitterActuator=a.CoolingEmitterActuator="AUTO";
        a.HeatingEmitterPBand=a.CoolingEmitterPBand=null;
        a.HeatingEmitterIntegralMinutes=a.CoolingEmitterIntegralMinutes=null;
        a.HeatingEmitterHysteresis=a.CoolingEmitterHysteresis=null;
        ResetVentilationValues(a);
        ResetLightingValues(a);
        ResetDhwValues(a);
        RefreshSelection();
    }
    private static void ResetLightingValues(ManagedSystemSetState a)
    {
        a.LightingMethod="INHERIT";
        a.LightingLuminaire="RasterPrismatic";a.LightingLamp="LedUnspecified";
        a.LightingOccupancy="ManualOnOff";a.LightingConstant="NonDimmable";a.LightingDimmingAvailable=false;a.LightingDeskModelJson=string.Empty;
        a.LightingEmergency=false;a.LightingPower=null;
    }
    private static void ResetVentilationValues(ManagedSystemSetState a)
    {
        a.VentAirflowMode="AUTOMATIC";a.VentDesignAirflow=null;a.VentMechanicalCoverage=1;
        a.VentHeatRecoveryMode="TEMPLATE";a.VentHeatRecoveryTemperatureEfficiency=null;a.VentHeatRecoveryMoistureEfficiency=null;a.VentHeatRecoveryDuctCorrection=null;
        a.VentFanDefinitionMode="NORMATIVE_SFP";
        a.VentSupplySfp=a.VentExtractSfp=a.VentSupplyPressureRise=a.VentExtractPressureRise=a.VentSupplyFanEfficiency=a.VentExtractFanEfficiency=null;
        a.VentNightAvailable=null;a.VentSummerBypass=null;a.VentGroundHeatExchangerHeating=a.VentGroundHeatExchangerCooling=0;
        a.VentAirTreatmentMode="TEMPLATE";a.VentHeatingSupplyTemperatureLimit=a.VentCoolingSupplyTemperatureLimit=null;a.VentHumidifier=null;a.VentAirHeating=null;a.VentSystemKind=null;
    }
    internal void ResetSystemParameterOverride(string key)
    {
        var a=ActiveSystemState();if(a is null)return;
        switch(key)
        {
            case "Ref15b3Hf2Dhw":a.DirectDhwInventoryJson=null;break;
            case "DhwMode":a.DhwMode="INHERIT";break;
            case "DhwCirculation":a.DhwCirculation=null;break;
            case "DhwFitting":a.DhwFitting="TEMPLATE";break;
            case "DhwAccounting":a.DhwAccounting="TEMPLATE";break;
            case "DhwDistributionLocation":a.DhwDistributionLocation="TEMPLATE";break;
            case "DhwInsulation":a.DhwInsulation="TEMPLATE";break;
            case "DhwDistributionLength":a.DhwDistributionLength=null;break;
            case "DhwRiserLength":a.DhwRiserLength=null;break;
            case "DhwBranchLength":a.DhwBranchLength=null;break;
            case "DhwCirculationDistributionLength":a.DhwCirculationDistributionLength=null;break;
            case "DhwCirculationRiserLength":a.DhwCirculationRiserLength=null;break;
            case "DhwBranchMaterial":a.DhwBranchMaterial="TEMPLATE";break;
            case "DhwStorageType":a.DhwStorageType="TEMPLATE";break;
            case "DhwStorageVolume":a.DhwStorageVolume=null;break;
            case "DhwStorageLocation":a.DhwStorageLocation="TEMPLATE";break;
            case "DhwConnectionsInsulated":a.DhwConnectionsInsulated=null;break;
            case "HeatingEmission":a.HeatingEmission="TEMPLATE";break;
            case "HeatingDistribution":a.HeatingDistribution="TEMPLATE";break;
            case "HeatingControl":a.HeatingControl="TEMPLATE";break;
            case "HeatingAccounting":a.HeatingAccounting="TEMPLATE";break;
            case "HeatingSupplyCurve":a.HeatingSupplyCurveJson=string.Empty;break;
            case "CoolingSupplyCurve":a.CoolingSupplyCurveJson=string.Empty;break;
            case "HeatingPipeInsulation":a.HeatingPipeInsulation="TEMPLATE";break;
            case "HeatingBranchInsulation":a.HeatingBranchInsulation="TEMPLATE";break;
            case "HeatingFittingsInsulated":a.HeatingFittingsInsulated=null;break;
            case "HeatingGeneratorEfficiency":a.HeatingGeneratorEfficiency=null;break;
            case "HeatingGeneratorMaxAvailable":a.HeatingGeneratorMaxAvailable=null;break;
            case "HeatingHeatPumpF0":a.HeatingHeatPumpF0=null;break;
            case "HeatingStorageVolume":a.HeatingStorageVolume=null;break;
            case "HeatingStorageHourlyMode":a.HeatingStorageHourlyMode="OFF";break;
            case "HeatingStorageDensity":a.HeatingStorageDensity=null;break;
            case "HeatingStorageHeatCapacity":a.HeatingStorageHeatCapacity=null;break;
            case "HeatingStorageUa":a.HeatingStorageUa=null;break;
            case "HeatingStorageAmbient":a.HeatingStorageAmbient=null;break;
            case "HeatingStorageMinimum":a.HeatingStorageMinimum=null;break;
            case "HeatingStorageMaximum":a.HeatingStorageMaximum=null;break;
            case "HeatingStorageInitial":a.HeatingStorageInitial=null;break;
            case "HeatingStorageTarget":a.HeatingStorageTarget=null;break;
            case "HeatingStorageSource":a.HeatingStorageSource=null;break;
            case "HeatingStorageChargePower":a.HeatingStorageChargePower=null;break;
            case "HeatingStorageDischargePower":a.HeatingStorageDischargePower=null;break;
            case "HeatingStorageHxUa":a.HeatingStorageHxUa=null;break;
            case "HeatingStorageHxHotCapacity":a.HeatingStorageHxHotCapacity=null;break;
            case "HeatingStorageHxColdCapacity":a.HeatingStorageHxColdCapacity=null;break;
            case "HeatingDhwInnerVolume":a.HeatingDhwInnerVolume=null;break;
            case "HeatingDhwInnerDensity":a.HeatingDhwInnerDensity=null;break;
            case "HeatingDhwInnerCp":a.HeatingDhwInnerCp=null;break;
            case "HeatingDhwInnerWallUa":a.HeatingDhwInnerWallUa=null;break;
            case "HeatingDhwInnerInitial":a.HeatingDhwInnerInitial=null;break;
            case "HeatingDhwColdInlet":a.HeatingDhwColdInlet=null;break;
            case "HeatingDhwServiceOutlet":a.HeatingDhwServiceOutlet=null;break;

            case "HeatingDistributionLength":a.HeatingDistributionLength=null;break;
            case "HeatingRiserLength":a.HeatingRiserLength=null;break;
            case "HeatingBranchLength":a.HeatingBranchLength=null;break;
            case "HeatingCurveIndoor":a.HeatingCurveIndoor=null;break;
            case "HeatingCurveOutdoorDesign":a.HeatingCurveOutdoorDesign=null;break;
            case "HeatingCurveLimit":a.HeatingCurveLimit=null;break;
            case "HeatingExternalPipeAmbient":a.HeatingExternalPipeAmbient=null;break;
            case "HeatingEmitterSubtype":a.HeatingEmitterSubtype="AUTO";break;
            case "CoolingEmitterSubtype":a.CoolingEmitterSubtype="AUTO";break;
            case "HeatingEmitterPower":a.HeatingEmitterPower=null;a.HeatingEmitterPowerUnit="W";break;
            case "CoolingEmitterPower":a.CoolingEmitterPower=null;a.CoolingEmitterPowerUnit="W";break;
            case "HeatingEmitterReference":a.HeatingEmitterReference="AUTO";break;
            case "CoolingEmitterReference":a.CoolingEmitterReference="AUTO";break;
            case "HeatingEmitterExponent":a.HeatingEmitterExponent=null;break;
            case "CoolingEmitterExponent":a.CoolingEmitterExponent=null;break;
            case "HeatingEmitterConvective":a.HeatingEmitterConvective=null;break;
            case "CoolingEmitterConvective":a.CoolingEmitterConvective=null;break;
            case "HeatingEmitterSensor":a.HeatingEmitterSensor="AIR";break;
            case "CoolingEmitterSensor":a.CoolingEmitterSensor="OPERATIVE";break;
            case "HeatingEmitterControl":a.HeatingEmitterControl="P";break;
            case "CoolingEmitterControl":a.CoolingEmitterControl="PI";break;
            case "HeatingEmitterActuator":a.HeatingEmitterActuator="AUTO";break;
            case "CoolingEmitterActuator":a.CoolingEmitterActuator="AUTO";break;
            case "HeatingEmitterPBand":a.HeatingEmitterPBand=null;break;
            case "CoolingEmitterPBand":a.CoolingEmitterPBand=null;break;
            case "HeatingEmitterIntegralMinutes":a.HeatingEmitterIntegralMinutes=null;break;
            case "CoolingEmitterIntegralMinutes":a.CoolingEmitterIntegralMinutes=null;break;
            case "HeatingEmitterHysteresis":a.HeatingEmitterHysteresis=null;break;
            case "CoolingEmitterHysteresis":a.CoolingEmitterHysteresis=null;break;
            case "HeatingC4Mode":a.HeatingC4Mode="OFF";break;
            case "HeatingC4Hydraulics":a.HeatingC4Hydraulics="UNDECLARED";break;
            case "HeatingC4PowerScope":a.HeatingC4PowerScope="UNDECLARED";break;
            case "HeatingC4Branches":a.HeatingC4Branches=null;break;
            case "HeatingC4StorageOutlet":a.HeatingC4StorageOutlet="UNDECLARED";break;
            case "HeatingC4DistributionPlacement":a.HeatingC4DistributionPlacement="UNDECLARED";break;
            case "HeatingC4NominalPower":a.HeatingC4NominalPower=null;break;
            case "HeatingC4MeanDelta":a.HeatingC4MeanDelta=null;break;
            case "HeatingC4WaterDelta":a.HeatingC4WaterDelta=null;break;
            case "HeatingC4Exponent":a.HeatingC4Exponent=null;break;
            case "HeatingC4VolumetricHeatCapacity":a.HeatingC4VolumetricHeatCapacity=null;break;
            case "HeatingC4MaximumFlow":a.HeatingC4MaximumFlow=null;break;
            case "HeatingC4DutyFraction":a.HeatingC4DutyFraction=null;break;
            case "HeatingFlowDesign":a.HeatingFlowDesign=null;break;
            case "HeatingReturnDesign":a.HeatingReturnDesign=null;break;
            case "HeatingDistributionLocation":a.HeatingDistributionLocation="TEMPLATE";break;
            case "HeatingRiserLocation":a.HeatingRiserLocation="TEMPLATE";break;
            case "CoolingEmission":a.CoolingEmission="TEMPLATE";break;
            case "CoolingDistribution":a.CoolingDistribution="TEMPLATE";break;
            case "CoolingFlowDesign":a.CoolingFlowDesign=null;break;
            case "CoolingReturnDesign":a.CoolingReturnDesign=null;break;
            case "CoolingDistributionLength":a.CoolingDistributionLength=null;break;
            case "CoolingRiserLength":a.CoolingRiserLength=null;break;
            case "CoolingBranchLength":a.CoolingBranchLength=null;break;
            case "CoolingExternalPipeAmbient":a.CoolingExternalPipeAmbient=null;break;
            case "CoolingPipeInsulation":a.CoolingPipeInsulation="UNDECLARED";break;
            case "CoolingDistributionLocation":a.CoolingDistributionLocation="UNDECLARED";break;
            case "CoolingRiserLocation":a.CoolingRiserLocation="UNDECLARED";break;
            case "HeatingSupplyControl":a.HeatingSupplyControl="SOURCE_DEFINED";break;
            case "CoolingSupplyControl":a.CoolingSupplyControl="SOURCE_DEFINED";break;
            case "HeatingPumpControl":a.HeatingPumpControl="SOURCE_DEFINED";break;
            case "CoolingPumpControl":a.CoolingPumpControl="SOURCE_DEFINED";break;
            case "CoolingCondensationProtection":a.CoolingCondensationProtection="AUTO_REQUIRED";break;
            case "LightingMethod":a.LightingMethod="INHERIT";break;
            case "LightingLuminaire":a.LightingLuminaire="RasterPrismatic";break;
            case "LightingLamp":a.LightingLamp="LedUnspecified";break;
            case "LightingOccupancy":a.LightingOccupancy="ManualOnOff";break;
            case "LightingConstant":a.LightingConstant="NonDimmable";break;
            case "LightingEmergency":a.LightingEmergency=false;break;
            case "LightingPower":a.LightingPower=null;break;
            case "VentAirflow":a.VentAirflowMode="AUTOMATIC";a.VentDesignAirflow=null;a.VentMechanicalCoverage=1;break;
            case "VentRecovery":a.VentHeatRecoveryMode="TEMPLATE";a.VentHeatRecoveryTemperatureEfficiency=a.VentHeatRecoveryMoistureEfficiency=null;a.VentHeatRecoveryDuctCorrection=null;break;
            case "VentFans":a.VentFanDefinitionMode="NORMATIVE_SFP";a.VentSupplySfp=a.VentExtractSfp=a.VentSupplyPressureRise=a.VentExtractPressureRise=a.VentSupplyFanEfficiency=a.VentExtractFanEfficiency=null;break;
            case "VentNightAvailable":a.VentNightAvailable=null;break;
            case "VentBypass":a.VentSummerBypass=null;break;
            case "VentGhe":a.VentGroundHeatExchangerHeating=a.VentGroundHeatExchangerCooling=0;break;
            case "CoolingEquipment":a.CoolingEquipment=null;break;
            case "VentTreatment":a.VentSystemKind=null;a.VentAirTreatmentMode="TEMPLATE";a.VentHeatingSupplyTemperatureLimit=a.VentCoolingSupplyTemperatureLimit=null;a.VentHumidifier=null;a.VentAirHeating=null;break;
            default:return;
        }
        RefreshSelection();
    }
    private static bool IsCombinedTankMode(string mode) => mode is "TANK_IN_TANK_DIRECT_CHARGE" or "TANK_IN_TANK_INDIRECT_HX_CHARGE";
    internal void SetStorageHourlyMode(string mode)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(mode!="OFF"&&mode!="IDEAL_DIRECT_SERIES"&&mode!="INDIRECT_CHARGE_DIRECT_DISCHARGE_HX"&&
           !IsCombinedTankMode(mode))return;
        a.HeatingStorageHourlyMode=mode;RefreshSelection();
    }
    internal void SetStorageHourlyNumeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value is { } v && (!double.IsFinite(v) ||
            (key is "HeatingStorageDensity" or "HeatingStorageHeatCapacity" or "HeatingStorageChargePower" or "HeatingStorageDischargePower" or "HeatingStorageHxUa" or "HeatingStorageHxHotCapacity" or "HeatingStorageHxColdCapacity" or "HeatingDhwInnerVolume" or "HeatingDhwInnerDensity" or "HeatingDhwInnerCp" or "HeatingDhwInnerWallUa" && v<=0) ||
            (key=="HeatingStorageUa" && v<0) || (key is "HeatingStorageMinimum" or "HeatingStorageMaximum" or "HeatingStorageInitial" or "HeatingStorageTarget" or "HeatingStorageSource" or "HeatingStorageAmbient" or "HeatingDhwInnerInitial" or "HeatingDhwColdInlet" or "HeatingDhwServiceOutlet" && (v< -40||v>150))))return;
        switch(key)
        {
            case "HeatingStorageDensity":a.HeatingStorageDensity=value;break;
            case "HeatingStorageHeatCapacity":a.HeatingStorageHeatCapacity=value;break;
            case "HeatingStorageUa":a.HeatingStorageUa=value;break;
            case "HeatingStorageAmbient":a.HeatingStorageAmbient=value;break;
            case "HeatingStorageMinimum":a.HeatingStorageMinimum=value;break;
            case "HeatingStorageMaximum":a.HeatingStorageMaximum=value;break;
            case "HeatingStorageInitial":a.HeatingStorageInitial=value;break;
            case "HeatingStorageTarget":a.HeatingStorageTarget=value;break;
            case "HeatingStorageSource":a.HeatingStorageSource=value;break;
            case "HeatingStorageChargePower":a.HeatingStorageChargePower=value;break;
            case "HeatingStorageDischargePower":a.HeatingStorageDischargePower=value;break;
            case "HeatingStorageHxUa":a.HeatingStorageHxUa=value;break;
            case "HeatingStorageHxHotCapacity":a.HeatingStorageHxHotCapacity=value;break;
            case "HeatingStorageHxColdCapacity":a.HeatingStorageHxColdCapacity=value;break;
            case "HeatingDhwInnerVolume":a.HeatingDhwInnerVolume=value;break;
            case "HeatingDhwInnerDensity":a.HeatingDhwInnerDensity=value;break;
            case "HeatingDhwInnerCp":a.HeatingDhwInnerCp=value;break;
            case "HeatingDhwInnerWallUa":a.HeatingDhwInnerWallUa=value;break;
            case "HeatingDhwInnerInitial":a.HeatingDhwInnerInitial=value;break;
            case "HeatingDhwColdInlet":a.HeatingDhwColdInlet=value;break;
            case "HeatingDhwServiceOutlet":a.HeatingDhwServiceOutlet=value;break;
            default:return;
        }
        RefreshSelection();
    }
    internal void SetAuthoredDhw24h(string? raw)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(raw is not null)
        {
            var parts=raw.Split(',',StringSplitOptions.TrimEntries);
            if(parts.Length!=24 || parts.Any(x=>!double.TryParse(x,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var y)||!double.IsFinite(y)||y<0))return;
            raw=string.Join(",",parts.Select(x=>double.Parse(x,System.Globalization.CultureInfo.InvariantCulture).ToString("R",System.Globalization.CultureInfo.InvariantCulture)));
        }
        a.HeatingDhwAuthored24hLitres=raw;RefreshSelection();
    }
    internal void SetHeatingAccounting(string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value!="TEMPLATE"&&!Enum.TryParse<H5056HeatingCostAccountingType>(value,true,out _))return;
        a.HeatingAccounting=value;RefreshSelection();
    }
    internal void SetHeatingPipeInsulation(string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value!="TEMPLATE"&&!Enum.TryParse<H5056PipeInsulationRatio>(value,true,out _))return;
        a.HeatingPipeInsulation=value;RefreshSelection();
    }
    internal void SetHeatingBranchInsulation(string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value!="TEMPLATE"&&(!Enum.TryParse<H5056PipeInsulationRatio>(value,true,out var ratio)||!Enum.IsDefined(ratio)))return;
        a.HeatingBranchInsulation=value;RefreshSelection();
    }
    internal void SetHeatingFittingsInsulated(string value)
    {
        var a=ActiveSystemState();if(a is null || value is not ("TEMPLATE" or "True" or "False"))return;
        a.HeatingFittingsInsulated=value=="TEMPLATE"?null:value=="True";
        RefreshSelection();
    }
    internal void SetHeatingPipeLocation(string key,string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value!="TEMPLATE" && (!Enum.TryParse<H5056PipeLocation>(value,true,out var loc)||loc==H5056PipeLocation.NotApplicable))return;
        if(key=="HeatingDistributionLocation")a.HeatingDistributionLocation=value;
        else if(key=="HeatingRiserLocation")a.HeatingRiserLocation=value;
        else return;
        RefreshSelection();
    }
    internal void SetEn2Field(string service,string field,string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        var h=service=="Heating";
        var draft=h?a.HeatingEn2:a.CoolingEn2;
        draft=field switch
        {
            "Mode" when value is "OFF" or "PREPARE" or "HEATING_MONTHLY" or "HOURLY_PERFORMANCE"=>draft with {Mode=value},
            "Method" when value is "UNDECLARED" or "MONTHLY_YEARLY" or "HOURLY"=>draft with {Method=value},
            "Applicability" when value is "UNDECLARED" or "LOW_HEIGHT" or "LARGE_ROOM"=>draft with {Applicability=value},
            "DataBasis" when value is "UNDECLARED" or "PRODUCT" or "NATIONAL_REGIONAL" or "ANNEX_B_INFORMATIVE"=>draft with {DataBasis=value},
            "AuxiliaryOwnership" when value is "UNDECLARED" or "EN15316_2" or "EXTERNAL" or "NONE"=>draft with {AuxiliaryOwnership=value},
            "AuthorityReference"=>draft with {AuthorityReference=value},
            "Jurisdiction"=>draft with {Jurisdiction=value},
            "EmitterCategory"=>draft with {EmitterCategory=value},
            "ControllerCategory"=>draft with {ControllerCategory=value},
            "AutomationCategory"=>draft with {AutomationCategory=value},
            "HydraulicCategory"=>draft with {HydraulicCategory=value},
            "AuxiliaryDeviceId"=>draft with {AuxiliaryDeviceId=value},
            "AuxiliaryConfiguration"=>draft with {AuxiliaryConfiguration=value},
            "VariationSourceReference"=>draft with {VariationSourceReference=value},
            "MonthlyHeatingComponentsK"=>draft with {MonthlyHeatingComponentsK=value},
            "AnnexBCategorySelection"=>draft with {AnnexBCategorySelection=value},
            "RoomHeightByZone"=>draft with {RoomHeightByZone=value},
            _=>draft
        };
        if(h)a.HeatingEn2=draft;else a.CoolingEn2=draft;
        RefreshSelection();
    }
    internal void SetEn2Variation(string service,double? value)
    {
        if(value is { } v && (!double.IsFinite(v)||(service=="Heating" && v<0)||(service=="Cooling" && v>0)))return;
        var a=ActiveSystemState();if(a is null)return;
        if(service=="Heating")a.HeatingEn2=a.HeatingEn2 with {DeclaredTemperatureVariationK=value};
        else a.CoolingEn2=a.CoolingEn2 with {DeclaredTemperatureVariationK=value};
        RefreshSelection();
    }
    internal void SetHeatingC4Mode(string mode)
    {
        var a=ActiveSystemState();if(a is null || mode is not ("OFF" or "ON_OFF"))return;
        a.HeatingC4Mode=mode;RefreshSelection();
    }
    internal void SetHeatingC4Hydraulics(string connection)
    {
        var a=ActiveSystemState();if(a is null || connection is not ("UNDECLARED" or "DIRECT" or "MIXING_VALVE"))return;
        a.HeatingC4Hydraulics=connection;RefreshSelection();
    }
    internal void SetHeatingC4PowerScope(string scope)
    {
        var a=ActiveSystemState();if(a is null || scope is not ("UNDECLARED" or "POWER_PER_ZONE_IDENTICAL" or "SYSTEM_GROUP_TOTAL"))return;
        a.HeatingC4PowerScope=scope;RefreshSelection();
    }
    internal void SetHeatingC4Branches(string? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(!string.IsNullOrWhiteSpace(value))
        {
            try{EawFrozenC4HydraulicNetwork.FromAuthoring(value,null,$"ZONE_MANAGER:{a.StableId}");}
            catch(InvalidOperationException){return;}
        }
        a.HeatingC4Branches=string.IsNullOrWhiteSpace(value)?null:value;
        RefreshSelection();
    }
    internal void SetHeatingC4StorageOutlet(string value)
    {
        var a=ActiveSystemState();if(a is null || value is not ("UNDECLARED" or "THERMOSTATIC_MIXER_AT_TANK_OUTLET"))return;
        a.HeatingC4StorageOutlet=value;RefreshSelection();
    }
    internal void SetHeatingC4DistributionPlacement(string value)
    {
        var a=ActiveSystemState();if(a is null || value is not ("UNDECLARED" or "RETURN_ONLY_AFTER_EMITTER"))return;
        a.HeatingC4DistributionPlacement=value;RefreshSelection();
    }
    internal void SetHeatingC4Numeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value is { } v && (!double.IsFinite(v) || v<=0 ||
            (key=="HeatingC4DutyFraction" && v>1)))return;
        switch(key)
        {
            case "HeatingC4NominalPower":a.HeatingC4NominalPower=value;break;
            case "HeatingC4MeanDelta":a.HeatingC4MeanDelta=value;break;
            case "HeatingC4WaterDelta":a.HeatingC4WaterDelta=value;break;
            case "HeatingC4Exponent":a.HeatingC4Exponent=value;break;
            case "HeatingC4VolumetricHeatCapacity":a.HeatingC4VolumetricHeatCapacity=value;break;
            case "HeatingC4MaximumFlow":a.HeatingC4MaximumFlow=value;break;
            case "HeatingC4DutyFraction":a.HeatingC4DutyFraction=value;break;
            default:return;
        }
        RefreshSelection();
    }
    // R7B: UI authoring only. Selecting a control here cannot silently override
    // the source-exact native hydraulic controller or claim condensation safety.
    internal void SetDistributionChoice(string key,string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        bool control=value is "SOURCE_DEFINED" or "FIXED" or "WEATHER_COMPENSATED" or "OUTDOOR_ADAPTIVE" or "FIXED_DEWPOINT_LIMIT";
        bool pump=value is "SOURCE_DEFINED" or "CONSTANT_FLOW" or "VARIABLE_FLOW";
        if(key=="CoolingCondensationProtection" && value=="NOT_APPLICABLE" &&
           a.CoolingEmission is "COOLING_CEILING" or "ACTIVATED_SLAB")return;
        switch(key)
        {
            case "HeatingSupplyControl" when control && value!="FIXED_DEWPOINT_LIMIT":a.HeatingSupplyControl=value;break;
            case "CoolingSupplyControl" when control && value!="WEATHER_COMPENSATED":a.CoolingSupplyControl=value;break;
            case "HeatingPumpControl" when pump:a.HeatingPumpControl=value;break;
            case "CoolingPumpControl" when pump:a.CoolingPumpControl=value;break;
            case "CoolingPipeInsulation" when value is "UNDECLARED" or "VAPOUR_TIGHT_INSULATED" or "INSULATED_UNVERIFIED" or "UNINSULATED":a.CoolingPipeInsulation=value;break;
            case "CoolingDistributionLocation" when value is "UNDECLARED" or "Conditioned" or "Unconditioned":a.CoolingDistributionLocation=value;break;
            case "CoolingRiserLocation" when value is "UNDECLARED" or "Conditioned" or "Unconditioned":a.CoolingRiserLocation=value;break;
            case "CoolingCondensationProtection" when value is "AUTO_REQUIRED" or "DECLARED_EXTERNAL_PROTECTION" or "NOT_APPLICABLE":a.CoolingCondensationProtection=value;break;
            default:return;
        }
        RefreshSelection();
    }
    internal TemperatureCurveAuthoring.Point[] ActiveSupplyCurve(string service)
    {
        var a=ActiveSystemState();
        return TemperatureCurveAuthoring.Read(service=="Heating"?a?.HeatingSupplyCurveJson:a?.CoolingSupplyCurveJson,service=="Heating");
    }
    internal void SetSupplyCurve(string service,TemperatureCurveAuthoring.Point[] points)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(service is not ("Heating" or "Cooling"))throw new ArgumentException("Unknown service.");
        var json=points.Length==0?string.Empty:TemperatureCurveAuthoring.Save(points,service=="Heating");
        if(service=="Heating")a.HeatingSupplyCurveJson=json;else a.CoolingSupplyCurveJson=json;
        RefreshSelection();
    }
    internal string SupplyCurveSummary(string service)
    {
        var points=ActiveSupplyCurve(service);
        return points.Length==0?"Not declared":$"{points.Length} points · {points[0].OutdoorCelsius:0.##}…{points[^1].OutdoorCelsius:0.##} °C outdoor";
    }
    internal string BoilerSourceMetadata()=>CombineH5056(ActiveHeatingDefinitions(),d=>
    {
        var c=d.GeneratorClassification;
        if(c?.Section18BoilerFamily is null && c?.Section18BoilerSelector is null)return "Not applicable";
        var year=c.Section18BoilerSelector?.ConstructionYear??c.ConstructionYear;
        var kw=c.Section18BoilerSelector?.NominalPowerKilowatts??c.NominalPowerKilowatts;
        return $"{year?.ToString()??"Year pending"}{(c.AutomaticNominalPower?" (preset assumption)":"")} · {(c.AutomaticNominalPower?"Auto Pn after load sizing":kw.HasValue?$"Pn {kw:0.###} kW":"Pn pending")}";
    });
    internal string EmitterPowerInitialForEditor(string service,string unit)
    {
        var a=ActiveSystemState();if(a is null)return string.Empty;
        var power=service=="Heating"?a.HeatingEmitterPower:a.CoolingEmitterPower;
        var storedUnit=service=="Heating"?a.HeatingEmitterPowerUnit:a.CoolingEmitterPowerUnit;
        return unit==storedUnit&&power.HasValue?power.Value.ToString("G17"):string.Empty;
    }
    internal double? AuthoredNumericForEditor(string key)
    {
        var a=ActiveSystemState();if(a is null)return null;
        return key switch
        {
            "HeatingEmitterExponent"=>a.HeatingEmitterExponent,"CoolingEmitterExponent"=>a.CoolingEmitterExponent,
            "HeatingEmitterConvective"=>a.HeatingEmitterConvective*100,"CoolingEmitterConvective"=>a.CoolingEmitterConvective*100,
            "HeatingEmitterPBand"=>a.HeatingEmitterPBand,"CoolingEmitterPBand"=>a.CoolingEmitterPBand,
            "HeatingEmitterIntegralMinutes"=>a.HeatingEmitterIntegralMinutes,"CoolingEmitterIntegralMinutes"=>a.CoolingEmitterIntegralMinutes,
            "HeatingEmitterHysteresis"=>a.HeatingEmitterHysteresis,"CoolingEmitterHysteresis"=>a.CoolingEmitterHysteresis,
            "HeatingFlowDesign"=>a.HeatingFlowDesign,"HeatingReturnDesign"=>a.HeatingReturnDesign,
            "CoolingFlowDesign"=>a.CoolingFlowDesign,"CoolingReturnDesign"=>a.CoolingReturnDesign,
            "HeatingDistributionLength"=>a.HeatingDistributionLength,"HeatingRiserLength"=>a.HeatingRiserLength,"HeatingBranchLength"=>a.HeatingBranchLength,
            "CoolingDistributionLength"=>a.CoolingDistributionLength,"CoolingRiserLength"=>a.CoolingRiserLength,"CoolingBranchLength"=>a.CoolingBranchLength,
            "HeatingCurveIndoor"=>a.HeatingCurveIndoor,"HeatingCurveOutdoorDesign"=>a.HeatingCurveOutdoorDesign,"HeatingCurveLimit"=>a.HeatingCurveLimit,
            "HeatingExternalPipeAmbient"=>a.HeatingExternalPipeAmbient,"CoolingExternalPipeAmbient"=>a.CoolingExternalPipeAmbient,
            "HeatingGeneratorEfficiency"=>a.HeatingGeneratorEfficiency,"HeatingGeneratorMaxAvailable"=>a.HeatingGeneratorMaxAvailable,
            "HeatingHeatPumpF0"=>a.HeatingHeatPumpF0,"HeatingStorageVolume"=>a.HeatingStorageVolume,
            _=>null
        };
    }
    internal bool CanEditCircuitNumeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return false;
        if(key.StartsWith("Cooling",StringComparison.Ordinal))
        {
        if(value is { } cv && (!double.IsFinite(cv) ||
            (key is "CoolingDistributionLength" or "CoolingRiserLength" or "CoolingBranchLength" && cv<0) ||
            (key is "CoolingFlowDesign" or "CoolingReturnDesign" && (cv< -20||cv>60)) ||
            (key=="CoolingExternalPipeAmbient" && (cv< -60||cv>100))))return false;
        // Never accept a supply/return order incompatible with cooling operation.
        var supply=key=="CoolingFlowDesign"?value:a.CoolingFlowDesign;
        var ret=key=="CoolingReturnDesign"?value:a.CoolingReturnDesign;
        if(supply.HasValue&&ret.HasValue&&supply.Value>=ret.Value)return false;
            return true;
        }
        if(value is { } v && (!double.IsFinite(v) ||
            (key is "HeatingDistributionLength" or "HeatingRiserLength" or "HeatingBranchLength" && v<0) ||
            (key=="HeatingCurveIndoor" && (v<5||v>40)) ||
            (key is "HeatingFlowDesign" or "HeatingReturnDesign" && (v<=0||v>120)) ||
            (key is "HeatingCurveOutdoorDesign" or "HeatingCurveLimit" or "HeatingExternalPipeAmbient" && (v< -60||v>60))))return false;
        var designSupply=key=="HeatingFlowDesign"?value:a.HeatingFlowDesign;
        var designReturn=key=="HeatingReturnDesign"?value:a.HeatingReturnDesign;
        if(designSupply.HasValue && designReturn.HasValue && designSupply.Value<=designReturn.Value)return false;
        return true;
    }
    internal void SetCoolingCircuitNumeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(!CanEditCircuitNumeric(key,value))return;
        switch(key)
        {
            case "CoolingFlowDesign":a.CoolingFlowDesign=value;break;
            case "CoolingReturnDesign":a.CoolingReturnDesign=value;break;
            case "CoolingDistributionLength":a.CoolingDistributionLength=value;break;
            case "CoolingRiserLength":a.CoolingRiserLength=value;break;
            case "CoolingBranchLength":a.CoolingBranchLength=value;break;
            case "CoolingExternalPipeAmbient":a.CoolingExternalPipeAmbient=value;break;
            default:return;
        }
        RefreshSelection();
    }

    internal void SetHeatingCircuitNumeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(!CanEditCircuitNumeric(key,value))return;
        switch(key)
        {
            case "HeatingDistributionLength":a.HeatingDistributionLength=value;break;
            case "HeatingRiserLength":a.HeatingRiserLength=value;break;
            case "HeatingBranchLength":a.HeatingBranchLength=value;break;
            case "HeatingCurveIndoor":a.HeatingCurveIndoor=value;break;
            case "HeatingCurveOutdoorDesign":a.HeatingCurveOutdoorDesign=value;break;
            case "HeatingCurveLimit":a.HeatingCurveLimit=value;break;
            case "HeatingExternalPipeAmbient":a.HeatingExternalPipeAmbient=value;break;
            case "HeatingFlowDesign":a.HeatingFlowDesign=value;break;
            case "HeatingReturnDesign":a.HeatingReturnDesign=value;break;
            default:return;
        }
        RefreshSelection();
    }
    internal PhysicalGenerationPlant? ActiveGenerationPlant() => _createGenerationPlant ? null :
        _generationRegistry.Groups.FirstOrDefault(g=>g.Id==_selectedGenerationPlantId)?.Plant;
    internal void ApplyGenerationPlant(PhysicalGenerationPlant? plant) => SetGenerationPlantJson(plant is null
        ? string.Empty : GenerationPlantTableAuthoring.Save(plant));
    internal string ActiveGenerationPlantJson() => ActiveGenerationPlant() is { } plant
        ? GenerationPlantTableAuthoring.Save(plant) : string.Empty;
    internal void SetGenerationPlantJson(string? text)
    {
        if (_generationMigrationHold is not null)
            throw new InvalidOperationException("EAW-R7H2-MIGRATION-HOLD: " + _generationMigrationHold);
        var candidate=string.IsNullOrWhiteSpace(text)?null:GenerationPlantValidator.ReadAndValidate(text);
        if(candidate is not null)foreach(var g in candidate.Generators) _=CanonicalDraftReconciliation.ResolveBoiler(g);
        var previous=ActiveGenerationPlant();
        ProtectRemovedGenerators(previous,candidate);
        var changed=BuildingGenerationRegistry.Put(_generationRegistry,
            _createGenerationPlant?null:_selectedGenerationPlantId,candidate);
        var plants=changed.Groups.Select(g=>new EquipmentAdmission.SetPlant(g.Id,g.Plant)).ToArray();
        RejectNewIdentityConflicts(ActiveMultiEmitterGraph(),plants,ActivePhysicalStorage());
        _generationRegistry=changed;
        _createGenerationPlant=false;
        _selectedGenerationPlantId=candidate is null ? changed.Groups.FirstOrDefault()?.Id :
            previous is null ? changed.Groups.FirstOrDefault(g=>candidate.Generators.Any(u=>g.Plant.Generators.Any(v=>v.Id==u.Id)))?.Id : _selectedGenerationPlantId;
        RefreshSelection();
    }
    internal void SetHeatingNumeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value.HasValue&&(!double.IsFinite(value.Value)||value.Value<=0))return;
        if(key=="HeatingGeneratorMaxAvailable")
        {a.HeatingGeneratorMaxAvailable=value;}
        else if(key=="HeatingGeneratorEfficiency")
        {if(value.HasValue&&value.Value>1.20)return;a.HeatingGeneratorEfficiency=value;}
        else if(key=="HeatingHeatPumpF0")
        {if(value.HasValue&&value.Value>1.0)return;a.HeatingHeatPumpF0=value;}
        else if(key=="HeatingStorageVolume")a.HeatingStorageVolume=value;
        else return;
        RefreshSelection();
    }
    // Stage G has the actual typed provider inputs before Calculate.  These helpers never
    // equate BuildingCreator net floor area with H5056 BF or invent weather-dependent kWh.
    private H5056HeatingDhwDefinition[] ActiveHeatingDefinitions()
    {
        var active=ActiveSystemState();
        if(active is null || _plan?.Systems is null || _plan.IsPlaceholder)return Array.Empty<H5056HeatingDhwDefinition>();
        var ids=(active.IsDefault?_model?.Zones.Select(z=>z.ZoneId):active.ZoneIds)
            ?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        return _plan.Systems.Heating.Where(x=>x.Data is not null)
            .SelectMany(x=>x.Data!.CoreDefinitions).Where(x=>ids.Contains(x.ZoneId.Value)).ToArray();
    }
    private H5056DhwLossInput? ActiveDhwLossInput()
    {
        var active=ActiveSystemState();
        if(active is null || _plan?.Systems is null || _plan.IsPlaceholder)return null;
        var ids=(active.IsDefault?_model?.Zones.Select(z=>z.ZoneId):active.ZoneIds)
            ?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        var candidates=_plan.Systems.Dhw.Where(x=>x.Data is not null && x.Data.ZoneIds.Any(z=>ids.Contains(z.Value)))
            .Select(x=>x.Data!).ToArray();
        if(candidates.Length==0)return null;
        var rows=candidates.Select(x=>x.AuthoredLossInput).ToArray();
        if(rows.All(x=>x is not null))
        {
            // A single resolved row may serve many zones. Homogeneous separate rows are also
            // safe, but mixed physical systems must never be displayed as a single value.
            var first=rows[0]! with { Source=string.Empty, ProjectDeclaredAndValidated=false };
            if(rows.All(x=> x is not null && x with { Source=string.Empty, ProjectDeclaredAndValidated=false } == first))
                return rows[0];
            return null;
        }
        if(candidates.Length>1)return null;
        var row=candidates[0].AuthoredLossInput;
        if(row is not null)return row;
        var heating=_plan.Systems.Heating.FirstOrDefault(x=>x.Data is not null &&
            x.Data.ZoneIds.Any(z=>ids.Contains(z.Value)))?.Data;
        return heating is not null && H5056DhwLossCatalog.TryResolve(heating.ResolvedPreset,out var source) ? source : null;
    }
    private static string CombineH5056<T>(IEnumerable<T> rows, Func<T,string> selector)
    {
        // The H5056-2 fixture is intentionally incomplete for some real generator families.
        // A missing normative row must be reported, not allowed to crash the GH canvas UI.
        var values=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in rows)
        {
            try { values.Add(selector(row)); }
            catch(InvalidOperationException) { values.Add("H5056 input not source-closed"); }
            catch(ArgumentOutOfRangeException) { values.Add("H5056 input not source-closed"); }
            if(values.Count>1)return "Varies by zone";
        }
        return values.Count==0?"No resolved H5056 source":values.First();
    }
    private string HeatingSourceValue(string key)
    {
        var defs=ActiveHeatingDefinitions();
        return key switch
        {
            "HeatingAccounting"=>CombineH5056(defs,d=>
                PhysicalSystemUiCatalog.Human(H5056ResolvedHeatingEquipment.Emission(d).HeatingCostAccountingType.ToString())),
            "HeatingPipeInsulation"=>CombineH5056(defs,d=>
                PhysicalSystemUiCatalog.PipeInsulationLabel(H5056ResolvedHeatingEquipment.Distribution(d).DistributionInsulation)),
            "HeatingBranchInsulation"=>CombineH5056(defs,d=>
                PhysicalSystemUiCatalog.PipeInsulationLabel(H5056ResolvedHeatingEquipment.Distribution(d).BranchInsulation)),
            "HeatingFittingsInsulated"=>CombineH5056(defs,d=>
            {
                var r=H5056ResolvedHeatingEquipment.Distribution(d);
                return r.DistributionFittingsInsulated==r.RiserFittingsInsulated && r.RiserFittingsInsulated==r.BranchFittingsInsulated
                    ? (r.DistributionFittingsInsulated?"Insulated":"Not insulated") : "Mixed by pipe section";
            }),
            "HeatingFlowDesign" or "HeatingReturnDesign"=>CombineH5056(defs,d=>
            {
                var row=H5056ResolvedHeatingEquipment.Distribution(d);
                return $"{(key=="HeatingFlowDesign"?row.DesignFlowTemperatureCelsius:row.DesignReturnTemperatureCelsius):0.###} °C";
            }),
            "HeatingGeneratorEfficiency"=>CombineH5056(defs,d=>
            {
                if(d.Overrides?.GeneratorEfficiencyAtFullLoad is { } eta)return $"{eta:0.###} · authored η";
                var cls=d.GeneratorClassification;
                if(cls?.HeatPumpSourceSinkFamily is not null)return "COP / f0 route · not boiler η";
                if(TemperatureCurveAuthoring.ResolveDeclaredBoiler(cls) is { } resolved)
                    return $"{resolved.EfficiencyAtFullLoad:0.###} · H5056 §18 {resolved.Row.SourceRowId}";
                if(cls?.IndependentProductionGenerator==true)
                    return "Generator §18 type/year/power unresolved · fixture η not applicable";
                var source=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(d.Preset));
                return $"{source.GeneratorEfficiencyAtFullLoad:0.###} · H5056 preset η";
            }),
            "HeatingHeatPumpF0"=>CombineH5056(defs,d=>
            {
                if(d.GeneratorClassification?.HeatPumpSourceSinkFamily is not { } family)return "Not applicable · non-electric-HP generator";
                if(d.Overrides?.HeatPumpThermodynamicQualityFactor is { } v)return $"{v:0.###} · authored f0";
                if(d.GeneratorClassification?.ConstructionYear is not { } year)return "Construction year required for Table 41";
                return $"{H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family,H5056HeatPumpTable41.PeriodFromConstructionYear(year)):0.###} · H5056 Table 41";
            }),
            _=>"No resolved H5056 source"
        };
    }
    private EawCoolingSystemData[] ActiveCoolingData()
    {
        var a=ActiveSystemState();
        if(a is null || _plan?.Systems is null || _plan.IsPlaceholder)return Array.Empty<EawCoolingSystemData>();
        var ids=(a.IsDefault?_model?.Zones.Select(z=>z.ZoneId):a.ZoneIds)
            ?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        return _plan.Systems.Cooling.Where(x=>x.Data is not null && x.Data.ZoneIds.Any(z=>ids.Contains(z.Value)))
            .Select(x=>x.Data!).ToArray();
    }
    private EawRltSystemData[] ActiveRltData()
    {
        var a=ActiveSystemState();
        if(a is null || _plan?.Systems is null || _plan.IsPlaceholder)return Array.Empty<EawRltSystemData>();
        // Air-handling definitions in this plan can serve multiple zones. Never report them as annual electricity.
        var ids=(a.IsDefault?_model?.Zones.Select(z=>z.ZoneId):a.ZoneIds)
            ?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        return _plan.Systems.Rlt.Where(x=>x.Data is not null && x.Data.ZoneIds.Any(z=>ids.Contains(z.Value)))
            .Select(x=>x.Data!).ToArray();
    }
    private IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingDefinition[] ActiveLightingData()
    {
        var a=ActiveSystemState();
        if(a is null || _plan?.Systems is null || _plan.IsPlaceholder)
            return Array.Empty<IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingDefinition>();
        var ids=(a.IsDefault?_model?.Zones.Select(z=>z.ZoneId):a.ZoneIds)
            ?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        return _plan.Systems.Lighting.Where(x=>x.Definition is not null && ids.Contains(x.Definition.H5059.ZoneId.Value))
            .Select(x=>x.Definition!.H5059).ToArray();
    }
    private string CoolingSourceValue(string key)
    {
        var rows=ActiveCoolingData();
        return key switch
        {
            "CoolingEmission"=>CombineH5056(rows,x=>x.CoreDefinition.StaticCoolingSystem==IVANCALC.Eaw.Normative.At2025.H5058_1.H5058StaticCoolingSystemKind.None
                ?x.CoreDefinition.CoolingTopology==H5058CoolingTopology.RltOnly?"AHU cooling coil":"Emitter not specified by supply preset; choose terminal"
                :$"{x.CoreDefinition.StaticCoolingSystem} · ηem={x.CoreDefinition.EmissionEfficiency:0.###}"),
            "CoolingDistribution"=>CombineH5056(rows,x=>$"{x.Distribution?.DistributionTypeId??x.CoreDefinition.CoolingTopology.ToString()} · ηdist={x.CoreDefinition.DistributionEfficiency:0.###}"),
            "CoolingPreset"=>CombineH5056(rows,x=>$"{x.CoreDefinition.SystemKind} · {x.CoreDefinition.FinalEnergyCarrier}"),
            "CoolingGenerationEer"=>CombineH5056(rows,x=>x.Generator.DeclaredEerOrCop is { } eer
                ?$"EER/COP {eer:0.###} · declared":x.CoreDefinition.UseNormativeGenerationDefaults
                    ?"H5058 normative EER/COP from machine and operating point"
                    :$"EER {x.CoreDefinition.GenerationEnergyEfficiencyRatio:0.###} · input"),
            _=>"No resolved H5058 source"
        };
    }
    private string VentSourceValue(string key)
    {
        var rows=ActiveRltData();
        return key switch
        {
            "VentRecovery"=>CombineH5056(rows,x=>$"{x.HeatRecoveryKind}; ηT {(x.HeatRecoveryFraction?.ToString("0.###")??"normative")}; ηX {(x.MoistureRecoveryFraction?.ToString("0.###")??"normative")}"),
            "VentFans"=>CombineH5056(rows,x=>$"SFP supply {(x.SupplySpecificFanPower?.ToString("0.###")??"normative")}, extract {(x.ExtractSpecificFanPower?.ToString("0.###")??"normative")}"),
            "VentAirflow"=>CombineH5056(rows,x=>x.DesignAirFlowCubicMetresPerHour is { } air?$"{air:0.###} m³/h · H5057 input":"Profile-derived airflow · needs hourly operation"),
            "VentPreset"=>CombineH5056(rows,x=>$"{x.SystemKind} / {x.Conditioning}"),
            _=>"No resolved H5057 RLT input"
        };
    }
    private string LightingSourceValue(string key)
    {
        var rows=ActiveLightingData();
        return key switch
        {
            "LightingMethod"=>CombineH5056(rows,x=>x.Method.ToString()),
            "LightingLuminaire"=>CombineH5056(rows,x=>x.LuminaireType.ToString()),
            "LightingLamp"=>CombineH5056(rows,x=>x.LampType.ToString()),
            "LightingOccupancy"=>CombineH5056(rows,x=>x.OccupancyControl.ToString()),
            "LightingConstant"=>CombineH5056(rows,x=>x.ConstantLightSystem.ToString()),
            "LightingEmergency"=>CombineH5056(rows,x=>x.EmergencyLighting?"ON":"OFF"),
            "LightingPower"=>CombineH5056(rows,x=>x.SpecificConnectedLightingPowerWattsPerSquareMetre is { } power
                ?$"{power:0.###} W/m² · declared":"H5059 Tables 2–3; rated power derived by lighting solver"),
            _=>"No resolved H5059 source"
        };
    }
    private static string H5056DhwLength(H5056DhwLossInput row,H5056DhwPipeSection section,double? actual)
    {
        if(actual.HasValue)return $"{actual.Value:0.###} m · declared";
        if(section != H5056DhwPipeSection.Branch && !row.DistributionAndRiserApplicable)return "0 m · local DHW";
        if((section is H5056DhwPipeSection.CirculationDistribution or H5056DhwPipeSection.CirculationRiser) && !row.HasCirculation)
            return "0 m · no circulation";
        if(row.GrossFloorAreaPerSystemSquareMetres is not { } bgf)return "H5056 default length · reference BF required";
        var bf=0.8*bgf; // same H5056DhwLossCalculator convention for an explicit BGF/system
        var length=H5056DhwLossCatalog.DefaultLengthMetres(bf,section,row.UsageCategory);
        return $"{length:0.###} m/system · H5056 Table 6, BGF={bgf:0.#} m²/system";
    }
    private string DhwSourceValue(string key)
    {
        var row=ActiveDhwLossInput();
        if(row is null)return "No unique resolved H5056 DHW source";
        return key switch
        {
            "DhwFitting"=>PhysicalSystemUiCatalog.Human(row.FittingType.ToString()),
            "DhwAccounting"=>PhysicalSystemUiCatalog.Human(row.AccountingType.ToString()),
            "DhwDistributionLocation"=>PhysicalSystemUiCatalog.Human(row.DistributionLocation.ToString()),
            "DhwInsulation"=>PhysicalSystemUiCatalog.PipeInsulationLabel(row.DistributionInsulation),
            "DhwBranchMaterial"=>PhysicalSystemUiCatalog.Human(row.BranchMaterial.ToString()),
            "DhwDistributionLength"=>H5056DhwLength(row,H5056DhwPipeSection.Distribution,row.DistributionLengthMetres),
            "DhwRiserLength"=>H5056DhwLength(row,H5056DhwPipeSection.Riser,row.RiserLengthMetres),
            "DhwBranchLength"=>H5056DhwLength(row,H5056DhwPipeSection.Branch,row.BranchLengthMetres),
            "DhwCirculationDistributionLength"=>H5056DhwLength(row,H5056DhwPipeSection.CirculationDistribution,row.CirculationDistributionLengthMetres),
            "DhwCirculationRiserLength"=>H5056DhwLength(row,H5056DhwPipeSection.CirculationRiser,row.CirculationRiserLengthMetres),
            "DhwCirculation"=>row.HasCirculation?"Installed":"Not installed",
            "DhwStorageType"=>PhysicalSystemUiCatalog.Human(row.StorageType.ToString()),
            "DhwStorageVolume"=>row.StorageVolumeLitres is { } l?$"{l:0.###} l · actual":"H5056 storage sizing · requires BF",
            "DhwStorageLocation"=>PhysicalSystemUiCatalog.Human(row.StorageLocation.ToString()),
            "DhwConnectionsInsulated"=>row.StorageConnectionsInsulated?"Insulated":"Not insulated",
            _=>"H5056 source"
        };
    }
    /// <summary>Display-only trace of the effective H5056/H5057/H5058/H5059 input.
    /// The editor never estimates annual kWh from a tooltip or from a disconnected formula.</summary>
    internal (string Effect,string Value,string Calculation) SystemCalculationEffect(string workspace,string key)
    {
        static (string,string,string) Cell(string effect,string val,string calc)=>(effect,val,calc);
        static string Num(double? v,string unit="")=>v.HasValue?$"{v.Value:0.###}{unit}":"H5056 source / pending";
        if(key=="Ref15b3Hf2Dhw")return Cell("Physical potable demand","Explicit litres or selected daily usage profile; optional external pipe","Hourly shared generator priority; monthly normative demand unchanged. External circulation requires explicit separate loop and pump; no storage.");
        if(key is ("HeatingEmitterPower" or "CoolingEmitterPower"))
            return Cell("Unified hourly emitter delivery ceiling", "Always used in HOURLY_EPW when installed", "Not installed: 0 W. No rated value: 1,000,000 W per zone (numerical default, not a generator rating). Declared W or W/m² limits the ISO 52016 thermal delivery. Draft controllers remain unexecuted.");
        if(key.StartsWith(EquipmentActionKeys.HourlyZoneServicePrefix,StringComparison.Ordinal))return Cell("ISO 52016 hourly delivery ceiling","Local zone override of System Set default","No generator nameplate or monthly capacity effect.");
        if(key.StartsWith(EquipmentActionKeys.ZoneServicePrefix,StringComparison.Ordinal))return Cell("Canonical zone service","Existing physical/functional authority","No duplicated plant or numerical admission.");
        if(key.StartsWith(EquipmentActionKeys.BuildingPropertyLinkPrefix,StringComparison.Ordinal))return Cell("Canonical Building property editor","Same resolved owner; no additional equipment","Direct link to the qualified Auto / Override / Effective table. Original raw controls remain for unresolved or ambiguous ownership.");
        if(key.StartsWith(EquipmentActionKeys.BuildingEquipmentEditorPrefix,StringComparison.Ordinal))return Cell("Canonical installed monthly owner",CanSaveBuildingEquipment?"Local authoring / inspection":"Inspection only — resolve or disconnect competing inputs", "Building editor is independent of active zone and System Set; retains existing operator admission and all legacy fields.");
        if(key=="InstalledMonthlyEquipment")return Cell("Monthly H5056 installed equipment — existing Calculate route",
            string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)?"No saved owner":"Saved typed owner",
            "One building-level monthly owner: single-zone installed equipment, fuel cell or supported shared plant. Same existing typed operators as connected inputs; no simultaneous owners. Admission remains source-specific.");
        if(key==EquipmentActionKeys.EquipmentAdmission)return Cell("Calculation admission — explicit exclusion only",_plan?.EquipmentAdmissionSnapshot?.Status??"Resolve Zone Manager",string.Join("; ",(_plan?.EquipmentAdmissionSnapshot?.CanonicalDraft?.Issues??_plan?.EquipmentAdmissionSnapshot?.Issues??Array.Empty<string>()).Concat((_plan?.EquipmentAdmissionSnapshot?.UnexecutedSettings??Array.Empty<EquipmentAdmission.Setting>()).Select(x=>x.SetId+": "+x.Key+" not executed"))));
        var a=ActiveSystemState();
        if(a is null)return ("—","—","—");
        if(key.StartsWith(EquipmentActionKeys.EmitterCircuitFamilyPrefix,StringComparison.Ordinal))
            return Cell("Configuration only — NOT admitted to Calculate", "R7F2 terminal/circuit authoring", "Rated W is per zone instance. Design water temperatures are not solved operating temperatures. Existing single-emitter source path remains authoritative; independent control and hydraulic/thermal integration are pending. Enable threshold is below the specified temperature for heating and above it for cooling; it is distinct from the active control setpoint. The threshold logic is not executed.");
        if(key.StartsWith(EquipmentActionKeys.StorageFamilyPrefix,StringComparison.Ordinal))
            return Cell("R7E research storage authoring only","NOT admitted to accepted Calculate",
                "These shared physical tank inputs and links do not replace the accepted hourly/national storage source contracts.");
        if(key==EquipmentActionKeys.GeneratorPlantOverview || key==EquipmentActionKeys.GeneratorAdmission || key.StartsWith(EquipmentActionKeys.GeneratorFamilyPrefix,StringComparison.Ordinal))
            return Cell("R7C research plant authoring only","NOT admitted to accepted Calculate",
                "The shared Generator table edits one validated research physical plant. " +
                "Existing accepted hourly and national H505x source contracts remain authoritative. " +
                "Generator operating points require source evidence; map extrapolation is prohibited.");
        // Both Heating and Cooling use the same source-exact Info semantics.
        if(key is "HeatingSupplyCurve" or "CoolingSupplyCurve")
            return Cell("Configuration only — NOT admitted to Calculate",SupplyCurveSummary(workspace),
                "Piecewise linear between outdoor-temperature points; endpoint clamp outside range. No supply/return, flow, dew-point or plant capacity constraints are solved by this table. Existing accepted source control is unchanged.");
        if(key=="HeatingBoilerSourceMetadata")return Cell("H5056 §18 selector dependencies",BoilerSourceMetadata(),
            "Nominal Pn is separate from maximum available thermal output. Standard generic preset assumes NEW 2025 equipment and auto sizing after load calculation; actual installed year and nominal Pn require the existing explicit generator source authoring route. No placeholder efficiency is injected.");
        if(key is "HeatingSupplyControl" or "HeatingPumpControl")
            return Cell("UI authoring only", "Native circuit source remains authoritative",
                "These selectors do not override the accepted hourly heating curve or physical pump inventory. " +
                "H5056 design/pipe inputs remain separately source-owned.");
        if(workspace is "Heating" or "Cooling")
        {
            if(key.EndsWith("EmitterConvective",StringComparison.Ordinal))
                return Cell("Radiative = 100% minus convective; validated 0..100%",
                    "UNI EN ISO 52016-1:2018 draft NA.11 / generic ISO fallback",
                    "Authoring template only. Current physical hourly materializer still has 40% convective fallback; the new fraction is NOT dispatched until separately qualified.");
            if(key.EndsWith("EmitterPower",StringComparison.Ordinal))
                return Cell("Single rated-power input, selectable W or W/m²", "W / W/m²",
                    "For radiator density the reference is conditioned zone floor area; for embedded surface systems it is active emitter area. No canonical capacity or HVAC dispatch is claimed until reference area and physical contract binding are qualified.");
            if(key.EndsWith("EmitterReference",StringComparison.Ordinal)||key.EndsWith("EmitterExponent",StringComparison.Ordinal))
                return Cell("Rated reference temperatures and characteristic", "Engineering template / manufacturer source required",
                    "Reference conditions are not hourly imposed supply/return temperatures. Physical C.4 requires its separate complete admitted contract.");
            if(key.EndsWith("EmitterSensor",StringComparison.Ordinal)||key.EndsWith("EmitterControl",StringComparison.Ordinal)||
               key.EndsWith("EmitterActuator",StringComparison.Ordinal)||key.EndsWith("EmitterPBand",StringComparison.Ordinal)||
               key.EndsWith("EmitterIntegralMinutes",StringComparison.Ordinal)||key.EndsWith("EmitterHysteresis",StringComparison.Ordinal))
                return Cell("Room air / operative sensor and on-off / P / PI algorithm", "Editable UI; physical dispatch pending",
                    "Frozen Zone Manager source state only; NOT yet coupled into the hourly HVAC controller or national control-loss classification.");
            if(key.EndsWith("EmitterCircuit",StringComparison.Ordinal)||key.EndsWith("EmitterSetpoint",StringComparison.Ordinal))
                return Cell("Read-only linked owner", "Distribution / Functional",
                    "Distribution owns the available supply temperature; Functional owns the temperature schedule. No duplicated schedule is authored.");
        }
        if(workspace=="Heating")
        {
            var zoneIds=(a.IsDefault ? _model?.Zones.Select(z=>z.ZoneId) : a.ZoneIds)?.ToHashSet(StringComparer.Ordinal)
                ?? new HashSet<string>(StringComparer.Ordinal);
            var defs=_plan?.Systems?.Heating.Where(h=>h.Data is not null)
                .SelectMany(h=>h.Data!.CoreDefinitions)
                .Where(d=>zoneIds.Contains(d.ZoneId.Value)).ToArray();
            string EmissionMetric(Func<H5056HeatingEmissionInput,double> metric)
            {
                if(defs is null||defs.Length==0)return "Pending resolution";
                var values=new List<double>();
                foreach(var d in defs)
                {
                    try {values.Add(metric(H5056ResolvedHeatingEquipment.Emission(d)));}
                    catch(InvalidOperationException){return "Not supported for preset";}
                }
                return values.All(v=>Math.Abs(v-values[0])<1e-10)
                    ?$"{values[0]:0.###} W/m²":"Varies by zone";
            }
            if(key.EndsWith("EmitterConvective",StringComparison.Ordinal))
                return Cell("Radiative = 100% − convective; validated 0..100%",
                    "UNI EN ISO 52016-1:2018 draft NA.11 / fallback ISO 52016",
                    "Template fraction is authored in Zone Manager; CURRENT R6 hourly solver still uses its separately owned 40% convective default. Do not claim coupling until physical admission qualification.");
            if(key.EndsWith("EmitterPower",StringComparison.Ordinal))
                return Cell("One editable rated thermal capacity", "W or W/m² (single number)",
                    "For W/m², reference area must be chosen by type (radiator: zone floor; embedded: active surface). UI-stored rating is NOT an accepted HVAC limit until frozen source dispatch is connected and qualified.");
            if(key.EndsWith("EmitterReference",StringComparison.Ordinal)||key.EndsWith("EmitterExponent",StringComparison.Ordinal))
                return Cell("Emitter rating reference point", "Manufacturer / EN 442 where applicable",
                    "Reference temperatures and exponent are UI-authored; the separate Annex C.4 passport remains the ONLY accepted physical emitter contract in this candidate.");
            if(key.EndsWith("EmitterSensor",StringComparison.Ordinal)||key.EndsWith("EmitterControl",StringComparison.Ordinal)||
               key.EndsWith("EmitterActuator",StringComparison.Ordinal)||key.EndsWith("EmitterPBand",StringComparison.Ordinal)||
               key.EndsWith("EmitterIntegralMinutes",StringComparison.Ordinal)||key.EndsWith("EmitterHysteresis",StringComparison.Ordinal))
                return Cell("Proposed physical control algorithm", "Zone Manager authoring only",
                    "On/Off/P/PI, sensor and actuator settings are persisted, but NO hourly controller binding is admitted in R7A. Existing H5056 monthly control classification remains independently source-resolved.");
            if(key.EndsWith("EmitterCircuit",StringComparison.Ordinal)||key.EndsWith("EmitterSetpoint",StringComparison.Ordinal))
                return Cell("Read-only system ownership", "Linked to Distribution / Functional",
                    "The emulator does not create a second supply-temperature schedule or a second room setpoint source.");
            if(key.StartsWith("HeatingC4",StringComparison.Ordinal))
                return Cell("EN15316-1 Annex C.4 passport input",
                    a.HeatingC4Mode=="OFF" ? "OFF — not used" :
                    key=="HeatingC4Mode"?"ON_OFF — awaiting complete equipment data":
                    "Static only — hourly coupling deferred to Stage 3B",
                    "Explicit frozen Zone Manager values, no H5056 exponent substitution, no room heat computed in Stage 3A");
            return key switch
            {
                "HeatingEmission"=>Cell("Emitter loss qH,Ab",
                    EmissionMetric(e=>H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(e.EmitterType)),
                    "H5056 Tab.23; qH,Ab × A × t"),
                "HeatingControl"=>Cell("Control loss qH,Reg",
                    EmissionMetric(e=>H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(e.RoomControlType)),
                    "H5056 Tab.22; qH,Reg × A × t"),
                "HeatingAccounting"=>Cell("Accounting qH,Abrechnung",
                    EmissionMetric(e=>H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(e.HeatingCostAccountingType)),
                    "H5056 Tab.24; q × reference BF × hours"),
                "HeatingDistribution"=>Cell("Pipe lengths Ld/Ls/Lb",CombineH5056(defs??Array.Empty<H5056HeatingDhwDefinition>(),d=>
                    d.HeatingDistributionAuthoring is { } p && (p.DistributionLengthMetres.HasValue||p.RiserLengthMetres.HasValue||p.BranchLengthMetres.HasValue)
                    ? $"{p.DistributionLengthMetres?.ToString("0.#")??"auto"}/{p.RiserLengthMetres?.ToString("0.#")??"auto"}/{p.BranchLengthMetres?.ToString("0.#")??"auto"} m"
                    : "Table 26: L(BF,N,emitter) · BF not in authoring"),
                    "H5056 Table 26 for lengths; Eq.66–70 for monthly pipe losses"),
                "HeatingPipeInsulation"=>Cell("Pipe insulation δ/d",a.HeatingPipeInsulation=="TEMPLATE"
                    ?HeatingSourceValue("HeatingPipeInsulation"):PhysicalSystemUiCatalog.PipeInsulationLabel(a.HeatingPipeInsulation),
                    "H5056 Tables 27–28; pipe qL and equivalent-length factor fL"),
                "HeatingBranchInsulation"=>Cell("Branch pipe insulation δ/d",a.HeatingBranchInsulation=="TEMPLATE"
                    ?HeatingSourceValue("HeatingBranchInsulation"):PhysicalSystemUiCatalog.PipeInsulationLabel(a.HeatingBranchInsulation),
                    "H5056 Tables 27–28; independent branch insulation override"),
                "HeatingFittingsInsulated"=>Cell("Heating pipe fittings insulation",HeatingSourceValue("HeatingFittingsInsulated"),"H5056 Table 28; explicit override for all heating pipe sections"),
                "HeatingPreset"=>Cell("Energy carrier / generation",SystemPresetCatalog.DisplayName(a.Heating),"H5056 §9; E = Qgen / η or COP"),
                "HeatingGeneratorMaxAvailable"=>Cell("Declared maximum available thermal output [kW]",
                    a.HeatingGeneratorMaxAvailable.HasValue?$"{a.HeatingGeneratorMaxAvailable:0.###} kW":
                    "Not declared · no maximum inferred from rated power",
                    "Capacity constraint at design operating point; HP temperature-dependent rating curve and source dispatch are Calculate-owned"),
                "HeatingGeneratorEfficiency"=>Cell("Full-load efficiency η",a.HeatingGeneratorEfficiency.HasValue
                    ?Num(a.HeatingGeneratorEfficiency):HeatingSourceValue("HeatingGeneratorEfficiency"),"H5056 §9, boiler/default route; HP uses COP instead"),
                "HeatingHeatPumpF0"=>Cell("HP thermodynamic f0",a.HeatingHeatPumpF0.HasValue
                    ? $"{a.HeatingHeatPumpF0:0.###}"
                    : defs is null || defs.Length==0 ? "Pending H5056 resolution"
                    : string.Join(" / ",defs.Select(d=>
                        {
                            var g=d.GeneratorClassification;
                            var factor=g?.HeatPumpSourceSinkFamily is { } family && g?.ConstructionYear is { } year
                                ? H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family,H5056HeatPumpTable41.PeriodFromConstructionYear(year))
                                : (double?)null;
                            return factor.HasValue?factor.Value.ToString("0.###"):"requires HP source/age";
                        }).Distinct(StringComparer.Ordinal).Take(3)),
                    "H5056 Tab.41–45; f0 × Carnot COP"),
                "HeatingStorageVolume"=>Cell("Storage test loss qB (not annual QH,WS)",
                    CombineH5056(defs??Array.Empty<H5056HeatingDhwDefinition>(),d=>
                    {
                        if(!H5056HeatingStorageCatalog.TryResolve(d.Preset,d.HeatingStorageAuthoring,out var store))
                            return "No registered H5056 heating store · volume alone cannot create one";
                        var volume=a.HeatingStorageVolume??store.ExplicitVolumeLitres;
                        return volume.HasValue?$"{H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(store.AgeClass,volume.Value):0.###} kWh/day · test conditions": "Sizing needs generator kW";
                    }),"H5056 Eq.71–72; annual QH,WS also requires operating days, temperatures"),
                _=>Cell("Calculation-bound", "H5056", "See resolved H5056 model")
            };
        }
        if(key is "HeatingSupplyControl" or "HeatingPumpControl" || key.StartsWith("CoolingFlowDesign",StringComparison.Ordinal)
            || key.StartsWith("CoolingReturnDesign",StringComparison.Ordinal)
            || key.StartsWith("CoolingDistributionLength",StringComparison.Ordinal)
            || key.StartsWith("CoolingRiserLength",StringComparison.Ordinal)
            || key.StartsWith("CoolingBranchLength",StringComparison.Ordinal)
            || key.StartsWith("CoolingPipeInsulation",StringComparison.Ordinal)
            || key.StartsWith("CoolingDistributionLocation",StringComparison.Ordinal)
            || key.StartsWith("CoolingRiserLocation",StringComparison.Ordinal)
            || key.StartsWith("CoolingSupplyControl",StringComparison.Ordinal)
            || key.StartsWith("CoolingPumpControl",StringComparison.Ordinal)
            || key.StartsWith("CoolingCondensationProtection",StringComparison.Ordinal)
            || key.StartsWith("CoolingExternalPipeAmbient",StringComparison.Ordinal))
            return Cell("UI authoring only", "Not connected to accepted hourly source",
                "Design intent / metadata only; no unqualified pump, cooling pipe or condensation model is generated. " +
                "Source-exact calculation requires a frozen physical equipment/connection contract. Cooling normative scope: H5058; heating distribution scope: H5056 and EN15316-3.");
        if(workspace=="Cooling")return key switch
        {
            "CoolingPreset"=>Cell("Cooling supply / final energy",CoolingSourceValue("CoolingPreset"),"H5058 generation route; district supply is not a room emitter"),
            "CoolingEmission"=>Cell("Emission efficiency ηem",CoolingSourceValue("CoolingEmission"),"H5058: Qgenerator = Qroom / (ηem · ηdist); equipment-specific emission"),
            "CoolingDistribution"=>Cell("Distribution efficiency ηdist",CoolingSourceValue("CoolingDistribution"),"H5058: distribution losses, static/RLT pump auxiliaries"),
            "CoolingGenerationEer"=>Cell("Generator EER/COP",CoolingSourceValue("CoolingGenerationEer"),"H5058 generator machine, part load and heat rejection; not applicable to district supply as local EER"),
            _=>Cell("H5058", "No resolved value", "Use project H5058 physical route")
        };
        if(workspace=="Ventilation")return key switch
        {
            "VentRecovery"=>Cell("Temperature and moisture recovery",a.VentHeatRecoveryTemperatureEfficiency.HasValue||a.VentHeatRecoveryMoistureEfficiency.HasValue
                ?$"ηT {(a.VentHeatRecoveryTemperatureEfficiency?.ToString("0.###")??"source")}; ηX {(a.VentHeatRecoveryMoistureEfficiency?.ToString("0.###")??"source")}":VentSourceValue(key),"H5057: supply-air heat/moisture recovery; annual demand needs airflow and operation"),
            "VentFans"=>Cell("Supply / extract SFP",a.VentSupplySfp.HasValue||a.VentExtractSfp.HasValue?$"{(a.VentSupplySfp?.ToString("0.###")??"source")} / {(a.VentExtractSfp?.ToString("0.###")??"source")}":VentSourceValue(key),"H5057: Efan = Σ(Vdot × SFP × operating hours)"),
            "VentAirflow"=>Cell("Design mechanical airflow",a.VentDesignAirflow.HasValue?$"{a.VentDesignAirflow:0.###} m³/h":VentSourceValue(key),"H5057: air volume, profile runtime and coverage"),
            "VentPreset"=>Cell("Ventilation kind",VentSourceValue(key),"H5057 heating / fan demand"),
            "BuildingN50"=>Cell("Building airtightness n50",_buildingN50Override.HasValue?$"{_buildingN50Override:0.###} 1/h":"Source-defined airtightness; not 1.0 without evidence", "B8110 infiltration; n50 must come from building shell"),
            "VentBypass"=>Cell("Summer bypass",a.VentSummerBypass?.ToString()??"Provider-defined", "H5057 bypass: changes heat recovery in summer"),
            "VentTreatment"=>Cell("Air treatment",a.VentAirTreatmentMode,"H5057 supply-air heating/cooling/humidification"),
            "VentGhe"=>Cell("Ground HX corrections",$"H {a.VentGroundHeatExchangerHeating:0.###} / C {a.VentGroundHeatExchangerCooling:0.###}","H5057 supply temperature correction"),
            _=>Cell("H5057", "No resolved value", "Inspect RLT authoring and schedules")
        };
        if(workspace=="Lighting")return key switch
        {
            "LightingPower"=>Cell("Specific connected lighting power",a.LightingPower.HasValue?$"{a.LightingPower:0.###} W/m²":LightingSourceValue(key),"H5059 Tables 2–3; yearly BelEB after control/daylight/usage"),
            "LightingOccupancy"=>Cell("Occupancy control",a.LightingOccupancy!="ManualOnOff"?a.LightingOccupancy:LightingSourceValue(key),"H5059 Table 4; reduces operating hours"),
            "LightingConstant"=>Cell("Constant-light control",a.LightingConstant!="NonDimmable"?a.LightingConstant:LightingSourceValue(key),"H5059 Table 5; daylight and maintenance factors"),
            "LightingDimming"=>Cell("Dimming available?",a.LightingDimmingAvailable?"YES":"NO", "Physical capability · no dimming by default; independent from H5059 FC"),
            "LightingDeskModel"=>Cell("Work-plane lux calibration",string.IsNullOrWhiteSpace(a.LightingDeskModelJson)?"Not defined · lux model HOLD":"SOURCE-DEFINED", "ISO 52016-3 simplified Eq.(2)/(4); window/tau-v/geometry and luminaire full-output lux"),
            "LightingLuminaire"=>Cell("Luminaire performance",LightingSourceValue(key),"H5059 Table 2; required connected power"),
            "LightingLamp"=>Cell("Lamp efficacy",LightingSourceValue(key),"H5059 Table 3; required connected power"),
            "LightingMethod"=>Cell("Lighting calculation method",LightingSourceValue(key),"H5059: FastTrack / Benchmark / Declared"),
            "LightingEmergency"=>Cell("Emergency standby",LightingSourceValue(key),"H5059: emergency-lighting electricity"),
            _=>Cell("H5059", "No resolved input", "H5059 lighting model")
        };
        if(workspace=="DHW")return key switch
        {
            "DhwFitting"=>Cell("Fitting loss qTW,WA",ActiveDhwLossInput() is { } fitting
                ?$"{H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(fitting.FittingType):0.###} W/m²":"No resolved source", "H5056 Table 4; loss × BF × time"),
            "DhwAccounting"=>Cell("Accounting loss qTW,WA",ActiveDhwLossInput() is { } accounting
                ?$"{H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(accounting.AccountingType):0.###} W/m²":"No resolved source", "H5056 Table 5; loss × BF × time"),
            "DhwDistributionLength" or "DhwRiserLength" or "DhwBranchLength"
              or "DhwCirculationDistributionLength" or "DhwCirculationRiserLength"=>Cell("Pipe length",
                key switch {
                    "DhwDistributionLength" when a.DhwDistributionLength.HasValue=>Num(a.DhwDistributionLength," m · override"),
                    "DhwRiserLength" when a.DhwRiserLength.HasValue=>Num(a.DhwRiserLength," m · override"),
                    "DhwBranchLength" when a.DhwBranchLength.HasValue=>Num(a.DhwBranchLength," m · override"),
                    "DhwCirculationDistributionLength" when a.DhwCirculationDistributionLength.HasValue=>Num(a.DhwCirculationDistributionLength," m · override"),
                    "DhwCirculationRiserLength" when a.DhwCirculationRiserLength.HasValue=>Num(a.DhwCirculationRiserLength," m · override"),
                    _=>DhwSourceValue(key)
                },"H5056 Tab.6–15; L × qL × ΔT × t"),
            "DhwInsulation"=>Cell("Pipe insulation δ/d",a.DhwInsulation=="TEMPLATE"
                ?DhwSourceValue("DhwInsulation"):PhysicalSystemUiCatalog.PipeInsulationLabel(a.DhwInsulation),
                "H5056 Tables 6–15; qL depends also on diameter and fittings"),
            "DhwStorageVolume"=>Cell("Storage standing loss / daily test value",ActiveDhwLossInput() is { } dhwStore
                ?(dhwStore.StorageType==H5056DhwStorageType.None?"No DHW storage":
                  (a.DhwStorageVolume??dhwStore.StorageVolumeLitres) is { } volume &&
                    dhwStore.StorageType!=H5056DhwStorageType.MultipleSmallElectric
                    ?$"{H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(dhwStore.StorageType,volume,1):0.###} kWh/day · storage test":"Volume / BF required for test loss")
                :"No resolved source", "H5056 Eq.35–36; monthly loss needs mean temperature and ambient"),
            "DhwMode"=>Cell("DHW energy carrier",a.IsDefault?a.Dhw:a.DhwMode,"H5056 generation / shared HP operation"),
            "DhwCirculation"=>Cell("Circulation operation",a.DhwCirculation?.ToString()??"H5056 source","H5056 circulation heat and pump electricity"),
            _=>Cell("H5056 physical input","Resolved by H5056","H5056 DHW loss/auxiliary chain")
        };
        return Cell("Effect not available","—","—");
    }

    private (string Effect,string Calculation) StaticSystemImpact(string key)
    {
        var snapshot=_plan?.StaticPhysicalSystemSnapshot;
        var suffix=key.Split(':');
        if(snapshot is null || suffix.Length!=4)return ("Static physical property","Derived before Calculate");
        var row=snapshot.Values.FirstOrDefault(v=>v.Service==suffix[1]&&v.Section==suffix[2]&&v.Key==suffix[3]);
        return row is null ? ("Static physical property","Derived before Calculate")
            : (row.Influence,row.Source);
    }

    private IReadOnlyList<SystemParameterRow> StaticSystemRows(string workspace,string section)
    {
        var snapshot=_plan?.StaticPhysicalSystemSnapshot;
        var state=ActiveSystemState();
        if(snapshot is null || state is null || _model is null)return Array.Empty<SystemParameterRow>();
        var ids=(state.IsDefault?_model.Zones.Select(z=>z.ZoneId):state.ZoneIds)
            .ToHashSet(StringComparer.Ordinal);
        var sourceRows=snapshot.Values.Where(x=>x.Service==workspace && x.Section==section &&
            ids.Contains(x.ZoneId)).ToArray();
        var results=new List<SystemParameterRow>();
        foreach(var group in sourceRows.GroupBy(x=>x.Key).OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            var rows=group.ToArray();
            var first=rows[0];
            // Never display a single numeric for mixed-zone ownership unless every value matches.
            var homogeneous=rows.All(x=>string.Equals(x.Display,first.Display,StringComparison.Ordinal) && x.Origin==first.Origin);
            var effective=homogeneous?first.Display:"Varies by zone / system ("+rows.Length+" records)";
            var source=$"{first.Origin} · {first.Source}";
            results.Add(new SystemParameterRow("Static:"+workspace+":"+section+":"+group.Key,
                first.Label,source,effective,"DERIVED",false));
        }
        return results;
    }

    // WP23 R7A: emitter presets are source-labelled engineering defaults, not
    // automatic normative or independently accepted physical heat-transfer models.
    internal static bool IsHydronicEmitter(string service,string emission) => service=="Heating"
        ? emission is "RADIATOR" or "LOW_TEMPERATURE_RADIATOR" or "FLOOR_HEATING" or "SURFACE_HEATING" or "FAN_COIL"
        : emission is "FAN_COIL" or "COOLING_CEILING" or "ACTIVATED_SLAB" or "INDUCTION";

    internal static bool IsRadiatorEmitter(string emission) => emission is "RADIATOR" or "LOW_TEMPERATURE_RADIATOR";

    internal static string EmitterDefaultSubtype(string service,string emission) => emission switch
    {
        "RADIATOR" or "LOW_TEMPERATURE_RADIATOR" => "DOUBLE_PANEL",
        "FLOOR_HEATING" => "EMBEDDED_FLOOR",
        "SURFACE_HEATING" => "EMBEDDED_SURFACE",
        "AIR_HEATING" or "AIR" or "RLT" => "AIR_OUTLET",
        "FAN_COIL" => "FAN_COIL",
        "COOLING_CEILING" => "RADIANT_CEILING",
        "ACTIVATED_SLAB" => "EMBEDDED_SLAB",
        "DIRECT_EXPANSION" => "DX_AIR_UNIT",
        "ROOM_UNIT" => "FAN_ROOM_UNIT",
        "INDUCTION" => "INDUCTION_AIR_UNIT",
        _ => "UNSPECIFIED"
    };

    internal static double EmitterDefaultConvective(string service,string emission,string subtype)
    {
        // UNI EN ISO 52016-1 Italian Annex NA.11 draft, provisional engineering
        // template; the 2025 national annex + 2026 erratum require verification.
        if(service=="Cooling") return emission is "FAN_COIL" or "DIRECT_EXPANSION" or "ROOM_UNIT" or "INDUCTION" or "RLT" or "AIR" ? 1d : .40d;
        return subtype switch
        {
            "SINGLE_PANEL" => .50d,
            "MULTICOLUMN" => .75d,
            "DOUBLE_PANEL" => .70d,
            "NATURAL_CONVECTOR" => .90d,
            "RADIANT_CEILING" => .33d,
            "RADIANT_TUBE" or "LUMINOUS_RADIANT" => .10d,
            "EMBEDDED_FLOOR" or "EMBEDDED_SURFACE" => .50d,
            "AIR_OUTLET" or "FAN_COIL" => 1d,
            _ => .40d // generic ISO 52016 fallback only when subtype unknown
        };
    }

    internal static string EmitterReferenceDefault(string service,string emission)
        => service=="Heating" && IsRadiatorEmitter(emission) ? "75 / 65 / 20 °C" : "Not declared";

    internal static string EmitterDefaultActuator(string service,string emission)
        => IsHydronicEmitter(service,emission)
            ? (service=="Heating"&&IsRadiatorEmitter(emission)?"THERMOSTATIC_VALVE":"MODULATING_VALVE")
            : emission is "AIR_HEATING" or "AIR" or "RLT" ? "AIRFLOW_DAMPER" : "FAN_OR_COMPRESSOR";

    internal void SetEmitterChoice(string key,string value)
    {
        var a=ActiveSystemState();if(a is null)return;
        var service=key.StartsWith("Heating",StringComparison.Ordinal)?"Heating":
            key.StartsWith("Cooling",StringComparison.Ordinal)?"Cooling":string.Empty;
        if(service.Length==0)return;
        var emitter=service=="Heating"?a.HeatingEmission:a.CoolingEmission;
        if (emitter=="TEMPLATE")
        {
            var resolved=service=="Heating"?ResolvedHeatingBaseTemplate()?.Emission:
                PhysicalSystemUiCatalog.TemplateEmission(service,a.Cooling);
            emitter=resolved?.Contains("radiator",StringComparison.OrdinalIgnoreCase)==true?"RADIATOR":
                resolved?.Contains("surface",StringComparison.OrdinalIgnoreCase)==true?"FLOOR_HEATING":
                resolved?.Contains("ceiling",StringComparison.OrdinalIgnoreCase)==true?"COOLING_CEILING":
                resolved??"UNSPECIFIED";
        }
        if(key.EndsWith("EmitterSubtype",StringComparison.Ordinal))
        {
            var allowed=IsRadiatorEmitter(emitter)?new[]{"AUTO","DOUBLE_PANEL","SINGLE_PANEL","MULTICOLUMN","NATURAL_CONVECTOR"}:
                new[]{"AUTO"};
            if(!allowed.Contains(value,StringComparer.Ordinal))return;
            if(service=="Heating")a.HeatingEmitterSubtype=value;else a.CoolingEmitterSubtype=value;
        }
        else if(key.EndsWith("EmitterSensor",StringComparison.Ordinal))
        {
            if(value is not ("AIR" or "OPERATIVE"))return;
            if(service=="Heating")a.HeatingEmitterSensor=value;else a.CoolingEmitterSensor=value;
        }
        else if(key.EndsWith("EmitterControl",StringComparison.Ordinal))
        {
            if(value is not ("ON_OFF" or "P" or "PI"))return;
            if(service=="Heating")a.HeatingEmitterControl=value;else a.CoolingEmitterControl=value;
        }
        else if(key.EndsWith("EmitterActuator",StringComparison.Ordinal))
        {
            var valid=IsHydronicEmitter(service,emitter)
                ?new[]{"AUTO","THERMOSTATIC_VALVE","MODULATING_VALVE","ON_OFF_VALVE"}
                :new[]{"AUTO","FAN_OR_COMPRESSOR","AIRFLOW_DAMPER","ELECTRIC_MODULATION"};
            if(!valid.Contains(value,StringComparer.Ordinal))return;
            if(service=="Heating")a.HeatingEmitterActuator=value;else a.CoolingEmitterActuator=value;
        }
        else return;
        RefreshSelection();
    }

    internal void SetEmitterPower(string service,double? value,string unit)
    {
        var a=ActiveSystemState();if(a is null || service is not ("Heating" or "Cooling") || unit is not ("W" or "W_M2"))return;
        if(value is { } number && (!double.IsFinite(number)||number<0d||number>1e9))return;
        if(service=="Heating"){a.HeatingEmitterPower=value;a.HeatingEmitterPowerUnit=unit;}
        else {a.CoolingEmitterPower=value;a.CoolingEmitterPowerUnit=unit;}
        RefreshSelection();
    }

    internal void SetEmitterReference(string service,string raw)
    {
        var a=ActiveSystemState();if(a is null || service is not ("Heating" or "Cooling"))return;
        var values=raw.Split('/',StringSplitOptions.TrimEntries);
        if(values.Length!=3 || values.Any(x=>!double.TryParse(x,System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out var v)||!double.IsFinite(v)||v< -40d||v>120d))return;
        var ts=values.Select(x=>double.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if(service=="Heating" && !(ts[0]>ts[1] && ts[1]>ts[2]))return;
        if(service=="Cooling" && !(ts[0]<ts[1] && ts[1]<ts[2]))return;
        var normalized=string.Join(" / ",ts.Select(x=>x.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)))+" °C";
        if(service=="Heating")a.HeatingEmitterReference=normalized;else a.CoolingEmitterReference=normalized;
        RefreshSelection();
    }

    internal void ResetEmitterReference(string service)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(service=="Heating")a.HeatingEmitterReference="AUTO";
        else if(service=="Cooling")a.CoolingEmitterReference="AUTO";
        else return;
        RefreshSelection();
    }

    internal void SetEmitterNumeric(string key,double? value)
    {
        var a=ActiveSystemState();if(a is null)return;
        if(value is { } v && (!double.IsFinite(v)||
            (key.EndsWith("EmitterConvective",StringComparison.Ordinal) && (v<0||v>100)) ||
            (!key.EndsWith("EmitterConvective",StringComparison.Ordinal) && (v<=0||v>10000))))return;
        switch(key)
        {
            case "HeatingEmitterExponent":a.HeatingEmitterExponent=value;break;
            case "CoolingEmitterExponent":a.CoolingEmitterExponent=value;break;
            case "HeatingEmitterConvective":a.HeatingEmitterConvective=value.HasValue?value/100d:null;break;
            case "CoolingEmitterConvective":a.CoolingEmitterConvective=value.HasValue?value/100d:null;break;
            case "HeatingEmitterPBand":a.HeatingEmitterPBand=value;break;
            case "CoolingEmitterPBand":a.CoolingEmitterPBand=value;break;
            case "HeatingEmitterIntegralMinutes":a.HeatingEmitterIntegralMinutes=value;break;
            case "CoolingEmitterIntegralMinutes":a.CoolingEmitterIntegralMinutes=value;break;
            case "HeatingEmitterHysteresis":a.HeatingEmitterHysteresis=value;break;
            case "CoolingEmitterHysteresis":a.CoolingEmitterHysteresis=value;break;
            default:return;
        }
        RefreshSelection();
    }

    // WP-23 R7F: supply *available* physical devices to the native checked lists.
    // R7H2 generator contracts are building-wide; storage and circuit links
    // refer to physical IDs rather than duplicated System Set instances.
    internal IReadOnlyList<string> StorageDependentsForGenerator(string generatorId)=>
        (ActivePhysicalStorage()?.Units??[]).Where(t=>
            (t.ChargingGeneratorIds??[]).Contains(generatorId,StringComparer.Ordinal) ||
            string.Equals(t.BoosterGeneratorId,generatorId,StringComparison.Ordinal))
        .Select(t=>t.Id).ToArray();

    internal IReadOnlyList<string> GeneratorDependentsForStorage(string storageId)=>
        DraftPlants().SelectMany(p=>p.Plant.Generators.Where(g=>
            string.Equals(g.DhwStorageId,storageId,StringComparison.Ordinal))
            .Select(g=>g.Id+" (building plant: "+p.SetId+")")).ToArray();

    internal IReadOnlyList<string> KnownPhysicalGeneratorIds()=>
        DraftPlants().SelectMany(p=>p.Plant.Generators.Select(g=>g.Id))
            .Distinct(StringComparer.Ordinal).ToArray();

    internal IReadOnlyList<StorageConnectionChoice> AvailablePhysicalGenerators(PhysicalStorageUnit tank)
    {
        return DraftPlants().SelectMany(p=>p.Plant.Generators.Select(g=>(g,p.SetId)))
            .GroupBy(x=>x.g.Id,StringComparer.Ordinal).Where(g=>g.Count()==1 && ((int)g.First().g.Services&(int)tank.Services)!=0)
            .Select(g=>new StorageConnectionChoice(g.Key,g.Key+" — "+GenerationPlantTableAuthoring.TechnologyLabel(g.First().g.Technology)+" ("+g.First().SetId+")"))
            .OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray();
    }

    internal IReadOnlyList<StorageConnectionChoice> AvailablePhysicalCircuits(PhysicalStorageUnit tank)=>AdmissionCircuitChoices((int)tank.Services);

    internal bool CanonicalZoneService(string workspace)=>ZoneServiceAuthoring.HasPlant(_plan)&&
        (workspace is "Heating" or "DHW" || (_plan!.SharedMonthlyPlan is not null||_plan.IndependentMonthlyPlantGroups is not null)&& (workspace is "Cooling" or "Ventilation" or "Lighting"));
    private ManagedFunctionalSetState ZoneFunctionalOwner(string zone)
    {
        if(_plan is null||!_plan.Rows.Any(r=>r.ZoneId==zone))throw new ArgumentException("Unknown resolved zone.");
        return _sets.Single(s=>s.Name==FunctionalSetFor(zone));
    }
    internal void EditZoneEmission(string zone,string property,string value)
    {
        if(!CanSaveBuildingEquipment||string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson))throw new InvalidOperationException("External or competing equipment is inspection-only.");
        SaveBuildingEquipment(property.StartsWith("Group",StringComparison.Ordinal)?ZoneServiceAuthoring.EditGroup(_installedMonthlyEquipmentJson,zone,property,value):ZoneServiceAuthoring.Edit(_installedMonthlyEquipmentJson,zone,property,value));
    }
    internal void SaveZoneEmission(string zone,H5056RoomControlType control,H5056HeatingCostAccountingType accounting)
    {
        if(!CanSaveBuildingEquipment||string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)||_plan is null||ZoneServiceAuthoring.Emission(_plan,zone) is null)throw new InvalidOperationException("No locally editable installed zone emitter.");
        var next=ZoneServiceAuthoring.EditLocalEmission(_installedMonthlyEquipmentJson,zone,control,accounting);
        if(next!=_installedMonthlyEquipmentJson)SaveBuildingEquipment(next);
    }
    internal void SwapConnections(string first,string second)
    {
        if(!CanSaveBuildingEquipment||string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson))throw new InvalidOperationException("External or competing equipment is inspection-only.");
        SaveBuildingEquipment(ZoneServiceAuthoring.SwapConnections(_installedMonthlyEquipmentJson,first,second));
    }
    private readonly Dictionary<string,UsageProfileOverrides> _zoneProfileOverrides=new(StringComparer.Ordinal);

    internal void EditZoneFunctionalProperty(string zone,string key,double? value)
        => EditZoneFunctionalProperties([zone],key,value);

    internal void EditZoneFunctionalProperties(IReadOnlyList<string> zones,string key,double? value)
        => UpdateZoneProfiles(zones,(state,current)=>
        {
            if(value.HasValue&&FunctionalProfileParametersFor(state).SingleOrDefault(r=>r.Key==key)?.Editable!=true)
                throw new InvalidOperationException("This Functional Set does not admit the selected parameter override.");
            return WithFunctionalOverride(current,key,value);
        });

    internal void EditZoneUsageCalendar(IReadOnlyList<string> zones,IReadOnlyList<double>? days)
        => UpdateZoneProfiles(zones,(_,current)=>WithFunctionalScheduleOverride(current,"MonthlyUsageDays",days));

    private void UpdateZoneProfiles(IReadOnlyList<string> zones,
        Func<ManagedFunctionalSetState,UsageProfileOverrides,UsageProfileOverrides> edit)
    {
        var edits=new Dictionary<string,UsageProfileOverrides>(StringComparer.Ordinal);
        foreach(var zone in zones.Distinct(StringComparer.Ordinal))
        {
            var state=ZoneFunctionalOwner(zone);
            var candidate=edit(state,_zoneProfileOverrides.GetValueOrDefault(zone)??new());
            if(candidate.HasAny)
                _=IndoorConditionsProviders.ApplyZoneOverrides(ResolveFunctionalState(state,out _,out _),candidate);
            edits.Add(zone,candidate);
        }
        foreach(var (zone,value) in edits)
        {
            if(value.HasAny)_zoneProfileOverrides[zone]=value;
            else _zoneProfileOverrides.Remove(zone);
        }
        RefreshSelection();
    }
    private IReadOnlyList<SystemParameterRow> ZoneRows(string workspace)
    {
        var p=BuildingEquipmentPlan();var rows=new List<SystemParameterRow>();
        var graph=PhysicalGraphExecution.Describe(p);
        string F(double? x,string unit)=>x.HasValue?$"{x.Value:0.###} {unit}":"Not available";
        var service=workspace switch{"Heating"=>"SpaceHeating","Cooling"=>"SpaceCooling","DHW"=>"DomesticHotWater","Ventilation"=>"Ventilation",_=>"Lighting"};
        foreach(var z in p.Rows)
        {
            string K(string property)=>EquipmentActionKeys.ZoneServicePrefix+property+":"+z.ZoneId;
            rows.Add(new(K("Zone"),z.ZoneName,"Zone ID: "+z.ZoneId,"Functional set: "+FunctionalSetFor(z.ZoneId),"SOURCE",false));
            var links=graph.Links.Where(l=>l.ZoneId==z.ZoneId&&l.Service==service).ToArray();
            rows.Add(new(K("Links"),"Building plant connection","Building-owned; edit in Building workspace",links.Length==0?"No link in monthly physical contract":string.Join("; ",links.Select(l=>l.Role+": "+l.NodeId)),"SOURCE",false));
            var sharedOwner=ZoneServiceAuthoring.SharedOwner(p,z.ZoneId);
            void Common(string prop,string label,string current)
            {
                var editable=CanSaveBuildingEquipment&&!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)&&ZoneServiceAuthoring.Choices(prop).Any(v=>v!=current&&ZoneServiceAuthoring.CanEdit(_installedMonthlyEquipmentJson,z.ZoneId,prop,v));
                rows.Add(new(K(prop),label,(prop.StartsWith("GroupDhw",StringComparison.Ordinal)?"Default for inheriting zones on this circuit: ":"Applies to ALL zones on this circuit: ")+string.Join(", ",sharedOwner!.Emissions.Select(e=>e.Id.Value)),current,editable?"UI_ACTION":"SOURCE",false));
            }
            if(workspace=="Heating"&&p.IndependentMonthlyPlantGroups is not null)
            {
                var canSwap=CanSaveBuildingEquipment&&!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)&&ZoneServiceAuthoring.SwapChoices(p,z.ZoneId).Count>0;
                rows.Add(new(K("SwapConnections"),"Exchange complete heating + DHW connections","Compatible independent circuits; retains component locations and allocation shares",canSwap?"Select another zone":"No admissible exchange",canSwap?"UI_ACTION":"SOURCE",false));
            }
            if(workspace=="Heating"&&ZoneServiceAuthoring.Emission(p,z.ZoneId) is {} e)
            {
                if(sharedOwner is not null)Common("GroupEmitterType","Common circuit emitter type",e.EmitterType.ToString());
                else rows.Add(new(K("Type"),"Emitter type","Local operator variation not admitted",e.EmitterType.ToString(),"SOURCE",false));
                void Em(string prop,string label,string current,IEnumerable<string> options){var editable=CanSaveBuildingEquipment&&!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)&&options.Any(v=>v!=current&&ZoneServiceAuthoring.CanEdit(_installedMonthlyEquipmentJson,z.ZoneId,prop,v));rows.Add(new(K(prop),label,"Existing H5056 physical emission input",current,editable?"UI_ACTION":"SOURCE",false));}
                Em("Control","Room control",e.RoomControlType.ToString(),Enum.GetNames<H5056RoomControlType>());
                Em("Accounting","Heating cost accounting",e.HeatingCostAccountingType.ToString(),Enum.GetNames<H5056HeatingCostAccountingType>());
            }
            if(workspace=="DHW")
            {
                var shared=(p.IndependentMonthlyPlantGroups?.Groups??(p.SharedMonthlyPlan is {} sp?new[]{sp}:Array.Empty<H5056SharedMonthlyPlan>())).SingleOrDefault(g=>g.Emissions.Any(e=>e.Id.Value==z.ZoneId));
                var d=shared?.Physical.DhwNetwork??(p.InstalledPhysicalSelection is {} local&&local.ZoneId.Value==z.ZoneId?local.DhwTopology?.LossInput??local.Equipment.Dhw:null);
                if(d is not null&&sharedOwner is not null){
                    Common("GroupDhwFitting","Circuit default draw-off fitting",d.FittingType.ToString());Common("GroupDhwAccounting","Circuit default DHW accounting",d.AccountingType.ToString());
                    void LocalOutlet(string prop,string label,string inherited){
                        var current=ZoneServiceAuthoring.OutletValue(sharedOwner,z.ZoneId,prop);
                        var editable=CanSaveBuildingEquipment&&!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson)&&ZoneServiceAuthoring.Choices(prop).Any(v=>v!=current&&ZoneServiceAuthoring.CanEdit(_installedMonthlyEquipmentJson,z.ZoneId,prop,v));
                        rows.Add(new(K(prop),label,"Zone-owned Eq. 28 outlet loss; circuit default: "+inherited,current=="Inherit"?"Inherit · "+inherited:current,editable?"UI_ACTION":"SOURCE",current!="Inherit"));
                    }
                    LocalOutlet("ZoneDhwFitting","Zone draw-off fitting",d.FittingType.ToString());LocalOutlet("ZoneDhwAccounting","Zone DHW accounting",d.AccountingType.ToString());
                }
                else if(d is not null){rows.Add(new(K("Fitting"),"Draw-off fitting","Existing DHW source; independent outlet variation not admitted",d.FittingType.ToString(),"SOURCE",false));rows.Add(new(K("DhwAccounting"),"DHW accounting","Existing DHW source; independent outlet variation not admitted",d.AccountingType.ToString(),"SOURCE",false));}
            }
            if(workspace is "Heating" or "Cooling")
                rows.Add(new(K("Capacity"),"Rated emitter capacity","Existing hourly terminal capacity policy is separate; monthly equipment contract cannot enforce an emitter ceiling", "Not bound to monthly operator","SOURCE",false));
            if(workspace=="Ventilation")rows.Add(new(K("Terminal"),"Ventilation terminal","Shared monthly operator admits natural ventilation only; mechanical terminal connection requires a separate qualified route",z.Ventilation,"SOURCE",false));
            var keys=workspace switch{"Heating"=>new[]{"HeatingSetpoint"},"Cooling"=>new[]{"CoolingSetpoint"},"DHW"=>new[]{"DhwDemand"},"Ventilation"=>new[]{"HygienicAch","RltAch"},"Lighting"=>new[]{"MaintainedIlluminance"},_=>Array.Empty<string>()};
            foreach(var key in keys)
            {
                var owner=ZoneFunctionalOwner(z.ZoneId);
                var inherited=FunctionalProfileParametersFor(owner).SingleOrDefault(r=>r.Key==key);
                var f=FunctionalProfileParametersFor(owner,z.ZoneId).SingleOrDefault(r=>r.Key==key);
                if(f is null)continue;
                var individual=_zoneProfileOverrides.TryGetValue(z.ZoneId,out var overrides)&&OverrideIsSet(overrides,key);
                rows.Add(new(K(key),f.Label+" / "+FunctionalSetFor(z.ZoneId),
                    "Inherited: "+F(inherited?.EffectiveValue,f.Unit),F(f.EffectiveValue,f.Unit),
                    f.Editable||individual?"UI_ACTION":"SOURCE",individual));
            }
            if(workspace=="Cooling"||workspace=="Ventilation"||workspace=="Lighting")rows.Add(new(K("Scope"),"Service scope","Existing monthly residential admission unchanged",workspace=="Ventilation"?z.Ventilation:workspace=="Cooling"?z.Cooling:z.Lighting,"SOURCE",false));
        }
        return rows;
    }
    private EawZoneAssignmentPlan? _ref14eProjectionPlan;
    private readonly Dictionary<string,string?> _ref14ePropertyRoutes=new(StringComparer.Ordinal);
    // REF14E: redirect only scalar controls with an equivalent qualified Building edit.
    // Raw source rows remain available to existing callers and for ambiguous owners.
    internal string? EquipmentPropertyDestination(string workspace,string key)
    {
        if(!IsSystemMode||ActiveSystemState()?.IsDefault!=true||!_ref14dSnapshotCurrent||
            !CanSaveBuildingEquipment||_systemSets.Count!=1||CanonicalZoneService(workspace))return null;
        string? section=(workspace,key) switch {
            ("Heating","HeatingGeneratorMaxAvailable" or "HeatingGeneratorEfficiency" or "HeatingHeatPumpF0")=>"Generation",
            ("DHW","DhwBranchLength")=>"Distribution",
            _=>null};
        if(section is null)return null;
        // A missing or ambiguous default projection must never remove an existing control.
        // Cache only presentation admission for this immutable resolved snapshot;
        // repeated painting/search must not repeatedly run detached default resolution.
        if(!ReferenceEquals(_ref14eProjectionPlan,_plan))
        {
            _ref14eProjectionPlan=_plan;_ref14ePropertyRoutes.Clear();
        }
        if(_ref14ePropertyRoutes.TryGetValue(key,out var cached))return cached;
        string? route;
        try{route=CanEditEquipmentProperty(section,key)?section:null;}
        catch(InvalidOperationException){route=null;}
        _ref14ePropertyRoutes[key]=route;return route;
    }
    internal IReadOnlyList<SystemParameterRow> EquipmentPresentationRows(string workspace,string section,bool searching)
    {
        var result=new List<SystemParameterRow>();
        var migrated=new Dictionary<string,List<SystemParameterRow>>(StringComparer.Ordinal);
        foreach(var row in SystemParameters(workspace,section))
        {
            // Ventilation's header already invokes precisely the same service preset chooser.
            // Keep a searchable alias; do not duplicate the normal edit control.
            if(workspace=="Ventilation"&&section=="System"&&row.Key=="VentPreset"&&!searching)continue;
            var destination=row.Status=="INACTIVE"?null:EquipmentPropertyDestination(workspace,row.Key);
            if(destination is null){result.Add(row);continue;}
            if(searching){result.Add(row with{Key=EquipmentActionKeys.BuildingPropertyLinkPrefix+destination+":"+row.Key,
                Template=row.Template+" | Edit in Building / "+destination,Status="UI_ACTION"});continue;}
            if(!migrated.TryGetValue(destination,out var group)){group=new();migrated.Add(destination,group);}
            group.Add(row);
        }
        foreach(var (destination,group) in migrated)
            result.Add(new SystemParameterRow(EquipmentActionKeys.BuildingPropertyLinkPrefix+destination+":"+(group.Count==1?group[0].Key:""),
                "Building / "+destination+" — equipment properties…",
                "Canonical Auto / Override / Effective editor: "+string.Join(", ",group.Select(r=>r.Label)),
                string.Join("; ",group.Select(r=>r.Label+": "+r.Effective)),"UI_ACTION",group.Any(r=>r.HasOverride)));
        return result;
    }
    internal bool CanEditZoneServiceRow(string key)=>key.StartsWith(EquipmentActionKeys.ZoneServicePrefix,StringComparison.Ordinal)&&new[]{"Control","Accounting","GroupEmitterType","GroupDhwFitting","GroupDhwAccounting","ZoneDhwFitting","ZoneDhwAccounting","HourlyHeatingCapacity","HourlyCoolingCapacity","HourlyTerminalFlow","CoolingTerminalType","SwapConnections","HeatingSetpoint","CoolingSetpoint","DhwDemand","HygienicAch","RltAch","MaintainedIlluminance"}.Contains(key.Split(':',3)[1]);
    internal IReadOnlyList<SystemParameterRow> SystemParameters(string workspace,string section)
    {
        if(section=="Zone terminals"&&workspace=="Cooling")
        {
            if(_plan is null)return Array.Empty<SystemParameterRow>();
            return _plan.Rows.Select(z=>{
                var owner=CoolingOwner(z.ZoneId);
                return new SystemParameterRow(EquipmentActionKeys.CoolingTerminalTypePrefix+z.ZoneId,z.ZoneName+" — static cooling terminal",owner is null?"No unambiguous admitted static System Set owner":"Common System Set edit; affects all "+owner.Value.Data.ZoneIds.Count+" served zones. Existing H5058 operator; no new plant.",owner is null?"Unresolved / not applicable":owner.Value.Data.CoreDefinition.StaticCoolingSystem.ToString(),owner is not null&&CoolingOptions(z.ZoneId).Length>1?"UI_ACTION":"SOURCE",false);
            }).ToArray();
        }
        if(section=="Zone terminals"&&workspace=="Ventilation")
        {
            if(_plan is null||_model is null)return Array.Empty<SystemParameterRow>();
            var groups=OrdinaryTerminals.Eligible(_plan)?OrdinaryTerminals.Groups(_plan.Systems!):Array.Empty<OrdinaryTerminals.AirGroup>();
            return _plan.Rows.Select(z=>{
                var group=groups.SingleOrDefault(g=>g.Zones.Contains(z.ZoneId));var saved=_ref14c4AirAllocations.SingleOrDefault(a=>a.FlowM3h.ContainsKey(z.ZoneId));
                var value=group is null?"No eligible common airflow owner":saved is not null?$"{saved.FlowM3h[z.ZoneId]:0.###} m³/h · local allocation":$"{OrdinaryTerminals.Baseline(group,_model)[z.ZoneId]:0.###} m³/h · volume allocation";
                return new SystemParameterRow(EquipmentActionKeys.HourlyTerminalFlowPrefix+z.ZoneId,z.ZoneName+" — terminal design airflow",group is null?"Ordinary hourly only; reset stale local allocation if present":$"{group.Key}; total {group.DesignM3h:0.###} m³/h. Other connected terminal flows rescale conservatively.",value,group?.Zones.Length>1||saved is not null?"UI_ACTION":"SOURCE",saved is not null);
            }).ToArray();
        }
        if(section=="Design capacity consistency"&&workspace is "Heating" or "Cooling")
        {
            if(_plan is null||!OrdinaryTerminals.Eligible(_plan))return Array.Empty<SystemParameterRow>();
            return OrdinaryTerminals.Capacity(_plan.Systems!,_plan).Where(c=>c.Service==workspace).Select((c,i)=>new SystemParameterRow(EquipmentActionKeys.CapacityReceiptPrefix+i,"Generator / emitter nameplate check",string.Join(", ",c.Zones),EquipmentUiPresentation.Capacity(c.Status,c.EmitterWatts,c.GeneratorWatts),"SOURCE",false)).ToArray();
        }
        if(section=="Zone rated capacity"&&workspace is "Heating" or "Cooling")
        {
            if(_plan is null)return Array.Empty<SystemParameterRow>();
            return _plan.Rows.Select(z=>{
                var local=_ref14c3ZoneCapacity.SingleOrDefault(x=>x.ZoneId==z.ZoneId&&x.Service==workspace);
                var cap=_plan.ZoneHvacLimits.GetValueOrDefault(z.ZoneId);
                var installed=workspace=="Heating"?cap?.HeatingInstalled:cap?.CoolingInstalled;
                var watts=workspace=="Heating"?cap?.HeatingEmitterCapWatts:cap?.CoolingEmitterCapWatts;
                var ready=CapacityRoute(_plan)&&installed==true;
                var display=installed==false?"Not installed · 0 W":!ready?"Inactive / unresolved hourly authority":(local is null?"Inherit · ":"")+(watts is {} w?$"{w:0.###} W":"No rating · 1 MW numerical ceiling");
                return new SystemParameterRow(EquipmentActionKeys.HourlyZoneServicePrefix+workspace+"Capacity:"+z.ZoneId,z.ZoneName+" — rated capacity [W]","Local hourly ceiling; inherited System Set default; no monthly or generator capacity effect",display,ready||local is not null?"UI_ACTION":"SOURCE",local is not null);
            }).ToArray();
        }
        if(workspace=="Building"&&section is "Production Generation" or "Production Distribution" or "Production Storage" or "Production Cooling" or "Production AHU" or "Production Renewables")
        {
            var subsystem=section["Production ".Length..];var seed=InstalledMonthlyEquipmentEditSeed();
            bool installed=!string.IsNullOrWhiteSpace(seed);
            string summary=installed?MonthlyEquipmentAuthoring.Kind(seed):"No local monthly plant";
            if(subsystem=="AHU")summary=_systemSets.FirstOrDefault(x=>x.IsDefault)?.HourlyAhuSections is not null?"Physical hourly AHU and sections · monthly HOLD":"H5057 / physical hourly building service editor";
            if(subsystem=="Cooling")summary="H5058 physical building service editor";
            if(subsystem=="Renewables")summary=installed?"Inspect installed renewable declarations; legacy connections retained":"Create supported local solar / PV plant or inspect external connections";
            var main=new SystemParameterRow(EquipmentActionKeys.BuildingEquipmentEditorPrefix+subsystem,subsystem=="Generation"&&!installed?"Create physical plant…":subsystem=="Renewables"?"Create / inspect renewables…":"Inspect / edit "+subsystem.ToLowerInvariant()+"…", "Existing authoritative contracts; supported topology editing only. General multi-owner creation remains restricted.",summary,"UI_ACTION",false);
            return subsystem=="Renewables"?new[]{main}:new[]{main,new SystemParameterRow(EquipmentActionKeys.BuildingPropertyEditorPrefix+subsystem,"Auto / Override / Effective…","Edit/reset supported inputs; ambiguous owners and derived values are read-only.","Properties and available calculation sensitivities","UI_ACTION",false)};
        }
        if(workspace=="Building"&&section=="Monthly Equipment")
        {
            bool saved=!string.IsNullOrWhiteSpace(_installedMonthlyEquipmentJson);
            string seed=InstalledMonthlyEquipmentEditSeed();
            return new[]{new SystemParameterRow("InstalledMonthlyEquipment","Physical monthly equipment", "One building-level source; edit existing fields or import a typed contract. Zone emitter identities remain separate from common equipment.",MonthlyEquipmentAuthoring.Kind(seed)+(saved?" · saved":string.IsNullOrWhiteSpace(seed)?" · edit/import":" · external"),saved?"OVERRIDE":"TEMPLATE",saved)};
        }
        if(section=="Calculation scope")
        {
            var rows=new List<SystemParameterRow>();
            if(_plan?.EquipmentAdmissionSnapshot is {HasDraft:true} gate)
                rows.Add(new SystemParameterRow(EquipmentActionKeys.EquipmentAdmission,"Draft equipment admission",
                    "ACTIVE DRAFT ITEMS (not executed by accepted Calculate):"+Environment.NewLine+
                    string.Join(Environment.NewLine,gate.ActiveDraftItems.Select((item,i)=>$"{i+1}. {item}"))+
                    Environment.NewLine+"Select Run accepted source only to exclude these items from the accepted calculation.",
                    gate.Status,"OVERRIDE",true));
            return rows;
        }
        if(CanonicalZoneService(workspace))return section=="Zone services"||section=="Emission"?ZoneRows(workspace):Array.Empty<SystemParameterRow>();
        var a=ActiveSystemState();if(a is null)return Array.Empty<SystemParameterRow>();
        var result=new List<SystemParameterRow>();
        void Add(string key,string label,string source,string stored,bool changed,bool applicable)
        {
            var status=!changed?"TEMPLATE":applicable?"OVERRIDE":"INACTIVE";
            if(!applicable && (key.StartsWith("HeatingEmitter",StringComparison.Ordinal) || key.StartsWith("CoolingEmitter",StringComparison.Ordinal)))status="INACTIVE";
            var effective=changed&&applicable?stored:source;
            if(applicable && (key==EquipmentActionKeys.GeneratorPlantOverview || key==EquipmentActionKeys.GeneratorAdmission ||
                key.StartsWith(EquipmentActionKeys.GeneratorFamilyPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.StorageFamilyPrefix,StringComparison.Ordinal) ||
                (key.StartsWith("HeatingEmitter",StringComparison.Ordinal) || key.StartsWith("CoolingEmitter",StringComparison.Ordinal)) ||
                key is "HeatingSupplyControl" or "HeatingPumpControl" or "CoolingSupplyControl" or "CoolingPumpControl" or
                "CoolingFlowDesign" or "CoolingReturnDesign" or "CoolingDistributionLength" or "CoolingRiserLength" or "CoolingBranchLength" or
                "CoolingPipeInsulation" or "CoolingDistributionLocation" or "CoolingRiserLocation" or "CoolingExternalPipeAmbient" or "CoolingCondensationProtection"))
                effective=stored;
            effective=CompactHeatingSourceValue(key,effective);
            var property=applicable?HeatingProperty(key):null;
            if(property is not null){source=property.Source;effective=property.Effective;}
            result.Add(new SystemParameterRow(key,label,source,effective,status,changed){Property=property});
        }
        static string V(double? v,string unit="")=>v.HasValue?$"{v.Value:0.###}{unit}":"Normative / auto";
        static string VC(double? v,string unit="")=>v.HasValue?$"{v.Value:0.###}{unit}":"Not declared";
        static string DistributionLabel(string v)=>v switch
        {
            "SOURCE_DEFINED"=>"From physical circuit", "FIXED"=>"Fixed temperature",
            "WEATHER_COMPENSATED"=>"Weather-compensated", "OUTDOOR_ADAPTIVE"=>"Outdoor-adaptive",
            "FIXED_DEWPOINT_LIMIT"=>"Fixed + dew-point limit", "CONSTANT_FLOW"=>"Constant flow",
            "VARIABLE_FLOW"=>"Variable flow", "UNDECLARED"=>"Not declared",
            "VAPOUR_TIGHT_INSULATED"=>"Vapour-tight insulation", "INSULATED_UNVERIFIED"=>"Insulation (vapour barrier unverified)",
            "UNINSULATED"=>"Uninsulated", "AUTO_REQUIRED"=>"Protection required (source unverified)",
            "DECLARED_EXTERNAL_PROTECTION"=>"External protection declared (unverified)", "NOT_APPLICABLE"=>"Not applicable",
            _=>v
        };
        static string BoolText(bool? v)=>v.HasValue?(v.Value?"ON":"OFF"):"Template";
        if(workspace=="Building" && section=="Storage")
        {
            // R7E physical tanks are project-wide shared equipment. The original
            // H5056/H5058 and Heating hourly storage controls remain source-owned
            // in Advanced; this registry does not silently change their inputs.
            var storage=ActivePhysicalStorage();
            Add(EquipmentActionKeys.AddStorage,"Add storage", "Select one storage template to create a fully populated, " +
                "source-labelled draft with a generated unique ID. Review defaults before physical admission.",
                "Add storage…",false,true);
            if(storage is not null)
            {
                foreach(var u in storage.Units)
                {
                    var prefix=EquipmentActionKeys.StorageRowPrefix+u.Id+":";
                    bool UserChanged(string property)=>!StorageTemplates.IsTemplateField(u,property);
                    Add(EquipmentActionKeys.StorageTogglePrefix+u.Id,"▾  Storage "+u.Id,
                        "Expand one physical storage identity, shared across all services and System Sets.",
                        StorageTableAuthoring.KindLabel(u.Kind),true,true);
                    Add(prefix+"Kind","  Storage type","Click to replace this storage template. Existing values and links will reset with confirmation; ice/PCM is unavailable.",
                        StorageTableAuthoring.KindLabel(u.Kind),UserChanged("Kind"),true);
                    Add(prefix+"Volume","  Storage volume","One physical tank volume, litres.",V(u.VolumeLitres," L"),UserChanged("Volume"),true);
                    Add(prefix+"ChargeTarget","  Charge target temperature","Tank controller target; generator supply must be physically feasible.",
                        V(u.ChargeTargetCelsius," °C"),UserChanged("ChargeTarget"),true);
                    Add(prefix+"Control","  Charging algorithm","Independent storage charge request; does not replace Generator dispatch.",
                        u.ChargeControl.ToString(),UserChanged("Control"),true);
                    Add(prefix+"Generators","  Charging generators","Explicit physical generator IDs. Multiple tanks share a bounded generator budget.",
                        u.ChargingGeneratorIds.Length==0?"Not linked":string.Join(" + ",u.ChargingGeneratorIds),UserChanged("Generators"),true);
                    Add(prefix+"Circuits","  Connected circuits","Explicit distribution circuit IDs; the circuit owns the supply-temperature controller.",
                        u.DischargeCircuitIds.Length==0?"Not linked":string.Join(" + ",u.DischargeCircuitIds),UserChanged("Circuits"),true);
                    Add(prefix+"Topology","  Hydraulic connection","Research topology declaration, not a qualified 4-port fluid solver.",
                        u.HydraulicTopology.ToString(),UserChanged("Topology"),true);
                    Add(prefix+"Ua","  Storage UA","Physical standby heat transfer to the declared ambient, W/K.",
                        V(u.StandbyUaWPerK," W/K"),UserChanged("Ua"),true);
                    Add(prefix+"AdvancedDensity","  Water density","User-declared fluid value, no assumed manufacturer properties.",
                        V(u.WaterDensityKgPerL," kg/L"),true,true);
                    Add(prefix+"AdvancedHeatCapacity","  Heat capacity","Water specific heat kWh/(kg·K), separate from volume.",
                        V(u.WaterHeatCapacityKwhPerKgK," kWh/kgK"),true,true);
                    Add(prefix+"AdvancedAmbient","  Ambient temperature","Ambient temperature for passive exchange; location effects require separate zone ownership.",
                        V(u.AmbientCelsius," °C"),true,true);
                    Add(prefix+"AdvancedMinimum","  Minimum temperature","Physical permitted minimum.",
                        V(u.MinimumCelsius," °C"),true,true);
                    Add(prefix+"AdvancedMaximum","  Maximum temperature","Physical permitted maximum.",
                        V(u.MaximumCelsius," °C"),true,true);
                    Add(prefix+"AdvancedInitial","  Initial temperature","Initial research state.",
                        V(u.InitialCelsius," °C"),true,true);
                    Add(prefix+"AdvancedHysteresis","  Charging hysteresis","Kelvin; physical controller memory handled in storage state.",
                        V(u.ChargeHysteresisKelvin," K"),true,true);
                    Add(prefix+"AdvancedChargePower","  Maximum charge power","kW, per physical store.",
                        V(u.MaxChargeKw," kW"),true,true);
                    Add(prefix+"AdvancedDischargePower","  Maximum discharge power","kW, per physical store.",
                        V(u.MaxDischargeKw," kW"),true,true);
                    Add(prefix+"AdvancedThermal","  Thermal model","Only fully mixed sensible storage has an R7E research hour; stratified/ice require qualification.",
                        u.ThermalModel.ToString(),true,true);
                    Add(prefix+"AdvancedHxUa","  Heat exchanger UA","Required for declared indirect heat exchanger; no fictitious pinch.",
                        V(u.HeatExchangerUaWPerK," W/K"),true,true);
                    Add(prefix+"AdvancedHxApproach","  Exchanger minimum approach","Required for indirect exchanger, K.",
                        V(u.MinimumExchangerApproachK," K"),true,true);
                    Add(prefix+"AdvancedBooster","  Booster source connection","Physical booster generator ID; charged energy deducted from intermediate tank.",
                        u.BoosterGeneratorId??"Not linked",true,true);
                    Add(prefix+"AdvancedPartner","  Inner DHW inventory","Separate physical potable volume for tank-in-tank; no double counting.",
                        u.ExchangePartnerStorageId??"Not linked",true,true);
                    Add(prefix+"AdvancedLocation","  Storage location","Location; ambient heat transfer is not assigned to zone automatically.",
                        u.Location,true,true);
                    Add(prefix+"AdvancedProtection","  Vapour-tight protection","Cold-water storage needs physical condensation measures.",
                        u.VapourTightCondensationProtectionDeclared?"Declared":"Not declared",true,true);
                    Add(prefix+"AdvancedEvidence","  Source reference","Explicit equipment/engineering evidence, not assumed product data.",
                        u.Evidence,true,true);
                    Add(prefix+"AdvancedRemove","  Remove storage","Fail closed on referenced inner potable tank, no silent orphaning.",
                        "Remove…",true,true);
                }
                Add(EquipmentActionKeys.StorageAdmission,"Hourly calculation admission",
                    "HOLD: storage registry and isolated physical research tests only; accepted Calculate unchanged.",
                    "HOLD · research only",false,true);
            }
        }
        if(workspace is "Heating" or "Cooling" or "DHW" && section=="Generation")
        {
            Add(EquipmentActionKeys.BuildingGenerationInfo,"Physical generators — Building systems",
                "Building-level shared assets are edited in Systems > Building > Generation.",
                $"{BuildingPlantGroups.Count} building plant group(s)",false,true);
        }
        if(workspace=="Building" && section=="Generation")
        {
            if(_generationMigrationHold is not null)
            {
                Add(EquipmentActionKeys.GenerationMigrationHold,"Legacy generation migration HOLD",
                    "Legacy System Set plant data remains intact in this Grasshopper file; correct conflicting generator IDs in the source document before migrating.",
                    _generationMigrationHold,false,true);
                return result;
            }
            Add(EquipmentActionKeys.NewGeneratorGroup,"Create another generator group",
                "A new plant group has independent equipment and a unique building ID. Circuits link to generators by physical ID.",
                "New group…",false,true);
            foreach(var group in BuildingPlantGroups)
                Add(EquipmentActionKeys.GeneratorGroupPrefix+group.Id,"Plant group " + group.Id,
                    "Click to edit this building-owned plant. Migrated from System Sets: "+
                    string.Join(",",group.LegacySystemSetIds),
                    $"{group.Plant.Generators.Count} generator(s) · "+
                    (group.Id==SelectedBuildingPlantId?"SELECTED":"Select group"),true,true);
            // R7D: one project-wide generator registry. System Sets no longer own these units.
            // Zone Manager table actions, not a JSON editor or parallel set of DTOs.
            const string scope="R7D physical generator library; one equipment ID for Heating/Cooling/DHW. " +
                "Source-exact R7C research authoring only: NOT admitted to accepted WP-21 Calculate. " +
                "New generator templates are provisional and blocked from hourly research execution until source-backed performance is entered.";
            var plant=ActiveGenerationPlant();
            Add(EquipmentActionKeys.GeneratorPlantOverview,"Physical generators",scope,
                plant is null?"Not configured · click to add":$"{plant.Generators.Count} physical generator(s)",
                plant is not null,true);
            if(plant is null)
                Add(EquipmentActionKeys.AddGenerator,"Add generator to new group",
                    "Creates a globally identified generator in a new building plant group.",
                    "Add generator…",false,true);
            if(plant is not null)
            {
                Add(EquipmentActionKeys.AddGenerator,"Add generator","Creates one physical generator with an automatic ID and provisional, " +
                    "type-specific example capacity/efficiency. Change its ratings and evidence before running the research solver.",
                    "Add physical generator…",false,true);
                Add(EquipmentActionKeys.GeneratorArrangement,"Plant arrangement","Independent, ParallelStaged, " +
                    "BivalentAlternative, BivalentParallel or SerialBooster; one physical equipment topology.",
                    GenerationPlantTableAuthoring.ArrangementLabel(plant.Arrangement),true,true);
                Add(EquipmentActionKeys.GeneratorStrategy,"Dispatch strategy","Capacity-based or minimum carrier input; research dispatcher only.",
                    GenerationPlantTableAuthoring.StrategyLabel(plant.Strategy),true,true);
                Add(EquipmentActionKeys.GeneratorPriority,"Service priority","DHW / Heating / Cooling priorities for shared equipment; " +
                    "not a duplicate generator definition.",string.Join(" → ",plant.Priority.Select(x=>x==GeneratorService.Dhw?"DHW":x.ToString())),true,true);
                if(plant.Arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel)
                {
                    Add(EquipmentActionKeys.PrimaryGenerator,"Primary generator","Physical ID of primary bivalent generator.",
                        plant.PrimaryGeneratorId??"Not configured",true,true);
                    Add(EquipmentActionKeys.GeneratorBivalence,"Bivalence outdoor temperature",
                        "R7C dispatch switch temperature, not a building load setpoint.",
                        V(plant.BivalenceOutdoorCelsius," °C"),true,true);
                    Add(EquipmentActionKeys.GeneratorCutout,"Primary cutout temperature",
                        "Optional primary machine minimum outdoor temperature below bivalence.",
                        V(plant.PrimaryCutoutOutdoorCelsius," °C"),true,true);
                }
                Add(EquipmentActionKeys.GeneratorAdvancedSupply,"Demand-optimised supply temperature",
                    "Research supply coordinator, NOT accepted Distribution control.",
                    BoolText(plant.DemandOptimisedSupplyTemperature),true,true);
                Add(EquipmentActionKeys.GeneratorAdvancedMargin,"Supply-temperature safety margin",
                    "0..20 K; research demand coordination only.",
                    V(plant.SupplyTemperatureSafetyMarginKelvin," K"),true,true);
                foreach(var g in plant.Generators)
                {
                    var prefix=EquipmentActionKeys.GeneratorRowPrefix+g.Id+":";
                    Add(EquipmentActionKeys.GeneratorTogglePrefix+g.Id,"▾  Generator "+g.Id,
                        "Click to expand/collapse the physical generator fields. " +
                        "One physical unit is shared between selected services.",
                        $"{GenerationPlantTableAuthoring.TechnologyLabel(g.Technology)} · {GenerationPlantTableAuthoring.ServiceLabel(g.Services)}",true,true);
                    Add(prefix+"Technology","  Generator technology","Technology is equipment identity; " +
                        "to replace technology remove and add a verified unit.",GenerationPlantTableAuthoring.TechnologyLabel(g.Technology),false,true);
                    Add(prefix+"Services","  Connected services","Heating / Cooling / DHW connected to one physical ID; " +
                        "the corresponding temperature-dependent capacity is shared.",
                        GenerationPlantTableAuthoring.ServiceLabel(g.Services),true,true);
                    Add(prefix+"Enabled","  Equipment enabled","Declared equipment availability in the research plant.",
                        g.Enabled?"Yes":"No",true,true);
                    if(g.Technology==GeneratorTechnology.Boiler)
                    {
                        var installed=g.InstalledBoilerSource;
                        var resolved=_plan?.EquipmentAdmissionSnapshot?.CanonicalDraft?.GeneratorSources.FirstOrDefault(x=>x.Id==g.Id);
                        Add(prefix+"InstalledBoiler","  Installed boiler source","One physical nameplate and construction year for all services. Not maximum available power. Edit source metadata; does not change accepted Calculate.",
                            installed is null?"Not declared":$"{installed.NominalPowerKilowatts:G} kW · {installed.ConstructionYear} · {installed.BoilerFamily}",true,true);
                        Add(prefix+"Section18Reference","  §18 reference efficiency",resolved?.Section18?.SourceNote??"Requires a valid installed boiler source. Normative reference only, does not overwrite physical efficiency.",
                            resolved?.Section18 is { } eta?$"{eta.EfficiencyAtFullLoad:P2}":"Pending source",false,true);
                    }
                    if(g.Services.HasFlag(GeneratorService.Heating)||g.Services.HasFlag(GeneratorService.Dhw))
                    {
                        var hp=g.HeatingPerformance!;
                        var hprefix=prefix+"Heating";
                        Add(hprefix+"Method","  Heating / DHW performance","Constant or complete manufacturer A/W map. " +
                            "Capacity and COP share the same source temperature and sink rating boundary.",
                            GenerationPlantTableAuthoring.MethodLabel(hp.Method),true,true);
                        Add(hprefix+"Capacity","  Heating capacity", "One rated capacity in kW for constant method; " +
                            "map method derives its temperature-dependent capacity from points.",
                            hp.Method==GeneratorPerformanceMethod.Constant?V(hp.ConstantCapacityKw," kW"):
                                $"From {hp.MapPoints?.Count??0} operating points",true,true);
                        Add(hprefix+"Cop","  Heating COP / efficiency","Same source-defined electrical/fuel/network boundary " +
                            "as its capacity map; no universal fixed COP imposed for mapped machines.",
                            hp.Method==GeneratorPerformanceMethod.Constant?V(hp.ConstantCopOrEer):"From manufacturer map",true,true);
                        Add(hprefix+"Evidence","  Heating performance reference","Required user-entered product source or explicit " +
                            "engineering simplification. No source is invented.",hp.Evidence,true,true);
                        Add(hprefix+"Boundary","  Heating energy boundary","Whole unit / compressor / fuel LHV / district import; " +
                            "controls auxiliary electricity ownership.",hp.Boundary.ToString(),true,true);
                        if(hp.Method==GeneratorPerformanceMethod.ManufacturerMap)
                            Add(hprefix+"Points","  Heating manufacturer points",
                                "Edit a complete rectangular source/sink grid: source °C, sink °C, kW, COP, label. " +
                                "No extrapolation; no partially saved points.",
                                $"{hp.MapPoints?.Count??0} points · edit table…",true,true);
                        Add(hprefix+"AdvancedMinModulation","  Minimum modulation","Optional manufacturer-backed minimum part-load fraction.",
                            hp.MinimumModulationFraction is { } m?V(m*100," %"):"Not declared",true,true);
                    }
                    if(g.Services.HasFlag(GeneratorService.Cooling))
                    {
                        var cp=g.CoolingPerformance!;
                        var cprefix=prefix+"Cooling";
                        Add(cprefix+"Method","  Cooling performance","Constant EER or complete manufacturer temperature map.",
                            GenerationPlantTableAuthoring.MethodLabel(cp.Method),true,true);
                        Add(cprefix+"Capacity","  Cooling capacity","Rated kW for constant model, derived from manufacturer grid otherwise.",
                            cp.Method==GeneratorPerformanceMethod.Constant?V(cp.ConstantCapacityKw," kW"):
                                $"From {cp.MapPoints?.Count??0} operating points",true,true);
                        Add(cprefix+"Cop","  Cooling EER","Source-rated cooling efficiency; not a second thermal capacity.",
                            cp.Method==GeneratorPerformanceMethod.Constant?V(cp.ConstantCopOrEer):"From manufacturer map",true,true);
                        Add(cprefix+"Evidence","  Cooling performance reference","Required rating/test source.",cp.Evidence,true,true);
                        Add(cprefix+"Boundary","  Cooling energy boundary","Controls separate electrical auxiliaries.",cp.Boundary.ToString(),true,true);
                        if(cp.Method==GeneratorPerformanceMethod.ManufacturerMap)
                            Add(cprefix+"Points","  Cooling manufacturer points","Complete source/sink temperature map; no extrapolation.",
                                $"{cp.MapPoints?.Count??0} points · edit table…",true,true);
                        Add(cprefix+"AdvancedMinModulation","  Cooling minimum modulation","Optional product-backed minimum fraction.",
                            cp.MinimumModulationFraction is { } m?V(m*100," %"):"Not declared",true,true);
                    }
                    if(g.Services.HasFlag(GeneratorService.Heating))
                        Add(prefix+"HeatingCircuit","  Heating circuits","Distribution owns the circuit supply setpoint.",
                            g.CircuitIds(GeneratorService.Heating).Count==0?"Not linked":string.Join(", ",g.CircuitIds(GeneratorService.Heating)),true,true);
                    if(g.Services.HasFlag(GeneratorService.Cooling))
                        Add(prefix+"CoolingCircuit","  Cooling circuits","Distribution owns chilled water and condensation control.",
                            g.CircuitIds(GeneratorService.Cooling).Count==0?"Not linked":string.Join(", ",g.CircuitIds(GeneratorService.Cooling)),true,true);
                    if(g.Services.HasFlag(GeneratorService.Dhw))
                        Add(prefix+"DhwStorage","  DHW storage","DHW Storage owns charging temperatures and schedules.",
                            g.DhwStorageId??"Not linked",true,true);
                    if(plant.Arrangement==GeneratorArrangement.SerialBooster&&g.SourceGeneratorId is not null)
                    {
                        Add(prefix+"Upstream","  Booster heat source","Booster draws evaporator heat from another " +
                            "physical HP, not a parallel bivalence connection.",g.SourceGeneratorId,true,true);
                        Add(prefix+"Intermediate","  Intermediate source temperature",
                            "Required physical 40→65°C stage interface; research ideal heat balance only.",
                            V(g.IntermediateSinkCelsius," °C"),true,true);
                    }
                    Add(prefix+"AdvancedDelete","  Remove generator",
                        "Removes this physical unit only after verifying no dependent booster, primary or service link breaks.",
                        "Remove…",true,true);
                }
                Add(EquipmentActionKeys.GeneratorAdmission,"Hourly calculation admission",
                    "HOLD: R7D UI edits the qualified R7C research plant only. " +
                    "No connection to accepted WP-21 Calculate, pumps, physical hydronics or H505x results.",
                    "HOLD · independent research kernel",false,true);
            }
        }

        if(workspace=="Building"&&section=="AHU Equipment & Control")
        {
            var defaultState=_systemSets.First(x=>x.IsDefault);
            result.Add(new SystemParameterRow("StageHNativeAhuInventory","Physical AHU equipment",
                "Building-owned AhuId, served ZoneIds, fan passport, CO2 control, verified drainage and predictive exchanger frost; independent hourly source still required",
                defaultState.NativeAhuInventoryJson??"Not declared",
                string.IsNullOrWhiteSpace(defaultState.NativeAhuInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.NativeAhuInventoryJson)));
            result.Add(new SystemParameterRow("StageINativeCo2ZoneInventory","Physical CO2 air masses",
                "ZoneId|VolumeM3|DryAirDensityKgM3|InitialCo2Ppm|MODEL:Evidence; no hourly CO2 generation inferred",
                defaultState.NativeCo2ZoneInventoryJson??"Not declared",
                string.IsNullOrWhiteSpace(defaultState.NativeCo2ZoneInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.NativeCo2ZoneInventoryJson)));
            result.Add(new SystemParameterRow("StageJNativeNetworkInventory","Native AHU air network",
                "One frozen pressure graph per AHU (JSON object or array); outside reference, source-backed ducts/terminals and independent supply/extract fans",
                defaultState.NativeAirNetworkInventoryJson??"Not declared",
                string.IsNullOrWhiteSpace(defaultState.NativeAirNetworkInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.NativeAirNetworkInventoryJson)));
            var env=EnvAuthoring.Parse(defaultState.StaticEnvironmentalEquipmentJson);
            result.Add(new SystemParameterRow(EquipmentActionKeys.PhysicalEnvironment,"Physical treatment & moisture",
                "Static coils, humidifiers, local surface moisture and bulk-air inventories. Independent hourly sources still required.",
                env is null?"Not declared":$"{env.Coils.Length} coils · {env.Humidifiers.Length} humidifiers · {env.Surfaces.Length} surfaces · {env.BulkAir.Length} zones",
                env is null?"TEMPLATE":"OVERRIDE",env is not null));
            return result;
        }
        if(section=="Devices & H505x")
        {
            var defaultState=_systemSets.First(x=>x.IsDefault);
            result.Add(new SystemParameterRow("Stage5EDeviceInventory","Real device inventory",
                "Stage5F canonical nodes: HYDRAULIC_PUMP:<PumpDeviceId> or HEAT_GENERATOR:<Generator.Id> must match frozen equipment graph; plain labels are not verified",
                defaultState.PhysicalDeviceInventoryJson??"Not declared",
                string.IsNullOrWhiteSpace(defaultState.PhysicalDeviceInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.PhysicalDeviceInventoryJson)));
            var profiles=ProfileAuthoring.Parse(defaultState.PhysicalProfileSourcesJson);
            result.Add(new SystemParameterRow(EquipmentActionKeys.PhysicalProfileSources,"Hourly physical sources","Independent profile source passports. Weather timestamps are resolved from the frozen climate at Calculate.",profiles is null?"Not declared":$"{profiles.Air?.Count??0} AHUs · {profiles.Lighting?.Count??0} lighting · {profiles.ComfortZones?.Count??0} comfort · {profiles.DomesticHotWater?.Count??0} DHW",profiles is null?"TEMPLATE":"OVERRIDE",profiles is not null));
            var hydro=HydroAuthoring.Parse(defaultState.StaticHydronicEquipmentJson);
            result.Add(new SystemParameterRow(EquipmentActionKeys.PhysicalHydronics,"Physical hydronics (D9)","Actual hourly physical circuit, pipe, pump, emitter and tank operating passports. Independent DHW draw and hourly boundary profiles remain required.",hydro is null?"Not declared":$"{hydro.Circuits.Length} circuits · {hydro.Terminals.Length} emitters · {hydro.Tanks.Length} tanks",hydro is null?"TEMPLATE":"OVERRIDE",hydro is not null));
            result.Add(new SystemParameterRow("Stage72R6PumpInventory","Physical pumps (R6)",
                "Frozen PumpId, circuit/service links, design hydraulic limits, motor heat location and native source identity; actual hourly source required separately",
                string.IsNullOrWhiteSpace(defaultState.PhysicalPumpInventoryJson)?"Not declared":defaultState.PhysicalPumpInventoryJson!.Split(';',StringSplitOptions.RemoveEmptyEntries).Length.ToString()+" physical pump(s)",
                string.IsNullOrWhiteSpace(defaultState.PhysicalPumpInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.PhysicalPumpInventoryJson)));
            result.Add(new SystemParameterRow("Stage72R8HydraulicInventory","Hydraulic network (R8)",
                "Explicit variable-speed quadratic resistance, circuit fluid properties, design delta T and normative pump coefficient. Full native hourly circuit plan needed.",
                string.IsNullOrWhiteSpace(defaultState.HydraulicInventoryJson)?"Not declared":defaultState.HydraulicInventoryJson!.Split(';',StringSplitOptions.RemoveEmptyEntries).Length.ToString()+" hydraulic control row(s)",
                string.IsNullOrWhiteSpace(defaultState.HydraulicInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.HydraulicInventoryJson)));
            result.Add(new SystemParameterRow("Stage72R9PumpRoutingInventory","Common-header heat routing (R9)",
                "PumpId|HYDRAULIC_NETWORK:VERIFIED_FULLY_MIXED_HEADER:Evidence|optional zone circuit. Never creates hourly source results.",
                string.IsNullOrWhiteSpace(defaultState.PumpRoutingInventoryJson)?"Not declared":defaultState.PumpRoutingInventoryJson!.Split(';',StringSplitOptions.RemoveEmptyEntries).Length.ToString()+" routing row(s)",
                string.IsNullOrWhiteSpace(defaultState.PumpRoutingInventoryJson)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.PumpRoutingInventoryJson)));
            result.Add(new SystemParameterRow("Stage5EHeatBasisPolicy","Normative heat-basis ownership",
                "Original ISO 52016 baseline (no automatic rebasing)",
                defaultState.PhysicalHeatBasisPolicy,
                defaultState.PhysicalHeatBasisPolicy=="AUDIT_ONLY"?"TEMPLATE":"OVERRIDE",
                defaultState.PhysicalHeatBasisPolicy!="AUDIT_ONLY"));
            return result;
        }
        if(section=="Distribution" && workspace=="Building")
        {
                var graph=ActiveMultiEmitterGraph();
                Add(EquipmentActionKeys.BuildingDistributionInfo,"Shared circuit registry",
                    "One circuit is authored once and connected by stable ID. Zone emitters inherit its design temperatures.",
                    $"{graph.Circuits.Length} shared circuits",false,true);
                foreach(var service in new[]{"Heating","Cooling"})
                    Add(EquipmentActionKeys.BuildingAddCircuitPrefix+service,"Add "+service.ToLowerInvariant()+" circuit",
                        "Creates a project-wide circuit, not one per zone or System Set.","Add…",false,true);
                foreach(var c in graph.Circuits)
                {
                    var key=EquipmentActionKeys.CircuitRowPrefix+c.Id+":";
                    Add(key+"Header",c.Name,$"{c.Supply:0.###}/{c.Return:0.###} °C",c.Id,true,true);
                    Add(key+"Name","  Circuit name","Building-owned physical circuit",c.Name,true,true);
                    Add(key+"Temperatures","  Design supply / return","One source for all linked zone emitters",
                        $"{c.Supply:0.###}/{c.Return:0.###} °C",true,true);
                    Add(key+"Curve","  Supply-temperature curve","Controller is owned by the distribution circuit",
                        c.SupplyCurve is {Length:>0}?$"{c.SupplyCurve.Length} points":"Fixed design / no curve",true,true);
                    Add(key+"Delete","  Remove circuit","Reject if generator, storage or emitter references remain",
                        "Remove…",true,true);
                }
                return result;
            }

        if(workspace is "Heating" or "Cooling")
        {
            var isHeating=workspace=="Heating";
            var preset=isHeating?a.Heating:a.Cooling;
            var active=preset is not ("INHERIT" or "NOT_INSTALLED")&&!SystemPresetCatalog.IsNotInstalled(preset);
            var emission=isHeating?a.HeatingEmission:a.CoolingEmission;
            var effectiveEmission=emission!="TEMPLATE"&&active&&PhysicalSystemUiCatalog.Capability(workspace,"Emission",emission,preset,null).Enabled?emission:null;
            void Layer(string layer,string value,string template)
            {
                var key=workspace+layer;
                var compatible=active&&PhysicalSystemUiCatalog.Capability(workspace,layer,value,preset,effectiveEmission).Enabled;
                Add(key,layer,template,PhysicalSystemUiCatalog.Human(value),value!="TEMPLATE",compatible);
            }
            var source=isHeating?ResolvedHeatingBaseTemplate():null;
            if(section=="Emission")
            {
                var graph=ActiveMultiEmitterGraph();
                var terminals=graph.Terminals.Where(t=>t.SetId==a.StableId&&t.Service==workspace).ToArray();
                void Row(string k,string label,string value)=>Add(k,label,value,value,true,active||IsExistingDraftEquipmentForUi(k));
                Row(EquipmentActionKeys.AddEmitter,"Add emitter (configuration)","Select terminal technology");
                if(terminals.Length>0)Row(EquipmentActionKeys.EmitterCircuitAdmission,"Multi-emitter admission",$"{terminals.Length} definitions · Not used by Calculate");
                foreach(var t in terminals)
                {
                    var k=EquipmentActionKeys.EmitterRowPrefix+t.Id+":";
                    Row(k+"Header","▾  "+PhysicalSystemUiCatalog.Human(t.Technology),t.Id[..Math.Min(11,t.Id.Length)]);
                    if(MultiEmitterAuthoring.Hydronic(t.Technology))
                    {
                        Row(k+"Circuit","  Connected circuit",graph.Circuits.FirstOrDefault(c=>c.Id==t.CircuitId)?.Name??"Not connected");
                        Row(k+"Reference","  Rated water / room temperatures",$"{MultiEmitterAuthoring.Number(t.RefSupply)} / {MultiEmitterAuthoring.Number(t.RefReturn)} / {MultiEmitterAuthoring.Number(t.RefRoom)} °C");
                    }
                    Row(k+"Power","  Rated output per zone",MultiEmitterAuthoring.Number(t.RatedWattsPerZone)+" W");
                    if(t.Technology=="RADIATOR")Row(k+"Exponent","  Radiator exponent n",MultiEmitterAuthoring.Number(t.Exponent));
                    Row(k+"Convective","  Convective fraction",t.ConvectiveFraction.HasValue?$"{t.ConvectiveFraction:P1}":"Not declared");
                    Row(k+"Sensor","  Controlled temperature",t.Sensor=="AIR"?"Room air":"Operative");
                    Row(k+"Control","  Control algorithm",t.Algorithm);
                    Row(k+"Setpoint","  Control target",t.SetpointMode=="ZONE"?"Zone setpoint":$"{t.SetpointMode}: {MultiEmitterAuthoring.Number(t.Target)} °C");
                    if(t.Algorithm=="ON_OFF")Row(k+"Hysteresis","  Hysteresis",MultiEmitterAuthoring.Number(t.Hysteresis)+" K");
                    else {Row(k+"PBand","  P band",MultiEmitterAuthoring.Number(t.PBand)+" K");if(t.Algorithm=="PI")Row(k+"Integral","  Integral time",MultiEmitterAuthoring.Number(t.IntegralMinutes)+" min");}
                    if(MultiEmitterAuthoring.RadiantCooling(t))Row(k+"DewPoint","  Dew-point protection",t.DewPointProtection?"Required (not executed)":"Not declared");
                    Row(k+"Delete","  Remove emitter","Remove definition");
                }
                Layer("Emission",emission,isHeating
                    ?source?.Emission??PhysicalSystemUiCatalog.TemplateEmission(workspace,preset)
                    :CoolingSourceValue("CoolingEmission"));
                // R7A: same simple four-column table for both services. Basic
                // shows only the inputs meaningful for the selected technology.
                var prefix=workspace+"Emitter";
                var selectedEmission=effectiveEmission??emission;
                if(selectedEmission=="TEMPLATE")selectedEmission= isHeating
                    ? (source?.Emission?.Contains("radiator",StringComparison.OrdinalIgnoreCase)==true?"RADIATOR":
                       source?.Emission?.Contains("surface",StringComparison.OrdinalIgnoreCase)==true?"FLOOR_HEATING":"UNSPECIFIED")
                    : PhysicalSystemUiCatalog.TemplateEmission(workspace,preset).Contains("ceiling",StringComparison.OrdinalIgnoreCase)?"COOLING_CEILING":"UNSPECIFIED";
                var rawSubtype=isHeating?a.HeatingEmitterSubtype:a.CoolingEmitterSubtype;
                var subtype=rawSubtype=="AUTO"?EmitterDefaultSubtype(workspace,selectedEmission):rawSubtype;
                var hasExponent=isHeating && IsRadiatorEmitter(selectedEmission);
                var hasWater=IsHydronicEmitter(workspace,selectedEmission);
                var power=isHeating?a.HeatingEmitterPower:a.CoolingEmitterPower;
                var powerUnit=isHeating?a.HeatingEmitterPowerUnit:a.CoolingEmitterPowerUnit;
                var reference=isHeating?a.HeatingEmitterReference:a.CoolingEmitterReference;
                var sensor=isHeating?a.HeatingEmitterSensor:a.CoolingEmitterSensor;
                var algorithm=isHeating?a.HeatingEmitterControl:a.CoolingEmitterControl;
                var actuator=isHeating?a.HeatingEmitterActuator:a.CoolingEmitterActuator;
                var convective=isHeating?a.HeatingEmitterConvective:a.CoolingEmitterConvective;
                var sourceConvective=EmitterDefaultConvective(workspace,selectedEmission,subtype);
                Add(prefix+"Subtype","Emitter subtype",PhysicalSystemUiCatalog.Human(subtype),
                    PhysicalSystemUiCatalog.Human(subtype),rawSubtype!="AUTO",active && IsRadiatorEmitter(selectedEmission));
                Add(prefix+"Power","Rated power","Unspecified = 1,000,000 W per installed zone",
                    power.HasValue?$"{power.Value:0.###} {(powerUnit=="W_M2"?"W/m²":"W")}":"Unlimited · 1,000,000 W",
                    power.HasValue,active);
                Add(prefix+"Reference","Reference temperatures",EmitterReferenceDefault(workspace,selectedEmission),
                    reference=="AUTO"?EmitterReferenceDefault(workspace,selectedEmission):reference,
                    reference!="AUTO",active && (hasWater||hasExponent));
                if(hasExponent)Add(prefix+"Exponent","Exponent n","1.30 (illustrative)",
                    $"{(a.HeatingEmitterExponent??1.30d):0.00#}",a.HeatingEmitterExponent.HasValue,active);
                Add(prefix+"Convective","Convective fraction",
                    $"{sourceConvective*100:0.#}% · UNI NA.11 draft",
                    $"{(convective??sourceConvective)*100:0.###}%",convective.HasValue,active);
                if(hasWater)Add(prefix+"Circuit",isHeating?"Heating circuit":"Cooling circuit",
                    "From Distribution",PhysicalSystemUiCatalog.Human(isHeating?a.HeatingDistribution:a.CoolingDistribution),
                    false,active);
                Add(prefix+"Sensor","Controlled temperature","Room air / operative",
                    sensor=="OPERATIVE"?"Operative temperature":"Room air temperature",sensor!=(isHeating?"AIR":"OPERATIVE"),active);
                Add(prefix+"Control","Control algorithm","On/Off / P / PI",
                    algorithm=="ON_OFF"?"On/Off":algorithm=="P"?"Proportional (P)":"PI",algorithm!=(isHeating?"P":"PI"),active);
                var effectiveActuator=actuator=="AUTO"?EmitterDefaultActuator(workspace,selectedEmission):actuator;
                Add(prefix+"Actuator","Control actuator","From emitter type",PhysicalSystemUiCatalog.Human(effectiveActuator),actuator!="AUTO",active);
                Add(prefix+"Setpoint","Temperature setpoint","From Functional profile","From Functional profile",false,active);
                var pBand=isHeating?a.HeatingEmitterPBand:a.CoolingEmitterPBand;
                var integral=isHeating?a.HeatingEmitterIntegralMinutes:a.CoolingEmitterIntegralMinutes;
                var hysteresis=isHeating?a.HeatingEmitterHysteresis:a.CoolingEmitterHysteresis;
                if(algorithm is "P" or "PI") Add(prefix+"PBand","Proportional band","Not declared",
                    pBand.HasValue?$"{pBand:0.###} K":"Not declared",pBand.HasValue,active);
                if(algorithm=="PI")Add(prefix+"IntegralMinutes","Integral time","Not declared",
                    integral.HasValue?$"{integral:0.###} min":"Not declared",integral.HasValue,active);
                if(algorithm=="ON_OFF")Add(prefix+"Hysteresis","Switching hysteresis","Not declared",
                    hysteresis.HasValue?$"{hysteresis:0.###} K":"Not declared",hysteresis.HasValue,active);
                Add(prefix+"ThermalModel","Emitter thermal model",hasExponent?"Quasi-steady C.4 (optional)":
                    selectedEmission is "FLOOR_HEATING" or "SURFACE_HEATING" or "COOLING_CEILING" or "ACTIVATED_SLAB"?"Embedded surface (requires coupling)":"Equipment-specific (requires coupling)",
                    hasExponent?"Quasi-steady (requires C.4 admission)":
                    "Type-specific solver required; not automatically admitted",false,active);
                // HF2: H5056 emitter/control/accounting q-losses belong to the existing
                // Emission/Control/Accounting selections (SystemCalculationEffect -> Info).
                // Do not render three additional pseudo-input rows for these same values.
                var en2=isHeating?a.HeatingEn2:a.CoolingEn2;
                var en2Key=workspace+"En2";
                void En2(string field,string label,string def,string value,bool selected)
                    =>Add(en2Key+field,label,def,value,selected,
                        active && (field=="Mode" || en2.Mode is "PREPARE" or "HEATING_MONTHLY" or "HOURLY_PERFORMANCE"));
                // Technical source fields are still serialized and can be expanded in
                // Advanced; the standard name is already printed in the section title.
                En2("Mode","Optional normative emission assessment","OFF — H505x and physical Calculate unchanged",en2.Mode,en2.Mode!="OFF");
                En2("Method","reference calculation method","UNDECLARED",en2.Method,en2.Method!="UNDECLARED");
                En2("Applicability","room-height branch; at h=4 m explicit choice","UNDECLARED",en2.Applicability,en2.Applicability!="UNDECLARED");
                En2("DataBasis","verified source type","UNDECLARED",en2.DataBasis,en2.DataBasis!="UNDECLARED");
                En2("AuthorityReference","full edition/certificate or INFORMATIVE Annex B label","Not declared",en2.AuthorityReference,!string.IsNullOrEmpty(en2.AuthorityReference));
                En2("Jurisdiction","national/regional jurisdiction","Not declared",en2.Jurisdiction,!string.IsNullOrEmpty(en2.Jurisdiction));
                En2("EmitterCategory","exact source-backed emitter category","Not declared",en2.EmitterCategory,!string.IsNullOrEmpty(en2.EmitterCategory));
                En2("ControllerCategory","exact controller category","Not declared",en2.ControllerCategory,!string.IsNullOrEmpty(en2.ControllerCategory));
                En2("AutomationCategory","exact room automation category","Not declared",en2.AutomationCategory,!string.IsNullOrEmpty(en2.AutomationCategory));
                En2("HydraulicCategory","exact hydraulic balancing class","Not declared",en2.HydraulicCategory,!string.IsNullOrEmpty(en2.HydraulicCategory));
                En2("RoomHeightByZone","real physical room heights per zone [m]","zoneId|metres;... (not volume/floor area)",en2.RoomHeightByZone,!string.IsNullOrEmpty(en2.RoomHeightByZone));
                En2("AuxiliaryOwnership","exclusive owner of emission auxiliary electricity","UNDECLARED",en2.AuxiliaryOwnership,en2.AuxiliaryOwnership!="UNDECLARED");
                En2("AuxiliaryDeviceId","globally unique emission auxiliary device ID","Not declared",en2.AuxiliaryDeviceId,!string.IsNullOrEmpty(en2.AuxiliaryDeviceId));
                En2("AuxiliaryConfiguration","B.13/B.14 or PRODUCT fan power, count, calendar year, boundary and 12 sourced operating-hour values","basis=B13;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=fan_coil_unit;count=1;hours=...;hours_source=OPERATION:...",en2.AuxiliaryConfiguration,!string.IsNullOrEmpty(en2.AuxiliaryConfiguration));
                En2("DeclaredTemperatureVariationK","optional source-declared combined temperature variation","Not declared",en2.DeclaredTemperatureVariationK?.ToString("R",System.Globalization.CultureInfo.InvariantCulture)??"Not declared",en2.DeclaredTemperatureVariationK.HasValue);
                En2("VariationSourceReference","explicit reference for temperature variation components","Not declared",en2.VariationSourceReference,!string.IsNullOrEmpty(en2.VariationSourceReference));
                if(isHeating)
                    En2("MonthlyHeatingComponentsK","monthly manual signed coefficients: str,ctr,emb,rad,im_ctr,im_emit,hydr,aut [K]","8 manually declared OR Annex B category selection (MONTHLY only)",en2.MonthlyHeatingComponentsK,!string.IsNullOrWhiteSpace(en2.MonthlyHeatingComponentsK));
                En2("AnnexBCategorySelection",isHeating
                        ?"Annex B heating: monthly B.1–B.10 or hourly B.5/B.6 (informative)"
                        :"Annex B.11 cooling: signed hourly categories (informative)",
                    isHeating?"table=B6;system=room_temperature;control=high_control_quality":"table=B11;control=pi_optimized;cert=certified;system=ceiling_cooling;automation=standalone",
                    en2.AnnexBCategorySelection,!string.IsNullOrWhiteSpace(en2.AnnexBCategorySelection));
                var en2Readiness=en2.Mode=="OFF"?"OFF — no normative emission performance":
                    en2.Mode=="HEATING_MONTHLY"?"Monthly research-only; Annex B source and auxiliary ownership checked on assignment":en2.Mode=="HOURLY_PERFORMANCE"?"Hourly ISO52016 research two-pass; separate normative ledger, signed source required":"PREPARE — static only";
                Add(en2Key+"Readiness","Calculation status",en2Readiness,en2Readiness,false,active);
                if(isHeating)
                {
                    Layer("Control",a.HeatingControl,source?.Control??PhysicalSystemUiCatalog.TemplateControl(workspace,preset));
                    Add("HeatingC4Mode","EN 15316-1 C.4: physical ON/OFF emitter","OFF (legacy hourly calculation unchanged)",a.HeatingC4Mode,a.HeatingC4Mode!="OFF",active);
                    var c4Active=active && a.HeatingC4Mode=="ON_OFF";
                    Add("HeatingC4NominalPower","C.4: nominal rated emitter power Φn","Not declared",V(a.HeatingC4NominalPower," kW"),a.HeatingC4NominalPower.HasValue,c4Active);
                    Add("HeatingC4MeanDelta","C.4: nominal arithmetic mean water/room ΔTn","Not declared",V(a.HeatingC4MeanDelta," K"),a.HeatingC4MeanDelta.HasValue,c4Active);
                    Add("HeatingC4WaterDelta","C.4: nominal supply-return δTn","Not declared",V(a.HeatingC4WaterDelta," K"),a.HeatingC4WaterDelta.HasValue,c4Active);
                    Add("HeatingC4Exponent","C.4: rated emitter exponent n","Not declared (no assumed 1.1/1.3)",V(a.HeatingC4Exponent),a.HeatingC4Exponent.HasValue,c4Active);
                    Add("HeatingC4VolumetricHeatCapacity","C.4: water volumetric heat capacity ρcp","Not declared",V(a.HeatingC4VolumetricHeatCapacity," kWh/(m³ K)"),a.HeatingC4VolumetricHeatCapacity.HasValue,c4Active);
                    Add("HeatingC4MaximumFlow","C.4: maximum emitter inlet temperature","Not declared",V(a.HeatingC4MaximumFlow," °C"),a.HeatingC4MaximumFlow.HasValue,c4Active);
                    Add("HeatingC4DutyFraction","C.4: target fraction of allowed ON time","Not declared",V(a.HeatingC4DutyFraction),a.HeatingC4DutyFraction.HasValue,c4Active);
                    Add("HeatingC4Hydraulics","C.4: hydraulic connection","Not declared",a.HeatingC4Hydraulics,a.HeatingC4Hydraulics!="UNDECLARED",c4Active);
                    Add("HeatingC4PowerScope","C.4: nominal power applies to","Not declared; no implicit per-zone multiplier",a.HeatingC4PowerScope,a.HeatingC4PowerScope!="UNDECLARED",c4Active);
                    Add("HeatingC4Branches","C.4: zone hydraulic branches","zoneId|rated kW|external UA W/K; ...; independent branches only",a.HeatingC4Branches??"Not declared",a.HeatingC4Branches is not null,c4Active);
                    Add("HeatingC4StorageOutlet","C.4: storage outlet control","Must explicitly locate thermostatic mixer for storage coupling",a.HeatingC4StorageOutlet,a.HeatingC4StorageOutlet!="UNDECLARED",c4Active);
                    Add("HeatingC4DistributionPlacement","C.4: external pipe topology","Return-only pipe segment AFTER emitter; supply side insulated / UA=0",a.HeatingC4DistributionPlacement,a.HeatingC4DistributionPlacement!="UNDECLARED",c4Active);
                    var c4Draft=new EawEn15316C4EmissionAuthoring(
                        a.HeatingC4Mode,a.HeatingC4NominalPower,a.HeatingC4MeanDelta,a.HeatingC4WaterDelta,
                        a.HeatingC4Exponent,a.HeatingC4VolumetricHeatCapacity,a.HeatingC4MaximumFlow,
                        a.HeatingC4DutyFraction,a.HeatingC4Hydraulics=="UNDECLARED"?null:a.HeatingC4Hydraulics,
                        a.HeatingC4PowerScope=="UNDECLARED"?null:a.HeatingC4PowerScope,$"ZONE_MANAGER:{a.StableId}")
                    { BranchDefinition=a.HeatingC4Branches,
                      StorageOutletControl=a.HeatingC4StorageOutlet,
                      DistributionPlacement=a.HeatingC4DistributionPlacement };
                    var c4Missing=c4Draft.MissingFields();
                    var c4State=a.HeatingC4Mode=="OFF" ? "OFF — existing hourly calculation unchanged"
                        : c4Missing.Count>0 ? "UNRESOLVED: "+string.Join(", ",c4Missing)
                        : "READY FOR FREEZE — C.4 hourly use begins in Stage 3B";
                    Add("HeatingC4Readiness","C.4: frozen-contract readiness",c4State,c4State,false,active);
                    Add("HeatingAccounting","Heat cost accounting",HeatingSourceValue("HeatingAccounting"),
                        PhysicalSystemUiCatalog.Human(a.HeatingAccounting),a.HeatingAccounting!="TEMPLATE",active);
                }
            }
            if(section=="Distribution")
            {
                var graph=ActiveMultiEmitterGraph();
                // Building scope owns one set of physical design temperatures.
                // Zone service pages only show the available circuit identities.
                Add(EquipmentActionKeys.BuildingCircuitReference, "Shared distribution circuits", "Edit in Systems > Building > Distribution.",
                    string.Join("; ",graph.Circuits.Where(c=>c.Service==workspace)
                        .Select(c=>$"{c.Name}: {c.Supply:0.###}/{c.Return:0.###} °C")),false,true);

                Layer("Distribution",isHeating?a.HeatingDistribution:a.CoolingDistribution,isHeating
                    ?source?.Distribution??PhysicalSystemUiCatalog.TemplateDistribution(workspace,preset)
                    :CoolingSourceValue("CoolingDistribution"));
                if(isHeating)
                {
                    Add("HeatingSupplyControl","Supply temperature control",
                        "Source-defined native heating circuit; selection is a UI declaration until hourly controller admission",
                        DistributionLabel(a.HeatingSupplyControl),a.HeatingSupplyControl!="SOURCE_DEFINED",active);
                    if(a.HeatingSupplyControl is "WEATHER_COMPENSATED" or "OUTDOOR_ADAPTIVE" || a.HeatingSupplyCurveJson.Length>0)
                        Add("HeatingSupplyCurve","Supply temperature curve","Not declared",SupplyCurveSummary("Heating"),a.HeatingSupplyCurveJson.Length>0,active);
                    Add("HeatingPumpControl","Pump control",
                        "Native physical pump inventory governs accepted hourly pumping; UI selection is not a pump override",
                        DistributionLabel(a.HeatingPumpControl),a.HeatingPumpControl!="SOURCE_DEFINED",active);
                    Add("HeatingPipeInsulation","Pipe insulation δ/d (all unless branch overridden)",HeatingSourceValue("HeatingPipeInsulation"),
                        PhysicalSystemUiCatalog.PipeInsulationLabel(a.HeatingPipeInsulation),a.HeatingPipeInsulation!="TEMPLATE",active);
                    Add("HeatingBranchInsulation","Branch pipe insulation δ/d",HeatingSourceValue("HeatingBranchInsulation"),
                        PhysicalSystemUiCatalog.PipeInsulationLabel(a.HeatingBranchInsulation),a.HeatingBranchInsulation!="TEMPLATE",active);
                    Add("HeatingFittingsInsulated","Heating pipe fittings insulation (all sections)",HeatingSourceValue("HeatingFittingsInsulated"),
                        a.HeatingFittingsInsulated is bool fi?(fi?"Insulated":"Not insulated"):"TEMPLATE",a.HeatingFittingsInsulated.HasValue,active);
                    Add("HeatingDistributionLength","Distribution pipe length", "H5056 Table 26, auto BF-based length",V(a.HeatingDistributionLength," m"),a.HeatingDistributionLength.HasValue,active);
                    Add("HeatingRiserLength","Riser pipe length", "H5056 Table 26, auto BF-based length",V(a.HeatingRiserLength," m"),a.HeatingRiserLength.HasValue,active);
                    Add("HeatingBranchLength","Branch pipe length", "H5056 Table 26, auto BF-based length",V(a.HeatingBranchLength," m"),a.HeatingBranchLength.HasValue,active);
                    var preview=HeatingCurve(out var curveReason);
                    result.Add(new SystemParameterRow(EquipmentActionKeys.HeatingCurve,"Resolved hourly heating characteristic",curveReason,preview is null?"Unavailable — declare curve inputs":"View supply / return / source curve…","UI_ACTION",false));
                    Add("HeatingCurveIndoor","Hourly curve: indoor design temperature", "Unresolved; project declaration required",V(a.HeatingCurveIndoor," °C"),a.HeatingCurveIndoor.HasValue,active);
                    Add("HeatingCurveOutdoorDesign","Hourly curve: outdoor design temperature", "Unresolved; project declaration required",V(a.HeatingCurveOutdoorDesign," °C"),a.HeatingCurveOutdoorDesign.HasValue,active);
                    Add("HeatingCurveLimit","Hourly curve: outdoor heating limit", "Unresolved; project declaration required",V(a.HeatingCurveLimit," °C"),a.HeatingCurveLimit.HasValue,active);
                    Add("HeatingExternalPipeAmbient","Hourly external pipe ambient temperature", "Unresolved; no outside loss UA assigned",V(a.HeatingExternalPipeAmbient," °C"),a.HeatingExternalPipeAmbient.HasValue,active);
                    Add("HeatingFlowDesign","Design supply temperature", HeatingSourceValue("HeatingFlowDesign"),V(a.HeatingFlowDesign," °C"),a.HeatingFlowDesign.HasValue,active);
                    Add("HeatingReturnDesign","Design return temperature", HeatingSourceValue("HeatingReturnDesign"),V(a.HeatingReturnDesign," °C"),a.HeatingReturnDesign.HasValue,active);
                    Add("HeatingDistributionLocation","Distribution pipe location", "H5056 physical circuit source",a.HeatingDistributionLocation,a.HeatingDistributionLocation!="TEMPLATE",active);
                    Add("HeatingRiserLocation","Riser pipe location", "H5056 physical circuit source",a.HeatingRiserLocation,a.HeatingRiserLocation!="TEMPLATE",active);
                }
                else if(a.CoolingEmission is "FAN_COIL" or "COOLING_CEILING" or "ACTIVATED_SLAB" or "INDUCTION" ||
                        a.CoolingEmission=="TEMPLATE" && preset is "WATER_COOLED_CENTRAL_COMPRESSION" or "DISTRICT_COOLING")
                {
                    // No hydronic pipe, water temperature or pump editor for DX / air cooling.
                    // Symmetric table. Cooling rows intentionally do NOT populate H5056
                    // heating DTOs or claim they drive H5058 / EN15316-3 until qualified.
                    const string coolingDraft="Cooling authoring only — not yet coupled to native hourly hydraulics, pipe losses, pump dispatch or H5058 reporting";
                    Add("CoolingFlowDesign","Design supply temperature",coolingDraft,VC(a.CoolingFlowDesign," °C"),a.CoolingFlowDesign.HasValue,active);
                    Add("CoolingReturnDesign","Design return temperature",coolingDraft,VC(a.CoolingReturnDesign," °C"),a.CoolingReturnDesign.HasValue,active);
                    Add("CoolingSupplyControl","Supply temperature control",coolingDraft,DistributionLabel(a.CoolingSupplyControl),a.CoolingSupplyControl!="SOURCE_DEFINED",active);
                    if(a.CoolingSupplyControl=="OUTDOOR_ADAPTIVE" || a.CoolingSupplyCurveJson.Length>0)
                        Add("CoolingSupplyCurve","Supply temperature curve","Not declared",SupplyCurveSummary("Cooling"),a.CoolingSupplyCurveJson.Length>0,active);
                    Add("CoolingCondensationProtection","Condensation protection",
                        "Required for radiant surfaces; UI does not independently enforce dew point or certify operation",
                        DistributionLabel(a.CoolingCondensationProtection),a.CoolingCondensationProtection!="AUTO_REQUIRED",active);
                    Add("CoolingDistributionLength","Distribution pipe length",coolingDraft,VC(a.CoolingDistributionLength," m"),a.CoolingDistributionLength.HasValue,active);
                    Add("CoolingRiserLength","Riser pipe length",coolingDraft,VC(a.CoolingRiserLength," m"),a.CoolingRiserLength.HasValue,active);
                    Add("CoolingBranchLength","Branch pipe length",coolingDraft,VC(a.CoolingBranchLength," m"),a.CoolingBranchLength.HasValue,active);
                    Add("CoolingPipeInsulation","Pipe insulation",coolingDraft,DistributionLabel(a.CoolingPipeInsulation),a.CoolingPipeInsulation!="UNDECLARED",active);
                    Add("CoolingDistributionLocation","Distribution pipe location",coolingDraft,DistributionLabel(a.CoolingDistributionLocation),a.CoolingDistributionLocation!="UNDECLARED",active);
                    Add("CoolingRiserLocation","Riser pipe location",coolingDraft,DistributionLabel(a.CoolingRiserLocation),a.CoolingRiserLocation!="UNDECLARED",active);
                    Add("CoolingPumpControl","Pump control",coolingDraft,DistributionLabel(a.CoolingPumpControl),a.CoolingPumpControl!="SOURCE_DEFINED",active);
                    Add("CoolingExternalPipeAmbient","External pipe ambient temperature",coolingDraft,VC(a.CoolingExternalPipeAmbient," °C"),a.CoolingExternalPipeAmbient.HasValue,active);
                }
            }
            if(section=="Generation")
            {
                Add(workspace+"Preset","System template",PhysicalSystemUiCatalog.Human(preset),PhysicalSystemUiCatalog.Human(preset),false,true);
                if(!isHeating)Add("CoolingEquipment","Cooling capacity / topology / pumps / heat supply","Existing building installation",a.CoolingEquipment is null?"Template":$"{V(a.CoolingEquipment.NominalCapacityKilowatts," kW")}; AHU-only {a.CoolingEquipment.RltOnlyBranch is not null}; static pump {a.CoolingEquipment.StaticPump is not null}; RLT pump {a.CoolingEquipment.RltPump is not null || a.CoolingEquipment.RltOnlyBranch is not null}; heat supply {a.CoolingEquipment.AbsorptionHeatCarrier?.ToString()??"Template"}",a.CoolingEquipment is not null,active && a.IsDefault && ActiveCoolingData().Length==1 && _generationRegistry.Groups.Count()==0);
                if(!isHeating)Add("CoolingGenerationEer","Generator EER / COP",CoolingSourceValue("CoolingGenerationEer"),CoolingSourceValue("CoolingGenerationEer"),false,true);
                if(isHeating)
                {
                    Add("HeatingGeneratorMaxAvailable","Maximum available thermal output",
                        a.HeatingGeneratorMaxAvailable is { } max ? $"{max:0.###} kW" : "Not declared",
                        V(a.HeatingGeneratorMaxAvailable," kW"),a.HeatingGeneratorMaxAvailable.HasValue,active);
                    var isElectricHp=SystemPresetCatalog.Normalize(preset) is "AIR_WATER_HEAT_PUMP" or "GROUNDWATER_HEAT_PUMP";
                    if(ActiveHeatingDefinitions().Any(d=>d.GeneratorClassification?.Section18BoilerFamily is not null || d.GeneratorClassification?.Section18BoilerSelector is not null))
                        Add("HeatingBoilerSourceMetadata","Boiler year / nominal power",BoilerSourceMetadata(),BoilerSourceMetadata(),false,active);
                    if(!isElectricHp)
                        Add("HeatingGeneratorEfficiency","Generator full-load efficiency",HeatingSourceValue("HeatingGeneratorEfficiency"),
                            V(a.HeatingGeneratorEfficiency),a.HeatingGeneratorEfficiency.HasValue,active);
                    if(isElectricHp)
                        Add("HeatingHeatPumpF0","Heat pump thermodynamic factor f0",HeatingSourceValue("HeatingHeatPumpF0"),
                            V(a.HeatingHeatPumpF0),a.HeatingHeatPumpF0.HasValue,active);
                }
            }
            if(section=="Storage"&&isHeating)
            {
                var hasStorage=ActiveHeatingDefinitions().Any(d=>H5056HeatingStorageCatalog.TryResolve(d.Preset,d.HeatingStorageAuthoring,out _));
                Add("HeatingStorageVolume","Heating storage volume",hasStorage?"H5056 source storage":"No registered heating storage in this template",
                    V(a.HeatingStorageVolume," l"),a.HeatingStorageVolume.HasValue,active&&hasStorage);
                Add("HeatingStorageHourlyMode","Hourly hydraulic topology", "OFF unless explicitly selected; NOT H5056 monthly", a.HeatingStorageHourlyMode, a.HeatingStorageHourlyMode!="OFF",active&&hasStorage);
                if(a.HeatingStorageHourlyMode!="OFF")
                    Add("HeatingStoragePhysicalId","Physical storage ID","Stable per System Set and persisted in Grasshopper; shared tank linking requires explicit device graph", StorageIdentity.GetOrCreate(a.StableId,a.HeatingStoragePhysicalId),true,false);
                if(a.HeatingStorageHourlyMode!="OFF")
                {
                    Add("HeatingStorageDensity","Hourly Storage: Density","Physical user input; no implicit equipment defaults",V(a.HeatingStorageDensity," kg/L"),a.HeatingStorageDensity.HasValue,active&&hasStorage);
                    Add("HeatingStorageHeatCapacity","Hourly Storage: HeatCapacity","Physical user input; no implicit equipment defaults",V(a.HeatingStorageHeatCapacity," kWh/(kg K)"),a.HeatingStorageHeatCapacity.HasValue,active&&hasStorage);
                    Add("HeatingStorageUa","Hourly Storage: Ua","Physical user input; no implicit equipment defaults",V(a.HeatingStorageUa," W/K"),a.HeatingStorageUa.HasValue,active&&hasStorage);
                    Add("HeatingStorageAmbient","Hourly Storage: Ambient","Physical user input; no implicit equipment defaults",V(a.HeatingStorageAmbient," °C"),a.HeatingStorageAmbient.HasValue,active&&hasStorage);
                    Add("HeatingStorageMinimum","Hourly Storage: Minimum","Physical user input; no implicit equipment defaults",V(a.HeatingStorageMinimum," °C"),a.HeatingStorageMinimum.HasValue,active&&hasStorage);
                    Add("HeatingStorageMaximum","Hourly Storage: Maximum","Physical user input; no implicit equipment defaults",V(a.HeatingStorageMaximum," °C"),a.HeatingStorageMaximum.HasValue,active&&hasStorage);
                    Add("HeatingStorageInitial","Hourly Storage: Initial","Physical user input; no implicit equipment defaults",V(a.HeatingStorageInitial," °C"),a.HeatingStorageInitial.HasValue,active&&hasStorage);
                    Add("HeatingStorageTarget","Hourly Storage: Target","Physical user input; no implicit equipment defaults",V(a.HeatingStorageTarget," °C"),a.HeatingStorageTarget.HasValue,active&&hasStorage);
                    Add("HeatingStorageSource","Hourly Storage: Source","Physical user input; no implicit equipment defaults",V(a.HeatingStorageSource," °C"),a.HeatingStorageSource.HasValue,active&&hasStorage);
                    Add("HeatingStorageChargePower","Hourly Storage: ChargePower","Physical user input; no implicit equipment defaults",V(a.HeatingStorageChargePower," kW"),a.HeatingStorageChargePower.HasValue,active&&hasStorage);
                    Add("HeatingStorageDischargePower","Hourly Storage: DischargePower","Physical user input; no implicit equipment defaults",V(a.HeatingStorageDischargePower," kW"),a.HeatingStorageDischargePower.HasValue,active&&hasStorage);
                    if(IsCombinedTankMode(a.HeatingStorageHourlyMode))
                    {
                        Add("HeatingDhwInnerVolume","Inner potable tank: volume","Separate from outer heating-water volume",V(a.HeatingDhwInnerVolume," L"),a.HeatingDhwInnerVolume.HasValue,active&&hasStorage);
                        Add("HeatingDhwInnerDensity","Inner potable tank: density","Explicit potable-water property",V(a.HeatingDhwInnerDensity," kg/L"),a.HeatingDhwInnerDensity.HasValue,active&&hasStorage);
                        Add("HeatingDhwInnerCp","Inner potable tank: cp","Explicit potable-water heat capacity",V(a.HeatingDhwInnerCp," kWh/(kg K)"),a.HeatingDhwInnerCp.HasValue,active&&hasStorage);
                        Add("HeatingDhwInnerWallUa","Inner wall: UA","Heat exchange between isolated heating and potable inventories",V(a.HeatingDhwInnerWallUa," W/K"),a.HeatingDhwInnerWallUa.HasValue,active&&hasStorage);
                        Add("HeatingDhwInnerInitial","Inner potable tank: initial T","Explicit start temperature",V(a.HeatingDhwInnerInitial," °C"),a.HeatingDhwInnerInitial.HasValue,active&&hasStorage);
                        Add("HeatingDhwColdInlet","DHW cold-water inlet T","Required for demand energy -> litres, no defaults",V(a.HeatingDhwColdInlet," °C"),a.HeatingDhwColdInlet.HasValue,active&&hasStorage);
                        Add("HeatingDhwServiceOutlet","DHW minimum service T","Required potable service temperature, no defaults",V(a.HeatingDhwServiceOutlet," °C"),a.HeatingDhwServiceOutlet.HasValue,active&&hasStorage);
                        Add("HeatingDhwAuthored24h","Authored 24-hour DHW draw","Comma-separated 24 litre values at local hours 1..24; if absent use occupancy + B8110-5 demand",a.HeatingDhwAuthored24hLitres??"FALLBACK",a.HeatingDhwAuthored24hLitres is not null,active&&hasStorage);
                    }
                    if(a.HeatingStorageHourlyMode is "INDIRECT_CHARGE_DIRECT_DISCHARGE_HX" or "TANK_IN_TANK_INDIRECT_HX_CHARGE")
                    {
                        Add("HeatingStorageHxUa","Charge HX: UA","Finite counterflow HX; source and tank circuits separate",V(a.HeatingStorageHxUa," W/K"),a.HeatingStorageHxUa.HasValue,active&&hasStorage);
                        Add("HeatingStorageHxHotCapacity","Charge HX: Hot capacity rate","Hot stream mass flow * cp",V(a.HeatingStorageHxHotCapacity," kW/K"),a.HeatingStorageHxHotCapacity.HasValue,active&&hasStorage);
                        Add("HeatingStorageHxColdCapacity","Charge HX: Tank capacity rate","Tank recirculation mass flow * cp",V(a.HeatingStorageHxColdCapacity," kW/K"),a.HeatingStorageHxColdCapacity.HasValue,active&&hasStorage);
                    }
                }
            }

            return result;
        }
        if(workspace=="Ventilation")
        {
            var mechanical=SystemPresetCatalog.IsMechanicalVentilation(a.Ventilation);
            if(section=="System")Add("VentPreset","System template",PhysicalSystemUiCatalog.Human(a.Ventilation),PhysicalSystemUiCatalog.Human(a.Ventilation),false,true);
            if(section=="Airflow & Infiltration")
            {
                Add("VentAirflow","Design airflow",VentSourceValue("VentAirflow"),$"{a.VentAirflowMode}: {V(a.VentDesignAirflow," m³/h")}; coverage {a.VentMechanicalCoverage*100:0.#}%",a.VentAirflowMode!="AUTOMATIC"||a.VentDesignAirflow.HasValue||Math.Abs(a.VentMechanicalCoverage-1)>1e-9,mechanical);
                Add("BuildingN50","Building airtightness", "Building shell / typed provider",V(_buildingN50Override," 1/h"),_buildingN50Override.HasValue,true);
            }
            if(section=="Heat Recovery")Add("VentRecovery","Heat recovery",VentSourceValue("VentRecovery"),$"{a.VentHeatRecoveryMode}; ηT {V(a.VentHeatRecoveryTemperatureEfficiency)}; ηX {V(a.VentHeatRecoveryMoistureEfficiency)}; f_WRG {V(a.VentHeatRecoveryDuctCorrection)}",a.VentHeatRecoveryDuctCorrection.HasValue||a.VentHeatRecoveryMode!="TEMPLATE"||a.VentHeatRecoveryTemperatureEfficiency.HasValue||a.VentHeatRecoveryMoistureEfficiency.HasValue,mechanical);
            if(section=="Fans")Add("VentFans","Fan definition",VentSourceValue("VentFans"),a.VentFanDefinitionMode,a.VentFanDefinitionMode!="NORMATIVE_SFP"||a.VentSupplySfp.HasValue||a.VentExtractSfp.HasValue||a.VentSupplyPressureRise.HasValue||a.VentExtractPressureRise.HasValue||a.VentSupplyFanEfficiency.HasValue||a.VentExtractFanEfficiency.HasValue,mechanical);
            if(section=="Night Ventilation / Summer Bypass"){
                Add("VentNightAvailable","Night ventilation available","Template",BoolText(a.VentNightAvailable),a.VentNightAvailable.HasValue,mechanical||a.Ventilation=="NATURAL");
                Add("VentBypass","Summer bypass","Template",BoolText(a.VentSummerBypass),a.VentSummerBypass.HasValue,mechanical);
            }
            if(section=="Air Treatment")Add("VentTreatment","Air treatment","Template",$"{a.VentAirTreatmentMode}; heat {V(a.VentHeatingSupplyTemperatureLimit)}; cool {V(a.VentCoolingSupplyTemperatureLimit)}",a.VentAirTreatmentMode!="TEMPLATE"||a.VentHeatingSupplyTemperatureLimit.HasValue||a.VentCoolingSupplyTemperatureLimit.HasValue||a.VentSystemKind.HasValue||a.VentHumidifier is not null||a.VentAirHeating is not null,mechanical);
            if(section=="Advanced")Add("VentGhe","Ground heat exchanger","Template: H 0 / C 0",$"H {a.VentGroundHeatExchangerHeating:0.###} / C {a.VentGroundHeatExchangerCooling:0.###}",a.VentGroundHeatExchangerHeating!=0||a.VentGroundHeatExchangerCooling!=0,mechanical);
            return result;
        }
        if(workspace=="DHW")
        {
            void Row(string key,string label,string stored,string? source=null)
                => Add(key,label,source??DhwSourceValue(key),
                    key=="DhwInsulation" ? PhysicalSystemUiCatalog.PipeInsulationLabel(stored)
                        : PhysicalSystemUiCatalog.Human(stored),
                    stored!="TEMPLATE"&&stored!="INHERIT",true);
            if(section=="Emission")
            {
                Row("DhwFitting","Draw-off fitting",a.DhwFitting);
                Row("DhwAccounting","Consumption accounting",a.DhwAccounting);
                if(a.IsDefault&&a.Dhw is ("SAME_AS_HEATING" or IndependentDhwSystems.Mode)&&_model?.Zones.Count()==1)
                    Add("Ref15b3Hf2Dhw",a.Dhw==IndependentDhwSystems.Mode?"Independent electric generator + DHW demand":"Physical DHW outlet demand","Not declared (hourly HOLD)",
                        a.DirectDhwInventoryJson is null?"Not declared":a.Dhw==IndependentDhwSystems.Mode?"Explicit independent generator and demand":string.Equals(a.DirectDhwInventoryJson.Split(';').ElementAtOrDefault(4)?.Trim(),"AUTO",StringComparison.OrdinalIgnoreCase)?"Daily usage profile / occupancy":"Explicit local-clock litres",a.DirectDhwInventoryJson is not null,true);
            }
            if(section=="Distribution")
            {
                if(HasConditionedPotableRecovery(a))Add("DhwDistributionLocation","Pipe location","Physical recovery zone → H5056 conditioned location","Conditioned · linked",false,false);
                else Row("DhwDistributionLocation","Pipe location",a.DhwDistributionLocation);
                Row("DhwInsulation","Pipe insulation",a.DhwInsulation);
                Row("DhwBranchMaterial","Branch-pipe material",a.DhwBranchMaterial);
                Row("DhwDistributionLength","Distribution length [m]",a.DhwDistributionLength?.ToString("0.###")??"TEMPLATE");
                Row("DhwRiserLength","Riser length [m]",a.DhwRiserLength?.ToString("0.###")??"TEMPLATE");
                Row("DhwBranchLength","Branch length [m]",a.DhwBranchLength?.ToString("0.###")??"TEMPLATE");
                if(PhysicalPotableCirculation(a) is bool circulation)Add("DhwCirculation","Circulation","Physical potable loop → H5056 circulation presence",circulation?"Installed · linked":"Not installed · linked",false,false);
                else Row("DhwCirculation","Circulation",a.DhwCirculation?.ToString()??"TEMPLATE");
                if(PhysicalPotableCirculation(a)!=false)
                {
                    Row("DhwCirculationDistributionLength","Circulation distribution [m]",a.DhwCirculationDistributionLength?.ToString("0.###")??"TEMPLATE");
                    Row("DhwCirculationRiserLength","Circulation riser [m]",a.DhwCirculationRiserLength?.ToString("0.###")??"TEMPLATE");
                }
            }
            if(section=="Generation")
                Row("DhwMode","DHW source",a.IsDefault?a.Dhw:a.DhwMode,
                    a.IsDefault?"Building default":"INHERIT: building H5056 generator");
            if(section=="Storage")
            {
                Row("DhwStorageType","Storage technology",a.DhwStorageType);
                Row("DhwStorageVolume","Storage volume [litres]",a.DhwStorageVolume?.ToString("0.###")??"TEMPLATE");
                Row("DhwStorageLocation","Storage location",a.DhwStorageLocation);
                Row("DhwConnectionsInsulated","Insulated connections",a.DhwConnectionsInsulated?.ToString()??"TEMPLATE");
            }
            return result;
        }
        if(workspace=="Lighting")
        {
            var active=a.LightingMethod!="INHERIT";
            if(section=="Energy & Method")
            {
                Add("LightingMethod","Calculation method",LightingSourceValue("LightingMethod"),a.LightingMethod,active,active);
                Add("LightingEmergency","Emergency lighting",LightingSourceValue("LightingEmergency"),a.LightingEmergency?"ON":"OFF",a.LightingEmergency,active);
            }
            if(section=="Equipment")
            {
                Add("LightingLuminaire","Luminaire",LightingSourceValue("LightingLuminaire"),a.LightingLuminaire,a.LightingLuminaire!="RasterPrismatic",active);
                Add("LightingLamp",a.LightingMethod=="Benchmark"?"Lamp (not used by MONTHLY Benchmark)":"Lamp",LightingSourceValue("LightingLamp"),a.LightingLamp,a.LightingLamp!="LedUnspecified",active);
                Add("LightingPower",a.LightingMethod=="Benchmark"?"Connected power (not used by MONTHLY Benchmark)":"Connected power",LightingSourceValue("LightingPower"),V(a.LightingPower," W/m²"),a.LightingPower.HasValue,active);
            }
            if(section=="Control")
            {
                Add("LightingOccupancy","Occupancy control",LightingSourceValue("LightingOccupancy"),a.LightingOccupancy,a.LightingOccupancy!="ManualOnOff",active);
                Add("LightingConstant","Constant-light control",LightingSourceValue("LightingConstant"),a.LightingConstant,a.LightingConstant!="NonDimmable",active);
                Add("LightingDimming","Dimming available?", "NO by default",a.LightingDimmingAvailable?"YES":"NO",a.LightingDimmingAvailable,active);
                Add("LightingDeskModel","Desk illuminance calibration", "Not sourced",string.IsNullOrWhiteSpace(a.LightingDeskModelJson)?"Not configured":"Configured",!string.IsNullOrWhiteSpace(a.LightingDeskModelJson),active);
            }
        }
        return result;
    }
    /// <summary>
    /// Actual H5056 authoring snapshot readouts. These are sourced from the resolved production
    /// definition rather than guessed from a generator name or from OIB reference equipment.
    /// The final distribution lengths are evaluated in H5056FullSystemCalculator with the
    /// regulatory partition BF and system unit count; the editor must not invent those inputs.
    /// </summary>
    /// <summary>H5056-2 base *service topology* for zones in the selected set, before overrides.
    /// This is not the OIB reference equipment and not the separately selected generator.</summary>
    internal (string Emission,string Control,string Distribution)? ResolvedHeatingBaseTemplate()
    {
        var active=ActiveSystemState();
        if(active is null || _plan?.Systems is null || _plan.IsPlaceholder)return null;
        var selected=active.IsDefault
            ? _model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal)
            : active.ZoneIds.ToHashSet(StringComparer.Ordinal);
        var defs=_plan.Systems.Heating.Where(h=>h.Data is not null)
            .SelectMany(h=>h.Data!.CoreDefinitions)
            .Where(d=>selected.Contains(d.ZoneId.Value)).ToArray();
        if(defs.Length==0)return null;
        var emission=new HashSet<string>(StringComparer.Ordinal);
        var control=new HashSet<string>(StringComparer.Ordinal);
        var distribution=new HashSet<string>(StringComparer.Ordinal);
        foreach(var d in defs)
        {
            try
            {
                var e=H5056ResolvedHeatingEquipment.Emission(d);
                emission.Add(e.EmitterType switch
                {
                    H5056EmitterType.SurfaceHeating=>"Surface heating",
                    H5056EmitterType.RadiatorOrIndividualHeater=>"Radiator / individual heater",
                    H5056EmitterType.FanCoil=>"Fan coil",
                    _=>"Not applicable"
                });
                control.Add(e.RoomControlType switch
                {
                    H5056RoomControlType.ElectronicRoomControlWithOptimization=>"Electronic room control with optimization",
                    H5056RoomControlType.PiControllerWithThermostat=>"PI controller with thermostat",
                    H5056RoomControlType.ZoneRoomThermostatWithTimeControl=>"Zone thermostat with time control",
                    H5056RoomControlType.ThermostaticValves=>"Thermostatic valves",
                    H5056RoomControlType.ManualValves=>"Manual valves",
                    H5056RoomControlType.NoControl=>"No room control",
                    _=>"Not applicable"
                });
                var row=H5056ResolvedHeatingEquipment.Distribution(d);
                distribution.Add(row.SharedTwoPipeDistribution
                    ? "Shared two-pipe hydronic (H5056-2)"
                    : "Central hydronic (H5056-2; " + row.DistributionLocation + ")");
            }
            catch(InvalidOperationException)
            {
                emission.Add("Not available in H5056-2 fixture");
                control.Add("Not available in H5056-2 fixture");
                distribution.Add("Not available in H5056-2 fixture");
            }
        }
        static string Select(HashSet<string> names)=>names.Count==1?names.First():"Mixed H5056-2 service topologies — see zones";
        return(Select(emission),Select(control),Select(distribution));
    }

    internal IReadOnlyList<(string Label,string Detail)> HeatingNumericalReadouts(string section)
    {
        if (section is not ("Emission" or "Distribution" or "Generation" or "Storage"))
            return Array.Empty<(string,string)>();
        var rows=new List<(string Label,string Detail)>();
        var systems=_plan?.Systems;
        if (_plan is null || _plan.IsPlaceholder || systems is null || systems.IsPlaceholder)
        {
            rows.Add(("Numerical definitions unavailable", "Requires a valid resolved Assignment Plan · not a default estimate"));
            return rows;
        }
        var active=ActiveSystemState();
        if(active is null)return rows;
        var selected=active.IsDefault
            ? _model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal)
            : active.ZoneIds.ToHashSet(StringComparer.Ordinal);
        var definitions=systems.Heating
            .Where(x=>x.Data is not null)
            .SelectMany(x=>x.Data!.CoreDefinitions)
            .Where(x=>selected.Contains(x.ZoneId.Value))
            .ToArray();
        if(definitions.Length==0)
        {
            rows.Add(("No resolved heating zones", "Numerical coefficients are only available for assigned, calculated systems"));
            return rows;
        }
        static string Combined(IEnumerable<string> values)
        {
            var unique=values.Distinct(StringComparer.Ordinal).Take(4).ToArray();
            return unique.Length==1?unique[0]:"Varies across zones — inspect zone-specific results";
        }
        if(section=="Storage")
        {
            if(SystemPresetCatalog.HeatingIds.Contains(SystemPresetCatalog.Normalize(active.Heating)))
            {
                var candidate=OibReferenceEquipmentCatalog.ResolveProjectPreset(active.Heating);
                rows.Add(("OIB reference · heating storage type",candidate.HeatingStorage.Kind.ToString()+" · "+candidate.HeatingStorage.Sizing));
                rows.Add(("OIB reference · heating storage location/age",
                    candidate.HeatingStorage.Location+" · "+candidate.HeatingStorage.Age+" · connections "+candidate.HeatingStorage.Connections));
                rows.Add(("OIB reference · DHW storage type",candidate.Dhw.Storage.ToString()+" · "+candidate.Dhw.StorageLocation));
                rows.Add(("OIB reference · DHW linkage",candidate.Dhw.Supply+" · "+candidate.Dhw.Distribution));
                rows.Add(("OIB reference · circulation",candidate.Dhw.Circulation));
                rows.Add(("Reference source status",candidate.SourceVerification+" · OIB 2025 verified; H5056-2 numerical validation pending"));
                rows.Add(("H5056 storage equations (read-only)",
                    "Heating: Tables 29–34; DHW: Eq.(35)/(36), Tables 4–17; volumes/losses require BF and nominal power"));
                rows.Add(("Numerical boundary", "No provisional reference equipment is injected into the installed H5056 system"));
            }
            var actual=definitions.Select(d=>d.HeatingStorageAuthoring is null
                ? "H5056-2 source preset · no authored storage override"
                : "Typed authoring present · "+d.HeatingStorageAuthoring.SizingRoute+" · "+d.HeatingStorageAuthoring.Location);
            rows.Add(("Actual H5056 storage authoring",Combined(actual)));
            rows.Add(("H5056 storage calculation consequence", "Actual storage presence + volume + age + location + insulated connections → QH,WS and recoverability (Eq.71–72, Tables 29–34). An authored store cannot be silently ignored by a non-storage legacy fixture."));
            rows.Add(("DHW shared equipment accounting", "DHW storage and distribution are separate services; shared generator/storage IDs must be resolved once per actual physical component."));
            return rows;
        }
        if(section=="Generation")
        {
            if(SystemPresetCatalog.HeatingIds.Contains(SystemPresetCatalog.Normalize(active.Heating)))
            {
                var refScenario=Oib2025ReferenceTemplates.Resolve(active.Heating, 2);
                rows.Add(("OIB §8 reference technology (comparison)",refScenario.OibReferenceGeneration));
                rows.Add(("Project generator (independent)",SystemPresetCatalog.DisplayName(active.Heating)+" · does not have to equal OIB reference"));
                rows.Add(("OIB §8.2 comparison status",refScenario.GeneratorSection82Verified ? "Source-verified" : "OIB 2025 source verified; H5056 numerical validation pending; project generator retained"));
                var complete=OibReferenceEquipmentCatalog.ResolveProjectPreset(active.Heating);
                rows.Add(("OIB reference · generator mode",complete.Generator.Operation+" · "+complete.Generator.Placement));
                if (complete.Generator.DeclaredPhysicalFamily != complete.Generator.Technology)
                    rows.Add(("OIB comparison vs named technology", "Reference: "+complete.Generator.Technology+" · technology family: "+complete.Generator.DeclaredPhysicalFamily+" · installed generator unchanged"));
                if (complete.Generator.ThermodynamicReferenceQualityFactor is { } quality)
                    rows.Add(("OIB §8 reference quality f0",quality.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" · source-defined, not computed COP"));
                if (complete.Generator.BoilerFactorsAtoF is { } factors)
                    rows.Add(("OIB §8 boiler coefficients A–F",string.Join(" / ",factors.Select(x=>x.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)))+" · OIB 2025 p.15"));
                rows.Add(("OIB reference · generator age",complete.Generator.InstallationAge));
                rows.Add(("OIB reference · DHW coupling",complete.Dhw.CombinedWithHeating ? "Shared generation, separate DHW storage" : "Independent / reference-only"));
                rows.Add(("OIB §8.2 / H5056 acceptance",complete.NormativelyClosed ? "NUMERICALLY ACCEPTED" : "NOT ACCEPTED · typed reference projection only"));
            }
            var generators=definitions.Select(d=>d.GeneratorClassification is { } g
                ? $"{g.GeneratorKind} · {g.Fuel} · {g.GeneratorTypeId}"
                : "Generator resolved from H5056-2 service fixture");
            rows.Add(("H5056 input · generator",Combined(generators)));
            var sizing=definitions.Select(d=>d.GeneratorClassification?.AutomaticNominalPower==true
                ? "Auto-sized per zone from calculated load"
                : d.GeneratorClassification?.NominalPowerKilowatts is { } kw
                    ? $"Declared {kw:0.###} kW" : "Source/provider capacity");
            rows.Add(("H5056 input · generator sizing",Combined(sizing)));
            var installationYears=definitions.Select(d=>d.GeneratorClassification?.ConstructionYear is { } year
                ? year.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · project/preset assumption; verify existing equipment"
                : "Provider / equipment record; not inferred as 2025");
            rows.Add(("H5056 input · construction year",Combined(installationYears)));
            var pumpQualities=definitions.Select(d=>
            {
                var c=d.GeneratorClassification;
                if(c?.HeatPumpSourceSinkFamily is not { } family)return "Not an independently classified electric heat pump";
                var year=c.ConstructionYear;
                var period=year.HasValue ? year.Value switch
                {
                    <=1978 => H5056HeatPumpConstructionPeriod.UpTo1978,
                    <=1994 => H5056HeatPumpConstructionPeriod.From1979To1994,
                    <=2004 => H5056HeatPumpConstructionPeriod.From1995To2004,
                    <=2016 => H5056HeatPumpConstructionPeriod.From2005To2016,
                    <=2022 => H5056HeatPumpConstructionPeriod.From2017To2022,
                    <=2024 => H5056HeatPumpConstructionPeriod.From2023To2024,
                    _ => H5056HeatPumpConstructionPeriod.From2025
                } : (H5056HeatPumpConstructionPeriod?)null;
                if(period is null)return "Not resolved: installation period needed";
                var factor=d.Overrides?.HeatPumpThermodynamicQualityFactor
                    ?? H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family,period.Value);
                return $"f0={factor:0.###} · {family}, {period} · Table 41 · NOT OIB reference f0=0.36";
            });
            rows.Add(("H5056 effective · heat-pump f0",Combined(pumpQualities)));
            rows.Add(("H5056 derived · generator consequences","f0 + source temperature + 40/30/other flow regime → interval COP, runtime/part-load → Qel, QUmw and EEB; H5056 §9, Tables 41–45"));
            rows.Add(("H5056 blocker scope","H5056-2 service preset is not a production-generator prohibition. Unknown actual gas HP subtype remains a missing implementation, not a normative ban."));
            return rows;
        }
        if(section=="Emission")
        {
            if(SystemPresetCatalog.HeatingIds.Contains(SystemPresetCatalog.Normalize(active.Heating)))
            {
                var template=Oib2025ReferenceTemplates.Resolve(active.Heating, 2);
                rows.Add(("OIB §8.1 reference · emission and control",
                    template.Emitter+" · "+template.Controller+" · user overrides are independent"));
            }
            var emitterValues=new List<string>();
            var controlValues=new List<string>();
            foreach(var d in definitions)
            {
                try
                {
                    var effective=H5056ResolvedHeatingEquipment.Emission(d);
                    emitterValues.Add($"{H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(effective.EmitterType):0.###} W/m² · {effective.EmitterType}");
                    controlValues.Add($"{H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(effective.RoomControlType):0.###} W/m² · {effective.RoomControlType}");
                }
                catch(InvalidOperationException)
                {
                    emitterValues.Add("Not available for this provider route");
                    controlValues.Add("Not available for this provider route");
                }
            }
            rows.Add(("H5056 input · emission loss qH,Ab",Combined(emitterValues)+" · H5056-1, Table 23"));
            rows.Add(("H5056 input · control loss qH,Reg",Combined(controlValues)+" · H5056-1, Table 22"));
            rows.Add(("H5056 calculation consequence", "qH,WA = (qH,Reg + qH,Ab + qH,Abrechnung) × area × heating duration → monthly emission loss; changed terminal also affects Table-26 branch length and required generator heat."));
            var heatPump=SystemPresetCatalog.Normalize(active.Heating).Contains("HEAT_PUMP",StringComparison.Ordinal);
            rows.Add(("REFERENCE ONLY · OIB RL 6 §8.1",heatPump
                ? "Heat pump: surface heating; electronic room control; 40/30 °C"
                : "Other central generators: small-area emitters; zonal time-controlled thermostat"));
            return rows;
        }
        if(SystemPresetCatalog.HeatingIds.Contains(SystemPresetCatalog.Normalize(active.Heating)))
        {
            var template=Oib2025ReferenceTemplates.Resolve(active.Heating, 2);
            rows.Add(("OIB §8.1 reference · distribution",template.Distribution));
            rows.Add(("OIB §8.1 reference · circuit (category 2–12)",
                $"{template.FlowCelsius:0}/{template.ReturnCelsius:0} °C; category 1 uses an independent building-category reference"));
            rows.Add(("OIB §8 / H5056 · DHW storage",template.DhwStorage));
            rows.Add(("OIB §8 / H5056 · heating storage",template.SpaceHeatingStorage));
        }
        var circuits=new List<string>();
        foreach(var d in definitions)
        {
            try
            {
                var row=H5056ResolvedHeatingEquipment.Distribution(d);
                if(d.HeatingEmissionAuthoring?.EmitterType is { } emitter)
                    row=row with { EmitterType=emitter };
                circuits.Add($"{row.DesignFlowTemperatureCelsius:0}/{row.DesignReturnTemperatureCelsius:0} °C · {row.DistributionLocation} · insulation {row.DistributionInsulation}");
            }
            catch(InvalidOperationException){circuits.Add("Not available for this provider route");}
        }
        rows.Add(("H5056 input · heating circuit",Combined(circuits)+" · H5056-1, Tables 25–28"));
        rows.Add(("H5056 derived · distribution length", "Ld = N × (7.5 + 0.048 × BF/N) m · H5056-1 Table 26"));
        rows.Add(("H5056 derived · riser length", "Ls = 0.10 × BF m · H5056-1 Table 26"));
        rows.Add(("H5056 derived · branch length", "Lb = BF × (0.35 surface / 0.70 radiator) m · H5056-1 Table 26"));
        rows.Add(("H5056 derived · pipe losses", "qL [W/(m·K)] × equivalent-length factor fL · H5056-1 Tables 27–28"));
        rows.Add(("H5056 calculation consequence", "Length × diameter × insulation × location × supply/return/room temperatures → QH,WV, conditioned recoverable heat, generator load and (for HP) COP."));
        rows.Add(("Calculation boundary", "Numerical BF/N and the 2-pipe exception are resolved per zone in H5056; formulas shown, not fabricated lengths"));
        return rows;
    }
    internal IReadOnlyList<(string Label,string Detail)> DhwActualReadouts(string section)
    {
        var set=ActiveSystemState();
        if(set is null||_plan?.Systems is not { } systems)return Array.Empty<(string,string)>();
        var zoneId=(set.IsDefault?_model?.Zones.Select(z=>z.ZoneId):set.ZoneIds)?.FirstOrDefault();
        if(string.IsNullOrWhiteSpace(zoneId))return Array.Empty<(string,string)>();
        var source=systems.Dhw.FirstOrDefault(d=>d.Data?.ZoneIds.Any(z=>z.Value==zoneId)==true)?.Data;
        var heat=systems.Heating.FirstOrDefault(h=>h.Data?.ZoneIds.Any(z=>z.Value==zoneId)==true)?.Data;
        if(source is null||heat is null)return new[]{("Actual H5056 service","No calculation-ready Heating/DHW source for the selected zone; inspect Diagnostics")};
        var row=source.AuthoredLossInput;
        if(row is null)
        {
            if(!H5056DhwLossCatalog.TryResolve(heat.ResolvedPreset,out var normative))
                return new[]{("Actual DHW source","H5056 service row is not resolved; no fallback coefficients invented")};
            row=normative;
        }
        string L(double? metres,string unit) => metres.HasValue?$"{metres.Value:0.###} {unit} · ACTUAL":"Normative dimension · calculated at H5056 execution";
        if(section=="Emission")return new (string,string)[]
        {
            ("H5056 actual · draw-off fitting",row.FittingType.ToString()),
            ("H5056 actual · water accounting",row.AccountingType.ToString()),
            ("Numerical consequence","H5056 emission/draw-off loss and useful DHW demand; source is physical row, not OIB reference")
        };
        if(section=="Distribution")return new (string,string)[]
        {
            ("H5056 actual · distribution location",row.DistributionLocation+" · insulation "+row.DistributionInsulation),
            ("H5056 actual · distribution length",L(row.DistributionLengthMetres,"m")),
            ("H5056 actual · riser length",L(row.RiserLengthMetres,"m")),
            ("H5056 actual · branch length",L(row.BranchLengthMetres,"m")),
            ("H5056 actual · circulation",row.HasCirculation?"Installed":"Not installed"),
            ("H5056 actual · circulation length",L(row.CirculationDistributionLengthMetres,"m")),
            ("Numerical consequence","Pipe and circulation losses, recoverable heat, auxiliary electricity · H5056 ledger")
        };
        if(section=="Generation")return new (string,string)[]
        {
            ("Actual DHW generator",source.Generator.GeneratorKind+" · "+source.Generator.EnergyCarrier),
            ("Generator owner",source.Generator.TypeId),
            ("Numerical consequence","DHW load, generation/distribution allocation, HP COP and compressor time if shared")
        };
        if(section=="Storage")return new (string,string)[]
        {
            ("H5056 actual · storage technology",row.StorageType.ToString()),
            ("H5056 actual · volume",L(row.StorageVolumeLitres,"litres")),
            ("H5056 actual · location",row.StorageLocation.ToString()),
            ("H5056 actual · connections",row.StorageConnectionsInsulated?"Insulated":"Not insulated"),
            ("Numerical consequence","H5056 standby/storage heat loss, recoverability and generator demand")
        };
        return Array.Empty<(string,string)>();
    }

    internal IReadOnlyList<(string Label,string Detail)> DhwReferenceReadouts(string section)
    {
        var active=ActiveSystemState();
        if(active is null || !SystemPresetCatalog.HeatingIds.Contains(SystemPresetCatalog.Normalize(active.Heating)))
            return Array.Empty<(string,string)>();
        var reference=OibReferenceEquipmentCatalog.ResolveProjectPreset(active.Heating);
        if(section=="Generation")
            return new (string,string)[]
            {
                ("OIB reference · hot-water generation",reference.Dhw.Supply),
                ("OIB reference · system identity",reference.Family+" · "+reference.OibSection),
                ("Actual generation binding","Only actual heating/DHW identity from Assignment Plan is sent to H5056"),
            };
        if(section=="Storage")
            return new (string,string)[]
            {
                ("OIB reference · DHW storage",reference.Dhw.Storage.ToString()),
                ("OIB reference · age/location", "Post-1994 where applicable · "+reference.Dhw.StorageLocation),
                ("OIB reference · fittings",reference.Dhw.Connections),
                ("H5056 derived · volume and standby loss","H5056-1 Tables 14–17 and Eq.(35) · BF and actual physical store required"),
                ("Source closure",reference.NormativelyClosed ? "Closed" : "OIB 2025 verified; H5056-2 numerical validation pending"),
            };
        if(section=="Distribution")
            return new (string,string)[]
            {
                ("OIB reference · water distribution",reference.Dhw.Distribution),
                ("OIB reference · circulation",reference.Dhw.Circulation),
                ("H5056 derived · distribution losses","H5056-1 Tables 4–17; lengths/temperature derived from resolved BF and topology"),
            };
        return Array.Empty<(string,string)>();
    }
    internal void SetDefaultDhw(string token){var a=ActiveSystemState();if(a is null||!a.IsDefault)return;token=SystemPresetCatalog.Normalize(token);_=DefaultDhwSelection(token);if(token is ("SAME_AS_HEATING" or IndependentDhwSystems.Mode)&&SystemPresetCatalog.IsNotInstalled(a.Heating))return;if(token==LocalElectricDhwAuthoring.Mode)throw new InvalidOperationException("Use the explicit local electric DHW device editor.");if((token==IndependentDhwSystems.Mode)!=(a.Dhw==IndependentDhwSystems.Mode)||a.Dhw==LocalElectricDhwAuthoring.Mode)a.DirectDhwInventoryJson=null;a.Dhw=token;RefreshSelection();}
    // UI navigation must never invalidate the numerical authoring graph. Only
    // a real edit may call RefreshSelection(), which expires downstream Calculate.
    private void RefreshEditorViewOnly()
    {
#if !GRASSHOPPER_STUBS
        Attributes?.ExpireLayout();
        global::Grasshopper.Instances.ActiveCanvas?.Refresh();
#endif
    }
    // The active set is the editor's selection target, not a mutation of the frozen
    // assignment plan. Refresh its highlighted rows and preview locally: no downstream
    // Calculate, no new model fingerprint, no explicit document solution.
    // Legacy GH Selected Zones/Active Set output ports remain snapshots of the last
    // real solution and refresh on the next actual numerical authoring edit.
    private void RefreshSetEditorOnly()
    {
        var ids=IsSystemMode ? ActiveSystemState()?.ZoneIds : ActiveFunctionalState()?.ZoneIds;
        _effectiveSelection=ids is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : ids.ToHashSet(StringComparer.Ordinal);
        if(_model is not null)
        {
            _visible=_model.Zones.OrderBy(z=>z.LevelIndex).ThenBy(z=>z.ComponentIndex)
                .ThenBy(z=>z.ZoneId,StringComparer.Ordinal)
                .Select(z=>EawZoneReference.From(_model,z)).Where(MatchesFilter).ToArray();
#if !GRASSHOPPER_STUBS
            BuildPreview(!string.Equals(_previewView,"None",StringComparison.OrdinalIgnoreCase),_effectiveSelection);
            global::Rhino.RhinoDoc.ActiveDoc?.Views.Redraw();
#endif
        }
        RefreshEditorViewOnly();
    }
    private void RefreshSelection(){
        if(_ref17DraftOwner is not null)return;
        _ref14dSnapshotCurrent=false;
#if !GRASSHOPPER_STUBS
        ExpireSolution(true);
#endif
    }

    internal void WriteUsageProfiles(GH_IWriter writer)
    {
        if(_zoneProfileOverrides.Count>0)
            writer.SetString("StageGIndividualZoneProfileOverrides",JsonSerializer.Serialize(_zoneProfileOverrides));
        writer.SetInt32("StageGManagedSetCount",_sets.Count);
        for(var i=0;i<_sets.Count;i++)
        {
            var s=_sets[i];var o=s.ProfileOverrides;
            writer.SetString($"StageGSet{i}Name",s.Name);writer.SetString($"StageGSet{i}Provider",s.ProviderId);writer.SetString($"StageGSet{i}Profile",s.ProfileId);writer.SetString($"StageGSet{i}Scenario",s.ScenarioId??string.Empty);writer.SetString($"StageGSet{i}SiaOverridesJson",JsonSerializer.Serialize(s.SiaOverrides));
            if(o.HeatingSetpointCelsius.HasValue)writer.SetDouble($"StageGSet{i}OvHeatingSetpoint",o.HeatingSetpointCelsius.Value);
            if(o.CoolingSetpointCelsius.HasValue)writer.SetDouble($"StageGSet{i}OvCoolingSetpoint",o.CoolingSetpointCelsius.Value);
            if(o.HygienicAirChangePerHour.HasValue)writer.SetDouble($"StageGSet{i}OvHygienicAch",o.HygienicAirChangePerHour.Value);
            if(o.RltAirChangePerHour.HasValue)writer.SetDouble($"StageGSet{i}OvRltAch",o.RltAirChangePerHour.Value);
            if(o.NightAirChangePerHour.HasValue)writer.SetDouble($"StageGSet{i}OvNightAch",o.NightAirChangePerHour.Value);
            if(o.InternalGainsHeatingWattsPerSquareMetre.HasValue)writer.SetDouble($"StageGSet{i}OvInternalGainsH",o.InternalGainsHeatingWattsPerSquareMetre.Value);
            if(o.InternalGainsCoolingWattsPerSquareMetre.HasValue)writer.SetDouble($"StageGSet{i}OvInternalGainsC",o.InternalGainsCoolingWattsPerSquareMetre.Value);
            if(o.DailyDhwHeatDemandWhPerSquareMetre.HasValue)writer.SetDouble($"StageGSet{i}OvDhwDemand",o.DailyDhwHeatDemandWhPerSquareMetre.Value);
            if(o.DailyUsageHours.HasValue)writer.SetDouble($"StageGSet{i}OvDailyUsageHours",o.DailyUsageHours.Value);
            if(o.DailyRltHours.HasValue)writer.SetDouble($"StageGSet{i}OvDailyRltHours",o.DailyRltHours.Value);
            if(o.AnnualLightingHoursDay.HasValue)writer.SetDouble($"StageGSet{i}OvAnnualLightingDay",o.AnnualLightingHoursDay.Value);
            if(o.AnnualLightingHoursNight.HasValue)writer.SetDouble($"StageGSet{i}OvAnnualLightingNight",o.AnnualLightingHoursNight.Value);
            if(o.AnnualRltDays.HasValue)writer.SetDouble($"StageGSet{i}OvAnnualRltDays",o.AnnualRltDays.Value);
            if(o.DailyHeatingHours.HasValue)writer.SetDouble($"StageGSet{i}OvDailyHeatingHours",o.DailyHeatingHours.Value);
            if(o.AnnualHeatingDays.HasValue)writer.SetDouble($"StageGSet{i}OvAnnualHeatingDays",o.AnnualHeatingDays.Value);
            if(o.DailyCoolingHours.HasValue)writer.SetDouble($"StageGSet{i}OvDailyCoolingHours",o.DailyCoolingHours.Value);
            if(o.DailyNightVentilationHours.HasValue)writer.SetDouble($"StageGSet{i}OvDailyNightVentHours",o.DailyNightVentilationHours.Value);
            if(o.AnnualCoolingDays.HasValue)writer.SetDouble($"StageGSet{i}OvAnnualCoolingDays",o.AnnualCoolingDays.Value);
            if(o.MaintainedIlluminanceLux.HasValue)writer.SetDouble($"StageGSet{i}OvMaintainedIlluminance",o.MaintainedIlluminanceLux.Value);
            if(o.PersonGainFraction.HasValue)writer.SetDouble($"StageGSet{i}OvPersonGainFraction",o.PersonGainFraction.Value);
            if(o.EquipmentGainFraction.HasValue)writer.SetDouble($"StageGSet{i}OvEquipmentGainFraction",o.EquipmentGainFraction.Value);
            if(o.OccupancyAreaSquareMetresPerPerson.HasValue)writer.SetDouble($"StageGSet{i}OvOccupancyArea",o.OccupancyAreaSquareMetresPerPerson.Value);
            if(o.EquipmentPowerWattsPerSquareMetre.HasValue)writer.SetDouble($"StageGSet{i}OvEquipmentPower",o.EquipmentPowerWattsPerSquareMetre.Value);
            if(o.ProcessPowerWattsPerSquareMetre.HasValue)writer.SetDouble($"StageGSet{i}OvProcessPower",o.ProcessPowerWattsPerSquareMetre.Value);
            if(o.LightingReferencePowerWattsPerSquareMetre.HasValue)writer.SetDouble($"StageGSet{i}OvLightingReferencePower",o.LightingReferencePowerWattsPerSquareMetre.Value);
            if(o.LightingTargetLux.HasValue)writer.SetDouble($"StageGSet{i}OvLightingTargetLux",o.LightingTargetLux.Value);
            void WriteVector(string suffix,IReadOnlyList<double>? values){if(values is not null)writer.SetString($"StageGSet{i}{suffix}",string.Join(",",values.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));}
            WriteVector("OvMonthlyUsageDays",o.MonthlyUsageDays);WriteVector("OvOccupancy24",o.Occupancy24);WriteVector("OvEquipment24",o.Equipment24);WriteVector("OvLighting24",o.Lighting24);WriteVector("OvVentilation24",o.Ventilation24);WriteVector("OvMonthlyScheduleModifiers",o.MonthlyScheduleModifiers);
            writer.SetInt32($"StageGSet{i}ZoneCount",s.ZoneIds.Count);var j=0;foreach(var id in s.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal))writer.SetString($"StageGSet{i}Zone{j++}",id);
        }
        writer.SetString("StageGActiveSet",_activeSetName??string.Empty);
        writer.SetInt32("StageGProjectProfileCount",_projectProfiles.Count);for(var i=0;i<_projectProfiles.Count;i++){var x=_projectProfiles[i];writer.SetString($"StageGProjectProfile{i}Name",x.Name);writer.SetString($"StageGProjectProfile{i}BaseProvider",x.BaseProviderId);writer.SetString($"StageGProjectProfile{i}BaseProfile",x.BaseProfileId);writer.SetString($"StageGProjectProfile{i}BaseScenario",x.BaseScenarioId??string.Empty);writer.SetString($"StageGProjectProfile{i}OverridesJson",JsonSerializer.Serialize(x.Overrides));writer.SetString($"StageGProjectProfile{i}SiaOverridesJson",JsonSerializer.Serialize(x.SiaOverrides));}
    }

    internal void ReadUsageProfiles(GH_IReader reader)
    {
        _zoneProfileOverrides.Clear();
        if(reader.ItemExists("StageGIndividualZoneProfileOverrides"))
        {
            var saved=JsonSerializer.Deserialize<Dictionary<string,UsageProfileOverrides>>(
                reader.GetString("StageGIndividualZoneProfileOverrides"))??throw new InvalidOperationException("Invalid individual zone usage overrides.");
            foreach(var (zone,entry) in saved)_zoneProfileOverrides.Add(zone,entry);
        }
        _sets.Clear();var sc=reader.ItemExists("StageGManagedSetCount")?reader.GetInt32("StageGManagedSetCount"):0;
        for(var i=0;i<sc;i++)
        {
            var state=new ManagedFunctionalSetState{Name=reader.GetString($"StageGSet{i}Name"),ProviderId=reader.GetString($"StageGSet{i}Provider"),ProfileId=reader.GetString($"StageGSet{i}Profile"),ScenarioId=reader.GetString($"StageGSet{i}Scenario")};
            if(reader.ItemExists($"StageGSet{i}SiaOverridesJson")){try{state.SiaOverrides=JsonSerializer.Deserialize<Sia2024CanonicalOverrides>(reader.GetString($"StageGSet{i}SiaOverridesJson"))??new Sia2024CanonicalOverrides();}catch{state.SiaOverrides=new Sia2024CanonicalOverrides();}}
            state.ProfileOverrides=new UsageProfileOverrides(
                reader.ItemExists($"StageGSet{i}OvHeatingSetpoint")?reader.GetDouble($"StageGSet{i}OvHeatingSetpoint"):null,
                reader.ItemExists($"StageGSet{i}OvCoolingSetpoint")?reader.GetDouble($"StageGSet{i}OvCoolingSetpoint"):null,
                reader.ItemExists($"StageGSet{i}OvHygienicAch")?reader.GetDouble($"StageGSet{i}OvHygienicAch"):null,
                reader.ItemExists($"StageGSet{i}OvRltAch")?reader.GetDouble($"StageGSet{i}OvRltAch"):null,
                reader.ItemExists($"StageGSet{i}OvNightAch")?reader.GetDouble($"StageGSet{i}OvNightAch"):null,
                reader.ItemExists($"StageGSet{i}OvInternalGainsH")?reader.GetDouble($"StageGSet{i}OvInternalGainsH"):null,
                reader.ItemExists($"StageGSet{i}OvInternalGainsC")?reader.GetDouble($"StageGSet{i}OvInternalGainsC"):null,
                reader.ItemExists($"StageGSet{i}OvDhwDemand")?reader.GetDouble($"StageGSet{i}OvDhwDemand"):null)
            {
                DailyUsageHours=reader.ItemExists($"StageGSet{i}OvDailyUsageHours")?reader.GetDouble($"StageGSet{i}OvDailyUsageHours"):null,
                DailyRltHours=reader.ItemExists($"StageGSet{i}OvDailyRltHours")?reader.GetDouble($"StageGSet{i}OvDailyRltHours"):null,
                AnnualLightingHoursDay=reader.ItemExists($"StageGSet{i}OvAnnualLightingDay")?reader.GetDouble($"StageGSet{i}OvAnnualLightingDay"):null,
                AnnualLightingHoursNight=reader.ItemExists($"StageGSet{i}OvAnnualLightingNight")?reader.GetDouble($"StageGSet{i}OvAnnualLightingNight"):null,
                AnnualRltDays=reader.ItemExists($"StageGSet{i}OvAnnualRltDays")?reader.GetDouble($"StageGSet{i}OvAnnualRltDays"):null,
                DailyHeatingHours=reader.ItemExists($"StageGSet{i}OvDailyHeatingHours")?reader.GetDouble($"StageGSet{i}OvDailyHeatingHours"):null,
                AnnualHeatingDays=reader.ItemExists($"StageGSet{i}OvAnnualHeatingDays")?reader.GetDouble($"StageGSet{i}OvAnnualHeatingDays"):null,
                DailyCoolingHours=reader.ItemExists($"StageGSet{i}OvDailyCoolingHours")?reader.GetDouble($"StageGSet{i}OvDailyCoolingHours"):null,
                DailyNightVentilationHours=reader.ItemExists($"StageGSet{i}OvDailyNightVentHours")?reader.GetDouble($"StageGSet{i}OvDailyNightVentHours"):null,
                AnnualCoolingDays=reader.ItemExists($"StageGSet{i}OvAnnualCoolingDays")?reader.GetDouble($"StageGSet{i}OvAnnualCoolingDays"):null,
                MaintainedIlluminanceLux=reader.ItemExists($"StageGSet{i}OvMaintainedIlluminance")?reader.GetDouble($"StageGSet{i}OvMaintainedIlluminance"):null,
                PersonGainFraction=reader.ItemExists($"StageGSet{i}OvPersonGainFraction")?reader.GetDouble($"StageGSet{i}OvPersonGainFraction"):null,
                EquipmentGainFraction=reader.ItemExists($"StageGSet{i}OvEquipmentGainFraction")?reader.GetDouble($"StageGSet{i}OvEquipmentGainFraction"):null,
                OccupancyAreaSquareMetresPerPerson=reader.ItemExists($"StageGSet{i}OvOccupancyArea")?reader.GetDouble($"StageGSet{i}OvOccupancyArea"):null,
                EquipmentPowerWattsPerSquareMetre=reader.ItemExists($"StageGSet{i}OvEquipmentPower")?reader.GetDouble($"StageGSet{i}OvEquipmentPower"):null,
                ProcessPowerWattsPerSquareMetre=reader.ItemExists($"StageGSet{i}OvProcessPower")?reader.GetDouble($"StageGSet{i}OvProcessPower"):null,
                LightingReferencePowerWattsPerSquareMetre=reader.ItemExists($"StageGSet{i}OvLightingReferencePower")?reader.GetDouble($"StageGSet{i}OvLightingReferencePower"):null,
                LightingTargetLux=reader.ItemExists($"StageGSet{i}OvLightingTargetLux")?reader.GetDouble($"StageGSet{i}OvLightingTargetLux"):null,
                MonthlyUsageDays=ReadVector(reader,$"StageGSet{i}OvMonthlyUsageDays"),Occupancy24=ReadVector(reader,$"StageGSet{i}OvOccupancy24"),Equipment24=ReadVector(reader,$"StageGSet{i}OvEquipment24"),Lighting24=ReadVector(reader,$"StageGSet{i}OvLighting24"),Ventilation24=ReadVector(reader,$"StageGSet{i}OvVentilation24"),MonthlyScheduleModifiers=ReadVector(reader,$"StageGSet{i}OvMonthlyScheduleModifiers")
            };
            var zc=reader.GetInt32($"StageGSet{i}ZoneCount");for(var j=0;j<zc;j++){var id=reader.GetString($"StageGSet{i}Zone{j}");if(!string.IsNullOrWhiteSpace(id))state.ZoneIds.Add(id);}_sets.Add(state);
        }
        var active=reader.ItemExists("StageGActiveSet")?reader.GetString("StageGActiveSet"):null;
        _activeSetName=string.IsNullOrWhiteSpace(active)?null:active;
        _projectProfiles.Clear();var ppc=reader.ItemExists("StageGProjectProfileCount")?reader.GetInt32("StageGProjectProfileCount"):0;for(var i=0;i<ppc;i++){var json=reader.ItemExists($"StageGProjectProfile{i}OverridesJson")?reader.GetString($"StageGProjectProfile{i}OverridesJson"):string.Empty;UsageProfileOverrides o;try{o=string.IsNullOrWhiteSpace(json)?new UsageProfileOverrides():JsonSerializer.Deserialize<UsageProfileOverrides>(json)??new UsageProfileOverrides();}catch{o=new UsageProfileOverrides();}var sio=new Sia2024CanonicalOverrides();if(reader.ItemExists($"StageGProjectProfile{i}SiaOverridesJson")){try{sio=JsonSerializer.Deserialize<Sia2024CanonicalOverrides>(reader.GetString($"StageGProjectProfile{i}SiaOverridesJson"))??new Sia2024CanonicalOverrides();}catch{sio=new Sia2024CanonicalOverrides();}}_projectProfiles.Add(new ManagedProjectProfileState{Name=reader.GetString($"StageGProjectProfile{i}Name"),BaseProviderId=reader.GetString($"StageGProjectProfile{i}BaseProvider"),BaseProfileId=reader.GetString($"StageGProjectProfile{i}BaseProfile"),BaseScenarioId=reader.GetString($"StageGProjectProfile{i}BaseScenario"),Overrides=o,SiaOverrides=sio});}
    }

    private static IReadOnlyList<double>? ReadVector(GH_IReader reader,string key)
    {
        if(!reader.ItemExists(key))return null;var text=reader.GetString(key);if(string.IsNullOrWhiteSpace(text))return null;
        return text.Split(',').Select(x=>double.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    }

#if !GRASSHOPPER_STUBS
    private static EawEn15316Part2EmissionAuthoring ReadEn2(GH_IReader reader,string key)
    {
        if(!reader.ItemExists(key))return new EawEn15316Part2EmissionAuthoring();
        try{return JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>(reader.GetString(key))
            ?? new EawEn15316Part2EmissionAuthoring();}
        catch(Exception error) {throw new InvalidOperationException("EN15316-2-4A-012: invalid saved EN 15316-2 authoring; refusing silent OFF fallback.",error);}
    }
    public override bool Write(GH_IWriter writer)
    {
        WriteMonthlyEquipment(writer);
        WriteOrdinaryDistrictEvidence(writer);
        WriteZoneCapacityOverrides(writer);
        WriteTerminalAllocations(writer);
        WriteUsageProfiles(writer);
        writer.SetInt32("StageGSystemSetSchemaVersion",SystemSetIdentityFacade.SerializationVersion);
        writer.SetInt32("StageGSystemSetCount",_systemSets.Count);for(var i=0;i<_systemSets.Count;i++){var s=_systemSets[i];writer.SetString($"StageGSystemSet{i}StableId",s.StableId);writer.SetString($"StageGSystemSet{i}Name",s.Name);writer.SetInt32($"StageGSystemSet{i}Priority",s.Priority);writer.SetString($"StageGSystemSet{i}Heating",s.Heating);writer.SetString($"StageGSystemSet{i}Cooling",s.Cooling);writer.SetString($"StageGSystemSet{i}Ventilation",s.Ventilation);writer.SetString($"StageGSystemSet{i}Dhw",s.Dhw);if(s.PhysicalDeviceInventoryJson is not null)writer.SetString($"StageGSystemSet{i}Stage5EInventory",s.PhysicalDeviceInventoryJson);if(s.PhysicalPumpInventoryJson is not null)writer.SetString($"StageGSystemSet{i}Stage72R6Pumps",s.PhysicalPumpInventoryJson);if(s.HydraulicInventoryJson is not null)writer.SetString($"StageGSystemSet{i}Stage72R8Hydraulics",s.HydraulicInventoryJson);if(s.PumpRoutingInventoryJson is not null)writer.SetString($"StageGSystemSet{i}Stage72R9PumpRouting",s.PumpRoutingInventoryJson);if(s.PhysicalProfileSourcesJson is not null)writer.SetString($"StageGSystemSet{i}R7H6ProfileSources",s.PhysicalProfileSourcesJson);if(s.StaticHydronicEquipmentJson is not null)writer.SetString($"StageGSystemSet{i}R7H6StaticHydronic",s.StaticHydronicEquipmentJson);if(s.StaticEnvironmentalEquipmentJson is not null)writer.SetString($"StageGSystemSet{i}R7H6StaticEnvironment",s.StaticEnvironmentalEquipmentJson);if(s.NativeAhuInventoryJson is not null)writer.SetString($"StageGSystemSet{i}StageHAhuInventory",s.NativeAhuInventoryJson);if(s.NativeCo2ZoneInventoryJson is not null)writer.SetString($"StageGSystemSet{i}StageICo2ZoneInventory",s.NativeCo2ZoneInventoryJson);if(s.NativeAirNetworkInventoryJson is not null)writer.SetString($"StageGSystemSet{i}StageJNetworkInventory",s.NativeAirNetworkInventoryJson);
            writer.SetString($"StageGSystemSet{i}Stage5EHeatBasis",s.PhysicalHeatBasisPolicy);writer.SetString($"StageGSystemSet{i}DhwMode",s.DhwMode);
            if(s.DirectDhwInventoryJson is not null)writer.SetString($"StageGSystemSet{i}Ref15b3Hf2DirectDhw",s.DirectDhwInventoryJson);
            SharedCoolingAuthoring.WriteDeclaration(writer,i,s.SharedCoolingInventoryJson);
            AhuAuthoring.WriteDeclaration(writer,i,s.HourlyAhuSections);
            if(s.DhwCirculation.HasValue)writer.SetBoolean($"StageGSystemSet{i}DhwCirculation",s.DhwCirculation.Value);
            writer.SetString($"StageGSystemSet{i}DhwFitting",s.DhwFitting);
            writer.SetString($"StageGSystemSet{i}DhwAccounting",s.DhwAccounting);
            writer.SetString($"StageGSystemSet{i}DhwDistributionLocation",s.DhwDistributionLocation);
            writer.SetString($"StageGSystemSet{i}DhwInsulation",s.DhwInsulation);
            writer.SetString($"StageGSystemSet{i}DhwBranchMaterial",s.DhwBranchMaterial);
            writer.SetString($"StageGSystemSet{i}DhwStorageType",s.DhwStorageType);
            writer.SetString($"StageGSystemSet{i}DhwStorageLocation",s.DhwStorageLocation);
            if(s.DhwConnectionsInsulated.HasValue)writer.SetBoolean($"StageGSystemSet{i}DhwConnectionsInsulated",s.DhwConnectionsInsulated.Value);
            if(s.DhwDistributionLength.HasValue)writer.SetDouble($"StageGSystemSet{i}DhwDistributionLength",s.DhwDistributionLength.Value);
            if(s.DhwRiserLength.HasValue)writer.SetDouble($"StageGSystemSet{i}DhwRiserLength",s.DhwRiserLength.Value);
            if(s.DhwBranchLength.HasValue)writer.SetDouble($"StageGSystemSet{i}DhwBranchLength",s.DhwBranchLength.Value);
            if(s.DhwCirculationDistributionLength.HasValue)writer.SetDouble($"StageGSystemSet{i}DhwCirculationDistributionLength",s.DhwCirculationDistributionLength.Value);
            if(s.DhwCirculationRiserLength.HasValue)writer.SetDouble($"StageGSystemSet{i}DhwCirculationRiserLength",s.DhwCirculationRiserLength.Value);
            if(s.DhwStorageVolume.HasValue)writer.SetDouble($"StageGSystemSet{i}DhwStorageVolume",s.DhwStorageVolume.Value);writer.SetString($"StageGSystemSet{i}LightingMethod",s.LightingMethod);writer.SetString($"StageGSystemSet{i}LightingLuminaire",s.LightingLuminaire);writer.SetString($"StageGSystemSet{i}LightingLamp",s.LightingLamp);writer.SetString($"StageGSystemSet{i}LightingOccupancy",s.LightingOccupancy);writer.SetString($"StageGSystemSet{i}LightingConstant",s.LightingConstant);
            writer.SetBoolean($"StageGSystemSet{i}LightingDimmingAvailable",s.LightingDimmingAvailable);
            writer.SetString($"StageGSystemSet{i}LightingDeskModelJson",s.LightingDeskModelJson);writer.SetBoolean($"StageGSystemSet{i}LightingEmergency",s.LightingEmergency);if(s.LightingPower.HasValue)writer.SetDouble($"StageGSystemSet{i}LightingPower",s.LightingPower.Value);writer.SetString($"StageGSystemSet{i}HeatingEmission",s.HeatingEmission);writer.SetString($"StageGSystemSet{i}HeatingDistribution",s.HeatingDistribution);writer.SetString($"StageGSystemSet{i}HeatingControl",s.HeatingControl);
            writer.SetString($"StageGSystemSet{i}EmitterUiJson",JsonSerializer.Serialize(new {
                s.HeatingEmitterSubtype,s.CoolingEmitterSubtype,s.HeatingEmitterPower,s.CoolingEmitterPower,
                s.HeatingEmitterPowerUnit,s.CoolingEmitterPowerUnit,s.HeatingEmitterReference,s.CoolingEmitterReference,
                s.HeatingEmitterExponent,s.CoolingEmitterExponent,s.HeatingEmitterConvective,s.CoolingEmitterConvective,
                s.HeatingEmitterSensor,s.CoolingEmitterSensor,s.HeatingEmitterControl,s.CoolingEmitterControl,
                s.HeatingEmitterActuator,s.CoolingEmitterActuator,s.HeatingEmitterPBand,s.CoolingEmitterPBand,
                s.HeatingEmitterIntegralMinutes,s.CoolingEmitterIntegralMinutes,
                s.HeatingEmitterHysteresis,s.CoolingEmitterHysteresis
            }));
            writer.SetString($"StageGSystemSet{i}GenerationPlantUiJson",s.GenerationPlantUiJson);
            writer.SetString($"StageGSystemSet{i}DistributionUiJson",JsonSerializer.Serialize(new {
                s.CoolingFlowDesign,s.CoolingReturnDesign,s.CoolingDistributionLength,
                s.CoolingRiserLength,s.CoolingBranchLength,s.CoolingExternalPipeAmbient,
                s.CoolingPipeInsulation,s.CoolingDistributionLocation,s.CoolingRiserLocation,
                s.HeatingSupplyControl,s.CoolingSupplyControl,s.HeatingPumpControl,s.CoolingPumpControl,
                s.HeatingSupplyCurveJson,s.CoolingSupplyCurveJson,
                s.CoolingCondensationProtection
            }));
            writer.SetString($"StageGSystemSet{i}HeatingAccounting",s.HeatingAccounting);
            writer.SetString($"StageGSystemSet{i}HeatingPipeInsulation",s.HeatingPipeInsulation);
            writer.SetString($"StageGSystemSet{i}HeatingBranchInsulation",s.HeatingBranchInsulation);
            if(s.HeatingFittingsInsulated.HasValue)writer.SetBoolean($"StageGSystemSet{i}HeatingFittingsInsulated",s.HeatingFittingsInsulated.Value);
            AhuSharedHeating.WriteDeclaration(writer,i,s.SharedHourlyHeatingNominal,s.SharedHourlyHeatingWeights);
            AhuHeatingSources.WriteDeclaration(writer,i,s.SharedHeatingInstallation);
            if(s.HeatingGeneratorNominal.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingGeneratorNominal",s.HeatingGeneratorNominal.Value);
            if(s.HeatingGeneratorMaxAvailable.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingGeneratorMaxAvailable",s.HeatingGeneratorMaxAvailable.Value);
            if(s.HeatingGeneratorEfficiency.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingGeneratorEfficiency",s.HeatingGeneratorEfficiency.Value);
            if(s.HeatingHeatPumpF0.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingHeatPumpF0",s.HeatingHeatPumpF0.Value);
            if(s.HeatingDistributionLength.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDistributionLength",s.HeatingDistributionLength.Value);
            if(s.HeatingRiserLength.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingRiserLength",s.HeatingRiserLength.Value);
            if(s.HeatingBranchLength.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingBranchLength",s.HeatingBranchLength.Value);
            writer.SetString($"StageGSystemSet{i}HeatingEn2Json",JsonSerializer.Serialize(s.HeatingEn2));
            writer.SetString($"StageGSystemSet{i}CoolingEn2Json",JsonSerializer.Serialize(s.CoolingEn2));
            writer.SetString($"StageGSystemSet{i}HeatingC4Mode",s.HeatingC4Mode);
            writer.SetString($"StageGSystemSet{i}HeatingC4Hydraulics",s.HeatingC4Hydraulics);
            writer.SetString($"StageGSystemSet{i}HeatingC4PowerScope",s.HeatingC4PowerScope);
            if(s.HeatingC4Branches is not null)writer.SetString($"StageGSystemSet{i}HeatingC4Branches",s.HeatingC4Branches);
            writer.SetString($"StageGSystemSet{i}HeatingC4StorageOutlet",s.HeatingC4StorageOutlet);
            writer.SetString($"StageGSystemSet{i}HeatingC4DistributionPlacement",s.HeatingC4DistributionPlacement);
            if(s.HeatingC4NominalPower.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4NominalPower",s.HeatingC4NominalPower.Value);
            if(s.HeatingC4MeanDelta.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4MeanDelta",s.HeatingC4MeanDelta.Value);
            if(s.HeatingC4WaterDelta.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4WaterDelta",s.HeatingC4WaterDelta.Value);
            if(s.HeatingC4Exponent.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4Exponent",s.HeatingC4Exponent.Value);
            if(s.HeatingC4VolumetricHeatCapacity.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4VolumetricHeatCapacity",s.HeatingC4VolumetricHeatCapacity.Value);
            if(s.HeatingC4MaximumFlow.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4MaximumFlow",s.HeatingC4MaximumFlow.Value);
            if(s.HeatingC4DutyFraction.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingC4DutyFraction",s.HeatingC4DutyFraction.Value);
            if(s.HeatingFlowDesign.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingFlowDesign",s.HeatingFlowDesign.Value);
            if(s.HeatingReturnDesign.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingReturnDesign",s.HeatingReturnDesign.Value);
            writer.SetString($"StageGSystemSet{i}HeatingDistributionLocation",s.HeatingDistributionLocation);
            writer.SetString($"StageGSystemSet{i}HeatingRiserLocation",s.HeatingRiserLocation);
            if(s.HeatingCurveIndoor.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingCurveIndoor",s.HeatingCurveIndoor.Value);
            if(s.HeatingCurveOutdoorDesign.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingCurveOutdoorDesign",s.HeatingCurveOutdoorDesign.Value);
            if(s.HeatingCurveLimit.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingCurveLimit",s.HeatingCurveLimit.Value);
            if(s.HeatingExternalPipeAmbient.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingExternalPipeAmbient",s.HeatingExternalPipeAmbient.Value);
            writer.SetString($"StageGSystemSet{i}HeatingStorageHourlyMode",s.HeatingStorageHourlyMode);
            writer.SetString($"StageGSystemSet{i}HeatingStoragePhysicalId",StorageIdentity.GetOrCreate(s.StableId,s.HeatingStoragePhysicalId));
            if(s.HeatingStorageDensity.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageDensity",s.HeatingStorageDensity.Value);
            if(s.HeatingStorageHeatCapacity.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageHeatCapacity",s.HeatingStorageHeatCapacity.Value);
            if(s.HeatingStorageUa.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageUa",s.HeatingStorageUa.Value);
            if(s.HeatingStorageAmbient.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageAmbient",s.HeatingStorageAmbient.Value);
            if(s.HeatingStorageMinimum.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageMinimum",s.HeatingStorageMinimum.Value);
            if(s.HeatingStorageMaximum.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageMaximum",s.HeatingStorageMaximum.Value);
            if(s.HeatingStorageInitial.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageInitial",s.HeatingStorageInitial.Value);
            if(s.HeatingStorageTarget.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageTarget",s.HeatingStorageTarget.Value);
            if(s.HeatingStorageSource.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageSource",s.HeatingStorageSource.Value);
            if(s.HeatingStorageChargePower.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageChargePower",s.HeatingStorageChargePower.Value);
            if(s.HeatingStorageDischargePower.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageDischargePower",s.HeatingStorageDischargePower.Value);
            if(s.HeatingStorageHxUa.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageHxUa",s.HeatingStorageHxUa.Value);
            if(s.HeatingStorageHxHotCapacity.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageHxHotCapacity",s.HeatingStorageHxHotCapacity.Value);
            if(s.HeatingStorageHxColdCapacity.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageHxColdCapacity",s.HeatingStorageHxColdCapacity.Value);
            if(s.HeatingDhwInnerVolume.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwInnerVolume",s.HeatingDhwInnerVolume.Value);
            if(s.HeatingDhwInnerDensity.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwInnerDensity",s.HeatingDhwInnerDensity.Value);
            if(s.HeatingDhwInnerCp.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwInnerCp",s.HeatingDhwInnerCp.Value);
            if(s.HeatingDhwInnerWallUa.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwInnerWallUa",s.HeatingDhwInnerWallUa.Value);
            if(s.HeatingDhwInnerInitial.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwInnerInitial",s.HeatingDhwInnerInitial.Value);
            if(s.HeatingDhwColdInlet.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwColdInlet",s.HeatingDhwColdInlet.Value);
            if(s.HeatingDhwServiceOutlet.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingDhwServiceOutlet",s.HeatingDhwServiceOutlet.Value);
            if(s.HeatingDhwAuthored24hLitres is not null)writer.SetString($"StageGSystemSet{i}HeatingDhwAuthored24hLitres",s.HeatingDhwAuthored24hLitres);
            if(s.VentSystemKind is {} kind)writer.SetString($"StageGSystemSet{i}VentSystemKind",kind.ToString());
            if(s.CoolingEquipment is not null)writer.SetString($"StageGSystemSet{i}CoolingEquipment",JsonSerializer.Serialize(s.CoolingEquipment));
            if(s.VentHumidifier is not null)writer.SetString($"StageGSystemSet{i}VentHumidifier",JsonSerializer.Serialize(s.VentHumidifier));
            if(s.VentAirHeating is not null)writer.SetString($"StageGSystemSet{i}VentAirHeating",JsonSerializer.Serialize(s.VentAirHeating));
            if(s.HeatingStorageVolume.HasValue)writer.SetDouble($"StageGSystemSet{i}HeatingStorageVolume",s.HeatingStorageVolume.Value);writer.SetString($"StageGSystemSet{i}CoolingEmission",s.CoolingEmission);writer.SetString($"StageGSystemSet{i}CoolingDistribution",s.CoolingDistribution);writer.SetString($"StageGSystemSet{i}VentAirflowMode",s.VentAirflowMode);if(s.VentDesignAirflow.HasValue)writer.SetDouble($"StageGSystemSet{i}VentDesignAirflow",s.VentDesignAirflow.Value);writer.SetDouble($"StageGSystemSet{i}VentMechanicalCoverage",s.VentMechanicalCoverage);writer.SetString($"StageGSystemSet{i}VentHeatRecoveryMode",s.VentHeatRecoveryMode);if(s.VentHeatRecoveryTemperatureEfficiency.HasValue)writer.SetDouble($"StageGSystemSet{i}VentHeatRecoveryTemperatureEfficiency",s.VentHeatRecoveryTemperatureEfficiency.Value);if(s.VentHeatRecoveryMoistureEfficiency.HasValue)writer.SetDouble($"StageGSystemSet{i}VentHeatRecoveryMoistureEfficiency",s.VentHeatRecoveryMoistureEfficiency.Value);if(s.VentHeatRecoveryDuctCorrection.HasValue)writer.SetDouble($"StageGSystemSet{i}VentHeatRecoveryDuctCorrection",s.VentHeatRecoveryDuctCorrection.Value);writer.SetString($"StageGSystemSet{i}VentFanDefinitionMode",s.VentFanDefinitionMode);if(s.VentSupplySfp.HasValue)writer.SetDouble($"StageGSystemSet{i}VentSupplySfp",s.VentSupplySfp.Value);if(s.VentExtractSfp.HasValue)writer.SetDouble($"StageGSystemSet{i}VentExtractSfp",s.VentExtractSfp.Value);if(s.VentSupplyPressureRise.HasValue)writer.SetDouble($"StageGSystemSet{i}VentSupplyPressureRise",s.VentSupplyPressureRise.Value);if(s.VentExtractPressureRise.HasValue)writer.SetDouble($"StageGSystemSet{i}VentExtractPressureRise",s.VentExtractPressureRise.Value);if(s.VentSupplyFanEfficiency.HasValue)writer.SetDouble($"StageGSystemSet{i}VentSupplyFanEfficiency",s.VentSupplyFanEfficiency.Value);if(s.VentExtractFanEfficiency.HasValue)writer.SetDouble($"StageGSystemSet{i}VentExtractFanEfficiency",s.VentExtractFanEfficiency.Value);if(s.VentNightAvailable.HasValue)writer.SetBoolean($"StageGSystemSet{i}VentNightAvailable",s.VentNightAvailable.Value);if(s.VentSummerBypass.HasValue)writer.SetBoolean($"StageGSystemSet{i}VentSummerBypass",s.VentSummerBypass.Value);writer.SetDouble($"StageGSystemSet{i}VentGroundHeatExchangerHeating",s.VentGroundHeatExchangerHeating);writer.SetDouble($"StageGSystemSet{i}VentGroundHeatExchangerCooling",s.VentGroundHeatExchangerCooling);writer.SetString($"StageGSystemSet{i}VentAirTreatmentMode",s.VentAirTreatmentMode);if(s.VentHeatingSupplyTemperatureLimit.HasValue)writer.SetDouble($"StageGSystemSet{i}VentHeatingSupplyTemperatureLimit",s.VentHeatingSupplyTemperatureLimit.Value);if(s.VentCoolingSupplyTemperatureLimit.HasValue)writer.SetDouble($"StageGSystemSet{i}VentCoolingSupplyTemperatureLimit",s.VentCoolingSupplyTemperatureLimit.Value);writer.SetInt32($"StageGSystemSet{i}ZoneCount",s.ZoneIds.Count);var j=0;foreach(var id in s.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal))writer.SetString($"StageGSystemSet{i}Zone{j++}",id);}
        writer.SetString("StageGDistrictNetworkAuthoringJson",_districtNetworkAuthoringJson);
        writer.SetString("StageGR7EPhysicalStorageUiJson",_physicalStorageUiJson);
        writer.SetString("StageGR7F2MultiEmitterUiJson",_multiEmitterUiJson);
        // Do not mark an unresolved migration as committed: the older per-Set
        // JSON fields remain intact and can be reopened with the legacy release.
        if(_generationMigrationHold is null)
            writer.SetString(BuildingGenerationRegistry.PersistenceKey,
                BuildingGenerationRegistry.Save(_generationRegistry));
        writer.SetString("StageGR7H2SelectedPlantId",_selectedGenerationPlantId??string.Empty);
        writer.SetString("StageGR7F3AcceptedOnlyFingerprint",_acceptedOnlyFingerprint);
        // Old StageGR7GActualHourly flag is deprecated. No duplicate hourly mode is persisted.
        writer.SetString("StageGActiveSystemSet",_activeSystemSetName??string.Empty);writer.SetString("StageGManagerMode",_managerMode);writer.SetString("StageGFunctionalWorkspace",_functionalWorkspace);writer.SetString("StageGSystemsWorkspace",_systemsWorkspace);if(_buildingN50Override.HasValue)writer.SetDouble("StageGBuildingN50",_buildingN50Override.Value);writer.SetString("StageGView",_view);writer.SetString("StageGPreviewView",_previewView);writer.SetString("StageGFilterMode",_filterMode);writer.SetString("StageGFilterScope",_filterScope);writer.SetBoolean("StageGShowAdvancedInputs",_showAdvancedInputs);
        writer.SetString("StageGBuildingMixTemplateId",_buildingMixTemplateId??string.Empty);writer.SetString("StageGBuildingMixTemplateScenario",_buildingMixTemplateScenario??"Standard");
        writer.SetInt32("StageGBuildingMixCount",_buildingMix.Count);for(var i=0;i<_buildingMix.Count;i++){var x=_buildingMix[i];writer.SetString($"StageGBuildingMix{i}Provider",x.ProviderId);writer.SetString($"StageGBuildingMix{i}Profile",x.ProfileId);writer.SetString($"StageGBuildingMix{i}Scenario",x.ScenarioId??string.Empty);writer.SetDouble($"StageGBuildingMix{i}Percent",x.FloorAreaPercent);}
        return base.Write(writer);
    }
    public override bool Read(GH_IReader reader)
    {
        // Preserve invalid persisted data for explicit repair; Solve must refuse it rather than silently dropping the owner.
        ReadMonthlyEquipment(reader);
        ReadOrdinaryDistrictEvidence(reader);
        ReadZoneCapacityOverrides(reader);
        ReadTerminalAllocations(reader);
        ReadUsageProfiles(reader);
        _buildingMixTemplateId=reader.ItemExists("StageGBuildingMixTemplateId")?reader.GetString("StageGBuildingMixTemplateId"):string.Empty;_buildingMixTemplateScenario=reader.ItemExists("StageGBuildingMixTemplateScenario")?reader.GetString("StageGBuildingMixTemplateScenario"):"Standard";
        _buildingMix.Clear();var bmc=reader.ItemExists("StageGBuildingMixCount")?reader.GetInt32("StageGBuildingMixCount"):0;for(var i=0;i<bmc;i++)_buildingMix.Add(new ManagedBuildingMixEntry{ProviderId=reader.GetString($"StageGBuildingMix{i}Provider"),ProfileId=reader.GetString($"StageGBuildingMix{i}Profile"),ScenarioId=reader.GetString($"StageGBuildingMix{i}Scenario"),FloorAreaPercent=reader.GetDouble($"StageGBuildingMix{i}Percent")});
        _systemSets.Clear();var ssc=reader.ItemExists("StageGSystemSetCount")?reader.GetInt32("StageGSystemSetCount"):0;for(var i=0;i<ssc;i++){var state=new ManagedSystemSetState{Name=reader.GetString($"StageGSystemSet{i}Name"),StableId=SystemSetIdentityFacade.FromSerialized(reader.ItemExists($"StageGSystemSet{i}StableId")?reader.GetString($"StageGSystemSet{i}StableId"):null,reader.GetString($"StageGSystemSet{i}Name")),Priority=reader.GetInt32($"StageGSystemSet{i}Priority"),Heating=reader.GetString($"StageGSystemSet{i}Heating"),Cooling=reader.GetString($"StageGSystemSet{i}Cooling"),Ventilation=reader.GetString($"StageGSystemSet{i}Ventilation"),PhysicalDeviceInventoryJson=reader.ItemExists($"StageGSystemSet{i}Stage5EInventory")?reader.GetString($"StageGSystemSet{i}Stage5EInventory"):null,
            PhysicalPumpInventoryJson=reader.ItemExists($"StageGSystemSet{i}Stage72R6Pumps")?reader.GetString($"StageGSystemSet{i}Stage72R6Pumps"):null,
            HydraulicInventoryJson=reader.ItemExists($"StageGSystemSet{i}Stage72R8Hydraulics")?reader.GetString($"StageGSystemSet{i}Stage72R8Hydraulics"):null,
            PumpRoutingInventoryJson=reader.ItemExists($"StageGSystemSet{i}Stage72R9PumpRouting")?reader.GetString($"StageGSystemSet{i}Stage72R9PumpRouting"):null,
            PhysicalProfileSourcesJson=reader.ItemExists($"StageGSystemSet{i}R7H6ProfileSources")?reader.GetString($"StageGSystemSet{i}R7H6ProfileSources"):null,
            StaticHydronicEquipmentJson=reader.ItemExists($"StageGSystemSet{i}R7H6StaticHydronic")?reader.GetString($"StageGSystemSet{i}R7H6StaticHydronic"):null,
            StaticEnvironmentalEquipmentJson=reader.ItemExists($"StageGSystemSet{i}R7H6StaticEnvironment")?reader.GetString($"StageGSystemSet{i}R7H6StaticEnvironment"):null,
            NativeAhuInventoryJson=reader.ItemExists($"StageGSystemSet{i}StageHAhuInventory")?reader.GetString($"StageGSystemSet{i}StageHAhuInventory"):null,
            NativeCo2ZoneInventoryJson=reader.ItemExists($"StageGSystemSet{i}StageICo2ZoneInventory")?reader.GetString($"StageGSystemSet{i}StageICo2ZoneInventory"):null,
            NativeAirNetworkInventoryJson=reader.ItemExists($"StageGSystemSet{i}StageJNetworkInventory")?reader.GetString($"StageGSystemSet{i}StageJNetworkInventory"):null,
            PhysicalHeatBasisPolicy=reader.ItemExists($"StageGSystemSet{i}Stage5EHeatBasis")?reader.GetString($"StageGSystemSet{i}Stage5EHeatBasis"):"AUDIT_ONLY",
            Dhw=reader.ItemExists($"StageGSystemSet{i}Dhw")?reader.GetString($"StageGSystemSet{i}Dhw"):(reader.GetString($"StageGSystemSet{i}Name")==DefaultSetName?DefaultDhwUi:"INHERIT"),HeatingEmission=reader.ItemExists($"StageGSystemSet{i}HeatingEmission")?reader.GetString($"StageGSystemSet{i}HeatingEmission"):"TEMPLATE",HeatingDistribution=reader.ItemExists($"StageGSystemSet{i}HeatingDistribution")?reader.GetString($"StageGSystemSet{i}HeatingDistribution"):"TEMPLATE",HeatingControl=reader.ItemExists($"StageGSystemSet{i}HeatingControl")?reader.GetString($"StageGSystemSet{i}HeatingControl"):"TEMPLATE",
            HeatingAccounting=reader.ItemExists($"StageGSystemSet{i}HeatingAccounting")?reader.GetString($"StageGSystemSet{i}HeatingAccounting"):"TEMPLATE",
            HeatingPipeInsulation=reader.ItemExists($"StageGSystemSet{i}HeatingPipeInsulation")?reader.GetString($"StageGSystemSet{i}HeatingPipeInsulation"):"TEMPLATE",
            HeatingBranchInsulation=reader.ItemExists($"StageGSystemSet{i}HeatingBranchInsulation")?reader.GetString($"StageGSystemSet{i}HeatingBranchInsulation"):"TEMPLATE",
            HeatingFittingsInsulated=reader.ItemExists($"StageGSystemSet{i}HeatingFittingsInsulated")?reader.GetBoolean($"StageGSystemSet{i}HeatingFittingsInsulated"):null,
            HeatingGeneratorNominal=reader.ItemExists($"StageGSystemSet{i}HeatingGeneratorNominal")?reader.GetDouble($"StageGSystemSet{i}HeatingGeneratorNominal"):null,
            HeatingGeneratorMaxAvailable=reader.ItemExists($"StageGSystemSet{i}HeatingGeneratorMaxAvailable")?reader.GetDouble($"StageGSystemSet{i}HeatingGeneratorMaxAvailable"):null,
            HeatingGeneratorEfficiency=reader.ItemExists($"StageGSystemSet{i}HeatingGeneratorEfficiency")?reader.GetDouble($"StageGSystemSet{i}HeatingGeneratorEfficiency"):null,
            HeatingHeatPumpF0=reader.ItemExists($"StageGSystemSet{i}HeatingHeatPumpF0")?reader.GetDouble($"StageGSystemSet{i}HeatingHeatPumpF0"):null,
            HeatingStorageHourlyMode=reader.ItemExists($"StageGSystemSet{i}HeatingStorageHourlyMode")?reader.GetString($"StageGSystemSet{i}HeatingStorageHourlyMode"):"OFF",
            HeatingStoragePhysicalId=StorageIdentity.GetOrCreate(
                SystemSetIdentityFacade.FromSerialized(reader.ItemExists($"StageGSystemSet{i}StableId")?reader.GetString($"StageGSystemSet{i}StableId"):null,reader.GetString($"StageGSystemSet{i}Name")),
                reader.ItemExists($"StageGSystemSet{i}HeatingStoragePhysicalId")?reader.GetString($"StageGSystemSet{i}HeatingStoragePhysicalId"):null),
            HeatingStorageDensity=reader.ItemExists($"StageGSystemSet{i}HeatingStorageDensity")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageDensity"):null,
            HeatingStorageHeatCapacity=reader.ItemExists($"StageGSystemSet{i}HeatingStorageHeatCapacity")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageHeatCapacity"):null,
            HeatingStorageUa=reader.ItemExists($"StageGSystemSet{i}HeatingStorageUa")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageUa"):null,
            HeatingStorageAmbient=reader.ItemExists($"StageGSystemSet{i}HeatingStorageAmbient")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageAmbient"):null,
            HeatingStorageMinimum=reader.ItemExists($"StageGSystemSet{i}HeatingStorageMinimum")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageMinimum"):null,
            HeatingStorageMaximum=reader.ItemExists($"StageGSystemSet{i}HeatingStorageMaximum")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageMaximum"):null,
            HeatingStorageInitial=reader.ItemExists($"StageGSystemSet{i}HeatingStorageInitial")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageInitial"):null,
            HeatingStorageTarget=reader.ItemExists($"StageGSystemSet{i}HeatingStorageTarget")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageTarget"):null,
            HeatingStorageSource=reader.ItemExists($"StageGSystemSet{i}HeatingStorageSource")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageSource"):null,
            HeatingStorageChargePower=reader.ItemExists($"StageGSystemSet{i}HeatingStorageChargePower")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageChargePower"):null,
            HeatingStorageDischargePower=reader.ItemExists($"StageGSystemSet{i}HeatingStorageDischargePower")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageDischargePower"):null,
            HeatingStorageHxUa=reader.ItemExists($"StageGSystemSet{i}HeatingStorageHxUa")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageHxUa"):null,
            HeatingStorageHxHotCapacity=reader.ItemExists($"StageGSystemSet{i}HeatingStorageHxHotCapacity")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageHxHotCapacity"):null,
            HeatingStorageHxColdCapacity=reader.ItemExists($"StageGSystemSet{i}HeatingStorageHxColdCapacity")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageHxColdCapacity"):null,
            HeatingDhwInnerVolume=reader.ItemExists($"StageGSystemSet{i}HeatingDhwInnerVolume")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwInnerVolume"):null,
            HeatingDhwInnerDensity=reader.ItemExists($"StageGSystemSet{i}HeatingDhwInnerDensity")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwInnerDensity"):null,
            HeatingDhwInnerCp=reader.ItemExists($"StageGSystemSet{i}HeatingDhwInnerCp")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwInnerCp"):null,
            HeatingDhwInnerWallUa=reader.ItemExists($"StageGSystemSet{i}HeatingDhwInnerWallUa")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwInnerWallUa"):null,
            HeatingDhwInnerInitial=reader.ItemExists($"StageGSystemSet{i}HeatingDhwInnerInitial")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwInnerInitial"):null,
            HeatingDhwColdInlet=reader.ItemExists($"StageGSystemSet{i}HeatingDhwColdInlet")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwColdInlet"):null,
            HeatingDhwServiceOutlet=reader.ItemExists($"StageGSystemSet{i}HeatingDhwServiceOutlet")?reader.GetDouble($"StageGSystemSet{i}HeatingDhwServiceOutlet"):null,
            HeatingDhwAuthored24hLitres=reader.ItemExists($"StageGSystemSet{i}HeatingDhwAuthored24hLitres")?reader.GetString($"StageGSystemSet{i}HeatingDhwAuthored24hLitres"):null,
            HeatingStorageVolume=reader.ItemExists($"StageGSystemSet{i}HeatingStorageVolume")?reader.GetDouble($"StageGSystemSet{i}HeatingStorageVolume"):null,
            HeatingDistributionLength=reader.ItemExists($"StageGSystemSet{i}HeatingDistributionLength")?reader.GetDouble($"StageGSystemSet{i}HeatingDistributionLength"):null,
            HeatingRiserLength=reader.ItemExists($"StageGSystemSet{i}HeatingRiserLength")?reader.GetDouble($"StageGSystemSet{i}HeatingRiserLength"):null,
            HeatingBranchLength=reader.ItemExists($"StageGSystemSet{i}HeatingBranchLength")?reader.GetDouble($"StageGSystemSet{i}HeatingBranchLength"):null,
            HeatingEn2=ReadEn2(reader,$"StageGSystemSet{i}HeatingEn2Json"),
            CoolingEn2=ReadEn2(reader,$"StageGSystemSet{i}CoolingEn2Json"),
            HeatingC4Mode=reader.ItemExists($"StageGSystemSet{i}HeatingC4Mode")?reader.GetString($"StageGSystemSet{i}HeatingC4Mode"):"OFF",
            HeatingC4Hydraulics=reader.ItemExists($"StageGSystemSet{i}HeatingC4Hydraulics")?reader.GetString($"StageGSystemSet{i}HeatingC4Hydraulics"):"UNDECLARED",
            HeatingC4PowerScope=reader.ItemExists($"StageGSystemSet{i}HeatingC4PowerScope")?reader.GetString($"StageGSystemSet{i}HeatingC4PowerScope"):"UNDECLARED",
            HeatingC4Branches=reader.ItemExists($"StageGSystemSet{i}HeatingC4Branches")?reader.GetString($"StageGSystemSet{i}HeatingC4Branches"):null,
            HeatingC4StorageOutlet=reader.ItemExists($"StageGSystemSet{i}HeatingC4StorageOutlet")?reader.GetString($"StageGSystemSet{i}HeatingC4StorageOutlet"):"UNDECLARED",
            HeatingC4DistributionPlacement=reader.ItemExists($"StageGSystemSet{i}HeatingC4DistributionPlacement")?reader.GetString($"StageGSystemSet{i}HeatingC4DistributionPlacement"):"UNDECLARED",
            HeatingC4NominalPower=reader.ItemExists($"StageGSystemSet{i}HeatingC4NominalPower")?reader.GetDouble($"StageGSystemSet{i}HeatingC4NominalPower"):null,
            HeatingC4MeanDelta=reader.ItemExists($"StageGSystemSet{i}HeatingC4MeanDelta")?reader.GetDouble($"StageGSystemSet{i}HeatingC4MeanDelta"):null,
            HeatingC4WaterDelta=reader.ItemExists($"StageGSystemSet{i}HeatingC4WaterDelta")?reader.GetDouble($"StageGSystemSet{i}HeatingC4WaterDelta"):null,
            HeatingC4Exponent=reader.ItemExists($"StageGSystemSet{i}HeatingC4Exponent")?reader.GetDouble($"StageGSystemSet{i}HeatingC4Exponent"):null,
            HeatingC4VolumetricHeatCapacity=reader.ItemExists($"StageGSystemSet{i}HeatingC4VolumetricHeatCapacity")?reader.GetDouble($"StageGSystemSet{i}HeatingC4VolumetricHeatCapacity"):null,
            HeatingC4MaximumFlow=reader.ItemExists($"StageGSystemSet{i}HeatingC4MaximumFlow")?reader.GetDouble($"StageGSystemSet{i}HeatingC4MaximumFlow"):null,
            HeatingC4DutyFraction=reader.ItemExists($"StageGSystemSet{i}HeatingC4DutyFraction")?reader.GetDouble($"StageGSystemSet{i}HeatingC4DutyFraction"):null,
            HeatingFlowDesign=reader.ItemExists($"StageGSystemSet{i}HeatingFlowDesign")?reader.GetDouble($"StageGSystemSet{i}HeatingFlowDesign"):null,
            HeatingReturnDesign=reader.ItemExists($"StageGSystemSet{i}HeatingReturnDesign")?reader.GetDouble($"StageGSystemSet{i}HeatingReturnDesign"):null,
            HeatingDistributionLocation=reader.ItemExists($"StageGSystemSet{i}HeatingDistributionLocation")?reader.GetString($"StageGSystemSet{i}HeatingDistributionLocation"):"TEMPLATE",
            HeatingRiserLocation=reader.ItemExists($"StageGSystemSet{i}HeatingRiserLocation")?reader.GetString($"StageGSystemSet{i}HeatingRiserLocation"):"TEMPLATE",
            HeatingCurveIndoor=reader.ItemExists($"StageGSystemSet{i}HeatingCurveIndoor")?reader.GetDouble($"StageGSystemSet{i}HeatingCurveIndoor"):null,
            HeatingCurveOutdoorDesign=reader.ItemExists($"StageGSystemSet{i}HeatingCurveOutdoorDesign")?reader.GetDouble($"StageGSystemSet{i}HeatingCurveOutdoorDesign"):null,
            HeatingCurveLimit=reader.ItemExists($"StageGSystemSet{i}HeatingCurveLimit")?reader.GetDouble($"StageGSystemSet{i}HeatingCurveLimit"):null,
            HeatingExternalPipeAmbient=reader.ItemExists($"StageGSystemSet{i}HeatingExternalPipeAmbient")?reader.GetDouble($"StageGSystemSet{i}HeatingExternalPipeAmbient"):null,CoolingEmission=reader.ItemExists($"StageGSystemSet{i}CoolingEmission")?reader.GetString($"StageGSystemSet{i}CoolingEmission"):"TEMPLATE",CoolingDistribution=reader.ItemExists($"StageGSystemSet{i}CoolingDistribution")?reader.GetString($"StageGSystemSet{i}CoolingDistribution"):"TEMPLATE"};state.DhwMode=reader.ItemExists($"StageGSystemSet{i}DhwMode")?reader.GetString($"StageGSystemSet{i}DhwMode"):"INHERIT";
            if(reader.ItemExists($"StageGSystemSet{i}EmitterUiJson"))
            {
                try
                {
                    using var emitterDoc=JsonDocument.Parse(reader.GetString($"StageGSystemSet{i}EmitterUiJson"));
                    var e=emitterDoc.RootElement;
                    string S(string key,string fallback)=>e.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.String?x.GetString()??fallback:fallback;
                    double? N(string key)=>e.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.Number&&x.TryGetDouble(out var n)&&double.IsFinite(n)?n:null;
                    state.HeatingEmitterSubtype=S("HeatingEmitterSubtype","AUTO");state.CoolingEmitterSubtype=S("CoolingEmitterSubtype","AUTO");
                    state.HeatingEmitterPower=N("HeatingEmitterPower");state.CoolingEmitterPower=N("CoolingEmitterPower");
                    state.HeatingEmitterPowerUnit=S("HeatingEmitterPowerUnit","W");state.CoolingEmitterPowerUnit=S("CoolingEmitterPowerUnit","W");
                    state.HeatingEmitterReference=S("HeatingEmitterReference","AUTO");state.CoolingEmitterReference=S("CoolingEmitterReference","AUTO");
                    state.HeatingEmitterExponent=N("HeatingEmitterExponent");state.CoolingEmitterExponent=N("CoolingEmitterExponent");
                    state.HeatingEmitterConvective=N("HeatingEmitterConvective");state.CoolingEmitterConvective=N("CoolingEmitterConvective");
                    state.HeatingEmitterSensor=S("HeatingEmitterSensor","AIR");state.CoolingEmitterSensor=S("CoolingEmitterSensor","OPERATIVE");
                    state.HeatingEmitterControl=S("HeatingEmitterControl","P");state.CoolingEmitterControl=S("CoolingEmitterControl","PI");
                    state.HeatingEmitterActuator=S("HeatingEmitterActuator","AUTO");state.CoolingEmitterActuator=S("CoolingEmitterActuator","AUTO");
                    state.HeatingEmitterPBand=N("HeatingEmitterPBand");state.CoolingEmitterPBand=N("CoolingEmitterPBand");
                    state.HeatingEmitterIntegralMinutes=N("HeatingEmitterIntegralMinutes");state.CoolingEmitterIntegralMinutes=N("CoolingEmitterIntegralMinutes");
                    state.HeatingEmitterHysteresis=N("HeatingEmitterHysteresis");state.CoolingEmitterHysteresis=N("CoolingEmitterHysteresis");
                    if(state.HeatingEmitterPowerUnit is not ("W" or "W_M2")||state.CoolingEmitterPowerUnit is not ("W" or "W_M2")||
                       (state.HeatingEmitterConvective is { } fh && (fh<0||fh>1))||
                       (state.CoolingEmitterConvective is { } fc && (fc<0||fc>1)))
                        throw new FormatException("Invalid persisted emission UI units or fraction");
                }
                catch(Exception ex) when (ex is JsonException or FormatException)
                {throw new InvalidOperationException("Zone Manager emission UI state is invalid; refused to silently discard authored data.",ex);}
            }
            if(reader.ItemExists($"StageGSystemSet{i}DistributionUiJson"))
            {
                try
                {
                    using var doc=JsonDocument.Parse(reader.GetString($"StageGSystemSet{i}DistributionUiJson"));
                    var e=doc.RootElement;
                    string S(string key,string fallback)=>e.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.String?x.GetString()??fallback:fallback;
                    double? N(string key)=>e.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.Number&&x.TryGetDouble(out var n)&&double.IsFinite(n)?n:null;
                    state.CoolingFlowDesign=N("CoolingFlowDesign");state.CoolingReturnDesign=N("CoolingReturnDesign");
                    state.CoolingDistributionLength=N("CoolingDistributionLength");state.CoolingRiserLength=N("CoolingRiserLength");
                    state.CoolingBranchLength=N("CoolingBranchLength");state.CoolingExternalPipeAmbient=N("CoolingExternalPipeAmbient");
                    state.CoolingPipeInsulation=S("CoolingPipeInsulation","UNDECLARED");
                    state.CoolingDistributionLocation=S("CoolingDistributionLocation","UNDECLARED");
                    state.CoolingRiserLocation=S("CoolingRiserLocation","UNDECLARED");
                    string CurveJson(string key)
                    {
                        if(!e.TryGetProperty(key,out var x))return string.Empty; // older GH documents
                        if(x.ValueKind!=JsonValueKind.String)throw new FormatException("Invalid persisted curve payload.");
                        return x.GetString()??throw new FormatException("Null persisted curve payload.");
                    }
                    state.HeatingSupplyCurveJson=CurveJson("HeatingSupplyCurveJson");
                    state.CoolingSupplyCurveJson=CurveJson("CoolingSupplyCurveJson");
                    _=TemperatureCurveAuthoring.Read(state.HeatingSupplyCurveJson,true);
                    _=TemperatureCurveAuthoring.Read(state.CoolingSupplyCurveJson,false);
                    state.HeatingSupplyControl=S("HeatingSupplyControl","SOURCE_DEFINED");
                    state.CoolingSupplyControl=S("CoolingSupplyControl","SOURCE_DEFINED");
                    state.HeatingPumpControl=S("HeatingPumpControl","SOURCE_DEFINED");
                    state.CoolingPumpControl=S("CoolingPumpControl","SOURCE_DEFINED");
                    state.CoolingCondensationProtection=S("CoolingCondensationProtection","AUTO_REQUIRED");
                    if(state.CoolingFlowDesign is { } tf && (tf< -20||tf>60) ||
                       state.CoolingReturnDesign is { } tr && (tr< -20||tr>60) ||
                       state.CoolingFlowDesign is { } t1 && state.CoolingReturnDesign is { } t2 && t1>=t2 ||
                       new[]{state.CoolingDistributionLength,state.CoolingRiserLength,state.CoolingBranchLength}
                         .Any(v=>v is { } x && x<0) ||
                       state.CoolingExternalPipeAmbient is { } ta && (ta< -60||ta>100) ||
                       state.CoolingPipeInsulation is not ("UNDECLARED" or "VAPOUR_TIGHT_INSULATED" or "INSULATED_UNVERIFIED" or "UNINSULATED") ||
                       state.CoolingDistributionLocation is not ("UNDECLARED" or "Conditioned" or "Unconditioned") ||
                       state.CoolingRiserLocation is not ("UNDECLARED" or "Conditioned" or "Unconditioned") ||
                       state.HeatingSupplyControl is not ("SOURCE_DEFINED" or "FIXED" or "WEATHER_COMPENSATED" or "OUTDOOR_ADAPTIVE") ||
                       state.CoolingSupplyControl is not ("SOURCE_DEFINED" or "FIXED" or "OUTDOOR_ADAPTIVE" or "FIXED_DEWPOINT_LIMIT") ||
                       state.HeatingPumpControl is not ("SOURCE_DEFINED" or "CONSTANT_FLOW" or "VARIABLE_FLOW") ||
                       state.CoolingPumpControl is not ("SOURCE_DEFINED" or "CONSTANT_FLOW" or "VARIABLE_FLOW") ||
                       state.CoolingCondensationProtection is not ("AUTO_REQUIRED" or "DECLARED_EXTERNAL_PROTECTION" or "NOT_APPLICABLE"))
                        throw new FormatException("Invalid cooling distribution design or controller authoring state");
                }
                catch(Exception ex) when(ex is JsonException or FormatException or ArgumentException)
                {throw new InvalidOperationException("Zone Manager distribution UI state invalid; authored data not silently discarded",ex);}
            }
            if(reader.ItemExists($"StageGSystemSet{i}GenerationPlantUiJson"))
            {
                var physicalJson=reader.GetString($"StageGSystemSet{i}GenerationPlantUiJson");
                if(!string.IsNullOrWhiteSpace(physicalJson))_ = GenerationPlantValidator.ReadAndValidate(physicalJson);
                state.GenerationPlantUiJson=physicalJson;
            }
            state.DirectDhwInventoryJson=reader.ItemExists($"StageGSystemSet{i}Ref15b3Hf2DirectDhw")?reader.GetString($"StageGSystemSet{i}Ref15b3Hf2DirectDhw"):null;
            state.SharedCoolingInventoryJson=SharedCoolingAuthoring.ReadDeclaration(reader,i);
            state.HourlyAhuSections=AhuAuthoring.ReadDeclaration(reader,i);
            (state.SharedHourlyHeatingNominal,state.SharedHourlyHeatingWeights)=AhuSharedHeating.ReadDeclaration(reader,i);
            state.SharedHeatingInstallation=AhuHeatingSources.ReadDeclaration(reader,i);
            state.DhwCirculation=reader.ItemExists($"StageGSystemSet{i}DhwCirculation")?reader.GetBoolean($"StageGSystemSet{i}DhwCirculation"):null;
            state.DhwFitting=reader.ItemExists($"StageGSystemSet{i}DhwFitting")?reader.GetString($"StageGSystemSet{i}DhwFitting"):"TEMPLATE";
            state.DhwAccounting=reader.ItemExists($"StageGSystemSet{i}DhwAccounting")?reader.GetString($"StageGSystemSet{i}DhwAccounting"):"TEMPLATE";
            state.DhwDistributionLocation=reader.ItemExists($"StageGSystemSet{i}DhwDistributionLocation")?reader.GetString($"StageGSystemSet{i}DhwDistributionLocation"):"TEMPLATE";
            state.DhwInsulation=reader.ItemExists($"StageGSystemSet{i}DhwInsulation")?reader.GetString($"StageGSystemSet{i}DhwInsulation"):"TEMPLATE";
            state.DhwBranchMaterial=reader.ItemExists($"StageGSystemSet{i}DhwBranchMaterial")?reader.GetString($"StageGSystemSet{i}DhwBranchMaterial"):"TEMPLATE";
            state.DhwStorageType=reader.ItemExists($"StageGSystemSet{i}DhwStorageType")?reader.GetString($"StageGSystemSet{i}DhwStorageType"):"TEMPLATE";
            state.DhwStorageLocation=reader.ItemExists($"StageGSystemSet{i}DhwStorageLocation")?reader.GetString($"StageGSystemSet{i}DhwStorageLocation"):"TEMPLATE";
            state.DhwConnectionsInsulated=reader.ItemExists($"StageGSystemSet{i}DhwConnectionsInsulated")?reader.GetBoolean($"StageGSystemSet{i}DhwConnectionsInsulated"):null;
            state.DhwDistributionLength=reader.ItemExists($"StageGSystemSet{i}DhwDistributionLength")?reader.GetDouble($"StageGSystemSet{i}DhwDistributionLength"):null;
            state.DhwRiserLength=reader.ItemExists($"StageGSystemSet{i}DhwRiserLength")?reader.GetDouble($"StageGSystemSet{i}DhwRiserLength"):null;
            state.DhwBranchLength=reader.ItemExists($"StageGSystemSet{i}DhwBranchLength")?reader.GetDouble($"StageGSystemSet{i}DhwBranchLength"):null;
            state.DhwCirculationDistributionLength=reader.ItemExists($"StageGSystemSet{i}DhwCirculationDistributionLength")?reader.GetDouble($"StageGSystemSet{i}DhwCirculationDistributionLength"):null;
            state.DhwCirculationRiserLength=reader.ItemExists($"StageGSystemSet{i}DhwCirculationRiserLength")?reader.GetDouble($"StageGSystemSet{i}DhwCirculationRiserLength"):null;
            state.DhwStorageVolume=reader.ItemExists($"StageGSystemSet{i}DhwStorageVolume")?reader.GetDouble($"StageGSystemSet{i}DhwStorageVolume"):null;
            state.LightingMethod=reader.ItemExists($"StageGSystemSet{i}LightingMethod")?reader.GetString($"StageGSystemSet{i}LightingMethod"):"INHERIT";state.LightingLuminaire=reader.ItemExists($"StageGSystemSet{i}LightingLuminaire")?reader.GetString($"StageGSystemSet{i}LightingLuminaire"):"RasterPrismatic";state.LightingLamp=reader.ItemExists($"StageGSystemSet{i}LightingLamp")?reader.GetString($"StageGSystemSet{i}LightingLamp"):"LedUnspecified";state.LightingOccupancy=reader.ItemExists($"StageGSystemSet{i}LightingOccupancy")?reader.GetString($"StageGSystemSet{i}LightingOccupancy"):"ManualOnOff";state.LightingConstant=reader.ItemExists($"StageGSystemSet{i}LightingConstant")?reader.GetString($"StageGSystemSet{i}LightingConstant"):"NonDimmable";
            state.LightingDimmingAvailable=reader.ItemExists($"StageGSystemSet{i}LightingDimmingAvailable")&&reader.GetBoolean($"StageGSystemSet{i}LightingDimmingAvailable");
            if(reader.ItemExists($"StageGSystemSet{i}VentSystemKind"))state.VentSystemKind=Enum.Parse<H5057SystemKind>(reader.GetString($"StageGSystemSet{i}VentSystemKind"));
            if(reader.ItemExists($"StageGSystemSet{i}CoolingEquipment"))state.CoolingEquipment=JsonSerializer.Deserialize<EawCoolingPhysicalEquipment>(reader.GetString($"StageGSystemSet{i}CoolingEquipment"))?.Validate();
            if(reader.ItemExists($"StageGSystemSet{i}VentHumidifier"))state.VentHumidifier=JsonSerializer.Deserialize<H5057HumidifierDefinition>(reader.GetString($"StageGSystemSet{i}VentHumidifier"))?.Validate();
            if(reader.ItemExists($"StageGSystemSet{i}VentAirHeating"))state.VentAirHeating=JsonSerializer.Deserialize<H5057AirHeatingDefinition>(reader.GetString($"StageGSystemSet{i}VentAirHeating"))?.Validate();
            state.LightingDeskModelJson=reader.ItemExists($"StageGSystemSet{i}LightingDeskModelJson")?reader.GetString($"StageGSystemSet{i}LightingDeskModelJson"):string.Empty;state.LightingEmergency=reader.ItemExists($"StageGSystemSet{i}LightingEmergency")&&reader.GetBoolean($"StageGSystemSet{i}LightingEmergency");state.LightingPower=reader.ItemExists($"StageGSystemSet{i}LightingPower")?reader.GetDouble($"StageGSystemSet{i}LightingPower"):null;state.VentAirflowMode=reader.ItemExists($"StageGSystemSet{i}VentAirflowMode")?reader.GetString($"StageGSystemSet{i}VentAirflowMode"):"AUTOMATIC";state.VentDesignAirflow=reader.ItemExists($"StageGSystemSet{i}VentDesignAirflow")?reader.GetDouble($"StageGSystemSet{i}VentDesignAirflow"):null;state.VentMechanicalCoverage=reader.ItemExists($"StageGSystemSet{i}VentMechanicalCoverage")?reader.GetDouble($"StageGSystemSet{i}VentMechanicalCoverage"):1.0;state.VentHeatRecoveryMode=reader.ItemExists($"StageGSystemSet{i}VentHeatRecoveryMode")?reader.GetString($"StageGSystemSet{i}VentHeatRecoveryMode"):"TEMPLATE";state.VentHeatRecoveryTemperatureEfficiency=reader.ItemExists($"StageGSystemSet{i}VentHeatRecoveryTemperatureEfficiency")?reader.GetDouble($"StageGSystemSet{i}VentHeatRecoveryTemperatureEfficiency"):null;state.VentHeatRecoveryMoistureEfficiency=reader.ItemExists($"StageGSystemSet{i}VentHeatRecoveryMoistureEfficiency")?reader.GetDouble($"StageGSystemSet{i}VentHeatRecoveryMoistureEfficiency"):null;state.VentHeatRecoveryDuctCorrection=reader.ItemExists($"StageGSystemSet{i}VentHeatRecoveryDuctCorrection")?reader.GetDouble($"StageGSystemSet{i}VentHeatRecoveryDuctCorrection"):null;state.VentFanDefinitionMode=reader.ItemExists($"StageGSystemSet{i}VentFanDefinitionMode")?reader.GetString($"StageGSystemSet{i}VentFanDefinitionMode"):"NORMATIVE_SFP";state.VentSupplySfp=reader.ItemExists($"StageGSystemSet{i}VentSupplySfp")?reader.GetDouble($"StageGSystemSet{i}VentSupplySfp"):null;state.VentExtractSfp=reader.ItemExists($"StageGSystemSet{i}VentExtractSfp")?reader.GetDouble($"StageGSystemSet{i}VentExtractSfp"):null;state.VentSupplyPressureRise=reader.ItemExists($"StageGSystemSet{i}VentSupplyPressureRise")?reader.GetDouble($"StageGSystemSet{i}VentSupplyPressureRise"):null;state.VentExtractPressureRise=reader.ItemExists($"StageGSystemSet{i}VentExtractPressureRise")?reader.GetDouble($"StageGSystemSet{i}VentExtractPressureRise"):null;state.VentSupplyFanEfficiency=reader.ItemExists($"StageGSystemSet{i}VentSupplyFanEfficiency")?reader.GetDouble($"StageGSystemSet{i}VentSupplyFanEfficiency"):null;state.VentExtractFanEfficiency=reader.ItemExists($"StageGSystemSet{i}VentExtractFanEfficiency")?reader.GetDouble($"StageGSystemSet{i}VentExtractFanEfficiency"):null;state.VentNightAvailable=reader.ItemExists($"StageGSystemSet{i}VentNightAvailable")?reader.GetBoolean($"StageGSystemSet{i}VentNightAvailable"):null;state.VentSummerBypass=reader.ItemExists($"StageGSystemSet{i}VentSummerBypass")?reader.GetBoolean($"StageGSystemSet{i}VentSummerBypass"):null;state.VentGroundHeatExchangerHeating=reader.ItemExists($"StageGSystemSet{i}VentGroundHeatExchangerHeating")?reader.GetDouble($"StageGSystemSet{i}VentGroundHeatExchangerHeating"):0.0;state.VentGroundHeatExchangerCooling=reader.ItemExists($"StageGSystemSet{i}VentGroundHeatExchangerCooling")?reader.GetDouble($"StageGSystemSet{i}VentGroundHeatExchangerCooling"):0.0;state.VentAirTreatmentMode=reader.ItemExists($"StageGSystemSet{i}VentAirTreatmentMode")?reader.GetString($"StageGSystemSet{i}VentAirTreatmentMode"):"TEMPLATE";state.VentHeatingSupplyTemperatureLimit=reader.ItemExists($"StageGSystemSet{i}VentHeatingSupplyTemperatureLimit")?reader.GetDouble($"StageGSystemSet{i}VentHeatingSupplyTemperatureLimit"):null;state.VentCoolingSupplyTemperatureLimit=reader.ItemExists($"StageGSystemSet{i}VentCoolingSupplyTemperatureLimit")?reader.GetDouble($"StageGSystemSet{i}VentCoolingSupplyTemperatureLimit"):null;var zc=reader.GetInt32($"StageGSystemSet{i}ZoneCount");for(var j=0;j<zc;j++){var id=reader.GetString($"StageGSystemSet{i}Zone{j}");if(!string.IsNullOrWhiteSpace(id))state.ZoneIds.Add(id);}_systemSets.Add(state);} _activeSystemSetName=reader.ItemExists("StageGActiveSystemSet")?NullIfEmpty(reader.GetString("StageGActiveSystemSet")):null;_managerMode=reader.ItemExists("StageGManagerMode")?reader.GetString("StageGManagerMode"):"Functional";_functionalWorkspace=reader.ItemExists("StageGFunctionalWorkspace")?reader.GetString("StageGFunctionalWorkspace"):"Assignments";if(_functionalWorkspace is not("Assignments" or "Profiles" or "Building Mix"))_functionalWorkspace="Assignments";_districtNetworkAuthoringJson=reader.ItemExists("StageGDistrictNetworkAuthoringJson")?reader.GetString("StageGDistrictNetworkAuthoringJson"):string.Empty;
        var savedPhysicalStorage=reader.ItemExists("StageGR7EPhysicalStorageUiJson")
            ?reader.GetString("StageGR7EPhysicalStorageUiJson"):string.Empty;
        _=StorageValidator.Read(savedPhysicalStorage); // invalid persisted graph fails closed
        _physicalStorageUiJson=savedPhysicalStorage;
        _acceptedOnlyFingerprint=reader.ItemExists("StageGR7F3AcceptedOnlyFingerprint")?reader.GetString("StageGR7F3AcceptedOnlyFingerprint"):"";
        // Read legacy documents without allowing their obsolete R7G flag to change physics.
        var savedMultiEmitter=reader.ItemExists("StageGR7F2MultiEmitterUiJson")?reader.GetString("StageGR7F2MultiEmitterUiJson"):string.Empty;
        _=MultiEmitterAuthoring.Read(savedMultiEmitter,_systemSets.Select(x=>x.StableId));
        _multiEmitterUiJson=savedMultiEmitter;
        if(reader.ItemExists(BuildingGenerationRegistry.PersistenceKey))
            LoadBuildingPlants(reader.GetString(BuildingGenerationRegistry.PersistenceKey));
        else MigrateLegacyBuildingPlants();
        if(reader.ItemExists("StageGR7H2SelectedPlantId"))
        {
            var selected=reader.GetString("StageGR7H2SelectedPlantId");
            if(_generationRegistry.Groups.Any(g=>g.Id==selected))_selectedGenerationPlantId=selected;
        }
        _systemsWorkspace=reader.ItemExists("StageGSystemsWorkspace")?reader.GetString("StageGSystemsWorkspace"):"Assignments";_buildingN50Override=reader.ItemExists("StageGBuildingN50")?reader.GetDouble("StageGBuildingN50"):null;if(_buildingN50Override.HasValue&&(!double.IsFinite(_buildingN50Override.Value)||_buildingN50Override.Value<=0))_buildingN50Override=null;if(!SystemsWorkspaces.Contains(_systemsWorkspace,StringComparer.Ordinal))_systemsWorkspace="Assignments";var savedView=reader.ItemExists("StageGView")?reader.GetString("StageGView"):"Use";_view=IsValidView(savedView)?savedView:"Use";var savedPreview=reader.ItemExists("StageGPreviewView")?reader.GetString("StageGPreviewView"):"None";_previewView=IsValidPreviewView(savedPreview)?savedPreview:"None";_filterMode=reader.ItemExists("StageGFilterMode")?reader.GetString("StageGFilterMode"):"All";_filterScope=reader.ItemExists("StageGFilterScope")?reader.GetString("StageGFilterScope"):"Current View";_showAdvancedInputs=reader.ItemExists("StageGShowAdvancedInputs")&&reader.GetBoolean("StageGShowAdvancedInputs");EnsureDefaults();NormalizeActiveSets();return base.Read(reader);
    }
    private static string? NullIfEmpty(string? value)=>string.IsNullOrWhiteSpace(value)?null:value;
    public override void DrawViewportMeshes(IGH_PreviewArgs args){base.DrawViewportMeshes(args);if(args?.Display is null)return;foreach(var x in _previewItems)args.Display.DrawBrepShaded(x.Geometry,x.Material);}
    public override void DrawViewportWires(IGH_PreviewArgs args){base.DrawViewportWires(args);if(args?.Display is null)return;foreach(var x in _previewItems)args.Display.DrawBrepWires(x.Geometry,x.Selected?Color.OrangeRed:Color.FromArgb(65,65,65),x.Selected?3:1);DrawViewportLegend(args);}
    private IReadOnlyList<string> PreviewLegendValues=>string.Equals(_previewView,"None",StringComparison.OrdinalIgnoreCase)?Array.Empty<string>():_visible.Select(z=>ValueForView(z,_previewView)).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    private void BuildPreview(bool enabled,IReadOnlySet<string> selected)
    {
        _previewItems.Clear();_box=BoundingBox.Empty;if(!enabled||_model is null||!EawModelGeometryRegistry.TryGet(_model.ModelId,out var geo))return;
        foreach(var z in _visible){if(!geo.Zones.TryGetValue(z.ZoneId,out var brep))continue;var isSelected=selected.Contains(z.ZoneId);var value=ValueForView(z,_previewView);var color=isSelected?Color.OrangeRed:ColorFor(_previewView,value);var copy=brep.DuplicateBrep();_previewItems.Add((copy,new DisplayMaterial(color){Transparency=isSelected?0.15:0.55},isSelected));var b=copy.GetBoundingBox(true);if(!_box.IsValid)_box=b;else _box.Union(b);}
    }
    private void DrawViewportLegend(IGH_PreviewArgs args)
    {
        var legend=PreviewLegendValues;if(_previewItems.Count==0||legend.Count==0)return;var size=args.Viewport.Size;var boxWidth=250;var x0=Math.Max(18,size.Width-boxWidth-24);var y0=28;var rowH=21;var values=legend.Take(10).ToArray();var height=34+values.Length*rowH+(legend.Count>values.Length?18:0);args.Display.Draw2dRectangle(new Rectangle(x0,y0,boxWidth,height),Color.FromArgb(120,80,80,80),1,Color.FromArgb(225,250,250,250));args.Display.Draw2dText($"Zone Manager · {_previewView}",Color.FromArgb(25,25,25),new Point2d(x0+10,y0+21),false,12);for(var i=0;i<values.Length;i++){var y=y0+32+i*rowH;args.Display.Draw2dRectangle(new Rectangle(x0+10,y,13,13),Color.FromArgb(80,70,70,70),1,ColorFor(_previewView,values[i]));args.Display.Draw2dText(values[i],Color.FromArgb(35,35,35),new Point2d(x0+31,y+12),false,11);}if(legend.Count>values.Length)args.Display.Draw2dText($"+{legend.Count-values.Length} more",Color.FromArgb(70,70,70),new Point2d(x0+31,y0+34+values.Length*rowH+12),false,10);
    }
    private static Color ColorFor(string view,string text)
    {
        var token=(text??string.Empty).Trim().ToUpperInvariant();var v=(view??string.Empty).Trim().ToUpperInvariant();if(token.Contains("CONFLICT",StringComparison.Ordinal))return Color.Crimson;if(token.Contains("UNRESOLVED",StringComparison.Ordinal)||token=="UNASSIGNED")return Color.LightGray;
        if(v=="VENTILATION")return token switch{"NATURAL"=>Color.SeaGreen,"MECHANICAL_AIR_RENEWAL"=>Color.SteelBlue,"MECHANICAL_AIR_RENEWAL_NO_HR"=>Color.CadetBlue,"NOT INSTALLED" or "NOT_INSTALLED"=>Color.Gray,_=>StableColor(token)};
        if(v=="HEATING")return token switch{"DISTRICT_HEATING"=>Color.IndianRed,"DIRECT_ELECTRIC"=>Color.Goldenrod,"AIR_WATER_HEAT_PUMP"=>Color.MediumPurple,"GAS_CONDENSING_BOILER"=>Color.RosyBrown,"NOT INSTALLED" or "NOT_INSTALLED"=>Color.Gray,_=>StableColor(token)};
        if(v=="COOLING")return token switch{"AIR_COOLED_ROOM_COMPRESSION"=>Color.DeepSkyBlue,"WATER_COOLED_CENTRAL_COMPRESSION"=>Color.SteelBlue,"DISTRICT_COOLING"=>Color.SlateBlue,"NOT INSTALLED" or "NOT_INSTALLED"=>Color.Gray,_=>StableColor(token)};return StableColor(token);
    }
    private static Color StableColor(string text){var palette=new[]{Color.SteelBlue,Color.SeaGreen,Color.Goldenrod,Color.MediumPurple,Color.IndianRed,Color.CadetBlue,Color.OliveDrab,Color.SlateBlue,Color.DarkKhaki,Color.RosyBrown};unchecked{var h=17;foreach(var c in text??string.Empty)h=h*31+c;return palette[Math.Abs(h%palette.Length)];}}

    private sealed class ZoneManagerAttributes : GH_ComponentAttributes
    {
        private const int VisibleSetRowCount = 5;
        private const float LeftPaneWidth = 250f;
        // Repair11: the left editor reaches ~452 canvas units in Systems mode. Never shrink
        // the white panel below this safe envelope, otherwise controls render outside the panel
        // and become unreachable because mouse hit-testing is clipped to _panel.
        private const float MinPanelHeight = 560f;
        // Phase 7.23.11 Repair5: keep the zone table compact even on tall canvases.
        // Show at most ~16 rows and expose the rest through the dedicated scrollbar.
        private const int MaxVisibleZoneRowCount = 16;
        private int VisibleZoneRowCount => Math.Min(
            MaxVisibleZoneRowCount,
            Math.Max(3, (int)Math.Floor(Math.Max(66f, _panel.Bottom - (_panel.Y + 74) - 38f) / 22f)));

        private readonly ZoneManagerComponent _owner;
        private readonly List<(RectangleF Rect, string Name)> _setRows = new();
        private readonly List<(RectangleF Rect, RectangleF SetRect, string ZoneId)> _rows = new();
        private readonly List<(RectangleF Rect, string Key)> _functionalParameterRows = new();
        private readonly List<(RectangleF Rect, string Key)> _profileParameterRows = new();
        private readonly List<(RectangleF Rect, string Key)> _profileScheduleRows = new();
        private readonly List<(RectangleF Rect, string Section)> _profileSectionHeaders = new();
        private readonly HashSet<string> _profileExpandedSections = new(StringComparer.Ordinal) { "GENERAL & PROVENANCE", "INDOOR CLIMATE & COMFORT", "OCCUPANCY & CALENDAR" };
        private readonly List<(RectangleF Rect, string Provider, string Profile, string Scenario)> _buildingMixEditRows = new();
        private readonly List<(RectangleF Rect, string Provider, string Profile, string Scenario)> _buildingMixRemoveRows = new();

        private RectangleF _component;
        private RectangleF _panel;
        private RectangleF _tabFunctional;
        private RectangleF _tabSystems;
        private RectangleF _tabEmissions;
        private RectangleF _tabCircuits;
        private RectangleF _tabPlants;
        private RectangleF _tabGenerators;
        private RectangleF _serviceHeating;
        private RectangleF _serviceCooling;
        private RectangleF _serviceVentilation;
        private RectangleF _tabAirTreatment;
        private RectangleF _tabAdvanced;
        private RectangleF _layerEdit;
        private RectangleF _controlEdit;
        private RectangleF _templateInfo;
        private RectangleF _add;
        private RectangleF _rename;
        private RectangleF _delete;
        private RectangleF _deactivate;
        private RectangleF _workspaceAssignments;
        private RectangleF _workspaceProfiles;
        private RectangleF _workspaceBuildingMix;
        private readonly Dictionary<string,RectangleF> _systemsTabs = new(StringComparer.Ordinal);
        private readonly List<(RectangleF Rect,string Section)> _systemsSectionRows = new();
        private RectangleF _systemsTemplateEdit;
        private RectangleF _systemsTemplateDetails;
        private RectangleF _systemsAirtightnessEdit;
        private RectangleF _systemsControlEdit;
        // Repair2: Systems uses the same independent, clipped accordion interaction model as Profiles.
        // State is UI-only and keyed by workspace; no persisted numerical definition is changed.
        private readonly HashSet<string> _systemsExpandedSections = new(StringComparer.Ordinal);
        private readonly HashSet<string> _systemsInitializedWorkspaces = new(StringComparer.Ordinal);
        private readonly List<(RectangleF Rect, Action Execute)> _systemsActionRows = new();
        private readonly List<(RectangleF Rect, SystemDisplayRow Row)> _systemsDetailsRows = new();
        private bool _systemsShowAllParameters = false;
        private string _systemsSearchText = string.Empty;
        private RectangleF _systemsDetailMode;
        private RectangleF _systemsSearchButton;
        private RectangleF _systemsExpandAll;
        private RectangleF _systemsCollapseAll;
        private RectangleF _systemsResetAll;
        private RectangleF _systemsViewport;
        private RectangleF _systemsScrollTrack;
        private RectangleF _systemsScrollThumb;
        private float _systemsScrollOffset;
        private float _systemsContentHeight;
        private bool _draggingSystemsThumb;
        private float _systemsDragThumbOffset;

        private RectangleF _profileProvider;
        private RectangleF _profileProfile;
        private RectangleF _profileScenario;
        private RectangleF _profileSaveProject;
        private RectangleF _profileResetAll;
        private RectangleF _profileAssignVisible;
        private RectangleF _profileExpandAll;
        private RectangleF _profileCollapseAll;
        private RectangleF _profileViewport;
        private RectangleF _profileScrollTrack;
        private RectangleF _profileScrollThumb;
        private RectangleF _buildingMixAdd;
        private RectangleF _buildingMixTemplate;
        private RectangleF _buildingMixScenario;
        private RectangleF _all;
        private RectangleF _none;
        private RectangleF _invert;
        private RectangleF _viewButton;
        private RectangleF _filterButton;
        private RectangleF _scopeButton;
        private RectangleF _provider;
        private RectangleF _profile;
        private RectangleF _scenario;
        private RectangleF _resetProfileOverrides;
        private RectangleF _priority;
        private RectangleF _heating;
        private RectangleF _cooling;
        private RectangleF _ventilation;
        private RectangleF _dhw;
        private RectangleF _setViewport;
        private RectangleF _setScrollUp;
        private RectangleF _setScrollDown;
        private RectangleF _setScrollTrack;
        private RectangleF _setScrollThumb;
        private RectangleF _scrollUp;
        private RectangleF _scrollDown;
        private RectangleF _scrollTrack;
        private RectangleF _scrollThumb;
        private RectangleF _resizeHandle;

        private int _setScrollOffset;
        private string? _lastActiveSetName;
        private bool? _lastSetMode;
        private int _scrollOffset;
        private float _profileScrollOffset;
        private float _profileContentHeight;
        private bool _draggingSetThumb;
        private bool _draggingThumb;
        private bool _draggingProfileThumb;
        private float _dragThumbOffset;
        private float _profileDragThumbOffset;
        private bool _resizing;
        private float _panelWidth = 900;
        private string? _hoverZoneId;
        private System.Windows.Forms.Timer? _repeatTimer;
        private int _repeatDelta;
        private GH_Canvas? _hookedCanvas;

        public ZoneManagerAttributes(ZoneManagerComponent owner) : base(owner)
        {
            _owner = owner;
        }

        protected override void Layout()
        {
            base.Layout();
            _component = Bounds;
            _panel = new RectangleF(_component.Right + 18, _component.Top, Math.Max(900, _panelWidth), MinPanelHeight);
            _resizeHandle = new RectangleF(_panel.Right - 5, _panel.Y, 10, _panel.Height);
            Bounds = RectangleF.Union(_component, _panel);
        }

        protected override void Render(GH_Canvas canvas, Graphics g, GH_CanvasChannel channel)
        {
            HookWheel(canvas);
            UpdateAdaptivePanelHeight(canvas);
            RenderComponentBody(canvas, g, channel);
            if (channel != GH_CanvasChannel.Objects)
                return;

            using var bg = new SolidBrush(Color.FromArgb(250, 251, 252));
            using var border = new Pen(Color.FromArgb(145, 150, 155));
            using var text = new SolidBrush(Color.FromArgb(35, 40, 45));
            using var head = new Font("Segoe UI",9f*4f/3f,FontStyle.Bold,GraphicsUnit.Pixel);
            using var font = new Font("Segoe UI",7.5f*4f/3f,FontStyle.Regular,GraphicsUnit.Pixel);
            using var small = new Font("Segoe UI",7f*4f/3f,FontStyle.Regular,GraphicsUnit.Pixel);

            DrawPanelChrome(g, bg, border, text, head);
            DrawSetPane(g, text, small);
            DrawZonePane(g, text, font, small);
        }

        private void RenderComponentBody(GH_Canvas canvas, Graphics g, GH_CanvasChannel channel)
        {
            var fullBounds = Bounds;
            Bounds = _component;
            base.Render(canvas, g, channel);
            Bounds = fullBounds;
        }

        private void DrawPanelChrome(Graphics g, Brush bg, Pen border, Brush text, Font head)
        {
            g.FillRectangle(bg, _panel);
            g.DrawRectangle(border, _panel.X, _panel.Y, _panel.Width, _panel.Height);
            g.DrawString(
                $"Zone Manager — {_owner.VisibleRows.Count} visible · {_owner.FunctionalSetCount} functional · {_owner.SystemSetCount} system sets",
                head, text, _panel.X + 10, _panel.Y + 8);
            g.DrawLine(Pens.Silver, _panel.Right - 2, _panel.Y + 4, _panel.Right - 2, _panel.Bottom - 4);
            g.DrawLine(Pens.Gainsboro, _panel.X + LeftPaneWidth, _panel.Y + 30, _panel.X + LeftPaneWidth, _panel.Bottom - 8);
        }

        private void DrawSetPane(Graphics g, Brush text, Font small)
        {
            var left = _panel.X + 8;
            var paneWidth = LeftPaneWidth - 16;
            _tabFunctional = new RectangleF(left, _panel.Y + 30, 112, 18);
            _tabSystems = new RectangleF(left + 116, _panel.Y + 30, 112, 18);
            Tab(g, small, text, _tabFunctional, "Functional", !_owner.SystemMode);
            Tab(g, small, text, _tabSystems, "Systems", _owner.SystemMode);

            var commandY = _panel.Y + 52;
            if (_owner.SystemMode)
            {
                // Stage C: physical sections are edited in the right Systems workspace.
                _serviceHeating=_serviceCooling=_serviceVentilation=_tabEmissions=_tabCircuits=_tabPlants=_tabGenerators=_tabAirTreatment=_tabAdvanced=RectangleF.Empty;
                commandY=_panel.Y+52;
            }
            else
            {
                _serviceHeating=_serviceCooling=_serviceVentilation=_tabEmissions=_tabCircuits=_tabPlants=_tabGenerators=_tabAirTreatment=_tabAdvanced=RectangleF.Empty;
            }

            _add = new RectangleF(left, commandY, 62, 18);
            _rename = new RectangleF(left + 66, commandY, 78, 18);
            _delete = new RectangleF(left + 148, commandY, 80, 18);
            Button(g, small, text, _add, "+ Set");
            Button(g, small, text, _rename, "Rename");
            Button(g, small, text, _delete, "Delete");

            DrawSetRows(g, text, small, left);
            var deactivateY = _panel.Y + 201;
            _deactivate = new RectangleF(left, deactivateY, paneWidth, 18);
            Button(g, small, text, _deactivate, "Deactivate active set");

            if (_owner.SystemMode)
                RenderSystemBinding(g, small, text, left);
            else
                RenderFunctionalBinding(g, small, text, left);
        }

        private void DrawSetRows(Graphics g, Brush text, Font small, float left)
        {
            _setRows.Clear();
            var setItems = _owner.VisibleSetRows;
            var activeIndex = FindActiveSetIndex(setItems);
            var activeName = activeIndex >= 0 ? setItems[activeIndex].Name : null;
            var setMax = Math.Max(0, setItems.Count - VisibleSetRowCount);
            _setScrollOffset = Math.Clamp(_setScrollOffset, 0, setMax);
            if(_lastSetMode != _owner.SystemMode || !string.Equals(_lastActiveSetName,activeName,StringComparison.Ordinal))
                EnsureActiveSetVisible(activeIndex,setMax);
            _lastSetMode = _owner.SystemMode;
            _lastActiveSetName = activeName;

            var setTop = _panel.Y + 74;
            var setHeight = 105f;
            _setViewport = new RectangleF(left, setTop, LeftPaneWidth - 16, setHeight);
            var fullWidth = LeftPaneWidth - 16;
            var setRowWidth = setMax > 0 ? fullWidth - 16 : fullWidth;
            var y = setTop;
            foreach (var item in setItems.Skip(_setScrollOffset).Take(VisibleSetRowCount))
            {
                DrawSetRow(g, text, small, item, left, y, setRowWidth, setMax > 0);
                y += 21;
            }

            DrawSetScrollbar(g, text, small, left, setItems.Count, setMax);
        }

        private static int FindActiveSetIndex(IReadOnlyList<(string Name, int Count, bool Active, bool Locked)> items)
        {
            for (var i = 0; i < items.Count; i++)
                if (items[i].Active)
                    return i;
            return -1;
        }

        private void EnsureActiveSetVisible(int activeIndex, int setMax)
        {
            if (activeIndex < 0)
                return;
            if (activeIndex < _setScrollOffset)
                _setScrollOffset = activeIndex;
            else if (activeIndex >= _setScrollOffset + VisibleSetRowCount)
                _setScrollOffset = Math.Min(setMax, activeIndex - VisibleSetRowCount + 1);
        }

        private void DrawSetRow(
            Graphics g,
            Brush text,
            Font small,
            (string Name, int Count, bool Active, bool Locked) item,
            float left,
            float y,
            float width,
            bool compact)
        {
            var rect = new RectangleF(left, y, width, 20);
            _setRows.Add((rect, item.Name));
            if (item.Active)
            {
                using var active = new SolidBrush(Color.FromArgb(222, 235, 246));
                g.FillRectangle(active, rect);
            }
            g.DrawRectangle(Pens.Gainsboro, rect.X, rect.Y, rect.Width, rect.Height);
            var lockMarker = item.Locked ? "🔒 " : string.Empty;
            var marker = item.Active ? "●" : "○";
            g.DrawString($"{marker} {lockMarker}{Trim(item.Name, compact ? 12 : 15)}", small, text, rect.X + 4, rect.Y + 3);
            g.DrawString(item.Count.ToString(), small, text, rect.Right - 22, rect.Y + 3);
        }

        private void DrawSetScrollbar(Graphics g, Brush text, Font small, float left, int itemCount, int setMax)
        {
            _setScrollUp = RectangleF.Empty;
            _setScrollDown = RectangleF.Empty;
            _setScrollTrack = RectangleF.Empty;
            _setScrollThumb = RectangleF.Empty;
            if (setMax <= 0)
                return;

            var x = left + LeftPaneWidth - 29;
            var top = _owner.SystemMode ? _panel.Y + 120 : _panel.Y + 74;
            var bottom = top + 105;
            _setScrollUp = new RectangleF(x, top, 13, 18);
            _setScrollDown = new RectangleF(x, bottom - 18, 13, 18);
            _setScrollTrack = new RectangleF(x, _setScrollUp.Bottom + 2, 13, _setScrollDown.Top - _setScrollUp.Bottom - 4);
            DrawScrollbarShell(g, text, small, _setScrollUp, _setScrollDown, _setScrollTrack);

            var thumbHeight = Math.Max(20, _setScrollTrack.Height * VisibleSetRowCount / Math.Max(VisibleSetRowCount, itemCount));
            var thumbY = _setScrollTrack.Y + (_setScrollTrack.Height - thumbHeight) * _setScrollOffset / setMax;
            _setScrollThumb = new RectangleF(_setScrollTrack.X + 1, thumbY, _setScrollTrack.Width - 2, thumbHeight);
            g.FillRectangle(Brushes.Silver, _setScrollThumb);
        }

        private void DrawZonePane(Graphics g, Brush text, Font font, Font small)
        {
            var split = _panel.X + LeftPaneWidth;
            var rightX = split + 8;
            var available = Math.Max(360, _panel.Right - rightX - 24);

            if (!_owner.SystemMode)
            {
                _systemsTabs.Clear();_systemsSectionRows.Clear();_systemsActionRows.Clear();
                _systemsTemplateEdit=_systemsTemplateDetails=_systemsAirtightnessEdit=_systemsControlEdit=RectangleF.Empty;
                _systemsExpandAll=_systemsCollapseAll=_systemsViewport=_systemsScrollTrack=_systemsScrollThumb=RectangleF.Empty;
                DrawFunctionalWorkspaceTabs(g, text, font, rightX, available);
                if (_owner.FunctionalWorkspace == "Profiles")
                {
                    DrawProfileWorkspace(g, text, font, small, rightX, available);
                    return;
                }
                if (_owner.FunctionalWorkspace == "Building Mix")
                {
                    DrawBuildingMixWorkspace(g, text, font, small, rightX, available);
                    return;
                }
            }
            else
            {
                _workspaceAssignments=_workspaceProfiles=_workspaceBuildingMix=RectangleF.Empty;
                _profileViewport=_profileScrollTrack=_profileScrollThumb=RectangleF.Empty;
                _profileSectionHeaders.Clear();_profileParameterRows.Clear();_profileScheduleRows.Clear();
                DrawSystemsWorkspaceTabs(g, text, font, rightX, available);
                if (_owner.SystemsWorkspace != "Assignments")
                {
                    ClearNonAssignmentHitTargets();
                    DrawSystemsServiceWorkspace(g, text, font, small, rightX, available);
                    return;
                }
            }

            if(_owner.SystemMode){_systemsSectionRows.Clear();_systemsTemplateEdit=_systemsAirtightnessEdit=_systemsControlEdit=RectangleF.Empty;}
            var toolbarY = _panel.Y + 56;
            DrawZoneToolbar(g, text, font, rightX, available, toolbarY);

            var charPad = g.MeasureString("M", font).Width;
            float Desired(string header, IEnumerable<string> values, float min, float cap)
            {
                var content = values.DefaultIfEmpty(string.Empty).Max(v => g.MeasureString(v ?? string.Empty, font).Width);
                var h = g.MeasureString(header, small).Width;
                return Math.Min(cap, Math.Max(min, Math.Max(content, h) + charPad + 10));
            }

            var zoneWidth = Desired("Zone", _owner.VisibleRows.Select(x => x.Name), 150, 360);
            var levelWidth = Desired("L", _owner.VisibleRows.Select(x => x.StoreyIndex.ToString()), 28, 48);
            var setHeader = _owner.SystemMode ? "System Sets" : "Set";
            var setWidth = Desired(setHeader, _owner.VisibleRows.Select(_owner.RowSet), 84, 260);
            var valueWidth = Desired(_owner.ViewName, _owner.VisibleRows.Select(_owner.RowValue), 120, 360);

            var required = zoneWidth + levelWidth + setWidth + valueWidth;
            if (required > available)
            {
                var over = required - available;
                var reduceZone = Math.Min(over * 0.45f, Math.Max(0, zoneWidth - 150)); zoneWidth -= reduceZone; over -= reduceZone;
                var reduceValue = Math.Min(over * 0.65f, Math.Max(0, valueWidth - 120)); valueWidth -= reduceValue; over -= reduceValue;
                var reduceSet = Math.Min(over, Math.Max(0, setWidth - 84)); setWidth -= reduceSet;
            }
            var tableRight = Math.Min(_panel.Right - 24, rightX + zoneWidth + levelWidth + setWidth + valueWidth);
            var valueX = rightX + zoneWidth + levelWidth + setWidth;
            var headerY = toolbarY + 26;
            var rowY = toolbarY + 42;
            DrawZoneHeaders(g, text, small, rightX, zoneWidth, levelWidth, valueX, headerY);
            DrawZoneRows(g, text, font, rightX, tableRight, zoneWidth, levelWidth, setWidth, valueX, rowY);
            DrawZoneScrollbar(g, text, small, rightX, rowY);
            DrawZoneTooltip(g, text, small, zoneWidth, levelWidth);
        }

        private void DrawSystemsWorkspaceTabs(Graphics g, Brush text, Font font, float x, float width)
        {
            _systemsTabs.Clear();
            var labels = ZoneManagerComponent.SystemsWorkspaces;
            var widths = new[] { 89f, 76f, 65f, 65f, 53f, 81f, 68f, 80f };
            var total = widths.Sum() + 5f * (labels.Length-1);
            var scale = Math.Min(1f, Math.Max(0.65f, (width-4f)/total));
            var left=x;
            for(var i=0;i<labels.Length;i++)
            {
                var w=widths[i]*scale;
                var rect = new RectangleF(left,_panel.Y+32,w,20);
                _systemsTabs[labels[i]]=rect;
                Tab(g,font,text,rect,labels[i],_owner.SystemsWorkspace==labels[i]);
                left+=w+5f*scale;
            }
        }

        // A single interaction contract serves Profiles and Systems: headers only toggle,
        // buttons only edit, scrolling uses a clipped viewport, and hit targets are clipped too.
        private static void ToggleAccordionSection(HashSet<string> expanded, string key, GH_Canvas canvas)
        {
            if (!expanded.Add(key)) expanded.Remove(key);
            canvas.Refresh();
        }

        private static string SystemsSectionKey(string workspace, string section) => workspace + "|" + section;

        private (string Name, string Description, bool Editable)[] SystemsSections(string workspace)
        {
            var active = _owner.ActiveSystemBinding();
            var composition = _owner.ActivePhysicalComposition();
            var vent = _owner.ActiveVentilationConfiguration();
            var state = _owner.ActiveSystemState();
            string En2Summary(string mode) => mode=="OFF"
                ? "OFF · standard H505x and physical Calculate paths unchanged"
                : $"{mode} · separate source-backed normative research contract";
            if(_owner.CanonicalZoneService(workspace)){var zoneSections=workspace is "Heating" or "Cooling"?new[]{("Zone emitters","Zone equipment and capacity",true),("Zone services","Resolved zone ownership and Functional profile",true)}:new[]{("Zone services","Resolved zone ownership and Functional profile",true)};return _owner._plan?.EquipmentAdmissionSnapshot is {HasDraft:true} scope?new[]{("Calculation scope",scope.Status,true)}.Concat(zoneSections).ToArray():zoneSections;}
            var sections = workspace switch
            {
                "Building" => new[]
                {
                    ("Production Generation", "Create and edit the installed physical plant", true),
                    ("Production Distribution", "Inspect and edit admitted building circuit properties", true),
                    ("Production Storage", "Inspect and edit admitted cylinder properties", true),
                    ("Production AHU", "Edit building air handling equipment", true),
                    ("Production Renewables", "Inspect existing renewable declarations; migration pending", true),
                    ("Monthly Equipment", "Legacy typed import / export compatibility", true),
                    ("Generation", "One building-wide generator registry; select plant group, edit each physical generator exactly once", true),
                    ("Distribution", "One shared circuit registry; supply/return temperatures owned by circuits", true),
                    ("Storage", "One building-wide physical storage registry; charge and discharge links retained", true),
                    ("AHU Equipment & Control", "Building-owned AHU, air-network and CO2 inventory; recovery drainage and predictive frost", true)
                },
                "Heating" => new[]
                {
                    ("Emission", composition?.Emission ?? "Resolved from selected system", true),
                    ("Zone emitters", "Zone equipment and capacity", true),
                    ("Zone rated capacity", "One local emitter ceiling per zone · ordinary hourly only", true),
                    ("Design capacity consistency", "Existing typed generator vs sum of declared zone ratings", true),
                    ("EN 15316-2", En2Summary(state?.HeatingEn2.Mode??"OFF"), true),
                    ("Annex C.4", "Physical emitter power and hydraulic branches · requires explicit admission", true),
                    ("Distribution", composition?.Distribution ?? "Resolved from selected system", true),
                    ("Generation", composition?.Generator ?? "Heat source selected by system equipment", true),
                    ("Storage", "Storage selection and hourly physical tank, when installed", true),
                    ("Devices & H505x", "Verified device IDs, pump network and national reporting", true)
                },
                "Cooling" => new[]
                {
                    ("Zone terminals", "Existing H5058 static terminal · common System Set scope", true),
                    ("Emission", composition?.Emission ?? "Resolved from selected system", true),
                    ("Zone emitters", "Zone equipment and capacity", true),
                    ("Zone rated capacity", "One local emitter ceiling per zone · ordinary hourly only", true),
                    ("Design capacity consistency", "Existing typed generator vs sum of declared zone ratings", true),
                    ("EN 15316-2", En2Summary(state?.CoolingEn2.Mode??"OFF"), true),
                    ("Distribution", composition?.Distribution ?? "Resolved from selected system", true),
                    ("Generation", composition?.Generator ?? "Cooling source selected by system equipment", true),
                    ("Storage", "Storage parameters only within supported H5058 scope", true)
                },
                "Ventilation" => new[]
                {
                    ("System", vent is null ? "No active system" : PhysicalSystemUiCatalog.Human(vent.Value.Preset), true),
                    ("Zone terminals", "Conservative allocation of common typed design airflow · ordinary hourly", true),
                    ("Airflow & Infiltration", vent is null ? "—" : $"{vent.Value.AirflowMode}; coverage {vent.Value.Coverage*100:0.#}% · n50 {_owner.BuildingN50Override?.ToString("0.##") ?? "1.0 default"}", true),
                    ("Heat Recovery", vent is null ? "—" : $"{vent.Value.HrMode}; etaT {vent.Value.EtaT?.ToString("0.##") ?? "auto"}; etaX {vent.Value.EtaX?.ToString("0.##") ?? "auto"}", true),
                    ("Fans", vent is null ? "—" : vent.Value.FanMode, true),
                    ("Night Ventilation / Summer Bypass", vent is null ? "—" : $"Bypass {vent.Value.Bypass?.ToString() ?? "auto"}; night airflow profile-owned", true),
                    ("Air Treatment", vent is null ? "—" : vent.Value.Treatment, true),
                    ("Advanced", vent is null ? "—" : $"GHE H {vent.Value.GheHeating:0.##}, C {vent.Value.GheCooling:0.##}", true)
                },
                "DHW" => new[]
                {
                    ("Emission", "Water delivery, fixtures and accounting · H5056 Tables 4–17", true),
                    ("Distribution", "Pipe topology, lengths, insulation and circulation · H5056", true),
                    ("Generation", "Shared heating generator or independently sourced DHW", true),
                    ("Storage", "Storage technology, volume, location and losses", true)
                },
                "Lighting" => new[]
                {
                    ("Equipment", _owner.ActiveLightingConfiguration() is { } e ? $"{e.Luminaire} / {e.Lamp}; {e.Power?.ToString("0.#") ?? "normative"} W/m²" : "Provider-owned", true),
                    ("Control", _owner.ActiveLightingConfiguration() is { } c ? $"{c.Occupancy}; {c.Constant}" : "Provider-owned", true),
                    ("Energy & Method", _owner.ActiveLightingConfiguration() is { } m ? $"{m.Method}; emergency {m.Emergency}" : "Provider-owned", true)
                },
                _ => Array.Empty<(string, string, bool)>()
            };
            // Calculation scope is only the R7F3 draft admission action.
            // The hourly HVAC mode selector no longer exists.
            var draft = _owner._plan?.EquipmentAdmissionSnapshot;
            return draft is {HasDraft:true}
                ? new[]{("Calculation scope",draft.Status,true)}.Concat(sections).ToArray()
                : sections;
        }

        // Repair11: shared physical-system table, one normalized parameter per row.
        // Effect/value/formula are sourced from the resolved numerical payload when available.
        // OIB comparison, reference equipment and verbose diagnostics are deliberately excluded.
        private sealed record SystemDisplayRow(
            string Key,string Parameter,string Effective,string Effect,string Value,
            string Calculation,string Origin,string Source,bool Editable,Action Execute,PropertyValue? Property=null);

        private readonly HashSet<string> _expandedEn2SourceFields=new(StringComparer.Ordinal);
        private readonly HashSet<string> _collapsedGenerators=new(StringComparer.Ordinal);
        private readonly HashSet<string> _collapsedStorage=new(StringComparer.Ordinal);
        private readonly HashSet<string> _expandedMultiEmitter=new(StringComparer.Ordinal);
        private readonly HashSet<string> _scopeShownWorkspaces=new(StringComparer.Ordinal);
        // Presentation only; retain the existing authoring callbacks and source contracts.
        private List<SystemDisplayRow> CompactEquipmentRows(string workspace,string section)
        {
            if(section=="Zone emitters")return _owner.EmitterRows(workspace).Where(z=>string.IsNullOrWhiteSpace(_systemsSearchText)||z.ZoneName.Contains(_systemsSearchText,StringComparison.OrdinalIgnoreCase)||z.Emitter.Contains(_systemsSearchText,StringComparison.OrdinalIgnoreCase)).Select(z=>new SystemDisplayRow(EquipmentActionKeys.ZoneEmitterPrefix+z.ZoneId,z.ZoneName,z.Emitter,"",z.Capacity,z.SpecificCapacity,z.CanEditEmitter?"LOCAL":"SHARED",z.ZoneId,z.CanEditCapacity,()=>OpenCapacity(workspace,z.ZoneId))).ToList();
            var rows=SystemsSectionActions(workspace,section);
            if(!string.IsNullOrWhiteSpace(_systemsSearchText))
            {
                var q=_systemsSearchText;
                if(!section.Contains(q,StringComparison.OrdinalIgnoreCase)&&!rows.Any(row=>new[]{row.Parameter,row.Effective,row.Effect,row.Value,row.Calculation,row.Source}.Any(part=>part.Contains(q,StringComparison.OrdinalIgnoreCase))))return new();
            }
            if(section=="Calculation scope")return rows; // Preserve real calculation holds.
            if(workspace=="Building" && section.StartsWith("Production ",StringComparison.Ordinal))
            {
                var name=section["Production ".Length..];var first=rows.FirstOrDefault();
                return first is null?new():new(){first with{Parameter="Manage "+FriendlySystemSection(workspace,section).ToLowerInvariant()+"…",Effective=EquipmentUiPresentation.EquipmentSummary(first.Effective),Execute=()=>OpenBuilding(name)}};
            }
            if((workspace is "Heating" or "Cooling" or "DHW") && (section is "Generation" or "Distribution" or "Storage"))
            {
                var summary=EquipmentUiPresentation.Summary(rows.Select(r=>(r.Key,r.Effective,r.Origin)));
                return new(){new SystemDisplayRow(EquipmentActionKeys.EquipmentSectionPrefix+section,"Manage "+section.ToLowerInvariant()+"…",summary,"Building-owned equipment",summary,"Edit in the building-level equipment editor.","UI_ACTION","Building / "+section,_owner.CanInspectBuildingEquipment,()=>OpenBuilding(section))};
            }
            if(rows.Count==0)return new();
            var label=section=="Emission"?"Edit "+(workspace=="DHW"?"water outlets":"emitter")+"…":"Open "+FriendlySystemSection(workspace,section).ToLowerInvariant()+"…";
            var value=EquipmentUiPresentation.Summary(rows.Select(r=>(r.Key,r.Effective,r.Origin)));
            return new(){new SystemDisplayRow(EquipmentActionKeys.EquipmentSectionPrefix+section,label,value,"System properties",value,"Open the dedicated editor; existing applicability and source rules are retained.","UI_ACTION",workspace,true,()=>OpenSection(workspace,section))};
        }

        private void OpenCapacity(string service,string zone)
        {
            var row=_owner.EmitterRows(service,zone).SingleOrDefault();if(row?.CanEditCapacity!=true)return;
            try{
                var raw=Prompt(row.ZoneName+" — "+service+" rated capacity","W · blank = unlimited; 0 = zero available hourly power; Inherit = System Set default. Monthly calculation is unchanged.",row.Capacity=="Unlimited"||row.Capacity=="—"?"":row.Capacity);
                if(raw is null)return;raw=raw.Trim();
                if(raw.Equals("Inherit",StringComparison.OrdinalIgnoreCase))_owner.SetZoneCapacityOverride(zone,service,"Inherit",null);
                else if(raw.Length==0)_owner.SetZoneCapacityOverride(zone,service,"Unlimited",null);
                else if(TemperatureCurveAuthoring.TryNumber(raw,out var watts))_owner.SetZoneCapacityOverride(zone,service,"Rated",watts);
                else throw new ArgumentException("Enter a nonnegative capacity in W, leave blank or type Inherit.");
            }catch(Exception ex){MessageBox.Show(ex.Message,"Rated capacity",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        private void OpenEmitter(string workspace,string zone)
        {
            var row=_owner.EmitterRows(workspace).SingleOrDefault(x=>x.ZoneId==zone);
            if(row?.CanEditEmitter!=true){MessageBox.Show("The current emitter belongs to a shared or external equipment source. Independent zone emitter properties are not admitted yet; no other zone was changed.","Zone emitter",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
            if(_owner.CanonicalZoneService(workspace)){
                var emission=ZoneServiceAuthoring.Emission(_owner.BuildingEquipmentPlan(),zone);
                if(emission is null){MessageBox.Show("No independently editable normative emission properties are admitted for this zone.");return;}
                using var dialog=new Form{Text=row.ZoneName+" — "+row.Emitter,Width=510,Height=245,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
                var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(12)};
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var control=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
                var accounting=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
                foreach(var c in Enum.GetValues<H5056RoomControlType>().Where(x=>x==emission.RoomControlType||emission.RoomControlType!=H5056RoomControlType.NotApplicable&&x!=H5056RoomControlType.NotApplicable))control.Items.Add(c);
                foreach(var a in Enum.GetValues<H5056HeatingCostAccountingType>().Where(x=>x==emission.HeatingCostAccountingType||emission.HeatingCostAccountingType!=H5056HeatingCostAccountingType.NotApplicable&&x!=H5056HeatingCostAccountingType.NotApplicable))accounting.Items.Add(a);
                control.SelectedItem=emission.RoomControlType;accounting.SelectedItem=emission.HeatingCostAccountingType;
                table.Controls.Add(new Label{Text="Room controller",AutoSize=true},0,0);table.Controls.Add(control,1,0);table.Controls.Add(new Label{Text="Heat cost accounting",AutoSize=true},0,1);table.Controls.Add(accounting,1,1);
                var note=new Label{Text="Emitter class and circuit remain as declared. Changes affect this zone only.",Dock=DockStyle.Fill,AutoSize=true};table.Controls.Add(note,0,2);table.SetColumnSpan(note,2);
                var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8)};var ok=new Button{Text="OK",AutoSize=true};var cancel=new Button{Text="Cancel",AutoSize=true,DialogResult=DialogResult.Cancel};buttons.Controls.AddRange(new Control[]{ok,cancel});dialog.CancelButton=cancel;dialog.Controls.Add(table);dialog.Controls.Add(buttons);
                ok.Click+=(_,_)=>{try{_owner.SaveZoneEmission(zone,(H5056RoomControlType)control.SelectedItem!,(H5056HeatingCostAccountingType)accounting.SelectedItem!);dialog.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Emitter properties");}};
                dialog.ShowDialog();return;
            }
            if(workspace=="Heating"&&_owner.ReadHeatingTemplate(zone) is {} template)
            {
                using var dialog=new Form{Text=row.ZoneName+" — Heating emitter",Width=570,Height=310,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
                var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(12)};
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var type=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DisplayMember="Label",ValueMember="Id"};
                var control=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DisplayMember="Label",ValueMember="Id"};
                var accounting=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
                var emissionOptions=PhysicalSystemUiCatalog.EmissionOptions("Heating",template.Preset).Where(x=>x.Enabled).ToArray();type.Items.AddRange(emissionOptions.Cast<object>().ToArray());type.SelectedItem=emissionOptions.Single(x=>x.Id==template.Emission);
                void SetControls(string? desired){var emission=(type.SelectedItem as PhysicalSystemUiCatalog.Option)?.Id;var choices=PhysicalSystemUiCatalog.ControlOptions("Heating",template.Preset,emission=="TEMPLATE"?null:emission).Where(x=>x.Enabled).ToArray();control.Items.Clear();control.Items.AddRange(choices.Cast<object>().ToArray());control.SelectedItem=choices.FirstOrDefault(x=>x.Id==desired)??choices.First();}
                SetControls(template.Controller);type.SelectedIndexChanged+=(_,_)=>SetControls((control.SelectedItem as PhysicalSystemUiCatalog.Option)?.Id);
                accounting.Items.Add("TEMPLATE");foreach(var a in Enum.GetNames<H5056HeatingCostAccountingType>().Where(a=>a!=nameof(H5056HeatingCostAccountingType.NotApplicable)))accounting.Items.Add(a);accounting.SelectedItem=template.Accounting;
                table.Controls.Add(new Label{Text="Emitter type",AutoSize=true},0,0);table.Controls.Add(type,1,0);
                table.Controls.Add(new Label{Text="Normative room control",AutoSize=true},0,1);table.Controls.Add(control,1,1);
                table.Controls.Add(new Label{Text="Heat cost accounting",AutoSize=true},0,2);table.Controls.Add(accounting,1,2);
                var note=new Label{Text="Only this independent emitter is edited. Rated capacity remains in the zone table. Radiator subtype and convection are not yet bound to accepted Calculate.",AutoSize=true,Dock=DockStyle.Fill};table.Controls.Add(note,0,3);table.SetColumnSpan(note,2);
                var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8)};
                var ok=new Button{Text="OK",AutoSize=true};var cancel=new Button{Text="Cancel",AutoSize=true,DialogResult=DialogResult.Cancel};bar.Controls.AddRange(new Control[]{ok,cancel});dialog.Controls.Add(table);dialog.Controls.Add(bar);dialog.CancelButton=cancel;
                ok.Click+=(_,_)=>{try{_owner.SaveHeatingTemplate(zone,((PhysicalSystemUiCatalog.Option)type.SelectedItem!).Id,((PhysicalSystemUiCatalog.Option)control.SelectedItem!).Id,(string)accounting.SelectedItem!);dialog.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Emitter properties");}};
                dialog.ShowDialog();return;
            }
            var owner=_owner.ResolvedSystemState(zone,workspace)!;var original=_owner._activeSystemSetName;
            try{_owner._activeSystemSetName=owner.Name;OpenPropertyWindow(row.ZoneName+" — "+row.Emitter,new[]{(workspace,"Emission"),(workspace,"EN 15316-2"),(workspace,"Annex C.4")},false,false,true);}
            finally{_owner._activeSystemSetName=original;}
        }
        private void OpenSection(string workspace,string section)
        {
            var sections=new List<string>{section};
            if(section=="Emission" && (workspace is "Heating" or "Cooling"))
            {
                sections.Add("Zone rated capacity");sections.Add("EN 15316-2");
                if(workspace=="Heating")sections.Add("Annex C.4");
                if(workspace=="Cooling")sections.Add("Zone terminals");
            }
            OpenPropertyWindow(workspace+" — "+FriendlySystemSection(workspace,section),sections.Select(x=>(workspace,x)),false);
        }

        private void OpenBuilding(string section)
        {
            try
            {
                if(section=="AHU"){AhuWorkspaceDialog.Show(_owner);return;}
                if(section=="Cooling"){while(BuildingServicesDialog.ShowCooling(_owner.BuildingCoolingDraft(),_owner.BuildingEquipmentPlan(),_owner.SaveBuildingCooling)){}return;}
                var plan=_owner.BuildingEquipmentPlan();
                Action resolved=()=>EquipmentDialog.Show(section,_owner.BuildingEquipmentProperties(section),_owner.BuildingEquipmentCurves(section),k=>_owner.CanEditEquipmentProperty(section,k),edits=>_owner.BatchEffectiveEquipmentValues(section,edits),()=>_owner.BuildingEquipmentProperties(section),sharedHeatingInstallation:SharedHeatingInstallationAction(section));
                Action? source=(section is "Generation" or "Distribution" or "Storage")&&_owner._systemSets.Count==1?()=>{
                    var original=_owner._activeSystemSetName;try{_owner._activeSystemSetName=_owner._systemSets.Single(x=>x.IsDefault).Name;OpenPropertyWindow("Building / "+section+" — Physical properties",new[]{("Heating",section),("Cooling",section),("DHW",section)},false,true);}finally{_owner._activeSystemSetName=original;}
                }:null;
                var capacity=section=="Generation"?new[]{"Heating","Cooling"}.SelectMany(service=>_owner.SystemParameters(service,"Design capacity consistency").Select(row=>service+": "+row.Effective)).ToArray():Array.Empty<string>();
                Action? district=(section=="Distribution"||section=="Generation")&&_owner.CanSaveBuildingEquipment&&(DistrictBoundaryAuthoring.Owner(plan) is not null||!string.IsNullOrWhiteSpace(_owner._ordinaryDistrictEvidenceJson))
                    ?()=>DistrictBoundaryDialog.Show(_owner.BuildingEquipmentPlan(),_owner.ReadOrdinaryDistrictDraft,_owner.SaveOrdinaryDistrictEvidence):null;
                BuildingEquipmentDialog.Show(plan,_owner.InstalledMonthlyEquipmentEditSeed(),section,_owner.CanSaveBuildingEquipment,_owner.CanCreateBuildingEquipment,_owner.SaveBuildingEquipment,resolved,source,capacity,()=>_owner.BuildingEquipmentPlan(),()=>_owner.InstalledMonthlyEquipmentEditSeed(),()=>_owner.CanSaveBuildingEquipment,()=>_owner.CanCreateBuildingEquipment,district,section=="Generation"?()=>OpenBuilding("Cooling"):null);
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"Building equipment",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }

        private bool HasEffectiveEquipmentEditor(string section,string key)
        {
            // Only remove a source control when the existing building editor can actually edit it.
            try{return _owner.CanEditEquipmentProperty(section,key);}catch(InvalidOperationException){return false;}
        }

        private void OpenPropertyWindow(string title,IEnumerable<(string Workspace,string Section)> sections,bool technical,bool buildingSource=false,bool zoneEmitterOnly=false)
        {
            using var form=new Form{Text="Zone Manager — "+title,Width=990,Height=690,MinimumSize=new Size(650,430),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
            var tabs=new TabControl{Dock=DockStyle.Fill};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8)};
            var edit=new Button{Text="Edit selected…",AutoSize=true};var info=new Button{Text="Details…",AutoSize=true};
            var apply=new Button{Text="Apply",AutoSize=true};var ok=new Button{Text="OK",AutoSize=true};var close=new Button{Text="Cancel",AutoSize=true};
            bar.Controls.AddRange(new Control[]{edit,info,apply,ok,close});form.CancelButton=close;
            var all=new CheckBox{Text="Show technical / inactive properties",AutoSize=true,Checked=technical};bar.Controls.Add(all);
            var status=new Label{Dock=DockStyle.Top,Height=68,Padding=new Padding(8)};
            var groups=sections.Distinct().ToArray();
            (string Workspace,SystemDisplayRow Row)? selected=null;
            EquipmentEditTransaction<ManagedSystemSetState>? draft=null;
            var edited=new HashSet<string>(StringComparer.Ordinal);bool acceptedClose=false;
            void Begin(){draft=_owner.ActiveSystemState() is {} a?_owner.BeginEquipmentDraft(a):null;edited.Clear();}
            void Update()
            {
                selected=tabs.SelectedTab?.Controls.OfType<DataGridView>().FirstOrDefault()?.CurrentRow?.Tag is ValueTuple<string,SystemDisplayRow> data?(data.Item1,data.Item2):null;
                edit.Enabled=selected?.Row.Editable==true;info.Enabled=selected.HasValue;apply.Enabled=draft?.HasChanges==true;
                status.Text="System Set: "+(draft?.Original.Name??"No selection")+". Supported properties are staged until Apply/OK. Other actions are marked Immediate and require a clean draft. Effective values remain the last solved values until Apply."+(apply.Enabled?"  Unapplied changes.":"");
            }
            void Populate()
            {
                var previous=tabs.SelectedTab?.Text;var key=selected?.Row.Key;
                while(tabs.TabPages.Count>0){var old=tabs.TabPages[0];tabs.TabPages.RemoveAt(0);old.Dispose();}
                foreach(var (w,section) in groups)
                {
                    List<SystemDisplayRow> data=new();
                    void Read(){data=SystemsSectionActions(w,section,true);if(buildingSource)data=data.Where(row=>!row.Key.StartsWith(EquipmentActionKeys.BuildingPropertyLinkPrefix,StringComparison.Ordinal)&&!HasEffectiveEquipmentEditor(section,row.Key)).ToList();}
                    if(draft is null)Read();else _owner.InEquipmentDraft(draft.Working,Read);
                    if(zoneEmitterOnly)data=data.Where(row=>EquipmentEditor.ZoneEmitterProperty(w,row.Key,all.Checked)).ToList();
                    if(!all.Checked)data=data.Where(row=>EquipmentUiPresentation.ShowProperty(row.Key,row.Origin,row.Effective,row.Editable)||edited.Contains(row.Key)).ToList();
                    if(data.Count==0)continue;
                    var tab=new TabPage((buildingSource?w+" — ":"")+FriendlySystemSection(w,section));
                    var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false};
                    grid.Columns.Add("name","Property");grid.Columns.Add("value","Value / last resolved");grid.Columns.Add("status","Editing");grid.Columns[2].FillWeight=45;
                    foreach(var row in data){
                        var pending=edited.Contains(row.Key);var value=row.Property?.Effective??row.Effective;
                        if(pending&&draft is not null){var prop=typeof(ManagedSystemSetState).GetProperty(row.Key);if(prop is not null)value="Draft: "+(Convert.ToString(prop.GetValue(draft.Working),System.Globalization.CultureInfo.CurrentCulture)??"Auto");else value="Draft changed · apply to resolve";}
                        var i=grid.Rows.Add(EquipmentUiPresentation.PropertyName(row.Parameter),value,row.Editable?(pending?"Pending":draft is not null&&DraftEquipmentProperty(row.Key)?"Draft":"Immediate"):SystemValueStatus(row));grid.Rows[i].Tag=(w,row);
                        if(row.Key==key)grid.CurrentCell=grid.Rows[i].Cells[0];
                    }
                    grid.SelectionChanged+=(_,_)=>Update();grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0&&edit.Enabled)edit.PerformClick();};tab.Controls.Add(grid);tabs.TabPages.Add(tab);
                }
                if(tabs.TabPages.Count==0){var tab=new TabPage("Properties");tab.Controls.Add(new Label{Dock=DockStyle.Fill,Padding=new Padding(15),Text="No applicable properties for the current system selection. Technical details remain accessible."});tabs.TabPages.Add(tab);}
                foreach(TabPage page in tabs.TabPages)if(page.Text==previous){tabs.SelectedTab=page;break;}
                Update();
            }
            bool Apply(){try{if(draft?.HasChanges==true)_owner.PublishEquipmentDraft(draft);Begin();Populate();return true;}catch(Exception ex){MessageBox.Show(form,ex.Message,"Changes not applied");return false;}}
            bool Discard(){return draft?.HasChanges!=true||MessageBox.Show(form,"Discard unapplied equipment changes?","Equipment properties",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes;}
            edit.Click+=(_,_)=>{
                if(selected is not {} choice||!choice.Row.Editable)return;
                try{
                    if(_owner.SystemsWorkspace!=choice.Workspace)_owner.SetSystemsWorkspace(choice.Workspace);
                    if(draft is not null&&DraftEquipmentProperty(choice.Row.Key)){
                        var before=draft.WorkingFingerprint;
                        draft.Edit(candidate=>_owner.InEquipmentDraft(candidate,()=>EquipmentModalAction(choice.Row.Execute)));
                        if(before!=draft.WorkingFingerprint)edited.Add(choice.Row.Key);
                    }else{
                        if(draft?.HasChanges==true){MessageBox.Show(form,"Apply or cancel the current draft before this immediate action.");return;}
                        EquipmentModalAction(choice.Row.Execute);Begin();
                    }
                    Populate();
                }catch(Exception ex){MessageBox.Show(form,ex.Message,"Property not changed");}
            };
            apply.Click+=(_,_)=>Apply();ok.Click+=(_,_)=>{if(Apply()){acceptedClose=true;form.Close();}};close.Click+=(_,_)=>form.Close();
            form.FormClosing+=(_,e)=>{if(!acceptedClose&&!Discard())e.Cancel=true;};
            info.Click+=(_,_)=>{if(selected is {} choice)ShowSystemRowDetails(choice.Row);};
            all.CheckedChanged+=(_,_)=>Populate();tabs.SelectedIndexChanged+=(_,_)=>Update();
            form.Controls.Add(tabs);form.Controls.Add(status);form.Controls.Add(bar);
            Begin();Populate();form.ShowDialog();
        }
        [ThreadStatic] private static int _ref17ModalActionDepth;
        private static void EquipmentModalAction(Action action){_ref17ModalActionDepth++;try{action();}finally{_ref17ModalActionDepth--;}}
        private static void ChooseEquipmentModal(IEnumerable<(string Label,bool Enabled,string Reason,Action Action)> options)
        {
            var items=options.ToArray();using var chooser=new Form{Text="Select property value",Width=700,Height=460,MinimumSize=new Size(460,250),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
            var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};foreach(var item in items)list.Items.Add(item.Enabled?item.Label:item.Label+" (unavailable: "+item.Reason+")");
            var note=new Label{Dock=DockStyle.Bottom,Height=68,Padding=new Padding(6)};var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
            var ok=new Button{Text="Select",AutoSize=true,Enabled=false};var cancel=new Button{Text="Cancel",AutoSize=true,DialogResult=DialogResult.Cancel};bar.Controls.AddRange(new Control[]{ok,cancel});
            void Update(){var i=list.SelectedIndex;ok.Enabled=i>=0&&items[i].Enabled;note.Text=i>=0?items[i].Reason:"";}
            list.SelectedIndexChanged+=(_,_)=>Update();ok.Click+=(_,_)=>{if(ok.Enabled)chooser.DialogResult=DialogResult.OK;};list.DoubleClick+=(_,_)=>{if(ok.Enabled)ok.PerformClick();};
            chooser.Controls.Add(list);chooser.Controls.Add(note);chooser.Controls.Add(bar);chooser.AcceptButton=ok;chooser.CancelButton=cancel;
            var first=Array.FindIndex(items,x=>x.Enabled);if(first>=0)list.SelectedIndex=first;
            if(chooser.ShowDialog()==DialogResult.OK&&list.SelectedIndex>=0&&items[list.SelectedIndex].Enabled)items[list.SelectedIndex].Action();
        }


        private static bool BasicWorkspaceIsNotInstalled(string workspace,ZoneManagerComponent.ManagedSystemSetState? state)
        {
            if(state is null)return false;
            var token=workspace switch
            {
                "Heating"=>state.Heating,"Cooling"=>state.Cooling,
                "Ventilation"=>state.Ventilation,"DHW"=>state.Dhw,_=>"INHERIT"
            };
            return SystemPresetCatalog.IsNotInstalled(token);
        }

        private static bool ShowBasicSystemSection(string workspace,string section)
        {
            // Verified technical inventories have their own source-authored contracts in Advanced.
            if(workspace=="Building"&&!section.StartsWith("Production ",StringComparison.Ordinal)&&section!="Calculation scope")return false;
            if(workspace is "Heating" or "Cooling")return section is "Zone emitters" or "Calculation scope";
            if(workspace=="DHW"&&(section is "Distribution" or "Generation" or "Storage"))return false;
            if(section is "Devices & H505x" or "AHU Equipment & Control" or "Advanced"
                or "EN 15316-2" or "Annex C.4" or "Design capacity consistency" or "Zone rated capacity")return false;
            return true;
        }

        private static string FriendlySystemSection(string workspace,string section) => section switch
        {
            "Production Generation"=>"Generation",
            "Production Distribution"=>"Distribution",
            "Production Storage"=>"Storage",
            "Production AHU"=>"Air handling units",
            "Production Cooling"=>"Cooling plant",
            "Production Renewables"=>"Renewables",
            "Monthly Equipment" when workspace=="Building"=>"Compatibility · typed import / export",
            "Generation" when workspace=="Building"=>"Research · generator registry",
            "Distribution" when workspace=="Building"=>"Research · shared circuit registry",
            "Storage" when workspace=="Building"=>"Research · storage registry",
            "Emission" when workspace=="DHW" => "Water outlets & demand",
            "Emission" => "Heat delivery to rooms",
            "Distribution" => "Pipes & distribution",
            "Generation" => "Heat / cooling source",
            "Storage" => "Thermal storage",
            "Energy & Method" => "Calculation method & energy",
            "Control" => "Controls & daylight",
            "Airflow & Infiltration" => "Fresh air & airflow",
            "Night Ventilation / Summer Bypass" => "Summer bypass",
            "AHU Equipment & Control" => "Advanced · AHU physical source contracts",
            "Devices & H505x" => "Verified device IDs & national accounting",
            "EN 15316-2" => "EN 15316-2 · normative performance",
            "Annex C.4" => "EN 15316-1 C.4 · physical emitter",
            _ => section
        };

        private string SystemValueStatus(SystemDisplayRow action)
        {
            if(action.Key is ("HeatingEmitterPower" or "CoolingEmitterPower"))return "Capacity";
            if(action.Key==EquipmentActionKeys.EquipmentAdmission)return action.Effective.StartsWith("HOLD",StringComparison.Ordinal)?"Hold":"Accepted only";
            if(action.Origin=="UI_ACTION")return "Open";
            if(action.Origin=="INACTIVE")return "Inactive";
            if(ZoneManagerComponent.IsResearchOnlySystemParameterForUi(action.Key))return "Research only";
            if(action.Origin=="OVERRIDE")return "User input";
            if(action.Origin is "CALCULATED" or "DERIVED")return "Calculated";
            if(action.Effective is "Not declared" or "UNDECLARED" or "Not configured"
                or "Not sourced")return "Not supplied";
            if(action.Effective=="INHERIT")return "Inherited";
            return "From source";
        }

        private static void ShowSystemRowDetails(SystemDisplayRow row)
        {
            using var dialog=new Form{Text="Zone Manager — "+row.Parameter,Width=870,Height=515,
                MinimumSize=new Size(510,330),StartPosition=FormStartPosition.CenterScreen};
            var info=new StringBuilder()
                .AppendLine("PARAMETER").AppendLine(row.Parameter).AppendLine()
                .AppendLine("EFFECTIVE VALUE").AppendLine(row.Effective).AppendLine()
                .AppendLine("AUTO / OVERRIDE / EFFECTIVE")
                .AppendLine(row.Property is {} p?$"Auto: {p.Auto}\r\nOverride: {p.Override}\r\nEffective: {p.Effective}\r\nStatus: {p.Status}\r\n{p.Source}":"Separate numeric default not qualified for this row; see source and calculation below.").AppendLine()
                .AppendLine("STATUS").AppendLine(row.Origin).AppendLine()
                .AppendLine("DEFAULT / SOURCE").AppendLine(row.Source).AppendLine()
                .AppendLine("CALCULATED EFFECT").AppendLine(row.Effect).AppendLine()
                .AppendLine("RESOLVED NUMERICAL VALUE").AppendLine(row.Value).AppendLine()
                .AppendLine("CALCULATION / NORMATIVE BASIS").AppendLine(row.Calculation).ToString();
            var viewer=new TextBox{Multiline=true,ReadOnly=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,
                Dock=DockStyle.Fill,Font=new Font(FontFamily.GenericSansSerif,10f),Text=info};
            var close=new Button{Text="Close",Width=95,DialogResult=DialogResult.OK};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=42,FlowDirection=FlowDirection.RightToLeft};
            bar.Controls.Add(close);dialog.Controls.Add(viewer);dialog.Controls.Add(bar);
            dialog.AcceptButton=close;dialog.ShowDialog();
        }

        private List<SystemDisplayRow> SystemsSectionActions(string workspace, string section, bool revealAll=false)
        {
            var result=new List<SystemDisplayRow>();
            var sourceSection=section is "EN 15316-2" or "Annex C.4" ? "Emission" : section;
            var en2Mode=section=="EN 15316-2"
                ? (workspace=="Heating"?_owner.ActiveSystemState()?.HeatingEn2.Mode
                    :_owner.ActiveSystemState()?.CoolingEn2.Mode)??"OFF"
                : "OFF";
            var expandedEn2=section=="EN 15316-2"&&_expandedEn2SourceFields.Contains(workspace);
            // Full-text searches must locate individual source fields even when collapsed.
            var searching=revealAll||!string.IsNullOrWhiteSpace(_systemsSearchText);
            foreach(var parameter in _owner.EquipmentPresentationRows(workspace,sourceSection,searching))
            {
                var key=parameter.Key;
                // Advanced separates normative method and C.4 emitter physics from the
                // plain equipment editor; the same original parameter setter owns all rows.
                var en2=key.StartsWith(workspace+"En2",StringComparison.Ordinal);
                var annexC4=key.StartsWith("HeatingC4",StringComparison.Ordinal);
                if(section=="EN 15316-2"&&!en2 || section=="Annex C.4"&&!annexC4 ||
                   section=="Emission"&&(en2||annexC4))continue;
                if(section=="EN 15316-2"&&!expandedEn2&&!searching&&
                   !ZoneManagerComponent.IsEn2OverviewFieldForUi(key,en2Mode))continue;
                var supported=key switch
                {
                    "InstalledMonthlyEquipment" or "Stage5EDeviceInventory" or "Stage72R6PumpInventory" or "Stage72R8HydraulicInventory" or "Stage72R9PumpRoutingInventory" or "StageHNativeAhuInventory" or "StageINativeCo2ZoneInventory" or "StageJNativeNetworkInventory" or EquipmentActionKeys.PhysicalEnvironment or EquipmentActionKeys.PhysicalHydronics or EquipmentActionKeys.PhysicalProfileSources or "Stage5EHeatBasisPolicy"=>true,
                    "BuildingN50"=>true,
                    EquipmentActionKeys.GeneratorPlantOverview=>true,
                    "HeatingPreset" or "CoolingPreset" or "VentPreset"=>true,
                    "HeatingEn2Mode" or "HeatingEn2Method" or "HeatingEn2Applicability" or "HeatingEn2DataBasis"
                        or "HeatingEn2AuthorityReference" or "HeatingEn2Jurisdiction" or "HeatingEn2EmitterCategory"
                        or "HeatingEn2ControllerCategory" or "HeatingEn2AutomationCategory" or "HeatingEn2HydraulicCategory"
                        or "HeatingEn2RoomHeightByZone" or "HeatingEn2AuxiliaryOwnership" or "HeatingEn2AuxiliaryDeviceId" or "HeatingEn2AuxiliaryConfiguration"
                        or "HeatingEn2DeclaredTemperatureVariationK" or "HeatingEn2VariationSourceReference" or "HeatingEn2MonthlyHeatingComponentsK" or "HeatingEn2AnnexBCategorySelection"
                        or "CoolingEn2Mode" or "CoolingEn2Method" or "CoolingEn2Applicability" or "CoolingEn2DataBasis"
                        or "CoolingEn2AuthorityReference" or "CoolingEn2Jurisdiction" or "CoolingEn2EmitterCategory"
                        or "CoolingEn2ControllerCategory" or "CoolingEn2AutomationCategory" or "CoolingEn2HydraulicCategory"
                        or "CoolingEn2RoomHeightByZone" or "CoolingEn2AuxiliaryOwnership" or "CoolingEn2AuxiliaryDeviceId" or "CoolingEn2AuxiliaryConfiguration"
                        or "CoolingEn2DeclaredTemperatureVariationK" or "CoolingEn2VariationSourceReference" or "CoolingEn2AnnexBCategorySelection"=>true,
                    "HeatingC4Mode" or "HeatingC4NominalPower" or "HeatingC4MeanDelta" or "HeatingC4WaterDelta"
                        or "HeatingC4Exponent" or "HeatingC4VolumetricHeatCapacity" or "HeatingC4MaximumFlow"
                        or "HeatingC4DutyFraction" or "HeatingC4Hydraulics" or "HeatingC4PowerScope"
                        or "HeatingC4Branches" or "HeatingC4StorageOutlet" or "HeatingC4DistributionPlacement"
                        or "HeatingEmitterSubtype" or "HeatingEmitterPower" or "HeatingEmitterReference"
                        or "HeatingEmitterExponent" or "HeatingEmitterConvective" or "HeatingEmitterSensor"
                        or "HeatingEmitterControl" or "HeatingEmitterActuator" or "HeatingEmitterPBand"
                        or "HeatingEmitterIntegralMinutes" or "HeatingEmitterHysteresis"
                        or "CoolingEmitterSubtype" or "CoolingEmitterPower" or "CoolingEmitterReference"
                        or "CoolingEmitterExponent" or "CoolingEmitterConvective" or "CoolingEmitterSensor"
                        or "CoolingEmitterControl" or "CoolingEmitterActuator" or "CoolingEmitterPBand"
                        or "CoolingEmitterIntegralMinutes" or "CoolingEmitterHysteresis"
                        or "HeatingEmission" or "HeatingDistribution" or "HeatingControl" or "HeatingAccounting"
                        or "HeatingPipeInsulation" or "HeatingBranchInsulation" or "HeatingFittingsInsulated" or "HeatingGeneratorEfficiency" or "HeatingGeneratorMaxAvailable" or "HeatingHeatPumpF0" or "HeatingStorageVolume" or "HeatingStorageHourlyMode"
                        or "HeatingStorageDensity" or "HeatingStorageHeatCapacity" or "HeatingStorageUa" or "HeatingStorageAmbient" or "HeatingStorageMinimum" or "HeatingStorageMaximum" or "HeatingStorageInitial" or "HeatingStorageTarget" or "HeatingStorageSource" or "HeatingStorageChargePower" or "HeatingStorageDischargePower" or "HeatingStorageHxUa" or "HeatingStorageHxHotCapacity" or "HeatingStorageHxColdCapacity" or "HeatingDhwInnerVolume" or "HeatingDhwInnerDensity" or "HeatingDhwInnerCp" or "HeatingDhwInnerWallUa" or "HeatingDhwInnerInitial" or "HeatingDhwColdInlet" or "HeatingDhwServiceOutlet" or "HeatingDhwAuthored24h" 
                        or "HeatingDistributionLength" or "HeatingRiserLength" or "HeatingBranchLength"
                        or "HeatingCurveIndoor" or "HeatingCurveOutdoorDesign" or "HeatingCurveLimit" or "HeatingExternalPipeAmbient"
                        or "HeatingFlowDesign" or "HeatingReturnDesign" or "HeatingDistributionLocation" or "HeatingRiserLocation"
                        or "HeatingSupplyControl" or "HeatingPumpControl" or "HeatingSupplyCurve"=>true,
                    "CoolingEmission" or "CoolingDistribution" or "CoolingFlowDesign" or "CoolingReturnDesign"
                        or "CoolingDistributionLength" or "CoolingRiserLength" or "CoolingBranchLength"
                        or "CoolingPipeInsulation" or "CoolingDistributionLocation" or "CoolingRiserLocation"
                        or "CoolingSupplyControl" or "CoolingPumpControl" or "CoolingCondensationProtection" or "CoolingSupplyCurve"
                        or "CoolingExternalPipeAmbient"=>true,
                    "Ref15b3Hf2Dhw" or "DhwMode" or "DhwFitting" or "DhwAccounting" or "DhwDistributionLocation" or "DhwInsulation"
                        or "DhwBranchMaterial" or "DhwStorageType" or "DhwStorageLocation" or "DhwCirculation"
                        or "DhwConnectionsInsulated" or "DhwDistributionLength" or "DhwRiserLength" or "DhwBranchLength"
                        or "DhwCirculationDistributionLength" or "DhwCirculationRiserLength" or "DhwStorageVolume"=>true,
                    "VentAirflow" or "VentRecovery" or "VentFans" or "VentNightAvailable" or "VentBypass" or "VentTreatment" or "VentGhe" or "CoolingEquipment"=>true,
                    "LightingMethod" or "LightingEmergency" or "LightingLuminaire" or "LightingLamp"
                        or "LightingPower" or "LightingOccupancy" or "LightingConstant"
                        or "LightingDimming" or "LightingDeskModel"=>true,
                    _=>false
                };
                supported=supported || key==EquipmentActionKeys.HeatingCurve || key==EquipmentActionKeys.EquipmentAdmission || key.StartsWith(EquipmentActionKeys.BuildingEquipmentPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.EmitterCircuitPrefix,StringComparison.Ordinal) || key.StartsWith(EquipmentActionKeys.StoragePlantPrefix,StringComparison.Ordinal) ||
                    key.StartsWith(EquipmentActionKeys.StorageTogglePrefix,StringComparison.Ordinal) ||
                    key.StartsWith(EquipmentActionKeys.StorageRowPrefix,StringComparison.Ordinal) ||
                    key.StartsWith(EquipmentActionKeys.GeneratorPlantPrefix,StringComparison.Ordinal) ||
                    key.StartsWith(EquipmentActionKeys.GeneratorTogglePrefix,StringComparison.Ordinal) ||
                    key.StartsWith(EquipmentActionKeys.GeneratorRowPrefix,StringComparison.Ordinal);
                if(key is EquipmentActionKeys.GeneratorAdmission or EquipmentActionKeys.StorageAdmission or EquipmentActionKeys.EmitterCircuitAdmission ||
                    (key.EndsWith(":Kind",StringComparison.Ordinal) && !key.StartsWith(EquipmentActionKeys.StorageRowPrefix,StringComparison.Ordinal)) ||
                    key.EndsWith(":Technology",StringComparison.Ordinal) ||
                    key.EndsWith(":Upstream",StringComparison.Ordinal)) supported=false;
                bool buildingEditor=key.StartsWith(EquipmentActionKeys.BuildingEquipmentEditorPrefix,StringComparison.Ordinal)||key.StartsWith(EquipmentActionKeys.BuildingPropertyEditorPrefix,StringComparison.Ordinal)||key.StartsWith(EquipmentActionKeys.BuildingPropertyLinkPrefix,StringComparison.Ordinal);
                var editable=key.StartsWith(EquipmentActionKeys.ZoneServicePrefix,StringComparison.Ordinal)?parameter.Status=="UI_ACTION"&&_owner.CanEditZoneServiceRow(key):buildingEditor?(_owner.CanInspectBuildingEquipment||key==EquipmentActionKeys.BuildingAhu&&_owner._systemSets.Count==1&&_owner._systemSets[0].HourlyAhuSections is not null):supported && parameter.Status!="INACTIVE" && (key==EquipmentActionKeys.EquipmentAdmission || _owner.IsActiveSystemEditable);
                // Derived attributes do not get second UI rows; they appear on the same
                // line as the selection which controls them.
                var effect=_owner.SystemCalculationEffect(workspace,key);
                var displayLabel=key.StartsWith(EquipmentActionKeys.StorageTogglePrefix,StringComparison.Ordinal)
                    ?(_collapsedStorage.Contains(key[EquipmentActionKeys.StorageTogglePrefix.Length..])?"▸  ":"▾  ")+
                        "Storage "+key[EquipmentActionKeys.StorageTogglePrefix.Length..]
                    :key.StartsWith(EquipmentActionKeys.GeneratorTogglePrefix,StringComparison.Ordinal)
                    ?(_collapsedGenerators.Contains(key[EquipmentActionKeys.GeneratorTogglePrefix.Length..])?"▸  ":"▾  ")+
                        "Generator "+key[EquipmentActionKeys.GeneratorTogglePrefix.Length..]
                    :parameter.Label;
                if(key.StartsWith(EquipmentActionKeys.EmitterCircuitPrefix,StringComparison.Ordinal)&&key.EndsWith(":Header",StringComparison.Ordinal))
                    displayLabel=(_expandedMultiEmitter.Contains(key[..key.LastIndexOf(':')])?"▾  ":"▸  ")+parameter.Label.TrimStart('▾',' ');
                else if(key==EquipmentActionKeys.GeneratorPlantOverview)displayLabel="Physical generators (research)";
                else if(key==EquipmentActionKeys.AddStorage)displayLabel="Add storage (research)";
                else if((key is "HeatingGeneratorMaxAvailable" or "HeatingGeneratorEfficiency" or "HeatingHeatPumpF0" or "CoolingGenerationEer") && _owner.ActiveGenerationPlant() is not null)
                    displayLabel="Source-path: "+displayLabel;
                else if((key is "HeatingStorageVolume" or "HeatingStorageHourlyMode" or "DhwStorageVolume" or "DhwStorageType") && _owner.ActivePhysicalStorage() is not null)
                    displayLabel="Source-path: "+displayLabel;
                if((section=="Emission"||section=="Distribution")&&!key.StartsWith(EquipmentActionKeys.EmitterCircuitPrefix,StringComparison.Ordinal)&&
                    _owner.ActiveMultiEmitterGraph().Terminals.Any(t=>t.SetId==_owner.ActiveSystemStableId&&t.Service==workspace))
                    displayLabel="Source-path: "+displayLabel;
                result.Add(new SystemDisplayRow(key,displayLabel,parameter.Effective,
                    effect.Effect,effect.Value,effect.Calculation,parameter.Status,
                    parameter.Template,editable,(Action)(()=>EditSystemParameter(key)),parameter.Property??_owner.SystemProperty(key)));
            }
            if(section=="EN 15316-2"&&!searching)
            {
                var total=_owner.SystemParameters(workspace,"Emission")
                    .Count(p=>p.Key.StartsWith(workspace+"En2",StringComparison.Ordinal));
                var summaryCount=total==0?0:en2Mode=="OFF"?1:5;
                var additional=Math.Max(0,total-summaryCount);
                result.Add(new SystemDisplayRow(workspace+"En2TechnicalFields",
                    "Technical source fields",
                    expandedEn2?$"Hide {additional} detailed fields":$"Show {additional} detailed fields",
                    "Optional EN 15316-2 research contract data", "No change to calculation",
                    "Additional inputs remain in the saved System Set. Source evidence, device ownership, " +
                    "room-height branches and signed coefficient tables are not inferred from unrelated equipment settings.",
                    "UI_ACTION","Expandable details",true,(Action)(()=>
                    {
                        if(!_expandedEn2SourceFields.Add(workspace))_expandedEn2SourceFields.Remove(workspace);
                    })));
            }
            foreach(var derived in section=="EN 15316-2" || section=="Annex C.4" || section=="Calculation scope" || section.StartsWith("Production ",StringComparison.Ordinal)
                ?Array.Empty<ZoneManagerComponent.SystemParameterRow>()
                :_owner.StaticSystemRows(workspace,section))
            {
                var key=derived.Key;
                var detail= _owner.StaticSystemImpact(key);
                result.Add(new SystemDisplayRow(key,derived.Label,derived.Effective,detail.Effect,
                    derived.Effective,detail.Calculation,"CALCULATED",derived.Template,false,(Action)(()=>{})));
            }
            if(workspace=="Cooling" && section=="Storage" && result.Count==0)
                result.Add(new SystemDisplayRow("CoolingStorageInfo","Thermal storage","H5058 model scope","Cooling storage loss","0 kWh/a",
                    "H5058 §§7.4/8.4: no storage-loss term","CALCULATED","H5058",false,(Action)(()=>{})));
            return result;
        }

        private void EditSystemParameter(string key)
        {
            if(key==EquipmentActionKeys.EquipmentAdmission)
            {
                ShowMenu(new List<(string,Action)>{("Hold calculation until draft is removed",()=>_owner.SelectAcceptedEquipmentOnly(false)),
                    ("Run accepted source only (exclude draft equipment, custom curves and unexecuted HVAC settings)",()=>{if(MessageBox.Show("Draft generators, storage, emitters, circuits, custom curves and explicitly changed unexecuted HVAC settings will NOT be simulated. Use the existing accepted system only?","Calculation scope",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes)_owner.SelectAcceptedEquipmentOnly(true);})});return;
            }
            if(key==EquipmentActionKeys.NewGeneratorGroup)
            {
                _owner.BeginBuildingPlant();AddGenerationGenerator();return;
            }
            if(key.StartsWith(EquipmentActionKeys.GeneratorGroupPrefix,StringComparison.Ordinal))
            {
                _owner.SelectBuildingPlant(key[EquipmentActionKeys.GeneratorGroupPrefix.Length..]);return;
            }
            if(key.StartsWith(EquipmentActionKeys.BuildingAddCircuitPrefix,StringComparison.Ordinal))
            {
                var service=key[EquipmentActionKeys.BuildingAddCircuitPrefix.Length..];
                if(!AskGenerationNumber("Design supply temperature [°C]",null,out var supply) ||
                   !AskGenerationNumber("Design return temperature [°C]",null,out var returnC))return;
                if(service=="Heating" && supply<=returnC || service=="Cooling" && supply>=returnC)
                {
                    MessageBox.Show("Invalid design supply/return temperature direction for "+service,
                        "Physical circuit",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;
                }
                try
                {
                    var circuit=new MultiEmitterAuthoring.Circuit(
                        MultiEmitterAuthoring.NewId("HC"),service+" "+supply.ToString("G")+"/"+returnC.ToString("G"),
                        service,supply,returnC);
                    _owner.ApplyMultiEmitterGraph(MultiEmitterAuthoring.Put(_owner.ActiveMultiEmitterGraph(),circuit));
                }
                catch(Exception ex){MessageBox.Show(ex.Message,"Physical circuit",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                return;
            }
            if(key.StartsWith(EquipmentActionKeys.EmitterCircuitPrefix,StringComparison.Ordinal)){EditMultiEmitter(key);return;}
            if(key.StartsWith(EquipmentActionKeys.StorageTogglePrefix,StringComparison.Ordinal))
            {
                var id=key[EquipmentActionKeys.StorageTogglePrefix.Length..];
                if(!_collapsedStorage.Add(id))_collapsedStorage.Remove(id);
                _owner.RefreshSelection();return;
            }
            if(key.StartsWith(EquipmentActionKeys.StoragePlantPrefix,StringComparison.Ordinal) ||
               key.StartsWith(EquipmentActionKeys.StorageRowPrefix,StringComparison.Ordinal))
            {EditStorageParameter(key);return;}
            if(key.StartsWith(EquipmentActionKeys.GeneratorTogglePrefix,StringComparison.Ordinal))
            {
                var id=key[EquipmentActionKeys.GeneratorTogglePrefix.Length..];
                if(!_collapsedGenerators.Add(id))_collapsedGenerators.Remove(id);
                _owner.RefreshSelection();return;
            }
            if(key.StartsWith(EquipmentActionKeys.GeneratorPlantPrefix,StringComparison.Ordinal) ||
               key.StartsWith(EquipmentActionKeys.GeneratorRowPrefix,StringComparison.Ordinal))
            {EditGenerationParameter(key);return;}
            if(key.StartsWith(EquipmentActionKeys.ZoneServicePrefix,StringComparison.Ordinal))
            {
                var parts=key.Split(':',3);var property=parts[1];var zone=parts[2];
                void Guard(Action action){try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"Zone service",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
                if(property is "HourlyHeatingCapacity" or "HourlyCoolingCapacity")
                {
                    var service=property=="HourlyHeatingCapacity"?"Heating":"Cooling";
                    ShowMenu(new[]{("Set local rated power [W]",(Action)(()=>Guard(()=>{var raw=Prompt("Zone rated power","Hourly delivery ceiling in W; zero is allowed.","");if(raw is null)return;if(!double.TryParse(raw,out var w)&&!double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out w))throw new ArgumentException("Enter a numeric value.");_owner.SetZoneCapacityOverride(zone,service,"Rated",w);}))), ("No rating (1 MW numerical ceiling)",(Action)(()=>Guard(()=>_owner.SetZoneCapacityOverride(zone,service,"Unlimited",null)))), ("Inherit System Set default",(Action)(()=>Guard(()=>_owner.SetZoneCapacityOverride(zone,service,"Inherit",null))))});
                }
                else if(property=="CoolingTerminalType")
                {
                    ShowStringMenu(_owner.CoolingOptions(zone),v=>Guard(()=>{
                        if(MessageBox.Show("Apply the existing H5058 terminal choice to all zones served by this System Set?","Confirm common terminal edit",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes)_owner.SetCoolingTerminal(zone,v);
                    }));
                }
                else if(property=="HourlyTerminalFlow")
                {
                    ShowMenu(new[]{("Set design airflow [m³/h]",(Action)(()=>Guard(()=>{var raw=Prompt("Terminal design airflow","Other terminals on the same owner rescale proportionally; common total unchanged.","");if(raw is null)return;if(!double.TryParse(raw,out var f)&&!double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out f))throw new ArgumentException("Enter a numeric value.");_owner.SetZoneTerminalFlow(zone,f);}))), ("Reset allocation for connected group",(Action)(()=>Guard(()=>_owner.SetZoneTerminalFlow(zone,null))))});
                }
                else if(property=="SwapConnections")
                {
                    var p=_owner.BuildingEquipmentPlan();var choices=ZoneServiceAuthoring.SwapChoices(p,zone);
                    ShowMenu(p.Rows.Where(r=>choices.Contains(r.ZoneId)).Select(r=>(r.ZoneName+" · "+r.ZoneId,(Action)(()=>Guard(()=>{
                        if(MessageBox.Show("Exchange both heating and DHW connections? The incoming zone takes the outgoing connection's component-loss shares. Physical heat recipients remain unchanged.","Confirm connection exchange",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes)_owner.SwapConnections(zone,r.ZoneId);
                    })))).ToArray());
                }
                else if(property.StartsWith("Group",StringComparison.Ordinal))
                {
                    var seed=_owner.InstalledMonthlyEquipmentEditSeed();var g=ZoneServiceAuthoring.SharedOwner(_owner.BuildingEquipmentPlan(),zone)!;
                    var current=property=="GroupEmitterType"?g.Physical.HeatingNetwork.EmitterType.ToString():property=="GroupDhwFitting"?g.Physical.DhwNetwork.FittingType.ToString():g.Physical.DhwNetwork.AccountingType.ToString();
                    ShowStringMenu(ZoneServiceAuthoring.Choices(property).Where(v=>ZoneServiceAuthoring.CanEdit(seed,zone,property,v)),v=>Guard(()=>{
                        if(v!=current&&MessageBox.Show(property.StartsWith("GroupDhw",StringComparison.Ordinal)?"Change the circuit default for inheriting zones? Local overrides remain unchanged.":"Apply this property to all "+g.Emissions.Count+" zones on the common circuit?","Confirm common circuit edit",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes)_owner.EditZoneEmission(zone,property,v);
                    }),current);
                }
                else if(property is "ZoneDhwFitting" or "ZoneDhwAccounting")
                {
                    var seed=_owner.InstalledMonthlyEquipmentEditSeed();var g=ZoneServiceAuthoring.SharedOwner(_owner.BuildingEquipmentPlan(),zone)!;
                    ShowStringMenu(ZoneServiceAuthoring.Choices(property).Where(v=>ZoneServiceAuthoring.CanEdit(seed,zone,property,v)),v=>Guard(()=>_owner.EditZoneEmission(zone,property,v)),ZoneServiceAuthoring.OutletValue(g,zone,property));
                }
                else if(property is "Control" or "Accounting")
                {
                    var seed=_owner.InstalledMonthlyEquipmentEditSeed();var current=ZoneServiceAuthoring.Emission(_owner.BuildingEquipmentPlan(),zone)!;
                    var choices=property=="Control"?Enum.GetNames<H5056RoomControlType>():Enum.GetNames<H5056HeatingCostAccountingType>();
                    ShowStringMenu(choices.Where(v=>ZoneServiceAuthoring.CanEdit(seed,zone,property,v)),v=>Guard(()=>_owner.EditZoneEmission(zone,property,v)),property=="Control"?current.RoomControlType.ToString():current.HeatingCostAccountingType.ToString());
                }
                else
                {
                    ShowIndividualUsageMenu(zone,property);
                }
                return;
            }
            if(key.StartsWith(EquipmentActionKeys.BuildingPropertyLinkPrefix,StringComparison.Ordinal))
            {
                var parts=key.Split(':',3);var section=parts[1];var selected=parts[2];
                var current=_owner.EquipmentPresentationRows(_owner.SystemsWorkspace,section=="Distribution"?"Distribution":"Generation",!string.IsNullOrEmpty(selected));
                if(!current.Any(r=>r.Key==key)||(!string.IsNullOrEmpty(selected)&&!_owner.CanEditEquipmentProperty(section,selected))){MessageBox.Show("Equipment ownership changed. Resolve Zone Manager and reopen the property.","Building equipment");return;}
                EquipmentDialog.Show(section,_owner.BuildingEquipmentProperties(section),_owner.BuildingEquipmentCurves(section),k=>_owner.CanEditEquipmentProperty(section,k),edits=>_owner.BatchEffectiveEquipmentValues(section,edits),()=>_owner.BuildingEquipmentProperties(section),selected,SharedHeatingInstallationAction(section));return;
            }
            if(key.StartsWith(EquipmentActionKeys.BuildingPropertyEditorPrefix,StringComparison.Ordinal)){var section=key[EquipmentActionKeys.BuildingPropertyEditorPrefix.Length..];EquipmentDialog.Show(section,_owner.BuildingEquipmentProperties(section),_owner.BuildingEquipmentCurves(section),key=>_owner.CanEditEquipmentProperty(section,key),edits=>_owner.BatchEffectiveEquipmentValues(section,edits),()=>_owner.BuildingEquipmentProperties(section),sharedHeatingInstallation:SharedHeatingInstallationAction(section));return;}
            if(key.StartsWith(EquipmentActionKeys.BuildingEquipmentEditorPrefix,StringComparison.Ordinal))
            {
                OpenBuilding(key[EquipmentActionKeys.BuildingEquipmentEditorPrefix.Length..]);
                return;
            }
            var workspace=_owner.SystemsWorkspace;
            switch(key)
            {
                case "InstalledMonthlyEquipment":EditInstalledMonthlyEquipment();return;
                case "Stage5EDeviceInventory":ShowMenu(new[]{
                    ("Clear real-device inventory",(Action)(()=>_owner.SetDeviceInventory(null))),
                    ("Edit real-device inventory…",(Action)(()=>{
                        var old=_owner.SystemParameters("Heating","Devices & H505x")
                            .First(x=>x.Key=="Stage5EDeviceInventory").Effective;
                        var raw=Prompt("Zone Manager — Real Device Topology",
                            "DeviceId|Owner|NodeId|ZoneIds|UnitCount|ScenarioId|NativeComponentPath; ...",
                            old=="Not declared"?"":old);
                        if(raw is not null)_owner.SetDeviceInventory(raw);
                    }))});return;
                case "Stage72R6PumpInventory":
                case "Stage72R8HydraulicInventory":
                case "Stage72R9PumpRoutingInventory":PhysicalInventoryDialog.EditPumpPassports(_owner);return;
                case EquipmentActionKeys.PhysicalProfileSources:ShowMenu(new[]{
                    ("Edit hourly physical sources…",(Action)(()=>ProfileSourcesDialog.Edit(_owner))),
                    ("Clear persistent profile sources",(Action)(()=>{if(MessageBox.Show("Remove persistent profile sources?","Zone Manager",MessageBoxButtons.YesNo)==DialogResult.Yes)_owner.SetProfileSources(null);}))});return;
                case EquipmentActionKeys.PhysicalHydronics:ShowMenu(new[]{
                    ("Edit physical hydronic passports…",(Action)(()=>HydronicPassportDialog.Edit(_owner))),
                    ("Clear static hydronic ownership",(Action)(()=>{if(MessageBox.Show("Remove static D9 hydronic equipment ownership? Supplemental physical inputs will become authoritative again.","Zone Manager",MessageBoxButtons.YesNo)==DialogResult.Yes)_owner.SetStaticHydronic(null);}))});return;
                case EquipmentActionKeys.PhysicalEnvironment:ShowMenu(new[]{
                    ("Edit physical treatment and moisture…",(Action)(()=>EnvironmentalEquipmentDialog.Edit(_owner))),
                    ("Clear static equipment ownership",(Action)(()=>{if(MessageBox.Show("Remove static environmental equipment ownership? Supplemental physical inputs will become authoritative again.","Zone Manager",MessageBoxButtons.YesNo)==DialogResult.Yes)_owner.SetStaticEnvironment(null);}))});return;
                case "StageHNativeAhuInventory":PhysicalInventoryDialog.EditAhu(_owner,
                    _owner.AhuInventoryText);return;
                case "StageJNativeNetworkInventory":PhysicalInventoryDialog.EditNetworks(_owner,
                    _owner.AirInventoryText,_owner.AhuInventoryText);return;
                case "StageINativeCo2ZoneInventory":PhysicalInventoryDialog.EditCo2(_owner,_owner.Co2InventoryText);return;
                case "Stage5EHeatBasisPolicy":ShowStringMenu(
                    new[]{"AUDIT_ONLY","REBASE_VERIFIED"},_owner.SetHeatBasisPolicy,null);return;
                case EquipmentActionKeys.GeneratorPlantOverview:EditGenerationLibrary();return;
                case "Ref15b3Hf2Dhw":
                    var potable=Prompt("Physical DHW outlet demand",_owner.DhwParameter("DhwMode")==IndependentDhwSystems.Mode?"ID; nominal kW; available kW; efficiency; cold °C; outlet °C; density kg/L; cp kWh/(kg K); AUTO or 24 comma-separated L. Direct outlet only. Monthly HOLD. Dot decimals.":"Cold °C; outlet °C; density kg/L; cp kWh/(kg K); AUTO or 24 comma-separated L. Optional four fields: external pipe UA W/K; ambient °C; on-flow L/h; max inlet °C. For external circulation append pump ID; loop UA W/K; loop ambient °C; flow L/h; pressure Pa; efficiency; motor heat fraction to water; 24 comma-separated duty hours. Circulation presence is linked automatically to the physical loop; clearing the declaration restores the saved legacy setting. To locate branch, loop and motor in one conditioned zone append RECOVER:zone-id; convective fraction (0..1). Ambient then uses previous accepted zone air; numeric ambient fields are inactive in hourly recovery. Pipe location is linked to Conditioned for H5056 while recovery is selected; previous manual location is retained for clearing. Dot decimals. Blank clears.",_owner.DhwText()??"");
                    if(potable is not null)try{_owner.SetDhw(potable);}catch(Exception e){MessageBox.Show(e.Message,"DHW",MessageBoxButtons.OK,MessageBoxIcon.Warning);}return;
                case "DhwMode":ShowDhwMenu();return;
                case "DhwFitting":ShowDhwEnumMenu<H5056DhwFittingType>(key);return;
                case "DhwAccounting":ShowDhwEnumMenu<H5056DhwAccountingType>(key);return;
                case "DhwDistributionLocation":case "DhwStorageLocation":ShowDhwEnumMenu<H5056PipeLocation>(key);return;
                case "DhwInsulation":ShowInsulationMenu(key);return;
                case "DhwBranchMaterial":ShowDhwEnumMenu<H5056DhwBranchMaterial>(key);return;
                case "DhwStorageType":ShowDhwEnumMenu<H5056DhwStorageType>(key);return;
                case "DhwCirculation":case "DhwConnectionsInsulated":ShowDhwBoolMenu(key);return;
                case "DhwDistributionLength":case "DhwRiserLength":case "DhwBranchLength":
                case "DhwCirculationDistributionLength":case "DhwCirculationRiserLength":
                case "DhwStorageVolume":ShowDhwDimensionMenu(key);return;
                case "HeatingEmission":case "CoolingEmission":ShowPhysicalOptionMenu("Emission");return;
                case "HeatingEmitterSubtype":case "CoolingEmitterSubtype":
                    ShowStringMenu(new[]{"AUTO","DOUBLE_PANEL","SINGLE_PANEL","MULTICOLUMN","NATURAL_CONVECTOR"},
                        v=>_owner.SetEmitterChoice(key,v),null);return;
                case "HeatingEmitterSensor":case "CoolingEmitterSensor":
                    ShowStringMenu(new[]{"AIR","OPERATIVE"},v=>_owner.SetEmitterChoice(key,v),null);return;
                case "HeatingEmitterControl":case "CoolingEmitterControl":
                    ShowStringMenu(new[]{"ON_OFF","P","PI"},v=>_owner.SetEmitterChoice(key,v),null);return;
                case "HeatingEmitterActuator":case "CoolingEmitterActuator":
                    ShowStringMenu(new[]{"AUTO","THERMOSTATIC_VALVE","MODULATING_VALVE","ON_OFF_VALVE",
                        "FAN_OR_COMPRESSOR","AIRFLOW_DAMPER","ELECTRIC_MODULATION"},
                        v=>_owner.SetEmitterChoice(key,v),null);return;
                case "HeatingEmitterPower":case "CoolingEmitterPower":EditEmitterPower(key);return;
                case "HeatingEmitterReference":case "CoolingEmitterReference":EditEmitterReference(key);return;
                case "HeatingEmitterExponent":case "CoolingEmitterExponent":
                case "HeatingEmitterConvective":case "CoolingEmitterConvective":
                case "HeatingEmitterPBand":case "CoolingEmitterPBand":
                case "HeatingEmitterIntegralMinutes":case "CoolingEmitterIntegralMinutes":
                case "HeatingEmitterHysteresis":case "CoolingEmitterHysteresis":EditEmitterNumeric(key);return;
                case "HeatingDistribution":case "CoolingDistribution":ShowPhysicalOptionMenu("Distribution");return;
                case "HeatingControl":ShowPhysicalOptionMenu("Control");return;
                case var en2Key when en2Key.StartsWith("HeatingEn2",StringComparison.Ordinal) || en2Key.StartsWith("CoolingEn2",StringComparison.Ordinal):
                    EditEn2Parameter(en2Key);return;
                case "HeatingC4Mode":ShowStringMenu(new[]{"OFF","ON_OFF"},_owner.SetHeatingC4Mode,null);return;
                case "HeatingC4Hydraulics":ShowStringMenu(new[]{"UNDECLARED","DIRECT","MIXING_VALVE"},_owner.SetHeatingC4Hydraulics,null);return;
                case "HeatingC4PowerScope":ShowStringMenu(new[]{"UNDECLARED","POWER_PER_ZONE_IDENTICAL","SYSTEM_GROUP_TOTAL"},_owner.SetHeatingC4PowerScope,null);return;
                case "HeatingC4StorageOutlet":ShowStringMenu(new[]{"UNDECLARED","THERMOSTATIC_MIXER_AT_TANK_OUTLET"},_owner.SetHeatingC4StorageOutlet,null);return;
                case "HeatingC4DistributionPlacement":ShowStringMenu(new[]{"UNDECLARED","RETURN_ONLY_AFTER_EMITTER"},_owner.SetHeatingC4DistributionPlacement,null);return;
                case "HeatingC4Branches":ShowMenu(new[]{
                    ("Clear branch graph",(Action)(()=>_owner.SetHeatingC4Branches(null))),
                    ("Define individual branches…",(Action)(()=>{
                        var raw=Prompt("C.4 zone hydraulic branches","zoneId|rated power [kW]|external UA [W/K]; ...", "");
                        if(raw is not null)_owner.SetHeatingC4Branches(raw);
                    }))});return;
                case "HeatingC4NominalPower":case "HeatingC4MeanDelta":case "HeatingC4WaterDelta":
                case "HeatingC4Exponent":case "HeatingC4VolumetricHeatCapacity":case "HeatingC4MaximumFlow":case "HeatingC4DutyFraction":
                    ShowMenu(new[]{("Reset to undeclared",(Action)(()=>_owner.SetHeatingC4Numeric(key,null))),
                        ("Enter passport value…",(Action)(()=>EditHeatingC4Numeric(key)))});return;
                case "HeatingAccounting":ShowStringMenu(new[]{"TEMPLATE"}.Concat(Enum.GetNames<H5056HeatingCostAccountingType>()), _owner.SetHeatingAccounting, null);return;
                case "HeatingSupplyControl":ShowStringMenu(new[]{"SOURCE_DEFINED","FIXED","WEATHER_COMPENSATED","OUTDOOR_ADAPTIVE"},v=>_owner.SetDistributionChoice(key,v),null);return;
                case "CoolingSupplyControl":ShowStringMenu(new[]{"SOURCE_DEFINED","FIXED","OUTDOOR_ADAPTIVE","FIXED_DEWPOINT_LIMIT"},v=>_owner.SetDistributionChoice(key,v),null);return;
                case "HeatingSupplyCurve":EditSupplyCurve("Heating");return;
                case "CoolingSupplyCurve":EditSupplyCurve("Cooling");return;
                case EquipmentActionKeys.HeatingCurve:ShowResolvedHeatingCurve();return;
                case "HeatingPumpControl":case "CoolingPumpControl":ShowStringMenu(new[]{"SOURCE_DEFINED","CONSTANT_FLOW","VARIABLE_FLOW"},v=>_owner.SetDistributionChoice(key,v),null);return;
                case "CoolingPipeInsulation":ShowStringMenu(new[]{"UNDECLARED","VAPOUR_TIGHT_INSULATED","INSULATED_UNVERIFIED","UNINSULATED"},v=>_owner.SetDistributionChoice(key,v),null);return;
                case "CoolingDistributionLocation":case "CoolingRiserLocation":ShowStringMenu(new[]{"UNDECLARED","Conditioned","Unconditioned"},v=>_owner.SetDistributionChoice(key,v),null);return;
                case "CoolingCondensationProtection":ShowStringMenu(new[]{"AUTO_REQUIRED","DECLARED_EXTERNAL_PROTECTION","NOT_APPLICABLE"},v=>_owner.SetDistributionChoice(key,v),null);return;
                case "CoolingDistributionLength":case "CoolingRiserLength":case "CoolingBranchLength":
                case "CoolingFlowDesign":case "CoolingReturnDesign":case "CoolingExternalPipeAmbient":
                    ShowMenu(new[]{("Clear cooling declaration",(Action)(()=>_owner.SetCoolingCircuitNumeric(key,null))),
                        ("Set numerical value…",(Action)(()=>EditCoolingCircuitNumeric(key)))});return;
                case "HeatingPipeInsulation":case "HeatingBranchInsulation":ShowInsulationMenu(key);return;
                case "HeatingFittingsInsulated":ShowStringMenu(new[]{"TEMPLATE","True","False"},_owner.SetHeatingFittingsInsulated,null);return;
                case "HeatingDistributionLocation":case "HeatingRiserLocation":
                    ShowStringMenu(new[]{"TEMPLATE","Conditioned","Unconditioned"}, value=>_owner.SetHeatingPipeLocation(key,value),null);return;
                case "HeatingDistributionLength":case "HeatingRiserLength":case "HeatingBranchLength":
                case "HeatingCurveIndoor":case "HeatingCurveOutdoorDesign":case "HeatingCurveLimit":case "HeatingExternalPipeAmbient":
                case "HeatingFlowDesign":case "HeatingReturnDesign":
                    ShowMenu(new[]{("Reset to unresolved/source",(Action)(()=>_owner.SetHeatingCircuitNumeric(key,null))),
                        ("Set numerical value…",(Action)(()=>EditHeatingCircuitNumeric(key)))});return;
                case "HeatingStorageHourlyMode":
                    ShowStringMenu(new[]{"OFF","IDEAL_DIRECT_SERIES","INDIRECT_CHARGE_DIRECT_DISCHARGE_HX","TANK_IN_TANK_DIRECT_CHARGE","TANK_IN_TANK_INDIRECT_HX_CHARGE"}, _owner.SetStorageHourlyMode,null);return;
                case "HeatingStorageDensity":                case "HeatingStorageHeatCapacity":                case "HeatingStorageUa":                case "HeatingStorageAmbient":                case "HeatingStorageMinimum":                case "HeatingStorageMaximum":                case "HeatingStorageInitial":                case "HeatingStorageTarget":                case "HeatingStorageSource":                case "HeatingStorageChargePower":                case "HeatingStorageDischargePower":                case "HeatingStorageHxUa":                case "HeatingStorageHxHotCapacity":                case "HeatingStorageHxColdCapacity":                case "HeatingDhwInnerVolume":                case "HeatingDhwInnerDensity":                case "HeatingDhwInnerCp":                case "HeatingDhwInnerWallUa":                case "HeatingDhwInnerInitial":case "HeatingDhwColdInlet":case "HeatingDhwServiceOutlet":
                    ShowMenu(new[]{("Reset to unresolved",(Action)(()=>_owner.SetStorageHourlyNumeric(key,null))),
                        ("Set physical value…",(Action)(()=>EditStorageHourlyNumeric(key)))});return;
                case "HeatingDhwAuthored24h":
                    ShowMenu(new[]{("Use occupancy + normative demand",(Action)(()=>_owner.SetAuthoredDhw24h(null))),
                        ("Enter 24 hourly litre values…",(Action)EditAuthoredDhw24h)});return;
                case "HeatingGeneratorEfficiency":case "HeatingGeneratorMaxAvailable":case "HeatingHeatPumpF0":case "HeatingStorageVolume":
                    ShowMenu(new[]{("Use source value",(Action)(()=>_owner.SetHeatingNumeric(key,null))),
                        ("Edit numerical override…",(Action)(()=>EditHeatingNumeric(key)))});return;
                case "HeatingPreset":case "CoolingPreset":
                    ShowServiceMenu(workspace,workspace=="Heating"?SystemPresetCatalog.HeatingIds:SystemPresetCatalog.CoolingIds);return;
                case "VentPreset":ShowServiceMenu("Ventilation",SystemPresetCatalog.VentilationIds);return;
                case "VentAirflow":EditVentilationAirflow();return;
                case "BuildingN50":ShowAirtightnessMenu();return;
                case "VentRecovery":ShowVentilationSectionMenu("Heat Recovery");return;
                case "VentFans":ShowVentilationSectionMenu("Fans");return;
                case "VentNightAvailable":
                    ShowCapabilityMenu(new[]{("Template",true,"Restore template availability.",(Action)(()=>_owner.SetNightVentilationAvailable(null))),
                        ("Available",true,"Night ventilation is physically available; operation determined by the existing calculation.",(Action)(()=>_owner.SetNightVentilationAvailable(true))),
                        ("Not available",true,"No night ventilation capability.",(Action)(()=>_owner.SetNightVentilationAvailable(false)))});return;
                case "VentBypass":
                    if(_owner.ActiveVentilationConfiguration() is { } vent)
                        ShowCapabilityMenu(new[]{
                            ("✓ Template",true,"Restore provider-defined bypass",(Action)(()=>_owner.SetVentilationAdvanced(null,vent.GheHeating,vent.GheCooling))),
                            ("ON",true,"Explicit summer bypass ON",(Action)(()=>_owner.SetVentilationAdvanced(true,vent.GheHeating,vent.GheCooling))),
                            ("OFF",true,"Explicit summer bypass OFF",(Action)(()=>_owner.SetVentilationAdvanced(false,vent.GheHeating,vent.GheCooling))) });
                    return;
                case "VentTreatment":ShowVentilationSectionMenu("Air Treatment");return;
                case "CoolingEquipment":EditCoolingEquipmentMenu();return;
                case "VentGhe":EditVentilationGroundHeatExchanger();return;
                case "LightingMethod":case "LightingEmergency":ShowLightingSectionMenu("Energy & Method");return;
                case "LightingLuminaire":ShowLightingEquipmentMenu("Luminaire");return;
                case "LightingLamp":ShowLightingEquipmentMenu("Lamp");return;
                case "LightingPower":
                    ShowMenu(new[]{("Use normative power",(Action)(()=>_owner.SetLightingPower(null))),
                        ("Edit connected power W/m²…",(Action)EditLightingPower)});return;
                case "LightingDimming":ShowMenu(new[]{("No · on/off at 100%",(Action)(()=>_owner.SetLightingDimming(false))),
                    ("Yes · source-calibrated dimming",(Action)(()=>_owner.SetLightingDimming(true)))});return;
                case "LightingDeskModel":EditLightingDeskModel();return;
                case "LightingOccupancy":ShowLightingControlMenu("Occupancy");return;
                case "LightingConstant":ShowLightingControlMenu("Constant");return;
            }
        }

        // WP-23 R7E: building-level physical Storage library in the SAME existing
        // four-column table as Generation, Distribution and Emission. This does
        // not alter accepted hourly storage authority or H5056/H5058 contracts.
        private void EditMultiEmitter(string key)
        {
            var service=_owner.SystemsWorkspace;
            var graph=_owner.ActiveMultiEmitterGraph();
            if(service=="Building" && key.StartsWith(EquipmentActionKeys.CircuitRowPrefix,StringComparison.Ordinal))
            {
                var parts=key.Split(':');
                service=parts.Length==4?graph.Circuits.FirstOrDefault(c=>c.Id==parts[2])?.Service??"Heating":"Heating";
            }
            void Commit(Func<MultiEmitterAuthoring.Graph,MultiEmitterAuthoring.Graph> change)
            {
                try{_owner.ApplyMultiEmitterGraph(change(_owner.ActiveMultiEmitterGraph()));}
                catch(Exception ex){MessageBox.Show(ex.Message,"Multi-emitter configuration",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }
            bool Number(string title,double? initial,out double value)=>TryPromptDouble("R7F2 — "+title,title,initial.HasValue?MultiEmitterAuthoring.Number(initial):"",out value);
            bool TempPair(double? supply,double? ret,out double s,out double r){r=0;return Number("Design supply [°C]",supply,out s)&&Number("Design return [°C]",ret,out r);}
            if(key==EquipmentActionKeys.AddEmitter)
            {
                ShowMenu(MultiEmitterAuthoring.Technologies(service).Select(tech=>(PhysicalSystemUiCatalog.Human(tech),(Action)(()=>{
                    var t=MultiEmitterAuthoring.NewTerminal(_owner.ActiveSystemStableId,service,tech);_expandedMultiEmitter.Add(EquipmentActionKeys.EmitterRowPrefix+t.Id);Commit(g=>MultiEmitterAuthoring.Put(g,t));}))).ToList());return;
            }
            if(key==EquipmentActionKeys.AddCircuit)
            {
                if(!TempPair(null,null,out var s,out var r))return;
                var c=new MultiEmitterAuthoring.Circuit(MultiEmitterAuthoring.NewId("HC"),service+" "+s.ToString("G")+"/"+r.ToString("G"),service,s,r);
                _expandedMultiEmitter.Add(EquipmentActionKeys.CircuitRowPrefix+c.Id);Commit(g=>MultiEmitterAuthoring.Put(g,c));return;
            }
            var p=key.Split(':');if(p.Length!=4)return;var id=p[2];var field=p[3];
            if(field=="Header") {var group=key[..key.LastIndexOf(':')];if(!_expandedMultiEmitter.Add(group))_expandedMultiEmitter.Remove(group);_owner.RefreshSelection();return;}
            if(p[1]=="Circuit")
            {
                var c=graph.Circuits.FirstOrDefault(x=>x.Id==id);if(c is null)return;
                if(field=="Temperatures"&&TempPair(c.Supply,c.Return,out var s,out var r))Commit(g=>MultiEmitterAuthoring.Put(g,c with {Supply=s,Return=r}));
                if(field=="Curve")EditSupplyCurve(service,c.SupplyCurve??[],points=>Commit(g=>MultiEmitterAuthoring.Put(g,c with {SupplyCurve=points})));
                if(field=="Name")
                {
                    using var form=new Form{Text="Circuit name",Width=450,Height=150,StartPosition=FormStartPosition.CenterScreen};
                    var input=new TextBox{Text=c.Name,Dock=DockStyle.Top};var save=new Button{Text="Save",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};form.Controls.Add(input);form.Controls.Add(save);form.AcceptButton=save;
                    if(form.ShowDialog()==DialogResult.OK)Commit(g=>MultiEmitterAuthoring.Put(g,c with {Name=input.Text.Trim()}));
                }
                if(field=="Delete"&&MessageBox.Show("Remove this shared circuit? Connected terminal definitions must be disconnected first.","Remove circuit",MessageBoxButtons.YesNo)==DialogResult.Yes)Commit(g=>MultiEmitterAuthoring.RemoveCircuit(g,id));
                return;
            }
            var t=graph.Terminals.FirstOrDefault(x=>x.Id==id);if(t is null||t.SetId!=_owner.ActiveSystemStableId)return;
            void Save(MultiEmitterAuthoring.Terminal edited)=>Commit(g=>MultiEmitterAuthoring.Put(g,edited));
            void Numeric(string title,double? initial,Func<double?,MultiEmitterAuthoring.Terminal> change)=>ShowMenu(new[]{("Set value",(Action)(()=>{if(Number(title,initial,out var v))Save(change(v));})),("Clear declaration",(Action)(()=>Save(change(null))))});
            switch(field)
            {
                case "Circuit":ShowMenu(new[]{("Disconnect",(Action)(()=>Save(t with {CircuitId=null})))}.Concat(graph.Circuits.Where(c=>c.Service==service).Select(c=>($"{c.Name} · {c.Supply:0.###}/{c.Return:0.###} °C · {c.Id[..Math.Min(11,c.Id.Length)]}",(Action)(()=>Save(t with {CircuitId=c.Id}))))).ToList());break;
                case "Power":Numeric("Rated output per zone [W]",t.RatedWattsPerZone,v=>t with {RatedWattsPerZone=v});break;
                case "Reference":ShowMenu(new[]{("Edit rated reference temperatures",(Action)(()=>{if(Number("Rated supply [°C]",t.RefSupply,out var s)&&Number("Rated return [°C]",t.RefReturn,out var r)&&Number("Rated room [°C]",t.RefRoom,out var a))Save(t with {RefSupply=s,RefReturn=r,RefRoom=a});})),("Clear reference",(Action)(()=>Save(t with {RefSupply=null,RefReturn=null,RefRoom=null})))});break;
                case "Exponent":Numeric("Radiator exponent n",t.Exponent,v=>t with {Exponent=v});break;
                case "Convective":Numeric("Convective fraction [0..1]",t.ConvectiveFraction,v=>t with {ConvectiveFraction=v});break;
                case "Sensor":ShowMenu(new[]{"AIR","OPERATIVE"}.Select(v=>(v,(Action)(()=>Save(t with {Sensor=v})))).ToList());break;
                case "Control":ShowMenu(new[]{"ON_OFF","P","PI"}.Select(v=>(v,(Action)(()=>Save(t with {Algorithm=v,Hysteresis=v=="ON_OFF"?t.Hysteresis:null,PBand=v=="ON_OFF"?null:t.PBand,IntegralMinutes=v=="PI"?t.IntegralMinutes:null})))).ToList());break;
                case "Setpoint":ShowMenu(new[]{("Zone setpoint",(Action)(()=>Save(t with {SetpointMode="ZONE",Target=null}))), ("Independent absolute setpoint",(Action)(()=>{if(Number("Absolute setpoint [°C]",t.Target,out var v))Save(t with {SetpointMode="ABSOLUTE",Target=v});})),("Enable threshold (not a setpoint)",(Action)(()=>{if(Number("Enable threshold [°C]",t.Target,out var v))Save(t with {SetpointMode="ENABLE_THRESHOLD",Target=v});}))});break;
                case "Hysteresis":Numeric("Switching hysteresis [K]",t.Hysteresis,v=>t with {Hysteresis=v});break;
                case "PBand":Numeric("Proportional band [K]",t.PBand,v=>t with {PBand=v});break;
                case "Integral":Numeric("Integral time [min]",t.IntegralMinutes,v=>t with {IntegralMinutes=v});break;
                case "DewPoint":Save(t with {DewPointProtection=!t.DewPointProtection});break;
                case "Delete":if(MessageBox.Show("Remove this per-zone emitter definition?","Remove emitter",MessageBoxButtons.YesNo)==DialogResult.Yes)Commit(g=>MultiEmitterAuthoring.RemoveTerminal(g,id));break;
            }
        }

        private void CommitStorage(Func<PhysicalStoragePlant?,PhysicalStoragePlant?> edit)
        {
            try
            {
                var next=edit(_owner.ActivePhysicalStorage());
                _owner.ApplyPhysicalStorage(next);
            }
            catch(Exception ex)
            {
                MessageBox.Show(ex.Message,"Physical storage — invalid edit",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }

        private void AddStorageStorage()
        {
            ShowMenu(new[]{StorageKind.HeatingBuffer,StorageKind.CoolingBuffer,
                StorageKind.DhwCylinder,StorageKind.IntermediateBuffer,StorageKind.TankInTank}
                .Select(kind=>(StorageTableAuthoring.KindLabel(kind),
                    (Action)(()=>CommitStorage(p=>StorageTemplates.AddTemplate(p,kind))))).ToList());
        }

        // The inventory comes from authored generator units and resolved/declared
        // circuits. Never present a fabricated circuit ID as if it were installed.
        private IReadOnlyList<StorageConnectionChoice> AvailableStorageGenerators(PhysicalStorageUnit tank)=>
            _owner.AvailablePhysicalGenerators(tank);

        private IReadOnlyList<StorageConnectionChoice> AvailableStorageCircuits(PhysicalStorageUnit tank)=>
            _owner.AvailablePhysicalCircuits(tank);

        private static string[]? SelectStorageConnections(
            string title,IReadOnlyList<StorageConnectionChoice> options,IEnumerable<string> selected)
        {
            var previous=selected.Distinct(StringComparer.Ordinal).ToArray();
            var availableIds=options.Select(x=>x.Id).ToHashSet(StringComparer.Ordinal);
            var missing=previous.Where(id=>!availableIds.Contains(id)).ToArray();
            if(missing.Length>0)
            {
                if(MessageBox.Show("These saved connections are no longer available: " +
                    string.Join(", ",missing) + ". Saving the new selection will remove them. Continue?",
                    title+" — unresolved connections",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning)!=DialogResult.Yes)return null;
            }
            if(options.Count==0)
            {
                if(previous.Length>0)return Array.Empty<string>(); // Explicitly approved removal above.
                MessageBox.Show("No physical devices/circuits of the required service have been resolved. " +
                    "Create a generator or configure a physical Distribution circuit first. " +
                    "The storage can remain unlinked until then.",title,MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return null;
            }
            using var form=new Form {Text="Zone Manager — "+title,Width=660,Height=470,
                StartPosition=FormStartPosition.CenterScreen,AutoScaleMode=AutoScaleMode.Dpi,
                MinimumSize=new Size(500,330)};
            var intro=new Label {Dock=DockStyle.Top,Height=54,Padding=new Padding(12,10,12,4),
                Text="Select the existing equipment to connect. Internal IDs are saved automatically.",
                AutoEllipsis=false};
            var list=new CheckedListBox {Dock=DockStyle.Fill,CheckOnClick=true,
                IntegralHeight=false,HorizontalScrollbar=true,Font=new Font("Segoe UI",10f)};
            var current=selected.ToHashSet(StringComparer.Ordinal);
            foreach(var option in options)
            {
                var index=list.Items.Add(option.Label);
                list.SetItemChecked(index,current.Contains(option.Id));
            }
            var bottom=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=52,
                FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(8)};
            var save=new Button {Text="Save connections",Width=150,DialogResult=DialogResult.OK};
            var cancel=new Button {Text="Cancel",Width=90,DialogResult=DialogResult.Cancel};
            bottom.Controls.Add(save);bottom.Controls.Add(cancel);
            form.Controls.Add(list);form.Controls.Add(bottom);form.Controls.Add(intro);
            form.AcceptButton=save;form.CancelButton=cancel;
            if(form.ShowDialog()!=DialogResult.OK)return null;
            return Enumerable.Range(0,list.Items.Count).Where(list.GetItemChecked)
                .Select(index=>options[index].Id).ToArray();
        }

        private void EditStorageParameter(string key)
        {
            if(key==EquipmentActionKeys.AddStorage) {AddStorageStorage();return;}
            if(key==EquipmentActionKeys.StorageAdmission)return;
            if(!key.StartsWith(EquipmentActionKeys.StorageRowPrefix,StringComparison.Ordinal))return;
            var suffixAt=key.LastIndexOf(':');
            if(suffixAt<EquipmentActionKeys.StorageRowPrefix.Length)return;
            var id=key[EquipmentActionKeys.StorageRowPrefix.Length..suffixAt];
            var property=key[(suffixAt+1)..];
            var tank=_owner.ActivePhysicalStorage()?.Units.FirstOrDefault(x=>x.Id==id);
            if(tank is null)return;
            void Change(Func<PhysicalStorageUnit,PhysicalStorageUnit> edit)=>
                CommitStorage(p=>p is null?null:StorageTableAuthoring.Change(p,id,
                    u=>StorageTemplates.MarkEdited(edit(u),property)));
            if(property=="Kind")
            {
                var types=new[]{StorageKind.HeatingBuffer,StorageKind.CoolingBuffer,
                    StorageKind.DhwCylinder,StorageKind.IntermediateBuffer,StorageKind.TankInTank};
                ShowMenu(types.Select(kind=>(StorageTableAuthoring.KindLabel(kind),
                    (Action)(()=>
                    {
                        var linked=_owner.GeneratorDependentsForStorage(id);
                        if(tank.ExchangePartnerStorageId is { } innerId)
                            linked=linked.Concat(_owner.GeneratorDependentsForStorage(innerId)).ToArray();
                        if(linked.Count>0)
                        {
                            MessageBox.Show("Cannot replace a storage template while generator(s) " +
                                string.Join(", ",linked)+" reference it. Unlink first.",
                                "Connected storage",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                            return;
                        }
                        if(MessageBox.Show("Apply " + StorageTableAuthoring.KindLabel(kind) +
                            " template to " + id + "? This resets its parameters and clears generator/circuit " +
                            "connections. Tank-in-tank partners are created or removed as needed.",
                            "Replace storage template",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                        CommitStorage(p=>p is null?null:StorageTemplates.ReplaceTemplate(p,id,kind));
                    }))).ToList());return;
            }
            if(property=="AdvancedRemove")
            {
                var linkedGenerators=_owner.GeneratorDependentsForStorage(id);
                var innerId=tank.ExchangePartnerStorageId;
                if(innerId is not null)
                    linkedGenerators=linkedGenerators.Concat(_owner.GeneratorDependentsForStorage(innerId)).ToArray();
                if(linkedGenerators.Count>0)
                {
                    MessageBox.Show("Storage is used by generator(s): " +
                        string.Join(", ",linkedGenerators)+". Disconnect those generators first.",
                        "Cannot remove connected storage",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
                if(MessageBox.Show($"Remove storage {id}?", "Physical storage",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question)==DialogResult.Yes)
                    CommitStorage(p=>p is null?null:StorageTableAuthoring.Remove(p,id));
                return;
            }
            if(property is "Generators" or "Circuits")
            {
                var current=property=="Generators"?tank.ChargingGeneratorIds:tank.DischargeCircuitIds;
                var options=property=="Generators"?AvailableStorageGenerators(tank):AvailableStorageCircuits(tank);
                var values=SelectStorageConnections(property=="Generators"?"Charging generators":"Connected circuits",
                    options,current);
                if(values is null)return;
                var ids=StorageConnectionChoices.SelectIds(options,values,tank,property=="Generators");
                Change(u=>property=="Generators"?u with {ChargingGeneratorIds=ids}:
                    u with {DischargeCircuitIds=ids});return;
            }
            if(property=="Topology")
            {
                ShowStringMenu(Enum.GetNames<StorageHydraulicTopology>(),v=>
                    Change(u=>u with {HydraulicTopology=Enum.Parse<StorageHydraulicTopology>(v)}),
                    tank.HydraulicTopology.ToString());return;
            }
            if(property=="Control")
            {
                ShowStringMenu(Enum.GetNames<StorageChargeControl>(),v=>
                    Change(u=>u with {ChargeControl=Enum.Parse<StorageChargeControl>(v)}),
                    tank.ChargeControl.ToString());return;
            }
            if(property=="AdvancedThermal")
            {
                ShowMenu(new []{("Fully mixed sensible storage",(Action)(()=>Change(u=>u with
                    {ThermalModel=StorageThermalModel.FullyMixed,StratificationNodeFraction=null}))),
                    ("Two-node research (not hourly admitted)",(Action)(()=>Change(u=>u with
                    {ThermalModel=StorageThermalModel.TwoNodeResearch,StratificationNodeFraction=0.5})))});return;
            }
            if(property=="AdvancedProtection")
            {
                var evidence=AskGenerationText("Vapour-tight condensation-protection evidence",
                    tank.CondensationProtectionEvidence??"");
                if(evidence is null)return;
                Change(u=>u with {VapourTightCondensationProtectionDeclared=!string.IsNullOrWhiteSpace(evidence),
                    CondensationProtectionEvidence=string.IsNullOrWhiteSpace(evidence)?null:evidence.Trim()});return;
            }
            if(property is "AdvancedLocation" or "AdvancedEvidence" or "AdvancedBooster" or "AdvancedPartner")
            {
                var initial=property switch
                {
                    "AdvancedLocation"=>tank.Location,"AdvancedEvidence"=>tank.Evidence,
                    "AdvancedBooster"=>tank.BoosterGeneratorId??"",_=>tank.ExchangePartnerStorageId??""
                };
                var text=AskGenerationText(property,initial);if(text is null)return;
                var v=text.Trim();
                Change(u=>property switch
                {
                    "AdvancedLocation"=>u with {Location=v},
                    "AdvancedEvidence"=>u with {Evidence=v},
                    "AdvancedBooster"=>u with {BoosterGeneratorId=v.Length==0?null:v},
                    _=>u with {ExchangePartnerStorageId=v.Length==0?null:v}
                });return;
            }
            var old=property switch
            {
                "Volume"=>tank.VolumeLitres,"ChargeTarget"=>tank.ChargeTargetCelsius,
                "Ua"=>tank.StandbyUaWPerK,"AdvancedDensity"=>tank.WaterDensityKgPerL,
                "AdvancedHeatCapacity"=>tank.WaterHeatCapacityKwhPerKgK,
                "AdvancedAmbient"=>tank.AmbientCelsius,"AdvancedMinimum"=>tank.MinimumCelsius,
                "AdvancedMaximum"=>tank.MaximumCelsius,"AdvancedInitial"=>tank.InitialCelsius,
                "AdvancedHysteresis"=>tank.ChargeHysteresisKelvin,
                "AdvancedChargePower"=>tank.MaxChargeKw,"AdvancedDischargePower"=>tank.MaxDischargeKw,
                "AdvancedHxUa"=>tank.HeatExchangerUaWPerK??0,
                "AdvancedHxApproach"=>tank.MinimumExchangerApproachK??0,
                _=>double.NaN
            };
            if(!double.IsFinite(old))return;
            if(!AskGenerationNumber(property+" — enter physical value",old,out var n))return;
            Change(u=>property switch
            {
                "Volume"=>u with {VolumeLitres=n},"ChargeTarget"=>u with {ChargeTargetCelsius=n},
                "Ua"=>u with {StandbyUaWPerK=n},"AdvancedDensity"=>u with {WaterDensityKgPerL=n},
                "AdvancedHeatCapacity"=>u with {WaterHeatCapacityKwhPerKgK=n},
                "AdvancedAmbient"=>u with {AmbientCelsius=n},
                "AdvancedMinimum"=>u with {MinimumCelsius=n},
                "AdvancedMaximum"=>u with {MaximumCelsius=n},
                "AdvancedInitial"=>u with {InitialCelsius=n},
                "AdvancedHysteresis"=>u with {ChargeHysteresisKelvin=n},
                "AdvancedChargePower"=>u with {MaxChargeKw=n},
                "AdvancedDischargePower"=>u with {MaxDischargeKw=n},
                "AdvancedHxUa"=>u with {HeatExchangerUaWPerK=n},
                "AdvancedHxApproach"=>u with {MinimumExchangerApproachK=n},
                _=>u
            });
        }

        // WP-23 R7D: native four-column, per-generator row editor. The table remains
        // the only primary UI. Menus/prompts are value pickers; points use a numeric
        // DataGridView, not an exposed JSON payload.
        private void CommitGeneration(Func<PhysicalGenerationPlant?,PhysicalGenerationPlant?> edit)
        {
            try {var result=edit(_owner.ActiveGenerationPlant()); _owner.ApplyGenerationPlant(result);}
            catch(Exception ex){MessageBox.Show(ex.Message,"Physical generator — invalid edit",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }

        private static string? AskGenerationText(string label,string initial="")=>
            Prompt("Zone Manager — Physical Generation",label,initial);

        private static bool AskGenerationNumber(string label,double? initial,out double value)
        {
            value=0;
            var raw=AskGenerationText(label,initial?.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)??"");
            return raw is not null && double.TryParse(raw,System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out value) && double.IsFinite(value);
        }

        private static GeneratorPerformance? AskGenerationConstant(string service,GeneratorTechnology technology)
        {
            if(!AskGenerationNumber(service+" capacity [kW] (rated, positive)",null,out var kw))return null;
            if(!AskGenerationNumber(service+" COP / EER / fuel/network efficiency (positive)",null,out var efficiency))return null;
            var evidence=AskGenerationText(service+" performance evidence or explicit simplified-model declaration");
            if(evidence is null)return null;
            return GenerationPlantTableAuthoring.Constant(kw,efficiency,
                GenerationPlantTableAuthoring.DefaultBoundary(technology),evidence);
        }

        private void EditGenerationLibrary()
        {
            var plant=_owner.ActiveGenerationPlant();
            var commands=new List<(string,Action)>{("Add physical generator…",AddGenerationGenerator)};
            if(plant is not null)commands.Add(("Clear entire research generator plant…",()=>
            {
                if(MessageBox.Show("Remove the selected building-wide physical plant? Existing dependent connections must be cleared first.",
                    "Confirm",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                    CommitGeneration(_=>null);
            }));
            ShowMenu(commands);
        }

        private void AddGenerationGenerator()
        {
            ShowMenu(Enum.GetValues<GeneratorTechnology>().Select(technology=>(
                GenerationPlantTableAuthoring.TechnologyLabel(technology),(Action)(()=>
            {
                var permitted=GenerationPlantTableAuthoring.PermittedServices(technology);
                var options=Enumerable.Range(1,7).Select(v=>(GeneratorService)v)
                    .Where(s=>(s & ~permitted)==0)
                    .Select(s=>(GenerationPlantTableAuthoring.ServiceLabel(s),s)).ToArray();
                ShowMenu(options.Select(option=>(option.Item1,(Action)(()=>AddGenerationGenerator(technology,option.s)))).ToList());
            }))).ToList());
        }

        private void AddGenerationGenerator(GeneratorTechnology technology,GeneratorService services)
        {
            // One selection sequence, no ID / performance / provenance questionnaire.
            // The draft cannot enter the R7C hourly research dispatcher until rated
            // performance evidence is updated; no new data reaches accepted Calculate.
            CommitGeneration(existing=>GeneratorTemplates.AddTemplate(existing,technology,services,
                _owner.KnownPhysicalGeneratorIds()));
        }

        private void EditGenerationParameter(string key)
        {
            if(key==EquipmentActionKeys.AddGenerator){AddGenerationGenerator();return;}
            if(key.StartsWith(EquipmentActionKeys.GeneratorPlantPrefix,StringComparison.Ordinal))
            {EditGenerationPlantProperty(key[EquipmentActionKeys.GeneratorPlantPrefix.Length..]);return;}
            var last=key.LastIndexOf(':');
            if(last<EquipmentActionKeys.GeneratorRowPrefix.Length)return;
            var id=key[EquipmentActionKeys.GeneratorRowPrefix.Length..last];var property=key[(last+1)..];
            var plant=_owner.ActiveGenerationPlant();
            var gen=plant?.Generators.FirstOrDefault(x=>x.Id==id);
            if(gen is null)return;
            if(property=="AdvancedDelete")
            {
                var dependents=_owner.StorageDependentsForGenerator(id);
                if(dependents.Count>0)
                {
                    MessageBox.Show("Generator " + id + " is connected to storage: " +
                        string.Join(", ",dependents)+". Disconnect the tanks first.",
                        "Cannot remove connected generator",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
                if(MessageBox.Show($"Remove physical generator {id}?", "Confirm generator removal",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                    CommitGeneration(p=>p is null?null:GenerationPlantTableAuthoring.Remove(p,id));
                return;
            }
            if(property=="InstalledBoiler")
            {
                EditInstalledBoilerSource(gen);return;
            }
            if(property=="Enabled")
            {
                ShowStringMenu(new[]{"True","False"},v=>EditGenerationUnit(id,g=>g with {Enabled=v=="True"}),gen.Enabled.ToString());return;
            }
            if(property=="Services")
            {
                var permitted=GenerationPlantTableAuthoring.PermittedServices(gen.Technology);
                var choices=Enumerable.Range(1,7).Select(i=>(GeneratorService)i)
                    .Where(s=>(s&~permitted)==0)
                    .Select(s=>(GenerationPlantTableAuthoring.ServiceLabel(s),s)).ToArray();
                ShowMenu(choices.Select(x=>(x.Item1,(Action)(()=>SetGenerationServices(id,x.s)))).ToList());return;
            }
            if(property is "HeatingCircuit" or "CoolingCircuit")
            {
                var service=property=="HeatingCircuit"?GeneratorService.Heating:GeneratorService.Cooling;
                var selected=SelectStorageConnections(service+" circuits",_owner.AdmissionCircuitChoices((int)service),gen.CircuitIds(service));
                if(selected is not null)EditGenerationUnit(id,g=>service==GeneratorService.Heating
                    ?g with {HeatingCircuitId=null,HeatingCircuitIds=selected}
                    :g with {CoolingCircuitId=null,CoolingCircuitIds=selected});
                return;
            }
            if(property=="DhwStorage")
            {
                var choices=property=="DhwStorage"?(_owner.ActivePhysicalStorage()?.Units??Array.Empty<PhysicalStorageUnit>()).Where(u=>u.Services.HasFlag(StorageService.Dhw)).Select(u=>new StorageConnectionChoice(u.Id,u.Id+" — DHW storage")).ToArray():_owner.AdmissionCircuitChoices(property=="HeatingCircuit"?1:2).ToArray();
                void Link(string? linked)=>EditGenerationUnit(id,g=>property switch {
                    "HeatingCircuit"=>g with {HeatingCircuitId=linked},
                    "CoolingCircuit"=>g with {CoolingCircuitId=linked},
                    _=>g with {DhwStorageId=linked}});
                var menu=new List<(string,Action)>{("Disconnect",()=>Link(null))};
                menu.AddRange(choices.Select(c=>(c.Label,(Action)(()=>Link(c.Id)))));
                ShowMenu(menu);return;
            }
            if(property=="Intermediate")
            {
                if(AskGenerationNumber("Booster intermediate source temperature [°C]",gen.IntermediateSinkCelsius,out var t))
                    EditGenerationUnit(id,g=>g with {IntermediateSinkCelsius=t});
                return;
            }
            var cooling=property.StartsWith("Cooling",StringComparison.Ordinal);
            var prefix=cooling?"Cooling":"Heating";
            if(!property.StartsWith(prefix,StringComparison.Ordinal))return;
            var suffix=property[prefix.Length..];
            var perf=cooling?gen.CoolingPerformance:gen.HeatingPerformance;
            if(perf is null)return;
            if(suffix=="Method")
            {
                ShowMenu(new List<(string,Action)>{
                    ("Constant capacity and COP/EER",()=>SetGenerationConstant(id,cooling)),
                    ("Manufacturer operating-point map…",()=>EditGenerationMap(id,cooling))});return;
            }
            if(suffix=="Capacity"||suffix=="Cop")
            {
                if(perf.Method==GeneratorPerformanceMethod.ManufacturerMap){EditGenerationMap(id,cooling);return;}
                if(AskGenerationNumber(suffix=="Capacity"?"Rated capacity [kW]":"COP / EER or efficiency",
                    suffix=="Capacity"?perf.ConstantCapacityKw:perf.ConstantCopOrEer,out var n))
                    EditGenerationPerformance(id,cooling,p=>GenerationPlantTableAuthoring.WithConstant(p,
                        suffix=="Capacity"?n:p.ConstantCapacityKw!.Value,
                        suffix=="Cop"?n:p.ConstantCopOrEer!.Value));
                return;
            }
            if(suffix=="Evidence")
            {
                var raw=AskGenerationText("Source evidence / product rating reference",perf.Evidence);
                if(raw is not null)EditGenerationPerformance(id,cooling,p=>p with {Evidence=raw.Trim()});return;
            }
            if(suffix=="Boundary")
            {
                var options=gen.Technology switch
                {
                    GeneratorTechnology.Boiler=>new[]{GeneratorEnergyBoundary.FuelLowerHeatingValue},
                    GeneratorTechnology.DistrictHeat or GeneratorTechnology.DistrictCool=>new[]{GeneratorEnergyBoundary.ThermalNetworkImport},
                    _=>new[]{GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,GeneratorEnergyBoundary.CompressorOnly}
                };
                ShowStringMenu(options.Select(x=>x.ToString()),v=>EditGenerationPerformance(id,cooling,
                    p=>p with {Boundary=Enum.Parse<GeneratorEnergyBoundary>(v)}),perf.Boundary.ToString());return;
            }
            if(suffix=="Points"){EditGenerationMap(id,cooling);return;}
            if(suffix=="AdvancedMinModulation")
            {
                ShowMenu(new List<(string,Action)>{
                    ("Clear minimum modulation",()=>EditGenerationPerformance(id,cooling,p=>p with {MinimumModulationFraction=null})),
                    ("Set minimum modulation [%]…",()=>
                    {
                        if(AskGenerationNumber("Manufacturer minimum modulation [%]",perf.MinimumModulationFraction*100,out var percent))
                            EditGenerationPerformance(id,cooling,p=>p with {MinimumModulationFraction=percent/100});
                    })});return;
            }
        }

        private void EditInstalledMonthlyEquipment()
        {
            using var form=new Form{Text="Building — physical monthly equipment",Width=1100,Height=750,StartPosition=FormStartPosition.CenterScreen};
            var description=new Label{Dock=DockStyle.Top,Height=54,Text="One building-owned monthly contract (installed equipment, fuel cell or shared plant). Edit grouped fields; import new structured topology in Advanced. Disconnect external sources before saving. Calculate retains all existing admission checks."};
            var tabs=new TabControl{Dock=DockStyle.Fill};
            var fieldsTab=new TabPage("Physical parameters");var rawTab=new TabPage("Advanced import / export");
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoGenerateColumns=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Group",HeaderText="Owner / subsystem",ReadOnly=true,FillWeight=25});
            grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Field",HeaderText="Physical field",ReadOnly=true,FillWeight=50});
            grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Type",HeaderText="Value type",ReadOnly=true,FillWeight=15});
            grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Value",HeaderText="Value",FillWeight=35});
            var editor=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,AcceptsReturn=true,AcceptsTab=true,Text=_owner.InstalledMonthlyEquipmentEditSeed()};
            string seed="";
            void LoadFields(string text){var rows=EquipmentFieldEditor.Read(text);seed=text;grid.Rows.Clear();foreach(var f in rows.OrderBy(f=>EquipmentFieldEditor.Group(f.Path)).ThenBy(f=>f.Path,StringComparer.Ordinal)){int i=grid.Rows.Add(EquipmentFieldEditor.Group(f.Path),f.Path,f.Kind.ToString(),f.Value);grid.Rows[i].Cells["Value"].ReadOnly=f.ReadOnly;}}
            string FieldContract(){grid.EndEdit();if(string.IsNullOrWhiteSpace(seed))throw new ArgumentException("Import a source-owned equipment contract first.");var edits=grid.Rows.Cast<DataGridViewRow>().ToDictionary(r=>(string)r.Cells["Field"].Value!,r=>Convert.ToString(r.Cells["Value"].Value,System.Globalization.CultureInfo.InvariantCulture)??"",StringComparer.Ordinal);return EquipmentFieldEditor.Apply(seed,edits);}
            var load=new Button{Text="Load physical fields",Dock=DockStyle.Bottom,Height=36};
            load.Click+=(_,_)=>{try{LoadFields(editor.Text);tabs.SelectedTab=fieldsTab;}catch(Exception ex){MessageBox.Show(ex.Message,"Invalid equipment contract",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            fieldsTab.Controls.Add(grid);rawTab.Controls.Add(editor);rawTab.Controls.Add(load);tabs.TabPages.Add(fieldsTab);tabs.TabPages.Add(rawTab);
            if(!string.IsNullOrWhiteSpace(editor.Text)){try{LoadFields(editor.Text);}catch{tabs.SelectedTab=rawTab;}}else tabs.SelectedTab=rawTab;
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft};
            var save=new Button{Text="Validate & save",Width=130};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel};var clear=new Button{Text="Clear saved owner",Width=135};
            var copy=new Button{Text="Copy contract",Width=115};
            string Current()=>tabs.SelectedTab==fieldsTab?FieldContract():EquipmentFieldEditor.Apply(editor.Text,new Dictionary<string,string>());
            save.Click+=(_,_)=>{try{_owner.SetInstalledMonthlyEquipment(Current());form.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(ex.Message,"Invalid installed equipment",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            clear.Click+=(_,_)=>{if(MessageBox.Show("Remove the saved monthly equipment owner?","Zone Manager",MessageBoxButtons.YesNo)==DialogResult.Yes){_owner.SetInstalledMonthlyEquipment(null);form.DialogResult=DialogResult.OK;}};
            copy.Click+=(_,_)=>{try{Clipboard.SetText(Current());}catch(Exception ex){MessageBox.Show(ex.Message,"Invalid installed equipment",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            // Avoid silent loss of field edits on tab switch: explicitly transfer the validated field contract.
            var transfer=new Button{Text="Export fields to advanced",Width=180};transfer.Click+=(_,_)=>{try{editor.Text=FieldContract();tabs.SelectedTab=rawTab;}catch(Exception ex){MessageBox.Show(ex.Message,"Invalid installed equipment",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            bar.Controls.AddRange(new Control[]{save,cancel,clear,copy,transfer});form.Controls.Add(tabs);form.Controls.Add(description);form.Controls.Add(bar);form.CancelButton=cancel;form.ShowDialog();
        }

        private Action? SharedHeatingInstallationAction(string section)=>section=="Generation"&&_owner.CanEditBuildingSharedHeatingInstallation()?()=>
            AhuHeatingSourceDialog.Show(_owner.BuildingEquipmentPlan().Systems!,_owner.BuildingSharedHeatingSystemId(),_owner.BuildingSharedHeatingInstallation(),_owner.SaveBuildingSharedHeatingInstallation):null;

        private void EditInstalledBoilerSource(PhysicalGenerator generator)
        {
            if(generator.Technology!=GeneratorTechnology.Boiler)return;
            var old=generator.InstalledBoilerSource;
            using var form=new Form{Text="Installed boiler — normative source (draft)",Width=660,Height=365,StartPosition=FormStartPosition.CenterScreen};
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=6,Padding=new Padding(12)};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,44));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,56));
            void Row(int r,string name,Control c){grid.RowStyles.Add(new RowStyle(SizeType.Absolute,38));grid.Controls.Add(new Label{Text=name,AutoSize=true,Anchor=AnchorStyles.Left},0,r);c.Dock=DockStyle.Fill;grid.Controls.Add(c,1,r);}
            var fuel=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};fuel.Items.AddRange(Enum.GetNames<H5056Section18FuelClass>());if(old is not null)fuel.SelectedItem=old.FuelClass;
            var family=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};family.Items.AddRange(Enum.GetNames<H5056Section18BoilerFamily>());if(old is not null)family.SelectedItem=old.BoilerFamily;
            var year=new TextBox{Text=old?.ConstructionYear.ToString(System.Globalization.CultureInfo.InvariantCulture)??""};
            var power=new TextBox{Text=old?.NominalPowerKilowatts.ToString("R",System.Globalization.CultureInfo.InvariantCulture)??""};
            var small=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};small.Items.AddRange(new object[]{"Not applicable / unknown","Yes","No"});small.SelectedIndex=old?.CombinationHasSmallStorage==true?1:old?.CombinationHasSmallStorage==false?2:0;
            void UpdateSmall(){small.Enabled=Equals(family.SelectedItem,H5056Section18BoilerFamily.CombinationInstantaneous.ToString());if(!small.Enabled)small.SelectedIndex=0;}
            family.SelectedIndexChanged+=(_,_)=>UpdateSmall();UpdateSmall();
            var evidence=new TextBox{Text=old?.Evidence??""};
            Row(0,"Fuel class",fuel);Row(1,"Boiler family",family);Row(2,"Construction year",year);Row(3,"Installed nominal power [kW]",power);Row(4,"Combination small storage",small);Row(5,"Equipment source reference",evidence);
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft};
            var ok=new Button{Text="Validate & save",Width=130};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel};var clear=new Button{Text="Clear source",Width=110};
            GeneratorInstalledBoilerSource? choice=null;
            ok.Click+=(_,_)=>{try{
                if(fuel.SelectedItem is not string f||family.SelectedItem is not string k||!int.TryParse(year.Text,out var y)||!TemperatureCurveAuthoring.TryNumber(power.Text,out var p))throw new ArgumentException("Select fuel/family and enter year and nominal kW.");
                choice=new(f,k,y,p,small.SelectedIndex==0?null:small.SelectedIndex==1,evidence.Text.Trim());
                _=CanonicalDraftReconciliation.ResolveBoiler(generator with {InstalledBoilerSource=choice});form.DialogResult=DialogResult.OK;
            }catch(Exception ex){MessageBox.Show(ex.Message,"Invalid installed source",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            clear.Click+=(_,_)=>{choice=null;form.DialogResult=DialogResult.OK;};bar.Controls.Add(ok);bar.Controls.Add(cancel);bar.Controls.Add(clear);form.Controls.Add(grid);form.Controls.Add(bar);form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()==DialogResult.OK)EditGenerationUnit(generator.Id,g=>g with {InstalledBoilerSource=choice});
        }

        private void EditGenerationUnit(string id,Func<PhysicalGenerator,PhysicalGenerator> change)=>
            CommitGeneration(p=>p is null?null:GenerationPlantTableAuthoring.ChangeUnit(p,id,change));

        private void EditGenerationPerformance(string id,bool cooling,Func<GeneratorPerformance,GeneratorPerformance> change)=>
            EditGenerationUnit(id,g=>cooling?g with {CoolingPerformance=change(g.CoolingPerformance!)}:
                g with {HeatingPerformance=change(g.HeatingPerformance!)});

        private void SetGenerationServices(string id,GeneratorService services)
        {
            var current=_owner.ActiveGenerationPlant()?.Generators.FirstOrDefault(g=>g.Id==id);
            if(current is null)return;
            GeneratorPerformance? heating=current.HeatingPerformance,cooling=current.CoolingPerformance;
            try
            {
                if((services&(GeneratorService.Heating|GeneratorService.Dhw))!=0&&heating is null)
                {heating=AskGenerationConstant("Heating / DHW",current.Technology);if(heating is null)return;}
                if(services.HasFlag(GeneratorService.Cooling)&&cooling is null)
                {cooling=AskGenerationConstant("Cooling",current.Technology);if(cooling is null)return;}
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"Invalid performance",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            EditGenerationUnit(id,g=>g with {Services=services,
                HeatingPerformance=(services&(GeneratorService.Heating|GeneratorService.Dhw))!=0?heating:null,
                CoolingPerformance=services.HasFlag(GeneratorService.Cooling)?cooling:null,
                HeatingCircuitId=services.HasFlag(GeneratorService.Heating)?g.HeatingCircuitId:null,
                CoolingCircuitId=services.HasFlag(GeneratorService.Cooling)?g.CoolingCircuitId:null,
                HeatingCircuitIds=services.HasFlag(GeneratorService.Heating)?g.HeatingCircuitIds:null,
                CoolingCircuitIds=services.HasFlag(GeneratorService.Cooling)?g.CoolingCircuitIds:null,
                DhwStorageId=services.HasFlag(GeneratorService.Dhw)?g.DhwStorageId:null});
        }

        private void SetGenerationConstant(string id,bool cooling)
        {
            var unit=_owner.ActiveGenerationPlant()?.Generators.FirstOrDefault(g=>g.Id==id);
            var old=cooling?unit?.CoolingPerformance:unit?.HeatingPerformance;
            if(old is null)return;
            if(!AskGenerationNumber("Rated capacity [kW]",old.ConstantCapacityKw,out var cap))return;
            if(!AskGenerationNumber("Constant COP / EER / efficiency",old.ConstantCopOrEer,out var cop))return;
            EditGenerationPerformance(id,cooling,p=>GenerationPlantTableAuthoring.WithConstant(p,cap,cop));
        }

        private void ShowInsulationMenu(string key)
        {
            void Set(string token){if(key=="HeatingPipeInsulation")_owner.SetHeatingPipeInsulation(token);else if(key=="HeatingBranchInsulation")_owner.SetHeatingBranchInsulation(token);else _owner.SetDhwOption(key,token);}
            var items=new List<(string Label,Action Action)>{("Use H5056 source",()=>Set("TEMPLATE"))};
            foreach(var v in Enum.GetValues<H5056PipeInsulationRatio>().Where(v=>!TemperatureCurveAuthoring.HistoricalInsulation(v)))
                items.Add((PhysicalSystemUiCatalog.PipeInsulationLabel(v),()=>Set(v.ToString())));
            items.Add(("Historical source rows…",()=>ShowMenu(Enum.GetValues<H5056PipeInsulationRatio>()
                .Where(TemperatureCurveAuthoring.HistoricalInsulation).Select(v=>(PhysicalSystemUiCatalog.PipeInsulationLabel(v),(Action)(()=>Set(v.ToString())))).ToArray())));
            ShowMenu(items);
        }
        private void ShowResolvedHeatingCurve()
        {
            var circuit=_owner.HeatingCurve(out var reason);
            if(circuit is null){MessageBox.Show(reason,"Heating characteristic",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
            var samples=PropertyProjection.HeatingCurve(circuit);
            using var form=new Form{Text="Heating characteristic — resolved hourly input",Width=870,Height=550,MinimumSize=new Size(650,430),StartPosition=FormStartPosition.CenterScreen};
            var caption=new Label{Dock=DockStyle.Top,Height=68,Text="Actual authored circuit — hourly engineering interpretation; not monthly or statutory Ref/Zul.\r\n"+
                $"Design outdoor {circuit.DesignOutdoorTemperatureCelsius:0.##} °C; limit {circuit.HeatingLimitOutdoorTemperatureCelsius:0.##} °C; room {circuit.IndoorDesignTemperatureCelsius:0.##} °C; n={circuit.EmitterExponent:0.###}.\r\n"+
                "Blue/red: emitter supply/return. Dashed black/gray: generator supply/return. No demand or circulation assumed."};
            var plot=new Panel{Dock=DockStyle.Fill,BackColor=Color.White};
            var probe=new Label{Dock=DockStyle.Bottom,Height=36};
            var slider=new TrackBar{Dock=DockStyle.Bottom,Minimum=0,Maximum=samples.Length-1,Value=(samples.Length-1)/2,TickFrequency=10};
            var source=new TextBox{Dock=DockStyle.Bottom,Height=48,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=reason};
            void UpdateProbe(){var v=samples[slider.Value];probe.Text=$"Outdoor {v.OutdoorTemperatureCelsius:0.##} °C | load fraction {v.HeatingLoadFraction:P1} | emitter {v.EmitterSupplyTemperatureCelsius:0.##}/{v.EmitterReturnTemperatureCelsius:0.##} °C | source {v.GeneratorRequiredSupplyTemperatureCelsius:0.##}/{v.GeneratorRequiredReturnTemperatureCelsius:0.##} °C";plot.Invalidate();}
            plot.Paint+=(_,e)=>{
                var g=e.Graphics;var r=new RectangleF(65,18,Math.Max(10,plot.ClientSize.Width-95),Math.Max(10,plot.ClientSize.Height-65));
                var lo=circuit.DesignOutdoorTemperatureCelsius;var hi=circuit.HeatingLimitOutdoorTemperatureCelsius;
                var ymin=circuit.IndoorDesignTemperatureCelsius;var ymax=Math.Max(ymin+1,circuit.DesignSupplyTemperatureCelsius);
                float X(double t)=>r.Left+(float)((t-lo)/(hi-lo))*r.Width;
                float Y(double t)=>r.Bottom-(float)((t-ymin)/(ymax-ymin))*r.Height;
                g.DrawRectangle(Pens.Gray,r.X,r.Y,r.Width,r.Height);
                for(int i=0;i<=5;i++){var x=lo+(hi-lo)*i/5;var y=ymin+(ymax-ymin)*i/5;g.DrawLine(Pens.Gainsboro,X(x),r.Top,X(x),r.Bottom);g.DrawLine(Pens.Gainsboro,r.Left,Y(y),r.Right,Y(y));g.DrawString(x.ToString("0.#"),form.Font,Brushes.Black,X(x)-12,r.Bottom+4);g.DrawString(y.ToString("0.#"),form.Font,Brushes.Black,12,Y(y)-7);}
                g.DrawString("Outdoor temperature [°C]",form.Font,Brushes.Black,r.Left+r.Width/2-70,r.Bottom+24);
                g.DrawString("Water [°C]",form.Font,Brushes.Black,2,2);
                void Trace(Func<HourlyHeatingCircuitRuntime.StepResult,double> select,Color color,bool dashed){using var pen=new Pen(color,2);if(dashed)pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;g.DrawLines(pen,samples.Select(v=>new PointF(X(v.OutdoorTemperatureCelsius),Y(select(v)))).ToArray());}
                Trace(v=>v.EmitterSupplyTemperatureCelsius,Color.SteelBlue,false);Trace(v=>v.EmitterReturnTemperatureCelsius,Color.IndianRed,false);
                Trace(v=>v.GeneratorRequiredSupplyTemperatureCelsius,Color.Black,true);Trace(v=>v.GeneratorRequiredReturnTemperatureCelsius,Color.Gray,true);
                var chosen=samples[slider.Value];g.DrawLine(Pens.DarkGreen,X(chosen.OutdoorTemperatureCelsius),r.Top,X(chosen.OutdoorTemperatureCelsius),r.Bottom);
            };
            slider.ValueChanged+=(_,_)=>UpdateProbe();plot.Resize+=(_,_)=>plot.Invalidate();
            form.Controls.Add(plot);form.Controls.Add(source);form.Controls.Add(probe);form.Controls.Add(slider);form.Controls.Add(caption);UpdateProbe();form.ShowDialog();
        }
        private void EditSupplyCurve(string service,TemperatureCurveAuthoring.Point[]? initial=null,Action<TemperatureCurveAuthoring.Point[]>? commit=null)
        {
            using var form=new Form{Text=service+" supply temperature curve — configuration only",Width=680,Height=470,StartPosition=FormStartPosition.CenterScreen};
            var caption=new Label{Text="Outdoor / supply temperatures in °C. 2–100 unique points; linear interpolation, endpoint clamp. NOT used by accepted Calculate.",Dock=DockStyle.Top,Height=50};
            var table=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            foreach(var heading in new[]{"Outdoor temperature [°C]","Supply temperature [°C]"})table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=heading,SortMode=DataGridViewColumnSortMode.NotSortable});
            foreach(var pt in initial??_owner.ActiveSupplyCurve(service))table.Rows.Add(pt.OutdoorCelsius.ToString("G17"),pt.SupplyCelsius.ToString("G17"));
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
            var ok=new Button{Text="Validate & save",Width=130};var cancel=new Button{Text="Cancel",Width=90,DialogResult=DialogResult.Cancel};var reset=new Button{Text="Clear curve",Width=100};
            TemperatureCurveAuthoring.Point[]? chosen=null;
            ok.Click+=(_,_)=>{try{table.EndEdit();var points=new List<TemperatureCurveAuthoring.Point>();
                foreach(DataGridViewRow row in table.Rows){if(row.IsNewRow)continue;
                    var x=Convert.ToString(row.Cells[0].Value);var y=Convert.ToString(row.Cells[1].Value);
                    if(string.IsNullOrWhiteSpace(x)&&string.IsNullOrWhiteSpace(y))continue;
                    if(!TemperatureCurveAuthoring.TryNumber(x,out var t)||!TemperatureCurveAuthoring.TryNumber(y,out var ts))throw new ArgumentException("Each row requires two finite numerical temperatures.");
                    points.Add(new(t,ts));}
                chosen=TemperatureCurveAuthoring.Validate(points,service=="Heating");form.DialogResult=DialogResult.OK;
            }catch(ArgumentException ex){MessageBox.Show(ex.Message,"Invalid temperature curve",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            reset.Click+=(_,_)=>{chosen=[];form.DialogResult=DialogResult.OK;};
            bar.Controls.Add(ok);bar.Controls.Add(cancel);bar.Controls.Add(reset);form.Controls.Add(table);form.Controls.Add(caption);form.Controls.Add(bar);form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()==DialogResult.OK&&chosen is not null){if(commit is null)_owner.SetSupplyCurve(service,chosen);else commit(chosen);}
        }
        private void EditGenerationMap(string id,bool cooling)
        {
            var gen=_owner.ActiveGenerationPlant()?.Generators.FirstOrDefault(g=>g.Id==id);
            var old=cooling?gen?.CoolingPerformance:gen?.HeatingPerformance;
            if(old is null)return;
            using var form=new Form{Text=$"Generator {id} · {(cooling?"Cooling EER":"Heating COP")} operating points",
                Width=920,Height=600,StartPosition=FormStartPosition.CenterScreen};
            var caption=new Label{Text="Enter a COMPLETE source/sink temperature grid (at least 2 × 2): " +
                "source °C, sink °C, available kW and COP/EER. No extrapolation or invented values.",
                Dock=DockStyle.Top,Height=48};
            var sourceLabel=new Label{Text="Manufacturer / test reference:",Dock=DockStyle.Top,Height=24};
            var evidence=new TextBox{Text=old.Evidence,Dock=DockStyle.Top};
            var table=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,
                AllowUserToDeleteRows=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            foreach(var heading in new[]{"Source °C","Sink °C","Capacity kW","COP / EER","Rating label"})
                table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=heading,SortMode=DataGridViewColumnSortMode.NotSortable});
            foreach(var point in old.MapPoints??Array.Empty<GeneratorMapPoint>())
                table.Rows.Add(point.SourceCelsius.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    point.SinkCelsius.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    point.AvailableCapacityKw.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    point.CopOrEer.ToString(System.Globalization.CultureInfo.InvariantCulture),point.RatingLabel);
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
            var ok=new Button{Text="Validate & Save",Width=130,DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Cancel",Width=90,DialogResult=DialogResult.Cancel};
            bar.Controls.Add(ok);bar.Controls.Add(cancel);
            form.Controls.Add(table);form.Controls.Add(evidence);form.Controls.Add(sourceLabel);form.Controls.Add(caption);form.Controls.Add(bar);
            form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()!=DialogResult.OK)return;
            try
            {
                table.EndEdit();
                var lines=new List<string>{GeneratorManufacturerPointCsv.Header};
                foreach(DataGridViewRow row in table.Rows)
                {
                    if(row.IsNewRow)continue;
                    var values=Enumerable.Range(0,5).Select(i=>Convert.ToString(row.Cells[i].Value)?.Trim()??"").ToArray();
                    if(values.All(x=>x.Length==0))continue;
                    if(values.Any(x=>x.Length==0||x.Contains(',')))
                        throw new ArgumentException("Each manufacturer point needs five complete comma-free values.");
                    lines.Add(string.Join(",",values));
                }
                var perf=GenerationPlantTableAuthoring.WithMap(old,string.Join("\n",lines),evidence.Text.Trim());
                EditGenerationPerformance(id,cooling,_=>perf);
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"Manufacturer map is incomplete",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }

        private void EditGenerationPlantProperty(string property)
        {
            var plant=_owner.ActiveGenerationPlant();if(plant is null)return;
            void Change(Func<PhysicalGenerationPlant,PhysicalGenerationPlant> fn)=>CommitGeneration(p=>p is null?null:GenerationPlantTableAuthoring.ChangePlant(p,fn));
            if(property=="Arrangement")
            {
                ShowMenu(Enum.GetValues<GeneratorArrangement>().Select(v=>(
                    GenerationPlantTableAuthoring.ArrangementLabel(v),(Action)(()=>ConfigureGenerationArrangement(v)))).ToList());return;
            }
            if(property=="Strategy")
            {
                ShowMenu(Enum.GetValues<GeneratorDispatchStrategy>().Select(v=>(
                    GenerationPlantTableAuthoring.StrategyLabel(v),(Action)(()=>Change(p=>p with {Strategy=v})))).ToList());return;
            }
            if(property=="Priority")
            {
                var values=new[]{GeneratorService.Heating,GeneratorService.Cooling,GeneratorService.Dhw};
                var options=values.SelectMany(a=>values.Where(b=>b!=a)
                    .Select(b=>(new[]{a,b,values.Single(c=>c!=a&&c!=b)}))).ToArray();
                ShowMenu(options.Select(x=>(string.Join(" → ",x.Select(y=>y==GeneratorService.Dhw?"DHW":y.ToString())),
                    (Action)(()=>Change(p=>p with {Priority=x})))).ToList());return;
            }
            if(property=="Primary")
            {
                ShowStringMenu(plant.Generators.Select(g=>g.Id),v=>Change(p=>p with {PrimaryGeneratorId=v}),
                    plant.PrimaryGeneratorId);return;
            }
            if(property=="AdvancedSupply")
            {
                ShowStringMenu(new[]{"True","False"},v=>Change(p=>p with {
                    DemandOptimisedSupplyTemperature=v=="True"}),plant.DemandOptimisedSupplyTemperature.ToString());return;
            }
            if(property is "AdvancedBivalence" or "AdvancedCutout" or "AdvancedMargin")
            {
                double? previous=property switch {"AdvancedBivalence"=>plant.BivalenceOutdoorCelsius,
                    "AdvancedCutout"=>plant.PrimaryCutoutOutdoorCelsius,_=>plant.SupplyTemperatureSafetyMarginKelvin};
                ShowMenu(new List<(string,Action)>{
                    ("Clear optional declaration",()=>Change(p=>property switch{
                        "AdvancedCutout"=>p with {PrimaryCutoutOutdoorCelsius=null},
                        "AdvancedMargin"=>p with {SupplyTemperatureSafetyMarginKelvin=null},
                        _=>p with {BivalenceOutdoorCelsius=null}})),
                    ("Set numerical value…",()=>
                    {
                        if(AskGenerationNumber("Enter "+property+(property=="AdvancedMargin"?" [K]":" [°C]"),previous,out var n))
                            Change(p=>property switch{
                                "AdvancedBivalence"=>p with {BivalenceOutdoorCelsius=n},
                                "AdvancedCutout"=>p with {PrimaryCutoutOutdoorCelsius=n},
                                _=>p with {SupplyTemperatureSafetyMarginKelvin=n}});
                    })});return;
            }
        }

        private void ConfigureGenerationArrangement(GeneratorArrangement arrangement)
        {
            var plant=_owner.ActiveGenerationPlant();if(plant is null)return;
            if(arrangement==GeneratorArrangement.SerialBooster)
            {
                var boosters=plant.Generators.Where(g=>g.Technology==GeneratorTechnology.HeatPump&&
                    g.Services.HasFlag(GeneratorService.Dhw)).ToArray();
                if(boosters.Length==0){MessageBox.Show("Add a DHW heat-pump booster first.");return;}
                ShowStringMenu(boosters.Select(x=>x.Id),boosterId=>
                {
                    var sources=plant.Generators.Where(g=>g.Id!=boosterId&&
                        g.Technology==GeneratorTechnology.HeatPump&&g.Services.HasFlag(GeneratorService.Heating)).ToArray();
                    ShowStringMenu(sources.Select(x=>x.Id),sourceId=>
                    {
                        if(!AskGenerationNumber("Intermediate heat-pump circuit temperature [°C]",null,out var temp))return;
                        CommitGeneration(p=>
                        {
                            if(p is null)return null;
                            var units=p.Generators.Select(g=>g.Id==boosterId?g with {
                                SourceGeneratorId=sourceId,IntermediateSinkCelsius=temp}:
                                g with {SourceGeneratorId=null,IntermediateSinkCelsius=null}).ToArray();
                            return GenerationPlantTableAuthoring.ChangePlant(p,x=>x with {
                                Generators=units,Arrangement=arrangement,PrimaryGeneratorId=null,
                                BivalenceOutdoorCelsius=null,PrimaryCutoutOutdoorCelsius=null});
                        });
                    },null);
                },null);return;
            }
            if(arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel)
            {
                if(plant.Generators.Count<2){MessageBox.Show("Bivalence requires at least two generators.");return;}
                ShowStringMenu(plant.Generators.Select(g=>g.Id),primary=>
                {
                    if(!AskGenerationNumber("Bivalence outdoor temperature [°C]",null,out var b))return;
                    CommitGeneration(p=>p is null?null:GenerationPlantTableAuthoring.ChangePlant(p,x=>x with{
                        Arrangement=arrangement,PrimaryGeneratorId=primary,BivalenceOutdoorCelsius=b,
                        PrimaryCutoutOutdoorCelsius=null,
                        Generators=x.Generators.Select(g=>g with {SourceGeneratorId=null,IntermediateSinkCelsius=null}).ToArray()}));
                },null);return;
            }
            CommitGeneration(p=>p is null?null:GenerationPlantTableAuthoring.ChangePlant(p,x=>x with{
                Arrangement=arrangement,PrimaryGeneratorId=null,BivalenceOutdoorCelsius=null,
                PrimaryCutoutOutdoorCelsius=null,
                Generators=x.Generators.Select(g=>g with {SourceGeneratorId=null,IntermediateSinkCelsius=null}).ToArray()}));
        }

        private void EditDistrictNetworkJson()
        {
            using var dialog=new Form { Text="Zone Manager — District Energy (EN 15316-4-5)",
                Width=950,Height=660,StartPosition=FormStartPosition.CenterScreen };
            var editor=new TextBox {Multiline=true,AcceptsReturn=true,AcceptsTab=true,
                ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,
                Font=new Font(FontFamily.GenericMonospace,10),
                Text=string.IsNullOrWhiteSpace(_owner.DistrictNetworkAuthoringJson)?"[]":_owner.DistrictNetworkAuthoringJson};
            var bar=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
            var accept=new Button {Text="Validate & Save",Width=150,DialogResult=DialogResult.OK};
            var cancel=new Button {Text="Cancel",Width=90,DialogResult=DialogResult.Cancel};
            bar.Controls.Add(accept);bar.Controls.Add(cancel);
            dialog.Controls.Add(editor);dialog.Controls.Add(bar);
            dialog.AcceptButton=accept;dialog.CancelButton=cancel;
            if(dialog.ShowDialog()!=DialogResult.OK)return;
            try {_owner.SetDistrictNetworkAuthoringJson(editor.Text);}
            catch(Exception ex){MessageBox.Show(ex.Message,"District Energy — invalid source",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }

        private void EditAuthoredDhw24h()
        {
            var raw=Prompt("Authored potable draw profile", "24 comma-separated litre values for source hours 1..24 (not energy)", "0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0");
            if(raw is not null)_owner.SetAuthoredDhw24h(raw);
        }
        private void EditStorageHourlyNumeric(string key)
        {
            var (title,initial)=key switch
            {
                "HeatingStorageDensity"=>("Storage Density [kg/L]","0.998"),
                "HeatingStorageHeatCapacity"=>("Storage HeatCapacity [kWh/(kg K)]","0.001163"),
                "HeatingStorageUa"=>("Storage Ua [W/K]","2"),
                "HeatingStorageAmbient"=>("Storage Ambient [°C]","15"),
                "HeatingStorageMinimum"=>("Storage Minimum [°C]","20"),
                "HeatingStorageMaximum"=>("Storage Maximum [°C]","80"),
                "HeatingStorageInitial"=>("Storage Initial [°C]","50"),
                "HeatingStorageTarget"=>("Storage Target [°C]","65"),
                "HeatingStorageSource"=>("Storage Source [°C]","70"),
                "HeatingStorageChargePower"=>("Storage ChargePower [kW]","12"),
                "HeatingStorageDischargePower"=>("Storage DischargePower [kW]","12"),
                "HeatingStorageHxUa"=>("Heat exchanger UA [W/K] — measured or declared","1000"),
                "HeatingStorageHxHotCapacity"=>("Hot loop heat-capacity rate [kW/K] — flow * cp","1"),
                "HeatingStorageHxColdCapacity"=>("Tank loop heat-capacity rate [kW/K] — flow * cp","1"),
                "HeatingDhwInnerVolume"=>("Potable inner tank volume [L] — declared","180"),
                "HeatingDhwInnerDensity"=>("Potable water density [kg/L] — declared","0.998"),
                "HeatingDhwInnerCp"=>("Potable water cp [kWh/(kg K)] — declared","0.001163"),
                "HeatingDhwInnerWallUa"=>("Tank-in-tank partition UA [W/K] — declared","150"),
                "HeatingDhwInnerInitial"=>("Potable inner initial temperature [°C] — declared","55"),
                "HeatingDhwColdInlet"=>("DHW cold-water inlet [°C] — declared","10"),
                "HeatingDhwServiceOutlet"=>("DHW service outlet [°C] — declared","50"),
                _=>("Unknown Storage parameter","0")
            };
            if(TryPromptDouble(title,title,initial,out var value))_owner.SetStorageHourlyNumeric(key,value);
        }
        private void EditEn2Parameter(string key)
        {
            var service=key.StartsWith("Heating",StringComparison.Ordinal)?"Heating":"Cooling";
            var field=key.Substring(service.Length+3);
            switch(field)
            {
                case "Mode":ShowStringMenu(service=="Heating"?new[]{"OFF","PREPARE","HEATING_MONTHLY","HOURLY_PERFORMANCE"}:new[]{"OFF","PREPARE","HOURLY_PERFORMANCE"},v=>_owner.SetEn2Field(service,field,v),null);return;
                case "Method":ShowStringMenu(new[]{"UNDECLARED","MONTHLY_YEARLY","HOURLY"},v=>_owner.SetEn2Field(service,field,v),null);return;
                case "Applicability":ShowStringMenu(new[]{"UNDECLARED","LOW_HEIGHT","LARGE_ROOM"},v=>_owner.SetEn2Field(service,field,v),null);return;
                case "DataBasis":ShowStringMenu(new[]{"UNDECLARED","PRODUCT","NATIONAL_REGIONAL","ANNEX_B_INFORMATIVE"},v=>_owner.SetEn2Field(service,field,v),null);return;
                case "AuxiliaryOwnership":ShowStringMenu(new[]{"UNDECLARED","EN15316_2","EXTERNAL","NONE"},v=>_owner.SetEn2Field(service,field,v),null);return;
                case "DeclaredTemperatureVariationK":
                    ShowMenu(new[]{("Reset to undeclared",(Action)(()=>_owner.SetEn2Variation(service,null))),
                        (service=="Heating"?"Enter nonnegative heating variation [K]":"Enter nonpositive cooling variation [K]",(Action)(()=>{
                            if(TryPromptDouble("EN 15316-2",service=="Heating"?"Heating variation, >=0 K":"Cooling variation, <=0 K", "",out var value))
                                _owner.SetEn2Variation(service,value);
                        }))});return;
                default:
                    ShowMenu(new[]{("Reset to undeclared",(Action)(()=>_owner.SetEn2Field(service,field,""))),
                        ("Enter source-backed field…",(Action)(()=>{
                            var title=field=="RoomHeightByZone"?"zoneId|heightMetres;zoneId|heightMetres (exact 4 m needs chosen branch)":
                                field=="AuthorityReference"?"Full source reference (use INFORMATIVE for Annex B)":
                                "EN 15316-2 source-backed "+field;
                            var raw=Prompt("EN 15316-2 Stage 4A",title,"");
                            if(raw is not null)_owner.SetEn2Field(service,field,raw.Trim());
                        }))});return;
            }
        }
        private void EditEmitterPower(string key)
        {
            var service=key.StartsWith("Heating",StringComparison.Ordinal)?"Heating":"Cooling";
            // Only one rated-power value is authored. Unit conversion is performed
            // from zone/active-surface area at the (future) physical binding, never
            // as a contradictory second independent UI input.
            var actions=new List<(string Label,Action Action)>{
                ("Reset rated power to Not specified",()=>_owner.SetEmitterPower(service,null,"W")),
                ("Set rated power [W]…",()=>{
                    if(TryPromptDouble("Emitter rated thermal power","Rated output [W] (0 = disabled emitter in this zone; equipment remains in building)",_owner.EmitterPowerInitialForEditor(service,"W"),out var value,v=>v>=0))
                        _owner.SetEmitterPower(service,value,"W");
                }),
                ("Set power density [W/m²]…",()=>{
                    if(TryPromptDouble("Emitter power density","Rated output per active emitter area [W/m²]; for radiators, floor area",_owner.EmitterPowerInitialForEditor(service,"W_M2"),out var value,v=>v>=0))
                        _owner.SetEmitterPower(service,value,"W_M2");
                })};
            if(service=="Cooling")actions.Add(("Set Cooling to Not installed (retain draft settings)",()=>_owner.SetSystemService("Cooling","NOT_INSTALLED")));
            ShowMenu(actions);
        }
        private void EditEmitterReference(string key)
        {
            var service=key.StartsWith("Heating",StringComparison.Ordinal)?"Heating":"Cooling";
            ShowMenu(new[]{
                ("Use reference template",(Action)(()=>_owner.ResetEmitterReference(service))),
                ("Enter reference temperatures…",(Action)(()=>{
                    var raw=Prompt(service+" emitter reference","Supply / return / room [°C], e.g. 75/65/20 or 16/19/26",
                        service=="Heating"?"75/65/20":"16/19/26");
                    if(raw is not null)_owner.SetEmitterReference(service,raw);
                }))});
        }
        private void EditEmitterNumeric(string key)
        {
            var (title,_)=key.EndsWith("Exponent",StringComparison.Ordinal)?("Emitter exponent n","1.30"):
                key.EndsWith("Convective",StringComparison.Ordinal)?("Convective heat fraction [%]","70"):
                key.EndsWith("PBand",StringComparison.Ordinal)?("Proportional band [K]","2"):
                key.EndsWith("IntegralMinutes",StringComparison.Ordinal)?("Integral time [minutes]","15"):
                ("Switching hysteresis [K]","0.5");
            ShowMenu(new[]{
                ("Reset to default / Not declared",(Action)(()=>_owner.SetEmitterNumeric(key,null))),
                ("Set value…",(Action)(()=>{
                    if(TryPromptDouble(title,title,CurrentNumericText(key.StartsWith("Heating")?"Heating":"Cooling","Emission",key),out var value,
                        v=>key.EndsWith("Convective")?v>=0&&v<=100:v>0&&v<=10000))_owner.SetEmitterNumeric(key,value);
                }))});
        }

        private void EditHeatingC4Numeric(string key)
        {
            var (title,initial)=key switch
            {
                "HeatingC4NominalPower"=>("Manufacturer nominal emitter thermal power Φn [kW]",""),
                "HeatingC4MeanDelta"=>("Nominal arithmetic mean water-to-room ΔTn [K]",""),
                "HeatingC4WaterDelta"=>("Nominal supply-return δTn [K]",""),
                "HeatingC4Exponent"=>("Manufacturer rated emission exponent n [dimensionless]",""),
                "HeatingC4VolumetricHeatCapacity"=>("Declared water volumetric heat capacity ρcp [kWh/(m³ K)]",""),
                "HeatingC4MaximumFlow"=>("Maximum allowed emitter flow temperature [°C]",""),
                _=>("Target ON duty fraction (0..1]",""),
            };
            if(TryPromptDouble(title,title,initial,out var value))_owner.SetHeatingC4Numeric(key,value);
        }
        private void EditCoolingCircuitNumeric(string key)
        {
            var (title,_)=key switch
            {
                "CoolingDistributionLength"=>("Cooling distribution pipe length [m]","10"),
                "CoolingRiserLength"=>("Cooling riser pipe length [m]","10"),
                "CoolingBranchLength"=>("Cooling branch pipe length [m]","10"),
                "CoolingFlowDesign"=>("Design cooling supply temperature [°C]","16"),
                "CoolingReturnDesign"=>("Design cooling return temperature [°C]","19"),
                _=>("Cooling external pipe ambient [°C]","24")
            };
            if(TryPromptDouble(title,title,CurrentNumericText("Cooling","Distribution",key),out var value,
                v=>_owner.CanEditCircuitNumeric(key,v)))_owner.SetCoolingCircuitNumeric(key,value);
        }
        private void EditHeatingCircuitNumeric(string key)
        {
            var (title,_)=key switch
            {
                "HeatingDistributionLength"=>("Heating distribution pipe total length [m]","10"),
                "HeatingRiserLength"=>("Heating riser pipe total length [m]","10"),
                "HeatingBranchLength"=>("Heating branch pipe total length [m]","10"),
                "HeatingFlowDesign"=>("Design heating supply temperature [°C]","40"),
                "HeatingReturnDesign"=>("Design heating return temperature [°C]","30"),
                "HeatingCurveIndoor"=>("Hourly heating indoor design temperature [°C]","20"),
                "HeatingCurveOutdoorDesign"=>("Hourly outdoor design temperature [°C]","-12"),
                "HeatingCurveLimit"=>("Hourly heating limit outdoor temperature [°C]","16"),
                _=>("External pipe ambient temperature [°C]; declared constant (research model)","10")
            };
            if(TryPromptDouble(title,title,CurrentNumericText("Heating","Distribution",key),out var value,
                v=>_owner.CanEditCircuitNumeric(key,v)))_owner.SetHeatingCircuitNumeric(key,value);
        }
        private void EditHeatingNumeric(string key)
        {
            var title=key switch
            {
                "HeatingGeneratorMaxAvailable"=>"Maximum available heating generator thermal power [kW] at declared design point",
                "HeatingGeneratorEfficiency"=>"Heating generator efficiency (0..1.20, lower heating value)",
                "HeatingHeatPumpF0"=>"H5056 Table 41 heat pump quality factor f0 (0..1)",
                _=>"Heating storage volume [litres]"
            };
            var initial=CurrentNumericText("Heating",key=="HeatingStorageVolume"?"Storage":"Generation",key);
            if(TryPromptDouble(title,title,initial,out var value,v=>v>0&&(key!="HeatingGeneratorEfficiency"||v<=1.20)&&(key!="HeatingHeatPumpF0"||v<=1)))_owner.SetHeatingNumeric(key,value);
        }
        private void ShowAirtightnessMenu()
        {
            ShowMenu(new List<(string Label,Action Action)>
            {
                ("Edit building n50 [1/h]", () =>
                {
                    var initial = _owner.BuildingN50Override?.ToString("0.###") ?? "1.0";
                    var raw = Prompt("Building airtightness (n50)", "n50 [1/h], > 0", initial);
                    if(raw is not null && (double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out var value)
                        || double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out value)) && double.IsFinite(value) && value>0)
                        _owner.SetBuildingN50(value);
                }),
                ("Reset n50 to normative/provider default", () => _owner.SetBuildingN50(null))
            });
        }

        private void ShowLightingEquipmentMenu(string key)
        {
            var c=_owner.ActiveLightingConfiguration();
            if(key=="Luminaire")
                ShowStringMenu(Enum.GetNames<H5059LuminaireType>(), token => _owner.SetLightingParameter("Luminaire",token),c?.Luminaire);
            else
                ShowStringMenu(Enum.GetNames<H5059LampType>(), token => _owner.SetLightingParameter("Lamp",token),c?.Lamp);
        }
        private void ShowLightingControlMenu(string key)
        {
            var c=_owner.ActiveLightingConfiguration();
            if(key=="Occupancy")
                ShowStringMenu(Enum.GetNames<H5059OccupancyControl>(), token => _owner.SetLightingParameter("Occupancy",token),c?.Occupancy);
            else
                ShowStringMenu(Enum.GetNames<H5059ConstantLightSystem>(), token => _owner.SetLightingParameter("Constant",token),c?.Constant);
        }
        private void EditLightingDeskModel()
        {
            // No invisible default coefficient or uncalibrated watts-to-lux conversion.
            using var dialog=new Form {Text="Lighting · desk illuminance & luminaire calibration (source required)",
                Width=880,Height=520,StartPosition=FormStartPosition.CenterScreen};
            var editor=new TextBox {Multiline=true,AcceptsReturn=true,AcceptsTab=true,
                ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,
                Font=new Font(FontFamily.GenericMonospace,10),Text=_owner.ActiveLightingDeskModelJson()??string.Empty};
            var bar=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft};
            var save=new Button {Text="Validate & Save",Width=150,DialogResult=DialogResult.OK};
            var cancel=new Button {Text="Cancel",Width=90,DialogResult=DialogResult.Cancel};
            bar.Controls.Add(save);bar.Controls.Add(cancel);dialog.Controls.Add(editor);dialog.Controls.Add(bar);
            dialog.AcceptButton=save;dialog.CancelButton=cancel;
            if(dialog.ShowDialog()!=DialogResult.OK)return;
            try{_owner.SetLightingDeskModelJson(editor.Text);}
            catch(Exception ex){MessageBox.Show(ex.Message,"Invalid source-calibrated daylight model",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }

        private void EditLightingPower()
        {
            var light=_owner.ActiveLightingConfiguration();if(light is null)return;
            if(TryPromptDouble("Lighting equipment","Connected lighting power [W/m²]",light.Value.Power?.ToString("0.###") ?? "10",out var power)&&double.IsFinite(power)&&power>0)
                _owner.SetLightingPower(power);
        }

        private void DrawSystemsServiceWorkspace(Graphics g, Brush text, Font font, Font small, float x, float width)
        {
            _systemsSectionRows.Clear();
            _systemsActionRows.Clear();
            _systemsDetailsRows.Clear();
            _systemsDetailMode=_systemsSearchButton=RectangleF.Empty;
            _systemsTemplateEdit = _systemsTemplateDetails = _systemsAirtightnessEdit = _systemsControlEdit = RectangleF.Empty;
            var workspace=_owner.SystemsWorkspace;
            var active=_owner.ActiveSystemBinding();
            var top=_panel.Y+65;
            g.DrawString(workspace.ToUpperInvariant()+" · EQUIPMENT & CONTROLS",font,text,x,top);
            top+=23;
            if(workspace=="Building")
            {
                DrawBuildingCards(g,text,font,small,x,width,top);return;
            }
            if(workspace=="District")
            {
                // Human-readable frozen contract overview. No supplier factor or meter is invented.
                var networks=_owner.DistrictNetworkOverview();
                _systemsTemplateEdit=new RectangleF(x,top,Math.Min(330f,width*.64f),26);
                _systemsTemplateDetails=new RectangleF(_systemsTemplateEdit.Right+7,top,Math.Min(150f,Math.Max(70f,width-_systemsTemplateEdit.Width-10)),26);
                Button(g,font,text,_systemsTemplateEdit,"Edit verified network contracts…");
                Button(g,font,text,_systemsTemplateDetails,"Required inputs");
                top+=38;
                g.DrawString(networks.Count==0?"No district supplier defined · connection is not assumed"
                    :$"{networks.Count} verified district source contract(s)",font,text,x,top);top+=30;
                foreach(var network in networks.Take(5))
                {
                    var r=new RectangleF(x,top,Math.Max(320f,width-24),62);
                    g.FillRectangle(Brushes.WhiteSmoke,r);g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);
                    g.DrawString(Trim(network.Carrier+" · "+network.Supplier,95),font,text,r.X+8,r.Y+5);
                    g.DrawString(Trim("Meter: "+network.Meter+" · Network: "+network.Boundary,132),small,text,r.X+8,r.Y+25);
                    g.DrawString(Trim("Evidence: "+network.Evidence,132),small,Brushes.DimGray,r.X+8,r.Y+43);
                    top+=68;
                }
                if(networks.Count>5){g.DrawString($"+ {networks.Count-5} more in verified contracts",small,text,x,top);top+=23;}
                top+=8;
                g.DrawString("Building meter receipts: EPB Model · not duplicated in Zone Manager",small,text,x,top);top+=25;
                g.DrawString("District cooling: national H5050 accounting remains HOLD",small,Brushes.DarkRed,x,top);
                return;
            }
            var detailsWidth=Math.Min(165f,Math.Max(108f,width*.26f));
            var templateWidth=Math.Min(420f,Math.Max(180f,width-detailsWidth-17f));
            if(_owner.CanonicalZoneService(workspace))
            {
                _systemsTemplateEdit=_systemsTemplateDetails=RectangleF.Empty;
                g.DrawString("Zone service authority · plant equipment edited in Building; demand in Functional.",small,Brushes.DimGray,x,top);top+=25;
            }
            else if(workspace=="Building")
            {
                _systemsTemplateEdit=_systemsTemplateDetails=RectangleF.Empty;
                g.DrawString("One physical ID per asset · edits persist building-wide; Set selection does not copy equipment.",
                    small,Brushes.DimGray,x,top);
                top+=25;
            }
            else
            {
                _systemsTemplateEdit=new RectangleF(x,top,templateWidth,24);
                _systemsTemplateDetails=new RectangleF(_systemsTemplateEdit.Right+7f,top,Math.Max(90f,Math.Min(detailsWidth,width-templateWidth-10f)),24);
                Button(g,font,text,_systemsTemplateEdit,
                    "Legacy "+workspace.ToLowerInvariant()+" preset: "+Trim(_owner.ActiveWorkspaceTemplate(),28));
                Button(g,font,text,_systemsTemplateDetails,"Template details…");
                top+=29;
                g.DrawString("System Set: "+(active is null?"No active set":active.Value.IsDefault?"Default · editable project baseline":"Project override"),small,Brushes.Gray,x,top);
                top+=19;
            }
            var missing=!_owner.CanonicalZoneService(workspace)&&BasicWorkspaceIsNotInstalled(workspace,_owner.ActiveSystemState());
            // Disabled service means zero available thermal capacity; the unified
            // hourly solver has no separate ideal-load policy selection.
            var draftPresent=_owner._plan?.EquipmentAdmissionSnapshot is {HasDraft:true};
            var statusText=_owner.CanonicalZoneService(workspace)?"Resolved monthly physical authority · unsupported topology changes are not offered":missing
                ? draftPresent ? "Not installed · retained draft equipment requires review in Calculation scope"
                : "Not installed · available thermal capacity = 0 W"
                : workspace=="Lighting" && _owner.ActiveLightingConfiguration() is { Method: "INHERIT" }
                    ? "Lighting inherits Functional profile / provider · select method to override"
                    : _systemsShowAllParameters?"Advanced: complete source parameters, technical devices and normative provenance"
                    :"System overview · open a dedicated editor to change properties";
            if(draftPresent){g.DrawString(statusText,small,missing?Brushes.DarkRed:Brushes.DimGray,x,top);top+=22;}
            _systemsExpandAll=new RectangleF(x,top,92,18);
            _systemsCollapseAll=new RectangleF(x+98,top,98,18);
            _systemsExpandAll=_systemsCollapseAll=RectangleF.Empty;
            _systemsResetAll=workspace!="Building"&&!_owner.CanonicalZoneService(workspace)&&_owner.ActiveSystemBinding() is not null
                ?new RectangleF(x+204,top,152,18):RectangleF.Empty;
            if(!_systemsResetAll.IsEmpty){_systemsResetAll=new RectangleF(x,top+23f,152,18);Button(g,small,text,_systemsResetAll,"Reset scalar overrides");}
            // Keep Basic / Advanced and search usable on narrower Rhino canvases.
            _systemsDetailMode=new RectangleF(x,top,145f,18f);
            Button(g,small,text,_systemsDetailMode,"Technical details…");
            _systemsSearchButton=new RectangleF(x+152f,top,Math.Max(90f,Math.Min(190f,width-155f)),18f);
            Button(g,small,text,_systemsSearchButton,
                string.IsNullOrWhiteSpace(_systemsSearchText)?"Find setting…":"Find: "+Trim(_systemsSearchText,17));
            top+=!_systemsResetAll.IsEmpty?46f:24f;
            g.DrawString(!string.IsNullOrWhiteSpace(_systemsSearchText)
                ?"Search covers both Basic and Advanced · clear query to restore view"
                :_systemsShowAllParameters?"Advanced · full physical/normative contract · Info shows evidence and formula"
                :workspace is "Heating" or "Cooling"?"Select a rated capacity cell to edit · current capacity is an hourly ceiling":"Open an equipment editor · technical details remain accessible",
                small,Brushes.DimGray,x,top+2);
            top+=22;
            _systemsViewport=new RectangleF(x,top,Math.Max(300f,width-18f),Math.Max(40f,_panel.Bottom-top-47f));
            using(var bg=new SolidBrush(Color.FromArgb(252,252,252))) g.FillRectangle(bg,_systemsViewport);
            g.DrawRectangle(Pens.Gainsboro,_systemsViewport.X,_systemsViewport.Y,_systemsViewport.Width,_systemsViewport.Height);
            var sections=SystemsSections(workspace)
                .Where(section=>workspace!="Ventilation"||section.Name!="System"||!string.IsNullOrWhiteSpace(_systemsSearchText))
                .Where(section=>((workspace is not ("Heating" or "Cooling")&&!string.IsNullOrWhiteSpace(_systemsSearchText))||ShowBasicSystemSection(workspace,section.Name)) && CompactEquipmentRows(workspace,section.Name).Count>0)
                .ToArray();
            if(_systemsInitializedWorkspaces.Add(workspace))
                foreach(var section in sections) _systemsExpandedSections.Add(SystemsSectionKey(workspace,section.Name));
            // Keep the first-use expansion stable across Basic/Advanced, Set
            // changes and service deactivation. Do not hide the policy when the
            // last draft item disappears after a recomputation.
            if(sections.Any(section=>section.Name=="Calculation scope"))
            {
                if(_scopeShownWorkspaces.Add(workspace))_systemsExpandedSections.Add(SystemsSectionKey(workspace,"Calculation scope"));
            }
            else _scopeShownWorkspaces.Remove(workspace);
            // Readable three-data-column editor; the technical columns moved to Info.
            bool emitterTable=workspace is "Heating" or "Cooling";
            var fractions=emitterTable?new[]{.30f,.40f,.17f,.13f}:new[]{.38f,.42f,.12f,.08f};
            var headings=emitterTable?new[]{"Zone","Emitter / terminal","Rated [W]","W/m²"}:new[]{"Equipment / editor","Current configuration","",""};
            var tableLeft=_systemsViewport.X+5f;
            var tableWidth=_systemsViewport.Width-10f;
            var headerY=_systemsViewport.Y+3f;
            using(var fill=new SolidBrush(Color.FromArgb(230,235,241)))
                g.FillRectangle(fill,new RectangleF(tableLeft,headerY,tableWidth,27f));
            var headerX=tableLeft;
            for(var i=0;i<headings.Length;i++)
            {
                var cellW=tableWidth*fractions[i];
                g.DrawString(headings[i],small,Brushes.Black,new RectangleF(headerX+4,headerY+5,cellW-8,18),
                    new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap});
                headerX+=cellW;
            }
            const float sectionHeight=34f;
            const float rowHeight=28f;
            const float rowStride=30f;
            float required=36f;
            foreach(var section in sections)
            {
                var count=CompactEquipmentRows(workspace,section.Name).Count;var flat=count<=1||section.Name=="Zone emitters";
                if(!flat)required+=sectionHeight;
                if(!flat&&!_systemsExpandedSections.Contains(SystemsSectionKey(workspace,section.Name)))continue;
                required+=Math.Max(1,count)*rowStride+7f;
            }
            _systemsContentHeight=required;
            _systemsScrollOffset=Math.Clamp(_systemsScrollOffset,0f,Math.Max(0f,required-_systemsViewport.Height));
            var saved=g.Save();g.SetClip(_systemsViewport);
            float cy=36f;
            bool Visible(RectangleF r)=>r.Bottom>_systemsViewport.Top&&r.Top<_systemsViewport.Bottom;
            foreach(var section in sections)
            {
                var sectionKey=SystemsSectionKey(workspace,section.Name);
                var actions=CompactEquipmentRows(workspace,section.Name);var flat=actions.Count<=1||section.Name=="Zone emitters";
                var expanded=flat||_systemsExpandedSections.Contains(sectionKey);
                var head=new RectangleF(_systemsViewport.X+2,_systemsViewport.Y+cy-_systemsScrollOffset,_systemsViewport.Width-4,31f);
                if(!flat&&Visible(head))
                {
                    using var b=new SolidBrush(Color.FromArgb(236,240,244));g.FillRectangle(b,head);
                    g.DrawRectangle(Pens.Gainsboro,head.X,head.Y,head.Width,head.Height);
                    g.DrawString(expanded?"▼":"▶",small,text,head.X+5,head.Y+3);
                    var suffix=string.Empty;
                    var headerLabel=FriendlySystemSection(workspace,section.Name)+suffix;
                    g.DrawString(Trim(headerLabel,72)+(section.Editable?string.Empty:" · read-only"),font,
                        section.Editable?text:Brushes.Gray,head.X+23,head.Y+3);
                    g.DrawString(Trim(section.Description,110),small,Brushes.DimGray,
                        new RectangleF(head.X+24,head.Y+16,Math.Max(100f,head.Width-32f),14),
                        new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap});
                    _systemsSectionRows.Add((RectangleF.Intersect(head,_systemsViewport),section.Name));
                }
                if(!flat)cy+=sectionHeight;
                if(!expanded)continue;
                foreach(var action in actions)
                {
                    var r=new RectangleF(_systemsViewport.X+5,_systemsViewport.Y+cy-_systemsScrollOffset,_systemsViewport.Width-10,rowHeight);
                    if(Visible(r))
                    {
                        using var b=new SolidBrush(action.Editable?Color.White:Color.FromArgb(248,249,250));
                        g.FillRectangle(b,r);g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);
                        var pWidth=r.Width*fractions[0];
                        var vWidth=r.Width*fractions[1];
                        var sWidth=r.Width*fractions[2];
                        var infoX=r.X+pWidth+vWidth+sWidth;
                        using var wrap=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center};
                        g.DrawString(action.Parameter,font,action.Editable?text:Brushes.DimGray,
                            new RectangleF(r.X+8,r.Y+3,pWidth-15,r.Height-6),wrap);
                        var displayed=action.Property is {} pv?$"{pv.Effective}  |  Auto {pv.Auto}  |  Override {pv.Override}":action.Effective;
                        if(action.Key.StartsWith(EquipmentActionKeys.ZoneEmitterPrefix,StringComparison.Ordinal)&&action.Origin=="LOCAL")displayed+=" …";
                        g.DrawString(displayed,font,action.Editable?text:Brushes.DimGray,
                            new RectangleF(r.X+pWidth+8,r.Y+3,vWidth-15,r.Height-6),wrap);
                        if(action.Key.StartsWith(EquipmentActionKeys.ZoneEmitterPrefix,StringComparison.Ordinal))
                        {
                            g.DrawString(action.Value,small,action.Editable?text:Brushes.DimGray,new RectangleF(r.X+pWidth+vWidth+5,r.Y+3,sWidth-10,r.Height-6),wrap);
                            g.DrawString(action.Calculation,small,Brushes.DimGray,new RectangleF(infoX+3,r.Y+3,r.Right-infoX-6,r.Height-6),wrap);
                            g.DrawLine(Pens.Gainsboro,r.X+pWidth,r.Y,r.X+pWidth,r.Bottom);g.DrawLine(Pens.Gainsboro,r.X+pWidth+vWidth,r.Y,r.X+pWidth+vWidth,r.Bottom);g.DrawLine(Pens.Gainsboro,infoX,r.Y,infoX,r.Bottom);
                            if(action.Origin=="LOCAL")_systemsActionRows.Add((RectangleF.Intersect(new RectangleF(r.X+pWidth,r.Y,vWidth,r.Height),_systemsViewport),()=>OpenEmitter(workspace,action.Source)));
                            if(action.Editable)_systemsActionRows.Add((RectangleF.Intersect(new RectangleF(r.X+pWidth+vWidth,r.Y,sWidth,r.Height),_systemsViewport),action.Execute));
                            cy+=rowStride;continue;
                        }
                        var status=action.Property?.Status??SystemValueStatus(action);
                        if(!flat||section.Name=="Calculation scope")g.DrawString(status,small,action.Origin=="OVERRIDE"?Brushes.DarkBlue:Brushes.DimGray,
                            new RectangleF(r.X+pWidth+vWidth+5,r.Y+3,sWidth-10,r.Height-6),wrap);
                        g.DrawLine(Pens.Gainsboro,r.X+pWidth,r.Y,r.X+pWidth,r.Bottom);
                        g.DrawLine(Pens.Gainsboro,r.X+pWidth+vWidth,r.Y,r.X+pWidth+vWidth,r.Bottom);
                        g.DrawLine(Pens.Gainsboro,infoX,r.Y,infoX,r.Bottom);
                        var infoRect=new RectangleF(infoX+2,r.Y+3,Math.Max(0f,r.Right-infoX-4),r.Height-6);
                        if(!flat||section.Name=="Calculation scope"){
                            using(var infoBg=new SolidBrush(Color.FromArgb(239,243,248)))g.FillRectangle(infoBg,infoRect);
                            g.DrawString("Info",small,Brushes.DarkSlateGray,infoRect,wrap);
                            _systemsDetailsRows.Add((RectangleF.Intersect(infoRect,_systemsViewport),action));
                        }
                        if(action.Editable)
                        {
                            var editRect=new RectangleF(r.X,r.Y,Math.Max(0f,infoX-r.X),r.Height);
                            _systemsActionRows.Add((RectangleF.Intersect(editRect,_systemsViewport),action.Execute));
                        }
                    }
                    cy+=rowStride;
                }
                if(actions.Count==0)cy+=rowStride;
                cy+=7f;
            }
            g.Restore(saved);
            _systemsContentHeight=Math.Max(_systemsContentHeight,cy+4f);
            _systemsScrollTrack=new RectangleF(_systemsViewport.Right+3,_systemsViewport.Y,11,_systemsViewport.Height);
            g.FillRectangle(Brushes.WhiteSmoke,_systemsScrollTrack);
            g.DrawRectangle(Pens.Gainsboro,_systemsScrollTrack.X,_systemsScrollTrack.Y,_systemsScrollTrack.Width,_systemsScrollTrack.Height);
            _systemsScrollThumb=RectangleF.Empty;
            if(_systemsContentHeight>_systemsViewport.Height+1f)
            {
                var thumbH=Math.Max(28f,_systemsScrollTrack.Height*_systemsViewport.Height/_systemsContentHeight);
                var travel=Math.Max(1f,_systemsScrollTrack.Height-thumbH);
                var thumbTop=_systemsScrollTrack.Top+travel*_systemsScrollOffset/Math.Max(1f,_systemsContentHeight-_systemsViewport.Height);
                _systemsScrollThumb=new RectangleF(_systemsScrollTrack.X+1,thumbTop,_systemsScrollTrack.Width-2,thumbH);
                g.FillRectangle(Brushes.Silver,_systemsScrollThumb);
            }
            g.DrawString(Trim(_owner.ActiveSystemWorkspaceStatus,125),small,Brushes.DimGray,x,_panel.Bottom-36);
            g.DrawString(workspace=="Building"
                ?"Open a building equipment editor; unavailable overrides remain read-only."
                :"Zone-owned emitter/settings; shared plant and circuits are edited in Building.",
                small,Brushes.DimGray,x,_panel.Bottom-20);
        }

        private void DrawBuildingCards(Graphics g,Brush text,Font font,Font small,float x,float width,float top)
        {
            _systemsExpandAll=_systemsCollapseAll=_systemsResetAll=_systemsSearchButton=RectangleF.Empty;
            _systemsDetailMode=new RectangleF(x,top,145f,20f);Button(g,small,text,_systemsDetailMode,"Technical details…");top+=28f;
            var plan=_owner._plan;var seed=_owner.InstalledMonthlyEquipmentEditSeed();
            var sections=new[]{("Generation","Generation"),("Distribution","Distribution"),("Storage","Storage"),("Air handling units","AHU"),("Renewables","Renewables")};
            var blocks=sections.Select(section=>(section.Item1,section.Item2,Rows:BuildingWorkspace.Summary(plan,section.Item2,seed))).ToArray();
            float Height(int n)=>29f+Math.Max(1,Math.Min(3,n)+(n>3?1:0))*18f;
            _systemsViewport=new RectangleF(x,top,Math.Max(300f,width-18f),Math.Max(40f,_panel.Bottom-top-22f));
            _systemsContentHeight=blocks.Sum(b=>Height(b.Rows.Count)+4f)+(plan?.EquipmentAdmissionSnapshot?.HasDraft==true?30f:0f);
            _systemsScrollOffset=Math.Clamp(_systemsScrollOffset,0f,Math.Max(0f,_systemsContentHeight-_systemsViewport.Height));
            var state=g.Save();g.SetClip(_systemsViewport);float y=top-_systemsScrollOffset;
            if(plan?.EquipmentAdmissionSnapshot?.HasDraft==true){g.DrawString("Calculation scope requires review — see Technical details",small,Brushes.DarkRed,x+5,y+5);y+=30;}
            foreach(var block in blocks){
                var height=Height(block.Rows.Count);var rect=new RectangleF(x+2,y,_systemsViewport.Width-4,height);
                if(rect.Bottom>_systemsViewport.Top&&rect.Top<_systemsViewport.Bottom){
                    g.FillRectangle(Brushes.White,rect);g.DrawRectangle(Pens.Gainsboro,rect.X,rect.Y,rect.Width,rect.Height);
                    g.DrawString(block.Item1,font,text,rect.X+8,rect.Y+5);g.DrawString("Open ›",small,Brushes.DimGray,rect.Right-55,rect.Y+6);
                    using var format=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
                    int i=0;foreach(var row in block.Rows.Take(3)){
                        g.DrawString(row.Item+"  ·  "+row.Configuration,small,Brushes.DimGray,new RectangleF(rect.X+10,rect.Y+25+i*18,rect.Width-20,17),format);i++;}
                    if(i==0)g.DrawString(plan is {IsPlaceholder:false}?"No resolved equipment":"Resolve model first",small,Brushes.DimGray,rect.X+10,rect.Y+25);
                    else if(block.Rows.Count>3)g.DrawString("+ "+(block.Rows.Count-3)+" more",small,Brushes.DimGray,rect.X+10,rect.Y+25+i*18);
                    var target=block.Item2;_systemsActionRows.Add((RectangleF.Intersect(rect,_systemsViewport),()=>OpenBuilding(target)));
                }
                y+=height+4;
            }
            g.Restore(state);_systemsScrollTrack=new RectangleF(_systemsViewport.Right+3,_systemsViewport.Y,11,_systemsViewport.Height);g.FillRectangle(Brushes.WhiteSmoke,_systemsScrollTrack);_systemsScrollThumb=RectangleF.Empty;
            if(_systemsContentHeight>_systemsViewport.Height+1){var h=Math.Max(28f,_systemsScrollTrack.Height*_systemsViewport.Height/_systemsContentHeight);var offset=(_systemsScrollTrack.Height-h)*_systemsScrollOffset/Math.Max(1f,_systemsContentHeight-_systemsViewport.Height);_systemsScrollThumb=new RectangleF(_systemsScrollTrack.X+1,_systemsScrollTrack.Y+offset,_systemsScrollTrack.Width-2,h);g.FillRectangle(Brushes.Silver,_systemsScrollThumb);}
        }

        private GH_ObjectResponse? HandleSystemsWorkspaceMouseDown(GH_Canvas canvas, PointF p)
        {
            if(!_owner.SystemMode)return null;
            foreach(var tab in _systemsTabs)
                if(tab.Value.Contains(p))
                {
                    if(_owner.SystemsWorkspace!=tab.Key) _systemsScrollOffset=0f;
                    _owner.SetSystemsWorkspace(tab.Key);
                    canvas.Refresh();return GH_ObjectResponse.Handled;
                }
            if(_owner.SystemsWorkspace=="Assignments")return null;
            if(_systemsTemplateDetails.Contains(p))
            {
                if(_owner.SystemsWorkspace=="District")
                {
                    MessageBox.Show("Supply data must be a JSON array of complete En15316Part45DistrictAuthoring records. Each needs supplier, physical network and building meter IDs, national choice sheet, methods, evidence period, external devices and sourced input factors. Use ZONE_MANAGER: provenance. No factors or monthly readings are auto-filled. District cooling H5050 carrier remains blocked.","EN 15316-4-5 authoring",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
                else if(_owner.SystemsWorkspace=="Ventilation")ShowVentilationTemplateMenu();
                else if(_owner.SystemsWorkspace is "Heating" or "Cooling")ShowPresetDetailsMenu();
                else ShowCapabilityMenu(new[]{("Template is provider-owned",false,"DHW/Lighting template configuration is resolved by the selected provider or system method.",(Action)(()=>{}))});
                return GH_ObjectResponse.Handled;
            }
            if(_systemsTemplateEdit.Contains(p))
            {
                var w=_owner.SystemsWorkspace;
                if(w=="District")EditDistrictNetworkJson();
                else if(w is "Heating" or "Cooling" or "Ventilation")
                    ShowServiceMenu(w,w=="Heating"?SystemPresetCatalog.HeatingIds:w=="Cooling"?SystemPresetCatalog.CoolingIds:SystemPresetCatalog.VentilationIds);
                else if(w=="DHW")ShowDhwMenu();
                else if(w=="Lighting")ShowLightingSectionMenu("Energy & Method");
                return GH_ObjectResponse.Handled;
            }
            if(_systemsResetAll.Contains(p))
            {
                _owner.ResetAllSystemOverrides();canvas.Refresh();return GH_ObjectResponse.Handled;
            }
            if(_systemsExpandAll.Contains(p))
            {
                foreach(var section in SystemsSections(_owner.SystemsWorkspace))_systemsExpandedSections.Add(SystemsSectionKey(_owner.SystemsWorkspace,section.Name));
                _systemsScrollOffset=0f;canvas.Refresh();return GH_ObjectResponse.Handled;
            }
            if(_systemsCollapseAll.Contains(p))
            {
                foreach(var section in SystemsSections(_owner.SystemsWorkspace))_systemsExpandedSections.Remove(SystemsSectionKey(_owner.SystemsWorkspace,section.Name));
                _systemsScrollOffset=0f;canvas.Refresh();return GH_ObjectResponse.Handled;
            }
            if(_systemsDetailMode.Contains(p))
            {
                OpenPropertyWindow(_owner.SystemsWorkspace+" — Technical details",SystemsSections(_owner.SystemsWorkspace).Select(x=>(_owner.SystemsWorkspace,x.Name)),true);
                _systemsScrollOffset=0f;canvas.Refresh();return GH_ObjectResponse.Handled;
            }
            if(_systemsSearchButton.Contains(p))
            {
                var query=Prompt("Zone Manager — Find system parameter",
                    "Search full name, value, calculation or template. Clear text to show all.",_systemsSearchText);
                if(query is not null)
                {
                    _systemsSearchText=query.Trim();
                    if(_systemsSearchText.Length>0)
                        foreach(var section in SystemsSections(_owner.SystemsWorkspace))
                            _systemsExpandedSections.Add(SystemsSectionKey(_owner.SystemsWorkspace,section.Name));
                    _systemsScrollOffset=0f;canvas.Refresh();
                }
                return GH_ObjectResponse.Handled;
            }
            if(!_systemsViewport.Contains(p) && !_systemsScrollTrack.Contains(p))return null;
            if(!_systemsScrollThumb.IsEmpty&&_systemsScrollThumb.Contains(p))
            {
                _draggingSystemsThumb=true;_systemsDragThumbOffset=p.Y-_systemsScrollThumb.Top;
                return GH_ObjectResponse.Capture;
            }
            if(!_systemsScrollTrack.IsEmpty&&_systemsScrollTrack.Contains(p))
            {
                ScrollSystems(canvas,p.Y<_systemsScrollThumb.Top?-_systemsViewport.Height*.8f:_systemsViewport.Height*.8f);
                return GH_ObjectResponse.Handled;
            }
            var header=_systemsSectionRows.FirstOrDefault(x=>x.Rect.Contains(p));
            if(!string.IsNullOrWhiteSpace(header.Section))
            {
                ToggleAccordionSection(_systemsExpandedSections,SystemsSectionKey(_owner.SystemsWorkspace,header.Section),canvas);
                return GH_ObjectResponse.Handled;
            }
            var details=_systemsDetailsRows.FirstOrDefault(x=>x.Rect.Contains(p));
            if(details.Row is not null)
            {
                ShowSystemRowDetails(details.Row);return GH_ObjectResponse.Handled;
            }
            var action=_systemsActionRows.FirstOrDefault(x=>x.Rect.Contains(p));
            if(action.Execute is not null)
            {
                action.Execute();canvas.Refresh();return GH_ObjectResponse.Handled;
            }
            return GH_ObjectResponse.Handled;
        }

        private void ScrollSystems(GH_Canvas canvas, float delta)
        {
            _systemsScrollOffset=Math.Clamp(_systemsScrollOffset+delta,0f,Math.Max(0f,_systemsContentHeight-_systemsViewport.Height));
            canvas.Refresh();
        }

        private void DrawFunctionalWorkspaceTabs(Graphics g, Brush text, Font font, float rightX, float rightWidth)
        {
            var y=_panel.Y+32;
            _workspaceAssignments=new RectangleF(rightX,y,94,20);
            _workspaceProfiles=new RectangleF(rightX+98,y,82,20);
            _workspaceBuildingMix=new RectangleF(rightX+184,y,98,20);
            Tab(g,font,text,_workspaceAssignments,"Assignments",_owner.FunctionalWorkspace=="Assignments");
            Tab(g,font,text,_workspaceProfiles,"Profiles",_owner.FunctionalWorkspace=="Profiles");
            Tab(g,font,text,_workspaceBuildingMix,"Building Mix",_owner.FunctionalWorkspace=="Building Mix");
        }

        private void ClearNonAssignmentHitTargets()
        {
            _rows.Clear();
            _all=_none=_invert=_viewButton=_scopeButton=_filterButton=RectangleF.Empty;
            _scrollUp=_scrollDown=_scrollTrack=_scrollThumb=RectangleF.Empty;
            _hoverZoneId=null;
        }

        private void DrawProfileWorkspace(Graphics g, Brush text, Font font, Font small, float rightX, float rightWidth)
        {
            ClearNonAssignmentHitTargets();
            _profileParameterRows.Clear();_profileScheduleRows.Clear();_profileSectionHeaders.Clear();
            _buildingMixEditRows.Clear();_buildingMixRemoveRows.Clear();_buildingMixAdd=_buildingMixTemplate=_buildingMixScenario=RectangleF.Empty;
            var binding=_owner.ActiveBinding();
            var contentWidth=Math.Max(360f,rightWidth-18f);
            var top=_panel.Y+60;

            _profileProvider=new RectangleF(rightX,top,Math.Min(160f,contentWidth*.24f),20);Button(g,font,text,_profileProvider,binding is null?"Provider: —":$"Provider: {binding.Value.Provider}");
            _profileProfile=new RectangleF(_profileProvider.Right+6,top,Math.Max(190f,contentWidth-_profileProvider.Width-172f),20);Button(g,font,text,_profileProfile,binding is null?"Profile: —":$"Profile: {Trim(binding.Value.Profile,46)}");
            _profileScenario=binding?.Provider=="SIA2024"?new RectangleF(_profileProfile.Right+6,top,160,20):RectangleF.Empty;
            if(!_profileScenario.IsEmpty)Button(g,font,text,_profileScenario,$"Scenario: {binding!.Value.Scenario}");
            top+=24;
            g.DrawString($"Source: {Trim(_owner.ActiveProfileSourceSummary(),100)}",small,Brushes.Gray,rightX+3,top+2);top+=18;
            _profileAssignVisible=new RectangleF(rightX,top,205,20);
            Button(g,font,text,_profileAssignVisible,"Assign visible zones to this set");
            top+=24;
            var half=Math.Max(150f,(contentWidth-6)/2f);
            _profileSaveProject=new RectangleF(rightX,top,half,20);Button(g,font,text,_profileSaveProject,binding?.Provider=="PROJECT"?"Clone as new Project Profile…":"Save as Project Profile…");
            var hasOverrides=_owner.ActiveFunctionalProfileParameters().Any(x=>x.Overridden)||_owner.ActiveFunctionalProfileSchedules().Any(x=>x.Overridden);
            _profileResetAll=hasOverrides?new RectangleF(rightX+half+6,top,contentWidth-half-6,20):RectangleF.Empty;if(!_profileResetAll.IsEmpty)Button(g,font,text,_profileResetAll,"Reset all profile overrides");top+=24;
            _profileExpandAll=new RectangleF(rightX,top,92,18);Button(g,small,text,_profileExpandAll,"Expand all");
            _profileCollapseAll=new RectangleF(rightX+98,top,98,18);Button(g,small,text,_profileCollapseAll,"Collapse all");
            g.DrawString("SOURCE / OVERRIDE / DERIVED = origin · ACTIVE / REFERENCE / SYSTEM = ownership",small,Brushes.Gray,rightX+206,top+3);top+=23;

            _profileViewport=new RectangleF(rightX,top,contentWidth,_panel.Bottom-top-27);
            if(_profileViewport.Height<40)_profileViewport.Height=40;
            using(var back=new SolidBrush(Color.FromArgb(252,252,252)))g.FillRectangle(back,_profileViewport);
            g.DrawRectangle(Pens.Gainsboro,_profileViewport.X,_profileViewport.Y,_profileViewport.Width,_profileViewport.Height);

            var parameters=_owner.ActiveFunctionalProfileParameters();var schedules=_owner.ActiveFunctionalProfileSchedules();
            float EstimatedHeight()
            {
                float h=0;
                foreach(var section in CanonicalProfileSections)
                {
                    h+=24;
                    if(!_profileExpandedSections.Contains(section))continue;
                    var count=section=="SCHEDULES"?schedules.Count:parameters.Count(x=>x.Section==section);
                    h+=Math.Max(1,count)*22+4;
                }
                return h+4;
            }
            _profileContentHeight=EstimatedHeight();
            var maxScroll=Math.Max(0f,_profileContentHeight-_profileViewport.Height);_profileScrollOffset=Math.Clamp(_profileScrollOffset,0,maxScroll);
            var gs=g.Save();g.SetClip(_profileViewport);
            float cy=0f;
            bool Visible(RectangleF r)=>r.Bottom>=_profileViewport.Top&&r.Top<=_profileViewport.Bottom;
            foreach(var section in CanonicalProfileSections)
            {
                var y=_profileViewport.Y+cy-_profileScrollOffset;var header=new RectangleF(_profileViewport.X,y,_profileViewport.Width,22);
                if(Visible(header))
                {
                    using var fill=new SolidBrush(Color.FromArgb(236,240,244));g.FillRectangle(fill,header);g.DrawRectangle(Pens.Gainsboro,header.X,header.Y,header.Width,header.Height);
                    var expanded=_profileExpandedSections.Contains(section);g.DrawString(expanded?"▼":"▶",small,text,header.X+5,header.Y+4);
                    var count=section=="SCHEDULES"?schedules.Count:parameters.Count(x=>x.Section==section);g.DrawString($"{section}  ({count})",small,text,header.X+22,header.Y+4);
                    _profileSectionHeaders.Add((RectangleF.Intersect(header,_profileViewport),section));
                }
                cy+=24;
                if(!_profileExpandedSections.Contains(section))continue;
                if(section=="SCHEDULES")
                {
                    if(schedules.Count==0){var r=new RectangleF(_profileViewport.X+3,_profileViewport.Y+cy-_profileScrollOffset,_profileViewport.Width-6,20);if(Visible(r))g.DrawString("No schedule data for selected provider.",font,Brushes.Gray,r.X+4,r.Y+3);cy+=22;}
                    foreach(var row in schedules)
                    {
                        var r=new RectangleF(_profileViewport.X+3,_profileViewport.Y+cy-_profileScrollOffset,_profileViewport.Width-6,20);if(Visible(r))
                        {
                            var disabled=!row.Editable;using var fill=new SolidBrush(disabled?Color.FromArgb(244,245,246):Color.White);using var b=new SolidBrush(disabled?Color.FromArgb(120,125,130):Color.FromArgb(35,40,45));g.FillRectangle(fill,r);g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);
                            g.DrawString(Trim(row.Label+(row.Overridden?"*":""),42),font,b,r.X+4,r.Y+3);var summary=row.EffectiveValues is null?"—":$"{row.EffectiveValues.Count} values";var right=Trim($"{summary} · {row.Status} · {row.Role}",62);var w=g.MeasureString(right,font).Width;g.DrawString(right,font,b,Math.Max(r.X+220,r.Right-w-5),r.Y+3);_profileScheduleRows.Add((RectangleF.Intersect(r,_profileViewport),row.Key));
                        }cy+=22;
                    }
                }
                else
                {
                    var sectionRows=parameters.Where(x=>x.Section==section).ToArray();
                    if(sectionRows.Length==0){var r=new RectangleF(_profileViewport.X+3,_profileViewport.Y+cy-_profileScrollOffset,_profileViewport.Width-6,20);if(Visible(r))g.DrawString("Not provided by selected provider.",font,Brushes.Gray,r.X+4,r.Y+3);cy+=22;}
                    foreach(var row in sectionRows)
                    {
                        var r=new RectangleF(_profileViewport.X+3,_profileViewport.Y+cy-_profileScrollOffset,_profileViewport.Width-6,20);if(Visible(r))
                        {
                            var disabled=!row.Editable;using var fill=new SolidBrush(disabled?Color.FromArgb(244,245,246):Color.White);using var b=new SolidBrush(disabled?Color.FromArgb(120,125,130):Color.FromArgb(35,40,45));g.FillRectangle(fill,r);g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);
                            var value=!string.IsNullOrWhiteSpace(row.TextValue)?row.TextValue:row.EffectiveValue.HasValue?row.EffectiveValue.Value.ToString("0.###")+(string.IsNullOrWhiteSpace(row.Unit)?string.Empty:" "+row.Unit):"—";g.DrawString(Trim(row.Label+(row.Overridden?"*":""),42),font,b,r.X+4,r.Y+3);var prop=row.Editable&&row.TextValue is null&&!row.Key.StartsWith("SIA:",StringComparison.Ordinal)?PropertyValue.Numeric(row.Key,row.Unit,row.DefaultValue,row.Overridden?row.EffectiveValue:null,row.EffectiveValue,"AT profile"):null;var right=Trim(prop is null?$"{value} · {row.Status} · {row.Role}":$"{prop.Effective} | Auto {prop.Auto} | Override {prop.Override}",88);var w=g.MeasureString(right,font).Width;g.DrawString(right,font,b,Math.Max(r.X+220,r.Right-w-5),r.Y+3);_profileParameterRows.Add((RectangleF.Intersect(r,_profileViewport),row.Key));
                        }cy+=22;
                    }
                }
                cy+=4;
            }
            g.Restore(gs);
            _profileContentHeight=Math.Max(_profileContentHeight,cy+4);
            _profileScrollTrack=new RectangleF(_profileViewport.Right+3,_profileViewport.Y,11,_profileViewport.Height);g.FillRectangle(Brushes.WhiteSmoke,_profileScrollTrack);g.DrawRectangle(Pens.Gainsboro,_profileScrollTrack.X,_profileScrollTrack.Y,_profileScrollTrack.Width,_profileScrollTrack.Height);
            if(_profileContentHeight>_profileViewport.Height+1)
            {
                var thumbH=Math.Max(28f,_profileScrollTrack.Height*_profileViewport.Height/_profileContentHeight);var travel=Math.Max(1f,_profileScrollTrack.Height-thumbH);var topThumb=_profileScrollTrack.Y+travel*(_profileScrollOffset/Math.Max(1f,_profileContentHeight-_profileViewport.Height));_profileScrollThumb=new RectangleF(_profileScrollTrack.X+1,topThumb,_profileScrollTrack.Width-2,thumbH);g.FillRectangle(Brushes.Silver,_profileScrollThumb);
            }
            else _profileScrollThumb=RectangleF.Empty;
            g.DrawString("Scrollable canonical profile · calculated fields recalculate from editable source inputs; reference physics/system values never overwrite actual model ownership.",small,Brushes.Gray,rightX,_panel.Bottom-21);
        }

        private void DrawBuildingMixWorkspace(Graphics g, Brush text, Font font, Font small, float rightX, float rightWidth)
        {
            ClearNonAssignmentHitTargets();
            _profileParameterRows.Clear();_profileScheduleRows.Clear();_profileSectionHeaders.Clear();
            _profileProvider=_profileProfile=_profileScenario=_profileSaveProject=_profileResetAll=_profileExpandAll=_profileCollapseAll=RectangleF.Empty;
            _profileViewport=_profileScrollTrack=_profileScrollThumb=RectangleF.Empty;
            _buildingMixEditRows.Clear();_buildingMixRemoveRows.Clear();
            var top=_panel.Y+62;
            var tableWidth=Math.Min(rightWidth,820f);
            g.DrawString("BUILDING PROFILE COMPOSITION",small,text,rightX,top);top+=19;

            var templateWidth=Math.Max(280f,Math.Min(500f,tableWidth-176f));
            _buildingMixTemplate=new RectangleF(rightX,top,templateWidth,20);
            _buildingMixScenario=new RectangleF(_buildingMixTemplate.Right+6,top,150,20);
            Button(g,font,text,_buildingMixTemplate,$"Template: {Trim(_owner.BuildingMixTemplateLabel,46)}");
            Button(g,font,text,_buildingMixScenario,$"Scenario: {_owner.BuildingMixTemplateScenario}");
            top+=25;
            g.DrawString("Load a standard SIA building-use composition, then edit shares if the project differs. Manual edits preserve profile identities and never average setpoints or schedules.",small,Brushes.Gray,rightX,top);top+=22;

            g.DrawString("Profile",small,text,rightX,top);
            g.DrawString("Target",small,text,rightX+tableWidth-170,top);
            g.DrawString("Actual",small,text,rightX+tableWidth-105,top);
            var y=top+18;
            foreach(var row in _owner.BuildingMixRows())
            {
                var r=new RectangleF(rightX,y,tableWidth,22);
                g.FillRectangle(Brushes.White,r);g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);
                var profile=$"{row.Provider} / {row.Profile}"+(string.IsNullOrWhiteSpace(row.Scenario)?string.Empty:$" / {row.Scenario}");
                g.DrawString(Trim(profile,54),font,text,r.X+5,r.Y+4);
                var edit=new RectangleF(r.Right-180,r.Y+2,64,18);Button(g,font,text,edit,$"{row.TargetPercent:0.#}%");
                g.DrawString($"{row.ActualPercent:0.#}%",font,text,r.Right-105,r.Y+4);
                var remove=new RectangleF(r.Right-28,r.Y+2,22,18);Button(g,font,text,remove,"×");
                _buildingMixEditRows.Add((edit,row.Provider,row.Profile,row.Scenario));
                _buildingMixRemoveRows.Add((remove,row.Provider,row.Profile,row.Scenario));
                y+=24;
            }
            var totals=_owner.BuildingMixRows();
            var targetTotal=totals.Sum(x=>x.TargetPercent);
            var actualTotal=totals.Sum(x=>x.ActualPercent);
            g.DrawString($"Total: {targetTotal:0.#}% target · {actualTotal:0.#}% actual (actual = floor-area weighted zone assignments)",small,text,rightX,y+5);
            _buildingMixAdd=new RectangleF(rightX,y+28,180,20);Button(g,font,text,_buildingMixAdd,"+ Add active profile");
            g.DrawString("Building Mix is a composition/QA object. Setpoints and schedules are never averaged into a synthetic profile.",small,Brushes.Gray,rightX,_panel.Bottom-22);
        }

        private void DrawZoneToolbar(Graphics g, Brush text, Font font, float rightX, float rightWidth, float y)
        {
            _all = new RectangleF(rightX, y, 42, 20);
            _none = new RectangleF(rightX + 46, y, 44, 20);
            _invert = new RectangleF(rightX + 94, y, 50, 20);
            Button(g, font, text, _all, "All");
            Button(g, font, text, _none, "None");
            Button(g, font, text, _invert, "Invert");

            _viewButton = new RectangleF(rightX + 150, y, Math.Min(190, Math.Max(130, rightWidth - 430)), 20);
            _scopeButton = new RectangleF(_viewButton.Right + 6, y, 150, 20);
            _filterButton = new RectangleF(_scopeButton.Right + 6, y, 142, 20);
            Button(g, font, text, _viewButton, $"View: {Trim(_owner.ViewName, 16)}");
            Button(g, font, text, _scopeButton, $"Scope: {Trim(_owner.FilterScope, 13)}");
            Button(g, font, text, _filterButton, $"Filter: {_owner.FilterMode}");
        }

        private void DrawZoneHeaders(Graphics g, Brush text, Font small, float rightX, float zoneWidth, float levelWidth, float valueX, float headerY)
        {
            g.DrawString("Zone", small, text, rightX + 4, headerY);
            g.DrawString("L", small, text, rightX + zoneWidth + 4, headerY);
            g.DrawString(_owner.SystemMode ? "System Sets" : "Set", small, text, rightX + zoneWidth + levelWidth + 4, headerY);
            g.DrawString(_owner.ViewName, small, text, valueX + 4, headerY);
        }

        private void DrawZoneRows(Graphics g, Brush text, Font font, float rightX, float tableRight, float zoneWidth, float levelWidth, float setWidth, float valueX, float rowY)
        {
            var max = Math.Max(0, _owner.VisibleRows.Count - VisibleZoneRowCount);
            _scrollOffset = Math.Clamp(_scrollOffset, 0, max);
            _rows.Clear();
            var y = rowY;
            foreach (var zone in _owner.VisibleRows.Skip(_scrollOffset).Take(VisibleZoneRowCount))
            {
                var rect = new RectangleF(rightX, y - 2, tableRight - rightX, 20);
                var setCell = new RectangleF(rightX + zoneWidth + levelWidth, rect.Y, setWidth, rect.Height);
                _rows.Add((rect, setCell, zone.ZoneId));
                if (_owner.IsInspected(zone.ZoneId))
                {
                    using var inspected = new SolidBrush(Color.FromArgb(235, 240, 255));
                    g.FillRectangle(inspected, rect);
                }
                else if (_owner.IsPicked(zone.ZoneId))
                {
                    using var selected = new SolidBrush(Color.FromArgb(225, 238, 248));
                    g.FillRectangle(selected, rect);
                }
                g.DrawRectangle(_owner.IsInspected(zone.ZoneId) ? Pens.RoyalBlue : Pens.Gainsboro,
                    rect.X, rect.Y, rect.Width, rect.Height);
                g.DrawString(Trim(zone.Name, Math.Max(18, (int)(zoneWidth / 7))), font, text, rect.X + 4, y);
                g.DrawString(zone.StoreyIndex.ToString(), font, text, rightX + zoneWidth + 4, y);
                g.DrawString(Trim(_owner.RowSet(zone), Math.Max(12, (int)(setWidth / 7))), font, text, rightX + zoneWidth + levelWidth + 4, y);
                g.DrawString(Trim(_owner.RowValue(zone), Math.Max(14, (int)((tableRight - valueX) / 7))), font, text, valueX + 4, y);
                y += 22;
            }
        }

        private void DrawZoneScrollbar(Graphics g, Brush text, Font small, float rightX, float rowY)
        {
            var max = Math.Max(0, _owner.VisibleRows.Count - VisibleZoneRowCount);
            var x = _panel.Right - 18;
            _scrollUp = new RectangleF(x, rowY, 12, 18);
            _scrollDown = new RectangleF(x, _panel.Bottom - 30, 12, 18);
            _scrollTrack = new RectangleF(x, _scrollUp.Bottom + 2, 12, _scrollDown.Top - _scrollUp.Bottom - 4);
            DrawScrollbarShell(g, text, small, _scrollUp, _scrollDown, _scrollTrack);

            _scrollThumb = RectangleF.Empty;
            if (max > 0)
            {
                var thumbHeight = Math.Max(22, _scrollTrack.Height * VisibleZoneRowCount / Math.Max(VisibleZoneRowCount, _owner.VisibleRows.Count));
                var thumbY = _scrollTrack.Y + (_scrollTrack.Height - thumbHeight) * _scrollOffset / max;
                _scrollThumb = new RectangleF(_scrollTrack.X + 1, thumbY, _scrollTrack.Width - 2, thumbHeight);
                g.FillRectangle(Brushes.Silver, _scrollThumb);
            }
            g.DrawString($"{_owner.VisibleRows.Count} zones · click: assign to active set · Set cell: choose · Alt+click: inspect · {_owner.FilterScope}/{_owner.FilterMode}",
                small, text, rightX, _panel.Bottom - 22);
        }

        private static void DrawScrollbarShell(Graphics g, Brush text, Font small, RectangleF up, RectangleF down, RectangleF track)
        {
            g.DrawRectangle(Pens.Silver, up.X, up.Y, up.Width, up.Height);
            g.DrawRectangle(Pens.Silver, down.X, down.Y, down.Width, down.Height);
            g.DrawString("▲", small, text, up.X, up.Y + 2);
            g.DrawString("▼", small, text, down.X, down.Y + 2);
            g.FillRectangle(Brushes.WhiteSmoke, track);
            g.DrawRectangle(Pens.Gainsboro, track.X, track.Y, track.Width, track.Height);
        }

        private void DrawZoneTooltip(Graphics g, Brush text, Font small, float zoneWidth, float levelWidth)
        {
            if (_hoverZoneId is null || !_owner.SystemMode)
                return;
            var zone = _owner.VisibleRows.FirstOrDefault(x => x.ZoneId == _hoverZoneId);
            if (zone is null)
                return;
            var row = _rows.FirstOrDefault(x => x.ZoneId == _hoverZoneId).Rect;
            if (row.IsEmpty)
                return;
            var tooltip = _owner.RowSetTooltip(zone);
            if (string.Equals(tooltip, _owner.RowSet(zone), StringComparison.Ordinal)) return;
            var rect = new RectangleF(Math.Min(row.Left + zoneWidth + levelWidth, _panel.Right - 330), row.Bottom + 1, 300, 24);
            using var fill = new SolidBrush(Color.FromArgb(246, 248, 250));
            g.FillRectangle(fill, rect);
            g.DrawRectangle(Pens.Silver, rect.X, rect.Y, rect.Width, rect.Height);
            g.DrawString(Trim(tooltip, 55), small, text, rect.X + 5, rect.Y + 5);
        }

        private void RenderFunctionalBinding(Graphics g, Font font, Brush text, float left)
        {
            var binding = _owner.ActiveBinding();
            var y = _panel.Y + 240;
            var width = LeftPaneWidth - 16;
            g.DrawString("ACTIVE FUNCTIONAL BINDING", font, text, left, y - 15);
            _provider = new RectangleF(left, y, width, 18);
            _profile = new RectangleF(left, y + 20, width, 18);
            _scenario = new RectangleF(left, y + 40, width, 18);
            Button(g, font, text, _provider, binding is null ? "Source: —" : $"Source: {binding.Value.Provider}");
            Button(g, font, text, _profile, binding is null ? "Profile: —" : $"Profile: {Trim(binding.Value.Profile, 28)}");
            var infoY=y+44;
            if (binding?.Provider == "SIA2024")
            {
                Button(g, font, text, _scenario, $"Scenario: {binding.Value.Scenario}");
                infoY=y+64;
            }
            else _scenario = RectangleF.Empty;

            _functionalParameterRows.Clear();
            _resetProfileOverrides=RectangleF.Empty;
            var overrideCount=_owner.ActiveFunctionalProfileParameters().Count(x=>x.Overridden)+_owner.ActiveFunctionalProfileSchedules().Count(x=>x.Overridden);
            var status=overrideCount>0?$"{overrideCount} project override(s)":"Source profile unchanged";
            g.DrawString("PROFILE PARAMETERS · click to edit in Profiles workspace",font,Brushes.Gray,left,infoY+2);
            g.DrawString(status,font,Brushes.Gray,left,infoY+15);
            _priority = _heating = _cooling = _ventilation = _dhw = RectangleF.Empty;
            _layerEdit = _controlEdit = _templateInfo = RectangleF.Empty;
        }

        private void RenderSystemBinding(Graphics g, Font font, Brush text, float left)
        {
            var binding = _owner.ActiveSystemBinding();
            var y = _panel.Y + 274;
            var width = LeftPaneWidth - 16;
            g.DrawString("SYSTEM PRESETS",font,text,left,y-15);
            _heating=new RectangleF(left,y,width,22);Button(g,font,text,_heating,"Apply preset…");
            _priority=new RectangleF(left,y+29,width,20);Button(g,font,text,_priority,"Existing set settings…");
            _cooling=_ventilation=_dhw=RectangleF.Empty;
            _layerEdit=_controlEdit=_templateInfo=RectangleF.Empty;
            _provider = _profile = _scenario = RectangleF.Empty;
            _profileProvider=_profileProfile=_profileScenario=_profileSaveProject=_profileResetAll=RectangleF.Empty;
            _functionalParameterRows.Clear();
            _resetProfileOverrides=RectangleF.Empty;
        }

        public override GH_ObjectResponse RespondToMouseDown(GH_Canvas sender, GH_CanvasMouseEvent e)
        {
            if (_resizeHandle.Contains(e.CanvasLocation))
            {
                _resizing = true;
                return GH_ObjectResponse.Capture;
            }
            if (!_panel.Contains(e.CanvasLocation))
                return base.RespondToMouseDown(sender, e);

            var response = HandleSetMouseDown(sender, e.CanvasLocation);
            if (response.HasValue)
                return response.Value;
            response = HandleSystemsWorkspaceMouseDown(sender,e.CanvasLocation);
            if (response.HasValue)
                return response.Value;
            response = HandleBindingMouseDown(e.CanvasLocation);
            if (response.HasValue)
                return response.Value;
            response = HandleFunctionalWorkspaceMouseDown(sender,e.CanvasLocation);
            if (response.HasValue)
                return response.Value;
            if ((!_owner.SystemMode || _owner.SystemsWorkspace == "Assignments") && (_owner.SystemMode || _owner.FunctionalWorkspace == "Assignments"))
                response = HandleZoneToolbarMouseDown(e.CanvasLocation);
            else response = null;
            if (response.HasValue)
                return response.Value;
            response = HandleScrollMouseDown(sender, e.CanvasLocation);
            if (response.HasValue)
                return response.Value;

            var hit = _rows.FirstOrDefault(x => x.Rect.Contains(e.CanvasLocation));
            if (!string.IsNullOrWhiteSpace(hit.ZoneId))
            {
                var activeSetName = _owner.ActiveZoneSetName;
                if ((Control.ModifierKeys & Keys.Alt) == Keys.Alt)
                    _owner.InspectZone(hit.ZoneId); // inspect only; no recalculation
                else if (hit.SetRect.Contains(e.CanvasLocation) || activeSetName is null)
                    ShowZoneAssignmentMenu(hit.ZoneId); // direct, visible choice; works without an active set
                else if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
                    _owner.TogglePicked(hit.ZoneId); // retain legacy Ctrl+click toggle
                else if (_owner.SystemMode && !string.Equals(activeSetName, "Default", StringComparison.Ordinal))
                    _owner.TogglePicked(hit.ZoneId); // toggle overlapping System Set membership
                else
                    _owner.AssignZoneToSet(hit.ZoneId, activeSetName); // functional reassign / explicit Default
                return GH_ObjectResponse.Handled;
            }
            return base.RespondToMouseDown(sender, e);
        }

        private void ShowZoneAssignmentMenu(string zoneId)
        {
            var items = new List<(string Label, Action Action)>();
            foreach (var set in _owner.VisibleSetRows)
            {
                var name = set.Name;
                var selected = _owner.ZoneBelongsToSet(zoneId, name);
                if (_owner.SystemMode)
                {
                    if (set.Locked)
                        items.Add(("Reset to Default (remove custom System Sets)", () => _owner.AssignZoneToSet(zoneId, name)));
                    else
                        items.Add(($"{(selected ? "✓ " : string.Empty)}Toggle System Set: {name}", () => _owner.ToggleZoneInSystemSet(zoneId, name)));
                }
                else
                    items.Add(($"{(selected ? "✓ " : string.Empty)}Assign Functional Set: {name}", () => _owner.AssignZoneToSet(zoneId, name)));
            }
            items.Add(("Inspect zone only (no assignment change)", () => _owner.InspectZone(zoneId)));
            if(!_owner.SystemMode)
                items.Add(("Individual usage overrides",()=>ShowIndividualUsageMenu(zoneId)));
            ShowMenu(items);
        }

        private void ShowIndividualUsageMenu(string zone,string? property=null)
        {
            static void Guard(Action edit)
            {
                try {edit();}
                catch(Exception ex) when(ex is ArgumentException or InvalidOperationException)
                {
                    MessageBox.Show(ex.Message,"Individual usage overrides",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            }
            var state=_owner.ZoneFunctionalOwner(zone);
            var inherited=_owner.FunctionalProfileParametersFor(state);
            var effective=_owner.FunctionalProfileParametersFor(state,zone);
            var current=_owner._zoneProfileOverrides.GetValueOrDefault(zone);
            var picked=_owner._effectiveSelection.OrderBy(id=>id,StringComparer.Ordinal).ToArray();
            var items=new List<(string Label,Action Action)>();
            foreach(var row in inherited.Where(r=>r.Editable&&!r.Key.StartsWith("SIA:",StringComparison.Ordinal)
                &&(property is null||r.Key==property)))
            {
                var result=effective.SingleOrDefault(r=>r.Key==row.Key);
                var label=$"{row.Label} ({row.Unit}) · inherited {row.EffectiveValue:G} · effective {result?.EffectiveValue:G}";
                void Edit(IReadOnlyList<string> targets)=>Guard(()=>
                {
                    var raw=Prompt(row.Label,$"Engineering override for {targets.Count} zone(s) [{row.Unit}]",result?.EffectiveValue?.ToString("G")??"");
                    if(raw is null)return;
                    if(!TryParseNumber(raw,out var number))throw new ArgumentException("Enter a finite number.");
                    _owner.EditZoneFunctionalProperties(targets,row.Key,number);
                });
                items.Add((label,()=>Edit([zone])));
                if(picked.Length>1)items.Add(($"Set {row.Label} for {picked.Length} selected zones",()=>Edit(picked)));
                if(current is not null&&OverrideIsSet(current,row.Key))
                    items.Add(($"Reset {row.Label} to inherited",()=>Guard(()=>_owner.EditZoneFunctionalProperty(zone,row.Key,null))));
            }
            if(property is null)
            {
                var source=_owner.ResolveFunctionalState(state,out _,out _);
                if(source.Profile is {} profile)
                {
                    var inheritedDays=UsageProfileOverrideResolution.Apply(profile,source.ProfileOverrides).MonthlyUsageDays.ToArray();
                    var days=current?.MonthlyUsageDays??inheritedDays;
                    void EditCalendar(IReadOnlyList<string> targets)=>Guard(()=>
                    {
                        var raw=Prompt("Monthly use days",$"Enter 12 values separated by spaces for {targets.Count} zone(s).",
                            string.Join(" ",days.Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
                        if(raw is null)return;
                        var values=raw.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(value=>
                            TryParseNumber(value,out var d)?d:throw new ArgumentException("Enter 12 finite monthly values.")).ToArray();
                        _owner.EditZoneUsageCalendar(targets,values);
                    });
                    items.Add(("Edit monthly use days",()=>EditCalendar([zone])));
                    if(picked.Length>1)items.Add(($"Set monthly use days for {picked.Length} selected zones",()=>EditCalendar(picked)));
                    if(current?.MonthlyUsageDays is not null)
                        items.Add(("Reset monthly use days to inherited",()=>Guard(()=>_owner.EditZoneUsageCalendar([zone],null))));
                }
                if(current is not null)items.Add(("Reset all individual usage overrides",()=>
                {
                    _owner._zoneProfileOverrides.Remove(zone);
                    _owner.RefreshSelection();
                }));
            }
            if(items.Count>0)ShowMenu(items);
        }

        private static bool TryParseNumber(string value,out double result) =>
            (double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out result)
             ||double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out result))
            &&double.IsFinite(result);

        private GH_ObjectResponse? HandleSetMouseDown(GH_Canvas canvas, PointF point)
        {
            if (_tabFunctional.Contains(point))
            {
                _owner.SetMode("Functional");
                return GH_ObjectResponse.Handled;
            }
            if (_tabSystems.Contains(point))
            {
                _owner.SetMode("Systems");
                return GH_ObjectResponse.Handled;
            }
            if (_owner.SystemMode && _serviceHeating.Contains(point)) { _owner.SetPhysicalServiceView("Heating"); return GH_ObjectResponse.Handled; }
            if (_owner.SystemMode && _serviceCooling.Contains(point)) { _owner.SetPhysicalServiceView("Cooling"); return GH_ObjectResponse.Handled; }
            if (_owner.SystemMode && _serviceVentilation.Contains(point)) { _owner.SetPhysicalServiceView("Ventilation"); return GH_ObjectResponse.Handled; }
            if (_owner.SystemMode && _owner.PhysicalService=="Ventilation")
            {
                if(_tabEmissions.Contains(point)){_owner.SetView("Ventilation System");return GH_ObjectResponse.Handled;}
                if(_tabCircuits.Contains(point)){_owner.SetView("Ventilation Airflow");return GH_ObjectResponse.Handled;}
                if(_tabPlants.Contains(point)){_owner.SetView("Ventilation Heat Recovery");return GH_ObjectResponse.Handled;}
                if(_tabGenerators.Contains(point)){_owner.SetView("Ventilation Fans");return GH_ObjectResponse.Handled;}
                if(_tabAirTreatment.Contains(point)){_owner.SetView("Ventilation Air Treatment");return GH_ObjectResponse.Handled;}
                if(_tabAdvanced.Contains(point)){_owner.SetView("Ventilation Advanced");return GH_ObjectResponse.Handled;}
            }
            if (_owner.SystemMode && _tabEmissions.Contains(point)) { _owner.SetView($"{_owner.PhysicalService} Emission"); return GH_ObjectResponse.Handled; }
            if (_owner.SystemMode && _tabCircuits.Contains(point)) { _owner.SetView($"{_owner.PhysicalService} Circuit"); return GH_ObjectResponse.Handled; }
            if (_owner.SystemMode && _tabPlants.Contains(point)) { _owner.SetView($"{_owner.PhysicalService} Plant"); return GH_ObjectResponse.Handled; }
            if (_owner.SystemMode && _tabGenerators.Contains(point)) { _owner.SetView($"{_owner.PhysicalService} Generator"); return GH_ObjectResponse.Handled; }
            if (_add.Contains(point))
            {
                var value = Prompt(_owner.SystemMode ? "New system set" : "New functional set", "Set name", _owner.SystemMode ? "NEW SYSTEM SET" : "NEW SET");
                if (value is not null)
                    _owner.AddSet(value);
                return GH_ObjectResponse.Handled;
            }
            if (_rename.Contains(point))
            {
                var current = _owner.VisibleSetRows.FirstOrDefault(x => x.Active).Name;
                if (!string.IsNullOrWhiteSpace(current))
                {
                    var value = Prompt("Rename set", "Set name", current);
                    if (value is not null)
                        _owner.RenameActiveSet(value);
                }
                return GH_ObjectResponse.Handled;
            }
            if (_delete.Contains(point))
            {
                if(_owner.IsSystemMode && _owner.ActiveMultiEmitterGraph().Terminals.Any(t=>t.SetId==_owner.ActiveSystemStableId) &&
                   MessageBox.Show("Removing this System Set also removes its R7F2 per-zone emitter definitions. Shared circuits are retained. Continue?","Remove System Set",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return GH_ObjectResponse.Handled;
                try{_owner.DeleteActiveSet();}catch(Exception ex){MessageBox.Show(ex.Message,"Cannot remove System Set",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                return GH_ObjectResponse.Handled;
            }
            if (_deactivate.Contains(point))
            {
                _owner.DeactivateActiveSet();
                return GH_ObjectResponse.Handled;
            }

            var row = _setRows.FirstOrDefault(x => x.Rect.Contains(point));
            if (!string.IsNullOrWhiteSpace(row.Name))
            {
                _owner.ActivateSet(row.Name);
                return GH_ObjectResponse.Handled;
            }
            return null;
        }

        private GH_ObjectResponse? HandleBindingMouseDown(PointF point)
        {
            if (_provider.Contains(point))
            {
                ShowProviderMenu();
                return GH_ObjectResponse.Handled;
            }
            if (_profile.Contains(point))
            {
                ShowProfileMenu();
                return GH_ObjectResponse.Handled;
            }
            if (!_scenario.IsEmpty && _scenario.Contains(point))
            {
                ShowScenarioMenu();
                return GH_ObjectResponse.Handled;
            }
            if (!_resetProfileOverrides.IsEmpty && _resetProfileOverrides.Contains(point))
            {
                _owner.ResetAllFunctionalProfileOverrides();
                return GH_ObjectResponse.Handled;
            }
            var parameterHit=_functionalParameterRows.FirstOrDefault(x=>x.Rect.Contains(point));
            if(!string.IsNullOrWhiteSpace(parameterHit.Key))
            {
                ShowFunctionalProfileParameterMenu(parameterHit.Key);
                return GH_ObjectResponse.Handled;
            }
            if (_priority.Contains(point))
            {
                ShowMenu(new (string Label,Action Action)[]{("Priority",EditSystemPriority),("Heating source",()=>ShowServiceMenu("Heating",SystemPresetCatalog.HeatingIds)),("Cooling source",()=>ShowServiceMenu("Cooling",SystemPresetCatalog.CoolingIds)),("Ventilation source",()=>ShowServiceMenu("Ventilation",SystemPresetCatalog.VentilationIds)),("DHW source",ShowDhwMenu)});
                return GH_ObjectResponse.Handled;
            }
            if (_heating.Contains(point))
            {
                ShowPresetList();
                return GH_ObjectResponse.Handled;
            }
            if (_cooling.Contains(point))
            {
                ShowServiceMenu("Cooling", SystemPresetCatalog.CoolingIds);
                return GH_ObjectResponse.Handled;
            }
            if (_ventilation.Contains(point))
            {
                ShowServiceMenu("Ventilation", SystemPresetCatalog.VentilationIds);
                return GH_ObjectResponse.Handled;
            }
            if (_dhw.Contains(point))
            {
                ShowDhwMenu();
                return GH_ObjectResponse.Handled;
            }
            if (_layerEdit.Contains(point))
            {
                ShowCurrentPhysicalLayerMenu();
                return GH_ObjectResponse.Handled;
            }
            if (_controlEdit.Contains(point))
            {
                if(_owner.PhysicalService=="Ventilation")ShowVentilationOwnershipMenu();else ShowPhysicalOptionMenu("Control");
                return GH_ObjectResponse.Handled;
            }
            if (_templateInfo.Contains(point))
            {
                if(_owner.PhysicalService=="Ventilation")ShowVentilationTemplateMenu();else ShowPresetDetailsMenu();
                return GH_ObjectResponse.Handled;
            }
            return null;
        }

        private GH_ObjectResponse? HandleFunctionalWorkspaceMouseDown(GH_Canvas canvas,PointF point)
        {
            if (_owner.SystemMode) return null;
            if (_workspaceAssignments.Contains(point)){_owner.SetFunctionalWorkspace("Assignments");return GH_ObjectResponse.Handled;}
            if (_workspaceProfiles.Contains(point)){_owner.SetFunctionalWorkspace("Profiles");return GH_ObjectResponse.Handled;}
            if (_workspaceBuildingMix.Contains(point)){_owner.SetFunctionalWorkspace("Building Mix");return GH_ObjectResponse.Handled;}

            if (_owner.FunctionalWorkspace=="Profiles")
            {
                if (_profileAssignVisible.Contains(point)){_owner.AssignVisibleZonesToActiveProfile();return GH_ObjectResponse.Handled;}
                if (_profileProvider.Contains(point)){_profileScrollOffset=0;ShowProviderMenu();return GH_ObjectResponse.Handled;}
                if (_profileProfile.Contains(point)){_profileScrollOffset=0;ShowProfileMenu();return GH_ObjectResponse.Handled;}
                if (!_profileScenario.IsEmpty&&_profileScenario.Contains(point)){_profileScrollOffset=0;ShowScenarioMenu();return GH_ObjectResponse.Handled;}
                if (!_profileSaveProject.IsEmpty&&_profileSaveProject.Contains(point)){SaveActiveAsProjectProfile();return GH_ObjectResponse.Handled;}
                if (!_profileResetAll.IsEmpty&&_profileResetAll.Contains(point)){_owner.ResetAllFunctionalProfileOverrides();return GH_ObjectResponse.Handled;}
                if(!_profileExpandAll.IsEmpty&&_profileExpandAll.Contains(point)){foreach(var section in CanonicalProfileSections)_profileExpandedSections.Add(section);_profileScrollOffset=0;canvas.Refresh();return GH_ObjectResponse.Handled;}
                if(!_profileCollapseAll.IsEmpty&&_profileCollapseAll.Contains(point)){_profileExpandedSections.Clear();_profileScrollOffset=0;canvas.Refresh();return GH_ObjectResponse.Handled;}
                var sectionHit=_profileSectionHeaders.FirstOrDefault(x=>x.Rect.Contains(point));
                if(!string.IsNullOrWhiteSpace(sectionHit.Section))
                {
                    ToggleAccordionSection(_profileExpandedSections,sectionHit.Section,canvas);
                    return GH_ObjectResponse.Handled;
                }
                if(!_profileScrollThumb.IsEmpty&&_profileScrollThumb.Contains(point))
                {
                    _draggingProfileThumb=true;_profileDragThumbOffset=point.Y-_profileScrollThumb.Y;return GH_ObjectResponse.Capture;
                }
                if(!_profileScrollTrack.IsEmpty&&_profileScrollTrack.Contains(point))
                {
                    ScrollProfile(canvas,point.Y<_profileScrollThumb.Top?-_profileViewport.Height*.8f:_profileViewport.Height*.8f);return GH_ObjectResponse.Handled;
                }
                var parameter=_profileParameterRows.FirstOrDefault(x=>x.Rect.Contains(point));
                if(!string.IsNullOrWhiteSpace(parameter.Key)){ShowFunctionalProfileParameterMenu(parameter.Key);return GH_ObjectResponse.Handled;}
                var schedule=_profileScheduleRows.FirstOrDefault(x=>x.Rect.Contains(point));
                if(!string.IsNullOrWhiteSpace(schedule.Key)){ShowFunctionalProfileScheduleMenu(schedule.Key);return GH_ObjectResponse.Handled;}
            }
            if (_owner.FunctionalWorkspace=="Building Mix")
            {
                if(!_buildingMixTemplate.IsEmpty&&_buildingMixTemplate.Contains(point)){ShowBuildingMixTemplateMenu();return GH_ObjectResponse.Handled;}
                if(!_buildingMixScenario.IsEmpty&&_buildingMixScenario.Contains(point)){ShowBuildingMixScenarioMenu();return GH_ObjectResponse.Handled;}
                if(!_buildingMixAdd.IsEmpty&&_buildingMixAdd.Contains(point)){_owner.AddActiveProfileToBuildingMix();return GH_ObjectResponse.Handled;}
                var edit=_buildingMixEditRows.FirstOrDefault(x=>x.Rect.Contains(point));
                if(!string.IsNullOrWhiteSpace(edit.Provider)){EditBuildingMixPercent(edit.Provider,edit.Profile,edit.Scenario);return GH_ObjectResponse.Handled;}
                var remove=_buildingMixRemoveRows.FirstOrDefault(x=>x.Rect.Contains(point));
                if(!string.IsNullOrWhiteSpace(remove.Provider)){_owner.RemoveBuildingMixEntry(remove.Provider,remove.Profile,remove.Scenario);return GH_ObjectResponse.Handled;}
            }
            return null;
        }

        private GH_ObjectResponse? HandleZoneToolbarMouseDown(PointF point)
        {
            if (_all.Contains(point))
            {
                _owner.SelectAllVisible();
                return GH_ObjectResponse.Handled;
            }
            if (_none.Contains(point))
            {
                _owner.ClearPicked();
                return GH_ObjectResponse.Handled;
            }
            if (_invert.Contains(point))
            {
                _owner.InvertVisible();
                return GH_ObjectResponse.Handled;
            }
            if (_viewButton.Contains(point))
            {
                ShowStringMenu(new[] { "Functional Set", "Use", "Heating", "Cooling", "Ventilation", "Lighting", "Heating Emission", "Heating Circuit", "Heating Plant", "Heating Generator", "Cooling Emission", "Cooling Circuit", "Cooling Plant", "Cooling Generator", "Heating capacity [W]", "Heating capacity [W/m²]", "Heating emitter type", "Cooling capacity [W]", "Cooling capacity [W/m²]", "Cooling terminal type", "Storey", "Source Group" }, _owner.SetView);
                return GH_ObjectResponse.Handled;
            }
            if (_scopeButton.Contains(point))
            {
                ShowStringMenu(new[] { "Current View", "Functional", "Systems" }, _owner.SetFilterScope);
                return GH_ObjectResponse.Handled;
            }
            if (_filterButton.Contains(point))
            {
                ShowStringMenu(new[] { "All", "Assigned", "Using Default", "Unresolved" }, _owner.SetFilterMode);
                return GH_ObjectResponse.Handled;
            }
            return null;
        }

        private GH_ObjectResponse? HandleScrollMouseDown(GH_Canvas canvas, PointF point)
        {
            if (!_setScrollThumb.IsEmpty && _setScrollThumb.Contains(point))
            {
                _draggingSetThumb = true;
                _dragThumbOffset = point.Y - _setScrollThumb.Y;
                return GH_ObjectResponse.Capture;
            }
            if (_setScrollUp.Contains(point))
            {
                ScrollSets(canvas, -1);
                return GH_ObjectResponse.Handled;
            }
            if (_setScrollDown.Contains(point))
            {
                ScrollSets(canvas, 1);
                return GH_ObjectResponse.Handled;
            }
            if (_setScrollTrack.Contains(point))
            {
                ScrollSets(canvas, point.Y < _setScrollThumb.Top ? -VisibleSetRowCount : VisibleSetRowCount);
                return GH_ObjectResponse.Handled;
            }
            if (!_scrollThumb.IsEmpty && _scrollThumb.Contains(point))
            {
                _draggingThumb = true;
                _dragThumbOffset = point.Y - _scrollThumb.Y;
                return GH_ObjectResponse.Capture;
            }
            if (_scrollUp.Contains(point))
            {
                Scroll(canvas, -1);
                StartRepeat(canvas, -1);
                return GH_ObjectResponse.Capture;
            }
            if (_scrollDown.Contains(point))
            {
                Scroll(canvas, 1);
                StartRepeat(canvas, 1);
                return GH_ObjectResponse.Capture;
            }
            if (_scrollTrack.Contains(point))
            {
                Scroll(canvas, point.Y < _scrollThumb.Top ? -VisibleZoneRowCount : VisibleZoneRowCount);
                return GH_ObjectResponse.Handled;
            }
            return null;
        }

        private void ShowCurrentPhysicalLayerMenu()
        {
            if(_owner.PhysicalService=="Ventilation"){ShowVentilationSectionMenu();return;}
            var composition = _owner.ActivePhysicalComposition();
            if (composition is null) return;
            if (_owner.ViewName.Contains("Circuit", StringComparison.OrdinalIgnoreCase))
            {
                ShowPhysicalOptionMenu("Distribution");
                return;
            }
            if (_owner.ViewName.Contains("Plant", StringComparison.OrdinalIgnoreCase))
            {
                ShowCapabilityMenu(new[]
                {
                    ("Plant is derived from the selected generator and distribution", false, "Plant ownership is an assembly result in the canonical topology. It is not a free independent selector.", (Action)(() => { }))
                });
                return;
            }
            if (_owner.ViewName.Contains("Generator", StringComparison.OrdinalIgnoreCase))
            {
                var ids = _owner.PhysicalService == "Cooling" ? SystemPresetCatalog.CoolingIds : SystemPresetCatalog.HeatingIds;
                ShowServiceMenu(_owner.PhysicalService, ids);
                return;
            }
            ShowPhysicalOptionMenu("Emission");
        }

        private void ShowVentilationSectionMenu(string? section = null)
        {
            var c=_owner.ActiveVentilationConfiguration();if(c is null)return;
            var view=section??_owner.ViewName;
            if(view.Contains("System",StringComparison.OrdinalIgnoreCase))
            {
                var items=SystemPresetCatalog.VentilationIds.Select(id=>(PhysicalSystemUiCatalog.Human(id),true,$"Base H5057/B8110 ventilation template. ID: {id}",(Action)(()=>_owner.SetSystemService("Ventilation",id)))).ToList();
                items.Add(("Reset physical overrides",true,"Restore template-owned airflow/HR/fans/treatment values.",(Action)(()=>_owner.ResetVentilationPhysical())));
                ShowCapabilityMenu(items);return;
            }
            if(view.Contains("Airflow",StringComparison.OrdinalIgnoreCase))
            {
                ShowCapabilityMenu(new[]{
                    ("Automatic design airflow",true,"Use template/profile-derived design airflow; hygienic ACH remains Functional-owned.",(Action)(()=>_owner.SetVentilationAirflow("AUTOMATIC",null,1.0))),
                    ("Custom airflow + coverage",true,"Enter mechanical design airflow [m³/h] and served volume coverage [%].",(Action)(()=>EditVentilationAirflow()))
                });return;
            }
            if(view.Contains("Heat Recovery",StringComparison.OrdinalIgnoreCase))
            {
                ShowCapabilityMenu(new[]{
                    ("Template heat recovery",true,"Use the selected ventilation template values.",(Action)(()=>_owner.SetVentilationHeatRecovery("TEMPLATE",null,null))),
                    ("None",!c.Value.Preset.Contains("NATURAL",StringComparison.OrdinalIgnoreCase),"Explicit no heat recovery for a mechanical system.",(Action)(()=>_owner.SetVentilationHeatRecovery("NONE",null,null))),
                    ("Sensible heat recovery",!c.Value.Preset.Contains("NATURAL",StringComparison.OrdinalIgnoreCase),"Custom sensible temperature recovery efficiency.",(Action)(()=>EditVentilationHeatRecovery(false))),
                    ("Heat + moisture recovery",!c.Value.Preset.Contains("NATURAL",StringComparison.OrdinalIgnoreCase),"Custom temperature and moisture recovery efficiencies.",(Action)(()=>EditVentilationHeatRecovery(true))),
                    ("Duct correction factor",!c.Value.Preset.Contains("NATURAL",StringComparison.OrdinalIgnoreCase),"Explicit f_WRG; separate from product efficiency.",(Action)(()=>{if(TryPromptDouble("Heat recovery","Duct correction factor [0..1]","1",out var f,v=>v>=0&&v<=1))_owner.SetVentilationDuctCorrection(f);})),
                    ("Reset duct correction",true,"Restore the template value.",(Action)(()=>_owner.SetVentilationDuctCorrection(null)))
                });return;
            }
            if(view.Contains("Fans",StringComparison.OrdinalIgnoreCase))
            {
                var mechanical=!c.Value.Preset.Contains("NATURAL",StringComparison.OrdinalIgnoreCase);
                ShowCapabilityMenu(new[]{
                    ("Normative SFP",mechanical,"Use H5057 normative SFP route.",(Action)(()=>_owner.SetVentilationFans("NORMATIVE_SFP",null,null,null,null,null,null))),
                    ("Residential LE — EFH / decentralized MFH, heating only",mechanical,"Normative SFP, 24 h/day during heating period; no mechanical night operation.",(Action)(()=>_owner.SetVentilationFans(ResidentialFanBinding.Decentralized,null,null,null,null,null,null))),
                    ("Local monthly plant — exclusive ventilation accounting",mechanical&&LocalFanOwnership.CompatiblePlant(_owner._plan),"For supported EFH local HP/Solar and T59 only; retain thermal ventilation; no independent H5057 posting.",(Action)(()=>_owner.SetVentilationFans(LocalFanOwnership.Mode,null,null,null,null,null,null))),
                    ("Residential LE — central MFH, heating only",mechanical,"Normative SFP, 24 h/day during heating period; no mechanical night operation.",(Action)(()=>_owner.SetVentilationFans(ResidentialFanBinding.Central,null,null,null,null,null,null))),
                    ("Custom SFP",mechanical,"Enter separate Supply and Extract SFP.",(Action)(()=>EditVentilationSfp())),
                    ("Pressure rise + fan efficiency",mechanical,"Enter separate pressure rise [Pa] and total fan efficiency for Supply/Extract. SFP is then not independently authored.",(Action)(()=>EditVentilationPressureEfficiency()))
                });return;
            }
            if(view.Contains("Air Treatment",StringComparison.OrdinalIgnoreCase))
            {
                ShowCapabilityMenu(new[]{
                    ("Template treatment",true,"Keep conditioning topology from the selected H5057 template.",(Action)(()=>_owner.SetVentilationAirTreatment("TEMPLATE",null,null))),
                    ("Air renewal",true,"Mechanical air exchange.",(Action)(()=>_owner.SetVentilationSystemKind(H5057SystemKind.AirRenewal))),
                    ("Constant volume process (CAV)",true,"Constant volume air handling.",(Action)(()=>_owner.SetVentilationSystemKind(H5057SystemKind.ConstantVolumeProcess))),
                    ("Variable volume process (VAV)",true,"Variable volume air handling.",(Action)(()=>_owner.SetVentilationSystemKind(H5057SystemKind.VariableVolumeProcess))),
                    ("Template airflow technology",true,"Restore template airflow technology.",(Action)(()=>_owner.SetVentilationSystemKind(null))),
                    ("None",true,"No air heating/humidification/cooling treatment.",(Action)(()=>_owner.SetVentilationAirTreatment("NONE",null,null))),
                    ("Heating",true,"Air heating with optional supply-temperature limit.",(Action)(()=>EditVentilationTreatment("HEATING"))),
                    ("Heating + humidification + cooling",true,"H5057 combined conditioning topology with heating/cooling supply-temperature limits; humidifier equipment can be edited separately.",(Action)(()=>EditVentilationTreatment("HEATING_HUMIDIFICATION_COOLING"))),
                    ("Humidifier equipment…",_owner.ActiveSystemState()?.HourlyAhuSections is null,"Physical technology, requirement and control.",(Action)EditHumidifier),
                    ("Air heater equipment…",_owner.ActiveSystemState()?.HourlyAhuSections is null,"Physical heater topology and duct losses.",(Action)EditAirHeater),
                    ("Reset heater and humidifier",_owner.ActiveSystemState()?.HourlyAhuSections is null,"Restore template equipment.",(Action)(()=>_owner.SetVentilationEquipment(null,null)))
                });return;
            }
            ShowCapabilityMenu(new[]{
                ("Summer bypass: ON",true,"Explicitly enable summer bypass.",(Action)(()=>_owner.SetVentilationAdvanced(true,c.Value.GheHeating,c.Value.GheCooling))),
                ("Summer bypass: OFF",true,"Explicitly disable summer bypass.",(Action)(()=>_owner.SetVentilationAdvanced(false,c.Value.GheHeating,c.Value.GheCooling))),
                ("Ground heat exchanger",true,"Enter heating and cooling temperature-change ratios.",(Action)(()=>EditVentilationGroundHeatExchanger())),
                ("Humidification / frost / detailed air-heating",false,"These remain typed by the selected H5057 variant in 7.23.11; no numerical values are inferred from labels. Unsupported manual topology stays fail-closed rather than being invented.",(Action)(()=>{}))
            });
        }

        private static bool AskAirEnum<T>(string title,string label,T initial,out T value) where T:struct,Enum
        {
            var text=Prompt(title,label+" ("+string.Join(", ",Enum.GetNames<T>())+")",initial.ToString());
            return Enum.TryParse<T>(text,true,out value)&&Enum.IsDefined(value);
        }
        private void EditHumidifier()
        {
            var a=_owner.ActiveSystemState();if(a is null)return;
            var current=a.VentHumidifier??_owner.ActiveRltData().FirstOrDefault()?.Humidifier??H5057HumidifierDefinition.None;
            if(!AskAirEnum("Humidifier","Technology",current.Kind,out H5057HumidifierKind kind))return;
            if(kind==H5057HumidifierKind.None){_owner.SetVentilationEquipment(H5057HumidifierDefinition.None,a.VentAirHeating);return;}
            if(!AskAirEnum("Humidifier","Humidity requirement",current.Requirement,out H5057HumidityRequirement req)||req==H5057HumidityRequirement.None)return;
            H5057HumidifierDefinition h;
            if(kind==H5057HumidifierKind.Steam){if(!AskAirEnum("Humidifier","Steam technology",current.SteamTechnology??H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,out H5057SteamHumidifierTechnology t))return;h=new(kind,req,SteamTechnology:t,SourceInputsClosed:true,SourceNote:"Zone Manager declared physical humidifier");}
            else {if(!AskAirEnum("Humidifier","Evaporative type",current.EvaporativeType??H5057EvaporativeHumidifierType.ContactOrTrickle,out H5057EvaporativeHumidifierType t)||!AskAirEnum("Humidifier","Control",current.EvaporativeControl??H5057EvaporativeControlKind.Unregulated,out H5057EvaporativeControlKind c)||!TryPromptDouble("Humidifier","Humidity setpoint [g/kg]",current.HumiditySetpointGramsPerKilogram?.ToString()??"",out var x,v=>v>0))return;h=new(kind,req,t,c,x,SourceInputsClosed:true,SourceNote:"Zone Manager declared physical humidifier");}
            _owner.SetVentilationEquipment(h,a.VentAirHeating);
        }
        private void EditAirHeater()
        {
            var a=_owner.ActiveSystemState();if(a is null)return;
            var current=a.VentAirHeating??_owner.ActiveRltData().FirstOrDefault()?.AirHeating??new H5057AirHeatingDefinition(H5057AirHeatingTopology.None);
            if(!AskAirEnum("Air heater","Topology",current.Topology,out H5057AirHeatingTopology t))return;
            if(t==H5057AirHeatingTopology.None){_owner.SetVentilationEquipment(a.VentHumidifier,new(t));return;}
            if(!AskAirEnum("Air heater","Duct location / loss model",current.DistributionLossKind,out H5057AirDistributionLossKind l)||!TryPromptDouble("Air heater","Emission efficiency [0..1]",current.EmissionEfficiency.ToString(),out var e,v=>v>0&&v<=1)||!TryPromptDouble("Air heater","Transfer efficiency [0..1]",current.TransferEfficiency.ToString(),out var tr,v=>v>0&&v<=1))return;
            double? area=null,share=null;
            if(l==H5057AirDistributionLossKind.OutsideConditionedExactSurface){if(!TryPromptDouble("Air heater","External duct surface [m²]",current.ExternalDuctSurfaceAreaSquareMetres?.ToString()??"",out var av,v=>v>=0))return;area=av;}
            if(t==H5057AirHeatingTopology.CentralOutdoorAirCombined){if(!TryPromptDouble("Air heater","Direct second-stage share [0..1]",current.DirectSecondStageShare?.ToString()??"",out var sv,v=>v>=0&&v<=1))return;share=sv;}
            _owner.SetVentilationEquipment(a.VentHumidifier,new(t,l,e,tr,area,share,true,"Zone Manager declared physical air heater"));
        }
        private void EditCoolingEquipmentMenu()
        {
            var a=_owner.ActiveSystemState();var rows=_owner.ActiveCoolingData();if(a is null||!a.IsDefault)return;
            if(a.SharedCoolingInventoryJson is not null&&a.Cooling is ("WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION"))
            { ShowCapabilityMenu(new[]{("Reset shared cooling declaration",true,"Restore the original H5058 source partitions; no other service changes.",(Action)(()=>_owner.SetCoolingPhysicalEquipment(null)))});return; }
            if(rows.Length!=1)return;
            var c=rows[0].CoreDefinition;
            ShowCapabilityMenu(new[]{("RLT-only chilled-water branch",c.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression,"Explicitly declare the installed AHU coil and hydronic circuit; removes the static cooling branch.",(Action)EditRltOnlyCoolingBranch),
                ("Restore template cooling topology",a.CoolingEquipment?.RltOnlyBranch is not null,"Remove the explicit AHU branch and its pump override.",(Action)(()=>_owner.SetCoolingPhysicalEquipment(a.CoolingEquipment! with{RltOnlyBranch=null,RltPump=null}))),
                ("Independent absorption heat supply",c.SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab && c.AnnexBSharedHeatGeneratorId is null,"Declare the actual external heat supply class; does not create a shared heating generator.",(Action)EditAbsorptionHeatSupply),
                ("Declared cooling capacity [kW]",true,"Leave empty to restore template/automatic capacity.",(Action)EditCoolingCapacity),
                ("Static cooling pump",c.StaticPumpCircuit is not null,"Edit existing hydronic circuit.",(Action)(()=>EditCoolingPump(false))),
                ("RLT cooling pump",c.RltPumpCircuit is not null,"Edit existing hydronic circuit.",(Action)(()=>EditCoolingPump(true))),
                ("Reset equipment overrides",true,"Restore source equipment.",(Action)(()=>_owner.SetCoolingPhysicalEquipment(null)))});
        }
        private void EditRltOnlyCoolingBranch()
        {
            var a=_owner.ActiveSystemState();var rows=_owner.ActiveCoolingData();var airs=_owner.ActiveRltData();
            if(a is null||rows.Length!=1||airs.Length==0||!AhuOnlyCoolingBinding.MatchesAirOwners(rows[0],airs,airs[0].HeatRecoveryKind!=H5057HeatRecoveryKind.None))return;
            var eq=a.CoolingEquipment??new EawCoolingPhysicalEquipment();var old=eq.RltOnlyBranch;
            if(!AskAirEnum("AHU cooling coil","Chilled-water medium",old?.Medium??H5058RltCoolingMediumKind.ChilledWater6_12,out H5058RltCoolingMediumKind medium)||
                medium is not (H5058RltCoolingMediumKind.ChilledWater6_12 or H5058RltCoolingMediumKind.ChilledWater14_18 or H5058RltCoolingMediumKind.ChilledWater18_20)||
                !AskAirEnum("AHU cooling coil","Humidity requirement",old?.HumidityRequirement??H5058HumidityRequirement.WithTolerance,out H5058HumidityRequirement humidity)||
                !AskAirEnum("AHU cooling coil","Air duct location / insulation",old?.AirDistribution??H5058AirDistributionKind.InsideConditionedInsulated,out H5058AirDistributionKind duct)||
                !AskAirEnum("AHU cooling coil","Water distribution location",old?.DistributionLocation??H5058DistributionLocation.InsideBuilding,out H5058DistributionLocation location)||
                !AskAirEnum("AHU cooling pump","Generator heat exchanger",old?.Pump.GeneratorHeatExchanger??H5058PumpComponent.PlateEvaporator,out H5058PumpComponent gen)||
                !AskAirEnum("AHU cooling pump","Control valve",old?.Pump.ControlValve??H5058PumpValveKind.ThrottleOnOff,out H5058PumpValveKind valve)||
                !AskAirEnum("AHU cooling pump","Consumer heat exchanger",old?.Pump.ConsumerHeatExchanger??H5058PumpComponent.CentralAirCooler,out H5058PumpComponent coil))return;
            var pump=(old?.Pump??new H5058PumpCircuitDefinition(gen,valve,coil)) with{GeneratorHeatExchanger=gen,ControlValve=valve,ConsumerHeatExchanger=coil};
            _owner.SetCoolingPhysicalEquipment(eq with{RltOnlyBranch=new(medium,humidity,duct,location,airs[0].HeatRecoveryKind!=H5057HeatRecoveryKind.None,pump){HourlyCompressorEer=old?.HourlyCompressorEer},StaticPump=null,RltPump=null});
        }
        private void EditCoolingCapacity()
        {
            var a=_owner.ActiveSystemState();if(a is null)return;var equipment=a.CoolingEquipment??new EawCoolingPhysicalEquipment();
            var text=Prompt("Cooling capacity","Nominal cooling capacity [kW], empty = template",equipment.NominalCapacityKilowatts?.ToString()??"");if(text is null)return;
            double? n=null;if(!string.IsNullOrWhiteSpace(text)){if(!TemperatureCurveAuthoring.TryNumber(text,out var v)||v<=0)return;n=v;}
            _owner.SetCoolingPhysicalEquipment(equipment with{NominalCapacityKilowatts=n});
        }
        private void EditAbsorptionHeatSupply()
        {
            var a=_owner.ActiveSystemState();var rows=_owner.ActiveCoolingData();if(a is null||rows.Length!=1)return;
            var c=rows[0].CoreDefinition;if(c.SystemKind!=H5058CoolingSystemKind.AbsorptionActivatedSlab||c.AnnexBSharedHeatGeneratorId is not null)return;
            var t=Prompt("Absorption heat supply","Independent heat supply (Electricity = direct electric heater, 100% efficiency; DistrictHeatRenewable, DistrictHeatNonRenewable, DistrictHeatChp, WasteHeat; empty = template)",a.CoolingEquipment?.AbsorptionHeatCarrier?.ToString()??c.FinalEnergyCarrier.ToString());
            if(t is null)return;
            H5050EnergyCarrier? carrier=null;
            if(!string.IsNullOrWhiteSpace(t)){
                if(!Enum.TryParse<H5050EnergyCarrier>(t,true,out var parsed)||parsed is not (H5050EnergyCarrier.Electricity or H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.DistrictHeatChp or H5050EnergyCarrier.WasteHeat))return;
                carrier=parsed;
            }
            var equipment=a.CoolingEquipment??new EawCoolingPhysicalEquipment();_owner.SetCoolingPhysicalEquipment(equipment with{AbsorptionHeatCarrier=carrier,AbsorptionDirectElectricEfficiency=carrier==H5050EnergyCarrier.Electricity?1.0:null});
        }
        private void EditCoolingPump(bool rlt)
        {
            var a=_owner.ActiveSystemState();var rows=_owner.ActiveCoolingData();if(a is null||rows.Length!=1)return;
            var c=rlt?rows[0].CoreDefinition.RltPumpCircuit:rows[0].CoreDefinition.StaticPumpCircuit;if(c is null)return;
            if(!AskAirEnum("Cooling pump","Control",c.PumpControl,out H5058PumpControlKind control)||!AskAirEnum("Cooling pump","Adaptation",c.Adaptation,out H5058PumpAdaptation adaptation))return;
            bool Ask(string label,double? old,out double? v){var text=Prompt("Cooling pump",label+" (empty = normative)",old?.ToString()??"");v=null;if(text is null)return false;if(string.IsNullOrWhiteSpace(text))return true;if(!TemperatureCurveAuthoring.TryNumber(text,out var n)||n<=0)return false;v=n;return true;}
            if(!Ask("Nominal electrical power [kW]",c.DeclaredNominalElectricalPowerKilowatts,out var power)||!Ask("Design pressure [Pa]",c.DeclaredDesignPressurePascal,out var pressure)||!Ask("Design flow [m³/s]",c.DeclaredDesignVolumeFlowCubicMetresPerSecond,out var flow))return;
            var p=c with{PumpControl=control,Adaptation=adaptation,DeclaredNominalElectricalPowerKilowatts=power,DeclaredDesignPressurePascal=pressure,DeclaredDesignVolumeFlowCubicMetresPerSecond=flow};
            var equipment=a.CoolingEquipment??new EawCoolingPhysicalEquipment();_owner.SetCoolingPhysicalEquipment(rlt?equipment with{RltPump=p}:equipment with{StaticPump=p});
        }
        private void EditVentilationAirflow()
        {
            var c=_owner.ActiveVentilationConfiguration();if(c is null)return;
            if(!TryPromptDouble("Ventilation airflow","Design airflow [m³/h]",c.Value.Airflow?.ToString("0.###")??"",out var q)||q<=0)return;
            if(!TryPromptDouble("Ventilation airflow","Mechanical coverage [%]",(100*c.Value.Coverage).ToString("0.###"),out var pct))return;
            _owner.SetVentilationAirflow("CUSTOM",q,Math.Clamp(pct/100.0,0,1));
        }
        private void EditVentilationHeatRecovery(bool moisture)
        {
            if(!TryPromptDouble("Heat recovery","Temperature recovery efficiency ηT [0..1]","0.75",out var etaT))return;
            double? etaX=null;if(moisture){if(!TryPromptDouble("Heat recovery","Moisture recovery efficiency ηx [0..1]","0.50",out var x))return;etaX=x;}
            _owner.SetVentilationHeatRecovery(moisture?"HEAT_AND_MOISTURE":"SENSIBLE",etaT,etaX);
        }
        private void EditVentilationSfp()
        {
            if(!TryPromptDouble("Fans","Supply SFP [W/(m³/s)]","1200",out var s))return;if(!TryPromptDouble("Fans","Extract SFP [W/(m³/s)]","1200",out var e))return;
            _owner.SetVentilationFans("CUSTOM_SFP",s,e,null,null,null,null);
        }
        private void EditVentilationPressureEfficiency()
        {
            if(!TryPromptDouble("Fans","Supply pressure rise [Pa]","600",out var sp))return;if(!TryPromptDouble("Fans","Supply fan efficiency [0..1]","0.65",out var se))return;
            if(!TryPromptDouble("Fans","Extract pressure rise [Pa]","500",out var ep))return;if(!TryPromptDouble("Fans","Extract fan efficiency [0..1]","0.65",out var ee))return;
            _owner.SetVentilationFans("PRESSURE_EFFICIENCY",null,null,sp,ep,se,ee);
        }
        private void EditVentilationTreatment(string mode)
        {
            double? h=null,c=null;if(!TryPromptDouble("Air treatment","Heating supply-temperature limit [°C]","35",out var hv))return;h=hv;
            if(mode.Contains("COOLING",StringComparison.OrdinalIgnoreCase)){if(!TryPromptDouble("Air treatment","Cooling supply-temperature limit [°C]","17",out var cv))return;c=cv;}
            _owner.SetVentilationAirTreatment(mode,h,c);
        }
        private void EditVentilationGroundHeatExchanger()
        {
            var c=_owner.ActiveVentilationConfiguration();if(c is null)return;
            if(!TryPromptDouble("Ground heat exchanger","Heating efficiency / temperature-change ratio",c.Value.GheHeating.ToString("0.###"),out var h))return;
            if(!TryPromptDouble("Ground heat exchanger","Cooling efficiency / temperature-change ratio",c.Value.GheCooling.ToString("0.###"),out var cool))return;
            _owner.SetVentilationAdvanced(c.Value.Bypass,h,cool);
        }
        private string CurrentNumericText(string service,string section,string key)
        {
            if(_owner.AuthoredNumericForEditor(key) is { } actual)return actual.ToString("G17");
            var row=_owner.SystemParameters(service,section).FirstOrDefault(x=>x.Key==key);
            if(row is null)return string.Empty;
            var token=row.Effective.Split(new[]{' ','%'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return TemperatureCurveAuthoring.TryNumber(token,out _)?token!:string.Empty;
        }
        private static bool TryPromptDouble(string title,string label,string initial,out double value,Func<double,bool>? valid=null)
        {
            value=0;
            while(true)
            {
                var raw=Prompt(title,label,initial);if(raw is null)return false;
                if(TemperatureCurveAuthoring.TryNumber(raw,out value)&&(valid is null||valid(value)))return true;
                MessageBox.Show("Enter a finite numerical value within the stated limits.",title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                initial=raw;
            }
        }
        private void ShowVentilationOwnershipMenu() => ShowCapabilityMenu(new[]{
            ("Hygienic ACH",false,"Read-only requirement from Functional/Usage profile.",(Action)(()=>{})),
            ("Occupancy / operation schedules",false,"Read-only Functional/Operating Profile ownership.",(Action)(()=>{})),
            ("n50 / airtightness",false,"Read-only building/airtightness evidence; not an installation property.",(Action)(()=>{})),
            ("Zone volume",false,"Read-only geometry ownership.",(Action)(()=>{}))});
        private void ShowVentilationTemplateMenu()
        {
            var c=_owner.ActiveVentilationConfiguration();if(c is null)return;
            ShowCapabilityMenu(new[]{
                ($"Template: {PhysicalSystemUiCatalog.Human(c.Value.Preset)}",false,$"Provider/canonical ID: {c.Value.Preset}. {_owner.ActivePhysicalTemplateOrigin()}",(Action)(()=>{})),
                ($"Airflow: {c.Value.AirflowMode}",false,"Zone Manager physical authoring layer.",(Action)(()=>{})),
                ($"Fans: {c.Value.FanMode}",false,"Mutually exclusive fan definition route.",(Action)(()=>{})),
                ($"Treatment: {c.Value.Treatment}",false,"H5057 conditioning authoring route.",(Action)(()=>{}))});
        }

        private void ShowPhysicalOptionMenu(string layer)
        {
            var composition = _owner.ActivePhysicalComposition();
            if (composition is null) return;
                        var options = _owner.PhysicalOptions(layer);
            var items = options.Select(option =>
            {
                var captured = option.Id;
                var detail = string.IsNullOrWhiteSpace(option.Reason) ? captured : $"{option.Reason}  ID: {captured}";
                var selected=_owner.SystemParameters(_owner.SystemsWorkspace,layer=="Control"?"Emission":layer).FirstOrDefault(x=>x.Key==_owner.SystemsWorkspace+layer);
                var current=selected is not null && selected.Status=="OVERRIDE" &&
                    string.Equals(PhysicalSystemUiCatalog.Human(captured),selected.Effective,StringComparison.OrdinalIgnoreCase);
                return ((current?"✓ ":string.Empty)+option.Label, option.Enabled, detail, (Action)(() => _owner.SetPhysicalOption(layer, captured)));
            }).ToArray();
            ShowCapabilityMenu(items);
        }

        private void ShowPresetDetailsMenu()
        {
            var c = _owner.ActivePhysicalComposition();
            if (c is null) return;
            ShowCapabilityMenu(new[]
            {
                ($"Template: {PhysicalSystemUiCatalog.Human(c.Value.Preset)}", false, $"Immutable base template provenance: {_owner.ActivePhysicalTemplateOrigin()}", (Action)(() => { })),
                ($"Emission: {c.Value.Emission}", false, "Current resolved/overridden terminal technology.", (Action)(() => { })),
                ($"Distribution: {c.Value.Distribution}", false, "Current resolved/overridden distribution circuit.", (Action)(() => { })),
                ($"Plant: {c.Value.Plant}", false, "Derived canonical plant assembly; not independently selectable.", (Action)(() => { })),
                ($"Generator: {c.Value.Generator}", false, "Generator/source is changed by selecting another Stage-D service template.", (Action)(() => { })),
                ($"Control: {c.Value.Control}", false, c.Value.Service == "Heating" ? "Recognized H5056 authoring control ID; provider numerical parameters are not inferred from the label." : "Cooling control remains provider-owned in this release.", (Action)(() => { }))
            });
        }

        private static void ShowCapabilityMenu(IEnumerable<(string Label, bool Enabled, string Reason, Action Action)> items)
        {
            if(_ref17ModalActionDepth>0){ChooseEquipmentModal(items);return;}
            var menu = new ContextMenuStrip { ShowItemToolTips = true };
            foreach (var item in items)
            {
                var menuItem = new ToolStripMenuItem(item.Label) { Enabled = item.Enabled, ToolTipText = item.Reason };
                if (item.Enabled) menuItem.Click += (_, _) => item.Action();
                menu.Items.Add(menuItem);
                if (!item.Enabled && !string.IsNullOrWhiteSpace(item.Reason))
                {
                    var reason = item.Reason.Length > 110 ? item.Reason[..107] + "..." : item.Reason;
                    menu.Items.Add(new ToolStripMenuItem($"   ↳ {reason}") { Enabled = false, ToolTipText = item.Reason });
                }
            }
            menu.Show(Control.MousePosition);
        }

        private void ShowFunctionalProfileParameterMenu(string key)
        {
            var row=_owner.ActiveFunctionalProfileParameters().FirstOrDefault(x=>x.Key==key);
            if(row is null)return;
            static string F(double? v)=>v.HasValue?v.Value.ToString("0.###"):"—";
            var defaultLabel=!string.IsNullOrWhiteSpace(row.TextValue)?$"Profile value: {row.TextValue}":$"Profile default: {F(row.DefaultValue)}{(string.IsNullOrWhiteSpace(row.Unit)?string.Empty:" "+row.Unit)}";
            var items=new List<(string Label,bool Enabled,string Reason,Action Action)>
            {
                (defaultLabel,false,"Source-profile value retained for traceability.",(Action)(()=>{})),
                (_owner.ActiveProfileParameterSource(key),false,"Parameter provenance",(Action)(()=>{})),
                (AtUsageProfileFields.Admissibility(row.Editable,row.Overridden),false,"Calculation admissibility",(Action)(()=>{})),
                ($"Effective: {row.TextValue??F(row.EffectiveValue)} {row.Unit}",false,row.Status,(Action)(()=>{}))
            };
            if(_owner.FunctionalProperty(key) is {} projection)
            {
                items.Add(($"Override: {projection.Override}",false,projection.Source,(Action)(()=>{})));
                items.Add(($"Effective: {projection.Effective} ({projection.Status})",false,projection.Source,(Action)(()=>{})));
            }
            if(row.Editable)
            {
                items.Add(("Edit project override…",true,"Creates a project-owned override while preserving the source-profile default.",(Action)(()=>EditFunctionalProfileParameter(row))));
                if(row.Overridden)
                    items.Add(("Reset to profile default",true,"Remove this project override and restore the source-profile value.",(Action)(()=>_owner.ResetFunctionalProfileOverride(row.Key))));
            }
            else
                items.Add(("Not editable",false,row.DisabledReason??"The selected source profile does not expose this parameter.",(Action)(()=>{})));
            ShowCapabilityMenu(items);
        }

        private void EditFunctionalProfileParameter(FunctionalProfileParameterRow row)
        {
            var initial=row.Overridden?row.EffectiveValue?.ToString("G17")??string.Empty:string.Empty;
            var raw=Prompt($"Edit {row.Label}",$"Project override [{row.Unit}] — blank = Auto; source default {row.DefaultValue?.ToString("0.###")??"N/A"}.",initial);
            if(raw is null)return;
            if(string.IsNullOrWhiteSpace(raw)){if(row.Overridden)_owner.ResetFunctionalProfileOverride(row.Key);return;}
            if(!double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out var value)
               && !double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out value))
            {
                MessageBox.Show("Enter a valid numeric value.","Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return;
            }
            if(!_owner.TrySetFunctionalProfileOverride(row.Key,value,out var error))
                MessageBox.Show(error,"Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }

        private void SaveActiveAsProjectProfile()
        {
            var binding=_owner.ActiveBinding();if(binding is null)return;
            var initial=binding.Value.Provider=="PROJECT"?binding.Value.Profile+" Copy":binding.Value.Profile+" Custom";
            var raw=Prompt("Project Profile","Project profile name",initial);if(raw is null)return;
            try{_owner.CloneActiveAsProjectProfile(raw);}
            catch(Exception ex){MessageBox.Show(ex.Message,"Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }

        private void ShowFunctionalProfileScheduleMenu(string key)
        {
            var row=_owner.ActiveFunctionalProfileSchedules().FirstOrDefault(x=>x.Key==key);
            if(row is null)return;
            var items=new List<(string Label,bool Enabled,string Reason,Action Action)>
            {
                (_owner.ActiveProfileParameterSource(key),false,"Schedule provenance",(Action)(()=>{})),
                (AtUsageProfileFields.Admissibility(row.Editable,row.Overridden),false,"Calculation admissibility",(Action)(()=>{})),
                ("View source and effective schedule",row.SourceValues is not null||row.EffectiveValues is not null,row.Label,
                    (Action)(()=>MessageBox.Show(FormatScheduleTable(row),row.Label,MessageBoxButtons.OK,MessageBoxIcon.Information)))
            };
            if(row.Editable)
            {
                items.Add(("Edit project schedule…",true,$"Enter exactly {row.RequiredCount} values separated by commas, semicolons or spaces.",(Action)(()=>EditFunctionalProfileSchedule(row))));
                if(row.Overridden)items.Add(("Reset to profile default",true,"Remove the project schedule override.",(Action)(()=>_owner.ResetFunctionalProfileOverride(row.Key))));
            }
            else items.Add(("Not editable",false,row.DisabledReason??"The selected provider does not expose this schedule as an editable source property.",(Action)(()=>{})));
            ShowCapabilityMenu(items);
        }

        private static string FormatScheduleTable(FunctionalProfileScheduleRow row)
        {
            var scale=Math.Max(row.SourceValues?.DefaultIfEmpty().Max()??0,row.EffectiveValues?.DefaultIfEmpty().Max()??0);
            return "Period | Source | Effective | Effective profile\n"+string.Join("\n",
                Enumerable.Range(0,row.RequiredCount).Select(i=>
                {
                    double? baseline=row.SourceValues?.ElementAtOrDefault(i);
                    double? effective=row.EffectiveValues?.ElementAtOrDefault(i);
                    var bars=effective.HasValue&&scale>0?new string('█',Math.Clamp((int)Math.Round(effective.Value/scale*20),0,20)):"";
                    return $"{i+1,2} | {baseline?.ToString("G")??"—"} | {effective?.ToString("G")??"—"} | {bars}";
                }));
        }

        private void EditFunctionalProfileSchedule(FunctionalProfileScheduleRow row)
        {
            var initial=row.EffectiveValues is null?string.Empty:string.Join(", ",row.EffectiveValues.Select(x=>x.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)));
            var raw=Prompt($"Edit {row.Label}",$"Enter exactly {row.RequiredCount} values. Monthly use days are days/month; diversity schedules use 0..1.",initial);
            if(raw is null)return;
            var tokens=raw.Split(new[]{',',';',' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var values=new List<double>(tokens.Length);
            foreach(var token in tokens)
            {
                if(!double.TryParse(token,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out var value)
                   && !double.TryParse(token,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out value))
                {
                    MessageBox.Show($"'{token}' is not a valid number.","Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;
                }
                values.Add(value);
            }
            if(!_owner.TrySetFunctionalProfileSchedule(row.Key,values,out var error))
                MessageBox.Show(error,"Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }

        private void EditBuildingMixPercent(string provider,string profile,string scenario)
        {
            var row=_owner.BuildingMixRows().FirstOrDefault(x=>x.Provider==provider&&x.Profile==profile&&x.Scenario==scenario);
            var raw=Prompt("Building Profile Mix",$"Target floor-area share [%] for {provider} / {profile}",row.TargetPercent.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture));
            if(raw is null)return;
            if(!double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out var value)
               && !double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out value))
            {MessageBox.Show("Enter a valid percentage.","Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            if(value<0||value>100){MessageBox.Show("Target share must be within 0..100%.","Zone Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            _owner.SetBuildingMixPercent(provider,profile,scenario,value);
        }

        private void ShowProviderMenu()
        {
            var items = new List<(string Label, Action Action)>();
            foreach (var id in _owner.FunctionalProviderIds)
            {
                var captured = id;
                items.Add((captured, () => _owner.SetProvider(captured)));
            }
            ShowMenu(items);
        }

        private void ShowProfileMenu()
        {
            var binding = _owner.ActiveBinding();
            if (binding is null)
                return;
            var items = new List<(string Label, Action Action)>();
            foreach (var profile in _owner.FunctionalProfiles(binding.Value.Provider))
            {
                var capturedId = profile.Id;
                items.Add((profile.DisplayName, () => _owner.SetProfile(capturedId)));
            }
            ShowMenu(items);
        }

        private void ShowScenarioMenu()
        {
            var items = new List<(string Label, Action Action)>();
            foreach (var scenario in IndoorConditionsProviders.Scenarios("SIA2024"))
            {
                var captured = scenario;
                items.Add((captured, () => _owner.SetScenario(captured)));
            }
            ShowMenu(items);
        }

        private void ShowBuildingMixTemplateMenu()
        {
            var items=new List<(string Label,Action Action)>
            {
                ("Custom / manual",()=>_owner.UseCustomBuildingMix())
            };
            foreach(var template in _owner.BuildingMixTemplates.OrderBy(x=>x.DisplayName,StringComparer.OrdinalIgnoreCase))
            {
                var captured=template;
                var label=template.IsCorrected?$"{template.DisplayName} · corrected source composition":template.DisplayName;
                items.Add((label,()=>_owner.LoadBuildingMixTemplate(captured.Id,_owner.BuildingMixTemplateScenario)));
            }
            ShowMenu(items);
        }

        private void ShowBuildingMixScenarioMenu()
        {
            var items=new List<(string Label,Action Action)>();
            foreach(var scenario in IndoorConditionsProviders.Scenarios("SIA2024"))
            {
                var captured=scenario;
                items.Add((captured,()=>
                {
                    if(string.IsNullOrWhiteSpace(_owner.BuildingMixTemplateId))return;
                    _owner.LoadBuildingMixTemplate(_owner.BuildingMixTemplateId,captured);
                }));
            }
            ShowMenu(items);
        }

        private void EditSystemPriority()
        {
            var binding = _owner.ActiveSystemBinding();
            if (binding is null || binding.Value.IsDefault)
                return;
            var raw = Prompt("System set priority", "Integer priority", binding.Value.Priority.ToString());
            if (int.TryParse(raw, out var priority))
                _owner.SetSystemPriority(priority);
        }

        private void ShowLightingSectionMenu(string section)
        {
            var c=_owner.ActiveLightingConfiguration();if(c is null)return;
            if(section=="Energy & Method")
            {
                ShowMenu(new List<(string Label,Action Action)>{
                    ((c.Value.Method=="INHERIT"?"✓ ":string.Empty)+"Inherit H5059 provider (no override)",()=>_owner.SetLightingMethod("INHERIT")),
                    ((c.Value.Method=="FastTrack"?"✓ ":string.Empty)+"H5059 FastTrack",()=>_owner.SetLightingMethod("FastTrack")),
                    ((c.Value.Method=="Benchmark"?"✓ ":string.Empty)+"H5059 Benchmark",()=>_owner.SetLightingMethod("Benchmark")),
                    ("Emergency lighting: ON",()=>_owner.SetLightingEmergency(true)),
                    ("Emergency lighting: OFF",()=>_owner.SetLightingEmergency(false)),
                });return;
            }
            if(c.Value.Method=="INHERIT")
            {
                ShowCapabilityMenu(new[]{("Choose FastTrack/Benchmark in Energy & Method first",false,"Inherited provider-owned lighting is intentionally not modified until an explicit method is selected.",(Action)(()=>{}))});return;
            }
            if(section=="Equipment")
            {
                var items=new List<(string Label,Action Action)>();
                foreach(var token in Enum.GetNames<H5059LuminaireType>())
                {
                    var captured=token;items.Add(("Luminaire · "+captured,()=>_owner.SetLightingParameter("Luminaire",captured)));
                }
                foreach(var token in Enum.GetNames<H5059LampType>())
                {
                    var captured=token;items.Add(("Lamp · "+captured,()=>_owner.SetLightingParameter("Lamp",captured)));
                }
                items.Add(("Connected power · normative",()=>_owner.SetLightingPower(null)));
                items.Add(("Connected power · manual W/m²",()=>{
                    var initial=c.Value.Power?.ToString("0.###")??"10";
                    if(TryPromptDouble("Lighting equipment","Connected lighting power [W/m²]",initial,out var power)&&power>0)_owner.SetLightingPower(power);
                }));
                ShowMenu(items);return;
            }
            if(section=="Control")
            {
                var items=new List<(string Label,Action Action)>();
                foreach(var token in Enum.GetNames<H5059OccupancyControl>())
                {
                    var captured=token;items.Add(("Occupancy · "+captured,()=>_owner.SetLightingParameter("Occupancy",captured)));
                }
                foreach(var token in Enum.GetNames<H5059ConstantLightSystem>())
                {
                    var captured=token;items.Add(("Constant light · "+captured,()=>_owner.SetLightingParameter("Constant",captured)));
                }
                ShowMenu(items);
            }
        }

        private void ShowDhwMenu()
        {
            var binding=_owner.ActiveSystemBinding();if(binding is null)return;
            if(binding.Value.IsDefault)
            {
                ShowMenu(new[]{("✓ Same as heating · H5056 shared generator",(Action)(()=>_owner.SetDefaultDhw("SAME_AS_HEATING"))),
                    ("Independent electric · physical hourly only",(Action)(()=>_owner.SetDefaultDhw(IndependentDhwSystems.Mode))),
                    ("Local instantaneous electric · explicit zone devices",(Action)(()=>{
                        var raw=Prompt("Local electric DHW","One row per zone: ZoneID|GeneratorID|nominal kW|SingleLever or TwoHandle or Thermostatic|Individual or FlatRate. Separate rows with ;. Zero pipe lengths, no storage/circulation.",_owner.DhwText()??"");
                        if(raw is not null)try{_owner.SetLocalElectricDhw(raw);}catch(Exception e){MessageBox.Show(e.Message,"Local electric DHW",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                    })),
                    ("Not installed",(Action)(()=>_owner.SetDefaultDhw("NOT_INSTALLED")))});
                return;
            }
            ShowStringMenu(new[]{"INHERIT","SHARED_HEATING","INDEPENDENT_ELECTRIC","NOT_INSTALLED"},
                token=>_owner.SetDhwOption("DhwMode",token),_owner.DhwParameter("DhwMode"));
        }
        private void ShowDhwEnumMenu<T>(string key) where T:struct,Enum
        {
            ShowStringMenu(new[]{"TEMPLATE"}.Concat(Enum.GetNames<T>()),
                token=>_owner.SetDhwOption(key,token),_owner.DhwParameter(key));
        }
        private void ShowDhwBoolMenu(string key)
        {
            ShowStringMenu(new[]{"TEMPLATE","True","False"},
                token=>_owner.SetDhwOption(key,token),_owner.DhwParameter(key));
        }
        private void ShowDhwDimensionMenu(string key)
        {
            ShowMenu(new[]{
                ("Use H5056 normative dimension",(Action)(()=>_owner.SetDhwDimension(key,null))),
                ("Enter actual " + key + " [m or litres]…",(Action)(()=>
                {
                    if(TryPromptDouble("DHW physical dimension",key + (key=="DhwStorageVolume"?" [litres]":" [m]"),
                        _owner.DhwParameter(key)=="TEMPLATE"?"0":_owner.DhwParameter(key),out var v)&&double.IsFinite(v)&&v>=0)
                        _owner.SetDhwDimension(key,v);
                }))
            });
        }

        private void ShowStringMenu(IEnumerable<string> values, Action<string> action,string? current=null)
        {
            var items = new List<(string Label, Action Action)>();
            foreach (var value in values)
            {
                var captured = value;
                items.Add(((string.Equals(captured,current,StringComparison.OrdinalIgnoreCase)?"✓ ":string.Empty)+
                    (captured=="TEMPLATE"?"Use source / template":PhysicalSystemUiCatalog.Human(captured)), () => action(captured)));
            }
            ShowMenu(items);
        }

        public override GH_ObjectResponse RespondToMouseMove(GH_Canvas sender, GH_CanvasMouseEvent e)
        {
            if (_resizing)
                return ResizePanel(sender, e.CanvasLocation);
            if (_draggingSetThumb)
                return DragSetThumb(sender, e.CanvasLocation);
            if (_draggingProfileThumb)
                return DragProfileThumb(sender,e.CanvasLocation);
            if (_draggingSystemsThumb)
                return DragSystemsThumb(sender,e.CanvasLocation);
            if (_draggingThumb)
                return DragZoneThumb(sender, e.CanvasLocation);
            UpdateHover(sender, e.CanvasLocation);
            return base.RespondToMouseMove(sender, e);
        }

        private GH_ObjectResponse ResizePanel(GH_Canvas canvas, PointF point)
        {
            _panelWidth = Math.Max(900, point.X - _panel.Left);
            Layout();
            canvas.Refresh();
            return GH_ObjectResponse.Capture;
        }

        private GH_ObjectResponse DragSetThumb(GH_Canvas canvas, PointF point)
        {
            var max = Math.Max(0, _owner.VisibleSetRows.Count - VisibleSetRowCount);
            if (max > 0)
            {
                var travel = Math.Max(1f, _setScrollTrack.Height - _setScrollThumb.Height);
                var top = Math.Clamp(point.Y - _dragThumbOffset, _setScrollTrack.Top, _setScrollTrack.Bottom - _setScrollThumb.Height);
                _setScrollOffset = (int)Math.Round((top - _setScrollTrack.Top) / travel * max);
                canvas.Refresh();
            }
            return GH_ObjectResponse.Capture;
        }

        private GH_ObjectResponse DragProfileThumb(GH_Canvas canvas,PointF point)
        {
            var max=Math.Max(0f,_profileContentHeight-_profileViewport.Height);
            if(max>0f&&!_profileScrollThumb.IsEmpty)
            {
                var travel=Math.Max(1f,_profileScrollTrack.Height-_profileScrollThumb.Height);
                var top=Math.Clamp(point.Y-_profileDragThumbOffset,_profileScrollTrack.Top,_profileScrollTrack.Bottom-_profileScrollThumb.Height);
                _profileScrollOffset=(top-_profileScrollTrack.Top)/travel*max;
                canvas.Refresh();
            }
            return GH_ObjectResponse.Capture;
        }

        private GH_ObjectResponse DragSystemsThumb(GH_Canvas canvas,PointF point)
        {
            var max=Math.Max(0f,_systemsContentHeight-_systemsViewport.Height);
            if(max>0f&&!_systemsScrollThumb.IsEmpty)
            {
                var travel=Math.Max(1f,_systemsScrollTrack.Height-_systemsScrollThumb.Height);
                var top=Math.Clamp(point.Y-_systemsDragThumbOffset,_systemsScrollTrack.Top,_systemsScrollTrack.Bottom-_systemsScrollThumb.Height);
                _systemsScrollOffset=(top-_systemsScrollTrack.Top)/travel*max;
                canvas.Refresh();
            }
            return GH_ObjectResponse.Capture;
        }

        private GH_ObjectResponse DragZoneThumb(GH_Canvas canvas, PointF point)
        {
            var max = Math.Max(0, _owner.VisibleRows.Count - VisibleZoneRowCount);
            if (max > 0)
            {
                var travel = Math.Max(1f, _scrollTrack.Height - _scrollThumb.Height);
                var top = Math.Clamp(point.Y - _dragThumbOffset, _scrollTrack.Top, _scrollTrack.Bottom - _scrollThumb.Height);
                _scrollOffset = (int)Math.Round((top - _scrollTrack.Top) / travel * max);
                canvas.Refresh();
            }
            return GH_ObjectResponse.Capture;
        }

        private void UpdateHover(GH_Canvas canvas, PointF point)
        {
            var hover = _rows.FirstOrDefault(x => x.Rect.Contains(point)).ZoneId;
            var next = string.IsNullOrWhiteSpace(hover) ? null : hover;
            if (string.Equals(next, _hoverZoneId, StringComparison.Ordinal))
                return;
            _hoverZoneId = next;
            canvas.Refresh();
        }

        public override GH_ObjectResponse RespondToMouseUp(GH_Canvas sender, GH_CanvasMouseEvent e)
        {
            var captured = _draggingSetThumb || _draggingProfileThumb || _draggingSystemsThumb || _draggingThumb || _resizing || _repeatTimer is not null;
            _draggingSetThumb = false;
            _draggingProfileThumb=false;
            _draggingSystemsThumb=false;
            _draggingThumb = false;
            _resizing = false;
            StopRepeat();
            return captured ? GH_ObjectResponse.Release : base.RespondToMouseUp(sender, e);
        }

        private void ShowPresetList()
        {
            using var form=new Form{Text="System presets",Width=900,Height=650,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
            var entries=BuildingWorkspace.Presets().Select(p=>(Label:p.Label,Preview:p.Service+" · "+PhysicalSystemUiCatalog.TemplateDistribution(p.Service,p.Technology)+" · storage: existing source/default or override",Apply:(Action)(()=>_owner.ApplyPhysicalSystemPreset(p.Service,p.Technology,p.Emission))))
                .Concat(BuildingWorkspace.Configurations().Select(p=>(Label:p.Label,Preview:p.Preview,Apply:(Action)(()=>_owner.ApplyPhysicalSystemConfiguration(p.Id))))).OrderBy(x=>x.Label,StringComparer.OrdinalIgnoreCase).ToArray();
            var search=new TextBox{Dock=DockStyle.Top};var list=new ListBox{Dock=DockStyle.Fill};
            var info=new Label{Dock=DockStyle.Bottom,Height=112,Padding=new Padding(8),Text="Select a preset to preview equipment defaults."};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};var apply=new Button{Text="Apply preset",AutoSize=true,Enabled=false};var cancel=new Button{Text="Cancel",AutoSize=true,DialogResult=DialogResult.Cancel};bar.Controls.AddRange(new Control[]{apply,cancel});form.Controls.Add(list);form.Controls.Add(search);form.Controls.Add(info);form.Controls.Add(bar);form.CancelButton=cancel;
            var visible=entries;
            void Filter(){visible=entries.Where(p=>p.Label.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();list.Items.Clear();foreach(var p in visible)list.Items.Add(p.Label);apply.Enabled=false;info.Text="Select a preset to preview equipment defaults.";}
            search.TextChanged+=(_,_)=>Filter();list.SelectedIndexChanged+=(_,_)=>{apply.Enabled=list.SelectedIndex>=0;if(list.SelectedIndex>=0)info.Text=visible[list.SelectedIndex].Preview;};
            apply.Click+=(_,_)=>{if(list.SelectedIndex<0)return;var p=visible[list.SelectedIndex];if(MessageBox.Show(form,p.Preview+"\n\nApply this configuration?","Apply preset",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;try{p.Apply();form.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(form,ex.Message,"Preset not applied",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};Filter();form.ShowDialog();
        }

        private void ShowServiceMenu(string service, IEnumerable<string> ids)
        {
            var binding = _owner.ActiveSystemBinding();
            var items = new List<(string Label, Action Action)>();
            var current=service switch
            {
                "Heating"=>binding?.Heating,
                "Cooling"=>binding?.Cooling,
                "Ventilation"=>binding?.Ventilation,
                _=>null
            };
            if (binding is null || !binding.Value.IsDefault)
                items.Add(((current=="INHERIT"?"✓ ":string.Empty)+"Inherit", () => _owner.SetSystemService(service, "INHERIT")));
            items.Add(((current=="NOT_INSTALLED"?"✓ ":string.Empty)+"Not installed", () => _owner.SetSystemService(service, "NOT_INSTALLED")));
            foreach (var id in ids.OrderBy(x => PhysicalSystemUiCatalog.Human(x), StringComparer.OrdinalIgnoreCase))
            {
                var captured = id;
                items.Add(((string.Equals(current,captured,StringComparison.OrdinalIgnoreCase)?"✓ ":string.Empty)+PhysicalSystemUiCatalog.Human(captured), () => _owner.SetSystemService(service, captured)));
            }
            ShowMenu(items);
        }

        private void ScrollSets(GH_Canvas canvas, int delta)
        {
            _setScrollOffset = Math.Clamp(_setScrollOffset + delta, 0, Math.Max(0, _owner.VisibleSetRows.Count - VisibleSetRowCount));
            canvas.Refresh();
        }

        private void ScrollProfile(GH_Canvas canvas,float delta)
        {
            var max=Math.Max(0f,_profileContentHeight-_profileViewport.Height);
            _profileScrollOffset=Math.Clamp(_profileScrollOffset+delta,0f,max);
            canvas.Refresh();
        }

        private void Scroll(GH_Canvas canvas, int delta)
        {
            _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, Math.Max(0, _owner.VisibleRows.Count - VisibleZoneRowCount));
            canvas.Refresh();
        }

        private void StartRepeat(GH_Canvas canvas, int delta)
        {
            StopRepeat();
            _repeatDelta = delta;
            _repeatTimer = new System.Windows.Forms.Timer { Interval = 300 };
            _repeatTimer.Tick += (_, _) => RepeatScroll(canvas);
            _repeatTimer.Start();
        }

        private void RepeatScroll(GH_Canvas canvas)
        {
            if (_repeatTimer is null)
                return;
            _repeatTimer.Interval = 70;
            Scroll(canvas, _repeatDelta);
        }

        private void StopRepeat()
        {
            if (_repeatTimer is null)
                return;
            _repeatTimer.Stop();
            _repeatTimer.Dispose();
            _repeatTimer = null;
        }

        private void UpdateAdaptivePanelHeight(GH_Canvas canvas)
        {
            // 7.23.11: use the actual visible canvas extent rather than a fixed 455 px panel.
            // Canvas coordinates are obtained through the same viewport unprojection already used
            // by the wheel handler, so the result remains stable at arbitrary Grasshopper zoom.
            try
            {
                var client = canvas.ClientRectangle;
                var a = canvas.Viewport.UnprojectPoint(new PointF(client.Left, client.Top));
                var b = canvas.Viewport.UnprojectPoint(new PointF(client.Right, client.Bottom));
                var visibleBottom = Math.Max(a.Y, b.Y);
                var availableHeight = Math.Max(MinPanelHeight, visibleBottom - _component.Top - 18f);
                // Repair5: adaptive height may grow with the zone table, but the working
                // viewport remains capped at 16 rows. Repair11 adds a true UI minimum so the
                // complete Functional/System editor always stays inside the white panel.
                var contentRows = Math.Clamp(_owner.VisibleRows.Count, 3, MaxVisibleZoneRowCount);
                var contentHeight = Math.Max(MinPanelHeight, 112f + 22f * contentRows); // assignment header/toolbars + rows + footer
                if(_owner.SystemMode && _owner.SystemsWorkspace!="Assignments")
                    contentHeight=Math.Max(MinPanelHeight,700f); // same clipped, scrollable editor geometry as Profiles
                else if(!_owner.SystemMode&&_owner.FunctionalWorkspace=="Profiles")
                    contentHeight=Math.Max(MinPanelHeight,700f); // profile content scrolls inside the white panel
                else if(!_owner.SystemMode&&_owner.FunctionalWorkspace=="Building Mix")
                    contentHeight=Math.Max(MinPanelHeight,620f);
                var targetHeight = Math.Max(MinPanelHeight, Math.Min(availableHeight, contentHeight));
                if (Math.Abs(_panel.Height - targetHeight) < 0.5f)
                    return;

                _panel = new RectangleF(_component.Right + 18, _component.Top, Math.Max(900, _panelWidth), targetHeight);
                _resizeHandle = new RectangleF(_panel.Right - 5, _panel.Y, 10, _panel.Height);
                Bounds = RectangleF.Union(_component, _panel);
                _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _owner.VisibleRows.Count - VisibleZoneRowCount));
            }
            catch
            {
                // Keep the conservative initial Layout height if a host canvas cannot expose a
                // client rectangle during a transient document/layout state. No calculation data
                // depends on this purely visual adaptation.
            }
        }

        private void HookWheel(GH_Canvas canvas)
        {
            if (ReferenceEquals(_hookedCanvas, canvas))
                return;
            if (_hookedCanvas is not null)
                _hookedCanvas.MouseWheel -= CanvasMouseWheel;
            _hookedCanvas = canvas;
            _hookedCanvas.MouseWheel += CanvasMouseWheel;
        }

        private void CanvasMouseWheel(object? sender, MouseEventArgs e)
        {
            if (_hookedCanvas is null)
                return;
            var client = _hookedCanvas.PointToClient(Control.MousePosition);
            var canvasPoint = _hookedCanvas.Viewport.UnprojectPoint(new PointF(client.X, client.Y));
            if (!_panel.Contains(canvasPoint))
                return;
            if(_owner.SystemMode && _owner.SystemsWorkspace!="Assignments" && _systemsViewport.Contains(canvasPoint))
            {
                ScrollSystems(_hookedCanvas,e.Delta>0?-66f:66f);
                return;
            }
            if(!_owner.SystemMode&&_owner.FunctionalWorkspace=="Profiles"&&_profileViewport.Contains(canvasPoint))
            {
                ScrollProfile(_hookedCanvas,e.Delta>0?-66f:66f);
                return;
            }
            if (_setViewport.Contains(canvasPoint))
            {
                ScrollSets(_hookedCanvas, e.Delta > 0 ? -2 : 2);
                return;
            }
            Scroll(_hookedCanvas, e.Delta > 0 ? -3 : 3);
        }

        private static void Button(Graphics g, Font font, Brush text, RectangleF rect, string label)
        {
            g.FillRectangle(Brushes.WhiteSmoke, rect);
            g.DrawRectangle(Pens.Silver, rect.X, rect.Y, rect.Width, rect.Height);
            g.DrawString(label, font, text, rect.X + 4, rect.Y + 2);
        }

        private static void Tab(Graphics g, Font font, Brush text, RectangleF rect, string label, bool active)
        {
            using var fill = new SolidBrush(active ? Color.FromArgb(222, 235, 246) : Color.WhiteSmoke);
            g.FillRectangle(fill, rect);
            g.DrawRectangle(Pens.Silver, rect.X, rect.Y, rect.Width, rect.Height);
            g.DrawString(label, font, text, rect.X + 4, rect.Y + 2);
        }

        private static string Trim(string? value, int maxLength)
        {
            value ??= string.Empty;
            return value.Length <= maxLength ? value : value[..Math.Max(1, maxLength - 1)] + "…";
        }

        private static string? Prompt(string title, string label, string value)
        {
            using var form = new Form
            {
                Text = title,
                Width = 520,
                Height = 190,
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false
            };
            var caption = new Label { Left = 10, Top = 12, Width = 480, Height=48, Text = label };
            var box = new TextBox { Left = 10, Top = 64, Width = 480, Text = value };
            var ok = new Button { Left = 335, Top = 100, Width = 75, Text = "OK", DialogResult = DialogResult.OK };
            var cancel = new Button { Left = 415, Top = 100, Width = 75, Text = "Cancel", DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { caption, box, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            return form.ShowDialog() == DialogResult.OK ? box.Text : null;
        }

        private static void ShowMenu(IReadOnlyList<(string Label, Action Action)> items)
        {
            if(_ref17ModalActionDepth>0){ChooseEquipmentModal(items.Select(x=>(x.Label,true,"",x.Action)));return;}
            var menu = new ContextMenuStrip();
            foreach (var item in items)
            {
                var menuItem = new ToolStripMenuItem(item.Label);
                menuItem.Click += (_, _) => item.Action();
                menu.Items.Add(menuItem);
            }
            menu.Show(Control.MousePosition);
        }
    }
#endif
}

